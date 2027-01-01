using System.Globalization;

namespace AndyTV;

// Follows one channel through the AI's answers: decides when to mute it for a commercial and when to unmute it, and keeps
// the totals for the log. Your own mute is apart from that. Until you unmute it, nothing is decided here.
sealed class CommercialTracker(string channel, bool mutedByYou, DateTime start, Action<bool> mute, Action<string> log)
{
    // Answers in a row that mute. One or two can be wrong, such as when a channel puts ads around the game.
    private const int CommercialsToMute = 3;

    // For this long after you unmute it, the first answer is enough, or else two in a row, and nothing is waited for in
    // between. Otherwise an ad that's still on would play for too long.
    private static readonly TimeSpan JustUnmuted = TimeSpan.FromSeconds(10);

    // How long the answers have to agree that the show is on before the sound comes back, since some ads look like a show.
    // It's a time and not a number, so an AI that takes longer to answer doesn't keep the show silent for longer.
    private static readonly TimeSpan ShowToUnmute = TimeSpan.FromSeconds(2.5);

    // A break that outlasts one ad is rarely over before 2 minutes, so in between it takes longer.
    private static readonly TimeSpan OneAd = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan ShortBreak = TimeSpan.FromMinutes(2);
    private static readonly TimeSpan ShowToUnmuteInBetween = TimeSpan.FromSeconds(10);

    // And this long while the channel's own logo isn't on the screen, as it isn't during an ad. The longest that one kept
    // looking like the show was 7 seconds.
    private static readonly TimeSpan ShowToUnmuteWithoutLogo = TimeSpan.FromSeconds(15);

    // Unmuted after this long without an answer, such as when the internet drops.
    private static readonly TimeSpan LongestSilence = TimeSpan.FromSeconds(20);

    // The show has to be back this long before a commercial starts a new break. Sooner, it's still the same one.
    private static readonly TimeSpan ShowIsBack = TimeSpan.FromMinutes(1);

    // For this long after a commercial answer a break may be starting, even when the next answer says otherwise. Many start
    // with a promo or a trailer that looks like the show now and then.
    private static readonly TimeSpan MayBeStarting = TimeSpan.FromSeconds(6);

    private readonly DateTime _start = start;
    // How many answers like the last one came in a row, and when the first of those pictures was taken.
    private int _inARow;
    private DateTime _since;
    // The same for the show, but only since the last picture without the channel's logo.
    private DateTime? _logoSince;
    // Not on a channel that has none: the last time the show came back, it did so without it.
    private bool _waitForLogo = true;
    private DateTime _lastAt;
    private DateTime? _commercialAt;
    // When you last unmuted it, and how many answers came since.
    private DateTime? _unmutedAt;
    private int _sinceUnmuted;
    // Left alone when the break was already on as the channel started, since it could end any moment.
    private DateTime _breakSince;
    // A minute back at first, so a break soon after the channel started is new too.
    private DateTime _showSince = start - ShowIsBack;
    private DateTime _changedAt;

    // The totals.
    private int _show;
    private int _commercial;
    private int _unsure;
    private int _failed;
    private TimeSpan _took;
    private int _mutes;
    private TimeSpan _mutedFor;

    private DateTime _lineAt = start;
    private int _checksInLine;
    private bool _failureLogged;

    // Muted here for a commercial, not by you.
    public bool Muted { get; private set; }

    // Never at the same time as the one above.
    public bool MutedByYou { get; private set; } = mutedByYou;

    // The last answer that wasn't unsure.
    public CommercialAnswer Last { get; private set; }

    // How often to check: every second while something may be changing. Otherwise a bit more often during the show, since a
    // commercial you hear is worse than a second of the show you miss, and more checks would only use more of your plan.
    public TimeSpan Pace(DateTime now) =>
        TimeSpan.FromSeconds(
            Muted ? (Last == CommercialAnswer.Commercial ? 3 : 1)
            : Last == CommercialAnswer.Commercial || now - _commercialAt < MayBeStarting || now - _unmutedAt < JustUnmuted ? 1
            : 2);

    // Muted or unmuted here so recently that a click was meant to do the same.
    public bool JustChanged(DateTime now) => now - _changedAt < TimeSpan.FromSeconds(1);

    // An unsure answer counts for neither. The logo is null when it wasn't asked for.
    public void Add(CommercialAnswer answer, bool? logo, TimeSpan took, DateTime now)
    {
        _took += took;
        if (logo == false)
        {
            _logoSince = null;
        }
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

        // It was still on its way when you muted it.
        if (MutedByYou)
        {
            return;
        }

        var taken = now - took;
        if (answer != Last)
        {
            Last = answer;
            _inARow = 0;
            _since = taken;
            _logoSince = null;
        }
        _inARow++;
        _sinceUnmuted++;
        _lastAt = now;
        if (commercial)
        {
            _commercialAt = now;
        }
        else if (logo != false)
        {
            _logoSince ??= taken;
        }
        if (commercial && !Muted && _inARow >= CommercialsNeeded(now))
        {
            StartBreak(now);
        }
        else if (!commercial && Muted)
        {
            var needed = ShowNeeded(_since - _breakSince);
            var withLogo = taken - _logoSince >= needed;
            if (withLogo || taken - _since >= (_waitForLogo ? ShowToUnmuteWithoutLogo : needed))
            {
                _waitForLogo = withLogo;
                EndBreak("", now);
            }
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
        if (Muted && now - _lastAt >= LongestSilence)
        {
            Last = CommercialAnswer.Unsure;
            EndBreak($", as the AI had no answer for {LongestSilence.TotalSeconds} s", now);
        }
    }

    // You muted or unmuted it, or the sleep timer muted it.
    public void SetByYou(bool muted, DateTime now)
    {
        var lasted = Muted ? StopMuting(now) : "";
        MutedByYou = muted;
        // Too old to go by once you unmute it.
        Last = CommercialAnswer.Unsure;
        _unmutedAt = _showSince = now;
        _sinceUnmuted = 0;
        log($"You {(muted ? "muted" : "unmuted")} {channel} at {Time(now)}{lasted}");
    }

    // Not while you have it muted, since nothing is asked then.
    public bool IsLineDue(DateTime now) => !MutedByYou && now - _lineAt >= TimeSpan.FromMinutes(5);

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
        return line + ".";
    }

    private int CommercialsNeeded(DateTime now) =>
        now - _unmutedAt < JustUnmuted ? Math.Min(_sinceUnmuted, 2) : CommercialsToMute;

    private static TimeSpan ShowNeeded(TimeSpan intoBreak) =>
        intoBreak >= OneAd && intoBreak < ShortBreak ? ShowToUnmuteInBetween : ShowToUnmute;

    private void StartBreak(DateTime now)
    {
        if (now - _showSince < ShowIsBack)
        {
            // Still the same break, so it was an ad that brought the sound back. That says nothing about the channel's logo.
            _waitForLogo = true;
        }
        // Without any show before it, it was already on when the channel started.
        else if (_show > 0)
        {
            _breakSince = now;
        }
        Muted = true;
        _changedAt = now;
        _mutes++;
        log($"Muted {channel} at {Time(now)}");
        mute(true);
    }

    private void EndBreak(string reason, DateTime now)
    {
        _showSince = now;
        log($"Unmuted {channel} at {Time(now)}{StopMuting(now)}{reason}");
        _changedAt = now;
        mute(false);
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
