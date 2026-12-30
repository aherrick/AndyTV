using System.Diagnostics;
using AndyTV.Data.Models;
using AndyTV.Data.Services;

namespace AndyTV;

// Commercial test mode: asks the AI every few seconds whether the channel is in a commercial, and logs what it said and
// when the sound would have been muted. It mutes nothing. Made and used on the UI thread.
sealed class CommercialWatcher
{
    private static readonly TimeSpan CheckEvery = TimeSpan.FromSeconds(3);

    private readonly CommercialAi _ai;
    private readonly Func<Channel> _playing;
    private readonly Func<Task<byte[]>> _takePicture;
    private readonly Action _notAnswering;

    private Channel _channel;
    private CommercialTracker _tracker;
    private string _answeredBy;
    private bool _setupKnown;
    private int _failures;
    private bool _stopped;

    // notAnswering is called when the AI fails before it has answered once, which usually means it isn't set up.
    public CommercialWatcher(CommercialAi ai, Func<Channel> playing, Func<Task<byte[]>> takePicture, Action notAnswering)
    {
        _ai = ai;
        _playing = playing;
        _takePicture = takePicture;
        _notAnswering = notAnswering;
        Logger.Info("[COMMERCIALS] Test mode on");
        _ = Run();
    }

    // A check that's under way finishes on its own, and its answer is dropped.
    public void Stop()
    {
        _stopped = true;
        LogLine();
        Logger.Info("[COMMERCIALS] Test mode off");
    }

    private async Task Run()
    {
        while (!_stopped)
        {
            var started = Stopwatch.GetTimestamp();
            await Check();
            if (!_stopped && _tracker?.IsLineDue(DateTime.Now) == true)
            {
                LogLine();
            }
            // Timed from the start of the check, and doubled for each failure in a row, up to about 3 minutes.
            var wait = CheckEvery * Math.Pow(2, Math.Min(_failures, 6)) - Stopwatch.GetElapsedTime(started);
            if (wait > TimeSpan.Zero)
            {
                await Task.Delay(wait);
            }
        }
    }

    private async Task Check()
    {
        if (_playing() is not { } channel)
        {
            return;
        }
        if (channel != _channel)
        {
            LogLine();
            _channel = channel;
            _tracker = new CommercialTracker(channel.DisplayName, DateTime.Now);
            // Checked from the next time on, so its video is up and flipping past a channel costs nothing.
            return;
        }

        try
        {
            if (await _takePicture() is not { } picture)
            {
                Fail("no picture of the video");
                return;
            }
            var (answer, result, took) = await _ai.AskAsync(picture, channel.DisplayName);
            _failures = 0;
            _setupKnown = true;
            // Out of date once test mode is off or another channel is picked.
            if (!_stopped && channel == _playing())
            {
                _answeredBy = CommercialAi.Describe(result);
                _tracker.Add(answer, took, DateTime.Now);
            }
        }
        catch (Exception ex)
        {
            Fail(ex.Message);
            if (!_stopped && !_setupKnown)
            {
                _setupKnown = true;
                _notAnswering();
            }
        }
    }

    // Only the first failure since the last line is logged with its reason; the rest are counted.
    private void Fail(string reason)
    {
        _failures++;
        if (!_stopped && _tracker.AddFailure())
        {
            Logger.Warn($"[COMMERCIALS] Check failed: {reason}");
        }
    }

    private void LogLine()
    {
        if (_tracker?.TakeLine(DateTime.Now) is { } line)
        {
            Logger.Info($"[COMMERCIALS] {line}{(_answeredBy is null ? "" : $" Answered by {_answeredBy}.")}");
        }
        _answeredBy = null;
    }
}
