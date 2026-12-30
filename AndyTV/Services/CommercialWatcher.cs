using System.Diagnostics;

namespace AndyTV;

// Mutes the commercials on one channel: every few seconds the AI gets a picture of it, and the tracker decides from the
// answers. Made and used on the UI thread.
sealed class CommercialWatcher
{
    private readonly CommercialAi _ai;
    private readonly string _channel;
    private readonly Func<Task<byte[]>> _takePicture;
    private readonly Action<string> _showToast;
    private readonly CommercialTracker _tracker;

    private string _answeredBy;
    private int _failures;
    private bool _stopped;

    public CommercialWatcher(
        CommercialAi ai,
        string channel,
        bool mutedByYou,
        Func<Task<byte[]>> takePicture,
        Action<bool> mute,
        Action<string> showToast)
    {
        _ai = ai;
        _channel = channel;
        _takePicture = takePicture;
        _showToast = showToast;
        _tracker = new CommercialTracker(channel, mutedByYou, DateTime.Now, Mute, line => Logger.Info($"[COMMERCIALS] {line}"));
        _ = Run();

        void Mute(bool muted)
        {
            mute(muted);
            showToast(muted ? "Muted: commercial" : "Unmuted");
        }
    }

    // Muted for a commercial, not by you.
    public bool Muted => _tracker.Muted;

    public bool JustChanged => _tracker.JustChanged(DateTime.Now);

    public void SetByYou(bool muted) => _tracker.SetByYou(muted, DateTime.Now);

    // Called every second.
    public void Tick()
    {
        _tracker.Tick(DateTime.Now);
        if (_tracker.IsLineDue(DateTime.Now))
        {
            LogLine();
        }
    }

    // Leaves the sound as it is. A check that's under way finishes on its own, and its answer is dropped.
    public void Stop()
    {
        _stopped = true;
        LogLine();
    }

    private async Task Run()
    {
        // Waits first, so flipping past a channel costs nothing.
        await Task.Delay(TimeSpan.FromSeconds(3));
        while (!_stopped)
        {
            var started = Stopwatch.GetTimestamp();
            await Check();
            await Task.Delay(Wait(Stopwatch.GetElapsedTime(started)));
        }
    }

    // A check starts every 3 seconds during the show. While a commercial may be starting or ending it's every second, or
    // as soon as the last one answers. After a failure it waits twice as long each time, up to about 3 minutes.
    private TimeSpan Wait(TimeSpan took)
    {
        if (_failures > 0)
        {
            return TimeSpan.FromSeconds(3 * Math.Pow(2, Math.Min(_failures, 7) - 1));
        }
        var wait = TimeSpan.FromSeconds(_tracker.IsSettled ? 3 : 1) - took;
        return wait > TimeSpan.Zero ? wait : TimeSpan.Zero;
    }

    private async Task Check()
    {
        try
        {
            if (await _takePicture() is not { } picture)
            {
                return;
            }
            var (answer, result, took) = await _ai.AskAsync(picture, _channel);
            _failures = 0;
            if (!_stopped)
            {
                _answeredBy = CommercialAi.Describe(result);
                if (_ai.Introduce(result) is { } introduction)
                {
                    _showToast(introduction);
                }
                _tracker.Add(answer, took, DateTime.Now);
            }
        }
        catch (Exception ex)
        {
            Fail(ex.Message);
        }
    }

    // Only the first failure since the last line is logged with its reason; the rest are counted.
    private void Fail(string reason)
    {
        if (_stopped)
        {
            return;
        }
        _failures++;
        if (_tracker.AddFailure())
        {
            Logger.Warn($"[COMMERCIALS] Check failed: {reason}");
        }
        // One can be a hiccup.
        if (_failures == 2)
        {
            _showToast("The AI isn't answering. Try Test in AI Settings.");
        }
    }

    private void LogLine()
    {
        if (_tracker.TakeLine(DateTime.Now) is { } line)
        {
            Logger.Info($"[COMMERCIALS] {line}{(_answeredBy is null ? "" : $" Answered by {_answeredBy}.")}");
        }
    }
}
