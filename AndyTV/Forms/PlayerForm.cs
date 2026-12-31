using System.Diagnostics;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Text.Json;
using AndyTV.Data.Models;
using AndyTV.Data.Services;
using LibVLCSharp.Shared;
using LibVLCSharp.WinForms;

namespace AndyTV;

internal sealed class PlayerForm : Form
{
    private static string AppVersionName => $"AndyTV {Application.ProductVersion}";

    private static readonly string VlcPluginCachePath = Path.Combine(
        AppContext.BaseDirectory,
        "libvlc",
        $"win-{RuntimeInformation.ProcessArchitecture.ToString().ToLowerInvariant()}",
        "plugins",
        "plugins.dat"
    );

    // A blank 1x1 icon, shown over fullscreen video.
    private static readonly Cursor HiddenCursor = new(new Bitmap(1, 1).GetHicon());

    private readonly LibVLC _libVLC;
    private readonly MediaPlayer _mediaPlayer;
    private readonly VideoView _videoView;
    private readonly ContextMenuStrip _menu = new();
    private readonly List<ToolStripItem> _recentItems = [];
    private readonly ToolStripSeparator _recentSeparator = new();
    private readonly ToolStripSeparator _favoritesSeparator = new();

    private readonly LocalStorageProvider _storage = new();
    private readonly LocalConfigService _configService;
    private readonly LocalConfig _config;
    private readonly PlaylistService _playlistService;
    private readonly RecentChannelService _recentService;
    private readonly RecentSearchService _recentSearchService;
    private readonly FavoriteChannelService _favoriteService;
    private readonly ToolStripMenuItem _muteItem = new("Mute");
    private readonly ToolStripMenuItem _addFavoriteItem = new("Add Current to Favorites");
    private List<Playlist> _playlists = [];

    private Channel _current;
    private Channel _pending;

    // The channel VLC was last told to open, set on the playback queue and read on VLC's threads.
    private volatile Channel _opening;

    // Channel roots currently attached to the menu.
    private readonly List<ToolStripItem> _channelItems = [];

    // Spinner shows while channels are loading (_busy) or a channel is connecting (_pending).
    private bool _busy;

    private bool _menuOpen;
    private Form _toast;
    private DateTime _leftDown = DateTime.MinValue;
    private DateTime _rightDown = DateTime.MinValue;
    private DateTime _wheelTurnEnds = DateTime.MinValue;

    // The half New Window put this window in, kept apart from fullscreen: a borderless half that
    // leaves fullscreen stays on its side with its border back.
    private ScreenHalf? _half;
    private WindowLayout? _restoreLayout;

    private const int LeftHoldSeconds = 1;
    private const int RightHoldSeconds = 5;
    private const int WheelTurnMilliseconds = 600;
    private const int ChannelMenuPageSize = 250;

    // Enough for the AI to read a score or a price; the height follows the video's shape.
    private const int PictureWidth = 640;

    // Some providers put a whole event description in the channel name, which stretches the menu across the screen.
    private const int MaxChannelTextLength = 80;

    // Playlists change through the day, so the channel menu reloads every half hour.
    private readonly PeriodicTimer _refreshTimer = new(TimeSpan.FromMinutes(30));
    private readonly StreamHealthMonitor _healthMonitor = new();
    private volatile bool _videoLate;
    private readonly System.Windows.Forms.Timer _healthTimer = new() { Interval = 1000 };
    private readonly System.Windows.Forms.Timer _sleepTimer = new();
    private ToolStripMenuItem _sleepOffItem;

    // Your own mute, apart from the one for commercials. Saved, because Windows starts AndyTV with its last mute, and
    // that one could be for a commercial.
    private const string MutedFile = "muted.json";
    private bool _muted;

    // VLC drops a mute or unmute while a stream has no sound yet, so it's kept here and set again once there is.
    private bool? _muteAgain;

    // Not saved, so a new session never uses the AI until it's turned on again.
    private readonly ToolStripMenuItem _muteCommercialsItem = new("Mute Commercials") { CheckOnClick = true };
    private CommercialAi _commercialAi;

    // One for each channel, while that's on.
    private CommercialWatcher _commercialWatcher;

    // LibVLC play/stop block for seconds (vout teardown, network probing), which deadlocks the
    // WinForms message loop. All callers are on the UI thread, so chaining keeps them in order.
    private Task _playback = Task.CompletedTask;

