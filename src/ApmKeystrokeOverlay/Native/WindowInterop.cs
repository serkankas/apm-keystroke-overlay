using System.Runtime.InteropServices;

namespace ApmKeystrokeOverlay.Native;

/// <summary>
/// P/Invoke helpers to make a WPF window fully click-through (mouse events pass to whatever is behind it).
/// Verified approach (see 02_plan.md feasibility table): GWL_EXSTYLE with WS_EX_TRANSPARENT | WS_EX_LAYERED.
/// </summary>
internal static class WindowInterop
{
    private const int GWL_EXSTYLE = -20;
    private const int WS_EX_TRANSPARENT = 0x00000020;
    private const int WS_EX_LAYERED = 0x00080000;

    [DllImport("user32.dll", SetLastError = true)]
    private static extern int GetWindowLong(IntPtr hwnd, int index);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern int SetWindowLong(IntPtr hwnd, int index, int newStyle);

    public static void MakeClickThrough(IntPtr hwnd)
    {
        int extendedStyle = GetWindowLong(hwnd, GWL_EXSTYLE);
        SetWindowLong(hwnd, GWL_EXSTYLE, extendedStyle | WS_EX_TRANSPARENT | WS_EX_LAYERED);
    }
}
