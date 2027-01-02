using System.Diagnostics;
using System.Runtime.InteropServices;
using LibreHardwareMonitor.Hardware;

namespace NotchHUD;

/// <summary>
/// Hardware readings polled once a second on a background thread:
/// temperatures, GPU load and video memory, CPU load, RAM, and (while a game
/// runs) the heaviest background process.
/// </summary>
public sealed class Sensors : IDisposable
{
    const int PollMs = 1000;

    Computer? _pc;
    IHardware? _cpuHw, _gpuHw;
    ISensor? _cpu, _gpu, _gpuLoad, _vramUsed, _vramTotal, _cpuTotal;
    List<ISensor> _cpuThreads = new();
    System.Threading.Timer? _timer;
    int _busy, _gpuTries, _polls;

    /// <summary>
    /// The processor and graphics card are read on every this many polls (of a second each). In between, the last
    /// readings stand, and everything that counts seconds goes on counting.
    /// </summary>
    public int Every { get; set; } = 1;
    double _costFast, _costSlow, _costDrives; // milliseconds spent reading, for the log

    public volatile float CpuTemp = float.NaN;
    public volatile float GpuTemp = float.NaN;
    public volatile float GpuLoad = float.NaN;
    public volatile float VramUsedMB = float.NaN;
    public volatile float VramTotalMB = float.NaN;
    public volatile float CpuLoad = float.NaN;
    public volatile float CpuMaxThread = float.NaN;
    public volatile float RamUsedGB, RamTotalGB;
    public volatile float CommitFreeGB = float.MaxValue; // what Windows can still hand out, page file included

    // Throttling and health. Clocks are in MHz.
    public volatile float CpuClockMHz = float.NaN;
    public volatile float GpuClockMHz = float.NaN;
    public volatile float CpuPowerW = float.NaN;
    public volatile float GpuPowerW = float.NaN;

    /// <summary>"" when fine, otherwise "thermal" or "power".</summary>
    public volatile string CpuThrottle = "";
    public volatile string GpuThrottle = "";
    public int CpuThrottleSeconds => _cpuThr.Seconds;
    public int GpuThrottleSeconds => _gpuThr.Seconds;

    public volatile float GpuHotSpot = float.NaN;
    public volatile float GpuFanRpm = float.NaN;

    /// <summary>What the processor and the graphics card are, and their temperature limits. Null until recognised.</summary>
    internal volatile Part? Cpu, Gpu;

    /// <summary>The processor is close enough to its own limit to be called hot.</summary>
    public float CpuHotAt => (Cpu is { Limit: > 0 } p ? p.Limit : 95) - 5;
    /// <summary>The graphics card is close enough to its own limit to be called hot.</summary>
    public float GpuHotAt => Gpu is { Limit: > 0 } p ? Math.Clamp(p.Limit - 5, 75, 95) : 85;
    public float CpuLimit => CpuHotAt + 5;

    /// <summary>Set while the health window is open, so drives are read often enough to watch.</summary>
    public volatile bool Watching;

    /// <summary>Everything the health window shows. Replaced as a whole every few seconds.</summary>
    public volatile IReadOnlyList<HealthItem> Health = Array.Empty<HealthItem>();

    // Starting values; Recognise() sets them from the real limits of the parts in this PC.
    readonly ThrottleDetector _cpuThr = new(hotTemp: 85, limitTemp: 93, dropRatio: 0.88f, detectPower: false);
    readonly ThrottleDetector _gpuThr = new(hotTemp: 80, limitTemp: 95, dropRatio: 0.85f, detectPower: true);
    ISensor? _cpuPower, _gpuClock, _gpuPower, _gpuFan, _gpuHotSpot;
    List<ISensor> _cpuClocks = new();
    readonly List<IHardware> _slowHw = new();   // motherboard and battery: updated every few seconds
    readonly List<IHardware> _drives = new();   // every half minute: a SMART query costs the drive time and can keep a hard disk awake
    List<HealthItem> _board = new();            // motherboard and memory, read once
    List<ISensor> _tjDistance = new(), _coreTemps = new();
    float _gpuReportedLimit = float.NaN;
    readonly List<ISensor> _fans = new();
    readonly HashSet<string> _fanSeen = new();

    /// <summary>Set while a game is in the foreground; enables background-process sampling.</summary>
    public volatile int GamePid;
    public volatile string HogName = "";
    public volatile float HogPct;
    public volatile int HogPid;
    /// <summary>What the game read, plus memory pages Windows fetched from the disk, over the last second.</summary>
    public volatile float DiskReadMBs;

