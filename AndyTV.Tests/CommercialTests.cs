using AndyTV.Data.Services;

namespace AndyTV.Tests;

[TestClass]
public sealed class CommercialTests
{
    private static readonly DateTime Start = new(2026, 12, 30, 17, 0, 0);

    private readonly CommercialTracker _tracker = new("Fox News", Start);
    private DateTime _now = Start;

    // One answer every 3 seconds: s = show, c = commercial, u = unsure.
    private void Answer(string answers)
    {
        foreach (var letter in answers)
        {
            _now = _now.AddSeconds(3);
            var answer = letter switch
            {
                's' => CommercialAnswer.Show,
                'c' => CommercialAnswer.Commercial,
                _ => CommercialAnswer.Unsure,
            };
            _tracker.Add(answer, TimeSpan.FromSeconds(2), _now);
        }
    }

    [TestMethod]
    [DataRow("c", false, DisplayName = "One commercial answer isn't enough")]
    [DataRow("cc", true, DisplayName = "Two in a row start a break")]
    [DataRow("cscs", false, DisplayName = "Taking turns starts nothing")]
    [DataRow("cuc", true, DisplayName = "An unsure answer between two doesn't count")]
    [DataRow("ccsc", true, DisplayName = "One show answer doesn't end a break")]
    [DataRow("ccss", false, DisplayName = "Two in a row end it")]
    [DataRow("ccuuu", true, DisplayName = "Unsure answers don't end it")]
    public void ABreakFollowsTheAnswers(string answers, bool inBreak)
    {
        Answer(answers);
        Assert.AreEqual(inBreak, _tracker.InBreak);
    }

    [TestMethod]
    public void TheLineCountsTheAnswersAndSaysWhenItWouldHaveMuted()
    {
        Answer("scccuss");
        Assert.IsTrue(_tracker.AddFailure());
        Assert.IsFalse(_tracker.AddFailure());
        Assert.AreEqual(
            "Fox News, 5:00:00 PM to 5:00:30 PM: 3 show, 3 commercial, 1 unsure, 2 failed, 2.0 s an answer. "
                + "Would have muted 5:00:09 PM to 5:00:21 PM.",
            _tracker.TakeLine(Start.AddSeconds(30)));
    }

    [TestMethod]
    public void ABreakThatOutlastsALineIsFinishedInTheNext()
    {
        Answer("cc");
        Assert.AreEqual(
            "Fox News, 5:00:00 PM to 5:00:06 PM: 2 commercial, 2.0 s an answer. Would have muted 5:00:06 PM (still on).",
            _tracker.TakeLine(_now));
        Answer("css");
        Assert.AreEqual(
            "Fox News, 5:00:06 PM to 5:00:15 PM: 2 show, 1 commercial, 2.0 s an answer. Would have muted 5:00:06 PM to 5:00:15 PM.",
            _tracker.TakeLine(_now));
    }

    [TestMethod]
    public void ALineComesEveryFiveMinutesAndOnlyWhenSomethingWasChecked()
    {
        Assert.IsFalse(_tracker.IsLineDue(Start.AddMinutes(4.9)));
        Assert.IsTrue(_tracker.IsLineDue(Start.AddMinutes(5)));
        Assert.IsNull(_tracker.TakeLine(Start.AddMinutes(5)));
        Assert.IsFalse(_tracker.IsLineDue(Start.AddMinutes(6)));

        Assert.IsTrue(_tracker.AddFailure());
        Assert.AreEqual("Fox News, 5:05:00 PM to 5:10:00 PM: 1 failed.", _tracker.TakeLine(Start.AddMinutes(10)));
        // The next failure is the first one again.
        Assert.IsTrue(_tracker.AddFailure());
    }

    [TestMethod]
    [DataRow("show", CommercialAnswer.Show)]
    [DataRow("**Commercial.** The frame is an ad for a TV show.", CommercialAnswer.Commercial)]
    [DataRow("Unsure", CommercialAnswer.Unsure)]
    [DataRow("I can't tell from this.", CommercialAnswer.Unsure)]
    [DataRow("It shows a car.", CommercialAnswer.Unsure)]
    public void AnAnswerIsTheFirstOfTheThreeWords(string text, CommercialAnswer answer) =>
        Assert.AreEqual(answer, CommercialPrompt.Read(text));
}
