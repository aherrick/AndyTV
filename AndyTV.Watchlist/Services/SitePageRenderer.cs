using System.Globalization;
using System.Net;
using AndyTV.Watchlist.Models;

namespace AndyTV.Watchlist.Services;

// Renders the site's pages as static HTML: the homepage, one archived copy per date, the archive hub, the About,
// Contact and Privacy pages, and the sitemap.
// app.js only switches panels and filters lists.
public static class SitePageRenderer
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

    private static readonly string Trophy = Svg("""<path d="M6 9H4.5a2.5 2.5 0 0 1 0-5H6"/><path d="M18 9h1.5a2.5 2.5 0 0 0 0-5H18"/><path d="M4 22h16"/><path d="M10 14.66V17c0 .55-.47.98-.97 1.21C7.85 18.75 7 20.24 7 22"/><path d="M14 14.66V17c0 .55.47.98.97 1.21C16.15 18.75 17 20.24 17 22"/><path d="M18 2H6v7a6 6 0 0 0 12 0V2Z"/>""");
    private static readonly string Clock = Svg("""<circle cx="12" cy="12" r="10"/><polyline points="12 6 12 12 16.5 12"/>""");
    private static readonly string Tv = Svg("""<rect width="20" height="15" x="2" y="7" rx="2" ry="2"/><polyline points="17 2 12 7 7 2"/>""");
    private static readonly string Calendar = Svg("""<rect width="18" height="18" x="3" y="4" rx="2" ry="2"/><line x1="16" x2="16" y1="2" y2="6"/><line x1="8" x2="8" y1="2" y2="6"/><line x1="3" x2="21" y1="10" y2="10"/><path d="M8 14h.01"/><path d="M12 14h.01"/><path d="M16 14h.01"/><path d="M8 18h.01"/><path d="M12 18h.01"/><path d="M16 18h.01"/>""");
    private static readonly string CalendarClock = Svg("""<path d="M21 7.5V6a2 2 0 0 0-2-2H5a2 2 0 0 0-2 2v14a2 2 0 0 0 2 2h3.5"/><path d="M16 2v4"/><path d="M8 2v4"/><path d="M3 10h5"/><path d="M17.5 17.5 16 16.3V14"/><circle cx="16" cy="16" r="6"/>""");
    private static readonly string Download = Svg("""<path d="M21 15v4a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-4"/><polyline points="7 10 12 15 17 10"/><line x1="12" x2="12" y1="15" y2="3"/>""");
    private static readonly string Share = Svg("""<circle cx="18" cy="5" r="3"/><circle cx="6" cy="12" r="3"/><circle cx="18" cy="19" r="3"/><line x1="8.59" x2="15.42" y1="13.51" y2="17.49"/><line x1="15.41" x2="8.59" y1="6.51" y2="10.49"/>""");
    private static readonly string Sun = Svg("""<circle cx="12" cy="12" r="4"/><path d="M12 2v2"/><path d="M12 20v2"/><path d="m4.93 4.93 1.41 1.41"/><path d="m17.66 17.66 1.41 1.41"/><path d="M2 12h2"/><path d="M20 12h2"/><path d="m6.34 17.66-1.41 1.41"/><path d="m19.07 4.93-1.41 1.41"/>""", "icon-sun");
    private static readonly string Moon = Svg("""<path d="M12 3a6 6 0 0 0 9 9 9 9 0 1 1-9-9Z"/>""", "icon-moon");
    private static readonly string Pause = Svg("""<rect x="6" y="4" width="4" height="16" rx="1"/><rect x="14" y="4" width="4" height="16" rx="1"/>""", "icon-pause");
    private static readonly string Play = Svg("""<polygon points="6 3 20 12 6 21 6 3"/>""", "icon-play");
    private static readonly string Chevron = Svg("""<polyline points="6 9 12 15 18 9"/>""", "chev");
    private static readonly string Undo = Svg("""<path d="M3 12a9 9 0 1 0 9-9 9.75 9.75 0 0 0-6.74 2.74L3 8"/><path d="M3 3v5h5"/>""");

    private static readonly string Script = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "assets", "site", "app.js"));

    // The homepage, or with nav the archived copy of daily's date: same body, plus a dated head and prev/next links.
    // Only the homepage passes upcoming, since an archived page's next days are long gone.
    public static string Render(SiteEdition daily, SiteEdition weekend, ArchiveNav nav = null, (DateOnly Day, List<SportsEvent> Events)[] upcoming = null)
    {
        var games = daily.Watchlist.BestWatches;
        List<WatchlistGame> all = [.. games, .. weekend?.Watchlist.BestWatches ?? []];
        var schedule = Schedule(daily.Events, games);
        var chips = Chips(games.ConvertAll(game => (game.Sport, game.League)));
        List<string> tabs = [Tab("top", "Top", Trophy), Tab("timeline", "Timeline", Clock), Tab("plan", "Plan", Tv)];
        List<string> panels =
        [
            Panel("top", ListColumn(chips + Picks(games, false) + Cards(games, daily.Events, false, all)) + Rail(daily, false, all)),
            Panel("timeline:top", Subtabs("timeline", "top") + chips + Rows(ByTime(games).ConvertAll(game => ToRow(game, daily.Events)), false)),
            AllPanel("timeline", schedule, false),
            Panel("plan", Plan(daily.Watchlist)),
        ];

        if (weekend is not null)
        {
            var weekendGames = weekend.Watchlist.BestWatches;
            var weekendSchedule = Schedule(weekend.Events, weekendGames);
            var weekendChips = Chips(weekendGames.ConvertAll(game => (game.Sport, game.League)));
            var picks = Picks(weekendGames, true);
            var rail = Rail(weekend, true, all);
            tabs.Add(Tab("weekend", "Weekend", Calendar));
            panels.AddRange(
            [
                Panel("weekend:top", Subtabs("weekend", "top") + ListColumn(weekendChips + picks + Cards(weekendGames, weekend.Events, true, all)) + rail),
                Panel("weekend:timeline", Subtabs("weekend", "timeline") + ListColumn(weekendChips + picks + Cards(ByTime(weekendGames), weekend.Events, true, all)) + rail),
                AllPanel("weekend", weekendSchedule, true),
            ]);
        }

        var date = Swap(
            SportsFormat.Dates(WatchlistKind.Daily, daily.TargetDate),
            weekend is null ? null : SportsFormat.Dates(WatchlistKind.Weekend, weekend.TargetDate)
        );
        if (upcoming is not null)
        {
            tabs.Add(Tab("upcoming", "Upcoming", CalendarClock));
            panels.AddRange(UpcomingPanels(upcoming));
            // "December 23 – 29", or "December 30 – January 5" across months; no-break spaces keep each date on one line.
            var (first, last) = (upcoming[0].Day, upcoming[^1].Day);
            var range = $"{first.ToString("MMMM\u00a0d", CultureInfo.InvariantCulture)} – {last.ToString(first.Month == last.Month ? "%d" : "MMMM\u00a0d", CultureInfo.InvariantCulture)}";
            date = $"""<span class="not-upcoming">{date}</span><span class="upcoming-only">{range}</span>""";
        }
        var updated = Swap(Updated(daily), weekend is null ? null : Updated(weekend));
        var footer = Footer($"""<p class="updated">{updated}</p>""");
        var day = daily.TargetDate.ToString("dddd, MMMM d, yyyy", CultureInfo.InvariantCulture);
        var head = nav is null
            ? Head("AndyTV Watchlist — Best Sports Today", "The best sports to watch today, ranked daily by AndyTV.", "/")
            : Head(
                $"Best Sports on TV for {day} — AndyTV Watchlist",
                $"The best sports to watch on {day}, ranked by AndyTV: {string.Join(", ", games.Take(3).Select(game => game.Matchup))}.",
                ArchivePath(daily.TargetDate)
            );

        return $$"""
            <!DOCTYPE html>
            <html lang="en">
            {{head}}
            <body data-path="{{ArchivePath(daily.TargetDate)}}"{{(nav is null ? "" : " data-archived")}}>
            <header class="site-header">
            <div class="top-controls">
            <button class="control-btn" id="install-btn" type="button" aria-label="Add to Home Screen" title="Add to Home Screen" hidden>{{Download}}</button>
            <button class="control-btn" id="share-btn" type="button" aria-label="Share" title="Share">{{Share}}</button>
            <button class="control-btn" id="fx-toggle" type="button" aria-label="Pause or resume effects" title="Pause or resume effects" aria-pressed="false" hidden>{{Pause}}{{Play}}</button>
            <button class="control-btn" id="theme-toggle" type="button" aria-label="Toggle light or dark theme">{{Sun}}{{Moon}}</button>
            </div>
            <img class="banner" src="/img/header.webp" alt="AndyTV Watchlist">
            <div class="site-date">
            <h1>{{date}}</h1>
            <p class="times-note">All times ET</p>{{(nav is null ? "" : ArchiveLinks(daily.TargetDate, nav))}}
            </div>
            </header>
            <nav class="tabs" aria-label="Watchlist sections">{{string.Concat(tabs)}}</nav>
            <main class="wrap">{{string.Concat(panels)}}</main>
            {{footer}}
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

        return $$"""
            <!DOCTYPE html>
            <html lang="en">
            {{Head(head, description, path)}}
            <body>
            <main class="wrap legal">
            <p><a href="/">AndyTV Watchlist</a>{{crumbs}}</p>
            <h1>{{title}}</h1>
            {{string.Concat(months)}}
            </main>
            {{Footer()}}
            </body>
            </html>
            """;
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
            $$"""
            <!DOCTYPE html>
            <html lang="en">
            {{Head(page.Title, page.Description, $"/{page.Name}")}}
            <body>
            <main class="wrap legal">
            {{File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "assets", "site", "pages", $"{page.Name}.html"))}}
            </main>
            {{Footer()}}
            </body>
            </html>
            """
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
        var date = edition.TargetDate.ToString("dddd, MMMM d", CultureInfo.InvariantCulture);
        var top = edition.Watchlist.BestWatches.FirstOrDefault()?.Matchup;
        return $"""<li><a href="{ArchivePath(edition.TargetDate)}">{date}</a>{(top is null ? "" : $" — {E(top)}")}</li>""";
    }

    private static string Head(string title, string description, string path) =>
        $"""
            <head>
            {GoogleTag}
            <meta charset="utf-8">
            <meta name="viewport" content="width=device-width, initial-scale=1">
            <title>{E(title)}</title>
            <link rel="canonical" href="{Site}{path}">
            <link rel="icon" type="image/png" href="/img/icon-192.png">
            <link rel="apple-touch-icon" href="/img/apple-touch-icon.png">
            <link rel="manifest" href="/manifest.webmanifest">
            <meta name="mobile-web-app-capable" content="yes">
            <meta name="apple-mobile-web-app-capable" content="yes">
            <meta name="apple-mobile-web-app-status-bar-style" content="black-translucent">
            <meta name="apple-mobile-web-app-title" content="AndyTV">
            <meta name="description" content="{E(description)}">
            <meta name="theme-color" content="#0b0e13" media="(prefers-color-scheme: dark)">
            <meta name="theme-color" content="#f4f6fa" media="(prefers-color-scheme: light)">
            <script>document.documentElement.dataset.theme = localStorage.getItem("andytv-theme") || (matchMedia("(prefers-color-scheme: light)").matches ? "light" : "dark");</script>
            <meta property="og:type" content="website">
            <meta property="og:title" content="{E(title)}">
            <meta property="og:description" content="{E(description)}">
            <meta property="og:url" content="{Site}{path}">
            <meta property="og:image" content="{Site}/img/og.jpg">
            <meta name="twitter:card" content="summary_large_image">
            <link rel="stylesheet" href="/styles.css">
            </head>
            """;

    private static string Footer(string extra = "") =>
        $"""
            <footer class="site-footer">
            <p>Made with ❤️ by <a href="https://x.com/andrew_herrick" target="_blank" rel="noopener">@andrew_herrick</a> · <a href="https://x.com/andytvwatchlist" target="_blank" rel="noopener">@andytvwatchlist</a> · <a href="/archive/">Archive</a> · <a href="/about">About</a> · <a href="/contact">Contact</a> · <a href="/privacy">Privacy</a></p>
            {extra}
            </footer>
            """;

    private static string ArchiveLinks(DateOnly date, ArchiveNav nav)
    {
        var previous = nav.Previous is { } p ? $"""<a href="{ArchivePath(p)}">← {ShortDate(p)}</a>""" : "";
        var next = nav.Next is { } n ? $"""<a href="{ArchivePath(n)}">{ShortDate(n)} →</a>""" : "";
        return $"""<nav class="archive-nav">{previous}<a href="{MonthPath(date)}">{MonthName(date)}</a><a href="/">Today</a>{next}</nav>""";
    }

    private static string ShortDate(DateOnly date) => date.ToString("MMM d", CultureInfo.InvariantCulture);

    // Header and footer text that differs on the Weekend tab; CSS shows one by the active tab.
    private static string Swap(string daily, string weekend) =>
        weekend is null
            ? E(daily)
            : $"""<span class="daily-only">{E(daily)}</span><span class="weekend-only">{E(weekend)}</span>""";

    private static string Tab(string tab, string label, string icon) =>
        $"""<button type="button" data-go="{tab}">{icon}{label}</button>""";

    // All panels start hidden; app.js activates the one for the URL, so the wrong tab never paints.
    private static string Panel(string key, string content) =>
        $"""<section class="panel" data-panel="{key}" hidden>{content}</section>""";

    // An All list: every feed event, filterable by network too, with an empty-state line for a pick that matches nothing.
    private static string AllPanel(string tab, List<ScheduleRow> schedule, bool weekend) =>
        Panel(
            $"{tab}:all",
            Subtabs(tab, "all", reset: true)
                + Chips(schedule.ConvertAll(row => (row.Sport, row.League)), NetworkChips(schedule))
                + Rows(schedule, weekend)
                + """<p class="empty" hidden></p>"""
        );

    // One All-style panel per upcoming day behind a pill per day, with chips for only that day's sports, leagues and
    // networks. A day with no events says so.
    private static IEnumerable<string> UpcomingPanels((DateOnly Day, List<SportsEvent> Events)[] days) =>
        days.Select(day =>
        {
            var pills = days.Select(other =>
                $"""<button type="button"{(other.Day == day.Day ? " class=\"active\" aria-current=\"true\"" : "")} data-go="upcoming:{DayKey(other.Day)}"><small>{other.Day.ToString("ddd", CultureInfo.InvariantCulture)}</small>{other.Day.Day}</button>""");
            var line = $"""<div class="subtab-line day-line"><div class="subtabs days">{string.Concat(pills)}</div><button type="button" class="reset" hidden>{Undo}Reset</button></div>""";
            var schedule = Schedule(day.Events, []);
            var chips = Chips(schedule.ConvertAll(row => (row.Sport, row.League)), NetworkChips(schedule));
            var empty = schedule.Count == 0 ? """<p class="empty">No events scheduled for this day.</p>""" : """<p class="empty" hidden></p>""";
            return Panel($"upcoming:{DayKey(day.Day)}", line + chips + Rows(schedule, false, tbd: true) + empty);
        });

    private static string DayKey(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    // With reset, the switch sits centred in a line with a Reset at the right that app.js shows while anything is picked.
    private static string Subtabs(string tab, string active, bool reset = false)
    {
        string[] views = tab == "weekend" ? ["top", "timeline", "all"] : ["top", "all"];
        var buttons = views.Select(view =>
            $"""<button type="button"{(view == active ? " class=\"active\" aria-current=\"true\"" : "")} data-go="{tab}:{view}">{char.ToUpperInvariant(view[0])}{view[1..]}</button>""");
        var pill = $"""<div class="subtabs">{string.Concat(buttons)}</div>""";
        return reset ? $"""<div class="subtab-line"><span></span>{pill}<button type="button" class="reset" hidden>{Undo}Reset</button></div>""" : pill;
    }

    private static string Updated(SiteEdition edition) =>
        $"Updated {EasternTimeZone.Convert(edition.Updated).ToString("MMMM d, yyyy", CultureInfo.InvariantCulture)} at {SportsFormat.Time(edition.Updated)}";

    // Every feed event by start time, then rank (unranked last), then matchup A-Z; events without a time go last.
    // Ranked games keep their feed matchup, so an exact match tags them; a renamed one just shows no rank.
    private static List<ScheduleRow> Schedule(List<SportsEvent> events, List<WatchlistGame> games)
    {
        var ranked = games.DistinctBy(game => game.Matchup).ToDictionary(game => game.Matchup);
        return
        [
            .. events
                .Select(e =>
                {
                    var game = ranked.GetValueOrDefault(e.Matchup);
                    // The feed often lacks a network or start time (golf, racing) the ranked game has.
                    var network = string.IsNullOrWhiteSpace(e.Network) ? game?.Network : e.Network;
                    var odds = game?.Betting is null ? SportsFormat.OddsParts(e.Betting, e.AwayAbbr, e.HomeAbbr) : SportsFormat.OddsParts(game);
                    return new ScheduleRow(e.StartTimeIso ?? game?.StartTimeIso, e.Sport, e.League, e.Matchup, SportsFormat.Headline(e), network, game?.Rank, odds);
                })
                .OrderBy(row => row.Start ?? DateTimeOffset.MaxValue)
                .ThenBy(row => row.Rank ?? int.MaxValue)
                .ThenBy(row => row.Matchup, StringComparer.OrdinalIgnoreCase),
        ];
    }

    // Sport chips for one list, most games first, with the league row under them; "" for a list with no games.
    // A network row (the All lists) goes last, opened by a TV toggle at the start of the sport row: the row
    // scrolls sideways on a phone, so anything at its end would be off screen.
    private static string Chips(List<(string Sport, string League)> games, string networkRow = "")
    {
        if (games.Count == 0)
        {
            return "";
        }

        var groups = games.GroupBy(game => game.Sport).OrderByDescending(group => group.Count()).ToList();
        var toggle = networkRow.Length == 0
            ? ""
            : $"""<button type="button" class="net-toggle" aria-expanded="false" aria-label="Filter by network">{Tv}<span class="net-word">Network</span>{Chevron}</button>""";
        var chips = groups.Select(group =>
            $"""<button type="button" data-filter="{E(group.Key)}"><span>{SportsFormat.Icon(group.Key)} {E(group.Key)}</span> <span class="count">{group.Count()}</span></button>""");
        return $"""<div class="sport-filter">{toggle}<button type="button" class="active" data-filter=""><span class="all-label">All</span> <span class="count">{games.Count}</span></button>{string.Concat(chips)}</div>{LeagueChips(groups, games.Count)}{networkRow}""";
    }

    // All networks, On TV (any network listed), then one chip per channel, most games first; "" when no row has a network.
    // A game on "TNT, truTV, HBO Max" counts under each, so picking any of them shows it.
    private static string NetworkChips(List<ScheduleRow> rows)
    {
        var networks = rows.ConvertAll(row => Networks(row.Network));
        var groups = networks
            .SelectMany(names => names)
            .GroupBy(name => name)
            .OrderByDescending(group => group.Count())
            .ThenBy(group => group.Key, StringComparer.OrdinalIgnoreCase)
            .ToList();
        if (groups.Count == 0)
        {
            return "";
        }

        var chips = groups.Select(group =>
            $"""<button type="button" data-net="{E(group.Key)}">{E(group.Key)} <span class="count">{group.Count()}</span></button>""");
        return $"""<div class="sport-filter network-filter" hidden><button type="button" class="active" data-net="">All networks <span class="count">{rows.Count}</span></button><button type="button" data-net="any">On TV <span class="count">{networks.Count(names => names.Length > 0)}</span></button>{string.Concat(chips)}</div>""";
    }

    // The feed joins a game's networks with ", "; the ranker's text sometimes uses "/" instead.
    private static string[] Networks(string network) =>
        string.IsNullOrWhiteSpace(network)
            ? []
            : [.. network.Split([',', '/'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Distinct()];

    // The league row always shows, even for a single league: every sport's leagues, or only the picked sport's (app.js
    // hides the rest). A league carries its sport's icon because "NCAA" is both football and basketball.
    private static string LeagueChips(List<IGrouping<string, (string Sport, string League)>> sports, int games)
    {
        var chips = sports.SelectMany(sport =>
            sport
                .Where(game => !string.IsNullOrWhiteSpace(game.League))
                .GroupBy(game => game.League)
                .OrderByDescending(group => group.Count())
                .Select(group =>
                    $"""<button type="button" data-for="{E(sport.Key)}" data-league="{E(group.Key)}">{SportsFormat.Icon(sport.Key)} {E(group.Key)} <span class="count">{group.Count()}</span></button>"""));
        return $"""<div class="sport-filter league-filter"><button type="button" class="active" data-league=""><span class="all-leagues">All leagues</span> <span class="count">{games}</span></button>{string.Concat(chips)}</div>""";
    }

    private static string Picks(List<WatchlistGame> games, bool weekend)
    {
        var picks = SportsFormat.TopPicks(games);
        if (picks.Count == 0)
        {
            return "";
        }

        var items = picks.Select(pick =>
            $"""<li><span class="icon">{pick.Icon}</span> <strong>{E(pick.Label)}<span class="sep">:</span></strong> <span class="name">{E(pick.Game.Matchup)}</span><span class="sep"> · </span>{Time(pick.Game.StartTimeIso, weekend)}</li>""");
        return $"""<div class="top-picks"><h3 class="summary-title top-picks-title">⭐ Top Picks</h3><ul class="summary">{string.Concat(items)}</ul></div>""";
    }

    // The column a sidebar sits beside.
    private static string ListColumn(string content) => $"""<div class="list">{content}</div>""";

    // The sidebar that replaces the Top Picks above the list on wide screens: the picks, then the day's watch plan (the
    // site has none for a weekend). Each one scrolls to its game's card (app.js).
    private static string Rail(SiteEdition edition, bool weekend, List<WatchlistGame> all)
    {
        var picks = SportsFormat.TopPicks(edition.Watchlist.BestWatches);
        if (picks.Count == 0)
        {
            return "";
        }

        string Jump(WatchlistGame game, string content) => $"""<li><button type="button" data-jump="{Slug(game, all)}">{content}</button></li>""";
        string Name(WatchlistGame game) => $"""<strong class="name">{E(RailMatchup(game, edition.Events))}</strong>""";

        // Only the first of a game's networks: ESPN lists the national one before the local ones.
        var pickItems = picks.Select(pick =>
            Jump(pick.Game, $"""<span class="icon">{pick.Icon}</span> <span class="line"><span class="label">{E(pick.Label)}</span> {Time(pick.Game.StartTimeIso, weekend)}</span> <span class="line">{Name(pick.Game)} {string.Concat(Networks(pick.Game.Network).Take(1).Select(Net))}</span>"""));
        var steps = weekend ? [] : SportsFormat.WatchPlanSteps(edition.Watchlist);
        var stepItems = steps.Select(step => Jump(step.Game, $"{Time(step.Time)} {Name(step.Game)}"));
        var plan = steps.Count == 0
            ? ""
            : $"""<section><h3 class="summary-title">🗺️ Watch Plan</h3><ul class="rail-plan">{string.Concat(stepItems)}</ul><button type="button" class="rail-more" data-go="plan">View full plan →</button></section>""";
        return $"""<aside class="rail"><section><h3 class="summary-title">⭐ Top Picks</h3><ul class="rail-picks">{string.Concat(pickItems)}</ul></section>{plan}</aside>""";
    }

    // About 26 characters fit on a sidebar line, so a longer matchup takes ESPN's short team names, when its event has them.
    private static string RailMatchup(WatchlistGame game, List<SportsEvent> events) =>
        game.Matchup.Length <= 26 ? game.Matchup : events.FindGame(game.Matchup, game.StartTimeIso)?.ShortMatchup ?? game.Matchup;

    private static string Cards(List<WatchlistGame> games, List<SportsEvent> events, bool weekend, List<WatchlistGame> all) =>
        $"""<ol class="games">{string.Concat(games.Select(game => Card(game, events, weekend, all)))}</ol>""";

    private static string Card(WatchlistGame game, List<SportsEvent> events, bool weekend, List<WatchlistGame> all)
    {
        var headline = Headline(SportsFormat.Headline(events.FindGame(game.Matchup, game.StartTimeIso)));
        var network = string.IsNullOrWhiteSpace(game.Network) ? "" : $" · {Net(game.Network)}";
        var odds = Odds(SportsFormat.OddsParts(game));
        var share = $"""<button class="card-share" type="button" aria-label="Share {E(game.Matchup)}" title="Share">{Share}</button>""";

        // AI-researched links: only http(s) URLs are rendered.
        var links = (game.Sources ?? [])
            .Where(source => Uri.TryCreate(source.Url, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https")
            .Select(source => $"""<a href="{E(source.Url)}" target="_blank" rel="noopener">{E(source.Title)}</a>""")
            .ToList();
        var sources = links.Count == 0
            ? ""
            : $"""<details class="sources"><summary>Sources {links.Count}</summary><div class="source-links">{string.Concat(links)}</div></details>""";

        return $"""<li class="game" data-slug="{Slug(game, all)}" data-sport="{E(game.Sport)}" data-league="{E(game.League)}"><div class="rank">{game.Rank}</div><div class="body">{share}<div class="title">{E(game.Matchup)}</div>{headline}<div class="meta">{Time(game.StartTimeIso, weekend)}{network} · {SportsFormat.Icon(game.Sport)} {E(game.League)}</div>{odds}<div class="desc">{E(game.Reason.Trim())}</div>{sources}</div></li>""";
    }

    // With tbd (Upcoming), a missing network reads TBD: days out, ESPN often hasn't listed one yet.
    private static string Rows(List<ScheduleRow> rows, bool weekend, bool tbd = false) =>
        $"""<ul class="rows">{string.Concat(rows.Select(row => Row(row, weekend, tbd)))}</ul>""";

    private static string Row(ScheduleRow row, bool weekend, bool tbd)
    {
        var day = weekend && row.Start is { } start ? $"""<div class="row-day">{SportsFormat.Day(start)}</div>""" : "";
        var rank = row.Rank is { } value ? $"#{value} overall · " : "";
        var network = !string.IsNullOrWhiteSpace(row.Network) ? $"{Net(row.Network)} · " : tbd ? "TBD · " : "";
        var networks = Networks(row.Network);
        var nets = networks.Length == 0 ? "" : $" data-nets=\"{E(string.Join('|', networks))}\"";
        return $"""<li data-sport="{E(row.Sport)}" data-league="{E(row.League)}"{nets}><div class="row-time">{day}{Time(row.Start)}</div><div class="row-body"><div class="row-game">{E(row.Matchup)}</div>{Headline(row.Headline)}<div class="row-meta">{rank}{network}{SportsFormat.Icon(row.Sport)} {E(row.League)}</div>{Odds(row.Odds)}</div></li>""";
    }

    // What ESPN calls the game, under its matchup on Top cards and Timeline rows; nothing for an ordinary game.
    private static string Headline(string headline) =>
        headline.Length == 0 ? "" : $"""<div class="headline">{E(headline)}</div>""";

    // Odds chips shared by Top cards and Timeline rows; nothing when there are no lines.
    private static string Odds(List<string> parts) =>
        parts.Count == 0 ? "" : $"""<div class="odds">{string.Concat(parts.Select(odd => $"<span>{E(odd)}</span>"))}</div>""";

    private static string Plan(DailyWatchlist watchlist)
    {
        var summaryText = watchlist.WatchPlan.Summary?.Trim();
        var summary = string.IsNullOrEmpty(summaryText)
            ? ""
            : $"""<div class="plan-summary"><strong>Game Plan</strong><span>{E(summaryText)}</span></div>""";
        var steps = SportsFormat.WatchPlanSteps(watchlist);
        if (steps.Count == 0)
        {
            return summary;
        }

        var items = steps.Select(step =>
        {
            var alternates = step.Secondaries.Count == 0
                ? ""
                : $"""<div class="plan-alts"><strong>Also:</strong> <span>{E(AltText(step.Secondaries))}</span></div>""";
            return $"""<li><span>{step.Icon}</span> {Time(step.Time)} <span>{E($"{step.Matchup} — {step.Instruction}")}</span>{alternates}</li>""";
        });
        return $"""{summary}<div><h3 class="summary-title">The Watch Plan</h3><ul class="summary">{string.Concat(items)}</ul></div>""";
    }

    // Up to two alternates plus a "+N more" overflow.
    private static string AltText(List<(string Icon, string Matchup)> alternates)
    {
        var text = string.Join(" · ", alternates.Take(2).Select(alt => $"{alt.Icon} {alt.Matchup}"));
        return alternates.Count > 2 ? $"{text} · +{alternates.Count - 2} more" : text;
    }

    private static ScheduleRow ToRow(WatchlistGame game, List<SportsEvent> events) =>
        new(game.StartTimeIso, game.Sport, game.League, game.Matchup, SportsFormat.Headline(events.FindGame(game.Matchup, game.StartTimeIso)), game.Network, game.Rank, SportsFormat.OddsParts(game));

    private static List<WatchlistGame> ByTime(List<WatchlistGame> games) => [.. games.OrderBy(game => game.StartTimeIso)];

    // Eastern start time; weekend cards and picks lead with the weekday since they span two days.
    private static string Time(DateTimeOffset? value, bool withDay = false)
    {
        if (value is not { } start)
        {
            return "<time>TBD</time>";
        }

        var day = withDay ? $"{EasternTimeZone.Convert(start).ToString("dddd", CultureInfo.InvariantCulture)} · " : "";
        return $"""<time datetime="{SportsFormat.Iso(start)}">{day}{SportsFormat.TimeNoZone(start)}</time>""";
    }

    private static string Net(string network) => $"""<span class="net">{E(network.Trim())}</span>""";

    private static string Svg(string body, string cssClass = null) =>
        $"""<svg{(cssClass is null ? "" : $" class=\"{cssClass}\"")} viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">{body}</svg>""";

    private static string E(string value) => WebUtility.HtmlEncode(value);

    // One line in a Timeline list: a ranked game, or a feed event tagged with its rank when it has one.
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