    // Filled in by the recorder once a second while a game is in front.
    public volatile int JavaPauseMs, DriverPct;
    public volatile float OtherDiskMBs;
    /// <summary>Percent of the whole processor the game itself took, NaN while nobody measures it.</summary>
    public volatile float OwnCpu = float.NaN;
    /// <summary>Milliseconds of the last second in which the game compiled shaders (Direct3D 12).</summary>
    public volatile int ShaderMs;
    /// <summary>The game's Java as <see cref="JavaPauses.About"/> has it, "" for other games.</summary>
    public volatile string JavaAbout = "";
    /// <summary>The game suddenly needs far more processor time than it usually does.</summary>
    public volatile bool GameBurst;
    public volatile string OtherDiskName = "", StartedName = "";
    public long StartedAt = long.MinValue / 2;

    /// <summary>Load of every CPU thread, 0-100. Replaced as a whole on each poll.</summary>
    public volatile float[] ThreadLoads = Array.Empty<float>();

    /// <summary>"Artist - Song" from Spotify, or "" when nothing is playing.</summary>
    public volatile string NowPlaying = "";
    public volatile bool WatchMusic = true;

    public float VramPct => VramTotalMB > 0 ? VramUsedMB / VramTotalMB * 100f : float.NaN;
    public float RamPct => RamTotalGB > 0 ? RamUsedGB / RamTotalGB * 100f : float.NaN;

    public void Start()
    {
        // Opening the hardware tree takes a moment; keep it off the UI thread.
        ThreadPool.QueueUserWorkItem(_ =>
        {
            Open();
            _timer = new System.Threading.Timer(_ => Poll(), null, 0, PollMs);
            try { _board = Hardware.Board(); }
            catch (Exception ex) { Log.Write("Motherboard query failed: " + ex.Message); }
        });
    }

    /// <summary>The library keeps what every sensor read in the last 24 hours, about 50 MB after a day. Nobody here looks at it.</summary>
    static void KeepNothing(IHardware hw)
    {
        foreach (var s in hw.Sensors) s.ValuesTimeWindow = TimeSpan.Zero;
        hw.SensorAdded += s => s.ValuesTimeWindow = TimeSpan.Zero; // some only turn up once they have something to say
        foreach (var sub in hw.SubHardware) KeepNothing(sub);
    }

    void Open()
    {
        try
        {
            _pc = new Computer
            {
                IsCpuEnabled = true, IsGpuEnabled = true,
                IsStorageEnabled = true, IsMotherboardEnabled = true, IsBatteryEnabled = true,
            };
            _pc.Open();
            foreach (var hw in _pc.Hardware) KeepNothing(hw);
            Pick();
            _opened = true;
        }
        catch (Exception ex)
        {
            Log.Write("Sensor init failed: " + ex);
            Trouble("The sensors could not be opened", $"Windows says: {ex.Message.TrimEnd('.')}.");
        }
    }

    // ------------------------------------------------ when readings stop

    bool _opened, _hadGpu;
    int _failed, _gpuGone, _reopened;
    long _lastPoll = Environment.TickCount64;

    static void Trouble(string what, string why) =>
        Problems.Going("own-sensors", what, 2, why + " A driver being updated, another monitoring tool or a drive that hangs are the usual reasons.", tell: true);

    /// <summary>Call now and then: notices readings that no longer come back, which the polling itself cannot.</summary>
    public void Watch()
    {
        double sec = (Environment.TickCount64 - Interlocked.Read(ref _lastPoll)) / 1000.0;
        if (_timer == null || sec < 30) return;
        Blank(); // an old temperature that looks like a current one is worse than none
        Trouble($"The sensors have not answered for {sec:0} seconds", "A question to the hardware never came back.");
    }

    /// <summary>The PC was asleep: that is no reason for concern.</summary>
    public void Woke() => Interlocked.Exchange(ref _lastPoll, Environment.TickCount64);

    void Blank()
    {
        CpuTemp = GpuTemp = GpuLoad = CpuLoad = CpuMaxThread = VramUsedMB = CpuClockMHz = GpuClockMHz = CpuPowerW = GpuPowerW = GpuHotSpot = GpuFanRpm = float.NaN;
        CpuThrottle = GpuThrottle = "";
        Health = Array.Empty<HealthItem>();
    }

    /// <summary>Readings that ought to be there and are not, with the reason.</summary>
    void CheckMissing()
    {
        if (_cpuHw != null && float.IsNaN(CpuTemp))
        {
            bool installed = LibreHardwareMonitor.PawnIo.PawnIo.IsInstalled;
            Problems.Going("sensor-cpu", installed ? "No processor temperature, although the PawnIO driver is installed" : "No processor temperature: the PawnIO driver is not installed", 1,
                installed ? "The PawnIO driver is there but gives no reading. It was blocked from loading (by a virus scanner, an anti-cheat or Windows), it needs a restart after its installation, or this processor is too new for it."
                    : "Processor temperature can only be read through a driver. NotchHUD uses PawnIO, and it is not installed on this PC.",
                installed ? new[] { "Restart the PC.", "Install the newest PawnIO from pawnio.eu.", "Look in Windows Security, Protection history, whether it was blocked." }
                    : Guide.Find("sensor-cpu")!.Fix, tell: !installed);
        }
        else if (!float.IsNaN(CpuTemp)) Problems.Over("sensor-cpu");

        bool gpu = !float.IsNaN(GpuTemp) || !float.IsNaN(GpuLoad);
        if (gpu)
        {
            _hadGpu = true;
            _gpuGone = 0;
            Problems.Over("sensor-gpu");
        }
        else if (_opened && (_gpuHw == null || _hadGpu || _polls > 60))
            Problems.Going("sensor-gpu", _gpuHw == null ? "No graphics card was found" : _hadGpu ? $"{_gpuHw.Name.Trim()} stopped giving readings" : $"{_gpuHw.Name.Trim()} gives no readings", 1);
    }

