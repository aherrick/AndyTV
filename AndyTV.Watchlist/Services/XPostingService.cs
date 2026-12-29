using System.Text.Json;
using AndyTV.Watchlist.Configuration;
using AndyTV.Watchlist.Models;
using Microsoft.Extensions.Logging;
using RestSharp;
using RestSharp.Authenticators;

namespace AndyTV.Watchlist.Services;

// Only constructed when AppSettings.CanPostToX is true.
public sealed class XPostingService(AppSettings settings, ILogger logger) : IDisposable
{
    private readonly RestClient _client = new(
        new RestClientOptions("https://api.x.com")
        {
            Authenticator = OAuth1Authenticator.ForProtectedResource(
                settings.XConsumerKey,
                settings.XConsumerSecret,
                settings.XAccessToken,
                settings.XAccessTokenSecret
            ),
        }
    );

    // The first and last posts each take a picture (a PNG), or null for none.
    public async Task<string> PostThread(SportsPosts posts, byte[] picture1, byte[] picture3, CancellationToken cancellationToken = default)
    {
        var post1Id = await CreatePost(posts.Post1, null, picture1, cancellationToken);
        var post2Id = await CreatePost(posts.Post2, post1Id, null, cancellationToken);
        await CreatePost(posts.Post3, post2Id, picture3, cancellationToken);
        return post1Id;
    }

    // A picture X won't take, on its own or with the post, is left off.
    private async Task<string> CreatePost(string text, string replyToPostId, byte[] picture, CancellationToken cancellationToken)
    {
        RestRequest Post(string mediaId)
        {
            var payload = new Dictionary<string, object> { ["text"] = text };
            if (replyToPostId is not null)
            {
                payload["reply"] = new { in_reply_to_tweet_id = replyToPostId };
            }
            if (mediaId is not null)
            {
                payload["media"] = new { media_ids = new[] { mediaId } };
            }
            return new RestRequest("/2/tweets", Method.Post).AddJsonBody(payload);
        }

        if (await Upload(picture, cancellationToken) is { } id)
        {
            try
            {
                return await Send(Post(id), cancellationToken);
            }
            // Only when X said no. After a timeout or a server error, the post may already be up.
            catch (HttpRequestException ex) when ((int?)ex.StatusCode is >= 400 and < 500)
            {
                logger.LogWarning(ex, "X refused a post with its picture.");
            }
        }
        return await Send(Post(null), cancellationToken);
    }

    // Returns the picture's media ID, or null if there isn't one or X didn't take it.
    private async Task<string> Upload(byte[] picture, CancellationToken cancellationToken)
    {
        if (picture is null)
        {
            return null;
        }

        try
        {
            var request = new RestRequest("/2/media/upload", Method.Post)
                .AddParameter("media_category", "tweet_image")
                .AddFile("media", picture, "card.png", "image/png");
            return await Send(request, cancellationToken);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(ex, "X didn't take a picture.");
            return null;
        }
    }

    // Returns the ID of the post or picture created.
    private async Task<string> Send(RestRequest request, CancellationToken cancellationToken)
    {
        var response = await _client.ExecuteAsync(request, cancellationToken);
        if (!response.IsSuccessful)
        {
            throw new HttpRequestException(
                $"X rejected {request.Resource} ({(int)response.StatusCode}): {response.Content}",
                response.ErrorException,
                response.StatusCode
            );
        }

        using var document = JsonDocument.Parse(response.Content);
        return document.RootElement.GetProperty("data").GetProperty("id").GetString()
            ?? throw new InvalidOperationException($"X did not return an ID for {request.Resource}.");
    }

    public void Dispose() => _client.Dispose();
}
