namespace AndyTV.Tests;

[TestClass]
public sealed class CommercialTests
{
    private static readonly DateTime Start = new(2026, 12, 30, 17, 0, 0);

    private CommercialTracker _tracker;
    private readonly List<string> _log = [];
    private DateTime _now = Start;

    // What AndyTV's sound is doing, as the player would have it.
    private bool _muted;

    public CommercialTests() => _tracker = new("Fox News", false, Start, muted => _muted = muted, _log.Add);

    // One answer after another, a second each unless said otherwise: s = show, c = commercial, u = unsure. When the channel's
    // own logo was asked for too: l = show with it, n = show without it, x = unsure without it.
    private void Answer(string answers, int seconds = 1)
    {
        foreach (var letter in answers)
        {
            _now = _now.AddSeconds(seconds);
            var answer = letter switch
            {
                's' or 'l' or 'n' => CommercialAnswer.Show,
                'c' => CommercialAnswer.Commercial,
                _ => CommercialAnswer.Unsure,
            };
            bool? logo = letter switch
            {
                'l' => true,
                'n' or 'x' => false,
                _ => null,
            };
            _tracker.Add(answer, logo, TimeSpan.FromSeconds(seconds), _now);
            _tracker.Tick(_now);
        }
    }

    private void Press(bool mute)
    {
        _muted = mute;
        _tracker.SetByYou(mute, _now);
    }

    // What the AI is told with the next picture.
    private string About() => CommercialPrompt.About("Fox News", _tracker.Last, _tracker.Muted);

    [TestMethod]
    [DataRow("cc", false, DisplayName = "Two commercial answers aren't enough")]
    [DataRow("ccc", true, DisplayName = "Three in a row mute")]
    [DataRow("ccscc", false, DisplayName = "A show answer in between starts the count again")]
    [DataRow("cucc", true, DisplayName = "An unsure one doesn't")]
    [DataRow("cccsss", true, DisplayName = "Two seconds of the show don't unmute")]
    [DataRow("cccssss", false, DisplayName = "Three do")]
    [DataRow("cccssscsss", true, DisplayName = "A commercial answer in between starts those again")]
    [DataRow("cccuuuuu", true, DisplayName = "Unsure answers don't unmute")]
    [DataRow("cccssssccc", true, DisplayName = "The next commercial is muted too")]
    public void TheSoundFollowsTheAnswers(string answers, bool muted)
    {
        Answer(answers);
        Assert.AreEqual(muted, _muted);
        Assert.AreEqual(muted, _tracker.Muted);
    }

    [TestMethod]
    public void AnAiThatTakesLongerNeedsFewerAnswersToUnmute()
    {
        Answer("ccc", 3);
        Assert.IsTrue(_muted);
        Answer("s", 3);
        Assert.IsTrue(_muted);
        Answer("s", 3);
        Assert.IsFalse(_muted);
    }

    [TestMethod]
    [DataRow(29, 3, false, DisplayName = "It can be a single ad, so 3 seconds of the show unmute it")]
    [DataRow(30, 9, true, DisplayName = "When there are more, it takes 10")]
    [DataRow(30, 10, false, DisplayName = "And no more than that")]
    [DataRow(119, 9, true, DisplayName = "That lasts until 2 minutes in")]
    [DataRow(120, 3, false, DisplayName = "When a break can be over, and it takes 3 again")]
    public void ABreakOfSeveralAdsIsHarderToLeaveAtFirst(int secondsIn, int secondsOfShow, bool muted)
    {
        Answer("sccc" + new string('c', secondsIn));
        Answer(new string('s', secondsOfShow + 1));
        Assert.AreEqual(muted, _muted);
    }

    [TestMethod]
    [DataRow("slll", false, DisplayName = "With the channel's logo on the screen, 3 seconds of the show unmute it")]
    [DataRow("snnn", true, DisplayName = "Without it they don't, as it can be an ad that looks like a show")]
    [DataRow("snnnnnnnnnnnnnn", true, DisplayName = "Nor do 14")]
    [DataRow("snnnnnnnnnnnnnnn", false, DisplayName = "15 do, as the logo can be missing for a while")]
    [DataRow("snlll", true, DisplayName = "The 3 seconds start once the logo is there")]
    [DataRow("snllll", false, DisplayName = "And are enough then")]
    [DataRow("sllxl", true, DisplayName = "A picture without it starts them again, even an unsure one")]
    public void AnAdThatLooksLikeAShowLacksTheChannelsLogo(string answers, bool muted)
    {
        Answer("sccc" + answers);
        Assert.AreEqual(muted, _muted);
    }