    public PlayerForm()
    {
        _configService = new LocalConfigService(_storage);
        _config = _configService.Load();
        _playlistService = new PlaylistService(_storage);
        _recentService = new RecentChannelService(_storage);
        _recentSearchService = new RecentSearchService(_storage);
        _favoriteService = new FavoriteChannelService(_storage);

        Text = AppVersionName;
        // The embedded .ico has every size, so the window icon stays sharp at any DPI.
        Icon = new Icon(typeof(PlayerForm), "AndyTV.ico");
        BackColor = Color.Black;

        // Decode mode and video output are fixed at LibVLC creation, so changing either requires an app restart.
        List<string> vlcOptions =
        [
            _config.DisableHardwareAcceleration ? "--avcodec-hw=none" : "--avcodec-hw=any",
            // ",any" falls back to automatic when the chosen output isn't available.
            _config.VideoOutput is { } vout ? $"--vout={vout},any" : "--vout=any",
            // Without these VLC shows each picture taken for the AI, and its file name, over the video.
            "--no-osd",
            "--no-snapshot-preview",
        ];
        // Without plugins.dat VLC loads all ~320 plugin DLLs on every start. Writing it costs no more
        // than that, and each update replaces the install folder, so the first start after one rebuilds it.
        if (!File.Exists(VlcPluginCachePath))
        {
            vlcOptions.Add("--reset-plugins-cache");
        }
        _libVLC = new LibVLC([.. vlcOptions]);

        // Native VLC breadcrumbs (decoder/network errors) that often precede a hard crash.
        _libVLC.Log += OnLibVlcLog;

        _mediaPlayer = new MediaPlayer(_libVLC)
        {
            EnableMouseInput = false,
            EnableKeyInput = false,
        };
        _muted = _storage.ReadJson<bool>(MutedFile);
        MutePlayer(_muted);

        _healthTimer.Tick += OnHealthTick;
        _sleepTimer.Tick += OnSleepTimer;

        _mediaPlayer.Playing += OnPlaying;

        _muteItem.Click += (_, _) => SetMute(!_muted);
        _addFavoriteItem.Click += (_, _) => AddCurrentFavorite();
        _muteCommercialsItem.CheckedChanged += (_, _) => RestartCommercialWatcher();

        _videoView = new VideoView
        {
            Dock = DockStyle.Fill,
            MediaPlayer = _mediaPlayer,
            BackColor = Color.Black,
            ContextMenuStrip = _menu,
        };
        // Mouse gestures: double-click = fullscreen, left long-press = previous channel,
        // middle = mute, right long-press = exit, wheel = channel up/down.
        _videoView.MouseDoubleClick += OnVideoDoubleClick;
        _videoView.MouseDown += OnVideoMouseDown;
        _videoView.MouseUp += OnVideoMouseUp;
        _videoView.MouseWheel += OnVideoMouseWheel;
        Controls.Add(_videoView);

        _menu.Opening += (_, _) =>
        {
            _menuOpen = true;
            _muteItem.Checked = _muted;
            UpdateCursor();
        };
        _menu.Closing += (_, _) =>
        {
            _menuOpen = false;
            UpdateCursor();
        };
        KeyPreview = true;
        KeyDown += OnFormKeyDown;
        Shown += OnFormShown;
    }

    private void OnVideoDoubleClick(object sender, MouseEventArgs e)
    {
        // Two quick middle clicks only mute and unmute.
        if (e.Button == MouseButtons.Left)
        {
            ToggleFullscreen();
        }
    }

    // Borderless is fullscreen, whole screen or half, and always goes back to a bordered window:
    // a half to the same half with its border, the whole screen to the window it came from.
    private void ToggleFullscreen()
    {
        if (!this.IsBorderless())
        {
            _restoreLayout = this.EnterFullscreen();
        }
        else if (_half is { } side && !this.CoversScreen())
        {
            this.SnapToHalf(side, bordered: true);
        }
        else
        {
            this.ExitFullscreen(_restoreLayout);
        }
        UpdateCursor();
    }

