using System.Diagnostics.Eventing.Reader;
using System.Net.Http;

namespace NotchHUD;

/// <summary>Why something happened and what to do, worked out from the codes Windows gives.</summary>
/// <param name="Short">The reason in a few words, for a pop-up or a timeline.</param>
public sealed record Reason(string Short, string Why, string[] Fix);

/// <summary>
/// Turns error codes into plain words: program crashes, blue screens, driver hangs, files that
/// cannot be saved, downloads that fail, and why a session ended early.
/// </summary>
static class Explain
{
    // ------------------------------------------------ program crashes

    public static string? DriverOf(string module)
    {
        string m = module.ToLowerInvariant();
        if (m.StartsWith("nvwgf") || m.StartsWith("nvoglv") || m.StartsWith("nvlddmkm") || m.StartsWith("nvgpucomp") || m.StartsWith("nvd3dum")) return "NVIDIA graphics driver";
        if (m.StartsWith("amdxx") || m.StartsWith("atidxx") || m.StartsWith("atiumd") || m.StartsWith("amdvlk") || m.StartsWith("atio6axx") || m.StartsWith("amdxc")) return "AMD graphics driver";
        if (m.StartsWith("igd") || m.StartsWith("igxel") || m.StartsWith("igc64") || m.StartsWith("ig9icd")) return "Intel graphics driver";
        return null;
    }

    static readonly (string Start, string Name)[] Overlays =
    {
        ("rtsshooks", "RivaTuner Statistics Server"), ("gameoverlayrenderer", "Steam overlay"), ("discordhook", "Discord overlay"),
        ("nvspcap", "NVIDIA recording and overlay"), ("reshade", "ReShade"), ("obs-", "OBS game capture"), ("graphics-hook", "OBS game capture"),
        ("eosovh", "Epic Games overlay"), ("medal", "Medal"), ("overwolf", "Overwolf"), ("specialk", "Special K"),
    };

