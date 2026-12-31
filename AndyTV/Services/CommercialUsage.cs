using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using AndyTV.Data.Services;

namespace AndyTV;

// What some checks used. ApiPrice is what they would have cost with an API key when a plan covered them, and Charged is what a
// key paid. Each is 0 when the AI didn't say.
sealed record CommercialUse(
    DateTime At,
    string Via,
    string Model,
    string Effort,
    int Checks,
    double Minutes,
    decimal ApiPrice,
    decimal Charged)
{
    // About what a week on Claude's Max 20x plan is worth at API prices, from how far a day's use moved its meter on
    // December 30, 2026.
    private const decimal Max20xWeek = 2300;

    private const string Unknown = "\u2013";

    [JsonIgnore]
    public string Time => Minutes < 1 ? "under 1 min" : Minutes < 60 ? $"{(int)Minutes} min" : $"{(int)Minutes / 60} h {(int)Minutes % 60} min";

    [JsonIgnore]
    public string Price => (ApiPrice + Charged) switch
    {
        0 => Unknown,
        < 0.01m => "under $0.01",
        var dollars => "$" + dollars.ToString("N2", CultureInfo.InvariantCulture),
    };

    [JsonIgnore]
    public string Share => (Charged, ApiPrice / Max20xWeek * 100) switch
    {
        ( > 0, _) => "paid",
        (_, 0) => Unknown,
        _ when !Via.StartsWith("claude-cli", StringComparison.Ordinal) => Unknown,
        (_, < 0.01m) => "under 0.01%",
        (_, var percent) => percent.ToString("0.00", CultureInfo.InvariantCulture) + "%",
    };
}

// What the checks for commercials used: a line in a file every few minutes, added up for Usage in the Commercial AI menu.
static class CommercialUsage
{
    private static readonly string FileName = LocalStorageProvider.PathFor("commercial_usage.jsonl");

    public static void Add(IEnumerable<CommercialUse> uses) =>
        File.AppendAllLines(FileName, Sum(uses).Select(use => JsonSerializer.Serialize(use)));

    public static List<CommercialUse> LastWeek() =>
        File.Exists(FileName) ? Read(File.ReadLines(FileName), DateTime.UtcNow.AddDays(-7)) : [];

    public static List<CommercialUse> Read(IEnumerable<string> lines, DateTime since) =>
        Sum(lines.Select(Parse).Where(use => use?.At >= since));

    // One for each AI and effort, the one that was on the longest first.
    public static List<CommercialUse> Sum(IEnumerable<CommercialUse> uses) =>
    [
        .. uses
            .GroupBy(use => (use.Via, use.Model, use.Effort))
            .Select(group => new CommercialUse(
                group.Max(use => use.At),
                group.Key.Via,
                group.Key.Model,
                group.Key.Effort,
                group.Sum(use => use.Checks),
                group.Sum(use => use.Minutes),
                group.Sum(use => use.ApiPrice),
                group.Sum(use => use.Charged)))
            .OrderByDescending(use => use.Minutes),
    ];

    // Null for a damaged line, such as one that was cut off when the PC lost power.
    private static CommercialUse Parse(string line)
    {
        try
        {
            return JsonSerializer.Deserialize<CommercialUse>(line);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
