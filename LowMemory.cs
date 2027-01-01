using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;

namespace NotchHUD;

/// <summary>
/// Notices when the PC runs out of memory and makes NotchHUD itself smaller until there is room again: what it does not
/// use goes back to Windows, and Windows may take the rest before it takes anything of the game's. The window leaves
/// out what only looks nice meanwhile (see NotchWindow.Sparing). What is measured stays the same.
/// </summary>
sealed class LowMemory
{
    /// <summary>Seconds in a row it has to be short before the mode starts, and roomy before it ends.</summary>
    internal const int ShortFor = 5, RoomyFor = 60;
    const long Again = 600_000;
    const float CommitShort = 1, CommitRoomy = 2; // GB Windows can still hand out, page file included: at none, programs crash

    public bool On { get; private set; }
    int _short, _roomy;
    long _gaveAt = long.MinValue / 2, _sizeAt = long.MaxValue;
    float _small;
    uint _usual; // the memory priority from before the mode: started with Windows, NotchHUD has a low one already

    /// <summary>Less free memory than this is short, in GB: a tenth of it all, 1 GB at least and 2 at most.</summary>
    internal static float Line(float totalGB) => Math.Clamp(totalGB * 0.1f, 1, 2);

    /// <summary>Call once a second. True when the mode just started or ended.</summary>
    /// <param name="choice">Automatic, Always or Off</param>
    /// <param name="totalGB">0 while nothing is known yet</param>
    public bool Look(string choice, float totalGB, float freeGB, float commitGB)
    {
        bool on = On;
        if (choice == "Always") on = true;
        else if (choice == "Off") on = false;
        else if (totalGB > 0)
        {
            float line = Line(totalGB);
            _short = freeGB < line || commitGB < CommitShort ? _short + 1 : 0;
            _roomy = freeGB > line * 1.6f && commitGB > CommitRoomy ? _roomy + 1 : 0;
            if (!On && _short >= ShortFor) on = true;
            if (On && _roomy >= RoomyFor) on = false;
        }
        if (on == On) return false;
        (On, _short, _roomy) = (on, 0, 0);
        return true;
    }

    /// <summary>Makes NotchHUD small, or lets it be as large as it likes again. Call when <see cref="Look"/> said so.</summary>
    public void Apply(long now)
    {
        if (On)
        {
            if (_usual == 0) _usual = Priority();
            SetPriority(Math.Min(_usual == 0 ? 5 : _usual, 2)); // MEMORY_PRIORITY_LOW: Windows takes these pages first when it needs room
        }
        else if (_usual != 0) { SetPriority(_usual); _usual = 0; }
        (_small, _sizeAt) = (0, long.MaxValue);
        if (On) GiveBack(now);
    }

    /// <summary>Call now and then while the mode is on: gives back again what has gathered since, at most every ten minutes.</summary>
    public void Keep(long now)
    {
        if (!On) return;
        if (now >= _sizeAt)
        {
            _sizeAt = long.MaxValue;
            _small = Size();
            Log.Write($"low memory mode: NotchHUD now uses {_small:0} MB");
        }
        else if (_small > 0 && now - _gaveAt >= Again && Size() > _small * 1.5f) GiveBack(now);
    }

    void GiveBack(long now)
    {
        (_gaveAt, _sizeAt) = (now, now + 60_000); // what is really needed comes back within seconds
        ThreadPool.QueueUserWorkItem(_ =>
        {
            try
            {
                float was = Size();
                GC.Collect(2, GCCollectionMode.Aggressive, true, true);
                GC.WaitForPendingFinalizers();
                SetProcessWorkingSetSize(GetCurrentProcess(), -1, -1);
                Log.Write($"low memory mode: NotchHUD used {was:0} MB and gave back what it does not need");
            }
            catch (Exception ex) { Log.Write("low memory mode: " + ex.Message); }
        });
    }

    /// <summary>1 is the lowest, 5 is normal.</summary>
    internal static void SetPriority(uint priority)
    {
        if (!SetProcessInformation(GetCurrentProcess(), 0 /* ProcessMemoryPriority */, ref priority, sizeof(uint)))
            Log.Write("low memory mode: memory priority not set, error " + Marshal.GetLastWin32Error().ToString(CultureInfo.InvariantCulture));
    }

    /// <summary>The memory NotchHUD takes up right now, in MB, as Task Manager's details call the working set.</summary>
    internal static float Size()
    {
        using var me = Process.GetCurrentProcess();
        return me.WorkingSet64 / 1048576f;
    }

    /// <summary>5 is normal, 0 when Windows does not say.</summary>
    internal static uint Priority()
    {
        uint p = 0;
        return GetProcessInformation(GetCurrentProcess(), 0, ref p, sizeof(uint)) ? p : 0;
    }

    [DllImport("kernel32.dll")] static extern IntPtr GetCurrentProcess();
    [DllImport("kernel32.dll", SetLastError = true)] static extern bool SetProcessWorkingSetSize(IntPtr process, nint min, nint max);
    [DllImport("kernel32.dll", SetLastError = true)] static extern bool SetProcessInformation(IntPtr process, int what, ref uint info, uint size);
    [DllImport("kernel32.dll", SetLastError = true)] static extern bool GetProcessInformation(IntPtr process, int what, ref uint info, uint size);
}

sealed partial class NotchWindow
{
    readonly LowMemory _memory = new();
    long _memoryTold = long.MinValue / 2;

    /// <summary>Low memory mode is on: leave out what only looks nice.</summary>
    internal bool Sparing => _memory.On;

    // What Settings, Performance asks for, held back while memory is short. The settings themselves stay as they are.
    bool Moving => _config.Motion && _config.Animate && !Sparing;
    int ReadingsRate => Math.Clamp(Sparing ? Math.Min(_config.UpdateRate, 2) : _config.UpdateRate, 1, 4);
    int CockpitRate => !_inGame ? ReadingsRate : Math.Clamp(Sparing ? 1 : _config.CockpitGameRate, 1, 4);
    int SensorEvery => Sparing ? Math.Max(_config.SensorSec, 2) : _config.SensorSec;
    int AnimRate => Sparing ? Math.Min(_config.AnimFps, 30) : _config.AnimFps;
    int LyricsRate => Sparing ? Math.Min(_config.CockpitFps, 30) : _config.CockpitFps;

    /// <summary>Once a second.</summary>
    void LookAtMemory(long now)
    {
        float total = _sensors.RamTotalGB, free = total - _sensors.RamUsedGB;
        if (!_memory.Look(_config.LowMemory, total, free, _sensors.CommitFreeGB)) { _memory.Keep(now); return; }
        Log.Write($"low memory mode {(Sparing ? "on" : "off")} ({_config.LowMemory}): {free:0.0} of {total:0.0} GB free, Windows can hand out {_sensors.CommitFreeGB:0.0} GB more");
        _memory.Apply(now);
        _sensors.Every = SensorEvery;
        _drawn = 0;
        // Themes that stop moving would look like a fault. Said once an hour at most, and never over another alert.
        if (!Sparing || _config.LowMemory != "Automatic" || !_config.Alerts || _alert != null || now - _memoryTold < 3_600_000) return;
        _memoryTold = now;
        ShowAlert(new Alert("lowmemory", "Low memory mode", $"{free:0.0} GB free · animations rest until there is room again", Theme.Warn), 5000);
    }
}
