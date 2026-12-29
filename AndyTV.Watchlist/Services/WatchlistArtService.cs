using System.Text.Json;
using AndyTV.Watchlist.Configuration;
using AndyTV.Watchlist.Models;
using GitHub.Copilot;
using Microsoft.Extensions.Logging;

namespace AndyTV.Watchlist.Services;

// Draws an edition's two illustrations on Copilot: the No. 1 matchup for Top and the viewing decision for the Game Plan.
// assets/art holds the prompts, the rules for filling them in and the pictures whose style every drawing follows.
public sealed class WatchlistArtService(AppSettings settings, ILogger<WatchlistArtService> logger)
{
    private const string ModelId = "gpt-6.1-sol";
    private const string ImageTool = "image_generation";

    // The tool's widest landscape size.
    public const int Width = 1536;
    public const int Height = 1024;

    private static readonly string Folder = Path.Combine(AppContext.BaseDirectory, "assets", "art");
    private static readonly string BriefRules = File.ReadAllText(Path.Combine(Folder, "brief.txt"));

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

        // The director fills in the prompts and looks over the drawings. The studio only draws: code runs its image tool,
        // so the prompt, size and reference are exactly these and no model rewords them.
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

        var (topScene, topStyle) = Prompt("top");
        var (planScene, planStyle) = Prompt("plan");
        var brief = await director.SendAndWaitAsync<Brief>(
            $"{BriefRules}\nTOP SCENE:\n{topScene}\n\nPLAN SCENE:\n{planScene}\n\nTODAY'S WATCHLIST:\n{Describe(kind, watchlist, events)}",
            timeout: TimeSpan.FromMinutes(4),
            cancellationToken: cancellationToken
        );

        var top = await Picture(kind, "top", $"{brief.Top.Trim()}\n\n{topStyle}", director, studio, cancellationToken);
        var plan = await Picture(kind, "plan", $"{brief.Plan.Trim()}\n\n{planStyle}", director, studio, cancellationToken);

        var cost = await director.Cost() + await studio.Cost();
        logger.LogInformation("{kind} art finished (~${cost:N2}).", kind, cost);
        return (top, plan, cost);
    }

    // A prompt's first two paragraphs describe the scene and have the fields to fill in; the rest is the style, which
    // goes to the image model as written.
    private static (string Scene, string Style) Prompt(string name)
    {
        var parts = File.ReadAllText(Path.Combine(Folder, $"{name}.txt")).ReplaceLineEndings("\n").Trim().Split("\n\n", 3);
        return ($"{parts[0]}\n\n{parts[1]}", parts[2]);
    }

    // What the scenes are about: the No. 1 game, the Game Plan and the games it moves between. An event's note has a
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
        string prompt,
        CopilotSession director,
        CopilotSession studio,
        CancellationToken cancellationToken
    )
    {
        logger.LogInformation("{kind} {name} art prompt: {prompt}", kind, name, prompt);
        var fix = "";
        for (var attempt = 1; attempt <= 2 && !cancellationToken.IsCancellationRequested; attempt++)
        {
            try
            {
                var png = await Generate(name, prompt + fix, studio, cancellationToken);
                var review = await Look(name, prompt, png, director, cancellationToken);
                logger.LogInformation("{kind} {name} art, try {attempt}: {size:N0} bytes, {verdict}.", kind, name, attempt, png.Length, review.Publish ? "good" : $"rejected, {review.Problem}");
                if (review.Publish)
                {
                    return png;
                }
                fix = $"\n\nAn earlier version was rejected for this problem, so avoid it: {review.Problem}";
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "{kind} {name} art, try {attempt} failed.", kind, name, attempt);
            }
        }
        return null;
    }

    private static async Task<byte[]> Generate(string name, string prompt, CopilotSession studio, CancellationToken cancellationToken)
    {
        var arguments = JsonSerializer.SerializeToElement(
            new
            {
                prompt,
                input_images = new[] { new { path = Path.Combine(Folder, $"{name}.webp") } },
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

    private static Task<Review> Look(string name, string prompt, byte[] png, CopilotSession director, CancellationToken cancellationToken) =>
        director.SendAndWaitAsync<Review>(
            new MessageOptions
            {
                Prompt = $"""
                    The image model drew the attached {name} picture. It goes on the site and social media as soon as you approve it. Set publish to false only for a problem a sports fan would notice: letters, words or numbers anywhere, a logo or mascot, a person, a frame around the picture, a place or sport that has nothing to do with today's scene, or a garbled shape. Small differences from the prompt are fine. Say what's wrong in one short sentence, or leave problem empty.

                    THE PROMPT:
                    {prompt}
                    """,
                Attachments = [new AttachmentBlob { Data = Convert.ToBase64String(png), MimeType = "image/png", DisplayName = $"{name}.png" }],
            },
            timeout: TimeSpan.FromMinutes(3),
            cancellationToken: cancellationToken
        );

    private sealed record Brief(string Top, string Plan);

    private sealed record Review(bool Publish, string Problem);
}