    /// <param name="code">Exception code as Windows logs it: hexadecimal, with or without 0x.</param>
    public static Reason Crash(string app, string code, string module)
    {
        code = code.Trim().ToLowerInvariant();
        if (code.StartsWith("0x")) code = code[2..];
        string mod = module.Trim(), low = mod.ToLowerInvariant();
        bool own = low.Length > 0 && low == app.ToLowerInvariant() + ".exe";
        const string Verify = "Let the launcher verify or repair the game's files.", Mods = "Remove mods, trainers and overlays, then add them back one at a time.",
            Tune = "Undo overclocks and undervolts of the processor, memory and graphics card.", Update = "Update the program, or go back a version if this began with an update.";

        // The code alone settles these.
        switch (code)
        {
            case "c0000017" or "c00001ad" or "c000012d":
                return new("it ran out of memory", $"{app} asked for memory and Windows had none left to give (code {code}).",
                    new[] { "Close browsers and other large programs.", "Let Windows manage the page file: System, About, Advanced system settings, Performance, Advanced, Virtual memory.", "Lower texture quality." });
            case "c0000006":
                return new("its files could not be read from the disk", $"Windows could not read a part of {app} from the drive while it ran (code c0000006). The drive or its connection has a problem, or it was unplugged.",
                    new[] { "Back up that drive and check its health.", "Reseat its cable, or plug a USB drive straight into the PC.", Verify });
            case "c0000135" or "c06d007e":
                return new("a file it needs is missing", $"{app} needs a library (DLL) that is not on this PC (code {code}).",
                    new[] { Verify, "Install the newest Visual C++ runtime from Microsoft, both x64 and x86.", "For older games, install the DirectX End-User Runtime.", "Check whether a virus scanner removed a file of the game." });
            case "c000007b":
                return new("a library of the wrong kind was loaded", $"{app} loaded a 32-bit library where a 64-bit one belongs, or the other way round (code c000007b).",
                    new[] { "Reinstall the Visual C++ runtimes from Microsoft, both x64 and x86.", "Remove DLL files that mods put into the game's folder.", Verify });
            case "c000001d":
                return new("the processor refused an instruction", $"{app} used an instruction this processor does not know, or the processor is unstable (code c000001d).",
                    new[] { "Check that the processor meets the game's requirements: some games need AVX or AVX2.", Tune, Verify });
            case "80000004" or "80000003":
                return new("a debugger or trainer interfered", $"{app} stopped at a point meant for debuggers (code {code}). A trainer, cheat tool or debugger attached to it does that, and so does a check inside the program that failed.",
                    new[] { "Close trainers, cheat tools and debuggers.", Verify, Update });
        }

        // Then whose code it happened in.
        if (DriverOf(mod) is { } driver)
            return new($"in the {driver}", $"{app} crashed inside {mod}, a part of the {driver}. A driver bug, an unstable graphics card or damaged graphics files of the game cause that.",
                new[] { $"Install the newest {driver} with the clean installation option; if this began with a new driver, go back to the one before.", "Undo overclocks and undervolts of the graphics card.", Verify });
        if (Overlays.FirstOrDefault(o => low.StartsWith(o.Start)) is { Name: { } overlay })
            return new($"in the {overlay}", $"{app} crashed inside {mod}. That belongs to {overlay}, which hooks into games.",
                new[] { $"Turn off {overlay} for this game, or update it.", "Try with all other overlays off as well." });
        if (low.EndsWith("_unloaded"))
            return new("it used an add-on that was already unloaded", $"{app} called {mod[..^9]} after that had been removed from memory. Mods, trainers and overlays that are closed while the game runs cause this.",
                new[] { "Close mods and trainers after the game, not before.", Mods, Update });
        if (low is "msvcp140.dll" or "vcruntime140.dll" or "vcruntime140_1.dll" || low.StartsWith("msvcr"))
            return new("in the Visual C++ runtime", $"{app} crashed inside {mod}, a Microsoft library that many programs use. An outdated copy is a common reason.",
                new[] { "Install the newest Visual C++ runtime from Microsoft, both x64 and x86.", "Delete copies of that file in the game's folder if a mod put them there.", Verify });
        if (low is "d3d9.dll" or "d3d11.dll" or "d3d12.dll" or "d3d12core.dll" or "dxgi.dll" || low.StartsWith("d3dcompiler"))
            return new("while drawing with DirectX", $"{app} crashed inside {mod}, a part of DirectX. The graphics driver, a graphics mod or an unstable graphics card is the usual reason.",
                new[] { "Install the newest graphics driver.", "Remove graphics mods (ReShade, DXVK, ENB) from the game's folder.", "Undo overclocks of the graphics card.", Verify });
        if (low.StartsWith("bink") || low.StartsWith("mfplat") || low.StartsWith("mfreadwrite"))
            return new("while playing a video", $"{app} crashed inside {mod}, which plays its videos.",
                new[] { Verify, "Skip intros and cutscenes if the game allows it.", "On an N edition of Windows, install the Media Feature Pack." });
        if (low is "jvm.dll" or "java.exe" or "javaw.exe")
            return new("in Java", $"Java itself crashed while running {app}. Too little memory for the modpack, a mod with native code or the graphics driver are the usual reasons.",
                new[] { "Read the crash report in the game's folder (crash-reports, or hs_err_pid files): it names the mod or driver.", "Give the game more memory in the launcher, but no more than half of what the PC has.", "Update the graphics driver.", Mods });

        string where = own ? "its own code" : low.Length == 0 || low == "unknown" ? "code Windows cannot name"
            : low is "ntdll.dll" or "kernelbase.dll" or "ucrtbase.dll" or "kernel32.dll" ? $"{mod}, a part of Windows that programs run through, so the fault is most likely in the program" : mod;
        (string brief, string what) = code switch
        {
            "c0000005" => ("it used memory that is not its own", "it tried to use memory that does not belong to it. A bug, a mod, damaged files or unstable memory do that"),
            "c0000374" => ("its memory was damaged", "its own memory had been overwritten. A bug, a mod or unstable memory do that"),
            "c0000409" => ("it stopped itself after an error", "it noticed an error it could not recover from and stopped itself"),
            "c00000fd" => ("it ran in circles", "it called itself over and over until its stack was full. A bug or a mod does that"),
            "c0000094" => ("a calculation went wrong", "it divided by zero, which is a bug in the program"),
            "e06d7363" or "c000041d" or "80000026" or "c000027b" => ("an error inside it was not handled", "an error inside the program was not handled"),
            "e0434352" => ("a .NET error was not handled", "an error in its .NET code was not handled"),
            _ => ("an error it could not handle", "it met an error it could not handle"),
        };
        return new(brief, $"{app} crashed because {what} (code {(code.Length > 0 ? code : "unknown")}, in {where}).",
            new[] { "If it happens once, just start it again.", Verify, Mods, Update, Tune });
    }

