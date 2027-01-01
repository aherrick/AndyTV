using System.Diagnostics;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace AndyTV;

// Run at Startup, for this user only and without admin rights. Velopack keeps the exe at a stable path across updates.
//
// Windows gets to the Run key 10 to 15 s after you sign in, and then starts its programs one by one. A task runs after 3 s, so
// that's what starts AndyTV. The Run key stays as the backup, and it's what Windows lists under its own startup apps.
static class StartupHelper
{
    public const string TaskArg = "--sign-in";
    public const string RunKeyArg = "--run-key";

    private const string AppName = "AndyTV";
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

    // Windows' own switch for each startup app, in Settings and Task Manager.
    private const string SwitchKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";

    // Only until you sign out, when Windows drops it.
    private const string StartedKey = @"Software\AndyTV\StartedSinceSignIn";

    private static readonly string TaskName = $"AndyTV for {Environment.UserName}";

#pragma warning disable SYSLIB1054 // Use LibraryImport - not worth enabling unsafe blocks for one call
    [DllImport("user32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern IntPtr FindWindowW(string className, string title);
#pragma warning restore SYSLIB1054

    public static bool IsEnabled
    {
        get
        {
            using var run = Registry.CurrentUser.OpenSubKey(RunKey);
            using var switches = Registry.CurrentUser.OpenSubKey(SwitchKey);
            // Off is an odd first byte.
            var switchedOff = switches?.GetValue(AppName) is byte[] { Length: > 0 } state && state[0] % 2 == 1;
            return run?.GetValue(AppName) is not null && !switchedOff;
        }
        set
        {
            using var run = Registry.CurrentUser.CreateSubKey(RunKey);
            using var switches = Registry.CurrentUser.CreateSubKey(SwitchKey);
            if (value)
            {
                run.SetValue(AppName, $"\"{Environment.ProcessPath}\" {RunKeyArg}");
            }
            else
            {
                run.DeleteValue(AppName, throwOnMissingValue: false);
            }
            switches.DeleteValue(AppName, throwOnMissingValue: false);
            SetTask(value);
        }
    }

    // Keeps the Run key from starting AndyTV again when the task already has and you've closed it since.
    public static bool StartedSinceSignIn
    {
        get
        {
            using var started = Registry.CurrentUser.OpenSubKey(StartedKey);
            return started is not null;
        }
    }

    public static void NoteStart() =>
        Registry.CurrentUser.CreateSubKey(StartedKey, writable: true, RegistryOptions.Volatile).Dispose();

    // What the task runs. It has Explorer start AndyTV, as Explorer does from the Run key: a program that a task starts itself
    // doesn't get the focus, and then the taskbar stays over the picture.
    public static void StartAfterSignIn()
    {
        if (!IsEnabled)
        {
            return;
        }

        var waited = Stopwatch.StartNew();
        while (!IsWindowsReady())
        {
            if (waited.Elapsed.TotalSeconds > 15)
            {
                Logger.Warn("[STARTUP] No taskbar or network yet, so the Run key starts AndyTV");
                return;
            }
            Thread.Sleep(100);
        }
        Logger.Info($"[STARTUP] Signed in, Windows was ready after {waited.ElapsedMilliseconds} ms");
        Process.Start("explorer.exe", $"\"{Environment.ProcessPath}\"");
    }

    // The taskbar is there for AndyTV to cover, and the router has answered, so the channels can load.
    private static bool IsWindowsReady() =>
        FindWindowW("Shell_TrayWnd", null) != IntPtr.Zero
        && NetworkInterface.GetAllNetworkInterfaces().Any(n =>
            n.OperationalStatus == OperationalStatus.Up && n.GetIPProperties().GatewayAddresses.Count > 0);

    private static void SetTask(bool enabled)
    {
        try
        {
            dynamic scheduler = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service"));
            scheduler.Connect();
            var folder = scheduler.GetFolder(@"\");
            if (!enabled)
            {
                folder.DeleteTask(TaskName, 0);
                return;
            }

            const int atSignIn = 9, runProgram = 0, createOrUpdate = 6, asSignedInUser = 3;
            var task = scheduler.NewTask(0);
            var trigger = task.Triggers.Create(atSignIn);
            trigger.UserId = $@"{Environment.UserDomainName}\{Environment.UserName}";
            // The taskbar is still settling in right after you sign in.
            trigger.Delay = "PT3S";
            var action = task.Actions.Create(runProgram);
            action.Path = Environment.ProcessPath;
            action.Arguments = TaskArg;
            task.Settings.DisallowStartIfOnBatteries = false;
            // Normal, where tasks are otherwise below that.
            task.Settings.Priority = 4;
            folder.RegisterTaskDefinition(TaskName, task, createOrUpdate, null, null, asSignedInUser);
        }
        catch (FileNotFoundException)
        {
            // There was none to delete.
        }
        catch (Exception ex)
        {
            // The Run key still starts AndyTV, only later.
            Logger.Error(ex, "Couldn't change the sign-in task");
        }
    }
}
