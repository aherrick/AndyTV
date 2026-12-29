using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using AndyTV.Watchlist.Configuration;
using Microsoft.Extensions.Logging;
using Polly;
using Polly.Retry;
using Polly.Timeout;

namespace AndyTV.Watchlist.Services;

public sealed class CloudflareScreenshotService(
    HttpClient httpClient,
    AppSettings settings,
    ILogger<CloudflareScreenshotService> logger
)
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    // One capture at a time, since every post in a run shares the rate limit and a Friday has two runs at once.
    private static readonly SemaphoreSlim Turn = new(1);

    // When a capture with pictures last ran out of time.
    private static DateTimeOffset _stalled;

    // Retry Workers Free rate limits (1 Quick Action / 10s) and transient render stalls;
    // honor Retry-After, otherwise wait 11s. The inner timeout makes stalled renders retryable.
    private readonly ResiliencePipeline<HttpResponseMessage> _pipeline =
        new ResiliencePipelineBuilder<HttpResponseMessage>()
            .AddRetry(
                new RetryStrategyOptions<HttpResponseMessage>
                {
                    ShouldHandle = new PredicateBuilder<HttpResponseMessage>()
                        .HandleResult(response =>
                            response.StatusCode == HttpStatusCode.TooManyRequests
                        )
                        .Handle<HttpRequestException>()
                        .Handle<TimeoutRejectedException>(),
                    MaxRetryAttempts = 5,
                    DelayGenerator = args =>
                        ValueTask.FromResult<TimeSpan?>(
                            args.Outcome.Result?.Headers.RetryAfter?.Delta
                                ?? TimeSpan.FromSeconds(11)
                        ),
                    OnRetry = args =>
                    {
                        logger.LogWarning(
                            "Cloudflare screenshot retry {attempt} of 5.",
                            args.AttemptNumber + 1
                        );
                        return ValueTask.CompletedTask;
                    },
                }
            )
            // Per-attempt cap so a stalled render surfaces as a retryable timeout, not a hard cancellation.
            .AddTimeout(TimeSpan.FromSeconds(60))
            .Build();

    // A page as a PNG. One with pictures puts the class "ready" on <html> once they've loaded; if that never happens the
    // capture fails, so nothing goes out with a hole where its picture belongs.
    public Task<byte[]> Capture(string html, int width, int height, bool hasPictures, CancellationToken cancellationToken) =>
        Capture(html, width, height, hasPictures, new { fullPage = false, type = "png" }, cancellationToken);

    // A hosted picture as a WebP of the same size and a tenth of the weight.
    public Task<byte[]> ToWebp(Uri picture, int width, int height, CancellationToken cancellationToken) =>
        Capture(
            $"""
            <!doctype html>
            <body style="margin:0">
            <img src="{picture}" width="{width}" height="{height}" style="display:block">
            <script>document.images[0].decode().then(() => document.documentElement.classList.add("ready"));</script>
            """,
            width,
            height,
            true,
            new { fullPage = false, type = "webp", quality = 82 },
            cancellationToken
        );

    private async Task<byte[]> Capture(
        string html,
        int width,
        int height,
        bool hasPictures,
        object screenshotOptions,
        CancellationToken cancellationToken
    )
    {
        var url =
            $"https://api.cloudflare.com/client/v4/accounts/{settings.CloudflareAccountId}/browser-rendering/screenshot";

        var payload = new
        {
            html,
            viewport = new { width, height },
            screenshotOptions,
            waitForSelector = hasPictures ? new { selector = "html.ready", timeout = 30_000 } : null,
        };

        await Turn.WaitAsync(cancellationToken);
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        try
        {
            // A page or a post is better without its picture than late, so one gets two minutes, retries included. Once
            // Cloudflare has used them up, the rest of the run goes without.
            if (hasPictures)
            {
                if (DateTimeOffset.UtcNow - _stalled < TimeSpan.FromHours(1))
                {
                    throw new TimeoutException("Cloudflare stalled on an earlier picture.");
                }
                limit.CancelAfter(TimeSpan.FromMinutes(2));
            }

            using var response = await _pipeline.ExecuteAsync(
                async token =>
                {
                    using var request = new HttpRequestMessage(HttpMethod.Post, url)
                    {
                        Content = JsonContent.Create(payload, options: Options),
                    };
                    request.Headers.Authorization = new AuthenticationHeaderValue(
                        "Bearer",
                        settings.CloudflareApiToken
                    );
                    return await httpClient.SendAsync(request, token);
                },
                limit.Token
            );

            // The caller logs the exception, so the response body rides along in the message.
            if (!response.IsSuccessStatusCode)
            {
                var error = await response.Content.ReadAsStringAsync(cancellationToken);
                throw new InvalidOperationException($"Cloudflare screenshot failed ({(int)response.StatusCode}): {error}");
            }

            return await response.Content.ReadAsByteArrayAsync(cancellationToken);
        }
        catch (OperationCanceledException) when (limit.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
        {
            _stalled = DateTimeOffset.UtcNow;
            throw new TimeoutException("Cloudflare took more than two minutes over a picture.");
        }
        finally
        {
            Turn.Release();
        }
    }
}

