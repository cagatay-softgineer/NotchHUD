using System.Runtime.InteropServices;
using System.Text.Json;

namespace NotchHUD;

/// <summary>What the PC switches to while a game runs. Empty and 0 leave things as they are.</summary>
public sealed class ModeSet
{
    public string Power { get; set; } = "";       // power plan
    public int Hz { get; set; }                   // refresh rate of the game's screen, -1 the highest
    public string Sound { get; set; } = "";       // where sound comes out
    public string SoundName { get; set; } = "";
    public string Theme { get; set; } = "";       // of the Cockpit
    [System.Text.Json.Serialization.JsonIgnore] public bool Empty => Power.Length == 0 && Hz == 0 && Sound.Length == 0 && Theme.Length == 0;
}

/// <summary>How things were before a game, kept on disk until they are put back, so a crash does not leave the PC changed.</summary>
sealed class ModeBefore
{
    public string Game { get; set; } = "";
    public string Power { get; set; } = "";
    public string PowerSet { get; set; } = "";
    public string Screen { get; set; } = "";
    public int Hz { get; set; }
    public int HzSet { get; set; }
    public string Sound { get; set; } = "";
    public string SoundSet { get; set; } = "";
}

/// <summary>
/// Automatic game mode: power plan, refresh rate and sound output for games, and everything back afterwards.
/// What was changed by hand in the meantime stays as it is.
/// </summary>
static class GameMode
{
    static string FilePath => Path.Combine(Log.Folder, "gamemode.json");
    static readonly object Gate = new();
    static ModeBefore? _before;

    /// <summary>Switches over. Returns what was done, for the pop-up.</summary>
    public static List<string> Begin(ModeSet set, string game, IntPtr window)
    {
        var done = new List<string>();
        lock (Gate)
        {
            if (_before != null) End();
            var b = new ModeBefore { Game = game };
            string screen = window != IntPtr.Zero ? Screen.FromHandle(window).DeviceName : Screen.PrimaryScreen?.DeviceName ?? "";
            string plan = set.Power.Length > 0 ? Power.Active() : "";
            if (plan.Length > 0 && !Same(plan, set.Power) && Power.Plans().Any(p => Same(p.Id, set.Power))) (b.Power, b.PowerSet) = (plan, set.Power);
            if (set.Hz != 0 && Display.Now(screen) is { Hz: > 0 } now)
            {
                int want = set.Hz < 0 ? Display.Rates(screen).DefaultIfEmpty(0).Max() : set.Hz;
                if (want > 0 && want != now.Hz && Display.Rates(screen).Contains(want)) (b.Screen, b.Hz, b.HzSet) = (screen, now.Hz, want);
            }
            if (set.Sound.Length > 0 && Sound.Now() is { Length: > 0 } sound && sound != set.Sound && Sound.Outputs().Any(o => o.Id == set.Sound)) (b.Sound, b.SoundSet) = (sound, set.Sound);
            if (b.PowerSet.Length == 0 && b.HzSet == 0 && b.SoundSet.Length == 0) return done;

            // Written down before anything changes.
            _before = b;
            Keep();
            if (b.PowerSet.Length > 0 && Power.Use(b.PowerSet)) done.Add(Power.Plans().First(p => Same(p.Id, b.PowerSet)).Name);
            if (b.HzSet > 0 && Display.Set(b.Screen, b.HzSet)) done.Add($"{b.HzSet} Hz");
            if (b.SoundSet.Length > 0 && Sound.Use(b.SoundSet)) done.Add(Sound.Outputs().First(o => o.Id == b.SoundSet).Name);
            Log.Write($"game mode for {game}: {(done.Count > 0 ? string.Join(", ", done) : "nothing could be changed")}");
        }
        return done;
    }

