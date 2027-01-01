# Problems and fixes

Everything NotchHUD can report, why it happens and how to fix it. In the app, open **Problems and fixes…** in the tray menu: it lists what happened on your PC and can show this whole list too.

Written by `NotchHUD.exe --guide docs/TROUBLESHOOTING.md` from `Guide.cs`. Change it there.

## In games

### Stutters

**Why:** Single frames took far longer than the ones around them. The usual reasons are full video memory, the game reading from the disk, a busy background program, one processor core at its limit, or the game preparing graphics (shaders) for the first time.

**How to fix it:**

1. Read the session report: it names what the stutters went together with.
2. Lower texture quality if video memory is full.
3. Close programs that were busy.
4. In a new game, or after a driver or game update, play the same area again: stutter from preparing shaders goes away by itself.

### Stutter on a timer

**Why:** The hitches come at a fixed interval, which games rarely do. Another program is asking the hardware for something at that interval: monitoring, RGB lighting and motherboard tools are the usual ones.

**How to fix it:**

1. Close monitoring, RGB and launcher programs one at a time until it stops.
2. Set the one that causes it to check less often, or keep it closed while you play.
3. If it goes on with all of them closed, close NotchHUD too, to rule it out.

### The game froze

**Why:** No new frame arrived for over a second. The game was waiting: for the disk, for memory that had run out, or for a graphics driver that had stopped answering.

**How to fix it:**

1. Look at what else was reported at that moment, here and in the session's timeline.
2. Move the game to an SSD if it freezes when new areas load.
3. If Windows also logged a graphics driver error, reinstall the graphics driver.
4. Let the launcher verify the game's files.

### V-Sync is halving the FPS

**Why:** With V-Sync on and a fixed refresh rate, a game that just misses the refresh rate has to wait for the next refresh, so it drops to exactly half.

**How to fix it:**

1. Turn on FreeSync or G-Sync if your screen has it.
2. Or turn V-Sync off and cap the FPS a little below what the game holds.
3. Or lower graphics settings until it holds the full refresh rate.

### Video memory is full

**Why:** The game needs more video memory than the graphics card has. What does not fit goes to normal memory, which is much slower, and that causes hitches and blurry textures.

**How to fix it:**

1. Lower texture quality first: it uses the most video memory and costs almost no FPS.
2. Lower the resolution or turn ray tracing off.
3. Close browsers and other games: they hold video memory too.

### Video memory is filling up

**Why:** Use of video memory kept rising over the last half minute. When it is full, hitches follow.

**How to fix it:**

1. Lower texture quality before it fills up.
2. Restart the game if it rises for hours in the same place: some games never give memory back.

### FPS drop

**Why:** The frame rate fell well below its average. A heavier scene does that, and so do heat, full video memory or a background program that woke up.

**How to fix it:**

1. If it happens in the same places, lower shadows, effects or view distance.
2. If it happens at random, check for heat and for busy background programs.
3. On a laptop, plug in the charger: on battery the hardware is slowed down.

### Slower than usual

**Why:** This session is below what the game normally reaches on this PC. Something changed: the game, its settings, the driver, the temperature or what runs in the background.

**How to fix it:**

1. Think of what changed lately: a game update, new settings, a new driver.
2. Check whether the graphics card is hotter than normal; if so, clean out the dust.
3. Restart the PC and compare again.
4. Note the change under Did it help? to see if undoing it works.

### A background program is busy

**Why:** Another program uses a good part of the processor while you play, so less is left for the game.

**How to fix it:**

1. Close it while you play.
2. If it is an updater or a virus scan, let it finish first.
3. Keep the auto-optimizer on: it slows known background programs down while a game is in front.

### Memory is nearly full

**Why:** The game and everything else that is open use almost all of the PC's memory. Windows then moves parts to the disk, and the game stalls when it needs them back.

**How to fix it:**

1. Close browsers and other large programs.
2. Restart the game if its memory use keeps growing.
3. If this happens with little else open, the PC needs more memory.

### The game crashed

**Why:** The game ran into an error it could not handle, and Windows closed it.

**How to fix it:**