    // ------------------------------------------------ blue screens

    enum Kind { Driver, Graphics, Memory, Processor, Disk, Power, Windows }

    static readonly Dictionary<uint, (string Name, Kind Kind)> Stops = new()
    {
        [0x0A] = ("IRQL_NOT_LESS_OR_EQUAL", Kind.Driver), [0x19] = ("BAD_POOL_HEADER", Kind.Driver), [0x1A] = ("MEMORY_MANAGEMENT", Kind.Memory),
        [0x1E] = ("KMODE_EXCEPTION_NOT_HANDLED", Kind.Driver), [0x24] = ("NTFS_FILE_SYSTEM", Kind.Disk), [0x3B] = ("SYSTEM_SERVICE_EXCEPTION", Kind.Driver),
        [0x50] = ("PAGE_FAULT_IN_NONPAGED_AREA", Kind.Memory), [0x7A] = ("KERNEL_DATA_INPAGE_ERROR", Kind.Disk), [0x7B] = ("INACCESSIBLE_BOOT_DEVICE", Kind.Disk),
        [0x7E] = ("SYSTEM_THREAD_EXCEPTION_NOT_HANDLED", Kind.Driver), [0x9F] = ("DRIVER_POWER_STATE_FAILURE", Kind.Power), [0xA0] = ("INTERNAL_POWER_ERROR", Kind.Power),
        [0xC2] = ("BAD_POOL_CALLER", Kind.Driver), [0xD1] = ("DRIVER_IRQL_NOT_LESS_OR_EQUAL", Kind.Driver), [0xEA] = ("THREAD_STUCK_IN_DEVICE_DRIVER", Kind.Graphics),
        [0xEF] = ("CRITICAL_PROCESS_DIED", Kind.Windows), [0x101] = ("CLOCK_WATCHDOG_TIMEOUT", Kind.Processor), [0x109] = ("CRITICAL_STRUCTURE_CORRUPTION", Kind.Memory),
        [0x10E] = ("VIDEO_MEMORY_MANAGEMENT_INTERNAL", Kind.Graphics), [0x113] = ("VIDEO_DXGKRNL_FATAL_ERROR", Kind.Graphics), [0x116] = ("VIDEO_TDR_FAILURE", Kind.Graphics),
        [0x119] = ("VIDEO_SCHEDULER_INTERNAL_ERROR", Kind.Graphics), [0x124] = ("WHEA_UNCORRECTABLE_ERROR", Kind.Processor), [0x12B] = ("FAULTY_HARDWARE_CORRUPTED_PAGE", Kind.Memory),
        [0x133] = ("DPC_WATCHDOG_VIOLATION", Kind.Driver), [0x139] = ("KERNEL_SECURITY_CHECK_FAILURE", Kind.Driver), [0x13A] = ("KERNEL_MODE_HEAP_CORRUPTION", Kind.Driver),
        [0x154] = ("UNEXPECTED_STORE_EXCEPTION", Kind.Disk),
    };

