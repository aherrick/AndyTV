using System.Collections.ObjectModel;
using System.Collections.Specialized;
using AndyTV.Data.Models;
using CommunityToolkit.Mvvm.Input;

namespace AndyTV.Maui.ViewModels;

// One heading in the channel list and the channels under it. Collapsing empties the collection, so _channels keeps them.
public sealed partial class ChannelGroup : ObservableCollection<Channel>
{
    private readonly List<Channel> _channels;

    private ChannelGroup(string name, List<Channel> channels)
        : base(channels)
    {
        Name = name;
        _channels = channels;
    }

    public string Name { get; }

    public int ChannelCount => _channels.Count;

    public static List<ChannelGroup> ByCategory(IEnumerable<Channel> channels) =>
        [.. channels.GroupBy(c => c.Category).Select(g => new ChannelGroup(g.Key, [.. g]))];

    // Reported as one change for the whole group; going through Add would update the list once per channel.
    [RelayCommand]
    private void Toggle()
    {
        NotifyCollectionChangedAction action;
        if (Count > 0)
        {
            Items.Clear();
            action = NotifyCollectionChangedAction.Remove;
        }
        else
        {
            foreach (var channel in _channels)
            {
                Items.Add(channel);
            }
            action = NotifyCollectionChangedAction.Add;
        }

        OnCollectionChanged(new NotifyCollectionChangedEventArgs(action, _channels, startingIndex: 0));
    }
}
