using System.Diagnostics;
using Herrick.AI;

namespace AndyTV;

// Mutes the commercials on one channel: every few seconds the AI gets a picture of it, and the tracker decides from the
// answers. Made and used on the UI thread.
sealed class CommercialWatcher
{
    // A check stands for the time since the one before, but not for a gap, such as when the PC slept.
    private static readonly TimeSpan LongestGap = TimeSpan.FromSeconds(15);

    private readonly CommercialAi _ai;
    private readonly string _channel;
    private readonly Func<Task<byte[]>> _takePicture;
    private readonly Action<string> _showToast;
    private readonly CommercialTracker _tracker;

    // What the checks used, until it's saved.
    private readonly List<CommercialUse> _uses = [];
    private DateTime _countedAt = DateTime.UtcNow;

    // When the next check is due. It waits first, so flipping past a channel costs nothing.
    private long _checkAt = Environment.TickCount64 + 3000;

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

    public void SetByYou(bool muted)
    {
        _tracker.SetByYou(muted, DateTime.Now);
        // Right away once you unmute it.
        _checkAt = 0;
    }

    // Called every second.
    public void Tick()
    {
        _tracker.Tick(DateTime.Now);
        if (_tracker.IsLineDue(DateTime.Now))
        {
            LogLine();
            SaveUsage();
        }
    }

    // Leaves the sound as it is. A check that's under way finishes on its own, and its answer is dropped.
    public void Stop()
    {
        _stopped = true;
        LogLine();
        SaveUsage();
    }

    public void SaveUsage()
    {
        if (_uses.Count == 0)
        {
            return;
        }
        try
        {
            CommercialUsage.Add(_uses);
            _uses.Clear();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Another window was saving its own. These are saved with the next ones.
        }
    }

    private async Task Run()
    {
        while (!_stopped)
        {
            // Nothing is sent while you have it muted.
            if (_tracker.MutedByYou || Environment.TickCount64 < _checkAt)
            {
                await Task.Delay(100);
                continue;
            }
            var started = Stopwatch.GetTimestamp();
            await Check();
            _checkAt = Environment.TickCount64 + (long)Wait(Stopwatch.GetElapsedTime(started)).TotalMilliseconds;
        }
    }

    // From the start of one check to the start of the next, or as soon as it answers when that takes longer. After a
    // failure it waits twice as long each time, up to about 3 minutes.
    private TimeSpan Wait(TimeSpan took)
    {
        if (_failures > 0)
        {
            return TimeSpan.FromSeconds(3 * Math.Pow(2, Math.Min(_failures, 7) - 1));
        }
        var wait = _tracker.Pace(DateTime.Now) - took;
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
            var (answer, result, took) = await _ai.AskAsync(picture, _channel, _tracker.Last, _tracker.Muted);
            _failures = 0;
            Count(result);
            if (_stopped)
            {
                SaveUsage();
            }
            else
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

    private void Count(Result result)
    {
        var now = DateTime.UtcNow;
        var since = now - _countedAt;
        _countedAt = now;
        _uses.Add(new CommercialUse(
            now,
            result.Route.Id,
            result.Route.Model,
            result.Route.Effort,
            1,
            (since < LongestGap ? since : LongestGap).TotalMinutes,
            result.Usage?.ApiEquivalentUsd ?? 0,
            result.Usage?.CostUsd ?? 0));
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