    public static Reason Stop(uint code)
    {
        if ((code & 0xF0000000) != 0) code &= 0xFFFF; // 0x1000007E is 0x7E with a small dump
        bool known = Stops.TryGetValue(code, out var stop);
        string name = known ? $"{stop.Name}, 0x{code:X}" : $"0x{code:X}";
        const string Dump = "The files in C:\\Windows\\Minidump name the driver; WinDbg or BlueScreenView can open them.";
        if (!known)
            return new($"stop code 0x{code:X}", $"Windows stopped with code 0x{code:X}. Drivers, unstable overclocks and faulty memory cause most blue screens.",
                new[] { "Update the graphics, chipset and network drivers.", "Undo overclocks, undervolts and memory profiles.", Dump });
        var (brief, why, fix) = stop.Kind switch
        {
            Kind.Graphics => ("the graphics driver or card", "The graphics card or its driver stopped answering and could not be restarted.",
                new[] { "Undo overclocks and undervolts of the graphics card.", "Install the newest graphics driver with the clean installation option, or go back to the one before.", "Check the card's temperature and its power cables." }),
            Kind.Memory => ("memory", "Something in memory was not what Windows had put there. Unstable or faulty memory does that most often, a bad driver now and then.",
                new[] { "Turn off XMP or EXPO in the BIOS and see if it stops.", "Test the memory with Windows Memory Diagnostic or MemTest86.", "Reseat the memory sticks, or try one at a time." }),
            Kind.Processor => ("the processor or its power", "The processor reported a fault it could not correct, or one of its cores stopped answering. Overclocks, undervolts, too little voltage and overheating do that.",
                new[] { "Undo processor overclocks, undervolts and memory profiles.", "Update the BIOS.", "Check processor temperature and that the cooler is seated firmly.", "If it still happens at standard settings, the processor, motherboard or power supply may be faulty." }),
            Kind.Disk => ("a drive", "Windows could not read something it needs from a drive, or the file system is damaged.",
                new[] { "Back up now.", "Check the drive's health, and reseat it or its cable.", "Open a terminal as administrator and run: chkdsk C: /scan", "Test the memory too: it can cause the same code." }),
            Kind.Power => ("a driver during sleep or wake-up", "A driver did not finish going to sleep or waking up in time.",
                new[] { "Update network, Bluetooth, USB and graphics drivers.", "Unplug USB devices one at a time to find the one.", "Turn off Fast startup in the power options." }),
            Kind.Windows => ("a part of Windows", "A process Windows cannot run without came to an end. Damaged system files or a failing drive do that.",
                new[] { "Open a terminal as administrator and run: sfc /scannow, then DISM /Online /Cleanup-Image /RestoreHealth", "Check the health of the Windows drive." }),
            _ => ("a driver", "A driver used memory or time it was not allowed to. Network, graphics, storage, anti-cheat and virus scanner drivers are the usual ones.",
                new[] { "Update the graphics, network and storage drivers.", "Uninstall what was added just before this began.", "Undo overclocks and memory profiles." }),
        };
        return new($"{brief} ({stop.Name})", $"{why} (Stop code {name}.)", fix.Append(Dump).ToArray());
    }

    // ------------------------------------------------ driver hangs Windows survived

