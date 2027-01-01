namespace NotchHUD;

/// <param name="Title">What the user notices.</param>
/// <param name="Why">What causes it, in plain words.</param>
/// <param name="Fix">What to do about it, most likely to work first.</param>
public sealed record Help(string Id, string Group, string Title, string Why, string[] Fix, string Link = "", string LinkText = "");

/// <summary>
/// Everything NotchHUD can report, each with why it happens and how to fix it. Alerts, the
/// health window, reports and Problems and fixes all take their explanation from here.
/// </summary>
static class Guide
{
    const string Games = "In games", Before = "Before a game", Heat = "Heat and hardware", Net = "Network", Win = "Windows errors", Own = "NotchHUD itself";
    const string Pawn = "https://pawnio.eu", Issues = "https://github.com/cagatay-softgineer/NotchHUD/issues";

    public static readonly Help[] All =
    {
        // ------------------------------------------------ in games
        new("stutter", Games, "Stutters",
            "Single frames took far longer than the ones around them. The usual reasons are full video memory, the game reading from the disk, a busy background program, one processor core at its limit, or the game preparing graphics (shaders) for the first time.",
            new[] { "Read the session report: it names what the stutters went together with.", "Lower texture quality if video memory is full.", "Close programs that were busy.", "In a new game, or after a driver or game update, play the same area again: stutter from preparing shaders goes away by itself." }),
        new("periodic", Games, "Stutter on a timer",
            "The hitches come at a fixed interval, which games rarely do. Another program is asking the hardware for something at that interval: monitoring, RGB lighting and motherboard tools are the usual ones.",
            new[] { "Close monitoring, RGB and launcher programs one at a time until it stops.", "Set the one that causes it to check less often, or keep it closed while you play.", "If it goes on with all of them closed, close NotchHUD too, to rule it out." }),
        new("freeze", Games, "The game froze",
            "No new frame arrived for over a second. The game was waiting: for the disk, for memory that had run out, or for a graphics driver that had stopped answering.",
            new[] { "Look at what else was reported at that moment, here and in the session's timeline.", "Move the game to an SSD if it freezes when new areas load.", "If Windows also logged a graphics driver error, reinstall the graphics driver.", "Let the launcher verify the game's files." }),
        new("vsync", Games, "V-Sync is halving the FPS",
            "With V-Sync on and a fixed refresh rate, a game that just misses the refresh rate has to wait for the next refresh, so it drops to exactly half.",
            new[] { "Turn on FreeSync or G-Sync if your screen has it.", "Or turn V-Sync off and cap the FPS a little below what the game holds.", "Or lower graphics settings until it holds the full refresh rate." }),
        new("vram", Games, "Video memory is full",
            "The game needs more video memory than the graphics card has. What does not fit goes to normal memory, which is much slower, and that causes hitches and blurry textures.",
            new[] { "Lower texture quality first: it uses the most video memory and costs almost no FPS.", "Lower the resolution or turn ray tracing off.", "Close browsers and other games: they hold video memory too." }),
        new("vramsoon", Games, "Video memory is filling up",
            "Use of video memory kept rising over the last half minute. When it is full, hitches follow.",
            new[] { "Lower texture quality before it fills up.", "Restart the game if it rises for hours in the same place: some games never give memory back." }),
        new("drop", Games, "FPS drop",
            "The frame rate fell well below its average. A heavier scene does that, and so do heat, full video memory or a background program that woke up.",
            new[] { "If it happens in the same places, lower shadows, effects or view distance.", "If it happens at random, check for heat and for busy background programs.", "On a laptop, plug in the charger: on battery the hardware is slowed down." }),
        new("usual", Games, "Slower than usual",
            "This session is below what the game normally reaches on this PC. Something changed: the game, its settings, the driver, the temperature or what runs in the background.",
            new[] { "Think of what changed lately: a game update, new settings, a new driver.", "Check whether the graphics card is hotter than normal; if so, clean out the dust.", "Restart the PC and compare again.", "Note the change under Did it help? to see if undoing it works." }),
        new("hog", Games, "A background program is busy",
            "Another program uses a good part of the processor while you play, so less is left for the game.",
            new[] { "Close it while you play.", "If it is an updater or a virus scan, let it finish first.", "Keep the auto-optimizer on: it slows known background programs down while a game is in front." }),
        new("ram", Games, "Memory is nearly full",
            "The game and everything else that is open use almost all of the PC's memory. Windows then moves parts to the disk, and the game stalls when it needs them back.",
            new[] { "Close browsers and other large programs.", "Restart the game if its memory use keeps growing.", "If this happens with little else open, the PC needs more memory." }),
        new("game-crash", Games, "The game crashed",
            "The game ran into an error it could not handle, and Windows closed it.",
            new[] { "Let the launcher verify or repair the game's files.", "Install the newest graphics driver.", "Remove mods and overlays, then add them back one at a time.", "Undo overclocks and undervolts, including those of the graphics card." }),
        new("cutshort", Games, "A session was cut short",
            "The PC or NotchHUD stopped while the game was still running, so the session never ended properly.",
            new[] { "If the PC restarted by itself, look at the Windows errors listed here.", "The session is saved up to about a minute before it stopped." }),

        // ------------------------------------------------ before a game
        new("pre-hz", Before, "The screen runs below its highest refresh rate",
            "Windows is set to a lower refresh rate than the screen can show at this resolution. This often happens after a driver update, or with a cable that cannot carry more.",
            new[] { "Open Settings, System, Display, Advanced display and choose the highest refresh rate.", "If it is not offered, use DisplayPort or a newer HDMI cable.", "If you chose the lower rate on purpose, nothing is wrong." },
            "ms-settings:display-advanced", "Open the display settings"),
        new("pre-ram", Before, "Little memory is free",
            "Other programs already use most of the memory, so the game may not get what it needs.",
            new[] { "Close browsers and other large programs before you play.", "Restart the PC if memory stays full with nothing open." }),
        new("pre-vram", Before, "Other programs hold video memory",
            "Browsers, launchers, wallpapers and video programs keep pictures in video memory. The game gets what is left.",
            new[] { "Close browsers, animated wallpapers and other games.", "Turn off hardware acceleration in programs that have to stay open." }),
        new("pre-settings", Before, "Some of the game's settings are higher than the PC can keep up with",
            "Earlier sessions of this game stayed under the frame rate you aim for, and its settings file shows which settings cost the most.",
            new[] { "Open Games and settings in the tray menu: it lists what to change and why.", "Change them in the game's own menu. The next session measures what it did.", "If it looks worse than you like, choose Looks as the goal for this game there." }),
        new("pre-apps", Before, "A large program is open in the background",
            "One program holds two gigabytes of memory or more while you play.",
            new[] { "Close it, unless you need it during the game." }),
        new("pre-heat", Before, "The processor is hot before the game starts",
            "It is already close to its limit without the load of a game. Either something is working hard in the background, or heat is not getting away.",
            new[] { "Open What is happening now to see which program is busy.", "Check that the cooler's fan and pump are running.", "Clean out dust and give the case some air." }),
        new("pre-shift", Before, "This game runs differently than before",
            "Its frame rate or temperatures have moved away from earlier sessions and stayed there.",
            new[] { "Open What it has learned to see since when.", "Compare that date with game updates, driver updates and changes to the PC.", "If only the temperature went up, clean out dust." }),
        new("pre-app", Before, "A program that slows this game down is open",
            "Earlier sessions ran worse whenever this program was busy.",
            new[] { "Close it before you play and compare." }),

        // ------------------------------------------------ heat and hardware
        new("cputemp", Heat, "The processor is hot",
            "It is within a few degrees of its own limit. At the limit it slows itself down, which costs FPS. Dust, a cooler that is not seated well, dried-out paste or a hot room are the usual reasons.",
            new[] { "Clean the cooler and the case filters.", "Check that the fans and the pump are running.", "Renew the thermal paste if it is several years old.", "On a laptop, raise the back and clear its vents.", "Some processors are built to run close to their limit under full load. If the clock speed does not drop, no harm is done." }),
        new("heatsoon", Heat, "The processor keeps heating up",
            "Its temperature has been climbing steadily and will reach the hot mark if it goes on like this.",
            new[] { "Check that the cooler's fan speeds up under load.", "Give the case some air: open the front, clean the filters.", "Cap the FPS: fewer frames make less heat." }),
        new("cpu-heat", Heat, "The processor slows itself down from heat",
            "It reached its temperature limit and lowers its speed to protect itself. FPS drops with it.",
            new[] { "Clean the cooler and check that it is seated firmly.", "Make sure the fan and the pump are running.", "Renew the thermal paste.", "Undo processor overclocks." }),
        new("cpu-power", Heat, "The processor slows down without heat",
            "It is busy but runs below its normal speed although it is cool. A power limit in the BIOS, a power-saving mode or running on battery does that.",
            new[] { "On a laptop, plug in the maker's own charger and choose the performance mode.", "Set the Windows power mode to Best performance.", "Look at the power limits in the BIOS." },
            "ms-settings:powersleep", "Open the power settings"),
        new("gputemp", Heat, "The graphics card is hot",
            "It is close to the temperature at which it slows down. Dust, slow fans or little air in the case are the usual reasons.",
            new[] { "Clean the graphics card's fans and the case filters.", "Raise the fan curve in the graphics card's software.", "Cap the FPS: a card at 100% makes the most heat." }),
        new("gpu-heat", Heat, "The graphics card slows itself down from heat",
            "It reached its temperature limit and lowers its speed to protect itself. FPS drops with it.",
            new[] { "Check that all of the card's fans are turning.", "Clean out dust and give the case more air.", "Raise the fan curve, or cap the FPS.", "Undo graphics card overclocks." }),
        new("gpu-power", Heat, "The graphics card is at its power limit",
            "It would run faster but may not use more power. For many cards this is normal in heavy games and nothing is broken.",
            new[] { "Nothing needs fixing if the FPS is fine.", "Raise the power limit in the graphics card's software if it allows that.", "Check that its power cables are firmly plugged in, one cable per socket.", "On a laptop, plug in the charger and choose the performance mode." }),
        new("cpu-temp", Heat, "Processor temperature",
            "The reading is high or close to the limit.",
            new[] { "Clean the cooler and the case filters.", "Check that the fans and the pump are running." }),
        new("cpu-clock", Heat, "Processor speed is held back",
            "A power limit keeps the processor below its normal speed.",
            new[] { "Choose the performance mode on a laptop.", "Look at the power limits in the BIOS." }),
        new("gpu-temp", Heat, "Graphics card temperature",
            "The reading is high or close to the limit.",
            new[] { "Clean the card's fans and the case filters.", "Raise the fan curve in the graphics card's software." }),
        new("gpu-clock", Heat, "Graphics card speed is held back",
            "A power or driver limit keeps the card below the speed it reached before.",
            new[] { "This is normal for many cards under full load.", "Look at the power limit in the graphics card's software." }),
        new("gpu-fan", Heat, "The graphics card's fan is not turning",
            "The card is hot, and its fan reports almost no speed. The fan is stuck, unplugged or worn out, or a fan program set it to zero.",
            new[] { "Close the game and let the card cool down.", "Close fan-control software and see whether the fan starts.", "Look whether a cable touches the blades.", "If it never turns, have the fan replaced." }),
        new("fan", Heat, "A fan stopped",
            "A fan that was turning before now reports almost no speed while the PC is warm. Some fans stop on purpose when it is cool, but not at this temperature.",
            new[] { "Look at the fan: a cable may be touching the blades.", "Check its plug on the motherboard.", "Check the fan curve in the BIOS or in the fan-control program.", "Replace the fan if it does not turn." }),
        new("drive-temp", Heat, "A drive is hot",
            "Drives slow down when they get hot, and heat shortens their life. NVMe drives under a graphics card get hot most easily.",
            new[] { "Put a heatsink on the NVMe drive; many motherboards come with one.", "Give the case more air.", "Pause large downloads or copies while you play." }),
        new("drive-life", Heat, "A drive is wearing out",
            "SSDs can only be written a limited number of times, and this one has used most of it. It may still work for a long time, or fail without warning.",
            new[] { "Back up what matters on it now.", "Plan a replacement.", "Move downloads and recordings to another drive." }),
        new("drive-spare", Heat, "A drive is running out of spare blocks",
            "The drive replaces worn-out blocks with spare ones, and few are left. After that, data gets lost.",
            new[] { "Back it up today.", "Replace the drive." }),
        new("battery-wear", Heat, "The battery is worn",
            "Batteries lose capacity with age, heat and use. This one holds clearly less than when it was new.",
            new[] { "Use the maker's battery limit (usually 80%) when the laptop is plugged in most of the time.", "Replace the battery if it no longer lasts long enough." }),
        new("sensor-cpu", Heat, "No processor temperature",
            "Reading it needs the PawnIO driver. It is missing, or it is blocked from loading.",
            new[] { "Install PawnIO from pawnio.eu, or run: winget install namazso.PawnIO", "Restart the PC, then NotchHUD.", "If it is installed already, a virus scanner or an anti-cheat may be blocking it. NotchHUD works without it, but cannot warn you about processor heat." },
            Pawn, "Open pawnio.eu"),
        new("sensor-gpu", Heat, "No graphics card readings",
            "Windows or the graphics driver gives no temperature or load for the card. This happens without the maker's driver, during a driver update, and on laptops that switch the card off to save power.",
            new[] { "Install the graphics driver from NVIDIA, AMD or Intel instead of the one Windows installs.", "After a driver update, restart the PC.", "On a laptop, the readings come back when a game starts the card." }),

        // ------------------------------------------------ network
        new("net-router", Net, "Wi-Fi or router trouble",
            "Your own router answers slowly or not at all, so the problem is between this PC and the router. A weak Wi-Fi signal, a crowded channel, a bad cable or a busy router does that.",
            new[] { "Use a network cable if you can.", "On Wi-Fi, use the 5 or 6 GHz band and move closer to the router.", "Pause downloads on this and other devices.", "Restart the router." }),
        new("net-internet", Net, "Internet lag",
            "The router answers quickly, but the internet beyond it is slow or loses data. Either your line is busy, or the provider has a problem.",
            new[] { "Pause downloads, uploads and streams on every device.", "Turn off a VPN if you use one.", "Restart the modem or router.", "If it goes on for hours, tell your provider that the router is fine but the line loses packets." }),
        new("net-offline", Net, "The internet connection is gone",
            "Nothing outside your home answers any more.",
            new[] { "Look at the router: a red or missing internet light means the line is down.", "Restart the modem and router and wait a few minutes.", "Check that Wi-Fi is on and the cable is plugged in.", "If other devices are offline too, ask the provider." },
            "ms-settings:network-status", "Open the network settings"),
        new("net-noping", Net, "Ping cannot be measured here",
            "The internet works, but pings get no answer. A firewall, a VPN or the network you are in blocks them. Games are not affected.",
            new[] { "Nothing is broken: NotchHUD just cannot show the ping or warn about lag.", "Allow ICMP in the firewall if you want the ping back." }),

        // ------------------------------------------------ windows errors
        new("win-whea", Win, "Hardware error (WHEA)",
            "The processor, the memory or something on the PCIe bus reported a fault to Windows. Overclocks, XMP or EXPO memory profiles and badly seated cards cause most of them.",
            new[] { "Undo processor and memory overclocks, including XMP or EXPO, and see if it stops.", "Update the BIOS and the chipset driver.", "Reseat the graphics card and NVMe drives.", "If it still comes back at standard settings, a part is failing." }),
        new("win-corrected", Win, "Hardware error that was corrected",
            "The hardware made a mistake, noticed it and repaired it. Nothing was lost. One now and then is harmless; many in a row point to an unstable overclock or a bad connection.",
            new[] { "Ignore a single one.", "If they keep coming, undo overclocks and memory profiles.", "If the message names PCIe, reseat the card or drive, or set its PCIe version one step lower in the BIOS." }),
        new("win-power", Win, "Unexpected shutdown",
            "Windows was not shut down properly. The power failed, the PC reset itself, or someone held the power button.",
            new[] { "If you held the button because it hung, look for driver errors listed here.", "If it happens under load, check the power supply and its cables, and undo overclocks and undervolts.", "Check temperatures: some PCs switch off when they overheat.", "Try another wall socket or power strip." }),
        new("win-bsod", Win, "Blue screen",
            "Windows met an error it could not survive and restarted to protect your data. Drivers, unstable overclocks and faulty memory cause most of them.",
            new[] { "Update the graphics, chipset and network drivers.", "Undo overclocks, undervolts and memory profiles.", "Test the memory with Windows Memory Diagnostic." },
            "https://learn.microsoft.com/en-us/windows-hardware/drivers/debugger/bug-check-code-reference2", "What the code means (Microsoft)"),
        new("win-gpu-crash", Win, "The graphics driver crashed",
            "The graphics card stopped answering, and Windows restarted its driver. The screen goes black for a moment, and games often close. An unstable overclock, a driver bug, heat or weak power are the usual reasons.",
            new[] { "Undo overclocks and undervolts of the graphics card.", "Install the newest driver with the clean installation option; if this began with a new driver, go back to the one before.", "Check the card's temperature and its power cables.", "If it happens in one game only, lower its settings and turn ray tracing off." }),
        new("win-gpu-error", Win, "Graphics driver error",
            "The graphics driver wrote a problem to the Windows log. It carried on by itself.",
            new[] { "Ignore a single one.", "If they come with stutter or black screens, reinstall the graphics driver." }),
        new("win-hang", Win, "A driver did not answer in time",
            "Windows noticed that a driver or device was slow to answer and saved a report. The PC carried on.",
            new[] { "Ignore a single one if you noticed nothing.", "If it happens often, update the graphics, chipset and storage drivers." },
            "https://learn.microsoft.com/en-us/windows-hardware/drivers/debugger/kernel-live-dump-code-reference", "What the code means (Microsoft)"),
        new("win-disk", Win, "Disk error",
            "A drive could not read or write something. The drive is failing, its cable is loose, or, for a USB drive, it was pulled out.",
            new[] { "Back up that drive now.", "Look at its health under Hardware health or with the maker's tool.", "Swap or reseat its cable.", "Replace the drive if the errors go on." }),
        new("win-paging", Win, "A drive was slow or failed for a moment",
            "Windows had trouble moving memory to or from a drive. USB drives that were unplugged cause this too.",
            new[] { "Ignore it if you just unplugged a USB drive.", "Otherwise back up, and check the drive's health and cable." }),
        new("win-ntfs", Win, "The file system is damaged",
            "Files on a drive no longer match its table of contents. A power cut, a crash or a failing drive does that.",
            new[] { "Back up what matters.", "Open a terminal as administrator and run: chkdsk C: /scan (with the letter of the drive).", "If it comes back, check the drive's health." }),
        new("win-reset", Win, "A drive had to be reset",
            "The drive stopped answering for a moment, and Windows restarted it. Everything waits meanwhile, which feels like a freeze.",
            new[] { "Update the drive's firmware and the chipset driver.", "Reseat the drive or its cable.", "Back up if it keeps happening." }),
        new("win-cpu-limit", Win, "The BIOS limits the processor's speed",
            "The PC's firmware holds the processor below full speed, because of heat, power or a weak charger. On laptops a short limit is normal.",
            new[] { "Plug in the maker's own charger.", "Choose the performance mode.", "Clean the cooler.", "Update the BIOS." }),
        new("win-malware", Win, "Windows found malware",
            "Microsoft Defender found a file or program it considers harmful.",
            new[] { "Open Windows Security, Protection history, and see what was done.", "Let it remove or quarantine the file.", "Run a full scan.", "Game cheats, trainers and mods are often flagged. Allow one only if you trust where it came from." },
            "windowsdefender://threat", "Open Windows Security"),
        new("win-crash", Win, "A program crashed",
            "A program ran into an error it could not handle, and Windows closed it.",
            new[] { "Start it again. If it happens once, ignore it.", "Update or reinstall it if it keeps crashing." }),
        new("win-apphang", Win, "A program stopped responding",
            "The program did not react to Windows for several seconds, so it was closed. It was busy, or waiting for a disk, the network or the graphics driver.",
            new[] { "Start it again. If it happens once, ignore it.", "For a game, verify its files and check for full memory.", "If several programs do this, check the drives' health." }),

        // ------------------------------------------------ notchhud itself
        new("own-fps", Own, "FPS cannot be measured",
            "NotchHUD reads frame times from Windows event tracing, and that could not be started or was stopped.",
            new[] { "Start NotchHUD as administrator.", "Close other FPS and tracing tools (PresentMon, CapFrameX, Windows Performance Recorder).", "Restart the PC: a trace left behind by a crashed program goes away then." }),
        new("lowmemory", Own, "NotchHUD is in low memory mode",
            "The PC has little free memory left, so NotchHUD made itself smaller: moving themes and music effects rest, and it reads and draws less often. FPS, frame times and stutters are measured the same.",
            new[] { "Close browsers and other large programs. The mode ends by itself after a minute with enough free memory.", "Settings, Performance, Low memory mode switches it off or keeps it on.", "If the PC is often short of memory, more memory helps games more than any setting." }),
        new("own-noframes", Own, "No FPS for this game",
            "The game fills the screen, but Windows reports no frames from it. Some anti-cheat systems hide them, and a few games draw through another program.",
            new[] { "Wait until the game is past its launcher and loading screens.", "Run NotchHUD as administrator.", "If a game with anti-cheat still shows nothing, its FPS cannot be read from outside. Use the game's own FPS display." }),
        new("own-hidden", Own, "The notch may be hidden by this game",
            "The game runs in exclusive fullscreen, where Windows can keep other windows from showing on top. Statistics are still recorded.",
            new[] { "Choose borderless or windowed fullscreen in the game's video settings.", "If you can see the notch, nothing is wrong." }),
        new("own-sensors", Own, "The sensors do not answer",
            "Reading the hardware failed several times in a row or never came back. A driver being updated, another monitoring tool or a drive that hangs can block it.",
            new[] { "Wait a minute: NotchHUD keeps trying.", "Close other monitoring programs (HWiNFO, AIDA64, MSI Afterburner).", "Restart NotchHUD, then the PC." }),
        new("own-save", Own, "Settings or history could not be saved",
            "Windows did not let NotchHUD write its files.",
            new[] { "Free some space on the Windows drive.", "Allow NotchHUD in your virus scanner and under Controlled folder access.", "NotchHUD tries again by itself; what is on screen is not lost until you close it." }),
        new("own-damaged", Own, "A saved file was damaged",
            "One of NotchHUD's files could not be read as it should be. A crash, a power cut or a disk error during a save does that.",
            new[] { "Nothing to do if the backup was used: at most the last change is missing.", "The damaged file is kept next to it, ending in .damaged.", "If this happens again, check the drive's health." }),
        new("own-update", Own, "The update did not work",
            "The new version could not be downloaded or put in place. The version you have keeps working.",
            new[] { "Try again from the tray menu.", "Or download the installer from GitHub and run it; settings and history are kept." },
            "https://github.com/cagatay-softgineer/NotchHUD/releases/latest", "Open the download page"),
        new("own-hotkey", Own, "A shortcut does nothing",
            "Another program registered the same keys first, and Windows gives them to one program only.",
            new[] { "Open Settings, Hotkeys and choose other keys.", "Or close the other program, or change its shortcut. Graphics card software, recorders and chat programs often use such keys." }),
        new("own-autostart", Own, "NotchHUD does not start with Windows as it should",
            "It starts through a scheduled task, and that task is missing, points to a place where NotchHUD no longer is, or could not be changed.",
            new[] { "Open Settings, Updates and startup and turn Start with Windows off and on again.", "Do that again after you move the portable version to another folder." }),
        new("own-voice", Own, "Alerts are not read out loud",
            "Windows has no working voice, or no sound output.",
            new[] { "Add a voice under Settings, Time and language, Speech.", "Check that a speaker or headset is connected.", "Restart NotchHUD afterwards." },
            "ms-settings:speech", "Open the speech settings"),
        new("own-events", Own, "Windows errors cannot be watched",
            "NotchHUD could not read one of the Windows event logs. The log is switched off, damaged or needs administrator rights.",
            new[] { "Start NotchHUD as administrator.", "Open Services and check that Windows Event Log is running.", "If only the Defender log is missing, another virus scanner is in use, and nothing is wrong." }),
        new("own-screen", Own, "The chosen screen is not connected",
            "NotchHUD is set to a screen that Windows does not list at the moment, so it shows on the primary one.",
            new[] { "Turn the screen on or plug it in: the notch goes back to it.", "Or choose another screen in Settings, Appearance." }),
        new("own-cockpit", Own, "The Cockpit has no screen",
            "The Cockpit fills a second screen, and Windows lists only one at the moment.",
            new[] { "Turn the second screen on or plug it in: the Cockpit opens there by itself.", "In Windows, press Win+P and choose Extend. Duplicate counts as one screen.", "Or choose the screen in Settings, Cockpit. The main screen works too, behind your game.", "Turn the Cockpit off in the tray menu if you do not use it." }),
        new("own-phone", Own, "The phone view does not work",
            "NotchHUD serves the page for phones on a port of this PC, and that port could not be opened. Most often another program already uses it.",
            new[] { "Choose another port in Settings, Phone, such as 8788, and scan the new code.", "On the phone, use the same network as the PC, not mobile data or a guest Wi-Fi.", "In Windows, set the network to Private: Settings, Network and internet, your network." }),
        new("own-optimizer", Own, "The auto-optimizer could not do its work",
            "Windows or an anti-cheat did not allow the priority of a program to be changed. The game runs as it would without the optimizer.",
            new[] { "Nothing needs fixing.", "Turn the optimizer off in Settings, Behaviour if you do not want it." }),
        new("own-crash", Own, "NotchHUD crashed or met an error",
            "That is a mistake in NotchHUD, not in your PC.",
            new[] { "Update NotchHUD if a newer version is available.", "Report it on GitHub with the file log.old.txt from the data folder (Settings, Privacy and data). Read it first: it names the programs and games that ran." },
            Issues, "Report it on GitHub"),
    };

