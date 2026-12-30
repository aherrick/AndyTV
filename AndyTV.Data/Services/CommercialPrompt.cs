using System.Text.RegularExpressions;

namespace AndyTV.Data.Services;

public enum CommercialAnswer
{
    Unsure,
    Show,
    Commercial,
}

// What the AI is asked about a picture of the channel, and how its answer is read.
public static partial class CommercialPrompt
{
    // The part AI Settings lets you edit.
    public const string Default = """
        This is one frame from a TV channel. Is the channel showing its program or a commercial?
        commercial: any ad, including promos for other shows.
        show: anything else, including replays, halftime and studio segments.
        unsure: you can't tell, such as a black screen.
        """;

    // Kept apart from the editable part, so an edit can't break how answers are read.
    public const string AnswerFormat = "Answer with one word: show, commercial or unsure.";

    // The first of the three words, since a model can add punctuation or a reason. An answer without one is unsure.
    public static CommercialAnswer Read(string answer) =>
        Enum.TryParse<CommercialAnswer>(AnswerRegex().Match(answer).Value, ignoreCase: true, out var read)
            ? read
            : CommercialAnswer.Unsure;

    [GeneratedRegex(@"\b(?:show|commercial|unsure)\b", RegexOptions.IgnoreCase)]
    private static partial Regex AnswerRegex();
}