    /// <summary>Severity 2 when the graphics card really stopped answering, 1 for reports without a visible effect.</summary>
    public static (Reason Reason, int Severity, string Id) Hang(string code, string category)
    {
        code = code.Trim().ToLowerInvariant().TrimStart('0');
        switch (code)
        {
            case "141" or "117":
                var gpu = Guide.Find("win-gpu-crash")!;
                return (new("the graphics card stopped answering", $"The graphics card did not finish its work in time, so Windows reset it (code {code}). An unstable overclock, a driver bug, heat or weak power are the usual reasons.", gpu.Fix), 2, "win-gpu-crash");
            case "193":
                return (new("a graphics report, no crash", "The graphics part of Windows saved a report about something unusual (code 193). It is not a crash: Microsoft uses this code only for reports.",
                    new[] { "Ignore it if you noticed nothing.", "If it comes with black screens or freezes, reinstall the graphics driver." }), 1, "win-hang");
            case "1cc":
                return (new("Windows waited too long for something", "A part of Windows waited unusually long for something another part or a driver was holding (code 1cc). It is not a crash: Microsoft uses this code only for reports.",
                    new[] { "Ignore it if you noticed nothing.", "If the PC freezes for moments, update the storage, chipset and graphics drivers." }), 1, "win-hang");
            case "144":
                return (new("a USB device or its controller", "The USB controller reported a problem (code 144). A device, a hub or the USB driver causes that.",
                    new[] { "Unplug USB devices and hubs one at a time to find the one.", "Plug it straight into the PC, not into a hub.", "Update the chipset driver." }), 1, "win-hang");
            default:
                string about = code.Length > 0 ? $"code {code}" : category.Length > 0 ? category : "no code given";
                return (new($"a driver was slow to answer ({about})", $"Windows noticed that a driver or device did not answer in time and saved a report ({about}). The PC carried on.", Guide.Find("win-hang")!.Fix), 1, "win-hang");
        }
    }

    // ------------------------------------------------ files and downloads

    public static Reason File(Exception ex)
    {
        int code = ex.HResult & 0xFFFF;
        return ex switch
        {
            IOException when code is 112 or 39 => new("the disk is full", "The drive has no space left.",
                new[] { "Free some space: empty the recycle bin, delete old recordings, uninstall a game.", "Settings, System, Storage shows what takes the most." }),
            IOException when code is 32 or 33 => new("another program has the file open", "Another program is using the file, most often a virus scanner, a backup or cloud sync program, or a spreadsheet.",
                new[] { "Close the program that has the file open.", "Leave NotchHUD's data folder out of backup and sync." }),
            UnauthorizedAccessException => new("Windows does not allow it", "Windows refused access. The file is write-protected, or Controlled folder access or a virus scanner blocks NotchHUD.",
                new[] { "Choose another folder if you are saving a file yourself.", "In Windows Security, Ransomware protection, allow NotchHUD through Controlled folder access.", "Check that the file is not write-protected." }),
            DirectoryNotFoundException or DriveNotFoundException => new("the folder is not there", "The folder does not exist any more, or its drive is not connected.",
                new[] { "Connect the drive, or choose another folder." }),
            IOException when code is 19 or 21 or 23 or 1117 or 483 => new("the drive reports an error", $"The drive could not write ({ex.Message.TrimEnd('.')}).",
                new[] { "Back up that drive and check its health." }),
            _ => new(ex.Message.TrimEnd('.'), $"Windows says: {ex.Message.TrimEnd('.')}.",
                new[] { "Try again in a moment.", "Check that the drive has space and is connected." }),
        };
    }

    public static Reason Download(Exception ex)
    {
        const string ByHand = "Or download the installer from GitHub and run it; settings and history are kept.";
        switch (ex)
        {
            case HttpRequestException { StatusCode: System.Net.HttpStatusCode.Forbidden or System.Net.HttpStatusCode.TooManyRequests }:
                return new("GitHub allows no more requests for now", "GitHub limits how often one internet address may ask. Everyone behind the same router or VPN counts together.",
                    new[] { "Wait an hour and try again.", "Turn off a VPN if you use one.", ByHand });
            case HttpRequestException { StatusCode: { } status } when (int)status >= 500:
                return new("GitHub has a problem", $"GitHub answered with an error ({(int)status}).", new[] { "Try again later. githubstatus.com shows whether it is down.", ByHand });
            case HttpRequestException { StatusCode: System.Net.HttpStatusCode.NotFound }:
                return new("the download is not there", "GitHub does not have the file any more. The release may be changing at this moment.", new[] { "Try again in a few minutes.", ByHand });
            case TaskCanceledException or TimeoutException or OperationCanceledException:
                return new("the connection is too slow or stopped", "Nothing arrived for a minute.", new[] { "Pause other downloads and try again.", ByHand });
            case HttpRequestException:
                return new("GitHub cannot be reached", "There is no internet connection, or a firewall, a DNS filter or the network blocks GitHub.",
                    new[] { "Check that github.com opens in a browser.", "Allow NotchHUD in the firewall.", "Turn off a VPN or DNS filter and try again." });
            case InvalidDataException:
                return new(ex.Message, "The file that arrived is not the one that was published, so it was not installed. A broken connection, or a virus scanner or network that changes downloads, causes that.",
                    new[] { "Try again, on another network if you can.", ByHand });
            default:
                var f = File(ex);
                return new(f.Short, f.Why, f.Fix.Append(ByHand).ToArray());
        }
    }

