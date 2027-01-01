using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using AndyTV.Watchlist.Models;

namespace AndyTV.Watchlist.Services;

// Renders the site's pages as static HTML: the homepage, one archived copy per date, the archive hub, the About,
// Contact and Privacy pages, and the sitemap.
// app.js only switches panels, filters and folds lists, and keeps Timeline and Plan on the clock.
public static partial class SitePageRenderer
{
    private const string Site = "https://andytv.today";

    // Google tag (GTM-KDDH6L6Z), which sends to the GA4 stream; must be first in <head>, once per page.
    // EEA/UK/CH visitors stay denied (there's no consent banner), so GA4 gets only cookieless pings from them.
    private const string GoogleTag = """
        <script async src="https://www.googletagmanager.com/gtm.js?id=GTM-KDDH6L6Z"></script>
        <script>
        window.dataLayer = window.dataLayer || [];
        function gtag(){dataLayer.push(arguments);}
        gtag('consent', 'default', {ad_storage: 'denied', ad_user_data: 'denied', ad_personalization: 'denied', analytics_storage: 'denied', region: ['AT','BE','BG','HR','CY','CZ','DK','EE','FI','FR','DE','GR','HU','IE','IT','LV','LT','LU','MT','NL','PL','PT','RO','SK','SI','ES','SE','IS','LI','NO','GB','CH']});
        gtag('js', new Date());
        </script>
        """;