    /// <summary>Puts back what was switched and is still as it was left.</summary>
    public static void End()
    {
        lock (Gate)
        {
            var b = _before ?? (File.Exists(FilePath) ? SafeFile.Read<ModeBefore>(FilePath) : null);
            _before = null;
            if (b == null) return;
            var back = new List<string>();
            try { if (b.PowerSet.Length > 0 && Same(Power.Active(), b.PowerSet) && Power.Use(b.Power)) back.Add("power plan"); } catch (Exception ex) { Log.Write("power plan: " + ex.Message); }
            try { if (b.HzSet > 0 && Display.Now(b.Screen).Hz == b.HzSet && Display.Set(b.Screen, b.Hz)) back.Add($"{b.Hz} Hz"); } catch (Exception ex) { Log.Write("refresh rate: " + ex.Message); }
            try { if (b.SoundSet.Length > 0 && Sound.Now() == b.SoundSet && Sound.Use(b.Sound)) back.Add("sound output"); } catch (Exception ex) { Log.Write("sound output: " + ex.Message); }
            if (back.Count > 0) Log.Write("game mode over, back to the old " + string.Join(", ", back));
            try { File.Delete(FilePath); File.Delete(FilePath + ".bak"); } catch { }
        }
    }

    static void Keep()
    {
        if (Config.ReadOnly) return;
        try { SafeFile.Write(FilePath, JsonSerializer.Serialize(_before)); }
        catch (Exception ex) { Log.Write("game mode: " + ex.Message); }
    }

    static bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
}

/// <summary>Windows' power plans.</summary>
static class Power
{
    public static string Active()
    {
        if (PowerGetActiveScheme(IntPtr.Zero, out IntPtr p) != 0) return "";
        try { return Marshal.PtrToStructure<Guid>(p).ToString(); } finally { LocalFree(p); }
    }

    public static bool Use(string id) => Guid.TryParse(id, out var g) && PowerSetActiveScheme(IntPtr.Zero, ref g) == 0;

    public static List<(string Id, string Name)> Plans()
    {
        var list = new List<(string, string)>();
        for (uint i = 0; i < 50; i++)
        {
            uint size = 16;
            var g = Guid.Empty;
            if (PowerEnumerate(IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, 16, i, ref g, ref size) != 0) break;
            uint bytes = 1024;
            var name = new byte[bytes];
            string text = PowerReadFriendlyName(IntPtr.Zero, ref g, IntPtr.Zero, IntPtr.Zero, name, ref bytes) == 0 && bytes >= 2 ? System.Text.Encoding.Unicode.GetString(name, 0, (int)bytes - 2) : g.ToString();
            list.Add((g.ToString(), text));
        }
        return list;
    }

    [DllImport("powrprof.dll")] static extern uint PowerGetActiveScheme(IntPtr root, out IntPtr scheme);
    [DllImport("powrprof.dll")] static extern uint PowerSetActiveScheme(IntPtr root, ref Guid scheme);
    [DllImport("powrprof.dll")] static extern uint PowerEnumerate(IntPtr root, IntPtr scheme, IntPtr sub, uint flags, uint index, ref Guid buffer, ref uint size);
    [DllImport("powrprof.dll")] static extern uint PowerReadFriendlyName(IntPtr root, ref Guid scheme, IntPtr sub, IntPtr setting, byte[] buffer, ref uint size);
    [DllImport("kernel32.dll")] static extern IntPtr LocalFree(IntPtr p);
}

/// <summary>Refresh rates of a screen at the resolution it has now.</summary>
static class Display
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct DEVMODE
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmDeviceName;
        public ushort dmSpecVersion, dmDriverVersion, dmSize, dmDriverExtra;
        public uint dmFields;
        public int dmPositionX, dmPositionY;
        public uint dmDisplayOrientation, dmDisplayFixedOutput;
        public short dmColor, dmDuplex, dmYResolution, dmTTOption, dmCollate;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmFormName;
        public ushort dmLogPixels;
        public uint dmBitsPerPel, dmPelsWidth, dmPelsHeight, dmDisplayFlags, dmDisplayFrequency;
        public uint dmICMMethod, dmICMIntent, dmMediaType, dmDitherType, dmReserved1, dmReserved2, dmPanningWidth, dmPanningHeight;
    }

    static DEVMODE Empty() => new() { dmDeviceName = "", dmFormName = "", dmSize = (ushort)Marshal.SizeOf<DEVMODE>() };

    public static (int W, int H, int Hz) Now(string screen)
    {
        var m = Empty();
        return EnumDisplaySettingsW(screen, -1, ref m) ? ((int)m.dmPelsWidth, (int)m.dmPelsHeight, (int)m.dmDisplayFrequency) : default;
    }

    public static List<int> Rates(string screen)
    {
        var now = Now(screen);
        var rates = new SortedSet<int>();
        var m = Empty();
        for (int i = 0; EnumDisplaySettingsW(screen, i, ref m); i++)
            if (m.dmPelsWidth == now.W && m.dmPelsHeight == now.H && m.dmDisplayFrequency > 1) rates.Add((int)m.dmDisplayFrequency);
        return rates.ToList();
    }

    /// <summary>Tried first; for this session of Windows only, so a restart always brings the old rate back.</summary>
    public static bool Set(string screen, int hz, bool tryOnly = false)
    {
        var m = Empty();
        if (!EnumDisplaySettingsW(screen, -1, ref m)) return false;
        m.dmDisplayFrequency = (uint)hz;
        m.dmFields = 0x400000; // the frequency and nothing else
        if (ChangeDisplaySettingsExW(screen, ref m, IntPtr.Zero, 2, IntPtr.Zero) != 0) return false;
        return tryOnly || ChangeDisplaySettingsExW(screen, ref m, IntPtr.Zero, 0, IntPtr.Zero) == 0;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool EnumDisplaySettingsW(string device, int mode, ref DEVMODE dm);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int ChangeDisplaySettingsExW(string device, ref DEVMODE dm, IntPtr wnd, uint flags, IntPtr param);
}