    /// <summary>Why event tracing, where FPS come from, could not start.</summary>
    /// <summary>The trace is not there any more: ERROR_WMI_INSTANCE_NOT_FOUND.</summary>
    public static bool TraceGone(Exception ex) => (ex.HResult & 0xFFFF) == 4201;

    public static Reason Tracing(Exception? ex)
    {
        if (ex != null && TraceGone(ex)) ex = null;
        int code = ex == null ? 0 : ex.HResult & 0xFFFF;
        if (ex is UnauthorizedAccessException || code == 5)
            return new("administrator rights are missing", "Windows lets only administrators read frame times.", new[] { "Close NotchHUD and start it with a right click, Run as administrator.", "Or turn on Start with Windows in Settings, Updates and startup: then it always starts with these rights." });
        if (code == 1450)
            return new("too many traces are running", "Windows allows a limited number of event traces at a time, and all of them are in use by other programs.",
                new[] { "Close other monitoring, FPS and tracing tools.", "Restart the PC: traces left behind by crashed programs go away then." });
        if (ex == null)
            return new("another program stopped it", "The trace NotchHUD reads frame times from was stopped from outside. A second NotchHUD in another Windows account, or a tool that ends traces, does that.",
                new[] { "NotchHUD starts it again by itself.", "If it keeps happening, sign out the other Windows account and close other FPS tools." });
        return new(ex.Message.TrimEnd('.'), $"Windows says: {ex.Message.TrimEnd('.')}.", Guide.Find("own-fps")!.Fix);
    }

    // ------------------------------------------------ why a session was cut short

    /// <param name="Id">Event number.</param>
    /// <param name="Data">The event's values, in order.</param>
    public sealed record LogEntry(DateTime Time, string Provider, int Id, string[] Data);