    /// <summary>After a driver update the old connection to the graphics card is dead: everything is opened again, twice at most.</summary>
    void ReopenIfLost()
    {
        if (_opened && (!_hadGpu || !float.IsNaN(GpuTemp) || !float.IsNaN(GpuLoad))) return;
        if (++_gpuGone < 60 || _reopened >= 2) return;
        _gpuGone = 0;
        _reopened++;
        Log.Write((_opened ? "graphics card readings are gone" : "the sensors did not open") + ": trying again");
        try { _pc?.Close(); } catch { }
        _cpuHw = _gpuHw = null;
        _cpu = _gpu = _gpuLoad = _vramUsed = _vramTotal = _cpuTotal = _cpuPower = _gpuClock = _gpuPower = _gpuFan = _gpuHotSpot = null;
        (_cpuThreads, _cpuClocks, _tjDistance, _coreTemps) = (new(), new(), new(), new());
        _slowHw.Clear();
        _drives.Clear();
        _fans.Clear();
        _gpuTries = 0;
        Open();
    }

    void Pick()
    {
        IHardware? gpuFallback = null;
        foreach (var hw in _pc!.Hardware)
        {
            hw.Update();
            var temps = Of(hw, SensorType.Temperature);
            Log.Write($"hw {hw.HardwareType} '{hw.Name}': " +
                      string.Join(", ", (hw.HardwareType == HardwareType.Storage ? temps.Concat(Of(hw, SensorType.Level)) : temps).Select(t => $"{t.Name}={t.Value:0.#}")));

            if (hw.HardwareType == HardwareType.Cpu && _cpuHw == null)
            {
                _cpuHw = hw;
                // Ryzen 7 2700X, 1600X to 1800X and Threadripper 1000 and 2000 report a raised Tctl next to the real Tdie.
                _cpu = First(temps, "Tctl/Tdie") ?? First(temps, "Core (Tdie)") ?? First(temps, "Package") ?? First(temps, "Core Max")
                       ?? First(temps, "Core Average") ?? temps.FirstOrDefault();
                var loads = Of(hw, SensorType.Load);
                _cpuTotal = First(loads, "CPU Total");
                _cpuThreads = loads.Where(x => x.Name.StartsWith("CPU Core #", StringComparison.OrdinalIgnoreCase)).ToList();
                if (_cpuThreads.Count == 0 && First(loads, "CPU Core Max") is { } max) _cpuThreads.Add(max);
                // AMD: "Core #1". Intel: "CPU Core #1", or "P-Core #1" and "E-Core #1".
                _cpuClocks = Of(hw, SensorType.Clock)
                    .Where(x => x.Name.Contains("Core #", StringComparison.OrdinalIgnoreCase)
                                && !x.Name.Contains("Effective", StringComparison.OrdinalIgnoreCase)).ToList();
                _cpuPower = First(Of(hw, SensorType.Power), "Package");
                // Intel processors report how far each core is from its limit.
                _tjDistance = temps.Where(x => x.Name.Contains("Distance to TjMax", StringComparison.OrdinalIgnoreCase)).ToList();
                _coreTemps = temps.Except(_tjDistance).ToList();
                if (_cpu != null && _tjDistance.Contains(_cpu)) _cpu = _coreTemps.FirstOrDefault();
            }
            else if (hw.HardwareType == HardwareType.Storage) _drives.Add(hw);
            else if (hw.HardwareType is HardwareType.Motherboard or HardwareType.Battery)
            {
                _slowHw.Add(hw);
                CollectFans(hw);
            }
            else if (hw.HardwareType is HardwareType.GpuAmd or HardwareType.GpuNvidia or HardwareType.GpuIntel)
            {
                if (Hardware.IsIntegrated(hw.Name)) gpuFallback ??= hw;
                else _gpuHw ??= hw;
            }
        }

        _gpuHw ??= gpuFallback;
        PickGpuSensors();
        Recognise();
        Log.Write($"using cpu='{_cpuHw?.Name}'/{_cpu?.Name} gpu='{_gpuHw?.Name}'/{_gpu?.Name}");
    }

