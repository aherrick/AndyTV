using Microsoft.Extensions.Configuration;

namespace AndyTV.Watchlist.Configuration;

public sealed record AppSettings(
    string CopilotGitHubToken,
    string WatchlistPrompt,
    string WatchlistArtPrompt,
    string WatchlistArtStyle,
    string WatchlistArtReview,
    string CloudflareAccountId,
    string CloudflareApiToken,
    string BlobConnectionString,
    string InstagramUserId,
    string InstagramAccessToken,
    string XConsumerKey,
    string XConsumerSecret,
    string XAccessToken,
    string XAccessTokenSecret,
    string FeedsPin,
    string GitHubDeployToken
)
{
    public bool CanDeploySite => !string.IsNullOrWhiteSpace(GitHubDeployToken);

    public bool CanDrawArt =>
        !string.IsNullOrWhiteSpace(WatchlistArtPrompt)
        && !string.IsNullOrWhiteSpace(WatchlistArtStyle)
        && !string.IsNullOrWhiteSpace(WatchlistArtReview);

    public bool CanPostToX =>
        !string.IsNullOrWhiteSpace(XConsumerKey)
        && !string.IsNullOrWhiteSpace(XConsumerSecret)
        && !string.IsNullOrWhiteSpace(XAccessToken)
        && !string.IsNullOrWhiteSpace(XAccessTokenSecret);

    public bool CanScreenshot =>
        !string.IsNullOrWhiteSpace(CloudflareAccountId)
        && !string.IsNullOrWhiteSpace(CloudflareApiToken);

    public bool CanPublishInstagram =>
        !string.IsNullOrWhiteSpace(InstagramUserId)
        && !string.IsNullOrWhiteSpace(InstagramAccessToken);

    // Editions, run logs and site.zip. Debug builds never save them; the run logs its result instead.
    public bool SavesResults => !IsDebugBuild && !string.IsNullOrWhiteSpace(BlobConnectionString);

    // A property, not a constant, so the compiler doesn't flag the skipped saves as unreachable code.
    private static bool IsDebugBuild =>
#if DEBUG
        true;
#else
        false;
#endif

    public static AppSettings Load()
    {
        var config = new ConfigurationBuilder()
            .AddUserSecrets<AppSettings>()
            .AddEnvironmentVariables()
            .Build();

        // A prompt with line breaks has them written as \n, so the setting stays on one line.
        string Prompt(string name) => config[name]?.Replace(@"\n", "\n");

        return new AppSettings(
            // Fine-grained PAT with "Copilot Requests"; falls back to the logged-in Copilot CLI user locally.
            config["COPILOT_GITHUB_TOKEN"],
            config["WATCHLIST_PROMPT"],
            Prompt("WATCHLIST_ART_PROMPT"),
            Prompt("WATCHLIST_ART_STYLE"),
            Prompt("WATCHLIST_ART_REVIEW"),
            config["CLOUDFLARE_ACCOUNT_ID"],
            config["CLOUDFLARE_API_TOKEN"],
            config["BLOB_CONNECTION_STRING"] ?? config["AzureWebJobsStorage"],
            config["INSTAGRAM_USER_ID"],
            config["INSTAGRAM_ACCESS_TOKEN"],
            config["X_CONSUMER_KEY"],
            config["X_CONSUMER_SECRET"],
            config["X_ACCESS_TOKEN"],
            config["X_ACCESS_TOKEN_SECRET"],
            config["FEEDS_PIN"],
            // Fine-grained PAT for aherrick/AndyTV with only "Actions: Read and write".
            config["GITHUB_DEPLOY_TOKEN"]
        );
    }
}