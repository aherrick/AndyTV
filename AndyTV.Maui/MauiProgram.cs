using AndyTV.Data.Services;
using AndyTV.Maui.Services;
using AndyTV.Maui.ViewModels;
using AndyTV.Maui.Views;
using CommunityToolkit.Maui;
using LibVLCSharp.MAUI;
using LibVLCSharp.Shared;
using Microsoft.Maui.Handlers;
using UIKit;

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

        // Each text box already has a border of its own; without this, iOS draws a second one inside it.
        EntryHandler.Mapper.AppendToMapping("NoBorder", (handler, _) => handler.PlatformView.BorderStyle = UITextBorderStyle.None);
        PickerHandler.Mapper.AppendToMapping("NoBorder", (handler, _) => handler.PlatformView.BorderStyle = UITextBorderStyle.None);

        return builder.Build();
    }
}
