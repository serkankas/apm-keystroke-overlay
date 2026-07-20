using System.Runtime.InteropServices;

namespace ApmKeystrokeOverlay.Native;

/// <summary>
/// The app is a WinExe (no console by default — tray apps shouldn't pop a black window on every
/// launch). Passing `--debug` on the command line attaches a console so APM/event activity can be
/// watched live while testing, without needing to ship a whole logging UI for MVP.
/// </summary>
internal static class DebugConsole
{
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool AllocConsole();

    public static bool IsEnabled { get; } = Environment.GetCommandLineArgs().Contains("--debug");

    public static void AttachIfEnabled()
    {
        if (IsEnabled)
        {
            AllocConsole();
            Console.WriteLine("[debug] APM Keystroke Overlay — verbose console attached.");
        }
    }
}