    [TestMethod]
    [DataRow("lllllllll", true, DisplayName = "The logo doesn't shorten it")]
    [DataRow("llllllllll", false, DisplayName = "But 10 seconds are still enough")]
    [DataRow("nnnnnnnnnnnnnn", true, DisplayName = "Without the logo it's 15 here too")]
    [DataRow("nnnnnnnnnnnnnnn", false, DisplayName = "And no more than that")]
    public void EarlyInALongBreakTheLogoIsNotEnough(string answers, bool muted)
    {
        Answer("sccc" + new string('c', 30) + "s" + answers);
        Assert.AreEqual(muted, _muted);
    }

    [TestMethod]
    public void AChannelThatHasNoLogoIsOnlyWaitedForOnce()
    {
        Answer("sccc");
        // A yes now and then can be another channel's, such as one whose show this is.
        Answer("snnlnnnnlnnnnnnl");
        Assert.IsFalse(_muted);

        Answer(new string('s', 60) + "ccc");
        Assert.IsTrue(_muted);
        Answer("snnn");
        Assert.IsFalse(_muted, "the show came back without one last time");

        Answer(new string('s', 60) + "cccslll" + new string('s', 60) + "ccc");
        Answer("snnn");
        Assert.IsTrue(_muted, "now it did have one");
    }

    [TestMethod]
    public void AnAdThatBroughtTheSoundBackSaysNothingAboutTheLogo()
    {
        Answer("sccc");
        Answer("snnnnnnnnnnnnnnn");
        Assert.IsFalse(_muted);
        Answer("ccc");
        Assert.IsTrue(_muted);
        Answer("snnn");
        Assert.IsTrue(_muted);
    }

    [TestMethod]
    public void ACommercialRightAfterTheShowCameBackIsTheSameBreak()
    {
        Answer("sccc" + new string('c', 120) + "ssss");
        Assert.IsFalse(_muted);
        Answer(new string('s', 30) + "ccc" + new string('c', 30));
        Assert.IsTrue(_muted);
        // So it isn't new again, and the show unmutes it as quickly as before.
        Answer("ssss");
        Assert.IsFalse(_muted);
    }

    [TestMethod]
    public void ItChecksMoreOftenOnlyWhileSomethingMayBeChanging()
    {
        Assert.AreEqual(2, Pace());
        Answer(new string('s', 60));
        Assert.AreEqual(2, Pace());
        Answer("c");
        Assert.AreEqual(1, Pace(), "a commercial may be starting");
        Answer("sssss");
        Assert.AreEqual(1, Pace(), "it still may");
        Answer("s");
        Assert.AreEqual(2, Pace(), "it was wrong");
        Answer("ccc" + new string('c', 120));
        Assert.AreEqual(3, Pace(), "in the break");
        Answer("s");
        Assert.AreEqual(1, Pace(), "the show may be back");
        Answer("ssssss");
        Assert.IsFalse(_muted);
        Assert.AreEqual(2, Pace(), "it is");

        double Pace() => _tracker.Pace(_now).TotalSeconds;
    }

    [TestMethod]
    [DataRow("", "Channel: Fox News", DisplayName = "Nothing about the first one")]
    [DataRow("sc", "Channel: Fox News. The picture before this one was a commercial.", DisplayName = "A commercial")]
    [DataRow("cs", "Channel: Fox News. The picture before this one was the program.", DisplayName = "The program")]
    [DataRow("cu", "Channel: Fox News. The picture before this one was a commercial.", DisplayName = "Unsure answers don't count")]
    public void TheAiIsToldWhatTheLastPictureWas(string answers, string about)
    {
        Answer(answers);
        Assert.AreEqual(about, About());
    }

    [TestMethod]
    [DataRow("sccs", false, DisplayName = "Not during the show, as it could mute a game with a banner under it")]
    [DataRow("sccc", false, DisplayName = "Not while the commercials go on")]
    [DataRow("scccs", true, DisplayName = "When the show may be back")]
    [DataRow("scccssss", false, DisplayName = "Not once it is")]
    public void TheAiIsRemindedOfTheTickerAndAskedForTheLogoBeforeTheSoundComesBack(string answers, bool reminded)
    {
        Answer(answers);
        Assert.AreEqual(reminded, About().Contains("ticker"));
        Assert.AreEqual(reminded, CommercialPrompt.AsksForLogo(_tracker.Last, _tracker.Muted));
    }

