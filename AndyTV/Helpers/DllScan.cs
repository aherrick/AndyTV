using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.InteropServices;
using AndyTV.Data.Services;
using Microsoft.Win32.SafeHandles;

namespace AndyTV;

// Windows scans every DLL for viruses the first time it's used, and a program loads its DLLs one at a time. After an update
// they're all new, so most of that first start was spent waiting for one scan after another. This opens the ones AndyTV needed
// last time side by side, so they're scanned together. Once they've been scanned, it costs nothing.
static class DllScan
{
    private const uint PAGE_READONLY = 0x02;
    private const uint SEC_IMAGE = 0x1000000;
    private const int MaxThreads = 8;

    private static readonly string ListPath = LocalStorageProvider.PathFor("dlls.txt");
    private static bool _remembered;

#pragma warning disable SYSLIB1054 // Use LibraryImport - not worth enabling unsafe blocks for one call
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern SafeFileHandle CreateFileMappingW(
        SafeFileHandle file, IntPtr attributes, uint protect, uint sizeHigh, uint sizeLow, string name);
#pragma warning restore SYSLIB1054

    public static void Start()
    {
        try
        {
            // None yet on a new install.
            if (!File.Exists(ListPath))
            {
                return;
            }

            var files = new ConcurrentQueue<string>(File.ReadAllLines(ListPath));
            for (var i = 0; i < Math.Min(MaxThreads, Environment.ProcessorCount); i++)
            {
                // Not the thread pool, which playback needs meanwhile.
                new Thread(() => Scan(files)) { IsBackground = true }.Start();
            }
        }
        catch (Exception ex)
        {
            Logger.Error(ex, "Couldn't scan the DLLs ahead");
        }
    }

    private static void Scan(ConcurrentQueue<string> files)
    {
        while (files.TryDequeue(out var name))
        {
            try
            {
                using var file = File.OpenHandle(Path.Combine(AppContext.BaseDirectory, name));
                // Only opening it as a program sets off the scan; reading it doesn't.
                using var program = CreateFileMappingW(file, IntPtr.Zero, PAGE_READONLY | SEC_IMAGE, 0, 0, null);
            }
            catch
            {
                // Not in this version any more.
            }
        }
    }

    // Call once a channel plays: by then everything a start needs is loaded.
    public static void Remember()
    {
        if (_remembered)
        {
            return;
        }
        _remembered = true;
        _ = Task.Run(() =>
        {
            try
            {
                using var process = Process.GetCurrentProcess();
                File.WriteAllLines(
                    ListPath,
                    process.Modules.Cast<ProcessModule>()
                        .Select(m => m.FileName)
                        .Where(f => f.StartsWith(AppContext.BaseDirectory, StringComparison.OrdinalIgnoreCase))
                        .Select(f => Path.GetRelativePath(AppContext.BaseDirectory, f)));
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "Couldn't save the list of DLLs");
            }
        });
    }
}