    /// <summary>Looks the parts up and sets every temperature threshold from their real limits.</summary>
    void Recognise()
    {
        if (_cpuHw != null) Cpu = Hardware.Cpu(_cpuHw.Name.Trim(), CpuReportedLimit());
        if (_gpuHw != null) Gpu = Hardware.Gpu(_gpuHw.Name.Trim(), _gpuReportedLimit);
        _cpuThr.SetLimits(CpuLimit - 10, CpuLimit - 2);
        _gpuThr.SetLimits(GpuHotAt - 5, GpuHotAt + 5 + (Gpu is { Limit: > 0 } ? 0 : 5));
        if (Cpu != null) Log.Write($"cpu '{Cpu.Name}': {Cpu.Describe()}, hot at {CpuHotAt:0}°");
        if (Gpu != null) Log.Write($"gpu '{Gpu.Name}': {Gpu.Describe()}, hot at {GpuHotAt:0}°");
    }

    /// <summary>Core temperature plus its distance to the limit is the limit. Only Intel processors report it.</summary>
    float CpuReportedLimit()
    {
        foreach (var d in _tjDistance)
        {
            string core = d.Name.Replace(" Distance to TjMax", "", StringComparison.OrdinalIgnoreCase);
            var t = _coreTemps.FirstOrDefault(x => x.Name.Equals(core, StringComparison.OrdinalIgnoreCase));
            if (d.Value is float dist && t?.Value is float temp && temp > 0) return MathF.Round(temp + dist);
        }
        return float.NaN;
    }

    /// <summary>The same parts looked up again, after a newer hardware list arrived.</summary>
    public void HardwareListChanged() => Recognise();

    // Some GPU drivers only expose their sensors after a few updates.
    void PickGpuSensors()
    {
        if (_gpuHw == null) return;
        _gpuTries++;
        var temps = Of(_gpuHw, SensorType.Temperature);
        _gpu = First(temps, "GPU Core") ?? First(temps, "Core") ?? temps.FirstOrDefault();

        var loads = Of(_gpuHw, SensorType.Load);
        _gpuLoad = loads.FirstOrDefault(x => x.Name == "GPU Core") ?? loads.FirstOrDefault(x => x.Name == "D3D 3D")
                   ?? First(loads, "3D");
        var data = _gpuHw.Sensors.Where(x => x.SensorType is SensorType.Data || x.SensorType.ToString() == "SmallData").ToList();
        _vramUsed = data.FirstOrDefault(x => x.Name == "D3D Dedicated Memory Used") ?? First(data, "GPU Memory Used");
        _vramTotal = data.FirstOrDefault(x => x.Name == "D3D Dedicated Memory Total") ?? First(data, "GPU Memory Total");
        var clocks = Of(_gpuHw, SensorType.Clock);
        _gpuClock = clocks.FirstOrDefault(x => x.Name == "GPU Core") ?? First(clocks, "Core");
        _gpuPower = Of(_gpuHw, SensorType.Power).FirstOrDefault();
        _gpuFan = Of(_gpuHw, SensorType.Fan).FirstOrDefault();
        _gpuHotSpot = First(temps, "Hot Spot");

        if (_gpuTries == 3)
            Log.Write($"gpu sensors: temp={_gpu?.Name} load={_gpuLoad?.Name} vram={_vramUsed?.Name}/{_vramTotal?.Name}");
    }

    // Fan headers live on the motherboard's Super I/O chip, one level down.
    void CollectFans(IHardware hw)
    {
        _fans.AddRange(Of(hw, SensorType.Fan));
        foreach (var sub in hw.SubHardware) { sub.Update(); CollectFans(sub); }
    }

    /// <summary>Two chips can both have a "Fan #2": then the chip is named as well.</summary>
    internal static string FanName(string name, string chip, IEnumerable<string> all) => all.Count(n => n == name) > 1 && chip.Length > 0 ? $"{name} ({chip})" : name;

    static void UpdateAll(IHardware hw)
    {
        hw.Update();
        foreach (var sub in hw.SubHardware) UpdateAll(sub);
    }

    static IEnumerable<IHardware> Tree(IHardware hw)
    {
        yield return hw;
        foreach (var sub in hw.SubHardware)
            foreach (var x in Tree(sub)) yield return x;
    }

    static List<ISensor> Of(IHardware hw, SensorType type) => hw.Sensors.Where(x => x.SensorType == type).ToList();

    static ISensor? First(List<ISensor> list, string part) =>
        list.FirstOrDefault(x => x.Name.Contains(part, StringComparison.OrdinalIgnoreCase));

    static float Val(ISensor? s) => s?.Value is float v ? v : float.NaN;

    /// <summary>Megabytes. Older versions of the sensor library report video memory in MB, newer ones in bytes.</summary>
    static float Megabytes(ISensor? s) => Val(s) is var v && v > 4_000_000 ? v / 1048576f : v;

