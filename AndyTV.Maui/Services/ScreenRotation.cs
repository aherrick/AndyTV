using UIKit;

namespace AndyTV.Maui.Services;

public enum RotationLock
{
    None,
    Horizontal,
    Vertical,
}

// Turns the screen and keeps it that way, even while the phone's own rotation lock is on.
public static class ScreenRotation
{
    // What the app and scene delegates answer when iOS asks which ways the screen may turn.
    public static UIInterfaceOrientationMask Allowed { get; private set; } = UIInterfaceOrientationMask.All;

    public static void Set(RotationLock rotationLock)
    {
        var allowed = rotationLock switch
        {
            RotationLock.Horizontal => UIInterfaceOrientationMask.Landscape,
            RotationLock.Vertical => UIInterfaceOrientationMask.Portrait,
            _ => UIInterfaceOrientationMask.All,
        };
        if (allowed == Allowed)
        {
            return;
        }
        Allowed = allowed;

        // Before iOS 16 an app can't turn the screen by itself, so there a lock takes hold the next time the phone turns.
        if (!OperatingSystem.IsIOSVersionAtLeast(16))
        {
            UIViewController.AttemptRotationToDeviceOrientation();
            return;
        }

        // iOS has to ask again which ways are allowed first: it refuses to turn to one that it thinks isn't.
        var window = WindowStateManager.Default.GetCurrentUIWindow();
        window?.RootViewController?.SetNeedsUpdateOfSupportedInterfaceOrientations();
        window?.WindowScene?.RequestGeometryUpdate(new UIWindowSceneGeometryPreferencesIOS(allowed), null);
    }
}
