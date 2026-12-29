using System.Net;
using System.Text.RegularExpressions;
using AndyTV.Watchlist.Models;

namespace AndyTV.Watchlist.Services;

public sealed record SocialCard(string Name, string Html, int Width = 1080, int Height = 1350);

// The social cards, as pages for Cloudflare to capture. Top Pick and Game Plan have the edition's illustrations: they lead the
// Instagram carousel, and go wide on X. The lists are only Instagram's.
public static partial class SocialCardRenderer
{
    // Rows that fit on a list card.
    private const int Rows = 10;

    private static readonly string Template = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "assets", "templates", "card.html"));

    // The No. 1 game under its illustration, or null without one.
    public static SocialCard TopPick(SiteEdition edition, WatchlistKind kind, bool wide = false)
    {
        if (edition.Art?.Top is not { } art)
        {
            return null;
        }

        var game = edition.Watchlist.BestWatches[0];
        var e = edition.Events.FindGame(game.Matchup, game.StartTimeIso);
        var name = SportsFormat.Headline(e);
        var city = e is { NeutralSite: true, Note: { } note } ? note.Split(" · ")[^1] : "";
        var network = SportsFormat.Networks(game.Network).FirstOrDefault();
        return Illustrated(
            "top-pick",
            art,
            $"""
            <p class="eyebrow">{Icons.Trophy}Top pick</p>
            <div class="fit">
            <h1>{Versus(SportsFormat.ShortName(game, edition.Events))}</h1>
            <h2>{Enc(name.Length > 0 ? name : SportsFormat.LeagueName(game.Sport, game.League))}</h2>
            {(city.Length > 0 && !wide ? $"<p>{Enc(city)}</p>" : "")}
            <h3>{Enc(SportsFormat.Time(game.StartTimeIso, kind))}{(network is null ? "" : $" <i>·</i> {Enc(network)}")}</h3>
            </div>
            """,
            edition,
            kind,
            wide,
            1
        );
    }

    // The Game Plan's headline, its four biggest games and its closing advice over the other illustration, or null without one.
    public static SocialCard GamePlan(SiteEdition edition, WatchlistKind kind, bool wide = false)
    {
        if (edition.Art?.Plan is not { } art)
        {
            return null;
        }

        var plan = edition.Watchlist.WatchPlan;
        var steps = SportsFormat.WatchPlanSteps(edition.Watchlist).DistinctBy(step => step.Game.Rank).OrderBy(step => step.Game.Rank).Take(4).OrderBy(step => step.Time).Select(step =>
            $"""<li{Best(step.Game)}><time>{Time(step.Time, kind)}</time><b>{Enc(SportsFormat.InWords(SportsFormat.ShortName(step.Game, edition.Events)))}</b></li>""");
        var headline = string.IsNullOrWhiteSpace(plan.Headline) ? $"{SportsFormat.Period(kind)}’s watch plan" : plan.Headline.Trim();
        var advice = string.IsNullOrWhiteSpace(plan.Summary) ? "" : $"""<p class="advice fit">{Enc(SportsFormat.LastSentence(plan.Summary.Trim()))}</p>""";
        return Illustrated(
            "game-plan",
            art,
            $"""
            <p class="eyebrow">{Icons.Tv}Game plan<small>All times ET</small></p>
            <div class="fit"><h1>{Enc(headline)}</h1><ol class="lineup">{string.Concat(steps)}</ol></div>
            {advice}
            """,
            edition,
            kind,
            wide,
            edition.Art.Top is null ? 1 : 2
        );
    }

    // The Top 20 by rank, ten to a card, the same by time, and the watch plan. The illustrated cards come first.
    public static IEnumerable<SocialCard> Lists(SiteEdition edition, WatchlistKind kind)
    {
        var games = edition.Watchlist.BestWatches;
        var number = ArtCount(edition);

        SocialCard List(string name, string icon, string title, string note, string body)
        {
            number++;
            return new(
                $"{number:00}-{name}",
                Page("list", $"""<p class="eyebrow">{icon}{title}<small>{note}</small></p>{body}""", "", edition, kind, number)
            );
        }

        IEnumerable<SocialCard> Split(string name, string icon, string title, IEnumerable<WatchlistGame> source, Func<WatchlistGame, string> row, string cssClass) =>
            source.Chunk(Rows).Select((part, i) =>
            {
                var first = (i * Rows) + 1;
                return List($"{name}-{first}", icon, title, $"{first}–{first + part.Length - 1} · All times ET", Ordered(cssClass, part.Select(row)));
            });

        return
        [
            .. Split("top", Icons.Trophy, $"Top {games.Count} {SportsFormat.Period(kind)}", games, Ranked, "ranks"),
            .. Split("timeline", Icons.Clock, $"Top {games.Count} timeline", games.OrderBy(game => game.StartTimeIso), Timed, "times"),
            List("watch-plan", Icons.Tv, "Watch plan", "All times ET", WatchPlan()),
        ];

        string Ranked(WatchlistGame game) =>
            $"""<li><b class="rank">{game.Rank}</b><div><h4>{Name(game)}</h4><p>{League(game)}{Odds(game)}</p></div><time>{Time(game.StartTimeIso, kind)}</time></li>""";

        string Timed(WatchlistGame game) =>
            $"""<li{Best(game)}><time>{Time(game.StartTimeIso, kind)}</time><div><h4>{Name(game)}</h4><p>{League(game)}{Network(game)}</p></div><b class="badge">#{game.Rank}</b></li>""";

        // Room for two lines of each step and five of the summary: the sentences that fit, not all of the site's.
        string WatchPlan()
        {
            var steps = SportsFormat.WatchPlanSteps(edition.Watchlist).Select(step =>
                $"""<li{Best(step.Game)}><time>{Time(step.Time, kind)}</time><div><h4>{Name(step.Game)}</h4><p class="copy">{Enc(SportsFormat.FirstSentences(step.Instruction, 170))}</p></div></li>""");
            var summary = edition.Watchlist.WatchPlan.Summary;
            var callout = string.IsNullOrWhiteSpace(summary)
                ? ""
                : $"""<p class="callout">{Enc(SportsFormat.FirstSentences(summary.Trim(), 480))}</p>""";
            return $"{Ordered("times plan", steps)}{callout}";
        }

        // A matchup too long for its row takes ESPN's short team names.
        string Name(WatchlistGame game) =>
            Enc(game.Matchup.Length <= 40 ? game.Matchup : edition.Events.FindGame(game.Matchup, game.StartTimeIso)?.ShortMatchup ?? game.Matchup);
    }

    private static SocialCard Illustrated(string name, string art, string body, SiteEdition edition, WatchlistKind kind, bool wide, int number)
    {
        var html = Page($"art {name}{(wide ? " wide" : "")}", body, $"""<img src="{Enc(art)}">""", edition, kind, number);
        return wide ? new(name, html, 1600, 900) : new($"{number:00}-{name}", html);
    }

    private static string Page(string cssClass, string body, string art, SiteEdition edition, WatchlistKind kind, int number) =>
        Template
            .Replace("{{CLASS}}", cssClass)
            .Replace("{{ICONS}}", Icons.Sprite)
            .Replace("{{LOGO}}", Icons.Logo)
            .Replace("{{DATE}}", SportsFormat.Dates(kind, edition.TargetDate, "ddd / MMM d"))
            .Replace("{{ART}}", art)
            .Replace("{{NUMBER}}", $"{number:00} / {ArtCount(edition) + ListCount(edition):00}")
            .Replace("{{BODY}}", body);

    private static int ArtCount(SiteEdition edition) => (edition.Art?.Top is null ? 0 : 1) + (edition.Art?.Plan is null ? 0 : 1);

    // Both lists of games, and the watch plan.
    private static int ListCount(SiteEdition edition) => (2 * ((edition.Watchlist.BestWatches.Count + Rows - 1) / Rows)) + 1;

    private static string Ordered(string cssClass, IEnumerable<string> rows) => $"""<ol class="rows {cssClass}">{string.Concat(rows)}</ol>""";

    // The No. 1 game's row is gold.
    private static string Best(WatchlistGame game) => game.Rank == 1 ? " class=\"best\"" : "";

    // "9:00" with a smaller "PM", and over it the day on a weekend.
    private static string Time(DateTimeOffset value, WatchlistKind kind)
    {
        var day = kind == WatchlistKind.Weekend ? $"<small class=\"day\">{SportsFormat.Day(value)}</small>" : "";
        return $"{day}{SportsFormat.TimeNoZone(value).Replace(" ", " <small>")}</small>";
    }

    private static string League(WatchlistGame game) => $"{Icons.Sport(game.Sport)}{Enc(SportsFormat.LeagueName(game.Sport, game.League))}";

    private static string Odds(WatchlistGame game) => SportsFormat.Odds(game) is { Length: > 0 } odds ? $" <i>·</i> {Enc(odds)}" : "";

    private static string Network(WatchlistGame game) =>
        SportsFormat.Networks(game.Network) is [var network, ..] ? $""" <i>·</i> <span class="net">{Enc(network)}</span>""" : "";

    // "Houston vs Oregon" with a gold "vs", which starts the second line when both don't fit on one.
    private static string Versus(string matchup)
    {
        var teams = Between().Split(Enc(matchup), 2);
        return teams.Length < 3 ? teams[0] : $"<span>{teams[0]}</span> <span><i>{(teams[1] == "@" ? "at" : teams[1])}</i> {teams[2]}</span>";
    }

    [GeneratedRegex(" (@|vs) ")]
    private static partial Regex Between();

    private static string Enc(string value) => WebUtility.HtmlEncode(value);
}