    void Poll()
    {
        if (Interlocked.Exchange(ref _busy, 1) == 1) return;
        try
        {
            _polls++;
            ReopenIfLost();
            long t0 = Stopwatch.GetTimestamp();
            if (Every <= 1 || _polls % Every == 1 || _polls <= 5)
            {
                _cpuHw?.Update();
                _gpuHw?.Update();
            }
            _costFast += Stopwatch.GetElapsedTime(t0).TotalMilliseconds;
            if (_gpuHw != null && _gpuTries < 6 && (_gpu == null || _gpuLoad == null || _vramUsed == null))
                PickGpuSensors();

            CpuTemp = _cpu?.Value is float c && c > 0 ? c : float.NaN;
            GpuTemp = _gpu?.Value is float g && g > 0 ? g
                : _gpu == null && _gpuTries >= 3 ? KmtGpu.Read()
                : float.NaN;
            GpuLoad = Val(_gpuLoad);
            VramUsedMB = Megabytes(_vramUsed);
            VramTotalMB = Megabytes(_vramTotal);
            CpuLoad = Val(_cpuTotal);

            // Throttling: clocks, power, and a verdict from the detectors.
            float clock = float.NaN;
            foreach (var s in _cpuClocks)
                if (s.Value is float f && f > 0 && !(f <= clock)) clock = f;
            CpuClockMHz = clock;
            GpuClockMHz = Val(_gpuClock);
            CpuPowerW = Val(_cpuPower);
            GpuPowerW = Val(_gpuPower);
            GpuHotSpot = Val(_gpuHotSpot) is var spot && spot > 0 ? spot : float.NaN;
            GpuFanRpm = Val(_gpuFan);
            if (_polls == 3) // the readings behind the limits have settled
            {
                if (_gpuHw != null) _gpuReportedLimit = KmtGpu.Limit(_gpuHw.Name);
                Recognise();
            }
            _cpuThr.Update(CpuLoad, CpuClockMHz, CpuTemp);
            _gpuThr.Update(GpuLoad, GpuClockMHz, GpuTemp);
            CpuThrottle = _cpuThr.Kind;
            GpuThrottle = _gpuThr.Kind;

            if (_polls % 5 == 0)
            {
                t0 = Stopwatch.GetTimestamp();
                foreach (var hw in _slowHw) UpdateAll(hw);
                _costSlow += Stopwatch.GetElapsedTime(t0).TotalMilliseconds;
                if (_polls == 5 || _polls % 30 == 0 || Watching)
                {
                    t0 = Stopwatch.GetTimestamp();
                    foreach (var hw in _drives) UpdateAll(hw);
                    _costDrives += Stopwatch.GetElapsedTime(t0).TotalMilliseconds;
                }
                Health = BuildHealth();
            }
            if (_polls == 60)
                Log.Write($"sensor cost in the first minute: cpu and gpu {_costFast:0} ms, board {_costSlow:0} ms, drives {_costDrives:0} ms");

            float max = float.NaN;
            var loads = new float[_cpuThreads.Count];
            for (int i = 0; i < loads.Length; i++)
            {
                if (_cpuThreads[i].Value is not float v) continue;
                loads[i] = v;
                if (!(v <= max)) max = v;
            }
            CpuMaxThread = max;
            ThreadLoads = loads;

            if (_polls % 2 == 0) PollMusic();

            var mem = new MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf<MEMORYSTATUSEX>() };
            if (GlobalMemoryStatusEx(ref mem))
            {
                RamTotalGB = mem.ullTotalPhys / 1073741824f;
                RamUsedGB = (mem.ullTotalPhys - mem.ullAvailPhys) / 1073741824f;
                CommitFreeGB = mem.ullAvailPageFile / 1073741824f;
            }

            if (_polls % 5 == 0) SampleProcesses();
            SampleDisk();
            if (_polls % 10 == 0) CheckMissing();
            _failed = 0;
            if (_opened) Problems.Over("own-sensors");
        }
        catch (Exception ex)
        {
            if (++_failed <= 3 || _failed % 300 == 0) Log.Write($"Sensor poll failed ({_failed} in a row): {ex.Message}");
            if (_failed == 5)
            {
                Blank();
                Trouble("Reading the sensors fails", $"Windows or a driver says: {ex.Message.TrimEnd('.')}.");
            }
        }
        finally
        {
            Interlocked.Exchange(ref _lastPoll, Environment.TickCount64);
            Volatile.Write(ref _busy, 0);
        }
    }

    // ------------------------------------------------ hardware health

    IReadOnlyList<HealthItem> BuildHealth()
    {
        var list = new List<HealthItem>();
        static int Level(float v, float warn, float bad) => v >= bad ? 2 : v >= warn ? 1 : 0;

        if (!float.IsNaN(CpuTemp))
        {
            string t = CpuTemp.ToString("0") + "°C";
            string state = CpuThrottle == "thermal" ? " · throttling" : "";
            int lvl = CpuThrottle == "thermal" ? 2 : Level(CpuTemp, CpuHotAt - 10, CpuHotAt);
            list.Add(new HealthItem("cpu-temp", "Processor", "CPU temperature", t + state, lvl, "clean the cooler, check fans and airflow"));
        }
        if (!float.IsNaN(CpuClockMHz))
        {
            string state = CpuThrottle == "power" ? " · held back by a power limit" : "";
            list.Add(new HealthItem("cpu-clock", "Processor", "CPU clock",
                $"{CpuClockMHz / 1000:0.00} GHz" + (float.IsNaN(CpuPowerW) ? "" : $" · {CpuPowerW:0} W") + state,
                CpuThrottle == "power" ? 1 : 0, "plug in the charger, or check power limits in the BIOS"));
        }
        if (!float.IsNaN(GpuTemp))
        {
            string t = GpuTemp.ToString("0") + "°C";
            if (!float.IsNaN(GpuHotSpot)) t += $" · hot spot {GpuHotSpot:0}°C";
            if (GpuThrottle.Length > 0) t += " · throttling";
            list.Add(new HealthItem("gpu-temp", "Graphics", "GPU temperature", t,
                GpuThrottle == "thermal" ? 2 : Level(GpuTemp, GpuHotAt - 10, GpuHotAt), "check the fans and case airflow"));
        }
        if (!float.IsNaN(GpuClockMHz))
            list.Add(new HealthItem("gpu-clock", "Graphics", "GPU clock",
                $"{GpuClockMHz:0} MHz" + (float.IsNaN(GpuPowerW) ? "" : $" · {GpuPowerW:0} W") +
                (GpuThrottle == "power" ? " · held back by a power or driver limit" : ""),
                GpuThrottle == "power" ? 1 : 0, "check the power limit and driver settings"));
        if (_gpuFan?.Value is float gf && gf >= 0)
        {
            bool stalled = gf < 50 && GpuTemp >= 70;
            list.Add(new HealthItem("gpu-fan", "Graphics", "GPU fan",
                stalled ? $"{gf:0} RPM at {GpuTemp:0}°C" : $"{gf:0} RPM", stalled ? 2 : 0, "the fan may be stuck or failing; look whether it turns"));
        }

        // Fans on the motherboard. A header that has spun before and now reads zero has stopped.
        foreach (var fan in _fans)
        {
            if (fan.Value is not float rpm) continue;
            string id = fan.Hardware.Name + "/" + fan.Name;
            if (rpm > 200) _fanSeen.Add(id);
            else if (!_fanSeen.Contains(id)) continue; // empty header
            bool stopped = rpm < 50 && !float.IsNaN(CpuTemp) && CpuTemp >= 60;
            list.Add(new HealthItem("fan:" + id, "Cooling", FanName(fan.Name, fan.Hardware.Name, _fans.Select(f => f.Name)), $"{rpm:0} RPM" + (rpm < 50 ? " · stopped" : ""),
                stopped ? 2 : rpm < 50 ? 1 : 0, "the fan stopped while the system is warm; check its plug and cables"));
        }

        foreach (var root in _slowHw.Concat(_drives))
        foreach (var hw in Tree(root))
        {
            if (hw.HardwareType == HardwareType.Storage)
            {
                int number = int.TryParse(hw.Identifier.ToString().Split('/')[^1], out int n) ? n : -1;
                string name = hw.Name.Trim();
                if (name.Length == 0 && !_driveNames.TryGetValue(number, out name!)) _driveNames[number] = name = DriveHealth.Name(number) is { Length: > 0 } said ? said : $"Drive {number + 1}";
                static List<(string, float)> Values(IHardware h, SensorType t) => Of(h, t).Where(s => s.Value is not null).Select(s => (s.Name, s.Value!.Value)).ToList();
                list.AddRange(DriveItems(name, Values(hw, SensorType.Temperature), Values(hw, SensorType.Level), () => number < 0 ? null : DriveHealth.Ask(number)));
            }
            else if (hw.HardwareType == HardwareType.Battery)
            {
                foreach (var s in Of(hw, SensorType.Level))
                {
                    if (s.Value is not float v) continue;
                    if (s.Name.Contains("Degradation", StringComparison.OrdinalIgnoreCase))
                        list.Add(new HealthItem("battery-wear", "Battery", "Battery wear", $"{v:0}%", v >= 40 ? 2 : v >= 25 ? 1 : 0,
                            "capacity has dropped; consider a new battery"));
                }
            }
        }

        // What this PC is made of. Left out of the log line below: it never changes.
        var parts = new List<HealthItem>();
        if (Cpu != null) parts.Add(new HealthItem("hw-cpu", "This PC", "Processor", $"{Cpu.Name} · {Cpu.Describe()}", 0, ""));
        if (Gpu != null) parts.Add(new HealthItem("hw-gpu", "This PC", "Graphics card", $"{Gpu.Name} · {Gpu.Describe()}", 0, ""));
        parts.AddRange(_board);

        if (list.Count > 0 && _polls % 60 == 0)
            Log.Write("health: " + string.Join(" | ", list.Select(i => $"{i.Name}={i.Value}")));
        parts.AddRange(list);
        return parts;
    }

    // Spotify puts the current track in its window title while it plays.
    // Listing every process is the expensive part, so the Spotify window's
    // process is found once and then only its title is re-read.
    Process? _spotify;
    int _spotifyScanIn;

    void PollMusic()
    {
        if (!WatchMusic) return; // the notch fills it in then
        string track = "";
        try
        {
            if (_spotify != null)
            {
                _spotify.Refresh();
                if (_spotify.HasExited) { _spotify.Dispose(); _spotify = null; }
            }
            if (_spotify == null && --_spotifyScanIn <= 0)
            {
                _spotifyScanIn = 10; // look again in about 20 seconds
                foreach (var p in Process.GetProcessesByName("Spotify"))
                {
                    if (_spotify == null && p.MainWindowTitle.Length > 0) _spotify = p;
                    else p.Dispose();
                }
            }
            if (_spotify != null)
            {
                string title = _spotify.MainWindowTitle;
                if (title.Length > 0 && !title.StartsWith("Spotify", StringComparison.OrdinalIgnoreCase)) track = title;
            }
        }
        catch { _spotify = null; }
        NowPlaying = track;
    }

    // ------------------------------------------------ what a drive says about itself

    readonly Dictionary<int, string> _driveNames = new();

    /// <summary>The lines about one drive.</summary>
    /// <param name="ask">Asks an NVMe drive through Windows, for when what the sensor library got cannot be true.</param>
    internal static List<HealthItem> DriveItems(string name, List<(string Name, float Value)> allTemps, List<(string Name, float Value)> levels, Func<DriveHealth?> ask)
    {
        static bool Has(string s, string part) => s.Contains(part, StringComparison.OrdinalIgnoreCase);
        static float? First(IEnumerable<(string Name, float Value)> from, Func<string, bool> which) => from.Where(x => which(x.Name)).Select(x => (float?)x.Value).FirstOrDefault();
        var list = new List<HealthItem>();
        // NVMe drives also report their warning and critical limits as "temperatures"; those are fixed thresholds, not
        // readings. The composite reading is the drive's own overall figure, the one Samsung Magician and similar tools show.
        var temps = allTemps.Where(x => !Has(x.Name, "Warning") && !Has(x.Name, "Critical") && !Has(x.Name, "Limit") && !Has(x.Name, "Threshold")).ToList();
        float? temp = First(temps, n => Has(n, "Composite")) ?? First(temps, _ => true), warning = First(allTemps, n => n.StartsWith("Warning", StringComparison.OrdinalIgnoreCase));
        // "Available Spare Threshold" is the drive's fixed minimum, not a reading.
        float? least = First(levels, n => Has(n, "Spare") && Has(n, "Threshold"));
        var said = levels.Where(x => !Has(x.Name, "Threshold") && !Has(x.Name, "Warning")).ToList();
        float? spare = First(said, n => Has(n, "Spare"));
        // Newer library versions count up what is used. The same life comes twice, as what is left and as what is used: the worse one counts.
        var lives = said.Where(x => !Has(x.Name, "Spare")).Select(x => x.Name.Equals("Percentage Used", StringComparison.OrdinalIgnoreCase) ? Math.Max(0, 100 - x.Value)
            : Has(x.Name, "Remaining") || Has(x.Name, "Life") ? x.Value : float.NaN).Where(v => v is >= 0 and <= 100).ToList();
        float? life = lives.Count > 0 ? lives.Min() : null;

        // Only NVMe drives tell about spare blocks. Behind some RAID drivers the library gets bytes nobody filled in, which looked like
        // a dead drive: Windows is asked then, and if it does not know either, nothing is claimed.
        if (spare != null && !DriveHealth.Believable(temp, spare, least))
        {
            bool nothing = spare <= 0 && least is not > 0 && temp is not > 0; // virtual drives and some enclosures answer 0 to everything
            if (ask() is { } own) (temp, spare, least, life) = (own.Temp, own.Spare, own.Least, own.Left);
            else
            {
                if (!nothing) list.Add(new HealthItem("drive-life:" + name, "Storage", $"{name} life left", "the drive does not tell", 0, ""));
                return list;
            }
        }
        if (temp is > 0)
            list.Add(new HealthItem("drive-temp:" + name, "Storage", name + " temperature", $"{temp:0}°C", DriveHeat(temp.Value, warning), "add airflow over the drive or a heatsink"));
        if (life is float left)
            list.Add(new HealthItem("drive-life:" + name, "Storage", $"{name} life left", $"{left:0}%", left <= 10 ? 2 : left <= 25 ? 1 : 0, "back up the drive and plan a replacement"));
        if (spare is float more && Spare(more, least) is int bad)
            list.Add(new HealthItem("drive-spare:" + name, "Storage", $"{name} spare capacity", $"{more:0}%", bad, "back up the drive and plan a replacement"));
        return list;
    }

    /// <summary>
    /// How hot a drive is: 2 from the warning temperature it states itself, 1 from ten degrees below. NVMe drives are made
    /// for 70° and more. One that states nothing believable is judged by general limits.
    /// </summary>
    internal static int DriveHeat(float now, float? warning)
    {
        var (warm, hot) = warning is >= 60 and <= 100 ? (warning.Value - 10, warning.Value) : (60f, 70f);
        return now >= hot ? 2 : now >= warm ? 1 : 0;
    }

    /// <summary>
    /// How bad it is about the spare blocks, against the minimum that the drive states. Null when it does not report them:
    /// virtual drives and some enclosures give 0 for both.
    /// </summary>
    internal static int? Spare(float left, float? least)
    {
        if (left <= 0 && least is not > 0) return null;
        float min = least is > 0 and <= 50 ? least.Value : 10;
        return left <= min ? 2 : left <= min + 15 ? 1 : 0;
    }

    // ------------------------------------------------ background processes

    static readonly HashSet<string> IgnoredHogs = new(StringComparer.OrdinalIgnoreCase)
        { "Idle", "System", "dwm", "Memory Compression", "Registry", "NotchHUD", "csrss", "audiodg" };

    Dictionary<int, TimeSpan> _prevCpu = new();
    long _prevSampleTick;

    void SampleProcesses()
    {
        int game = GamePid;
        if (game == 0)
        {
            _prevCpu.Clear();
            HogName = "";
            HogPct = 0;
            return;
        }

        long now = Environment.TickCount64;
        double elapsedMs = now - _prevSampleTick;
        var cur = new Dictionary<int, TimeSpan>();
        string best = "";
        double bestPct = 0;
        int bestPid = 0;

        foreach (var p in Processes.All())
        {
            if (p.Pid == game || p.Pid == Environment.ProcessId || IgnoredHogs.Contains(p.Name)) continue;
            cur[p.Pid] = p.Cpu;
            if (_prevCpu.TryGetValue(p.Pid, out var before) && elapsedMs > 500 && elapsedMs < 20_000)
            {
                double pct = (p.Cpu - before).TotalMilliseconds / (elapsedMs * Environment.ProcessorCount) * 100;
                if (pct > bestPct) { bestPct = pct; best = p.Name; bestPid = p.Pid; }
            }
        }

        _prevCpu = cur;
        _prevSampleTick = now;
        HogName = best;
        HogPid = bestPid;
        HogPct = (float)bestPct;
    }

    // ------------------------------------------------ disk reads

    int _diskPid;
    IntPtr _diskGame;
    ulong _diskRead;
    uint _diskPages;
    long _diskTick;

    void SampleDisk()
    {
        int pid = GamePid;
        if (pid != _diskPid)
        {
            if (_diskGame != IntPtr.Zero) CloseHandle(_diskGame);
            _diskGame = pid == 0 ? IntPtr.Zero : OpenProcess(0x1000, false, pid); // may only ask for limited information
            _diskPid = pid;
            _diskTick = 0;
        }
        if (pid == 0) { DiskReadMBs = 0; return; }

        ulong read = _diskGame != IntPtr.Zero && GetProcessIoCounters(_diskGame, out var io) ? io.ReadBytes : 0;
        uint pages = 0;
        IntPtr mem = Marshal.AllocHGlobal(1024);
        try { if (NtQuerySystemInformation(2, mem, 1024, out _) == 0) pages = (uint)Marshal.ReadInt32(mem, 80); } // SYSTEM_PERFORMANCE_INFORMATION.PageReadCount
        finally { Marshal.FreeHGlobal(mem); }

        long now = Environment.TickCount64;
        double sec = (now - _diskTick) / 1000.0;
        bool first = _diskTick == 0 || sec <= 0.2 || sec > 10;
        double bytes = (read >= _diskRead ? read - _diskRead : 0) + unchecked(pages - _diskPages) * 4096.0;
        (_diskRead, _diskPages, _diskTick) = (read, pages, now);
        DiskReadMBs = first ? 0 : (float)(bytes / sec / 1048576);
    }

    [StructLayout(LayoutKind.Sequential)]
    struct IoCounters { public ulong ReadCount, WriteCount, OtherCount, ReadBytes, WriteBytes, OtherBytes; }

    [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(int access, bool inherit, int pid);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);
    [DllImport("kernel32.dll")] static extern bool GetProcessIoCounters(IntPtr process, out IoCounters io);
    [DllImport("ntdll.dll")] static extern int NtQuerySystemInformation(int cls, IntPtr buffer, int size, out int needed);

    [StructLayout(LayoutKind.Sequential)]
    struct MEMORYSTATUSEX
    {
        public uint dwLength, dwMemoryLoad;
        public ulong ullTotalPhys, ullAvailPhys, ullTotalPageFile, ullAvailPageFile,
                     ullTotalVirtual, ullAvailVirtual, ullAvailExtendedVirtual;
    }

    [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX m);

    public void Dispose()
    {
        _timer?.Dispose();
        try { _pc?.Close(); } catch { }
    }
}
