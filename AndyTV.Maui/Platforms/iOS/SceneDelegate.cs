using AndyTV.Maui.Services;
using Foundation;
using UIKit;

namespace AndyTV.Maui;

[Register("SceneDelegate")]
public class SceneDelegate : MauiUISceneDelegate
{
    // From iOS 27 on. Older versions ask the AppDelegate.
    [Export("supportedInterfaceOrientationsForWindowScene:")]
    public UIInterfaceOrientationMask GetSupportedInterfaceOrientations(UIWindowScene _) => ScreenRotation.Allowed;
}