1. Let the launcher verify or repair the game's files.
2. Install the newest graphics driver.
3. Remove mods and overlays, then add them back one at a time.
4. Undo overclocks and undervolts, including those of the graphics card.

### A session was cut short

**Why:** The PC or NotchHUD stopped while the game was still running, so the session never ended properly.

**How to fix it:**

1. If the PC restarted by itself, look at the Windows errors listed here.
2. The session is saved up to about a minute before it stopped.

## Before a game

### The screen runs below its highest refresh rate

**Why:** Windows is set to a lower refresh rate than the screen can show at this resolution. This often happens after a driver update, or with a cable that cannot carry more.

**How to fix it:**

1. Open Settings, System, Display, Advanced display and choose the highest refresh rate.
2. If it is not offered, use DisplayPort or a newer HDMI cable.
3. If you chose the lower rate on purpose, nothing is wrong.

### Little memory is free

**Why:** Other programs already use most of the memory, so the game may not get what it needs.

**How to fix it:**

1. Close browsers and other large programs before you play.
2. Restart the PC if memory stays full with nothing open.

### Other programs hold video memory

**Why:** Browsers, launchers, wallpapers and video programs keep pictures in video memory. The game gets what is left.

**How to fix it:**

1. Close browsers, animated wallpapers and other games.
2. Turn off hardware acceleration in programs that have to stay open.

### Some of the game's settings are higher than the PC can keep up with

**Why:** Earlier sessions of this game stayed under the frame rate you aim for, and its settings file shows which settings cost the most.

**How to fix it:**

1. Open Games and settings in the tray menu: it lists what to change and why.
2. Change them in the game's own menu. The next session measures what it did.
3. If it looks worse than you like, choose Looks as the goal for this game there.

### A large program is open in the background

**Why:** One program holds two gigabytes of memory or more while you play.

**How to fix it:**

1. Close it, unless you need it during the game.

### The processor is hot before the game starts

**Why:** It is already close to its limit without the load of a game. Either something is working hard in the background, or heat is not getting away.

**How to fix it:**

1. Open What is happening now to see which program is busy.
2. Check that the cooler's fan and pump are running.
3. Clean out dust and give the case some air.

### This game runs differently than before

**Why:** Its frame rate or temperatures have moved away from earlier sessions and stayed there.

**How to fix it:**

1. Open What it has learned to see since when.
2. Compare that date with game updates, driver updates and changes to the PC.
3. If only the temperature went up, clean out dust.

### A program that slows this game down is open

**Why:** Earlier sessions ran worse whenever this program was busy.

**How to fix it:**

1. Close it before you play and compare.

## Heat and hardware

### The processor is hot

**Why:** It is within a few degrees of its own limit. At the limit it slows itself down, which costs FPS. Dust, a cooler that is not seated well, dried-out paste or a hot room are the usual reasons.

**How to fix it:**

1. Clean the cooler and the case filters.
2. Check that the fans and the pump are running.
3. Renew the thermal paste if it is several years old.
4. On a laptop, raise the back and clear its vents.
5. Some processors are built to run close to their limit under full load. If the clock speed does not drop, no harm is done.

### The processor keeps heating up

**Why:** Its temperature has been climbing steadily and will reach the hot mark if it goes on like this.

**How to fix it:**

1. Check that the cooler's fan speeds up under load.
2. Give the case some air: open the front, clean the filters.
3. Cap the FPS: fewer frames make less heat.

### The processor slows itself down from heat

**Why:** It reached its temperature limit and lowers its speed to protect itself. FPS drops with it.

**How to fix it:**

1. Clean the cooler and check that it is seated firmly.
2. Make sure the fan and the pump are running.
3. Renew the thermal paste.
4. Undo processor overclocks.

### The processor slows down without heat

**Why:** It is busy but runs below its normal speed although it is cool. A power limit in the BIOS, a power-saving mode or running on battery does that.

**How to fix it:**

1. On a laptop, plug in the maker's own charger and choose the performance mode.
2. Set the Windows power mode to Best performance.
3. Look at the power limits in the BIOS.

### The graphics card is hot

**Why:** It is close to the temperature at which it slows down. Dust, slow fans or little air in the case are the usual reasons.