    [TestMethod]
    public void WhatYouMuteStaysMutedAndNothingIsAsked()
    {
        Answer("s");
        Assert.IsFalse(_tracker.MutedByYou);
        Press(mute: true);
        Assert.IsTrue(_tracker.MutedByYou);
        // Not even answers that were still on their way change that.
        Answer("sccccssss");
        Assert.IsTrue(_muted);
        Assert.IsFalse(_tracker.Muted);
        Press(mute: false);
        Assert.IsFalse(_tracker.MutedByYou);
    }

    [TestMethod]
    public void AChannelThatComesOnMutedStaysMuted()
    {
        _muted = true;
        _tracker = new("Fox News", true, Start, muted => _muted = muted, _log.Add);
        Assert.IsTrue(_tracker.MutedByYou);
        Answer("cccssss");
        Assert.IsTrue(_muted);
        Assert.IsEmpty(_log);
    }

    [TestMethod]
    public void YourMuteInTheMiddleOfACommercialStaysToo()
    {
        Answer("ccc");
        Press(mute: true);
        Answer("cssss");
        Assert.IsTrue(_muted);
        Assert.IsFalse(_tracker.Muted);
    }

    [TestMethod]
    public void WhenYouUnmuteItTheFirstAnswerDecides()
    {
        Answer("sccc" + new string('c', 40));
        Press(mute: true);
        Press(mute: false);
        Assert.IsFalse(_muted);
        Answer("uc");
        Assert.IsTrue(_muted);
        // It's still the same break, so it takes 10 seconds of the show to leave it.
        Answer(new string('s', 10));
        Assert.IsTrue(_muted);
        Answer("s");
        Assert.IsFalse(_muted);
    }

    [TestMethod]
    [DataRow("sc", false, DisplayName = "When that was the show, one more isn't enough")]
    [DataRow("scc", true, DisplayName = "But two in a row are")]
    [DataRow("sssssssscc", false, DisplayName = "10 seconds after your unmute it takes three again")]
    [DataRow("ssssssssccc", true, DisplayName = "As before")]
    public void ItStaysQuickForAWhile(string answers, bool muted)
    {
        Answer("scc");
        Press(mute: true);
        Press(mute: false);
        Answer(answers);
        Assert.AreEqual(muted, _muted);
    }

    [TestMethod]
    public void AfterYouUnmuteItChecksWithoutWaiting()
    {
        Answer("s");
        Press(mute: true);
        Press(mute: false);
        Assert.AreEqual(1, _tracker.Pace(_now).TotalSeconds);
        Answer(new string('s', 9));
        Assert.AreEqual(1, _tracker.Pace(_now).TotalSeconds);
        Answer("s");
        Assert.AreEqual(2, _tracker.Pace(_now).TotalSeconds);
    }

    [TestMethod]
    public void TheAiIsNotToldWhatWasOnBeforeYourMute()
    {
        Answer("ccc");
        Press(mute: true);
        _now = _now.AddMinutes(10);
        Press(mute: false);
        Assert.AreEqual("Channel: Fox News", About());
    }

    [TestMethod]
    public void TheSoundComesBackWhenTheAnswersStop()
    {
        Answer("ccc");
        _tracker.Tick(_now.AddSeconds(19));
        Assert.IsTrue(_muted);
        _tracker.Tick(_now.AddSeconds(20));
        Assert.IsFalse(_muted);

        _now = _now.AddSeconds(60);
        Answer("cc");
        Assert.IsFalse(_muted);
        Answer("c");
        Assert.IsTrue(_muted);
    }

    [TestMethod]
    public void AClickRightAfterAMuteWasMeantToMuteToo()
    {
        Assert.IsFalse(_tracker.JustChanged(_now));
        Answer("ccc");
        Assert.IsTrue(_tracker.JustChanged(_now.AddSeconds(0.9)));
        Assert.IsFalse(_tracker.JustChanged(_now.AddSeconds(1)));
        Answer("ssss");
        Assert.IsTrue(_tracker.JustChanged(_now));
    }

