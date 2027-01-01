using System.Text.RegularExpressions;

namespace AndyTV;

enum CommercialAnswer
{
    Unsure,
    Show,
    Commercial,
}

// What the AI is asked about a picture of the channel, and how its answer is read.
static partial class CommercialPrompt
{
    // The part AI Settings lets you edit. "Returns in 2:27" is what ESPN's ticker says during ads, which look like the show
    // with that ticker on. Naming the ticker here too made a game with a banner under it a commercial now and then.
    public const string Default = """
        This is one frame from a TV channel. Is the channel showing its program or a commercial?
        commercial: any ad, including promos for other shows, or a notice that the channel is in a commercial break, such as "returns in 2:27".
        show: anything else, including replays, halftime and studio segments, also with a banner over it that says what's coming up.
        unsure: you can't tell, such as a black screen.
        """;

    // Kept apart from the editable part, so an edit can't break how answers are read.
    private const string OneWord = "Answer with one word: show, commercial or unsure.";

    // Some ads look just like the show, but the channel's own logo isn't on them. An advertiser's can be, even in the same
    // corner.
    private const string TwoWords =
        "Answer with two words. First: show, commercial or unsure. Second: yes if the channel's own logo, ticker, banner or"
        + " score is on the screen, no if there's none or only an advertiser's.";

    // A sports channel's ticker keeps saying what's coming up during a break, such as under its own promos, and that looks
    // like the show. So the AI is reminded of it before the sound comes back. During the show it isn't, since it would now
    // and then take a game with a banner under it for a commercial.
    private const string Ticker =
        " A commercial can also have a ticker along the bottom that says what's coming up,"
        + " but a banner in a corner is only on during the show.";

    // Added to the question: the channel, and what the last picture was. That helps with an ad that looks like a show, since
    // a break usually goes on.
    public static string About(string channel, CommercialAnswer last, bool muted) =>
        $"Channel: {channel}"
        + last switch
        {
            CommercialAnswer.Commercial => ". The picture before this one was a commercial.",
            CommercialAnswer.Show => $". The picture before this one was the program.{(muted ? Ticker : "")}",
            _ => "",
        };

    // Only before the sound comes back, so it can't cause a wrong mute.
    public static bool AsksForLogo(CommercialAnswer last, bool muted) => muted && last == CommercialAnswer.Show;

    public static string AnswerFormat(bool withLogo) => withLogo ? TwoWords : OneWord;

    // The first of the three words, since a model can add punctuation or a reason. An answer without one is unsure.
    public static CommercialAnswer Read(string answer) =>
        Enum.TryParse<CommercialAnswer>(AnswerRegex().Match(answer).Value, ignoreCase: true, out var read)
            ? read
            : CommercialAnswer.Unsure;

    // Whether the channel's own logo is on the screen, or null when the answer doesn't say.
    public static bool? ReadLogo(string answer) =>
        LogoRegex().Match(answer).Value.ToLowerInvariant() switch
        {
            "yes" => true,
            "no" => false,
            _ => null,
        };

    [GeneratedRegex(@"\b(?:show|commercial|unsure)\b", RegexOptions.IgnoreCase)]
    private static partial Regex AnswerRegex();

    [GeneratedRegex(@"\b(?:yes|no)\b", RegexOptions.IgnoreCase)]
    private static partial Regex LogoRegex();
}
