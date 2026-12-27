using System.Collections.ObjectModel;
using AndyTV.Data.Models;
using AndyTV.Data.Services;
using AndyTV.Maui.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AndyTV.Maui.ViewModels;

public partial class SettingsViewModel(
    PlaylistService playlistService,
    LocalConfigService localConfigService
) : ObservableObject
{
    [ObservableProperty]
    public partial string PlaylistName { get; set; }

    [ObservableProperty]
    public partial string PlaylistUrl { get; set; }

    // Search-only playlists (e.g. huge VOD lists) are left out of the channel list but still searchable.
    [ObservableProperty]
    public partial bool SearchOnly { get; set; }

    private bool _isLoaded;

    [ObservableProperty]
    public partial string LocalServerUrl { get; set; }

    [ObservableProperty]
    public partial string SelectedQuality { get; set; }

    public static string[] QualityOptions { get; } = ["240", "320", "480", "576", "720"];

    public static string AppVersion => $"v{AppInfo.Current.VersionString} ({AppInfo.Current.BuildString})";

    public ObservableCollection<Playlist> Playlists { get; } = [];

    public void Initialize()
    {
        if (_isLoaded)
        {
            return;
        }

        LoadPlaylists();
        LoadLocalConfig();
        _isLoaded = true;
    }

    private void LoadLocalConfig()
    {
        var config = localConfigService.Load();
        LocalServerUrl = config.ServerUrl;
        SelectedQuality = string.IsNullOrEmpty(config.Quality) ? LocalPlaybackService.DefaultQuality : config.Quality;
    }

    private void SaveLocalConfig()
    {
        if (!_isLoaded)
        {
            return;
        }

        var config = localConfigService.Load();
        config.ServerUrl = LocalServerUrl?.Trim();
        config.Quality = SelectedQuality;
        localConfigService.Save(config);
    }

    partial void OnLocalServerUrlChanged(string value) => SaveLocalConfig();

    partial void OnSelectedQualityChanged(string value) => SaveLocalConfig();

    private void LoadPlaylists()
    {
        Playlists.Clear();
        foreach (var p in playlistService.LoadPlaylists())
        {
            Playlists.Add(p);
        }
    }

    [RelayCommand]
    private async Task Add()
    {
        if (string.IsNullOrWhiteSpace(PlaylistName) || string.IsNullOrWhiteSpace(PlaylistUrl))
        {
            await Shell.Current.DisplayAlertAsync(
                "Error",
                "Please enter both a name and an M3U link.",
                "OK"
            );
            return;
        }

        var playlist = new Playlist
        {
            Name = PlaylistName.Trim(),
            Url = PlaylistUrl.Trim(),
            ShowInMenu = !SearchOnly,
        };

        var existing = playlistService.LoadPlaylists();
        existing.Add(playlist);
        playlistService.SavePlaylists(existing);

        // Clear form and reload list
        PlaylistName = string.Empty;
        PlaylistUrl = string.Empty;
        SearchOnly = false;
        LoadPlaylists();

        await Shell.Current.DisplayAlertAsync("Success", "Playlist added!", "OK");
    }

    public void SaveCurrentOrder()
    {
        playlistService.SavePlaylists([.. Playlists]);
    }

    // Switches also raise Toggled when bound, so only an actual change is saved.
    public void SetSearchOnly(Playlist playlist, bool searchOnly)
    {
        if (playlist.ShowInMenu != searchOnly)
        {
            return;
        }

        playlist.ShowInMenu = !searchOnly;
        SaveCurrentOrder();
    }

    // One of the app's pages on the website: support, privacy or terms.
    [RelayCommand]
    private async Task OpenPage(string page) =>
        await Browser.Default.OpenAsync($"https://andrewherrick.com/andytv/{page}/");

    [RelayCommand]
    private async Task Delete(Playlist playlist)
    {
        if (playlist == null)
        {
            return;
        }

        var confirm = await Shell.Current.DisplayAlertAsync(
            "Delete",
            $"Delete '{playlist.Name}'?",
            "Yes",
            "No"
        );
        if (!confirm)
        {
            return;
        }

        var existing = playlistService.LoadPlaylists();
        existing.RemoveAll(p => p.Url == playlist.Url);
        playlistService.SavePlaylists(existing);

        LoadPlaylists();
    }
}