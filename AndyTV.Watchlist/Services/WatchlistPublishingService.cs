using System.Text.Json;
using AndyTV.Watchlist.Configuration;
using AndyTV.Watchlist.Models;
using Microsoft.Extensions.Logging;

namespace AndyTV.Watchlist.Services;

/// <summary>
/// Runs one Daily or Weekend edition top to bottom and saves a WatchlistRun summary,
/// even on failure. Timer selection belongs to AndyTVWatchlistFn.
/// </summary>
public sealed class WatchlistPublishingService(
    WatchlistResearchService researchService,
    WatchlistArtService artService,
    CloudflareScreenshotService screenshotService,
    BlobStore blobStore,
    InstagramPublishService instagramService,
    AppSettings settings,
    ILogger<WatchlistPublishingService> logger
)
{
    public async Task Publish(
        WatchlistKind kind,
        DateOnly targetDate,
        CancellationToken cancellationToken = default
    )
    {
        var log = RunLog.Start();
        var run = new WatchlistRun { Started = DateTimeOffset.UtcNow, Kind = kind.ToString() };
        try
        {
            // 1. Load schedule events; none leaves the existing feed alone.
            var days = kind.Days(targetDate);
            var events = await researchService.LoadEvents(days, cancellationToken);
            run.Events = events.Count;
            if (events.Count == 0)
            {
                return;
            }

            // 2. The model ranks and enriches the events.
            (var watchlist, run.Cost) = await researchService.Research(kind, days, events, cancellationToken);

            // 3. Save the site edition before the art and social; the timer renders the page from it after the runs.
            var edition = new SiteEdition(targetDate, DateTimeOffset.UtcNow, watchlist, events);
            if (settings.SavesResults)
            {
                await blobStore.SaveEdition(edition, kind, cancellationToken);
                run.Feed = true;
            }
            else
            {
                logger.LogInformation(
                    "{kind} result: {watchlist}",
                    kind,
                    JsonSerializer.Serialize(watchlist, JsonSerializerOptions.Web)
                );
            }

            // 4. Draw the illustrations and save the edition again with them.
            edition = await Illustrate(edition, kind, run, cancellationToken);

            // 5. Social posts run independently so one failing doesn't block the other.
            List<string> errors = [];
            async Task<string> Social(string name, Task<string> post)
            {
                try
                {
                    return await post;
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    logger.LogError(ex, "{name} post failed.", name);
                    errors.Add($"{name}: {ex.Message}");
                    return null;
                }
            }

            var instagram = Social("Instagram", PublishInstagram(edition, kind, cancellationToken));
            var x = Social("X", PublishXThread(edition, kind, cancellationToken));
            run.InstagramUrl = await instagram;
            run.XPostId = await x;
            if (errors.Count > 0)
            {
                throw new InvalidOperationException(string.Join(" | ", errors));
            }
        }
        catch (Exception ex)
        {
            // Written to the blob log only; the Functions host already logs the rethrown exception.
            log.AppendLine(ex.ToString());
            run.Error = ex.Message;
            throw;
        }
        finally
        {
            run.Duration = (DateTimeOffset.UtcNow - run.Started).ToString(@"mm\:ss");
            if (settings.SavesResults)
            {
                await blobStore.SaveRunLog(run, log.ToString());
                await blobStore.SaveRun(run);
            }
        }
    }

    // Draws the edition's illustrations, hosts them and saves the edition with them. The page and the posts do without any
    // that fail.
    private async Task<SiteEdition> Illustrate(SiteEdition edition, WatchlistKind kind, WatchlistRun run, CancellationToken cancellationToken)
    {
        if (!settings.CanDrawArt)
        {
            logger.LogInformation("No illustrations. Add the three WATCHLIST_ART_ settings to draw them.");
            return edition;
        }

        try
        {
            // Drawing stops itself after 12 minutes. The wait is for a Copilot process that no longer answers at all.
            var (top, plan, cost) = await artService
                .Draw(kind, edition.Watchlist, edition.Events, cancellationToken)
                .WaitAsync(TimeSpan.FromMinutes(13), cancellationToken);
            run.Cost += cost;

            var folder = Folder(edition, kind);
            var art = new SiteArt(
                await Host(top, $"{folder}/art-top", cancellationToken),
                await Host(plan, $"{folder}/art-plan", cancellationToken)
            );
            edition = edition with { Art = art };
            if (settings.SavesResults)
            {
                await blobStore.SaveEdition(edition, kind, cancellationToken);
            }
            run.Art = art is { Top: not null, Plan: not null };
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogError(ex, "{kind} art failed.", kind);
        }
        return edition;
    }

    // Hosts a picture as Copilot drew it, with the content credentials that say AI made it, and returns the URL of the page's
    // lighter copy: its WebP, or the original when that can't be made. Null when there's no picture or it can't be hosted.
    private async Task<string> Host(byte[] png, string blobName, CancellationToken cancellationToken)
    {
        string url = null;
        try
        {
            if (png is not null)
            {
                var original = await blobStore.UploadImage($"{blobName}.png", png, cancellationToken);
                url = original.ToString();
                if (settings.CanScreenshot)
                {
                    var webp = await screenshotService.ToWebp(original, WatchlistArtService.Width, WatchlistArtService.Height, cancellationToken);
                    url = (await blobStore.UploadImage($"{blobName}.webp", webp, cancellationToken)).ToString();
                }
            }
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(ex, "{name} {result}.", blobName, url is null ? "was left out" : "stays a PNG");
        }
        return url;
    }

    // Friday's Daily and Weekend share a date. A Debug run's pictures stay clear of the ones the live page shows.
    private string Folder(SiteEdition edition, WatchlistKind kind) =>
        $"{(settings.SavesResults ? "" : "debug/")}{edition.TargetDate:yyyyMMdd}/{kind.ToString().ToLowerInvariant()}";

    private async Task<string> PublishInstagram(SiteEdition edition, WatchlistKind kind, CancellationToken cancellationToken)
    {
        if (!settings.CanScreenshot)
        {
            return null;
        }

        List<Uri> imageUrls = [];
        async Task Add(SocialCard card, byte[] png) =>
            imageUrls.Add(await blobStore.UploadImage($"{Folder(edition, kind)}/{card.Name}.png", png, cancellationToken));

        // The cards are numbered, so when an illustrated one can't be made, the rest are made as if there were no picture.
        var topPick = SocialCardRenderer.TopPick(edition, kind);
        if (await CaptureArt(topPick, cancellationToken) is { } top)
        {
            await Add(topPick, top);
        }
        else
        {
            edition = edition with { Art = new(null, edition.Art?.Plan) };
        }

        var gamePlan = SocialCardRenderer.GamePlan(edition, kind);
        if (await CaptureArt(gamePlan, cancellationToken) is { } plan)
        {
            await Add(gamePlan, plan);
        }
        else
        {
            edition = edition with { Art = new(edition.Art?.Top, null) };
        }

        foreach (var card in SocialCardRenderer.Lists(edition, kind))
        {
            await Add(card, await screenshotService.Capture(card.Html, card.Width, card.Height, false, cancellationToken));
        }

        return settings.CanPublishInstagram
            ? await instagramService.PublishCarousel(imageUrls, cancellationToken)
            : null;
    }

    // An illustrated card's PNG, or null without one: a post goes out without it rather than not at all.
    private async Task<byte[]> CaptureArt(SocialCard card, CancellationToken cancellationToken)
    {
        if (card is null || !settings.CanScreenshot)
        {
            return null;
        }

        try
        {
            return await screenshotService.Capture(card.Html, card.Width, card.Height, true, cancellationToken);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(ex, "The {name} card was left out.", card.Name);
            return null;
        }
    }

    private async Task<string> PublishXThread(SiteEdition edition, WatchlistKind kind, CancellationToken cancellationToken)
    {
        // Always log the three formatted posts for inspection. Actual posting is
        // enabled only when all four X credentials are present.
        var posts = SportsGuideFormatter.CreatePosts(edition.Watchlist, kind, edition.TargetDate);
        logger.LogInformation("{post1}\n\n{post2}\n\n{post3}", posts.Post1, posts.Post2, posts.Post3);
        if (!settings.CanPostToX)
        {
            logger.LogInformation("X preview only. Add the four X_ secrets to publish the thread.");
            return null;
        }

        // The ranked games go out with the Top Pick card, and the picks and plan with the Game Plan card.
        var topPick = await CaptureArt(SocialCardRenderer.TopPick(edition, kind, wide: true), cancellationToken);
        var gamePlan = await CaptureArt(SocialCardRenderer.GamePlan(edition, kind, wide: true), cancellationToken);
        using var xPostingService = new XPostingService(settings, logger);
        return await xPostingService.PostThread(posts, topPick, gamePlan, cancellationToken);
    }
}
