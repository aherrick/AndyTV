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
    private static readonly string Search = Svg("""<circle cx="11" cy="11" r="8"/><path d="m21 21-4.3-4.3"/>""");
    private static readonly string Filters = Svg("""<path d="M21 5h-7M10 5H3M21 12h-9M8 12H3M21 19h-5M12 19H3M14 3v4M8 10v4M16 17v4"/>""");
    private static readonly string Broadcast = Svg("""<path d="M4.9 19.1a10 10 0 0 1 0-14.2M7.8 16.2a6 6 0 0 1 0-8.4M16.2 7.8a6 6 0 0 1 0 8.4M19.1 4.9a10 10 0 0 1 0 14.2"/><circle cx="12" cy="12" r="2"/>""");
    private static readonly string Layers = Svg("""<path d="m12 2 10 5-10 5L2 7Z"/><path d="m2 12 10 5 10-5"/><path d="m2 17 10 5 10-5"/>""");
    private static readonly string Grid = Svg("""<rect width="7" height="7" x="3" y="3" rx="1"/><rect width="7" height="7" x="14" y="3" rx="1"/><rect width="7" height="7" x="14" y="14" rx="1"/><rect width="7" height="7" x="3" y="14" rx="1"/>""");
    private static readonly string Lines = Svg("""<path d="M8 6h13M8 12h13M8 18h13M3 6h.01M3 12h.01M3 18h.01"/>""");
    private static readonly string Screens = Svg("""<rect width="14" height="10" x="8" y="10" rx="2"/><path d="M4 14a2 2 0 0 1-2-2V6a2 2 0 0 1 2-2h10a2 2 0 0 1 2 2"/>""");
    private const string Star = """<svg class="star" aria-hidden="true"><use href="#i-star"/></svg>""";
    private static readonly string Undo = Svg("""<path d="M3 12a9 9 0 1 0 9-9 9.75 9.75 0 0 0-6.74 2.74L3 8"/><path d="M3 3v5h5"/>""");

    private static readonly string Script = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "assets", "site", "app.js"));

    // The sport icons, once per page; SportIcon points at them.
    private static readonly string SportIcons = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "assets", "site", "sports.svg"));

    // The homepage, or with nav the archived copy of daily's date: same body, plus a dated head and prev/next links.
    // Only the homepage passes upcoming, since an archived page's next days are long gone.
    public static string Render(SiteEdition daily, SiteEdition weekend, ArchiveNav nav = null, (DateOnly Day, List<SportsEvent> Events)[] upcoming = null)
    {
        var games = daily.Watchlist.BestWatches;
        List<WatchlistGame> all = [.. games, .. weekend?.Watchlist.BestWatches ?? []];
        var schedule = Schedule(daily.Events, games);
        List<string> tabs = [Tab("top", "Top", Trophy), Tab("timeline", "Timeline", Clock), Tab("plan", "Plan", Tv)];
        List<string> panels =
        [
            Panel("top", ListColumn(Chips(games) + Picks(games, false) + Cards(games, daily.Events, false, all)) + Rail(daily, false, all)),
            SchedulePanel(
                "timeline",
                [new(daily.TargetDate, "", schedule)],
                "No TV listed",
                views: Views("timeline", ("top", $"Top {games.Count}"), ("all", $"All {schedule.Count}"))
            ),
            Panel("plan", Plan(daily)),
        ];

        if (weekend is not null)
        {
            var weekendGames = weekend.Watchlist.BestWatches;
            var views = Views("weekend", ("top", "Top"), ("timeline", "Timeline"), ("all", "All"));
            tabs.Add(Tab("weekend", "Weekend", Calendar));
            panels.AddRange(
            [
                Panel("weekend:top", views + ListColumn(Chips(weekendGames) + Picks(weekendGames, true) + Cards(weekendGames, weekend.Events, true, all)) + Rail(weekend, true, all)),
                SchedulePanel("weekend", WeekendDays(weekend), "No TV listed", above: views),
            ]);
        }

        var date = Swap(
            SportsFormat.Dates(WatchlistKind.Daily, daily.TargetDate),
            weekend is null ? null : SportsFormat.Dates(WatchlistKind.Weekend, weekend.TargetDate)
        );
        if (upcoming is not null)
        {
            tabs.Add(Tab("upcoming", "Upcoming", CalendarClock));
            panels.Add(UpcomingPanel(upcoming));
            // app.js puts the open day here.
            date = $"""<span class="not-upcoming">{date}</span><span class="upcoming-only">{LongDate(upcoming[0].Day)}</span>""";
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
            {{SportIcons}}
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
        var date = LongDate(edition.TargetDate);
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
            <link rel="icon" href="/favicon.ico" sizes="16x16 32x32 48x48">
            <link rel="icon" href="/favicon.svg" type="image/svg+xml" sizes="any">
            <link rel="apple-touch-icon" href="/img/apple-touch-icon.png">
            <link rel="manifest" href="/manifest.webmanifest">
            <meta name="mobile-web-app-capable" content="yes">
            <meta name="apple-mobile-web-app-capable" content="yes">
            <meta name="apple-mobile-web-app-status-bar-style" content="black-translucent">
            <meta name="apple-mobile-web-app-title" content="AndyTV Watchlist">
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

    private static string LongDate(DateOnly date) => date.ToString("dddd, MMMM d", CultureInfo.InvariantCulture);

    // Header and footer text that differs on the Weekend tab; CSS shows one by the active tab.
    private static string Swap(string daily, string weekend) =>
        weekend is null
            ? E(daily)
            : $"""<span class="daily-only">{E(daily)}</span><span class="weekend-only">{E(weekend)}</span>""";

    private static string Tab(string tab, string label, string icon) =>
        $"""<button type="button" data-go="{tab}">{icon}{label}</button>""";

    // All panels start hidden; app.js activates the one for the URL, so the wrong tab never paints.
    private static string Panel(string key, string content, string cssClass = "panel") =>
        $"""<section class="{cssClass}" data-panel="{key}" hidden>{content}</section>""";

    // Timeline, Weekend's Timeline and All, and Upcoming are one list: every event under its start time, with a toolbar
    // that filters it. The Top 20 | All switch goes in the toolbar, Weekend's switch and Upcoming's days above it.
    // On a phone the filters and the search open from their buttons.
    private static string SchedulePanel(string tab, List<ScheduleDay> days, string noNetwork, string views = "", string above = "")
    {
        var sports = days.SelectMany(day => day.Rows).GroupBy(row => row.Sport).Select(group =>
            $"""<button type="button" data-filter="{E(group.Key)}">{SportIcon(group.Key)}<span>{E(group.Key)}</span> <span class="count"></span></button>""");
        var times = tab == "upcoming" ? Picker("part", "Time of day", Clock) : "";
        var toolbar = $"""
            <div class="toolbar">
            {(views.Length > 0 ? views : """<strong class="total"></strong>""")}
            <button type="button" class="tool" data-open="filtering" aria-expanded="false">{Filters}Filters</button>
            <button type="button" class="tool" data-open="searching" aria-expanded="false" aria-label="Search">{Search}</button>
            <div class="sports"><button type="button" data-filter="">{Layers}<span>All sports</span> <span class="count"></span></button>{string.Concat(sports)}</div>
            <label class="search">{Search}<input type="search" placeholder="Find a team or event" aria-label="Find a team or event" autocomplete="off"></label>
            <div class="layouts"><button type="button" data-layout="grid" aria-label="Show as cards" title="Cards">{Grid}</button><button type="button" data-layout="list" aria-label="Show as a list" title="List">{Lines}</button></div>
            <div class="pickers">{Picker("league", "League", Trophy)}{Picker("net", "Network", Broadcast)}{times}<button type="button" class="reset" hidden>{Undo}Reset</button><label class="odds-switch">Show odds<input type="checkbox" role="switch"></label></div>
            </div>
            """;
        var lists = days.Select(day =>
            $"""<section class="day"{(day.Day is { } date ? $" data-day=\"{DayKey(date)}\"" : "")}>{(day.Title.Length == 0 ? "" : $"<h2>{day.Title}</h2>")}{Slots(day.Rows, noNetwork)}</section>""");
        return Panel(tab, $"""{above}{toolbar}{string.Concat(lists)}<p class="empty" hidden></p>""", "panel schedule");
    }

    // A dropdown app.js fills with what the open list has, each with its number of games.
    private static string Picker(string name, string label, string icon) =>
        $"""<label class="picker">{icon}<select data-pick="{name}" aria-label="{label}"></select>{Chevron}</label>""";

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

    // Every feed event by start time, then rank (unranked last), then matchup A-Z; events without a time go last.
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
                .ThenBy(row => row.Matchup, StringComparer.OrdinalIgnoreCase),
        ];
    }

    // Top's sport chips, most games first, with the league row under them; "" for a list with no games.
    private static string Chips(List<WatchlistGame> games)
    {
        if (games.Count == 0)
        {
            return "";
        }

        var sports = games.GroupBy(game => game.Sport).OrderByDescending(group => group.Count()).ToList();
        var chips = sports.Select(group =>
            $"""<button type="button" data-filter="{E(group.Key)}"><span>{SportsFormat.Icon(group.Key)} {E(group.Key)}</span> <span class="count">{group.Count()}</span></button>""");
        return $"""<div class="sport-filter"><button type="button" class="active" data-filter=""><span>All</span> <span class="count">{games.Count}</span></button>{string.Concat(chips)}</div>{LeagueChips(sports, games.Count)}""";
    }

    // The feed joins a game's networks with ", "; the ranker's text sometimes uses "/" instead.
    private static string[] Networks(string network) =>
        string.IsNullOrWhiteSpace(network)
            ? []
            : [.. network.Split([',', '/'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Distinct()];

    // The league row always shows, even for a single league: every sport's leagues, or only the picked sport's (app.js
    // hides the rest). A league carries its sport's icon because "NCAA" is both football and basketball.
    private static string LeagueChips(List<IGrouping<string, WatchlistGame>> sports, int games)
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

    // One entry per start time, holding its games; app.js adds the countdown and the number of games under the time.
    private static string Slots(List<ScheduleRow> rows, string noNetwork)
    {
        var slots = rows.GroupBy(row => row.Start).Select(slot =>
            $"""<li class="slot"><div class="when">{SlotTime(slot.Key)}<span class="until"></span><span class="count"></span></div><ul class="events">{string.Concat(slot.Select(row => Event(row, noNetwork)))}</ul></li>""");
        return $"""<ol class="slots">{string.Concat(slots)}</ol>""";
    }

    private static string Event(ScheduleRow row, string noNetwork)
    {
        var networks = Networks(row.Network);
        var data = $"data-sport=\"{E(row.Sport)}\" data-league=\"{E(row.League)}\"";
        if (networks.Length > 0)
        {
            data += $" data-nets=\"{E(string.Join('|', networks))}\"";
        }
        var badge = "";
        if (row.Rank is { } rank)
        {
            data += $" data-rank=\"{rank}\"";
            badge = rank <= 3 ? $"""<span class="badge star">{Star}#{rank}</span>""" : $"""<span class="badge">#{rank}</span>""";
        }
        var note = row.Headline.Length == 0 ? "" : $"""<span class="note">{E(row.Headline)}</span>""";
        return $"""<li class="event" {data}>{SportIcon(row.Sport)}<div class="name">{Versus(row.Matchup)}</div><div class="meta"><span class="league">{E(LeagueName(row.Sport, row.League))}</span>{note}{Nets(networks, noNetwork)}</div>{badge}{Odds(row.Odds)}</li>""";
    }

    private static string Nets(string[] networks, string none = "") =>
        networks.Length > 0 ? $"""<span class="nets">{E(string.Join(" · ", networks))}</span>"""
        : none.Length > 0 ? $"""<span class="nets none">{none}</span>"""
        : "";

    // "Army vs Virginia Tech" with the word between the teams dimmed.
    private static string Versus(string matchup) => Between().Replace(E(matchup), " <i>$1</i> ", 1);

    [GeneratedRegex(" (@|vs) ")]
    private static partial Regex Between();

    // The feed calls college football and men's basketball both "NCAA".
    private static string LeagueName(string sport, string league) =>
        (sport, league) switch
        {
            ("Football", "NCAA") => "College Football",
            ("Basketball", "NCAA") => "NCAA Men",
            _ => league,
        };

    // "7:00" with a smaller "PM".
    private static string SlotTime(DateTimeOffset? value) =>
        value is { } start
            ? $"""<time datetime="{SportsFormat.Iso(start)}">{SportsFormat.TimeNoZone(start).Replace(" ", " <small>")}</small></time>"""
            : "<time>TBD</time>";

    // What ESPN calls the game, under its matchup on a card; nothing for an ordinary game.
    private static string Headline(string headline) =>
        headline.Length == 0 ? "" : $"""<div class="headline">{E(headline)}</div>""";

    // Odds chips shared by Top cards and Timeline rows; nothing when there are no lines. Their classes let Timeline's
    // list view put the spread and total in columns.
    private static string Odds(List<string> parts) =>
        parts.Count == 0 ? "" : $"""<div class="odds">{string.Concat(parts.Select(Odd))}</div>""";

    private static string Odd(string odd) =>
        odd.Split(' ')[0] switch
        {
            "O/U" => $"""<span class="total"><b>O/U</b>{E(odd[3..])}</span>""",
            "ML" or "Draw" => $"""<span class="line">{E(odd)}</span>""",
            _ => $"""<span class="spread">{E(odd)}</span>""",
        };

    // The Plan tab: the Game Plan banner, then every step beside its second screen. app.js can leave out the steps that
    // are over.
    private static string Plan(SiteEdition edition)
    {
        var plan = edition.Watchlist.WatchPlan;
        var steps = SportsFormat.WatchPlanSteps(edition.Watchlist);
        var banner = string.IsNullOrWhiteSpace(plan.Summary) ? "" : Banner(plan, edition.Watchlist.BestWatches.FirstOrDefault()?.Sport);
        return steps.Count == 0
            ? banner
            : $"""{banner}<div class="plan-head"><h2>Watch plan</h2><div class="subtabs" hidden><button type="button" data-plan="full">Full day</button><button type="button" data-plan="now">From now</button></div></div><ol class="slots steps">{string.Concat(steps.Select(step => Step(step, edition.Events)))}</ol>""";
    }

    // A football day has a photo behind the Game Plan; any other top sport, its icon.
    private static string Banner(WatchPlan plan, string sport)
    {
        var football = sport == "Football";
        var headline = string.IsNullOrWhiteSpace(plan.Headline) ? "" : $"<h2>{E(plan.Headline.Trim())}</h2>";
        return $"""<div class="plan-banner{(football ? " football" : "")}">{(football ? "" : SportIcon(sport))}<p class="eyebrow">{Star}Game Plan</p>{headline}<p>{E(plan.Summary.Trim())}</p></div>""";
    }

    private static string Step(WatchPlanEntry step, List<SportsEvent> events)
    {
        var game = step.Game;
        var headline = SportsFormat.Headline(events.FindGame(game.Matchup, game.StartTimeIso));
        var league = headline.Length > 0 ? headline : LeagueName(game.Sport, game.League);
        var pick = game.Rank == 1 ? $"""<span class="badge star">{Star}Top pick</span>""" : "";
        var others = step.Secondaries.Take(2).Select(other =>
            $"""<h4>{E(SportsFormat.Heading(other, events))}</h4><div class="meta">{SportIcon(other.Sport)}{Time(other.StartTimeIso)}{Nets(Networks(other.Network))}</div>""");
        var why = string.IsNullOrEmpty(step.SecondScreen) ? "" : $"<p>{E(step.SecondScreen)}</p>";
        var second = step.Secondaries.Count == 0
            ? ""
            : $"""<aside><p class="eyebrow">{Screens}Second screen</p>{string.Concat(others)}{why}</aside>""";
        return $"""<li class="slot{(game.Rank == 1 ? " top-pick" : "")}" data-sport="{E(game.Sport)}"><div class="when">{SlotTime(step.Time)}</div><div class="step"><div><div class="meta">{SportIcon(game.Sport)}<span class="league">{E(league)}</span>{Nets(Networks(game.Network))}{pick}</div><h3>{E(SportsFormat.Heading(game, events))}</h3><p>{E(step.Instruction)}</p></div>{second}</div></li>""";
    }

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

    // A line icon from sports.svg, colored by its class.
    private static string SportIcon(string sport)
    {
        var id = sport switch
        {
            "Baseball" or "Football" or "Hockey" or "Basketball" or "Soccer" or "Racing" or "Golf" or "Tennis" => sport.ToLowerInvariant(),
            "MMA" or "Boxing" => "fight",
            _ => "tv",
        };
        return $"""<svg class="sport {id}" aria-hidden="true"><use href="#i-{id}"/></svg>""";
    }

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
