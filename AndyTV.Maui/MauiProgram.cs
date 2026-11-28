using AndyTV.Data.Services;
using AndyTV.Maui.Services;
using AndyTV.Maui.ViewModels;
using AndyTV.Maui.Views;
using CommunityToolkit.Maui;
using LibVLCSharp.MAUI;
using LibVLCSharp.Shared;
using Syncfusion.Maui.Core.Hosting;

namespace AndyTV.Maui;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder
            .UseMauiApp<App>()
            .UseMauiCommunityToolkit()
            .UseLibVLCSharp()
            .ConfigureSyncfusionCore()
            .ConfigureMauiHandlers(handlers => handlers.AddHandler<AirPlayButton, AirPlayButtonHandler>())
            .ConfigureFonts(fonts =>
            {
                fonts.AddFont("fa-regular-400.ttf", "FontAwesomeRegular");
                fonts.AddFont("fa-solid-900.ttf", "FontAwesomeSolid");
            });

        // Services
        builder.Services.AddSingleton<IStorageProvider, MauiStorageProvider>();
        builder.Services.AddSingleton<PlaylistService>();
        builder.Services.AddSingleton<RecentChannelService>();
        builder.Services.AddSingleton<FavoriteChannelService>();
        builder.Services.AddSingleton<LocalConfigService>();
        builder.Services.AddSingleton<LocalPlaybackService>();
        // One native VLC instance for the app; creating one per player page costs startup time on every channel.
        builder.Services.AddSingleton(_ => new LibVLC());

        // ViewModels
        builder.Services.AddTransient<SettingsViewModel>();
        builder.Services.AddTransient<ChannelsViewModel>();
        builder.Services.AddTransient<FavoritesViewModel>();

        // Pages
        builder.Services.AddTransient<SettingsPage>();
        builder.Services.AddTransient<ChannelsPage>();
        builder.Services.AddTransient<FavoritesPage>();

        return builder.Build();
    }
}