    private void OnVideoMouseDown(object sender, MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left)
        {
            _leftDown = DateTime.Now;
        }
        else if (e.Button == MouseButtons.Right)
        {
            _rightDown = DateTime.Now;
        }
    }

    private void OnVideoMouseUp(object sender, MouseEventArgs e)
    {
        if (
            e.Button == MouseButtons.Left
            && _leftDown != DateTime.MinValue
            && _leftDown.AddSeconds(LeftHoldSeconds) < DateTime.Now
            && _recentService.GetPrevious() is { } previous
        )
        {
            Play(previous);
        }
        else if (e.Button == MouseButtons.Middle)
        {
            ToggleMute();
        }
        else if (
            e.Button == MouseButtons.Right
            && _rightDown != DateTime.MinValue
            && _rightDown.AddSeconds(RightHoldSeconds) < DateTime.Now
        )
        {
            Close();
        }
        _leftDown = DateTime.MinValue;
        _rightDown = DateTime.MinValue;
    }

    // One turn of the wheel is one channel, however many notches arrive: a mouse far from its receiver sends them late
    // and in bunches, and counting each would skip past the next channel.
    private void OnVideoMouseWheel(object sender, MouseEventArgs e)
    {
        if (DateTime.UtcNow < _wheelTurnEnds)
        {
            return;
        }

        var direction = e.Delta > 0 ? 1 : -1;
        if (_recentService.GetRelative(_current?.Url, direction) is { } next)
        {
            Play(next);
            // Named right away: a stream takes seconds to start, and silence invites another turn.
            ShowToast(next.DisplayName);
        }
        // Set last, so notches that queued up meanwhile are still part of this turn.
        _wheelTurnEnds = DateTime.UtcNow.AddMilliseconds(WheelTurnMilliseconds);
    }

    private void OnFormKeyDown(object sender, KeyEventArgs e)
    {
        if (e.KeyCode != Keys.Escape)
        {
            return;
        }
        // Leaving fullscreen comes first, so Esc never closes a window just to get out of it.
        if (this.IsBorderless())
        {
            ToggleFullscreen();
        }
        else
        {
            Close();
        }
    }

    private async void OnFormShown(object sender, EventArgs e)
    {
        if (Program.StartOnRight)
        {
            _half = ScreenHalf.Right;
            this.SnapToHalf(ScreenHalf.Right, Program.StartBordered);
        }
        else
        {
            this.EnterFullscreen();
        }
        _healthTimer.Start();
        await Initialize();
    }

    private async Task Initialize()
    {
        // Play first — it only needs local storage, so playback never waits on the menu or playlists.
        if (_recentService.GetLast() is { } last)
        {
            Play(last);
        }

        BuildStaticMenu();
        _playlists = _playlistService.LoadPlaylists();
        await RefreshChannels();

        _ = RunTimedRefresh();
    }

    private void SetBusy(bool busy)
    {
        _busy = busy;
        UpdateCursor();
    }

    // Single place that decides the cursor: visible while the menu is open, otherwise
    // the spinner while channels load (_busy) or a channel connects (_pending), and
    // hidden (borderless: fullscreen or a borderless half) / default (bordered) when idle.
    private void UpdateCursor() =>
        _videoView.Cursor =
            _menuOpen ? Cursors.Default
            : _busy || _pending is not null ? Cursors.WaitCursor
            : this.IsBorderless() ? HiddenCursor
            : Cursors.Default;

    private async Task RunTimedRefresh()
    {
        // Disposed on shutdown, which ends the loop instead of throwing.
        while (await _refreshTimer.WaitForNextTickAsync())
        {
            try
            {
                await LoadChannels();
                Logger.Info("[REFRESH] Timed channel refresh complete");
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "Timed refresh failed");
            }
        }
    }

    private async Task ManagePlaylists()
    {
        using var form = new PlaylistManagerForm(_playlists);
        form.ShowDialog(this);
        if (!form.Changed)
        {
            return;
        }
        _playlistService.SavePlaylists(_playlists);
        await RefreshChannels();
    }

    private void SearchChannels()
    {
        using var form = new SearchForm(_playlistService.Channels, _recentSearchService);
        if (form.ShowDialog(this) == DialogResult.OK && form.Selected is { } channel)
        {
            Play(channel);
        }
    }

    private void ShowGuide()
    {
        // The first GuideForm construction blocks the UI thread while WebView2/Syncfusion load.
        Cursor.Current = Cursors.WaitCursor;
        using var form = new GuideForm();
        if (form.ShowDialog(this) == DialogResult.OK
            && form.SelectedStreamingTvId is { } id
            && ResolveByStreamingTvId(id) is { } channel)
        {
            Play(channel);
        }
        UpdateCursor();
    }

    private Channel ResolveByStreamingTvId(string streamingTvId)
    {
        var entries = ChannelService.TopUs().Values
            .Concat(ChannelService.TopUk().Values)
            .SelectMany(e => e)
            .Where(e => string.Equals(e.StreamingTVId, streamingTvId, StringComparison.OrdinalIgnoreCase));
        foreach (var entry in entries)
        {
            var matches = ChannelMatcher.MatchTop(entry, _playlistService.UsUkChannels);
            if (matches.Count > 0)
            {
                return matches[0];
            }
        }
        return null;
    }

    private void BuildStaticMenu()
    {
        var header = new ToolStripMenuItem(AppVersionName);
        header.Click += (_, _) => OpenUrl(UpdateService.RepoUrl);
        _menu.Items.Add(header);
        _menu.Items.Add(new ToolStripSeparator());

        var manage = new ToolStripMenuItem("Manage");
        manage.DropDownItems.Add("Search\u2026", null, (_, _) => SearchChannels());
        manage.DropDownItems.Add("Guide", null, (_, _) => ShowGuide());
        manage.DropDownItems.Add("Watchlist", null, (_, _) => OpenUrl("https://andytv.today/"));
        manage.DropDownItems.Add(new ToolStripSeparator());
        manage.DropDownItems.Add("Playlists\u2026", null, async (_, _) => await ManagePlaylists());
        manage.DropDownItems.Add("Refresh", null, async (_, _) => await RefreshChannels());
        manage.DropDownItems.Add(new ToolStripSeparator());
        manage.DropDownItems.Add(_addFavoriteItem);
        manage.DropDownItems.Add("Favorites\u2026", null, (_, _) => ManageFavorites());
        manage.DropDownItems.Add(new ToolStripSeparator());
        manage.DropDownItems.Add(_muteCommercialsItem);
        manage.DropDownItems.Add(BuildCommercialAiMenu());
        manage.DropDownItems.Add(new ToolStripSeparator());
        manage.DropDownItems.Add(
            "Check for Updates",
            null,
            async (_, _) =>
            {
                SetBusy(true);
                await UpdateService.Check();
                SetBusy(false);
            }
        );
        manage.DropDownItems.Add("Logs", null, (_, _) => OpenUrl(Logger.LogFolder));
        manage.DropDownItems.Add(BuildAdvancedMenu());
        manage.DropDownItems.Add(BuildStartupItem());
        manage.DropDownItems.Add(_muteItem);
        manage.DropDownItems.Add(new ToolStripSeparator());
        manage.DropDownItems.AddRange(BuildSleepMenus());
        manage.DropDownItems.Add(new ToolStripSeparator());
        manage.DropDownItems.Add("New Window", null, (_, _) => NewWindow());
        manage.DropDownItems.Add(new ToolStripSeparator());
        manage.DropDownItems.Add("Exit", null, (_, _) => Close());
        _menu.Items.Add(manage);
        _menu.Items.Add(new ToolStripSeparator());

        // Recent sits above the favorites list, separated only when both exist.
        _menu.Items.Add(_favoritesSeparator);
        _menu.Items.Add(_recentSeparator);
        RebuildFavorites();
    }

    // Which AI looks for commercials, what it used, and its settings.
    private ToolStripMenuItem BuildCommercialAiMenu()
    {
        var menu = new ToolStripMenuItem("Commercial AI");
        var provider = CommercialAi.Models[0].Provider;
        foreach (var model in CommercialAi.Models)
        {
            if (model.Provider != provider)
            {
                menu.DropDownItems.Add(new ToolStripSeparator());
                provider = model.Provider;
            }
            menu.DropDownItems.Add(model.Name, null, (_, _) => PickCommercialAi(model.Name));
        }
        var own = menu.DropDownItems.Add("Your Own Config", null, (_, _) => PickCommercialAi(null));
        menu.DropDownItems.Add(new ToolStripSeparator());
        menu.DropDownItems.Add("Usage", null, (_, _) => ShowCommercialUsage());
        menu.DropDownItems.Add("AI Settings\u2026", null, (_, _) => ShowAiSettings());

        // AI Settings can change it too.
        menu.DropDownOpening += (_, _) =>
        {
            own.Visible = _config.AiConfig is not null;
            var inUse = CommercialAi.UsesOwnConfig(_config) ? own.Text : _config.AiModel ?? CommercialAi.Models[0].Name;
            foreach (var item in menu.DropDownItems.OfType<ToolStripMenuItem>())
            {
                item.Checked = item.Text == inUse;
            }
        };
        return menu;
    }

    private void PickCommercialAi(string name)
    {
        if (name == _config.AiModel)
        {
            return;
        }
        _config.AiModel = name;
        _configService.Save(_config);
        RestartCommercialWatcher();
    }

    private static ToolStripMenuItem BuildStartupItem()
    {
        var item = new ToolStripMenuItem("Run at Startup")
        {
            Checked = StartupHelper.IsEnabled,
            CheckOnClick = true,
        };
        item.CheckedChanged += (_, _) => StartupHelper.IsEnabled = item.Checked;
        return item;
    }

    private ToolStripMenuItem BuildAdvancedMenu()
    {
        var advanced = new ToolStripMenuItem("Advanced");
        advanced.DropDownItems.Add(OptionMenu(
            "Hardware Acceleration",
            [("Auto", false), ("Disabled", true)],
            _config.DisableHardwareAcceleration,
            v => _config.DisableHardwareAcceleration = v,
            restart: true));
        advanced.DropDownItems.Add(OptionMenu(
            "Video Output",
            [("Auto", null), ("Direct3D11", "direct3d11"), ("OpenGL", "glwin32")],
            _config.VideoOutput,
            v => _config.VideoOutput = v,
            restart: true));

        var buffer = OptionMenu(
            "Network Buffer",
            [
                ("Default (VLC)", null),
                ("None (0 ms)", 0),
                ("Low Latency (300 ms)", 300),
                ("Extra Buffer (2000 ms)", 2000),
                ("High Stability (5000 ms)", 5000),
            ],
            _config.NetworkBufferMilliseconds,
            v => _config.NetworkBufferMilliseconds = v);
        buffer.DropDownItems.Add(new ToolStripSeparator());
        buffer.DropDownItems.Add(new ToolStripMenuItem("Applies on next channel change") { Enabled = false });
        advanced.DropDownItems.Add(buffer);
        return advanced;
    }

    // Radio options saved to the config. Restart options are baked into LibVLC at startup,
    // so picking a new one confirms, saves and restarts.
    private ToolStripMenuItem OptionMenu<TValue>(
        string title,
        (string Label, TValue Value)[] options,
        TValue current,
        Action<TValue> apply,
        bool restart = false)
    {
        var menu = new ToolStripMenuItem(title);
        foreach (var (label, value) in options)
        {
            var item = new ToolStripMenuItem(label)
            {
                Checked = EqualityComparer<TValue>.Default.Equals(current, value),
            };
            item.Click += (_, _) =>
            {
                if (restart && (item.Checked || MessageBox.Show(
                    this,
                    $"AndyTV will restart to apply {title}. Continue?",
                    title,
                    MessageBoxButtons.OKCancel,
                    MessageBoxIcon.Question
                ) != DialogResult.OK))
                {
                    return;
                }
                apply(value);
                _configService.Save(_config);
                if (restart)
                {
                    Application.Restart();
                }
                else
                {
                    CheckOnly(item);
                }
            };
            menu.DropDownItems.Add(item);
        }
        return menu;
    }

    // Sleep length is per session (starts Off); what happens when it fires is saved.
    private ToolStripItem[] BuildSleepMenus()
    {
        var timer = new ToolStripMenuItem("Sleep Timer");
        int[] presets = [0, 15, 30, 60, 90, 120];
        foreach (var minutes in presets)
        {
            var item = new ToolStripMenuItem(minutes == 0 ? "Off" : $"{minutes} min")
            {
                Checked = minutes == 0,
            };
            item.Click += (_, _) =>
            {
                _sleepTimer.Stop();
                if (minutes > 0)
                {
                    _sleepTimer.Interval = minutes * 60_000;
                    _sleepTimer.Start();
                }
                CheckOnly(item);
            };
            timer.DropDownItems.Add(item);
        }
        _sleepOffItem = (ToolStripMenuItem)timer.DropDownItems[0];

        var action = OptionMenu(
            "When Timer Ends",
            [("Close App", SleepAction.CloseApp), ("Stop Playback", SleepAction.StopPlayback), ("Mute", SleepAction.Mute)],
            _config.SleepAction,
            v => _config.SleepAction = v);

        return [timer, action];
    }

    private void OnSleepTimer(object sender, EventArgs e)
    {
        _sleepTimer.Stop();
        CheckOnly(_sleepOffItem);
        if (_config.SleepAction == SleepAction.Mute)
        {
            SetMute(true);
        }
        else if (_config.SleepAction == SleepAction.StopPlayback)
        {
            // Clearing _current also keeps the health check from restarting the stream.
            _current = null;
            _pending = null;
            UpdateCursor();
            StopCommercialWatcher();
            RunPlayback(() => _mediaPlayer.Stop());
        }
        else
        {
            Close();
        }
    }

    // Radio-style check within a submenu.
    private static void CheckOnly(ToolStripMenuItem item)
    {
        if (item.OwnerItem is not ToolStripMenuItem parent)
        {
            return;
        }
        foreach (var option in parent.DropDownItems.OfType<ToolStripMenuItem>())
        {
            option.Checked = option == item;
        }
    }

    // With the spinner: startup, the Refresh item and playlist edits, where you're waiting on the menu.
    private async Task RefreshChannels()
    {
        SetBusy(true);
        try
        {
            await LoadChannels();
        }
        finally
        {
            SetBusy(false);
        }
    }

    // Prepare the channel data off the UI thread. Only visible menu levels need controls.
    // The timed refresh calls this directly, without the spinner: the current menu keeps working until the
    // new one swaps in, so nothing waits on it, and in fullscreen the spinner would show over the video.
    private async Task LoadChannels()
    {
        var timer = Stopwatch.StartNew();
        var (roots, loadMs) = await Task.Run(async () =>
        {
            await _playlistService.RefreshChannelsAsync();
            var elapsed = timer.ElapsedMilliseconds;
            return (BuildChannelRoots(), elapsed);
        });
        SwapChannelItems(roots);
        Logger.Info($"[REFRESH] Channel load {loadMs} ms, menu preparation {timer.ElapsedMilliseconds - loadMs} ms");
    }

    private void SwapChannelItems(List<MenuNode> roots)
    {
        // Not SuspendPainting(): its WM_SETREDRAW(TRUE) shows the hidden menu.
        _menu.SuspendLayout();
        try
        {
            foreach (var item in _channelItems)
            {
                _menu.Items.Remove(item);
                item.Dispose();
            }
            _channelItems.Clear();
            foreach (var root in roots)
            {
                var item = Render(root);
                item.Enabled = root.Children.Count > 0;
                _menu.Items.Add(item);
                _channelItems.Add(item);
            }
        }
        finally
        {
            _menu.ResumeLayout();
        }
    }

    private List<MenuNode> BuildChannelRoots()
    {
        List<MenuNode> roots = [];

        foreach (
            var (playlist, channels) in _playlistService.PlaylistChannels.Where(x =>
                x.Playlist.ShowInMenu
            )
        )
        {
            roots.Add(new MenuNode
            {
                Text = playlist.Name,
                Children = ChannelMatcher.BuildPlaylistNodes(playlist, channels),
            });
        }

        // US/UK match only playlists flagged for it, so TV-show/movie playlists don't
        // pollute the curated lists; 24-7 still spans all channels.
        var usUkChannels = _playlistService.UsUkChannels;
        var allChannels = _playlistService.Channels;
        roots.Add(ChannelMatcher.BuildTopRegion("US", ChannelService.TopUs(), usUkChannels));
        roots.Add(ChannelMatcher.BuildTopRegion("UK", ChannelService.TopUk(), usUkChannels));
        roots.Add(ChannelMatcher.BuildTopRegion("Global", ChannelService.TopGlobal(), allChannels));
        var menu247 = ChannelMatcher.Build247(allChannels);
        if (menu247.Children.Count > 0)
        {
            roots.Add(menu247);
        }

        return roots;
    }

    // Rebuilds only the favorites section (between the two separators) in place,
    // so adding/editing a favorite never rebuilds the playlist channel tree.
    private void RebuildFavorites()
    {
        var index = _menu.Items.IndexOf(_favoritesSeparator) + 1;
        while (index < _menu.Items.Count && _menu.Items[index] != _recentSeparator)
        {
            _menu.Items.RemoveAt(index);
        }

        foreach (
            var fav in _favoriteService.Favorites.Where(f => string.IsNullOrWhiteSpace(f.Group))
        )
        {
            _menu.Items.Insert(index++, ChannelItem(fav.DisplayName, fav));
        }
        foreach (
            var group in _favoriteService
                .Favorites.Where(f => !string.IsNullOrWhiteSpace(f.Group))
                .GroupBy(f => f.Group, StringComparer.OrdinalIgnoreCase)
                .OrderBy(g => g.Key, StringComparer.OrdinalIgnoreCase)
        )
        {
            var groupItem = new ToolStripMenuItem(group.Key);
            groupItem.DropDownItems.AddRange([.. group.Select(fav => ChannelItem(fav.DisplayName, fav))]);
            _menu.Items.Insert(index++, groupItem);
        }
        RefreshRecent();
    }

    private ToolStripMenuItem Render(MenuNode node)
    {
        if (node.Channel is { } channel)
        {
            return ChannelItem(node.Text, channel);
        }

        var item = new ToolStripMenuItem(node.Text);
        if (node.Children is { Count: > 0 } children)
        {
            // WinForms needs a child to show the submenu arrow before its first opening.
            var placeholder = item.DropDownItems.Add(string.Empty);
            item.DropDownOpening += Populate;

            void Populate(object sender, EventArgs e)
            {
                item.DropDownOpening -= Populate;
                placeholder.Dispose();
                item.DropDownItems.AddRange([.. RenderChildren(children)]);
            }
        }
        return item;
    }

    private IEnumerable<ToolStripItem> RenderChildren(List<MenuNode> children)
    {
        if (children.Count <= ChannelMenuPageSize)
        {
            foreach (var child in children)
            {
                yield return RenderItem(child);
            }
            yield break;
        }

        // A flat provider list can contain tens of thousands of entries. Each range
        // uses the same lazy submenu as a named group, preserving the source order.
        for (int start = 0; start < children.Count; start += ChannelMenuPageSize)
        {
            int count = Math.Min(ChannelMenuPageSize, children.Count - start);
            yield return Render(new MenuNode
            {
                Text = $"{start + 1:N0}–{start + count:N0}",
                Children = children.GetRange(start, count),
            });
        }
    }

    private ToolStripItem RenderItem(MenuNode node) =>
        node.IsSeparator ? new ToolStripSeparator() : Render(node);

    private ToolStripMenuItem ChannelItem(string text, Channel channel)
    {
        if (text.Length > MaxChannelTextLength)
        {
            text = $"{text[..(MaxChannelTextLength - 1)].TrimEnd()}…";
        }
        var item = new ToolStripMenuItem(text);
        item.Click += (_, _) => Play(channel);
        return item;
    }

    private void AddCurrentFavorite()
    {
        if (_current is { } current && !_favoriteService.IsFavorite(current))
        {
            // Favorites start ungrouped; the user assigns a Group in the manager.
            _favoriteService.AddFavorite(
                new Channel
                {
                    RawName = current.RawName,
                    Name = current.Name,
                    MappedName = current.MappedName,
                    Url = current.Url,
                    LogoUrl = current.LogoUrl,
                }
            );
            RebuildFavorites();
        }
    }

    private void ManageFavorites()
    {
        var favorites = _favoriteService.LoadFavoriteChannels();
        using var form = new FavoritesManagerForm(favorites);
        form.ShowDialog(this);
        if (!form.Changed)
        {
            return;
        }
        _favoriteService.SaveFavoriteChannels(favorites);
        RebuildFavorites();
    }

    private void ShowAiSettings()
    {
        using var form = new AiSettingsForm(_config, TakePicture, () => Playing?.DisplayName);
        if (form.ShowDialog(this) == DialogResult.OK)
        {
            _configService.Save(_config);
            RestartCommercialWatcher();
        }
    }

    private void ShowCommercialUsage()
    {
        _commercialWatcher?.SaveUsage();
        using var form = new CommercialUsageForm(CommercialUsage.LastWeek());
        form.ShowDialog(this);
    }

    // Follows the menu, and picks up new AI settings.
    private void RestartCommercialWatcher()
    {
        StopCommercialWatcher();
        _commercialAi = null;
        StartCommercialWatcher();
    }

    private void StartCommercialWatcher()
    {
        if (!_muteCommercialsItem.Checked || _commercialWatcher is not null || Playing is not { } channel)
        {
            return;
        }

        try
        {
            // Kept from one channel to the next, along with what it knows about which AI answers.
            _commercialAi ??= new CommercialAi(CommercialAi.ConfigInUse(_config), _config.CommercialPrompt);
        }
        catch (Exception ex) when (ex is JsonException or ArgumentException)
        {
            // AI Settings only saves a config that works, so this one was edited elsewhere or an update dropped something in it.
            _muteCommercialsItem.Checked = false;
            MessageBox.Show(this, $"The AI config won't work: {ex.Message}", "AI Settings", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }
        _commercialWatcher = new CommercialWatcher(
            _commercialAi, channel.DisplayName, _muted, TakePicture, MutePlayer, ShowToast);
    }

    // Its mute ends with it.
    private void StopCommercialWatcher()
    {
        if (MutedForCommercial)
        {
            MutePlayer(false);
        }
        _commercialWatcher?.Stop();
        _commercialWatcher = null;
    }

    private bool MutedForCommercial => _commercialWatcher?.Muted == true;

    private void ToggleMute()
    {
        // Right after a commercial was muted or unmuted, the click was on its way to do the same.
        if (_commercialWatcher?.JustChanged != true)
        {
            SetMute(!_muted);
        }
    }

    // Your own mute or unmute. Your mute takes over from the one for a commercial.
    private void SetMute(bool muted)
    {
        if (muted && MutedForCommercial)
        {
            // Nothing else shows that the click did something.
            ShowToast("Muted until you unmute it");
        }
        _muted = muted;
        MutePlayer(muted);
        _commercialWatcher?.SetByYou(muted);
        _storage.WriteJson(MutedFile, muted);
    }

    private void MutePlayer(bool muted)
    {
        _mediaPlayer.Mute = muted;
        _muteAgain = muted;
    }

    // The channel on screen, or null while one is still connecting.
    private Channel Playing => _pending is null ? _current : null;

    // A small JPEG of the video for the AI, or null when there's none, such as while a stream connects or buffers.
    private async Task<byte[]> TakePicture()
    {
        if (Playing is null)
        {
            return null;
        }

        byte[] picture = null;
        RunPlayback(() =>
        {
            var file = Path.Combine(Path.GetTempPath(), $"AndyTV-{Guid.NewGuid():N}.png");
            try
            {
                // VLC only writes PNG files, and reports success without one when the video stands still.
                if (_mediaPlayer.TakeSnapshot(0, file, PictureWidth, 0) && File.Exists(file))
                {
                    // Much smaller than the PNG, so the checks don't compete with the stream for the connection.
                    using var image = Image.FromFile(file);
                    using var jpeg = new MemoryStream();
                    image.Save(jpeg, ImageFormat.Jpeg);
                    picture = jpeg.ToArray();
                }
            }
            finally
            {
                File.Delete(file);
            }
        });
        await _playback;
        return picture;
    }

    private static void OpenUrl(string url) =>
        Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });

    // Snap this window to the left half and launch a second instance on the right: borderless halves
    // over the whole screen when this window is borderless, otherwise (normal or maximized) bordered
    // halves with the taskbar visible.
    private void NewWindow()
    {
        var bordered = !this.IsBorderless();
        _half = ScreenHalf.Left;
        this.SnapToHalf(ScreenHalf.Left, bordered);
        UpdateCursor();
        Process.Start(
            new ProcessStartInfo
            {
                FileName = Application.ExecutablePath,
                Arguments = bordered
                    ? $"{Program.NewInstanceArg} {Program.RightArg} {Program.BorderedArg}"
                    : $"{Program.NewInstanceArg} {Program.RightArg}",
                UseShellExecute = true,
                WorkingDirectory = AppContext.BaseDirectory,
            }
        );
    }

    private void RefreshRecent()
    {
        foreach (var item in _recentItems)
        {
            _menu.Items.Remove(item);
        }
        _recentItems.Clear();

        var recents = _recentService.GetRecentChannels();
        var index = _menu.Items.IndexOf(_favoritesSeparator);
        foreach (var recent in recents)
        {
            var leaf = ChannelItem(recent.DisplayName, recent);
            _menu.Items.Insert(index++, leaf);
            _recentItems.Add(leaf);
        }

        var hasFavorites = _favoriteService.Favorites.Count > 0;
        _favoritesSeparator.Visible = recents.Count > 0 && hasFavorites;
        // Divider hidden only when nothing sits above it (no recents and no favorites).
        _recentSeparator.Visible = recents.Count > 0 || hasFavorites;
    }

    private async void OnHealthTick(object sender, EventArgs e)
    {
        _commercialWatcher?.Tick();

        // Skip while VLC is still busy so checks and restarts never pile up behind a slow call.
        if (_current is not { } current || !_playback.IsCompleted)
        {
            return;
        }

        MediaStats stats = default;
        var ended = false;
        RunPlayback(() =>
        {
            using var media = _mediaPlayer.Media;
            if (media is not null)
            {
                stats = media.Statistics;
            }
            ended = _mediaPlayer.State is VLCState.Ended or VLCState.Error;
        });
        await _playback;

        if (IsDisposed || current != _current)
        {
            return;
        }
        if (_muteAgain is { } muted && stats.PlayedAudioBuffers > 0)
        {
            _mediaPlayer.Mute = muted;
            _muteAgain = null;
        }
        if (_videoLate || _healthMonitor.IsStalled(stats.PlayedAudioBuffers, stats.DisplayedPictures, ended))
        {
            Logger.Warn($"[HEALTH] No playback progress, restarting {current.DisplayName}");
            Play(current);
        }
    }

    private void RunPlayback(Action action)
    {
        _playback = _playback.ContinueWith(
            _ =>
            {
                try
                {
                    action();
                }
                catch (Exception ex)
                {
                    Logger.Error(ex, "Playback failed");
                }
            },
            TaskScheduler.Default
        );
    }

    private void Play(Channel channel)
    {
        // The same channel restarting keeps its checks.
        if (channel != _current)
        {
            StopCommercialWatcher();
        }
        _current = channel;
        _pending = channel;
        UpdateCursor();
        var bufferMilliseconds = _config.NetworkBufferMilliseconds;
        RunPlayback(() =>
        {
            _mediaPlayer.Stop();
            // A newer pick (or the sleep timer) came while this one waited its turn, so don't open it just to close it.
            if (channel != _current)
            {
                return;
            }
            _videoLate = false;
            _healthMonitor.Reset();
            _opening = channel;
            using var media = new Media(_libVLC, new Uri(channel.Url));
            if (bufferMilliseconds is >= 0 and <= 60000)
            {
                media.AddOption($":network-caching={bufferMilliseconds.Value}");
            }
            _mediaPlayer.Play(media);
        });
    }

    private void OnPlaying(object sender, EventArgs e)
    {
        // Raised on a VLC thread.
        var played = _opening;
        BeginInvoke(() => CommitRecent(played));
    }

    private void CommitRecent(Channel played)
    {
        // Too late: a newer pick is connecting, and it isn't the one that started.
        if (played != _pending)
        {
            return;
        }
        _pending = null;
        _recentService.AddOrPromote(played);
        UpdateCursor();
        RefreshRecent();
        ShowToast(played.DisplayName);
        StartCommercialWatcher();
    }

    // Brief, and replaces the one before: the channel's name when the wheel picks one and when one starts playing.
    private void ShowToast(string text)
    {
        _toast?.Close();
        var toast = _toast = Toast.Show(this, text);
        toast.FormClosed += (_, _) =>
        {
            if (_toast == toast)
            {
                _toast = null;
            }
        };
    }

    // Runs on VLC's decoder threads: log sparingly, since warnings flood at hundreds per second and
    // the synchronous file writes slow decoding further.
    private void OnLibVlcLog(object _, LogEventArgs e)
    {
        // VLC has no event for this and rarely recovers; logged per frame, so flag instead of writing.
        if (e.Message.Contains("late video", StringComparison.Ordinal))
        {
            _videoLate = true;
            return;
        }

        // Once per stream; absent means VLC fell back to software decoding.
        if (e.Message.Contains("for hardware decoding", StringComparison.Ordinal))
        {
            Logger.Info($"[VLC/{e.Module}] {e.Message}");
        }
        // Every picture taken for the AI logs this one, while VLC looks for a converter that can read the video card's frames.
        else if (e.Level is LogLevel.Error && !e.Message.Contains("Failed to create video converter", StringComparison.Ordinal))
        {
            Logger.Error($"[VLC/{e.Module}] {e.Message}");
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _refreshTimer.Dispose();
            _healthTimer.Tick -= OnHealthTick;
            _healthTimer.Dispose();
            _sleepTimer.Dispose();
            _commercialWatcher?.Stop();
            _mediaPlayer.Playing -= OnPlaying;
            _libVLC.Log -= OnLibVlcLog;

            // Detach the video output first: tearing VLC down while it still owns the VideoView
            // window makes it wait on the UI thread, which is the thread doing the teardown.
            _videoView.MediaPlayer = null;
            RunPlayback(() =>
            {
                _mediaPlayer.Stop();
                _mediaPlayer.Dispose();
                _libVLC.Dispose();
            });
        }
        base.Dispose(disposing);
    }
}
