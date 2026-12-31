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
    // The part AI Settings lets you edit.
    public const string Default = """
        This is one frame from a TV channel. Is the channel showing its program or a commercial?
        commercial: any ad, including promos for other shows, or a notice that the channel is in a commercial break.
        show: anything else, including replays, halftime and studio segments, also with a banner over it that says what's coming up.
        unsure: you can't tell, such as a black screen.
        """;

    // Kept apart from the editable part, so an edit can't break how answers are read.
    public const string AnswerFormat = "Answer with one word: show, commercial or unsure.";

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

    // The first of the three words, since a model can add punctuation or a reason. An answer without one is unsure.
    public static CommercialAnswer Read(string answer) =>
        Enum.TryParse<CommercialAnswer>(AnswerRegex().Match(answer).Value, ignoreCase: true, out var read)
            ? read
            : CommercialAnswer.Unsure;

    [GeneratedRegex(@"\b(?:show|commercial|unsure)\b", RegexOptions.IgnoreCase)]
    private static partial Regex AnswerRegex();
}
