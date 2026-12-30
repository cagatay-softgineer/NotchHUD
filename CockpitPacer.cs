using System.Diagnostics;
using System.Runtime.InteropServices;

namespace NotchHUD;

/// <summary>
/// Calls back on the window's thread at an even rate, for lyrics that move smoothly. The timer of Windows Forms only
/// ticks in steps of about 16 ms, so 30 a second came out as 21 and 60 as 32. This one waits on a high-resolution
/// timer of its own, keeps to a schedule instead of adding up delays, and never goes past the screen's own rate.
/// A tick is never queued while the last one is still being drawn.
/// </summary>
sealed class Pacer : IDisposable
{
    readonly Control _owner;
    readonly Action _tick;
    readonly Thread _thread;
    readonly AutoResetEvent _wake = new(false);
    readonly IntPtr _timer;
    volatile bool _on, _stop;
    volatile float _fps = 60, _hz = 60;
    int _busy;

    public Pacer(Control owner, Action tick)
    {
        (_owner, _tick) = (owner, tick);
        const uint HighResolution = 2, AllAccess = 0x1F0003;
        _timer = CreateWaitableTimerExW(IntPtr.Zero, null, HighResolution, AllAccess);
        if (_timer == IntPtr.Zero) _timer = CreateWaitableTimerExW(IntPtr.Zero, null, 0, AllAccess); // before Windows 10 1803
        _thread = new Thread(Run) { IsBackground = true, Name = "Cockpit lyrics", Priority = ThreadPriority.AboveNormal };
        _thread.Start();
    }

    public bool Enabled => _on;

    /// <summary>Pictures a second wanted, and the screen's refresh rate, which is the most that can be seen.</summary>
    public void Start(float fps, float hz)
    {
        (_fps, _hz) = (fps, hz > 20 ? hz : 60);
        if (!_on) { _on = true; _wake.Set(); }
    }

    public void Stop() => _on = false;

    /// <summary>Ticks a second: the wish, at most the screen's rate.</summary>
    public float Rate => Math.Min(_fps, _hz);

    void Run()
    {
        var clock = Stopwatch.StartNew();
        double next = 0;
        while (!_stop)
        {
            if (!_on) { _wake.WaitOne(); next = clock.Elapsed.TotalMilliseconds; continue; }
            double period = 1000.0 / Math.Max(1, Rate), now = clock.Elapsed.TotalMilliseconds;
            next += period;
            if (next < now - period) next = now + period; // fell behind: start over, without a burst
            double wait = next - now;
            if (wait > 0.5) Sleep(wait);
            if (_stop || !_on) continue;
            if (Interlocked.CompareExchange(ref _busy, 1, 0) != 0) continue; // the last picture is still being drawn
            try
            {
                if (!_owner.IsHandleCreated || _owner.IsDisposed) { _busy = 0; continue; }
                _owner.BeginInvoke(() => { try { if (_on) _tick(); } finally { Volatile.Write(ref _busy, 0); } });
            }
            catch { _busy = 0; } // the window is going away
        }
    }

    void Sleep(double ms)
    {
        if (_timer == IntPtr.Zero) { Thread.Sleep(Math.Max(1, (int)ms)); return; }
        long due = -(long)(ms * 10_000); // relative, in 100 ns
        if (SetWaitableTimer(_timer, ref due, 0, IntPtr.Zero, IntPtr.Zero, false)) WaitForSingleObject(_timer, 1000);
        else Thread.Sleep(Math.Max(1, (int)ms));
    }

    public void Dispose()
    {
        _stop = true;
        _on = false;
        _wake.Set();
        _thread.Join(500);
        _wake.Dispose();
        if (_timer != IntPtr.Zero) CloseHandle(_timer);
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr CreateWaitableTimerExW(IntPtr attributes, string? name, uint flags, uint access);
    [DllImport("kernel32.dll")] static extern bool SetWaitableTimer(IntPtr timer, ref long due, int period, IntPtr routine, IntPtr arg, bool resume);
    [DllImport("kernel32.dll")] static extern uint WaitForSingleObject(IntPtr handle, uint ms);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);
}