**How to fix it:**

1. Clean the graphics card's fans and the case filters.
2. Raise the fan curve in the graphics card's software.
3. Cap the FPS: a card at 100% makes the most heat.

### The graphics card slows itself down from heat

**Why:** It reached its temperature limit and lowers its speed to protect itself. FPS drops with it.

**How to fix it:**

1. Check that all of the card's fans are turning.
2. Clean out dust and give the case more air.
3. Raise the fan curve, or cap the FPS.
4. Undo graphics card overclocks.

### The graphics card is at its power limit

**Why:** It would run faster but may not use more power. For many cards this is normal in heavy games and nothing is broken.

**How to fix it:**

1. Nothing needs fixing if the FPS is fine.
2. Raise the power limit in the graphics card's software if it allows that.
3. Check that its power cables are firmly plugged in, one cable per socket.
4. On a laptop, plug in the charger and choose the performance mode.

### Processor temperature

**Why:** The reading is high or close to the limit.

**How to fix it:**

1. Clean the cooler and the case filters.
2. Check that the fans and the pump are running.

### Processor speed is held back

**Why:** A power limit keeps the processor below its normal speed.

**How to fix it:**

1. Choose the performance mode on a laptop.
2. Look at the power limits in the BIOS.

### Graphics card temperature

**Why:** The reading is high or close to the limit.

**How to fix it:**

1. Clean the card's fans and the case filters.
2. Raise the fan curve in the graphics card's software.

### Graphics card speed is held back

**Why:** A power or driver limit keeps the card below the speed it reached before.

**How to fix it:**

1. This is normal for many cards under full load.
2. Look at the power limit in the graphics card's software.

### The graphics card's fan is not turning

**Why:** The card is hot, and its fan reports almost no speed. The fan is stuck, unplugged or worn out, or a fan program set it to zero.

**How to fix it:**

1. Close the game and let the card cool down.
2. Close fan-control software and see whether the fan starts.
3. Look whether a cable touches the blades.
4. If it never turns, have the fan replaced.

### A fan stopped

**Why:** A fan that was turning before now reports almost no speed while the PC is warm. Some fans stop on purpose when it is cool, but not at this temperature.

**How to fix it:**

1. Look at the fan: a cable may be touching the blades.
2. Check its plug on the motherboard.
3. Check the fan curve in the BIOS or in the fan-control program.
4. Replace the fan if it does not turn.

### A drive is hot

**Why:** Drives slow down when they get hot, and heat shortens their life. NVMe drives under a graphics card get hot most easily.

**How to fix it:**

1. Put a heatsink on the NVMe drive; many motherboards come with one.
2. Give the case more air.
3. Pause large downloads or copies while you play.

### A drive is wearing out

**Why:** SSDs can only be written a limited number of times, and this one has used most of it. It may still work for a long time, or fail without warning.

**How to fix it:**

1. Back up what matters on it now.
2. Plan a replacement.
3. Move downloads and recordings to another drive.

### A drive is running out of spare blocks

**Why:** The drive replaces worn-out blocks with spare ones, and few are left. After that, data gets lost.

**How to fix it:**

1. Back it up today.
2. Replace the drive.

### The battery is worn

**Why:** Batteries lose capacity with age, heat and use. This one holds clearly less than when it was new.

**How to fix it:**

1. Use the maker's battery limit (usually 80%) when the laptop is plugged in most of the time.
2. Replace the battery if it no longer lasts long enough.

### No processor temperature

**Why:** Reading it needs the PawnIO driver. It is missing, or it is blocked from loading.

**How to fix it:**

1. Install PawnIO from pawnio.eu, or run: winget install namazso.PawnIO
2. Restart the PC, then NotchHUD.
3. If it is installed already, a virus scanner or an anti-cheat may be blocking it. NotchHUD works without it, but cannot warn you about processor heat.

