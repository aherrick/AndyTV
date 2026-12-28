namespace AndyTV.Watchlist.Models;

// One schedule candidate from the sports feeds. Single-name events (racing, golf, tennis, UFC, boxing) use EventName
// with null team fields; a null StartTimeIso means the model researches the time.
public sealed record SportsEvent(
    string Sport,
    string League,
    string HomeTeam,
    string AwayTeam,
    DateTimeOffset? StartTimeIso
)
{
    public string EventName { get; init; }

    public string Network { get; init; }

    public Betting Betting { get; init; }

    // ESPN's team abbreviations (e.g. "BAL"), so the odds can name the spread favorite; null outside ESPN team boards.
    public string AwayAbbr { get; init; }
    public string HomeAbbr { get; init; }

    // ESPN's short team names (e.g. "Blue Jackets"), so a matchup fits the site's sidebar; null outside ESPN team boards,
    // for schools (their names are short already) and in editions saved before these were kept.
    public string AwayShort { get; init; }
    public string HomeShort { get; init; }

    // A school's full team name (e.g. "Arizona Wildcats"), for the Plan's headings; null for every other team (their
    // names are full already) and in editions saved before these were kept.
    public string AwayFull { get; init; }
    public string HomeFull { get; init; }

    // Event name or round, series state and a neutral site's city, e.g. "ALDS - Game 5 · Series tied 2-2" or
    // "Pop-Tarts Bowl · Orlando, FL".
    public string Note { get; init; }

    public bool NeutralSite { get; init; }

    public string Matchup => EventName ?? Versus(AwayTeam, HomeTeam);

    // "Oilers @ Blue Jackets"; the same as Matchup without short names.
    public string ShortMatchup => EventName ?? Versus(AwayShort ?? AwayTeam, HomeShort ?? HomeTeam);

    // "Duke Blue Devils vs #16 Arizona Wildcats"; the same as Matchup without full names.
    public string FullMatchup => EventName ?? Versus(AwayFull ?? AwayTeam, HomeFull ?? HomeTeam);

    private string Versus(string away, string home) => $"{away} {(NeutralSite ? "vs" : "@")} {home}";

    // This event with a fresher feed's odds and abbreviations for it.
    public SportsEvent WithOddsFrom(SportsEvent fresh) =>
        this with { Betting = fresh.Betting, AwayAbbr = fresh.AwayAbbr, HomeAbbr = fresh.HomeAbbr };
}