    static readonly Dictionary<string, Help> ById = All.ToDictionary(h => h.Id, StringComparer.Ordinal);

    /// <summary>The entry for an alert key or a health item key ("drive-temp:Samsung SSD" is "drive-temp"), or null.</summary>
    public static Help? Find(string key)
    {
        int colon = key.IndexOf(':');
        return ById.GetValueOrDefault(colon < 0 ? key : key[..colon]);
    }

    /// <summary>The first thing to try, for places with room for one sentence.</summary>
    public static string First(string id) => Find(id)?.Fix[0] ?? "";

    /// <summary>The whole guide as a document. docs/TROUBLESHOOTING.md is made from this.</summary>
    public static string ToMarkdown()
    {
        var sb = new System.Text.StringBuilder("# Problems and fixes\n\nEverything NotchHUD can report, why it happens and how to fix it. In the app, open **Problems and fixes…** in the tray menu: it lists what happened on your PC and can show this whole list too.\n\n");
        sb.Append("Written by `NotchHUD.exe --guide docs/TROUBLESHOOTING.md` from `Guide.cs`. Change it there.\n");
        foreach (var group in All.GroupBy(h => h.Group))
        {
            sb.Append($"\n## {group.Key}\n");
            foreach (var h in group)
            {
                sb.Append($"\n### {h.Title}\n\n**Why:** {h.Why}\n\n**How to fix it:**\n\n");
                for (int i = 0; i < h.Fix.Length; i++) sb.Append($"{i + 1}. {h.Fix[i]}\n");
                if (h.Link.StartsWith("https://")) sb.Append($"\n[{h.LinkText}]({h.Link})\n");
            }
        }
        return sb.ToString();
    }
}
