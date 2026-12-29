namespace AndyTV.Watchlist.Services;

// The line icons the site and the social cards share.
public static class Icons
{
    public static readonly string Trophy = Svg("""<path d="M6 9H4.5a2.5 2.5 0 0 1 0-5H6"/><path d="M18 9h1.5a2.5 2.5 0 0 0 0-5H18"/><path d="M4 22h16"/><path d="M10 14.66V17c0 .55-.47.98-.97 1.21C7.85 18.75 7 20.24 7 22"/><path d="M14 14.66V17c0 .55.47.98.97 1.21C16.15 18.75 17 20.24 17 22"/><path d="M18 2H6v7a6 6 0 0 0 12 0V2Z"/>""");
    public static readonly string Clock = Svg("""<circle cx="12" cy="12" r="10"/><polyline points="12 6 12 12 16.5 12"/>""");
    public static readonly string Tv = Svg("""<rect width="20" height="15" x="2" y="7" rx="2" ry="2"/><polyline points="17 2 12 7 7 2"/>""");
    public static readonly string Calendar = Svg("""<rect width="18" height="18" x="3" y="4" rx="2" ry="2"/><line x1="16" x2="16" y1="2" y2="6"/><line x1="8" x2="8" y1="2" y2="6"/><line x1="3" x2="21" y1="10" y2="10"/><path d="M8 14h.01"/><path d="M12 14h.01"/><path d="M16 14h.01"/><path d="M8 18h.01"/><path d="M12 18h.01"/><path d="M16 18h.01"/>""");
    public static readonly string CalendarClock = Svg("""<path d="M21 7.5V6a2 2 0 0 0-2-2H5a2 2 0 0 0-2 2v14a2 2 0 0 0 2 2h3.5"/><path d="M16 2v4"/><path d="M8 2v4"/><path d="M3 10h5"/><path d="M17.5 17.5 16 16.3V14"/><circle cx="16" cy="16" r="6"/>""");
    public static readonly string Download = Svg("""<path d="M21 15v4a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-4"/><polyline points="7 10 12 15 17 10"/><line x1="12" x2="12" y1="15" y2="3"/>""");
    public static readonly string Share = Svg("""<circle cx="18" cy="5" r="3"/><circle cx="6" cy="12" r="3"/><circle cx="18" cy="19" r="3"/><line x1="8.59" x2="15.42" y1="13.51" y2="17.49"/><line x1="15.41" x2="8.59" y1="6.51" y2="10.49"/>""");
    public static readonly string Sun = Svg("""<circle cx="12" cy="12" r="4"/><path d="M12 2v2"/><path d="M12 20v2"/><path d="m4.93 4.93 1.41 1.41"/><path d="m17.66 17.66 1.41 1.41"/><path d="M2 12h2"/><path d="M20 12h2"/><path d="m6.34 17.66-1.41 1.41"/><path d="m19.07 4.93-1.41 1.41"/>""", "icon-sun");
    public static readonly string Moon = Svg("""<path d="M12 3a6 6 0 0 0 9 9 9 9 0 1 1-9-9Z"/>""", "icon-moon");
    public static readonly string Pause = Svg("""<rect x="6" y="4" width="4" height="16" rx="1"/><rect x="14" y="4" width="4" height="16" rx="1"/>""", "icon-pause");
    public static readonly string Play = Svg("""<polygon points="6 3 20 12 6 21 6 3"/>""", "icon-play");
    public static readonly string Chevron = Svg("""<polyline points="6 9 12 15 18 9"/>""", "chev");
    public static readonly string Search = Svg("""<circle cx="11" cy="11" r="8"/><path d="m21 21-4.3-4.3"/>""");
    public static readonly string Filters = Svg("""<path d="M21 5h-7M10 5H3M21 12h-9M8 12H3M21 19h-5M12 19H3M14 3v4M8 10v4M16 17v4"/>""");
    public static readonly string Broadcast = Svg("""<path d="M4.9 19.1a10 10 0 0 1 0-14.2M7.8 16.2a6 6 0 0 1 0-8.4M16.2 7.8a6 6 0 0 1 0 8.4M19.1 4.9a10 10 0 0 1 0 14.2"/><circle cx="12" cy="12" r="2"/>""");
    public static readonly string Grid = Svg("""<rect width="7" height="7" x="3" y="3" rx="1"/><rect width="7" height="7" x="14" y="3" rx="1"/><rect width="7" height="7" x="14" y="14" rx="1"/><rect width="7" height="7" x="3" y="14" rx="1"/>""");
    public static readonly string Lines = Svg("""<path d="M8 6h13M8 12h13M8 18h13M3 6h.01M3 12h.01M3 18h.01"/>""");
    public static readonly string Screens = Svg("""<rect width="14" height="10" x="8" y="10" rx="2"/><path d="M4 14a2 2 0 0 1-2-2V6a2 2 0 0 1 2-2h10a2 2 0 0 1 2 2"/>""");
    public static readonly string Undo = Svg("""<path d="M3 12a9 9 0 1 0 9-9 9.75 9.75 0 0 0-6.74 2.74L3 8"/><path d="M3 3v5h5"/>""");
    public const string Star = """<svg class="star" aria-hidden="true"><use href="#i-star"/></svg>""";

    // Goes in a page once, for Star and Sport to point at.
    public static readonly string Sprite = Asset("sports.svg");

    public static readonly string Logo = Asset("logo.svg");

    // Colored by its class.
    public static string Sport(string sport)
    {
        var id = sport switch
        {
            "Baseball" or "Football" or "Hockey" or "Basketball" or "Soccer" or "Racing" or "Golf" or "Tennis" => sport.ToLowerInvariant(),
            "MMA" or "Boxing" => "fight",
            _ => "tv",
        };
        return $"""<svg class="sport {id}" aria-hidden="true"><use href="#i-{id}"/></svg>""";
    }

    private static string Asset(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "assets", "site", name));

    private static string Svg(string body, string cssClass = null) =>
        $"""<svg{(cssClass is null ? "" : $" class=\"{cssClass}\"")} viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">{body}</svg>""";
}
