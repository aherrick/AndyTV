using System.Globalization;

namespace AndyTV.Data.Services;

// Follows one channel through the AI's answers: when a commercial break is on, and a line for the log every few minutes
// instead of one per answer.
public sealed class CommercialTracker(string channel, DateTime start)
{
    private readonly List<string> _breaks = [];
    private DateTime _from = start;
    private DateTime _breakFrom;
    private CommercialAnswer _last = CommercialAnswer.Unsure;
    private int _show;
    private int _commercial;
    private int _unsure;
    private int _failed;
    private TimeSpan _took;

    public bool InBreak { get; private set; }

    // Two answers in a row start or end a break, so one wrong answer changes nothing. An unsure answer doesn't count.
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

        if (answer == _last && commercial != InBreak)
        {
            InBreak = commercial;
            if (commercial)
            {
                _breakFrom = now;
            }
            else
            {
                _breaks.Add($"{Time(_breakFrom)} to {Time(now)}");
            }
        }
        _last = answer;
    }

    // True for the first one since the last line, the only one worth logging on its own.
    public bool AddFailure() => ++_failed == 1;

    public bool IsLineDue(DateTime now) => now - _from >= TimeSpan.FromMinutes(5);

    // The checks since the last line, or null when there were none. A break that's still on is finished in a later line.
    public string TakeLine(DateTime now)
    {
        var from = _from;
        _from = now;
        var answered = _show + _commercial + _unsure;
        if (answered + _failed == 0)
        {
            return null;
        }

        (int Count, string Name)[] counts =
            [(_show, "show"), (_commercial, "commercial"), (_unsure, "unsure"), (_failed, "failed")];
        var line = $"{channel}, {Time(from)} to {Time(now)}: "
            + string.Join(", ", counts.Where(c => c.Count > 0).Select(c => $"{c.Count} {c.Name}"));
        if (answered > 0)
        {
            var seconds = (_took / answered).TotalSeconds.ToString("0.0", CultureInfo.InvariantCulture);
            List<string> breaks = InBreak ? [.. _breaks, $"{Time(_breakFrom)} (still on)"] : _breaks;
            line += $", {seconds} s an answer. "
                + (breaks.Count > 0 ? $"Would have muted {string.Join(", ", breaks)}" : "Would not have muted");
        }

        _show = _commercial = _unsure = _failed = 0;
        _took = TimeSpan.Zero;
        _breaks.Clear();
        return line + ".";
    }

    private static string Time(DateTime time) => time.ToString("h:mm:ss tt", CultureInfo.InvariantCulture);
}