/// <summary>Where Windows plays sound.</summary>
static class Sound
{
    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class Enumerator { }
    [ComImport, Guid("870AF99C-171D-4F9E-AF0D-E63DF40C2BC9")] class Policy { }

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceEnumerator
    {
        [PreserveSig] int EnumAudioEndpoints(int flow, int state, out IMMDeviceCollection list);
        [PreserveSig] int GetDefaultAudioEndpoint(int flow, int role, out IMMDevice device);
    }

    [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceCollection
    {
        [PreserveSig] int GetCount(out int n);
        [PreserveSig] int Item(int i, out IMMDevice device);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDevice
    {
        [PreserveSig] int Activate(ref Guid id, int context, IntPtr activation, [MarshalAs(UnmanagedType.IUnknown)] out object o);
        [PreserveSig] int OpenPropertyStore(int access, out IPropertyStore store);
        [PreserveSig] int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
    }

    [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IPropertyStore
    {
        [PreserveSig] int GetCount(out int n);
        [PreserveSig] int GetAt(int i, out PropertyKey key);
        [PreserveSig] int GetValue(ref PropertyKey key, out PropVariant value);
    }

    // Windows has no documented way to change the default output; its own control panel uses this one, unchanged since Windows 7.
    [ComImport, Guid("F8679F50-850A-41CF-9C72-430F290290C8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IPolicyConfig
    {
        void GetMixFormat(); void GetDeviceFormat(); void ResetDeviceFormat(); void SetDeviceFormat(); void GetProcessingPeriod(); void SetProcessingPeriod(); void GetShareMode(); void SetShareMode(); void GetPropertyValue(); void SetPropertyValue();
        [PreserveSig] int SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string id, int role);
    }

    [StructLayout(LayoutKind.Sequential)] struct PropertyKey { public Guid Id; public int Pid; }
    [StructLayout(LayoutKind.Explicit, Size = 24)] struct PropVariant { [FieldOffset(0)] public ushort Type; [FieldOffset(8)] public IntPtr Text; }

    public static string Now()
    {
        try { return ((IMMDeviceEnumerator)new Enumerator()).GetDefaultAudioEndpoint(0, 1, out var d) == 0 && d.GetId(out string id) == 0 ? id : ""; }
        catch (Exception ex) { Log.Write("sound output: " + ex.Message); return ""; }
    }

    public static List<(string Id, string Name)> Outputs()
    {
        var list = new List<(string, string)>();
#if TESTS
        if (Listener.Pretend != null) return new() { ("{0.0.0.00000000}.{sonix}", "Sonix Z7"), ("{0.0.0.00000000}.{vela}", "Vela 5") }; // the same on every PC
#endif
        try
        {
            if (((IMMDeviceEnumerator)new Enumerator()).EnumAudioEndpoints(0, 1, out var all) != 0 || all.GetCount(out int n) != 0) return list;
            for (int i = 0; i < n; i++)
            {
                if (all.Item(i, out var d) != 0 || d.GetId(out string id) != 0) continue;
                string name = id;
                var key = new PropertyKey { Id = new Guid("A45C254E-DF1C-4EFD-8020-67D146A850E0"), Pid = 14 };
                if (d.OpenPropertyStore(0, out var store) == 0 && store.GetValue(ref key, out var v) == 0)
                {
                    if (v.Type == 31) name = Marshal.PtrToStringUni(v.Text) ?? id;
                    PropVariantClear(ref v);
                }
                list.Add((id, name));
            }
        }
        catch (Exception ex) { Log.Write("sound outputs: " + ex.Message); }
        return list;
    }

    public static bool Use(string id)
    {
        try
        {
            var p = (IPolicyConfig)new Policy();
            // For programs in general, for media and for calls.
            return p.SetDefaultEndpoint(id, 0) == 0 & p.SetDefaultEndpoint(id, 1) == 0 & p.SetDefaultEndpoint(id, 2) == 0;
        }
        catch (Exception ex) { Log.Write("sound output: " + ex.Message); return false; }
    }

    [DllImport("ole32.dll")] static extern int PropVariantClear(ref PropVariant v);
}

/// <summary>What the notch does for game mode, the weekly report and the upgrade advice.</summary>
sealed partial class NotchWindow
{
    string _modeTheme = "";
    string _modeText = "";
    UpgradeForm? _upgradeForm;
    WeekForm? _weekForm;

    ModeSet ModeFor(string key) => _config.GameModes.TryGetValue(key, out var own) ? own : _config.Mode;

    void BeginMode(GameSession s, IntPtr window)
    {
        if (!_config.GameModeOn || s.Casual) return;
        var set = ModeFor(s.Key == "Minecraft" ? "Minecraft" : s.Key);
        _modeTheme = set.Theme;
        if (set.Empty) return;
        ThreadPool.QueueUserWorkItem(_ =>
        {
            try { if (GameMode.Begin(set, s.Name, window) is { Count: > 0 } done) _modeText = string.Join(" · ", done); }
            catch (Exception ex) { Log.Write("game mode: " + ex); }
        });
    }

    void EndMode()
    {
        _modeTheme = "";
        _modeText = "";
        ThreadPool.QueueUserWorkItem(_ => { try { GameMode.End(); } catch (Exception ex) { Log.Write("game mode: " + ex); } });
    }

    public void OpenUpgrade()
    {
        if (_upgradeForm is { IsDisposed: false }) { _upgradeForm.Activate(); return; }
        _upgradeForm = new UpgradeForm(Upgrades.For(History.Snapshot(), Rig.Now(_sensors), r => _config.GameGoals.GetValueOrDefault(r.Exe == "Minecraft" ? "Minecraft|" + r.Game : r.Exe, _config.Goal)));
        _upgradeForm.Show();
    }

    BenchForm? _benchForm;

    public void OpenBench()
    {
        if (_benchForm is { IsDisposed: false }) { _benchForm.Activate(); return; }
        _benchForm = new BenchForm(_config, _sensors.Cpu?.Name ?? "", _sensors.Gpu?.Name ?? "", _sensors.RamTotalGB, () => _session is { Casual: false } s ? $"{s.Name} is running. Close it first, or both would be slowed down" : "");
        _benchForm.Show();
    }

    public void OpenWeek(DateTime? day = null)
    {
        if (_weekForm is { IsDisposed: false }) _weekForm.Close();
        _weekForm = new WeekForm(History.Snapshot(), day ?? DateTime.Now, _config.Accent);
        _weekForm.Show();
    }

    /// <summary>Once a week, in a quiet moment, how the last one was.</summary>
    void TellWeek()
    {
        if (!_config.WeekReport || _tick < 240 || _inGame || _alert != null || _panel) return;
        var monday = Week.MondayOf(DateTime.Now);
        string mark = monday.ToString("yyyy-MM-dd");
        if (_config.WeekTold == mark) return;
        bool first = _config.WeekTold.Length == 0;
        _config.WeekTold = mark;
        _config.Save();
        if (first) return; // new here: start with the next Monday
        var w = Week.Of(monday.AddDays(-7), History.Snapshot());
        if (w.Hours >= 0.5f) ShowAlert(new Alert("week", "Your week in games", w.Line + " · tray menu, Weekly report", Theme.Accent(_config.Accent)), 9000);
    }
}
