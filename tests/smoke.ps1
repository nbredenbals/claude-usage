# Starts the app, opens its menu like a click on the tray icon would, and checks that it keeps running.
param([Parameter(Mandatory)] [string] $Exe)
$ErrorActionPreference = 'Stop'

Add-Type @'
using System;
using System.Runtime.InteropServices;
public static class Native
{
    public delegate bool EnumProc(IntPtr window, IntPtr data);
    [DllImport("user32.dll")] public static extern bool EnumWindows(EnumProc callback, IntPtr data);
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr window, uint message, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);

    const uint TrayMouseMessage = 0x0400 + 1024; // What WinForms' NotifyIcon listens to.

    static void ForEachWindow(int processId, Action<IntPtr> action)
    {
        EnumWindows((window, _) =>
        {
            uint owner;
            GetWindowThreadProcessId(window, out owner);
            if (owner == processId) action(window);
            return true;
        }, IntPtr.Zero);
    }

    public static void ClickTrayIcon(int processId)
    {
        ForEachWindow(processId, window =>
        {
            PostMessage(window, TrayMouseMessage, IntPtr.Zero, (IntPtr)0x0201); // Left button down
            PostMessage(window, TrayMouseMessage, IntPtr.Zero, (IntPtr)0x0202); // Left button up
        });
    }

    public static int VisibleWindows(int processId)
    {
        var count = 0;
        ForEachWindow(processId, window => { if (IsWindowVisible(window)) count++; });
        return count;
    }
}
'@

$app = Start-Process $Exe -PassThru
try {
    if ($app.WaitForExit(8000)) { throw "The app exited on startup with code $($app.ExitCode)." }

    [void][Native]::SetCursorPos(300, 300)
    [Native]::ClickTrayIcon($app.Id)
    Start-Sleep 2
    if ([Native]::VisibleWindows($app.Id) -eq 0) { throw 'The menu did not open.' }

    # Move over and away from the open menu, so that it handles mouse input.
    foreach ($offset in 0..40) {
        [void][Native]::SetCursorPos(200 + 5 * $offset, 200 + 5 * $offset)
        Start-Sleep -Milliseconds 50
    }
    if ($app.WaitForExit(3000)) { throw "The app crashed with its menu open, code $($app.ExitCode)." }
    'The app starts, opens its menu and keeps running.'
}
finally {
    if (-not $app.HasExited) { Stop-Process -Id $app.Id }
}
