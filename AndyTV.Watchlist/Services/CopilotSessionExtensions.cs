using GitHub.Copilot;

namespace AndyTV.Watchlist.Services;

public static class CopilotSessionExtensions
{
    // What the session's AI credits come to in dollars; a credit is a cent.
    public static double Dollars(this UsageGetMetricsResult metrics) => (metrics.TotalNanoAiu ?? 0) / 1e9 * 0.01;

    // The session's cost so far, or 0 when Copilot can't say.
    public static async Task<double> Cost(this CopilotSession session)
    {
        try
        {
            return (await session.Rpc.Usage.GetMetricsAsync(CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(30))).Dollars();
        }
        catch (Exception)
        {
            return 0;
        }
    }
}
