using System.Text.Json;
using System.Text.RegularExpressions;
using AndyTV.Watchlist.Configuration;
using AndyTV.Watchlist.Models;
using GitHub.Copilot;
using Microsoft.Extensions.Logging;

namespace AndyTV.Watchlist.Services;

// Draws an edition's two illustrations on Copilot: the No. 1 matchup for Top and the night's games for the Game Plan.
// The prompts are app settings, because the repo is public. assets/art holds pictures that show the style.
public sealed partial class WatchlistArtService(AppSettings settings, ILogger<WatchlistArtService> logger)
{
    private const string ModelId = "gpt-6.1-sol";
    private const string ImageTool = "image_generation";

    // The tool's widest landscape size.
    public const int Width = 1536;
    public const int Height = 1024;

    // Several, so the drawings share their style and not the layout of any one.
    private static readonly object[] StylePictures =
    [
        .. Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "assets", "art"), "*.webp").Order().Select(path => new { path }),
    ];

    // Each picture's PNG, or null for one that couldn't be drawn, and the cost in dollars.
    public async Task<(byte[] Top, byte[] Plan, double Cost)> Draw(
        WatchlistKind kind,
        DailyWatchlist watchlist,
        List<SportsEvent> events,
        CancellationToken cancellationToken
    )
    {
        // Social posts wait for the art, so it can't take all night.
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(TimeSpan.FromMinutes(12));
        try
        {
            return await DrawOnce(kind, watchlist, events, limit.Token);
        }
        // As with the research, a session that fails on Copilot's side usually works the second time.
        catch (Exception ex) when (!limit.IsCancellationRequested)
        {
            logger.LogWarning(ex, "{kind} art failed on Copilot, retrying once.", kind);
            return await DrawOnce(kind, watchlist, events, limit.Token);
        }
    }

    private async Task<(byte[] Top, byte[] Plan, double Cost)> DrawOnce(
        WatchlistKind kind,
        DailyWatchlist watchlist,
        List<SportsEvent> events,
        CancellationToken cancellationToken
    )
    {
        await using var client = new CopilotClient(new CopilotClientOptions { GitHubToken = settings.CopilotGitHubToken });
        await client.StartAsync(cancellationToken);

        // The director invents the pictures and looks over the drawings. The studio only draws: code runs its image tool,
        // so the prompt, size and style pictures are exactly these and no model rewords them.
        await using var director = await client.CreateSessionAsync(
            new SessionConfig
            {
                Model = ModelId,
                ReasoningEffort = "medium",
                AvailableTools = ["web_search", "web_fetch"],
                OnPermissionRequest = PermissionHandler.ApproveAll,
            },
            cancellationToken
        );
        await using var studio = await client.CreateSessionAsync(
            new SessionConfig
            {
                Model = ModelId,
                AvailableTools = [ImageTool],
                ImageGeneration = new ImageGenerationConfig { Enabled = true, SaveToDisk = false },
                OnPermissionRequest = PermissionHandler.ApproveAll,
            },
            cancellationToken
        );
        await studio.Rpc.Tools.InitializeAndValidateAsync(cancellationToken);

        var brief = await director.SendAndWaitAsync<Brief>(
            $"{settings.WatchlistArtPrompt}\nTODAY'S WATCHLIST:\n{Describe(kind, watchlist, events)}",
            timeout: TimeSpan.FromMinutes(4),
            cancellationToken: cancellationToken
        );

        var top = await Picture(kind, "TOP", brief.Top, director, studio, cancellationToken);
        var plan = await Picture(kind, "PLAN", brief.Plan, director, studio, cancellationToken);

        var cost = await director.Cost() + await studio.Cost();
        logger.LogInformation("{kind} art finished (~${cost:N2}).", kind, cost);
        return (top, plan, cost);
    }

    // What the pictures are about: the No. 1 game, the Game Plan and the games it moves between. An event's note has a
    // neutral site's city.
    private static string Describe(WatchlistKind kind, DailyWatchlist watchlist, List<SportsEvent> events)
    {
        object Game(WatchlistGame game) =>
            new
            {
                game.Rank,
                game.Sport,
                game.League,
                Matchup = SportsFormat.Heading(game, events),
                Time = SportsFormat.Time(game.StartTimeIso, kind),
                events.FindGame(game.Matchup, game.StartTimeIso)?.Note,
            };

        var first = watchlist.BestWatches[0];
        return JsonSerializer.Serialize(
            new
            {
                No1Game = Game(first),
                No1Reason = first.Reason,
                GamePlan = new { watchlist.WatchPlan.Headline, watchlist.WatchPlan.Summary },
                WatchPlan = SportsFormat.WatchPlanSteps(watchlist).Select(step => new { Main = Game(step.Game), SecondScreen = step.Secondaries.Select(Game) }),
            },
            JsonSerializerOptions.Web
        );
    }

    // Draws a picture and has the director look it over, since it posts itself in the middle of the night. A failed or
    // rejected one gets a second try, then the edition goes without. Running out of time costs only this picture.
    private async Task<byte[]> Picture(
        WatchlistKind kind,
        string name,
        Sketch sketch,
        CopilotSession director,
        CopilotSession studio,
        CancellationToken cancellationToken
    )
    {
        for (var attempt = 1; attempt <= 2 && !cancellationToken.IsCancellationRequested; attempt++)
        {
            try
            {
                logger.LogInformation("{kind} {name} art, try {attempt}: {idea}\n{scene}", kind, name, attempt, sketch.Idea, sketch.Scene);
                var png = await Generate(sketch.Scene, studio, cancellationToken);
                var review = await Look(name, png, attempt == 2, director, cancellationToken);
                logger.LogInformation("{kind} {name} art, try {attempt} is {verdict}", kind, name, attempt, review.Publish ? "good." : $"rejected: {review.Problem}");
                if (review.Publish)
                {
                    return png;
                }
                if (!string.IsNullOrWhiteSpace(review.Scene))
                {
                    sketch = new(review.Idea, review.Scene);
                }
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "{kind} {name} art, try {attempt} failed.", kind, name, attempt);
            }
        }
        return null;
    }

    private async Task<byte[]> Generate(string scene, CopilotSession studio, CancellationToken cancellationToken)
    {
        var arguments = JsonSerializer.SerializeToElement(
            new
            {
                prompt = $"{scene.Trim()}\n\n{settings.WatchlistArtStyle}",
                input_images = StylePictures,
                size = $"{Width}x{Height}",
                quality = "medium",
            }
        );
        var result = await studio.Rpc.Tools.ExecuteAsync(ImageTool, arguments, toolCallId: null, cancellationToken);
        return
            result.ValueKind == JsonValueKind.Object
            && result.TryGetProperty("binaryResultsForLlm", out var images)
            && images is { ValueKind: JsonValueKind.Array }
            && images.GetArrayLength() > 0
            ? images[0].GetProperty("data").GetBytesFromBase64()
            : throw new InvalidOperationException($"Copilot drew nothing: {result}");
    }

    private Task<Review> Look(string name, byte[] png, bool lastTry, CopilotSession director, CancellationToken cancellationToken) =>
        director.SendAndWaitAsync<Review>(
            new MessageOptions
            {
                Prompt = ReviewPrompt(name, lastTry),
                Attachments = [new AttachmentBlob { Data = Convert.ToBase64String(png), MimeType = "image/png", DisplayName = "picture.png" }],
            },
            timeout: TimeSpan.FromMinutes(3),
            cancellationToken: cancellationToken
        );

    // Its line that starts with {lastTry} is only for the last try, when turning the drawing down leaves no picture.
    private string ReviewPrompt(string name, bool lastTry)
    {
        var prompt = settings.WatchlistArtReview.Replace("{picture}", name);
        return lastTry ? prompt.Replace("{lastTry}", "") : LastTryLine().Replace(prompt, "");
    }

    [GeneratedRegex(@"\{lastTry\}.*")]
    private static partial Regex LastTryLine();

    // A picture that isn't drawn yet: the idea in a sentence, and what the image model should draw.
    private sealed record Sketch(string Idea, string Scene);

    private sealed record Brief(Sketch Top, Sketch Plan);

    private sealed record Review(bool Publish, string Problem, string Idea, string Scene);
}
