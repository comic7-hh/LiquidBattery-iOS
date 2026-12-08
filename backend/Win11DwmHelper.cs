using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shell;
using Forms = System.Windows.Forms;

namespace LiquidBattery;

internal static class Win11DwmHelper
{
    private const int GWL_EXSTYLE = -20;
    private const int WS_EX_TOOLWINDOW = 0x00000080;
    private const int WS_EX_NOACTIVATE = 0x08000000;

    private const int DWMWA_CLOAK = 13;
    private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
    private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
    private const int DWMWA_BORDER_COLOR = 34;
    private const int DWMWA_SYSTEMBACKDROP_TYPE = 38;

    private static readonly IntPtr HWND_TOPMOST = new(-1);
    private static readonly IntPtr HWND_BOTTOM = new(1);
    private const uint SWP_NOSIZE = 0x0001;
    private const uint SWP_NOMOVE = 0x0002;
    private const uint SWP_NOACTIVATE = 0x0010;
    private const uint SWP_NOOWNERZORDER = 0x0200;

    private const int DWMWCP_ROUND = 2;
    private const int DWMSBT_TRANSIENTWINDOW = 3; // Native Acrylic backdrop for flyouts/menus

    [StructLayout(LayoutKind.Sequential)]
    private struct MARGINS
    {
        public int cxLeftWidth;
        public int cxRightWidth;
        public int cyTopHeight;
        public int cyBottomHeight;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SetWindowPos(
        IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern IntPtr GetShellWindow();

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

    [DllImport("dwmapi.dll")]
    private static extern int DwmExtendFrameIntoClientArea(IntPtr hwnd, ref MARGINS pMarInset);

    public static void ConfigureFramelessAcrylicFlyout(Window window, bool isDark)
    {
        window.WindowStyle = WindowStyle.None;
        window.ResizeMode = ResizeMode.NoResize;
        window.Background = System.Windows.Media.Brushes.Transparent;
        window.ShowInTaskbar = false;
        window.Topmost = true;

        WindowChrome.SetWindowChrome(window, new WindowChrome
        {
            CaptionHeight = 0,
            ResizeBorderThickness = new Thickness(0),
            GlassFrameThickness = new Thickness(-1),
            CornerRadius = new CornerRadius(0),
            UseAeroCaptionButtons = false
        });
    }

    public static void ApplyHwndAcrylicAndRoundCorners(IntPtr hwnd, bool isDark, bool noActivate = false)
    {
        if (hwnd == IntPtr.Zero) return;

        int exStyle = GetWindowLong(hwnd, GWL_EXSTYLE);
        int flags = WS_EX_TOOLWINDOW | (noActivate ? WS_EX_NOACTIVATE : 0);
        SetWindowLong(hwnd, GWL_EXSTYLE, exStyle | flags);

        var source = HwndSource.FromHwnd(hwnd);
        if (source?.CompositionTarget != null)
        {
            source.CompositionTarget.BackgroundColor = Colors.Transparent;
        }

        var margins = new MARGINS { cxLeftWidth = -1, cxRightWidth = -1, cyTopHeight = -1, cyBottomHeight = -1 };
        DwmExtendFrameIntoClientArea(hwnd, ref margins);

        int roundPref = DWMWCP_ROUND;
        DwmSetWindowAttribute(hwnd, DWMWA_WINDOW_CORNER_PREFERENCE, ref roundPref, sizeof(int));

        int backdrop = DWMSBT_TRANSIENTWINDOW;
        DwmSetWindowAttribute(hwnd, DWMWA_SYSTEMBACKDROP_TYPE, ref backdrop, sizeof(int));

        UpdateDarkMode(hwnd, isDark);
    }

    public static System.Windows.Media.Color ParseHexColor(string? hex, System.Windows.Media.Color fallback)
    {
        if (string.IsNullOrWhiteSpace(hex)) return fallback;
        try
        {
            var obj = System.Windows.Media.ColorConverter.ConvertFromString(hex.Trim());
            if (obj is System.Windows.Media.Color c) return c;
        }
        catch { }
        return fallback;
    }

    public static void UpdateDarkMode(IntPtr hwnd, bool isDark)
    {
        if (hwnd == IntPtr.Zero) return;
        int dark = isDark ? 1 : 0;
        DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref dark, sizeof(int));
    }

    /// <summary>
    /// Atomically hides or reveals the window at the DWM compositor level without triggering
    /// Win32 SW_HIDE/SW_SHOW (which tears down WebView2's GPU SwapChain and causes blank frames).
    /// </summary>
    public static void SetWindowCloaked(IntPtr hwnd, bool cloak)
    {
        if (hwnd == IntPtr.Zero) return;
        int val = cloak ? 1 : 0;
        DwmSetWindowAttribute(hwnd, DWMWA_CLOAK, ref val, sizeof(int));
    }

    public static void SendToBottomNoActivate(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero) return;
        SetWindowPos(hwnd, HWND_BOTTOM, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | SWP_NOOWNERZORDER);
    }

    public static void BringToTopmost(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero) return;
        SetWindowPos(hwnd, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
    }

    public static void FocusWindow(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero) return;
        SetForegroundWindow(hwnd);
    }

    public static void YieldFocusToShell()
    {
        var shell = GetShellWindow();
        if (shell != IntPtr.Zero)
        {
            SetForegroundWindow(shell);
        }
    }

    public static (double DipLeft, double DipTop) AnchorAboveTaskbarRight(Visual visual, double widthDip, double heightDip, double marginRight = 12, double marginBottom = 10)
    {
        var cursorPos = Forms.Cursor.Position;
        var screen = Forms.Screen.FromPoint(cursorPos);
        var work = screen.WorkingArea;

        double scaleX = 1.0, scaleY = 1.0;
        var source = PresentationSource.FromVisual(visual);
        if (source?.CompositionTarget != null)
        {
            scaleX = source.CompositionTarget.TransformToDevice.M11;
            scaleY = source.CompositionTarget.TransformToDevice.M22;
        }
        else
        {
            var dpi = VisualTreeHelper.GetDpi(visual);
            scaleX = dpi.DpiScaleX;
            scaleY = dpi.DpiScaleY;
        }

        double workRightDip = work.Right / scaleX;
        double workBottomDip = work.Bottom / scaleY;
        double workLeftDip = work.Left / scaleX;
        double workTopDip = work.Top / scaleY;

        double dipLeft = Math.Max(workLeftDip + 8, workRightDip - widthDip - marginRight);
        double dipTop = Math.Max(workTopDip + 8, workBottomDip - heightDip - marginBottom);
        return (dipLeft, dipTop);
    }
}
