namespace AndyTV.Watchlist.Models;

// One saved edition (Daily or Weekend): the run's raw output, which SitePageRenderer formats on every render.
public sealed record SiteEdition(DateOnly TargetDate, DateTimeOffset Updated, DailyWatchlist Watchlist, List<SportsEvent> Events)
{
    // Null when nothing could be drawn, and in editions saved before there was art.
    public SiteArt Art { get; init; }
}

// The URLs of an edition's illustrations: the No. 1 game's for Top and the Game Plan's. Either may be null.
public sealed record SiteArt(string Top, string Plan);