[Open pawnio.eu](https://pawnio.eu)

### No graphics card readings

**Why:** Windows or the graphics driver gives no temperature or load for the card. This happens without the maker's driver, during a driver update, and on laptops that switch the card off to save power.

**How to fix it:**

1. Install the graphics driver from NVIDIA, AMD or Intel instead of the one Windows installs.
2. After a driver update, restart the PC.
3. On a laptop, the readings come back when a game starts the card.

## Network

### Wi-Fi or router trouble

**Why:** Your own router answers slowly or not at all, so the problem is between this PC and the router. A weak Wi-Fi signal, a crowded channel, a bad cable or a busy router does that.

**How to fix it:**

1. Use a network cable if you can.
2. On Wi-Fi, use the 5 or 6 GHz band and move closer to the router.
3. Pause downloads on this and other devices.
4. Restart the router.

### Internet lag

**Why:** The router answers quickly, but the internet beyond it is slow or loses data. Either your line is busy, or the provider has a problem.

**How to fix it:**

1. Pause downloads, uploads and streams on every device.
2. Turn off a VPN if you use one.
3. Restart the modem or router.
4. If it goes on for hours, tell your provider that the router is fine but the line loses packets.

### The internet connection is gone

**Why:** Nothing outside your home answers any more.

**How to fix it:**

1. Look at the router: a red or missing internet light means the line is down.
2. Restart the modem and router and wait a few minutes.
3. Check that Wi-Fi is on and the cable is plugged in.
4. If other devices are offline too, ask the provider.

### Ping cannot be measured here

**Why:** The internet works, but pings get no answer. A firewall, a VPN or the network you are in blocks them. Games are not affected.

**How to fix it:**

1. Nothing is broken: NotchHUD just cannot show the ping or warn about lag.
2. Allow ICMP in the firewall if you want the ping back.

## Windows errors

### Hardware error (WHEA)

**Why:** The processor, the memory or something on the PCIe bus reported a fault to Windows. Overclocks, XMP or EXPO memory profiles and badly seated cards cause most of them.

**How to fix it:**

1. Undo processor and memory overclocks, including XMP or EXPO, and see if it stops.
2. Update the BIOS and the chipset driver.
3. Reseat the graphics card and NVMe drives.
4. If it still comes back at standard settings, a part is failing.

### Hardware error that was corrected

**Why:** The hardware made a mistake, noticed it and repaired it. Nothing was lost. One now and then is harmless; many in a row point to an unstable overclock or a bad connection.

**How to fix it:**

1. Ignore a single one.
2. If they keep coming, undo overclocks and memory profiles.
3. If the message names PCIe, reseat the card or drive, or set its PCIe version one step lower in the BIOS.

### Unexpected shutdown

**Why:** Windows was not shut down properly. The power failed, the PC reset itself, or someone held the power button.

**How to fix it:**

1. If you held the button because it hung, look for driver errors listed here.
2. If it happens under load, check the power supply and its cables, and undo overclocks and undervolts.
3. Check temperatures: some PCs switch off when they overheat.
4. Try another wall socket or power strip.

### Blue screen

**Why:** Windows met an error it could not survive and restarted to protect your data. Drivers, unstable overclocks and faulty memory cause most of them.

**How to fix it:**

1. Update the graphics, chipset and network drivers.
2. Undo overclocks, undervolts and memory profiles.
3. Test the memory with Windows Memory Diagnostic.

[What the code means (Microsoft)](https://learn.microsoft.com/en-us/windows-hardware/drivers/debugger/bug-check-code-reference2)

### The graphics driver crashed

**Why:** The graphics card stopped answering, and Windows restarted its driver. The screen goes black for a moment, and games often close. An unstable overclock, a driver bug, heat or weak power are the usual reasons.

**How to fix it:**

1. Undo overclocks and undervolts of the graphics card.
2. Install the newest driver with the clean installation option; if this began with a new driver, go back to the one before.
3. Check the card's temperature and its power cables.
4. If it happens in one game only, lower its settings and turn ray tracing off.

### Graphics driver error

**Why:** The graphics driver wrote a problem to the Windows log. It carried on by itself.

**How to fix it:**

1. Ignore a single one.
2. If they come with stutter or black screens, reinstall the graphics driver.

### A driver did not answer in time

**Why:** Windows noticed that a driver or device was slow to answer and saved a report. The PC carried on.

**How to fix it:**

1. Ignore a single one if you noticed nothing.
2. If it happens often, update the graphics, chipset and storage drivers.

[What the code means (Microsoft)](https://learn.microsoft.com/en-us/windows-hardware/drivers/debugger/kernel-live-dump-code-reference)

### Disk error

**Why:** A drive could not read or write something. The drive is failing, its cable is loose, or, for a USB drive, it was pulled out.

**How to fix it:**

1. Back up that drive now.
2. Look at its health under Hardware health or with the maker's tool.
3. Swap or reseat its cable.
4. Replace the drive if the errors go on.

### A drive was slow or failed for a moment

**Why:** Windows had trouble moving memory to or from a drive. USB drives that were unplugged cause this too.

**How to fix it:**

1. Ignore it if you just unplugged a USB drive.
2. Otherwise back up, and check the drive's health and cable.

### The file system is damaged

**Why:** Files on a drive no longer match its table of contents. A power cut, a crash or a failing drive does that.

**How to fix it:**

1. Back up what matters.
2. Open a terminal as administrator and run: chkdsk C: /scan (with the letter of the drive).
3. If it comes back, check the drive's health.

### A drive had to be reset

**Why:** The drive stopped answering for a moment, and Windows restarted it. Everything waits meanwhile, which feels like a freeze.

**How to fix it:**

1. Update the drive's firmware and the chipset driver.
2. Reseat the drive or its cable.
3. Back up if it keeps happening.

### The BIOS limits the processor's speed

**Why:** The PC's firmware holds the processor below full speed, because of heat, power or a weak charger. On laptops a short limit is normal.

**How to fix it:**

1. Plug in the maker's own charger.
2. Choose the performance mode.
3. Clean the cooler.
4. Update the BIOS.

### Windows found malware

**Why:** Microsoft Defender found a file or program it considers harmful.

**How to fix it:**

1. Open Windows Security, Protection history, and see what was done.
2. Let it remove or quarantine the file.
3. Run a full scan.
4. Game cheats, trainers and mods are often flagged. Allow one only if you trust where it came from.

### A program crashed

**Why:** A program ran into an error it could not handle, and Windows closed it.

**How to fix it:**

1. Start it again. If it happens once, ignore it.
2. Update or reinstall it if it keeps crashing.

### A program stopped responding

**Why:** The program did not react to Windows for several seconds, so it was closed. It was busy, or waiting for a disk, the network or the graphics driver.

**How to fix it:**

1. Start it again. If it happens once, ignore it.
2. For a game, verify its files and check for full memory.
3. If several programs do this, check the drives' health.

## NotchHUD itself

### FPS cannot be measured

**Why:** NotchHUD reads frame times from Windows event tracing, and that could not be started or was stopped.

**How to fix it:**

1. Start NotchHUD as administrator.
2. Close other FPS and tracing tools (PresentMon, CapFrameX, Windows Performance Recorder).
3. Restart the PC: a trace left behind by a crashed program goes away then.

### NotchHUD is in low memory mode

**Why:** The PC has little free memory left, so NotchHUD made itself smaller: moving themes and music effects rest, and it reads and draws less often. FPS, frame times and stutters are measured the same.

**How to fix it:**

1. Close browsers and other large programs. The mode ends by itself after a minute with enough free memory.
2. Settings, Performance, Low memory mode switches it off or keeps it on.
3. If the PC is often short of memory, more memory helps games more than any setting.

### No FPS for this game

**Why:** The game fills the screen, but Windows reports no frames from it. Some anti-cheat systems hide them, and a few games draw through another program.

**How to fix it:**

1. Wait until the game is past its launcher and loading screens.
2. Run NotchHUD as administrator.
3. If a game with anti-cheat still shows nothing, its FPS cannot be read from outside. Use the game's own FPS display.

### The notch may be hidden by this game

**Why:** The game runs in exclusive fullscreen, where Windows can keep other windows from showing on top. Statistics are still recorded.

**How to fix it:**

1. Choose borderless or windowed fullscreen in the game's video settings.
2. If you can see the notch, nothing is wrong.

### The sensors do not answer

**Why:** Reading the hardware failed several times in a row or never came back. A driver being updated, another monitoring tool or a drive that hangs can block it.

**How to fix it:**

1. Wait a minute: NotchHUD keeps trying.
2. Close other monitoring programs (HWiNFO, AIDA64, MSI Afterburner).
3. Restart NotchHUD, then the PC.

### Settings or history could not be saved

**Why:** Windows did not let NotchHUD write its files.

**How to fix it:**

1. Free some space on the Windows drive.
2. Allow NotchHUD in your virus scanner and under Controlled folder access.
3. NotchHUD tries again by itself; what is on screen is not lost until you close it.

### A saved file was damaged

**Why:** One of NotchHUD's files could not be read as it should be. A crash, a power cut or a disk error during a save does that.

**How to fix it:**

1. Nothing to do if the backup was used: at most the last change is missing.
2. The damaged file is kept next to it, ending in .damaged.
3. If this happens again, check the drive's health.

### The update did not work

**Why:** The new version could not be downloaded or put in place. The version you have keeps working.

**How to fix it:**

1. Try again from the tray menu.
2. Or download the installer from GitHub and run it; settings and history are kept.

[Open the download page](https://github.com/cagatay-softgineer/NotchHUD/releases/latest)

### A shortcut does nothing

**Why:** Another program registered the same keys first, and Windows gives them to one program only.

**How to fix it:**

1. Open Settings, Hotkeys and choose other keys.
2. Or close the other program, or change its shortcut. Graphics card software, recorders and chat programs often use such keys.

### NotchHUD does not start with Windows as it should

**Why:** It starts through a scheduled task, and that task is missing, points to a place where NotchHUD no longer is, or could not be changed.

**How to fix it:**

1. Open Settings, Updates and startup and turn Start with Windows off and on again.
2. Do that again after you move the portable version to another folder.

### Alerts are not read out loud

**Why:** Windows has no working voice, or no sound output.

**How to fix it:**

1. Add a voice under Settings, Time and language, Speech.
2. Check that a speaker or headset is connected.
3. Restart NotchHUD afterwards.

### Windows errors cannot be watched

**Why:** NotchHUD could not read one of the Windows event logs. The log is switched off, damaged or needs administrator rights.

**How to fix it:**

1. Start NotchHUD as administrator.
2. Open Services and check that Windows Event Log is running.
3. If only the Defender log is missing, another virus scanner is in use, and nothing is wrong.

### The chosen screen is not connected

**Why:** NotchHUD is set to a screen that Windows does not list at the moment, so it shows on the primary one.

**How to fix it:**

1. Turn the screen on or plug it in: the notch goes back to it.
2. Or choose another screen in Settings, Appearance.

### The Cockpit has no screen

**Why:** The Cockpit fills a second screen, and Windows lists only one at the moment.

**How to fix it:**

1. Turn the second screen on or plug it in: the Cockpit opens there by itself.
2. In Windows, press Win+P and choose Extend. Duplicate counts as one screen.
3. Or choose the screen in Settings, Cockpit. The main screen works too, behind your game.
4. Turn the Cockpit off in the tray menu if you do not use it.

### The phone view does not work

**Why:** NotchHUD serves the page for phones on a port of this PC, and that port could not be opened. Most often another program already uses it.

**How to fix it:**

1. Choose another port in Settings, Phone, such as 8788, and scan the new code.
2. On the phone, use the same network as the PC, not mobile data or a guest Wi-Fi.
3. In Windows, set the network to Private: Settings, Network and internet, your network.

### The auto-optimizer could not do its work

**Why:** Windows or an anti-cheat did not allow the priority of a program to be changed. The game runs as it would without the optimizer.

**How to fix it:**

1. Nothing needs fixing.
2. Turn the optimizer off in Settings, Behaviour if you do not want it.

### NotchHUD crashed or met an error

**Why:** That is a mistake in NotchHUD, not in your PC.

**How to fix it:**

1. Update NotchHUD if a newer version is available.
2. Report it on GitHub with the file log.old.txt from the data folder (Settings, Privacy and data). Read it first: it names the programs and games that ran.

[Report it on GitHub](https://github.com/cagatay-softgineer/NotchHUD/issues)
