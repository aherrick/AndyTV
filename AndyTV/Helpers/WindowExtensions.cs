using System.Runtime.InteropServices;

namespace AndyTV;

// A window's border, state and bounds before fullscreen, so leaving fullscreen puts it back.
readonly record struct WindowLayout(FormBorderStyle Border, FormWindowState State, Rectangle Bounds);

// The half of the screen a window takes beside another.
enum ScreenHalf
{
    Left,
    Right,
}

static class WindowExtensions
{
    private const int DWMWA_EXTENDED_FRAME_BOUNDS = 9;

#pragma warning disable SYSLIB1054 // Use LibraryImport - not worth enabling unsafe blocks for one call
    [DllImport("dwmapi.dll")]
    private static extern int DwmGetWindowAttribute(IntPtr hwnd, int attribute, out NativeRect value, int size);
#pragma warning restore SYSLIB1054

    private readonly record struct NativeRect(int Left, int Top, int Right, int Bottom);

    // Fullscreen, over the whole screen or as a half beside another window.
    public static bool IsBorderless(this Form form) =>
        form.FormBorderStyle == FormBorderStyle.None;

    // Borderless over the whole screen rather than a half.
    public static bool CoversScreen(this Form form) =>
        form.IsBorderless() && form.Bounds == Screen.PrimaryScreen.Bounds;

    // Returns the layout ExitFullscreen restores.
    public static WindowLayout EnterFullscreen(this Form form)
    {
        var layout = new WindowLayout(form.FormBorderStyle, form.WindowState, form.Bounds);
        form.SetBorderless(Screen.PrimaryScreen.Bounds);
        return layout;
    }

    // With no saved layout (the window started fullscreen), it leaves fullscreen maximized.
    public static void ExitFullscreen(this Form form, WindowLayout? layout)
    {
        var (border, state, bounds) = layout ?? new(FormBorderStyle.Sizable, FormWindowState.Maximized, default);
        form.FormBorderStyle = border;
        form.WindowState = state;
        if (state == FormWindowState.Normal)
        {
            form.Bounds = bounds;
        }
    }

    // Half the screen, so two windows sit side by side. Borderless halves cover the whole screen;
    // bordered halves fill the working area, leaving the taskbar visible, as Windows Snap does.
    public static void SnapToHalf(this Form form, ScreenHalf side, bool bordered)
    {
        var area = bordered ? Screen.PrimaryScreen.WorkingArea : Screen.PrimaryScreen.Bounds;
        var leftWidth = area.Width / 2;
        var half = side == ScreenHalf.Left
            ? area with { Width = leftWidth }
            : area with { X = area.X + leftWidth, Width = area.Width - leftWidth };
        if (!bordered)
        {
            form.SetBorderless(half);
            return;
        }

        form.FormBorderStyle = FormBorderStyle.Sizable;
        form.WindowState = FormWindowState.Normal;
        form.Bounds = half;
        // Windows adds an invisible resize border around the visible frame. Growing the window by it
        // makes the two visible frames meet in the middle and reach the screen edges.
        if (DwmGetWindowAttribute(form.Handle, DWMWA_EXTENDED_FRAME_BOUNDS, out var frame, Marshal.SizeOf<NativeRect>()) == 0)
        {
            var bounds = form.Bounds;
            form.Bounds = Rectangle.FromLTRB(
                half.Left - (frame.Left - bounds.Left),
                half.Top - (frame.Top - bounds.Top),
                half.Right + (bounds.Right - frame.Right),
                half.Bottom + (bounds.Bottom - frame.Bottom)
            );
        }
    }

    private static void SetBorderless(this Form form, Rectangle bounds)
    {
        form.FormBorderStyle = FormBorderStyle.None;
        form.WindowState = FormWindowState.Normal;
        form.Bounds = bounds;
    }
}
