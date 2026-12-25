using AndyTV.Data.Models;

namespace AndyTV.Data.Services;

public class RecentChannelService(IStorageProvider storage)
{
    private const int MaxRecent = 5;
    private const string RecentChannelsFile = "recents.json";

    // Where GetRelative last landed, and the order it's stepping through.
    private string _steppedToUrl;
    private List<Channel> _stepOrder = [];

    public void AddOrPromote(Channel channel)
    {
        if (string.IsNullOrWhiteSpace(channel?.Url))
        {
            return;
        }

        var list = GetRecentChannels();
        list.RemoveAll(x => string.Equals(x?.Url, channel.Url, StringComparison.OrdinalIgnoreCase));
        list.Insert(0, channel);
        storage.WriteJson(RecentChannelsFile, list.Take(MaxRecent));
    }

    // The channel played last, which startup resumes.
    public Channel GetLast() => GetRecentChannels().FirstOrDefault();

    public Channel GetPrevious()
    {
        var recents = GetRecentChannels();
        return recents.Count > 1 ? recents[1] : null;
    }

    // The channel after the current one (1) or before it (-1), wrapping at either end. Every channel that plays moves
    // to the front of the saved list, so stepping through that would bounce between the first two. The order at the
    // first step is kept instead, until the current channel is one picked some other way or a new one joins the list.
    public Channel GetRelative(string currentUrl, int direction)
    {
        var recents = GetRecentChannels();
        if (
            !string.Equals(currentUrl, _steppedToUrl, StringComparison.OrdinalIgnoreCase)
            || recents.Exists(c => IndexOf(_stepOrder, c.Url) < 0)
        )
        {
            _stepOrder = recents;
        }

        if (_stepOrder.Count == 0)
        {
            return null;
        }

        // A channel that never played isn't in the list: the one after it is the first, the one before it the last.
        var currentIndex = IndexOf(_stepOrder, currentUrl);
        if (currentIndex < 0 && direction < 0)
        {
            currentIndex = 0;
        }

        var next = _stepOrder[(currentIndex + direction + _stepOrder.Count) % _stepOrder.Count];
        _steppedToUrl = next.Url;
        return next;
    }

    private static int IndexOf(List<Channel> channels, string url) =>
        channels.FindIndex(c => string.Equals(c.Url, url, StringComparison.OrdinalIgnoreCase));

    public List<Channel> GetRecentChannels() =>
        [.. (storage.ReadJson<List<Channel>>(RecentChannelsFile) ?? []).Take(MaxRecent)];
}
