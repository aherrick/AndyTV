using System.Runtime.InteropServices;
using LibVLCSharp.Shared;

namespace AndyTV;

// VLC looks up its ~320 plugins in a list, plugins.dat. Without one it loads them all to make it, which took 12 s on the first
// start after an update. So the release build makes the list once, and every update comes with it.
static class Vlc
{
    public const string MakePluginListArg = "--make-plugin-list";

    private static readonly string PluginListPath = Path.Combine(
        AppContext.BaseDirectory,
        "libvlc",
        $"win-{RuntimeInformation.ProcessArchitecture.ToString().ToLowerInvariant()}",
        "plugins",
        "plugins.dat"
    );

    public static void MakePluginList()
    {
        Core.Initialize();
        using var vlc = new LibVLC("--reset-plugins-cache");
    }

    public static LibVLC Create(List<string> options)
    {
        if (File.Exists(PluginListPath))
        {
            try
            {
                // Installing changes the plugins' dates, and VLC turns the list down over that unless it's told not to look.
                return new LibVLC([.. options, "--no-plugins-scan"]);
            }
            catch (VLCException ex)
            {
                Logger.Error(ex, "VLC can't use its plugin list, so it makes a new one");
            }
        }
        return new LibVLC([.. options, "--reset-plugins-cache"]);
    }
}
