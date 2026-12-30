using System.Globalization;

namespace AndyTV;

// Follows one channel through the AI's answers: decides when to mute it for a commercial and when to unmute it, and keeps
// the totals for the log. Your own mute always wins: it's never undone here, and what you unmute stays on.
sealed class CommercialTracker(string channel, bool mutedByYou, DateTime start, Action<bool> mute, Action<string> log)
{
    // Answers in a row that mute. One or two can be wrong, such as when a channel puts ads around the game.
    private const int CommercialsToMute = 3;

    // How long the answers have to agree that the show is on before the sound comes back, since some ads look like a show.
    // It's a time and not a number, so an AI that takes longer to answer doesn't keep the show silent for longer.
    private static readonly TimeSpan ShowToUnmute = TimeSpan.FromSeconds(2.5);

    // Unmuted after this long without an answer, such as when the internet drops.
    private static readonly TimeSpan LongestSilence = TimeSpan.FromSeconds(20);

    // Once you unmute a commercial, the show has to be back this long before the next one is muted. A wrong answer would
    // otherwise mute it again seconds later.
    private static readonly TimeSpan ShowIsBack = TimeSpan.FromMinutes(1);

    private readonly DateTime _start = start;
    // The last answer, how many like it came in a row, and when the first of those pictures was taken.
    private CommercialAnswer _last;
    private int _inARow;
    private DateTime _since;
    private DateTime _lastAt;
    private bool _inBreak;
    private DateTime _showSince = start;
    private DateTime _changedAt;

    // What you last did with the sound yourself, if anything.
    private bool? _youMuted = mutedByYou ? true : null;

    // The totals.
    private int _show;
    private int _commercial;
    private int _unsure;
    private int _failed;
    private TimeSpan _took;
    private int _mutes;
    private TimeSpan _mutedFor;
    private int _undone;

    private DateTime _lineAt = start;
    private int _checksInLine;
    private bool _failureLogged;

    // Muted here for a commercial, not by you.
    public bool Muted { get; private set; }

    // The show is on, and the last answer didn't say otherwise.
    public bool IsSettled => !_inBreak && _last != CommercialAnswer.Commercial;

    // Muted or unmuted here so recently that a click was meant to do the same.
    public bool JustChanged(DateTime now) => now - _changedAt < TimeSpan.FromSeconds(1);

    // An unsure answer counts for neither.
    public void Add(CommercialAnswer answer, TimeSpan took, DateTime now)
    {
        _took += took;
        if (answer == CommercialAnswer.Unsure)
        {
            _unsure++;
            return;
        }

        var commercial = answer == CommercialAnswer.Commercial;
        if (commercial)
        {
            _commercial++;
        }
        else
        {
            _show++;
        }

        var taken = now - took;
        if (answer != _last)
        {
            _last = answer;
            _inARow = 0;
            _since = taken;
        }
        _inARow++;
        _lastAt = now;
        if (commercial && !_inBreak && _inARow >= CommercialsToMute)
        {
            StartBreak(now);
        }
        else if (!commercial && _inBreak && taken - _since >= ShowToUnmute)
        {
            EndBreak("", now);
        }
    }

    // True for the first one since the last line, the only one worth logging on its own.
    public bool AddFailure()
    {
        _failed++;
        var first = !_failureLogged;
        _failureLogged = true;
        return first;
    }

    // Called every second.
    public void Tick(DateTime now)
    {
        if (_inBreak && now - _lastAt >= LongestSilence)
        {
            _last = CommercialAnswer.Unsure;
            EndBreak($", as the AI had no answer for {LongestSilence.TotalSeconds} s", now);
        }
    }

    // You pressed Mute or Unmute, or the sleep timer muted it. The sound is yours from here on.
    public void SetByYou(bool muted, DateTime now)
    {
        var lasted = "";
        if (Muted)
        {
            lasted = StopMuting(now);
            if (!muted)
            {
                _undone++;
            }
        }
        _youMuted = muted;
        log($"You {(muted ? "muted" : "unmuted")} {channel} at {Time(now)}{lasted}");
    }

    public bool IsLineDue(DateTime now) => now - _lineAt >= TimeSpan.FromMinutes(5);

    // The totals since the channel came on, or null when it's early and there's nothing to add to the last line.
    public string TakeLine(DateTime now)
    {
        var answered = _show + _commercial + _unsure;
        if (answered + _failed == _checksInLine && !IsLineDue(now))
        {
            return null;
        }
        _checksInLine = answered + _failed;
        _lineAt = now;
        _failureLogged = false;

        var line = $"{channel}, {Time(_start)} to {Time(now)}: "
            + $"{answered} answered ({_show} show, {_commercial} commercial, {_unsure} unsure), {_failed} failed";
        if (answered > 0)
        {
            line += $", {(_took / answered).TotalSeconds.ToString("0.0", CultureInfo.InvariantCulture)} s an answer";
        }
        line += _mutes switch
        {
            0 => ". Nothing muted",
            1 => ". Muted once",
            _ => $". Muted {_mutes} times",
        };
        if (_mutes > 0)
        {
            line += $", for {Length(Muted ? _mutedFor + (now - _changedAt) : _mutedFor)}";
        }
        if (_undone > 0)
        {
            line += $", and you undid {_undone}";
        }
        return line + ".";
    }

    private void StartBreak(DateTime now)
    {
        _inBreak = true;
        if (_youMuted == true || (_youMuted == false && now - _showSince < ShowIsBack))
        {
            return;
        }
        _youMuted = null;
        Muted = true;
        _changedAt = now;
        _mutes++;
        log($"Muted {channel} at {Time(now)}");
        mute(true);
    }

    private void EndBreak(string reason, DateTime now)
    {
        _inBreak = false;
        _showSince = now;
        if (Muted)
        {
            log($"Unmuted {channel} at {Time(now)}{StopMuting(now)}{reason}");
            _changedAt = now;
            mute(false);
        }
    }

    private string StopMuting(DateTime now)
    {
        var lasted = now - _changedAt;
        Muted = false;
        _mutedFor += lasted;
        return $", after {Length(lasted)}";
    }

    private static string Time(DateTime time) => time.ToString("h:mm:ss tt", CultureInfo.InvariantCulture);

    private static string Length(TimeSpan time) =>
        time.TotalMinutes < 1 ? $"{time.Seconds} s" : $"{(int)time.TotalMinutes} min {time.Seconds} s";
}