    /// <summary>What ended the PC or NotchHUD after the last moment that was saved.</summary>
    public static Reason CutShort(DateTime last, IEnumerable<LogEntry> log, string ownPath)
    {
        // The save is up to a minute old. Shutdown errors are written at the next start, however late that is.
        var after = log.Where(e => e.Time >= last.AddMinutes(-2)).OrderBy(e => e.Time).ToList();
        static string At(LogEntry e, int i) => i < e.Data.Length ? e.Data[i] : "";
        bool Is(LogEntry e, string provider, int id) => e.Id == id && e.Provider.Equals(provider, StringComparison.OrdinalIgnoreCase);

        // Whatever came first ended the session; later ones belong to later starts.
        foreach (var e in after)
        {
            bool then = e.Time <= last.AddMinutes(5); // saved every minute, so what ended it followed soon
            if (then && Is(e, "Application Error", 1000) && string.Equals(At(e, 10), ownPath, StringComparison.OrdinalIgnoreCase))
                return new("NotchHUD crashed", "NotchHUD itself crashed while the game was running. That is a mistake in NotchHUD, not in your PC or the game.", Guide.Find("own-crash")!.Fix);
            if (Is(e, "User32", 1074))
            {
                if (!then) break; // the PC went on and was shut down properly later: it did not stop with the session
                string by = Path.GetFileNameWithoutExtension(At(e, 0).Split(" (")[0].Trim());
                bool user = by.Equals("StartMenuExperienceHost", StringComparison.OrdinalIgnoreCase) || by.Equals("explorer", StringComparison.OrdinalIgnoreCase) || by.Equals("shutdown", StringComparison.OrdinalIgnoreCase);
                bool update = by.Equals("TrustedInstaller", StringComparison.OrdinalIgnoreCase) || by.StartsWith("MoUso", StringComparison.OrdinalIgnoreCase) || by.StartsWith("Usoclient", StringComparison.OrdinalIgnoreCase);
                if (update) return new("Windows restarted for an update", "Windows Update restarted the PC while the game was running.",
                    new[] { "Set active hours in Settings, Windows Update, Advanced options, so it does not restart while you play.", "Restart yourself when Windows says an update is waiting." });
                if (user) return new("the PC was shut down", "The PC was shut down or restarted before the game was closed.", new[] { "Close the game first; then the session ends properly." });
                return new($"{by} restarted the PC", $"The program {by} shut the PC down or restarted it while the game was running.", new[] { $"Check in {by} whether it may restart the PC by itself." });
            }
            bool stopped = Is(e, "Microsoft-Windows-Kernel-Power", 41), blue = Is(e, "Microsoft-Windows-WER-SystemErrorReporting", 1001);
            if (!stopped && !blue) continue;
            uint code = blue ? StopCode(At(e, 0)) : uint.TryParse(At(e, 0), out uint c) ? c : 0;
            // Power loss and blue screen are both written at the next start; the one with a code says more.
            if (code == 0 && after.FirstOrDefault(x => Is(x, "Microsoft-Windows-WER-SystemErrorReporting", 1001) && x.Time - e.Time < TimeSpan.FromMinutes(10)) is { } report) code = StopCode(At(report, 0));
            if (code != 0) { var r = Stop(code); return new("blue screen: " + r.Short, "Windows crashed with a blue screen. " + r.Why, r.Fix); }
            var power = Guide.Find("win-power")!;
            return new("the PC lost power or reset", "The PC went off without shutting down and without a blue screen. " +
                "The power failed, the power button was held, or the PC reset itself because of an unstable overclock, a weak power supply or heat.", power.Fix);
        }
        return new("NotchHUD was closed from outside", "Windows logged no crash and no restart, so NotchHUD was most likely ended by another program, by Task Manager or by a virus scanner.",
            new[] { "Close NotchHUD from its tray menu, so a running session is saved to the end.", "If a virus scanner did it, allow NotchHUD there." });
    }

    /// <summary>"0x00000116 (0x…, …)" as a number, 0 when there is none.</summary>
    public static uint StopCode(string text)
    {
        int at = text.IndexOf("0x", StringComparison.OrdinalIgnoreCase);
        if (at < 0) return 0;
        string hex = new(text[(at + 2)..].TakeWhile(Uri.IsHexDigit).ToArray());
        return ulong.TryParse(hex, System.Globalization.NumberStyles.HexNumber, null, out ulong v) ? (uint)v : 0;
    }

    /// <summary>The entries that can say why the PC or NotchHUD stopped. Slow; call from a worker thread.</summary>
    public static List<LogEntry> ReadStops(DateTime from)
    {
        var list = new List<LogEntry>();
        void Read(string log, string which)
        {
            string query = $"*[System[({which}) and TimeCreated[@SystemTime >= '{from.ToUniversalTime():yyyy-MM-ddTHH:mm:ss.000Z}']]]";
            using var reader = new EventLogReader(new EventLogQuery(log, PathType.LogName, query));
            for (EventRecord? e; list.Count < 200 && (e = reader.ReadEvent()) != null;)
                using (e) list.Add(new LogEntry(e.TimeCreated ?? DateTime.Now, e.ProviderName ?? "", e.Id, e.Properties.Select(p => p.Value?.ToString() ?? "").ToArray()));
        }
        Read("System", "(Provider[@Name='Microsoft-Windows-Kernel-Power'] and EventID=41) or (Provider[@Name='Microsoft-Windows-WER-SystemErrorReporting'] and EventID=1001) or (Provider[@Name='User32'] and EventID=1074)");
        Read("Application", "Provider[@Name='Application Error'] and EventID=1000");
        return list;
    }
}