    [TestMethod]
    public void EveryMuteIsLoggedWithWhoDidIt()
    {
        Answer("cccssss");
        Answer("ccc");
        Press(mute: true);
        _tracker.Tick(_now.AddSeconds(20));
        Press(mute: false);
        Assert.AreEqual(
            """
            Muted Fox News at 5:00:03 PM
            Unmuted Fox News at 5:00:07 PM, after 4 s
            Muted Fox News at 5:00:10 PM
            You muted Fox News at 5:00:10 PM, after 0 s
            You unmuted Fox News at 5:00:10 PM
            """.ReplaceLineEndings("\n"),
            string.Join('\n', _log));
    }

    [TestMethod]
    public void TheLineAddsUpEverythingSinceTheChannelCameOn()
    {
        Answer("succc");
        Assert.IsTrue(_tracker.AddFailure());
        Assert.IsFalse(_tracker.AddFailure());
        _now = _now.AddSeconds(65);
        Assert.AreEqual(
            "Fox News, 5:00:00 PM to 5:01:10 PM: 5 answered (1 show, 3 commercial, 1 unsure), 2 failed, 1.0 s an answer. "
                + "Muted once, for 1 min 5 s.",
            _tracker.TakeLine(_now));

        Press(mute: true);
        Press(mute: false);
        Answer("ss");
        Assert.AreEqual(
            "Fox News, 5:00:00 PM to 5:01:12 PM: 7 answered (3 show, 3 commercial, 1 unsure), 2 failed, 1.0 s an answer. "
                + "Muted once, for 1 min 5 s.",
            _tracker.TakeLine(_now));
    }

    [TestMethod]
    public void ALineComesEveryFiveMinutesEvenWhenNothingCouldBeChecked()
    {
        Assert.IsFalse(_tracker.IsLineDue(Start.AddMinutes(4.9)));
        Assert.IsTrue(_tracker.IsLineDue(Start.AddMinutes(5)));
        Assert.AreEqual(
            "Fox News, 5:00:00 PM to 5:05:00 PM: 0 answered (0 show, 0 commercial, 0 unsure), 0 failed. Nothing muted.",
            _tracker.TakeLine(Start.AddMinutes(5)));
        Assert.IsFalse(_tracker.IsLineDue(Start.AddMinutes(9.9)));
    }

    [TestMethod]
    public void NoLineComesWhileYouHaveItMuted()
    {
        Press(mute: true);
        Assert.IsFalse(_tracker.IsLineDue(Start.AddMinutes(5)));
        Press(mute: false);
        Assert.IsTrue(_tracker.IsLineDue(Start.AddMinutes(5)));
    }

    [TestMethod]
    public void AChannelYouLeaveEarlyGetsALineOnlyIfItWasChecked()
    {
        Assert.IsNull(_tracker.TakeLine(Start.AddSeconds(2)));

        Assert.IsTrue(_tracker.AddFailure());
        Assert.IsFalse(_tracker.AddFailure());
        Assert.AreEqual(
            "Fox News, 5:00:00 PM to 5:01:00 PM: 0 answered (0 show, 0 commercial, 0 unsure), 2 failed. Nothing muted.",
            _tracker.TakeLine(Start.AddMinutes(1)));
        // The next failure is the first one again.
        Assert.IsTrue(_tracker.AddFailure());
    }

    [TestMethod]
    [DataRow("show", nameof(CommercialAnswer.Show))]
    [DataRow("**Commercial.** The frame is an ad for a TV show.", nameof(CommercialAnswer.Commercial))]
    [DataRow("Unsure", nameof(CommercialAnswer.Unsure))]
    [DataRow("I can't tell from this.", nameof(CommercialAnswer.Unsure))]
    [DataRow("It shows a car.", nameof(CommercialAnswer.Unsure))]
    [DataRow("show, yes", nameof(CommercialAnswer.Show))]
    public void AnAnswerIsTheFirstOfTheThreeWords(string text, string answer) =>
        Assert.AreEqual(answer, CommercialPrompt.Read(text).ToString());

    [TestMethod]
    [DataRow("show yes", true)]
    [DataRow("Show, no", false)]
    [DataRow("**Commercial** **No**", false)]
    [DataRow("show", null)]
    [DataRow("Show. Nothing is known about a logo.", null)]
    public void TheLogoIsTheYesOrNo(string text, bool? logo) => Assert.AreEqual(logo, CommercialPrompt.ReadLogo(text));
}
