# Sets the scaling of the first screen for the GitHub machine, by steps from what Windows recommends (100, 125, 150, 175 %…).
# It changes the display settings of the account it runs in: not for a PC somebody works on.
param([int]$Steps)
if (-not $env:GITHUB_ACTIONS) { throw 'only for the machines of GitHub' }
Add-Type @'
using System; using System.Runtime.InteropServices;
public static class Scaling {
    [DllImport("user32.dll")] public static extern bool SystemParametersInfo(int action, int value, IntPtr p, int flags);
    [DllImport("user32.dll")] public static extern bool SetProcessDpiAwarenessContext(IntPtr context);
    [DllImport("user32.dll")] public static extern IntPtr MonitorFromPoint(long at, int flags);
    [DllImport("shcore.dll")] public static extern int GetDpiForMonitor(IntPtr monitor, int type, out int x, out int y);
}
'@
[void][Scaling]::SetProcessDpiAwarenessContext([IntPtr]-4)
[void][Scaling]::SystemParametersInfo(0x9F, $Steps, [IntPtr]::Zero, 1)
Start-Sleep 3
$x = 0; $y = 0
[void][Scaling]::GetDpiForMonitor([Scaling]::MonitorFromPoint(0, 1), 0, [ref]$x, [ref]$y)
"the screen now has $x dots per inch ($([math]::Round($x / 0.96)) %)"