    private static readonly string Script = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "assets", "site", "app.js"));

    // Every list of sports is in this order, so a filter stays where it was from one view to the next.
    private static readonly string[] SportOrder = ["Basketball", "Hockey", "Football", "Soccer", "Baseball", "Tennis", "Golf", "Racing", "MMA", "Boxing"];

    // The leagues that come first at a start time, after the games we ranked.
    private static readonly string[] MajorLeagues =
    [
        "NFL", "NBA", "MLB", "NHL", "College Football", "FIFA World Cup", "UEFA Champions League", "Premier League", "WNBA",
        "UFC", "Formula 1", "NASCAR Cup Series", "PGA Tour",
    ];

    // The illustrations that came with the redesign, for the days before editions had their own.
    private static readonly Dictionary<DateOnly, SiteArt> FirstArt = new()
    {
        [new(2026, 12, 27)] = new(null, "/img/art/2026-12-27-plan.webp"),
        [new(2026, 12, 28)] = new("/img/art/2026-12-28-top.webp", "/img/art/2026-12-28-plan.webp"),
        [new(2026, 12, 29)] = new("/img/art/2026-12-29-top.webp", "/img/art/2026-12-29-plan.webp"),
    };

    // The homepage, or with nav the archived copy of daily's date: same body, plus a dated head and prev/next links.
    // Only the homepage passes upcoming, since an archived page's next days are long gone.
    public static string Render(SiteEdition daily, SiteEdition weekend, ArchiveNav nav = null, (DateOnly Day, List<SportsEvent> Events)[] upcoming = null)
    {
        var games = daily.Watchlist.BestWatches;
        List<WatchlistGame> all = [.. games, .. weekend?.Watchlist.BestWatches ?? []];
        var art = daily.Art ?? FirstArt.GetValueOrDefault(daily.TargetDate);
        var schedule = Schedule(daily.Events, games);
        List<string> tabs = [Tab("top", "Top", Icons.Trophy), Tab("timeline", "Timeline", Icons.Clock), Tab("plan", "Plan", Icons.Tv)];
        List<string> panels =
        [
            TopPanel("top", daily, WatchlistKind.Daily, all, Art(art?.Top, "eager")),
            SchedulePanel(
                "timeline",
                [new(daily.TargetDate, "", schedule)],
                "No TV listed",
                views: Views("timeline", ("top", $"Top {games.Count}"), ("all", $"All {schedule.Count}"))
            ),
            Panel("plan", Plan(daily, Art(art?.Plan))),
        ];

        if (weekend is not null)
        {
            var views = Views("weekend", ("top", "Top"), ("timeline", "Timeline"), ("all", "All"));
            tabs.Add(Tab("weekend", "Weekend", Icons.Calendar));
            panels.AddRange(
            [
                TopPanel("weekend:top", weekend, WatchlistKind.Weekend, all, Art(weekend.Art?.Top), views),
                SchedulePanel("weekend", WeekendDays(weekend), "No TV listed", views),
            ]);
        }

        // Short on a weekend, whose two days have to fit across a phone.
        var date = Swap(
            SportsFormat.Dates(WatchlistKind.Daily, daily.TargetDate),
            weekend is null ? null : SportsFormat.Dates(WatchlistKind.Weekend, weekend.TargetDate, "ddd, MMM d")
        );
        if (upcoming is not null)
        {
            tabs.Add(Tab("upcoming", "Upcoming", Icons.CalendarClock));
            panels.Add(UpcomingPanel(upcoming));
            // app.js puts the open day here.
            date = $"""<span class="not-upcoming">{date}</span><span class="upcoming-only">{LongDate(upcoming[0].Day)}</span>""";
        }
        date = $"""<div class="site-date"><h1>{date}</h1><p class="note">All times ET</p>{(nav is null ? "" : ArchiveLinks(daily.TargetDate, nav))}</div>""";
        var updated = Swap(Updated(daily), weekend is null ? null : Updated(weekend));
        var day = daily.TargetDate.ToString("dddd, MMMM d, yyyy", CultureInfo.InvariantCulture);
        var head = nav is null
            ? Head("AndyTV Watchlist — Best Sports Today", "The best sports to watch today, ranked daily by AndyTV.", "/")
            : Head(
                $"Best Sports on TV for {day} — AndyTV Watchlist",
                $"The best sports to watch on {day}, ranked by AndyTV: {string.Join(", ", games.Take(3).Select(game => game.Matchup))}.",
                ArchivePath(daily.TargetDate)
            );
        var share = $"""
            <button class="control-btn" id="share-btn" type="button" aria-label="Share" title="Share">{Icons.Share}</button>
            <button class="control-btn" id="install-btn" type="button" aria-label="Add to Home Screen" title="Add to Home Screen" hidden>{Icons.Download}</button>
            """;
        var effects = $"""<button class="control-btn" id="fx-toggle" type="button" aria-label="Pause or resume effects" title="Pause or resume effects" aria-pressed="false" hidden>{Icons.Pause}{Icons.Play}</button>""";

        return $$"""
            <!DOCTYPE html>
            <html lang="en">
            {{head}}
            <body data-path="{{ArchivePath(daily.TargetDate)}}"{{(nav is null ? "" : " data-archived")}}>
            {{Icons.Sprite}}
            {{Header(date, share, effects)}}
            <nav class="tabs" aria-label="Watchlist sections"><div>{{string.Concat(tabs)}}</div></nav>
            <main class="wrap">{{string.Concat(panels)}}<p class="list-updated">{{updated}}</p></main>
            {{Footer()}}
            <link rel="stylesheet" href="https://cdn.jsdelivr.net/npm/pwa-add-to-homescreen@4.4.0/dist/add-to-homescreen.min.css">
            <script defer src="https://cdn.jsdelivr.net/npm/pwa-add-to-homescreen@4.4.0/dist/add-to-homescreen.min.js"></script>
            <script>{{Script}}</script>
            <script src="https://cdn.jsdelivr.net/gh/aherrick/andy-fx@1/andy-fx.min.js"></script>
            <script>
            const fx = new AndyFX({ intensity: 'subtle' }).start();
            const fxToggle = document.getElementById('fx-toggle');
            // Show only on a holiday and when reduce-motion isn't pausing it (paused without opting out).
            fxToggle.hidden = AndyFX.detectTheme() === 'off' || (fx.paused && !fx.optedOut);
            fxToggle.ariaPressed = fx.optedOut;
            fxToggle.onclick = () => fxToggle.ariaPressed = (fx.optedOut ? fx.optIn() : fx.optOut()).optedOut;
            </script>
            </body>
            </html>
            """;
    }

    // The archive hub (/archive/), or with year (and month) a year or month page (/2026/, /2026/11/):
    // its days newest first, grouped under month headings that link to each month's page.
    public static string RenderArchive(List<SiteEdition> dailies, int? year = null, int? month = null)
    {
        var months = dailies
            .Where(edition => (year is null || edition.TargetDate.Year == year) && (month is null || edition.TargetDate.Month == month))
            .OrderByDescending(edition => edition.TargetDate)
            .GroupBy(edition => MonthPath(edition.TargetDate))
            .Select(group =>
            {
                var heading = month is null ? $"""<h2><a href="{group.Key}">{MonthName(group.First().TargetDate)}</a></h2>""" : "";
                return $"""{heading}<ul>{string.Concat(group.Select(ArchiveDay))}</ul>""";
            });

        const string Archive = """ › <a href="/archive/">Archive</a>""";
        var first = new DateOnly(year ?? 1, month ?? 1, 1);
        var (title, path, crumbs) = (year, month) switch
        {
            (null, _) => ("Archive", "/archive/", ""),
            (_, null) => ($"{year}", $"/{year}/", Archive),
            _ => (MonthName(first), MonthPath(first), $"""{Archive} › <a href="/{year}/">{year}</a>"""),
        };
        var head = year is null ? "AndyTV Watchlist Archive — Past Daily Sports Picks" : $"Best Sports on TV in {title} — AndyTV Watchlist Archive";
        var description = year is null
            ? "Every past AndyTV Watchlist: the best sports to watch, day by day."
            : $"Every AndyTV Watchlist from {title}: the best sports to watch, day by day.";

        return PlainPage(
            Head(head, description, path),
            $"""
            <p><a href="/">AndyTV Watchlist</a>{crumbs}</p>
            <h1>{title}</h1>
            {string.Concat(months)}
            """
        );
    }

    // About, Contact and Privacy: their content (assets/site/pages) in the head and footer every page shares,
    // saved as about.html etc. and served at /about.
    private static readonly (string Name, string Title, string Description)[] Pages =
    [
        ("about", "About AndyTV Watchlist", "How AndyTV Watchlist picks and ranks the best sports to watch each day."),
        ("contact", "Contact AndyTV Watchlist", "Questions, feedback or corrections for AndyTV Watchlist."),
        ("privacy", "Privacy Policy — AndyTV Watchlist", "What AndyTV Watchlist collects, how it uses analytics and cookies, and how to reach us."),
    ];

    public static IEnumerable<(string File, string Html)> RenderPages() =>
        Pages.Select(page => (
            $"{page.Name}.html",
            PlainPage(
                Head(page.Title, page.Description, $"/{page.Name}"),
                File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "assets", "site", "pages", $"{page.Name}.html"))
            )
        ));

    public static string RenderSitemap(List<SiteEdition> dailies)
    {
        var dates = dailies.ConvertAll(edition => edition.TargetDate);
        string[] paths =
        [
            "/", "/archive/", "/about", "/contact", "/privacy",
            .. dates.Select(date => $"/{date.Year}/").Distinct(),
            .. dates.Select(MonthPath).Distinct(),
            .. dates.Select(ArchivePath),
        ];
        return $"""
            <?xml version="1.0" encoding="UTF-8"?>
            <urlset xmlns="http://www.sitemaps.org/schemas/sitemap/0.9">
            {string.Concat(paths.Select(path => $"<url><loc>{Site}{path}</loc></url>\n"))}</urlset>
            """;
    }

    // e.g. /2026/11/10/ — a folder, so Static Web Apps serves its index.html with no routing rules.
    public static string ArchivePath(DateOnly date) => $"/{date.ToString("yyyy/MM/dd", CultureInfo.InvariantCulture)}/";

    private static string MonthPath(DateOnly date) => $"/{date.ToString("yyyy/MM", CultureInfo.InvariantCulture)}/";

    private static string MonthName(DateOnly date) => date.ToString("MMMM yyyy", CultureInfo.InvariantCulture);

    // One archive line: the date, linked, and that day's #1 game.
    private static string ArchiveDay(SiteEdition edition)
    {
        var date = LongDate(edition.TargetDate);
        var top = edition.Watchlist.BestWatches.FirstOrDefault()?.Matchup;
        return $"""<li><a href="{ArchivePath(edition.TargetDate)}">{date}</a>{(top is null ? "" : $" — {E(top)}")}</li>""";
    }

    // A page of only text, without app.js.
    private static string PlainPage(string head, string content) =>
        $"""
            <!DOCTYPE html>
            <html lang="en">
            {head}
            <body>
            {Header()}
            <main class="wrap legal">
            {content}
            </main>
            {Footer()}
            </body>
            </html>
            """;

    // The theme's script is here so that a page never paints in the other one first. theme-color is the header's navy,
    // which is the same in both.
    private static string Head(string title, string description, string path) =>
        $$"""
            <head>
            {{GoogleTag}}
            <meta charset="utf-8">
            <meta name="viewport" content="width=device-width, initial-scale=1, viewport-fit=cover">
            <title>{{E(title)}}</title>
            <link rel="canonical" href="{{Site}}{{path}}">
            <link rel="icon" href="/favicon.ico" sizes="16x16 32x32 48x48">
            <link rel="icon" href="/favicon.svg" type="image/svg+xml" sizes="any">
            <link rel="apple-touch-icon" href="/img/apple-touch-icon.png">
            <link rel="manifest" href="/manifest.webmanifest">
            <meta name="mobile-web-app-capable" content="yes">
            <meta name="apple-mobile-web-app-capable" content="yes">
            <meta name="apple-mobile-web-app-status-bar-style" content="black-translucent">
            <meta name="apple-mobile-web-app-title" content="AndyTV Watchlist">
            <meta name="description" content="{{E(description)}}">
            <meta name="theme-color" content="#050d19">
            <script>
            document.documentElement.dataset.theme = localStorage.getItem("andytv-theme") || (matchMedia("(prefers-color-scheme: light)").matches ? "light" : "dark");
            function toggleTheme() {
              const { dataset } = document.documentElement;
              dataset.theme = dataset.theme === "light" ? "dark" : "light";
              localStorage.setItem("andytv-theme", dataset.theme);
            }
            </script>
            <meta property="og:type" content="website">
            <meta property="og:title" content="{{E(title)}}">
            <meta property="og:description" content="{{E(description)}}">
            <meta property="og:url" content="{{Site}}{{path}}">
            <meta property="og:image" content="{{Site}}/img/og.jpg">
            <meta name="twitter:card" content="summary_large_image">
            <link rel="stylesheet" href="/styles.css">
            </head>
            """;

    // The stadium across the top of every page: the logo in the middle, the date to its left and the buttons to its
    // right. A phone puts the date underneath and the two pairs of buttons on either side of the logo.
    private static string Header(string date = "", string share = "", string effects = "") =>
        $"""
            <header class="site-header dark"><div>
            {date}
            <a class="logo" href="/">{Icons.Logo}</a>
            <div class="top-controls">
            <div>{share}</div>
            <div>{effects}<button class="control-btn" type="button" aria-label="Toggle light or dark theme" title="Toggle light or dark theme" onclick="toggleTheme()">{Icons.Sun}{Icons.Moon}</button></div>
            </div>
            </div></header>
            """;

    // The same footer as domicilecloud.solutions, with this site's links.
    private static string Footer() =>
        $"""
            <footer class="site-footer">
            <div class="company">
            <img src="https://domicilecloud.solutions/favicon.svg" alt="" width="36" height="36">
            <div>
            <a href="https://domicilecloud.solutions/" target="_blank" rel="noopener">Domicile Cloud Solutions LLC</a>
            <p>Built with ❤️ by <a href="https://x.com/andrew_herrick" target="_blank" rel="noopener">@andrew_herrick</a></p>
            </div>
            </div>
            <nav aria-label="Footer">
            <a href="https://x.com/andytvwatchlist" target="_blank" rel="noopener">@andytvwatchlist</a>
            <a href="/archive/">Archive</a>
            <a href="/about">About</a>
            <a href="/contact">Contact</a>
            <a href="/privacy">Privacy</a>
            <span>© {EasternTimeZone.Today.Year}</span>
            </nav>
            </footer>
            """;

    private static string ArchiveLinks(DateOnly date, ArchiveNav nav)
    {
        var previous = nav.Previous is { } p ? $"""<a href="{ArchivePath(p)}">← {ShortDate(p)}</a>""" : "";
        var next = nav.Next is { } n ? $"""<a href="{ArchivePath(n)}">{ShortDate(n)} →</a>""" : "";
        return $"""<nav class="archive-nav" aria-label="Archive">{previous}<a href="{MonthPath(date)}">{MonthName(date)}</a><a href="/">Today</a>{next}</nav>""";
    }

    private static string ShortDate(DateOnly date) => date.ToString("MMM d", CultureInfo.InvariantCulture);

    private static string LongDate(DateOnly date) => date.ToString("dddd, MMMM d", CultureInfo.InvariantCulture);

    // Header and footer text that differs on the Weekend tab; CSS shows one by the active tab.
    private static string Swap(string daily, string weekend) =>
        weekend is null
            ? E(daily)
            : $"""<span class="daily-only">{E(daily)}</span><span class="weekend-only">{E(weekend)}</span>""";

    private static string Tab(string tab, string label, string icon) =>
        $"""<button type="button" data-go="{tab}">{icon}{label}</button>""";

    // All panels start hidden; app.js activates the one for the URL, so the wrong tab never paints.
    private static string Panel(string key, string content, string cssClass = "") =>
        $"""<section class="panel {cssClass}" data-panel="{key}" hidden>{content}</section>""";

    // An illustration, which says nothing the text beside it doesn't. "" without one.
    private static string Art(string url, string loading = "lazy") =>
        url is null ? "" : $"""<img class="art" src="{E(url)}" alt="" width="1536" height="1024" loading="{loading}">""";

    // The ranked games under their filters, with shortcuts to the best of them.
    private static string TopPanel(string key, SiteEdition edition, WatchlistKind kind, List<WatchlistGame> all, string art, string views = "")
    {
        var games = edition.Watchlist.BestWatches;
        return Panel(key, $"""{views}{Filters(games)}{Rail(edition, kind, all)}<ol class="games">{string.Concat(games.Select(game => Card(game, edition, kind, all, art)))}</ol>""", "top");
    }

    // Timeline, Weekend's Timeline and All, and Upcoming are one list: every event under its start time, with a toolbar
    // that filters it, which is pinned on the list's own day. The view switch and the list layout's column heads go in the
    // toolbar, Upcoming's days above it. On a phone the filters and the search open from their buttons.
    private static string SchedulePanel(string tab, List<ScheduleDay> days, string noNetwork, string views = "", string above = "")
    {
        var times = tab == "upcoming" ? Picker("part", "Time of day", Icons.Clock) : "";
        var toolbar = $"""
            <div class="toolbar">
            {(views.Length > 0 ? views : """<strong class="total"></strong>""")}
            <button type="button" class="tool" data-open="filtering" aria-expanded="false">{Icons.Filters}Filters</button>
            <button type="button" class="tool" data-open="searching" aria-expanded="false" aria-label="Search">{Icons.Search}</button>
            {SportChips(days.SelectMany(day => day.Rows).Select(row => row.Sport))}
            <label class="search">{Icons.Search}<input type="search" placeholder="Find a team or event" aria-label="Find a team or event" autocomplete="off"></label>
            <div class="layouts"><button type="button" data-layout="grid" aria-label="Show as cards" title="Cards">{Icons.Grid}</button><button type="button" data-layout="list" aria-label="Show as a list" title="List">{Icons.Lines}</button></div>
            <div class="pickers">{Picker("league", "League", Icons.Trophy)}{Picker("net", "Network", Icons.Broadcast)}{times}<button type="button" class="reset" hidden>{Icons.Undo}Reset</button><label class="odds-switch">Show odds<input type="checkbox" role="switch"></label></div>
            <div class="columns" aria-hidden="true"><span>League</span><span>Matchup</span><span>Network</span><span>Spread</span><span>Total</span><span>Rank</span></div>
            </div>
            """;
        var lists = days.Select(day =>
            $"""<section class="day"{(day.Day is { } date ? $" data-day=\"{DayKey(date)}\"" : "")}>{(day.Title.Length == 0 ? "" : $"<h2>{day.Title}</h2>")}{Slots(day.Rows, noNetwork)}</section>""");
        return Panel(tab, $"""{above}{toolbar}{string.Concat(lists)}<p class="empty" hidden></p>""", "schedule");
    }

    // A dropdown app.js fills with what the open list has, each with its number of games.
    private static string Picker(string name, string label, string icon) =>
        $"""<label class="picker">{icon}<select data-pick="{name}" aria-label="{label}"></select>{Icons.Chevron}</label>""";

    // Top's filters: a row of sports and a row of leagues, or two dropdowns on a phone. A league carries its sport,
    // because "NCAA" is both football and basketball. "" for a list with no games.
    private static string Filters(List<WatchlistGame> games)
    {
        if (games.Count == 0)
        {
            return "";
        }

        var leagues = InOrder(games.Select(game => game.Sport)).SelectMany(sport =>
            games
                .Where(game => game.Sport == sport && !string.IsNullOrWhiteSpace(game.League))
                .GroupBy(game => game.League)
                .OrderByDescending(group => group.Count())
                .Select(group => Chip($"data-for=\"{E(sport)}\" data-league=\"{E(group.Key)}\"", SportsFormat.LeagueName(sport, group.Key), sport)));
        return $"""
            <div class="filters">
            <span>Sport</span>{SportChips(games.Select(game => game.Sport))}
            <span>League</span><div class="chips">{Chip("data-league=\"\"", "All leagues")}{string.Concat(leagues)}</div>
            {Dropdown("sport", "Sport")}{Dropdown("league", "League")}
            </div>
            """;
    }

    // One of a phone's two: a dropdown under its own text, so that the number of games can be fainter than the name.
    private static string Dropdown(string name, string label) =>
        $"""<label class="dropdown"><span class="value"></span> <span class="count"></span>{Icons.Chevron}<select data-pick="{name}" aria-label="{label}"></select></label>""";

    private static string SportChips(IEnumerable<string> sports) =>
        $"""<div class="chips">{Chip("data-filter=\"\"", "All sports")}{string.Concat(InOrder(sports).Select(sport => Chip($"data-filter=\"{E(sport)}\"", sport, sport)))}</div>""";

    // app.js counts a chip's games.
    private static string Chip(string data, string label, string sport = null) =>
        $"""<button type="button" {data}>{(sport is null ? "" : Icons.Sport(sport))}<span>{E(label)}</span> <span class="count"></span></button>""";

    // Each sport once, in the site's order; any that isn't in it goes last.
    private static IEnumerable<string> InOrder(IEnumerable<string> sports) =>
        sports.Distinct().OrderBy(sport => Array.IndexOf(SportOrder, sport) is >= 0 and var i ? i : SportOrder.Length);

    // Saturday and Sunday under their own headings, then any event with no start time. A game that starts after midnight
    // on Sunday night still belongs to Sunday.
    private static List<ScheduleDay> WeekendDays(SiteEdition weekend)
    {
        var days = WatchlistKind.Weekend.Days(weekend.TargetDate);
        var rows = Schedule(weekend.Events, weekend.Watchlist.BestWatches).ToLookup(row =>
            row.Start is { } start ? EasternTimeZone.Date(start) <= days[0] ? days[0] : days[1] : (DateOnly?)null);
        List<ScheduleDay> lists = [.. days.Select(day => new ScheduleDay(day, LongDate(day), [.. rows[day]]))];
        if (rows.Contains(null))
        {
            lists.Add(new(null, "No start time yet", [.. rows[null]]));
        }
        return lists;
    }

    // The next 7 days, one list each behind a button. Days out, ESPN often hasn't listed a network yet.
    private static string UpcomingPanel((DateOnly Day, List<SportsEvent> Events)[] upcoming)
    {
        var buttons = upcoming.Select(entry => entry.Day).Select(day =>
            $"""<button type="button" data-go="upcoming:{DayKey(day)}" data-date="{LongDate(day)}"><span>{day.ToString("ddd", CultureInfo.InvariantCulture)}</span> <strong><span class="month">{day.ToString("MMM", CultureInfo.InvariantCulture)}</span> {day.Day}</strong></button>""");
        return SchedulePanel(
            "upcoming",
            [.. upcoming.Select(day => new ScheduleDay(day.Day, "", Schedule(day.Events, [])))],
            "TV pending",
            above: $"""<div class="days">{string.Concat(buttons)}</div>"""
        );
    }

    private static string DayKey(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    // The switch between a tab's views; app.js marks the open one.
    private static string Views(string tab, params (string View, string Label)[] views) =>
        $"""<div class="subtabs">{string.Concat(views.Select(view => $"""<button type="button" data-go="{tab}:{view.View}">{view.Label}</button>"""))}</div>""";

    private static string Updated(SiteEdition edition) =>
        $"Updated {EasternTimeZone.Convert(edition.Updated).ToString("MMMM d, yyyy", CultureInfo.InvariantCulture)} at {SportsFormat.Time(edition.Updated)}";

    // Every feed event by start time; events without a time go last. At each time the games we ranked come first, then
    // the major leagues, then ranked college teams, then A-Z, so a crowded one folds to its best.
    // A ranked game tags its own event. One the feed doesn't have under that name gets a line of its own, so the Top 20
    // is never short a game.
    private static List<ScheduleRow> Schedule(List<SportsEvent> events, List<WatchlistGame> games)
    {
        List<ScheduleRow> rows = [];
        Dictionary<SportsEvent, WatchlistGame> ranked = [];
        foreach (var game in games)
        {
            if (events.FindGame(game.Matchup, game.StartTimeIso) is not { } e || !ranked.TryAdd(e, game))
            {
                rows.Add(new(game.StartTimeIso, game.Sport, game.League, game.Matchup, "", game.Network, game.Rank, SportsFormat.OddsParts(game)));
            }
        }

        rows.AddRange(events.Select(e =>
        {
            var game = ranked.GetValueOrDefault(e);
            // The feed often lacks a network or start time (golf, racing) the ranked game has.
            var network = string.IsNullOrWhiteSpace(e.Network) ? game?.Network : e.Network;
            var odds = game?.Betting is null ? SportsFormat.OddsParts(e.Betting, e.AwayAbbr, e.HomeAbbr) : SportsFormat.OddsParts(game);
            return new ScheduleRow(e.StartTimeIso ?? game?.StartTimeIso, e.Sport, e.League, e.Matchup, SportsFormat.Headline(e), network, game?.Rank, odds);
        }));
        return
        [
            .. rows
                .OrderBy(row => row.Start ?? DateTimeOffset.MaxValue)
                .ThenBy(row => row.Rank ?? int.MaxValue)
                .ThenBy(row => Array.IndexOf(MajorLeagues, SportsFormat.LeagueName(row.Sport, row.League)) is >= 0 and var i ? i : MajorLeagues.Length)
                .ThenBy(row => CollegeRank().Matches(row.Matchup).Select(match => int.Parse(match.ValueSpan[1..], CultureInfo.InvariantCulture)).DefaultIfEmpty(int.MaxValue).Min())
                .ThenBy(row => row.Matchup, StringComparer.OrdinalIgnoreCase),
        ];
    }

    [GeneratedRegex(@"#\d+")]
    private static partial Regex CollegeRank();

    // Shortcuts to the best of each sport and to the day's watch plan (the site has none for a weekend), each of which
    // scrolls to its game's card (app.js). A sidebar on a wide screen; a narrower one has only the picks, over the
    // list, and a phone neither.
    private static string Rail(SiteEdition edition, WatchlistKind kind, List<WatchlistGame> all)
    {
        var picks = SportsFormat.TopPicks(edition.Watchlist.BestWatches);
        if (picks.Count == 0)
        {
            return "";
        }

        string Jump(WatchlistGame game, string content) => $"""<li><button type="button" data-jump="{Slug(game, all)}">{content}</button></li>""";
        string Name(WatchlistGame game) => $"<strong>{E(SportsFormat.ShortName(game, edition.Events))}</strong>";

        // Only the first of a game's networks: ESPN lists the national one before the local ones.
        var best = picks.Select(pick =>
        {
            var network = SportsFormat.Networks(pick.Game.Network) is [var first, ..] ? $"""<span class="net">{E(first)}</span>""" : "";
            return Jump(pick.Game, $"""{Icons.Sport(pick.Game.Sport)}<span class="label">{E(pick.Label)}</span>{Time(pick.Game.StartTimeIso, kind)}{Name(pick.Game)}{network}""");
        });
        var steps = kind == WatchlistKind.Weekend ? [] : SportsFormat.WatchPlanSteps(edition.Watchlist);
        var plan = steps.Count == 0
            ? ""
            : $"""<section class="rail-plan"><h2>{Icons.Tv}Watch Plan</h2><ul>{string.Concat(steps.Select(step => Jump(step.Game, $"{Time(step.Time)}{Icons.Sport(step.Game.Sport)}{Name(step.Game)}")))}</ul><button type="button" class="rail-more" data-go="plan">View full plan →</button></section>""";
        return $"""<aside class="rail"><section class="rail-picks"><h2>{Icons.Star}Top Picks</h2><ul>{string.Concat(best)}</ul></section>{plan}</aside>""";
    }

    // A ranked game. The first has the day's illustration, and its event's name over the matchup instead of under it.
    private static string Card(WatchlistGame game, SiteEdition edition, WatchlistKind kind, List<WatchlistGame> all, string art)
    {
        var lead = game.Rank == 1;
        var name = SportsFormat.Headline(edition.Events.FindGame(game.Matchup, game.StartTimeIso));
        var headline = name.Length == 0 && !lead ? "" : $"""<p class="headline">{E(name.Length == 0 ? "Top pick" : name)}</p>""";
        var title = $"""<h2 class="title">{E(game.Matchup)}</h2>""";

        // AI-researched links: only http(s) URLs are rendered.
        var links = (game.Sources ?? [])
            .Where(source => Uri.TryCreate(source.Url, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https")
            .Select(source => $"""<a href="{E(source.Url)}" target="_blank" rel="noopener">{E(source.Title)}</a>""")
            .ToList();
        var sources = links.Count == 0 ? "" : $"""<button type="button" class="sources" aria-expanded="false">{links.Count} {(links.Count == 1 ? "source" : "sources")}</button>""";

        return $"""
            <li class="game{(lead ? " lead dark" : "")}" data-slug="{Slug(game, all)}" data-sport="{E(game.Sport)}" data-league="{E(game.League)}">
            <div class="body">
            <span class="rank">{game.Rank}</span>{(lead ? headline + title : title + headline)}
            <div class="meta">{Icons.Sport(game.Sport)}<span class="league">{E(SportsFormat.LeagueName(game.Sport, game.League))}</span>{Time(game.StartTimeIso, kind)}{Nets(game.Network)}</div>
            <p class="desc">{E(game.Reason.Trim())}</p>
            <div class="extras">{Odds(SportsFormat.OddsParts(game))}{sources}</div>
            {(links.Count == 0 ? "" : $"""<div class="source-links" hidden>{string.Concat(links)}</div>""")}
            </div>
            {(lead ? art : "")}{ShareButton($"Share {game.Matchup}")}
            </li>
            """;
    }

    // A card's own share button, in its top right corner.
    private static string ShareButton(string label) =>
        $"""<button class="card-share" type="button" aria-label="{E(label)}" title="Share">{Icons.Share}</button>""";

    // One entry per start time, holding its games; app.js adds the countdown and the number of games under the time.
    private static string Slots(List<ScheduleRow> rows, string noNetwork)
    {
        var slots = rows.GroupBy(row => row.Start).Select(slot =>
            $"""<li class="slot"><div class="when">{SlotTime(slot.Key)}<span class="until"></span><span class="count"></span></div><ul class="events">{string.Concat(slot.Select(row => Event(row, noNetwork)))}</ul></li>""");
        return $"""<ol class="slots">{string.Concat(slots)}</ol>""";
    }

    private static string Event(ScheduleRow row, string noNetwork)
    {
        var (data, badge) = row.Rank is { } rank ? ($" data-rank=\"{rank}\"", $"""<b class="badge{(rank <= 3 ? " gold" : "")}">#{rank}</b>""") : ("", "");
        return $"""<li class="event" data-sport="{E(row.Sport)}" data-league="{E(row.League)}"{data}><div class="name">{E(row.Matchup)}</div>{badge}<div class="meta">{League(row.Sport, row.League, row.Headline)}{Nets(row.Network, noNetwork)}</div>{Odds(row.Odds)}</li>""";
    }

    // A game's sport and league, then what ESPN calls the game when it has a name.
    private static string League(string sport, string league, string name) =>
        $"""{Icons.Sport(sport)}<span class="league">{E(SportsFormat.LeagueName(sport, league))}</span>{(name.Length == 0 ? "" : $"""<span class="event-name">{E(name)}</span>""")}""";

    // The first of a game's networks, with a button for the rest (app.js).
    private static string Nets(string network, string none = "")
    {
        var networks = SportsFormat.Networks(network);
        if (networks.Length == 0)
        {
            return none.Length == 0 ? "" : $"""<span class="nets none">{none}</span>""";
        }

        var more = networks.Length == 1 ? "" : $"""<button type="button" class="plus" aria-label="Show every network">+{networks.Length - 1}</button>""";
        return $"""<span class="nets" data-nets="{E(string.Join('|', networks))}"><span class="net">{E(networks[0])}</span>{more}</span>""";
    }

    // "7:00" with a smaller "PM".
    private static string SlotTime(DateTimeOffset? value) =>
        value is { } start
            ? $"""<time datetime="{SportsFormat.Iso(start)}">{SportsFormat.TimeNoZone(start).Replace(" ", " <small>")}</small></time>"""
            : "<time>TBD</time>";

    // Odds chips shared by Top cards and Timeline rows; nothing when there are no lines. Their classes let Timeline's
    // list view put the spread and total in columns.
    private static string Odds(List<string> parts) =>
        parts.Count == 0 ? "" : $"""<div class="odds">{string.Concat(parts.Select(Odd))}</div>""";

    private static string Odd(string odd) =>
        odd.Split(' ')[0] switch
        {
            "O/U" => $"""<span class="over"><b>O/U</b>{E(odd[3..])}</span>""",
            "ML" or "Draw" => $"""<span class="line">{E(odd)}</span>""",
            _ => $"""<span class="spread">{E(odd)}</span>""",
        };

    // The Plan tab: the Game Plan banner, then every step beside its second screen. app.js can leave out the steps that
    // are over.
    private static string Plan(SiteEdition edition, string art)
    {
        var plan = edition.Watchlist.WatchPlan;
        var steps = SportsFormat.WatchPlanSteps(edition.Watchlist);
        var banner = string.IsNullOrWhiteSpace(plan.Summary)
            ? ""
            : Banner(plan, art.Length > 0 ? art : Icons.Sport(edition.Watchlist.BestWatches.FirstOrDefault()?.Sport));
        return steps.Count == 0
            ? banner
            : $"""{banner}<div class="plan-head"><h2>Watch plan</h2><p class="note">All times ET</p><div class="subtabs" hidden><button type="button" data-plan="full">Full day</button><button type="button" data-plan="now">From now</button></div></div><ol class="slots steps">{string.Concat(steps.Select(step => Step(step, edition.Events)))}</ol>""";
    }

    // The Game Plan beside the day's other illustration, or the top sport's icon without one.
    private static string Banner(WatchPlan plan, string picture)
    {
        var headline = string.IsNullOrWhiteSpace(plan.Headline) ? "" : $"<h2>{E(plan.Headline.Trim())}</h2>";
        var paragraphs = plan.Summary.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(text => $"<p>{E(text)}</p>");
        return $"""<div class="plan-banner dark"><div class="body"><p class="eyebrow">{Icons.Star}Game Plan</p>{headline}{string.Concat(paragraphs)}</div>{picture}{ShareButton("Share the Game Plan")}</div>""";
    }

    private static string Step(WatchPlanEntry step, List<SportsEvent> events)
    {
        var game = step.Game;
        var top = game.Rank == 1;
        var full = SportsFormat.Heading(game, events);
        var brief = SportsFormat.InWords(game.Matchup);
        // A school's full name is too long for a phone.
        var heading = full == brief ? E(full) : $"""<span class="full">{E(full)}</span><span class="brief">{E(brief)}</span>""";
        var others = step.Secondaries.Take(2).Select(other =>
            $"""<h4>{E(SportsFormat.InWords(SportsFormat.ShortName(other, events)))}</h4><div class="meta">{Icons.Sport(other.Sport)}{Time(other.StartTimeIso)}{Nets(other.Network)}</div>""");
        var why = string.IsNullOrEmpty(step.SecondScreen) ? "" : $"<p>{E(step.SecondScreen)}</p>";
        var second = step.Secondaries.Count == 0
            ? ""
            : $"""<aside><p class="eyebrow">{Icons.Screens}Second screen</p>{string.Concat(others)}{why}</aside>""";
        return $"""
            <li class="slot{(top ? " top-pick" : "")}" data-sport="{E(game.Sport)}"><div class="when">{SlotTime(step.Time)}</div><div class="step">
            <div>{(top ? $"""<b class="badge gold">{Icons.Star}Top pick</b>""" : "")}<div class="meta">{League(game.Sport, game.League, SportsFormat.Headline(events.FindGame(game.Matchup, game.StartTimeIso)))}{Nets(game.Network)}</div><h3>{heading}</h3><p>{E(step.Instruction)}</p></div>
            {second}
            </div></li>
            """;
    }

    // Eastern start time, with the day on a weekend.
    private static string Time(DateTimeOffset start, WatchlistKind kind = WatchlistKind.Daily) =>
        $"""<time datetime="{SportsFormat.Iso(start)}">{(kind == WatchlistKind.Weekend ? $"{SportsFormat.Day(start)} " : "")}{SportsFormat.TimeNoZone(start)}</time>""";

    private static string E(string value) => WebUtility.HtmlEncode(value);

    // One day of a schedule list; Weekend's days have a title.
    private sealed record ScheduleDay(DateOnly? Day, string Title, List<ScheduleRow> Rows);

    // One game in a schedule list: a feed event, tagged with its rank when it has one.
    private sealed record ScheduleRow(DateTimeOffset? Start, string Sport, string League, string Matchup, string Headline, string Network, int? Rank, List<string> Odds);

    // Deep-link slug, e.g. "indiana-vs-purdue-20261122"; a same-day rematch (doubleheader) adds its start time.
    private static string Slug(WatchlistGame game, List<WatchlistGame> all)
    {
        var slug = SportsFormat.Slug(game.Matchup, game.StartTimeIso);
        var rematch = all.Any(other => other.StartTimeIso != game.StartTimeIso && SportsFormat.Slug(other.Matchup, other.StartTimeIso) == slug);
        return rematch ? SportsFormat.Slug(game.Matchup, game.StartTimeIso, withTime: true) : slug;
    }
}

// Neighbouring saved dates for an archived page's prev/next links; null at either end.
public sealed record ArchiveNav(DateOnly? Previous, DateOnly? Next);
