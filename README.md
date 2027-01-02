<img src="assets/NotchHUD-256.png" width="96" height="96" alt="NotchHUD icon">

# NotchHUD

A notch-style overlay at the top of the screen that shows what your gaming PC is doing right now. It tells you how smooth the game really is, what is holding it back, whether the hardware is healthy, and when Windows logs something you should know about.

![Wide detail bar](docs/wide-bar.png)

It works with any game and doesn't inject anything into game processes. Frame timing comes from Windows' own presentation events (ETW), and sensor readings come from [LibreHardwareMonitor](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor).

---

## Contents

The **[wiki](https://github.com/cagatay-softgineer/NotchHUD/wiki)** explains every feature, every setting and common use cases page by page.

- [Views](#views)
- [Features](#features)
- [Alerts](#alerts)
- [Hotkeys and tray menu](#hotkeys-and-tray-menu)
- [Settings](#settings)
- [Scripting](#scripting)
- [Updates](#updates)
- [Install](#install)
- [Build from source](#build-from-source)
- [Data and privacy](#data-and-privacy)
- [Troubleshooting](#troubleshooting)

---

## Views

| View | When | What it shows |
|---|---|---|
| **Idle notch** | No game in front | Clock, CPU and GPU temperature, a throttling chip, the Spotify track |
| **Game notch** | A game is in front | FPS, average, 1% and 0.1% lows, frame-time graph, smoothness ring, CPU and GPU temperatures, ping, and what is limiting the game (GPU-bound, CPU-bound, cutscene, loading, menu) |
| **Wide detail bar** | Ctrl+Alt+F8 | Everything at once. Game stats are on the left and the clock or alerts in the middle. The right side has load bars for CPU, GPU, VRAM and RAM, plus temperatures, clocks, power and ping. It is only as wide as its content |
| **Cockpit** | Ctrl+Alt+F6 | Fills a second monitor with everything at once (see [below](#cockpit-the-second-monitor)) |
| **Details panel** | Ctrl+Alt+F11 | Large frame-time graph, smoothness dial, radar of six vital signs, load bars, session timeline, per-thread CPU load, and insights in plain language |
| **Pre-flight** | A game starts | Quick checklist: power plan, refresh rate, background programs using a lot of CPU, free memory, and your usual FPS in this game |
| **Session card** | A game closes | Duration, average, lows and a comparison with last time |

## Features

### Cockpit: the second monitor
![The Cockpit in six themes](docs/cockpit.jpg)

Press **Ctrl+Alt+F6**, or pick *Cockpit on the second screen* in the tray menu. It stays on after a restart until you turn it off.

- **While you play:** FPS and lows, the last 600 frames, the session as a graph with your usual range, processor with every thread, graphics card, memory, network, drives and fans, busiest programs, what stands out, what happened and when, and your game's settings with what to change.
- **On the desktop:** a large clock, load and temperatures of the last five minutes, your games with one line of advice each, and your last sessions.
- **Every theme has its own design**, not only its own colours: instrument dials for Synthwave, Inferno and Amber, rings for Aurora, Nebula, Holo and Ice, a terminal for Matrix and Phosphor, a head-up display for Cyberpunk, Tactical and Stealth, large type for Luxe, Daylight, Nord and White, and glass cards for the rest. The Cockpit can wear another theme than the notch.
- **It moves with the music.** While music or a video plays, soft light drifts behind the cards and breathes with the bass, the edges of the cards glow, a light runs around each card once a bar, thin rings spread from the music card and sparks rise through the gaps on every beat, and the sound shows as a glowing wave along the bottom. It finds the tempo and keeps the effects on it, so they stay even where the kick is quiet. The cards and their numbers stay as they are. *Lively*, *Soft* or *Off* in *Settings → Cockpit*.
- **In time on Bluetooth.** Bluetooth headphones and speakers play the sound later than Windows sends it, so the effects can wait: a delay for each output, kept for each one and used as soon as you switch (a new Bluetooth device starts at 200 ms). *Measure with the microphone* plays eight clicks and measures when a microphone hears them.
- **It never takes the keyboard from the game**, not even when you click it. A click on a card opens its window on that screen.
- **It is light:** only the parts that changed are drawn again, and nothing moves for show while a game runs.
- It fits wide, upright and small screens. When the screen goes away, the Cockpit closes, and opens again once it is back.
- **Arrange it your way:** press the four tiles at its top right. Drag cards to move or swap them, drag an edge to resize, hide what you do not need, for everything or only for one game.
- Where the Cockpit covers the notch's screen, the notch steps aside and alerts appear along the top of the Cockpit. When another window or a game lies over it, the notch comes back.

### Knows your games and their settings
- **Finds your games** from Steam, Epic, Riot, CurseForge, Modrinth, Prism and the Minecraft launcher, plus everything you played before.
- **Reads how a game is set** and says what suits your PC better, with the reason for each setting. *Games and settings* in the tray menu shows it for every game, the Cockpit for the running one. [Which games](docs/SUPPORTED-GAMES.md).
- **Measured, not guessed:** before the first session it is an estimate from the publisher's requirements. After five minutes of play it goes by your own FPS and by what held it back.
- **You choose the goal:** Looks (60 FPS), Balanced (90 FPS), FPS (your screen's refresh rate), or Automatic, which picks by the kind of game. Every game can have its own.
- **Notices when you change a setting** and shows what it did to your FPS.
- **Apply** writes what you ticked into the game's own settings file, and **Undo** puts it back. A copy of the file is kept, only the values themselves change, and the result is read again before it counts. Games with anti-cheat, running games and write-protected files are never touched.
- **[Supported games and apps](docs/SUPPORTED-APPS-AND-GAMES.md)**: one table of every game and app NotchHUD knows, what it does for each, and a support rate. The same table is on [the website](https://notchhud.dreamywizards.com/supported).

### Knows your apps
- **Recognises 41 apps** that work the graphics card or the processor hard: Blender, Maya, Cinema 4D, Unreal Editor, Unity, Godot, DaVinci Resolve, Premiere Pro, After Effects, OBS Studio, HandBrake, Photoshop, Lightroom, Krita, AutoCAD, Fusion, LM Studio, browsers, video players, Discord, Zoom and more. They are measured as soon as they are in front, without *Always on*.
- **Shows what matters for the kind of app:** how much of the graphics card, its video encoder and decoder, the processor and the video memory the app itself takes, all its processes together, and its FPS while it draws.
- **Checks what it measured:** the processor doing work the graphics card could do (Blender rendering on the CPU), video encoded on the processor, video played without the graphics card, full video memory or memory, throttling. It reads which encoder OBS Studio's profile uses, and says when it is x264 on the processor.
- **Says where to change it** in the app itself, such as the menu to turn on GPU rendering in Blender or NVENC in OBS. *Games and settings* lists your apps under their own heading, with what they took and what was found. A finding also shows on the notch while it lasts, and once more when the app closes.
- Apps are not games: no FPS alerts, game cards, optimizer or pre-flight check, and their time is kept apart in `apps.json`, never in History or in shared results. Turn them off, or only browsers, video players and calls, in *Settings → Behaviour*.

### Stutter replay
![Stutter replay](docs/replay.png)

Every session is recorded second by second: frame times, processor, graphics card, memory, drives, drivers and what each program did. **Stutter replay** in the tray menu, or the button in a session report, plays it back.
- **Pick a stutter** and see half a minute around it, with what was different from the calm seconds: a program that got busy or just started, another program using the disk, the game loading or having a burst of work, shaders being compiled, a driver holding a processor core, full memory.
- **Direct3D 12 games:** how long the game compiled shaders, as Windows reports it. Games with Direct3D 11, Vulkan or OpenGL do not tell.
- **Minecraft and other Java games:** how long Java stopped the game to tidy up its memory, read from the counters every Java keeps.
- **All reasons at a glance:** a bar shows how many stutters came with each reason, and a click on one lists only those.
- **The whole session in a sentence:** what the stutters came together with, compared with how often it happens anyway. When nothing stands out, it says so instead of guessing.
- When drivers keep taking a core, a short trace finds out which one.
- The last 20 recordings are kept, only on your PC. Turn it off in *Settings → Behaviour*.

### The Cockpit on your phone
![The phone view in three themes](docs/phone.jpg)

Switch on **Settings → Phone** and point the phone's camera at the code. The Cockpit opens in the browser of any phone, tablet or laptop on your home network, in the look of your theme. No app, no account.
- It shows readings and can play, pause and skip music. It cannot change anything else.
- With lyrics switched on, the song's lyrics move under it karaoke style, with the same word animation as the Cockpit (Inflate or Grow). The phone moves them itself at its own screen's rate; the PC sends them once a song.
- Turn the phone sideways and the windows sit side by side on one screen. The layout button at the top right picks the grid (two to six windows), which window goes where, and whether to use it when the phone is turned, always or never. Each phone keeps its own layout.
- The address holds a secret key, only devices in your own network are answered, and *New address* shuts out everyone who had the old one. The connection is not encrypted, as is usual inside a home network.

### Music, voice chat and streams
Three more cards for the Cockpit and the phone, set up under **Settings → Connections**:
- **Music and video** from any player Windows knows: Spotify, Spotifast, browsers, video players. With the cover at the top left and buttons.
- **Lyrics** (switch on in Settings, Connections): the line before, the one sung now and the next, in time with the song. They take the main card in big letters, karaoke style, in place of the clock, and in a game or an app that draws in place of the big frame rate, which then shows small at the upper right with the time a frame takes (average and lows stay below): the word sung now lights up in the theme's colour and either **inflates**, its letters swelling one after another and the words beside it stepping aside, or **grows** in with a line filling under it (*Settings → Connections → The word sung now*), the words sung stay bright and the ones to come are dim (when a song times only its lines, the words are guessed to go by evenly). The clock or the big frame rate comes back when the music pauses, and during a benchmark, when the lyrics show on the music card instead. A new line slides in, a line too long for the card scrolls along while it is sung, and where every word is timed the words light up one by one. With motion switched off nothing slides, and a long line shows in two halves. They come from [LRCLIB](https://lrclib.net), a free and open lyrics database; only songs with timed lyrics show them.
- **TeamSpeak 5 and 6:** who is in your channel and who speaks. Switch on *Remote Apps* in TeamSpeak and allow NotchHUD once.
- **Discord:** the same, through an application of your own, because Discord tells this to nobody else. The page explains the four steps.
- **OBS Studio:** live or recording, for how long, bitrate and lost frames. **Twitch:** the chat of a channel, read without an account.

### Automatic game mode
Under **Settings → Game mode**, for every game or one by one: the power plan, the refresh rate of the game's screen, the sound output and the Cockpit's theme. Everything is put back when the game closes, also after a crash. What you change by hand in the meantime stays.

### Did an update make it slower?
Updates of graphics drivers, games (by Steam's own build number), Minecraft mods and Windows are noted by themselves under **Did it help?**, with what they did to your FPS. When a game clearly runs worse since one, a pop-up says which.

### What would an upgrade bring?
Goes through your sessions and says which part holds you back in the games that miss their goal: graphics card, processor, video memory, memory or drive. For the graphics card it lists newer ones with how many of your games would reach their goal. It is an estimate from a rough table of how strong cards are, and there are no prices.

### Weekly report
Hours for each day, the games you played most with their FPS, the smoothest and the roughest session, temperatures and stutters against the week before. As a picture in any of the 21 themes, to save or copy. It names games and numbers, nothing about you.

### Benchmark, and other PCs
**Benchmark: this PC and others** does the same work on every PC in about 20 seconds: one core, all cores, memory, graphics card (Direct3D 11) and drive. It measures the parts, not a game, and is made for comparing PCs, or one PC before and after a change. 1000 points in every part is the PC NotchHUD was written on.
- **Compare with friends, no server needed:** *Copy my result* makes a short code to paste into a chat, *Add a friend's result* puts theirs next to yours. It holds the parts and the scores. Anyone can make up a code, so it is for friends, not for records.
- **Sharing with everyone is up to you:** results are sent only when you press *Share my results*, and *What is sent?* shows every letter of it first. No name, no address, no times; *Delete what I sent* removes it.
- **A public list, if you agree:** with the tick at *Show this PC in the public list*, the website shows your PC's parts, memory size and scores in its list of all PCs. Without it, your PC only counts in groups. Results sent by versions before 3.0.2 are not listed, for they did not ask.
- Then you see where your PC lies among others with the same graphics card, and what FPS they get in your games. Those groups always have at least three PCs.
- **In the browser, too:** [notchhud.dreamywizards.com](https://notchhud.dreamywizards.com) has a home page with the downloads, every feature and the privacy details, compares up to eight PCs side by side (copied results or listed ones) and lists all PCs whose owners agreed, graphics cards, processors, games and supported apps. No account, no cookies, and a pasted result stays in your browser.
- The server runs at `https://notchhud.dreamywizards.com` and its code is in [server/](server/README.md). It writes no internet address to its database or a log. Requests reach it through Cloudflare, which sees your address, as it does for every website behind it.

### Help improve NotchHUD, if you like
NotchHUD asks once, in a quiet moment, whether it may send measurements to its developer. **Nothing is sent before you say yes**, and closing the question means no.
- **Sent, once a day at most:** your parts with their temperature limits and the sensors that give nothing, memory, graphics driver, versions of Windows and NotchHUD, benchmark scores, how often forecasts came true, and for games in NotchHUD's list a summary: sessions, hours, FPS, stutters and what they went together with, load, temperatures, clock, video memory, throttling, shortage of memory, resolution, how high the settings are and what the limit was. A new report replaces the last one.
- **Only with a second tick,** *Also name games and apps NotchHUD doesn't know yet* (off unless you tick it): for games installed through Steam or Epic, their store name (and Steam number), and for apps signed by a publisher Windows trusts, the product and publisher name, each with its exe name, sessions, hours, average FPS, 1% low and what the limit was. So that support for them can be added. A program with neither, such as one you made yourself, is never named.
- **Never sent:** your name, files, other programs, or when you played.
- **What it is for:** parts and limits the lists lack, sensors that do not work on some hardware, better advice on settings, and fewer false warnings. It is not shown on the website.
- *Settings → Privacy and data* has the switch, *What is sent?* with every letter of it, and *Delete what was sent*. Reports are kept under a random number of their own, apart from results you shared, and are deleted two years after the last one.

### Languages
English, Turkish, German and Spanish, for the whole app including spoken alerts (when Windows has a voice for the language). It follows the language of Windows; choose another under *Settings → Appearance*. A language is one file in [lang/](lang): `dotnet run --project tools/texts` lists what a file lacks.

### FPS and frame pacing
- Live FPS with average, **1% low** and **0.1% low** over a rolling window.
- Frame-time graph: each spike is a stutter you felt.
- **Smoothness score** (0–100): half how even the frame pacing is, half how far the 1% low really drops, minus up to 30 points for stutters. The average FPS alone does not raise it.
- **Bottleneck verdict**: GPU-bound, CPU-bound or capped. It is worked out from GPU load, per-thread CPU load and frame times.
- **Periodic stutter detection** finds hitches that repeat on a timer, a sign of background polling, and reports the interval.
- **V-Sync halving detection** warns when FPS is locked at exactly half the refresh rate.
- **Benchmark mode** (Ctrl+Alt+F10) records clean, repeatable runs and saves them to history.

### Always-on mode and Minecraft
- **Always on** (tray menu or Settings) measures FPS for any app that is drawing frames, not only games. Apps that are not games stay out of History and never trigger the optimizer or pre-flight check, and tracking stops as soon as you leave them.
- **Minecraft Java** is recognised from any launcher (official, Modrinth, CurseForge, Prism, MultiMC, ATLauncher, GDLauncher, TLauncher, Lunar, Feather), including OpenGL and Vulkan (VulkanMod) renderers. It is named from its window (for example *Minecraft 1.21.4*), shows the game's own icon, and keeps its own history instead of being lumped in with other Java programs. **Minecraft Bedrock** is recognised too.
- **Visible over Minecraft fullscreen.** Minecraft's Fullscreen (and other OpenGL or Vulkan games) gets true exclusive fullscreen from the graphics driver, which hides every overlay. NotchHUD makes such a window one pixel taller (the extra row is off-screen), so the game is drawn through the desktop and the notch stays on top. DirectX games are never changed. It can be turned off in Settings.

### Scene detection
Cutscenes, loading screens and menus are not counted as FPS drops:

| Scene | How it is recognised |
|---|---|
| **Cutscene** | FPS locks to a common cap (24, 25, 30, 48, 50 or 60) with very even pacing, well below gameplay FPS, while the GPU is not maxed out |
| **Loading** | FPS collapses with many long frames, or the game stops presenting frames for several seconds |
| **Menu** | FPS shoots far above gameplay FPS with low GPU load |
| **Freeze** | A short full stop followed straight away by normal gameplay |

Time spent in each scene is listed separately in the session report.

### Knows your hardware
- Recognises the processor and graphics card, from Ryzen 1000 and Core 6th gen to Ryzen 9000, Ryzen AI, Core Ultra, GeForce RTX 50, Radeon RX 9000 and Arc B, and shows generation, year and temperature limit in *Hardware health* and the sanity check.
- **[Supported hardware](docs/SUPPORTED-HARDWARE.md)**: every processor and graphics card from 2016 to 2026 it knows, what it can read on each, and what does not work yet.
- **[Supported laptops, PCs and motherboards](docs/SUPPORTED-COMPUTERS.md)**: over 10,000 models by brand, each with a support rate and a link to its drivers. Searchable on [the website](https://notchhud.dreamywizards.com/computers).
- **Heat warnings use the real limit of your part**: a Ryzen 7 7800X3D (89°) is called hot earlier than a Ryzen 7 9800X3D (95°). The limit comes from the processor or graphics driver when it reports one, then from the list in `hardware.json`, then from a safe default.
- **New parts without a new version**: `hardware.json` and `computers.json` are refreshed from this repository once a day (off together with the update check).
- **Notices an upgrade**: after a new processor or graphics card, "your usual FPS" starts afresh, and the History chart marks the change.

### Learns from your sessions
After every session NotchHUD goes through your history again and uses what it finds in the next one:
- **Your normal FPS range for each game**, and for each Minecraft modpack. Recent and long sessions count most. You are warned when a session falls below that range, not at a fixed percentage. NotchHUD checks its own earlier predictions and widens or narrows the range so that about four in five sessions fit.
- **Which forecasts to believe.** Most games fill video memory quickly and stop short of the top, so *filling up* looks at whether the climb slows down and at how far earlier sessions got. *CPU heating up* and *Video memory filling up* are scored: did it happen? A forecast that has mostly been wrong in a game stops popping up there. It stays on the timeline, is still scored, and returns once it is right again. Alerts about something already happening, such as heat, full memory or a freeze, are never muted.
- **How much stutter is normal** in a game, so only more than that raises an alert. A graphics card that runs into its power limit in most sessions is treated the same way.
- **Lasting changes**: FPS, 1% low or peak temperatures that moved for good, since when, and whether the graphics driver, the game or Windows changed at the same time.
- **Background programs that go with slower sessions**, and games whose FPS sags after a few hours. These need sessions recorded with version 1.8 or newer, so they take a while to appear.
- **What holds this PC back**: how much of your playing time the graphics card, the processor or a frame cap sets the frame rate, and which games fill up video memory.
- **A frame cap that fits the game**: the frame rate it holds 95% of the time, when its pacing is uneven enough to be worth one. And games where graphics settings can go up without costing FPS.

A change or a program is only named when shuffling your sessions shows chance would rarely produce it. **What it has learned** in the tray menu lists everything with what it is based on. It all comes from the history on your PC: delete a session there and what it taught goes too. Turn it off under **Settings → Alerts**.

### Finds out why it stutters
For every second of gameplay NotchHUD notes whether there was a stutter and what else was going on: full video memory, reading from the disk, compiling shaders (Direct3D 12), a burst of work in the game itself, Java tidying up, one CPU core at its limit, a busy background program, a driver, low memory, throttling, or a loading screen that just ended. Then it compares the seconds with a stutter to the ones without.
- It names a cause only when stutters come at least twice as often with it, it accounts for a fifth of them or more, and the match is too good for chance.
- Then it asks again about the stutters that are left, so a session can have **two causes**, each with its share.
- Something that is there all the time, such as full video memory on a small card, is not blamed for being there. The report says it could not be ruled out.
- A cause that comes back in session after session is listed under **What it has learned**, with what to do about it.

### Did it help?
Changed a setting, the driver or a fan? Note it under **Did it help? Note a change…** in the tray menu and play on. NotchHUD compares average FPS, 1% low and peak temperatures before and after:
- **A verdict only when the difference is bigger than normal variation.** Until then it says how large a change would have to be to stand out.
- **Other changes are kept apart**: only sessions between the previous change and the next one count, and a jump that came on another day is not credited to this one.
- **Benchmarks answer soonest.** Two runs of the same scene before and two after are enough for a clear change; whole sessions differ much more from each other.
- New graphics drivers, game updates, Windows updates and changed settings are noted by themselves. A pop-up tells you when a verdict is in.

### Problems and fixes
Whatever goes wrong, NotchHUD says **why it happened** and **how to fix it**.
- **Alerts name the likely cause.** *Stutter · video memory is full* instead of only *Stutter*. If nothing stands out, it says nothing about the cause.
- **The Problems and fixes window** (tray menu) lists what happened since NotchHUD started, what is still wrong and what is solved. Each entry has the reason, the steps to fix it and a **Copy** button for asking somebody for help. A tick box shows everything NotchHUD can explain; the same list is in [docs/TROUBLESHOOTING.md](docs/TROUBLESHOOTING.md).
- **Crashes are read, not only counted.** The error code and the file it crashed in tell a graphics driver, an overlay, a missing runtime, a memory problem and a bug in the game apart. Blue screens and driver reports are explained by their code too.
- **Sessions that were cut short say what ended them**: a power loss, a blue screen, a shutdown, a Windows update or a crash, as far as Windows logged it.
- **NotchHUD's own problems are said as well**: no FPS, no processor temperature, sensors that stop answering, settings that cannot be saved, a damaged file, an update that did not work, a shortcut that is taken, a start-up task that points nowhere. What it can repair, it repairs: it starts the frame measurement again when another program stops it, opens the sensors again after a driver update, retries saving, and falls back to the previous copy of a damaged file.

Causes are what is most likely from what can be measured. They are a place to start, not proof.

### Hardware health
- **Thermal and power throttling** for CPU and GPU. It is detected when clocks drop under load at a high temperature or at the power limit.
- Temperatures, clocks, power draw, GPU hot spot and fan speeds.
- **Drives**: NVMe and SATA temperature, life left and spare capacity, read from SMART. Heat and spare capacity are judged by the limits the drive states itself, when it does.
- Battery wear on laptops.
- **Hardware health window**: every reading with a status and advice, plus the last 24 hours of important Windows events. Double-click a line for why it happens and how to fix it.

### Sanity check
A one-click check of the whole PC, from the tray menu (*Sanity check*). It changes nothing; it reads and reports:
- **Devices** without a working driver (every Device Manager error code, with what it means and what to do)
- **Drivers**: the full list of installed drivers, unsigned drivers, and network, audio, storage, chipset, USB and Bluetooth drivers over three years old
- **Graphics driver** age per card, with the NVIDIA, AMD or Intel download page; no driver at all (Microsoft Basic Display Adapter)
- **Windows Update**: last update, pending restart, the update service disabled, and (optional, goes online) driver and Windows updates waiting on Windows Update
- **Crashes** in the last 30 days: blue screens and minidumps, unexpected shutdowns, WHEA hardware errors, GPU driver resets, disk errors; program crashes in the last 14 days grouped by the module that crashed, so a graphics-driver DLL crashing in several programs points at the driver
- **Disks**: free space and Windows storage health
- **Memory**: amount, single channel, page file turned off
- **Game runtimes**: Visual C++ 2015–2022 (x64 and x86) and the legacy DirectX runtime
- **Displays** running below their best refresh rate
- **Network**: Ethernet linked at 100 Mbit/s or less (a bad cable)
- **Security**: antivirus on and current, two antiviruses at once, firewall, Secure Boot
- **Gaming settings**: Game Mode, hardware-accelerated GPU scheduling, Power saver plan, running on battery
- **BIOS** age, start-up programs, a bloated Temp folder, and every hardware health reading

Every finding has a plain fix and a link (the download page, an explanation, or the right Settings page). **Export report** saves it as a web page or text file; **Copy as text** is for pasting into a forum post.

**Links for your very PC.** It names your laptop or PC and leads to its drivers, its BIOS and its manual: straight to the page of the model at Lenovo, ASUS, Acer and ASRock, to the maker's search or support page elsewhere.

**No false alarms.** Nothing is called broken, unsigned or outdated that could not be read or compared. Age alone is no fault: old drivers are one calm line when Windows Update has nothing newer.

From a command line, `NotchHUD.exe --sanity report.html` (or `report.txt`) writes the report without starting the overlay; add `--offline` to skip the Windows Update query.

### Windows event watch
NotchHUD watches the System, Application and Microsoft Defender logs live and alerts on:
- WHEA hardware errors (CPU, memory, PCIe)
- Blue screens and unexpected shutdowns (Kernel-Power 41)
- GPU driver timeouts and resets (Display 4101, AMD and NVIDIA drivers, watchdog live kernel events)
- Disk, NTFS and storage controller errors
- CPU firmware power limiting
- Defender threat detections
- Crashes and hangs of the game you are playing, with what the error code means

Repeated events are folded together, so you get one alert instead of twenty. Windows logs old driver reports again whenever it tries to send them; those are recognised by the date in the report and left out.

### Network
- Pings the internet (1.1.1.1) and your router every few seconds.
- Shows live ping in game. It alerts on lag or packet loss and says whether the **router or Wi-Fi** or the **internet** is at fault. A router that never answers pings is not blamed.
- Some networks block pings although the internet works. When no ping comes back at all, NotchHUD tries a normal connection to 1.1.1.1 to tell blocked pings from no internet.

### What is happening now
A live window that lists the busiest programs by **CPU, GPU, memory and disk**. It also shows internet and router ping, network and disk throughput, the power plan and uptime. Click a column to sort by it.

### Session history and reports
- Every session longer than a minute is saved. Each record includes average FPS, lows, stutters, throttling, ping, time spent in each scene, and a timeline.
- **Session report**: the numbers that matter, the frame rate over the session with a dot for every event, a ranked "what happened and why", and a timeline (throttling, freezes, alerts, Windows errors).
- Compare a session against your usual performance in the same game.
- **History window**: hours played per game, or one game's average and 1% low session by session. Pick two rows to compare them side by side. Export to CSV, or delete records.
- **Nothing lost in a crash**: the running session is saved every minute and recovered at the next start, marked as cut short.

### Auto-optimizer
While a game is in front, NotchHUD raises its CPU priority. It also puts browsers, launchers and similar background programs into Windows **efficiency mode**. Nothing is closed or suspended, and everything is put back when the game loses focus or closes.

### Look
- **21 themes.** Each one sets its own shape, edge, surface, type and parts, not just a colour:

  | Theme | Look |
  |---|---|
  | Ice, Mint, Violet, Amber, Rose, White | Classic glass notch in one accent, with a soft top highlight |
  | Dracula, Nord | Popular editor palettes |
  | Synthwave | Neon tube edge, retro sun and a perspective grid rolling toward you |
  | Matrix, Phosphor | Green or amber CRT terminal: monospace, scanlines, dashed frame, block meters |
  | Cyberpunk | Hazard-yellow blade with chamfered corners, solid tags, tick gauges, carbon weave |
  | Tactical | Military HUD: olive grid, corner brackets, segmented meters |
  | Aurora | Floating glass capsule with northern lights drifting behind the numbers |
  | Holo | Iridescent edge that shifts colour as it travels around the notch |
  | Nebula | Deep purple with a twinkling star field |
  | Inferno | Molten orange with embers rising off the bottom edge |
  | Luxe | Black and gold: double gilt edge, serif titles, honeycomb |
  | Glass | Frosted, grainy capsule with a white rim |
  | Daylight | Light capsule with dark text, for bright desktops |
  | Stealth | No glow, no colour, square edges |

  Switch themes from **Settings** or the tray menu's **Theme** submenu.
- **Theme motion:** living themes (Aurora, Holo, Synthwave, Matrix, Phosphor, Nebula, Inferno) redraw about 20 times a second once the notch has settled, so they never compete with the game. Turn it off with *Theme motion* in Settings.
- **Performance:** *Settings → Performance* chooses how hard NotchHUD itself works. **Balanced** is how it always ran; **Light** uses the least processor and graphics card time; **Smooth** moves most smoothly. Or set each on its own: how often the notch shows new readings (1, 2 or 4 a second), the top frame rate of its animations and of theme motion, how often the sensors are read (every 1, 2 or 5 seconds), the top frame rate of the Cockpit's moving lyrics (30, 60 or 144 a second in the three choices, in a game too, never more than the Cockpit's screen shows), and how often the Cockpit shows new readings while a game runs. FPS, frame times and stutters are measured the same whatever is chosen.
- **Layout:** position (left, centre or right), size and opacity can all be changed.
- **Animation:** spring animations and counting numbers, which can be turned off.

## Alerts

Alerts drop out of the notch with a coloured glow and go away on their own. They can also be read out loud (optional).

| Alert | Example |
|---|---|
| Heat | GPU running hot, near its limit |
| Throttling | CPU thermal throttling, clocks down 15% |
| Stutter | Stutter on a timer, every 2.0 s |
| FPS | V-Sync is halving your FPS |
| Memory | VRAM or RAM nearly full |
| Network | Wi-Fi or router trouble / Internet lag / Internet connection lost |
| Hardware | Drive life low, temperature high |
| Windows | GPU driver reset, disk error, game crashed |
| NotchHUD itself | FPS cannot be measured, settings cannot be saved. Once a week per problem at most |

## Hotkeys and tray menu

| Keys | Action |
|---|---|
| **Ctrl+Alt+F6** | Cockpit on the second screen |
| **Ctrl+Alt+F7** | Next profile |
| **Ctrl+Alt+F8** | Wide detail bar on/off |
| **Ctrl+Alt+F9** | Show / hide the notch |
| **Ctrl+Alt+F10** | Start / stop a benchmark |
| **Ctrl+Alt+F11** | Details panel |

Change or remove any of them under **Settings → Hotkeys**: click a box and press the new keys. It also tells you when another program already holds a shortcut.

The tray icon menu starts with the version and what NotchHUD sees now (the game, its FPS and the profile), then comes in groups, with the shortcuts in a column at the right:
- **Show**: *Show notch*, *Wide detail bar*, *Details panel*, *Cockpit on the second screen*, *Always on: FPS for any app*
- **Look**: *Theme* and *Profile*, to switch
- **Games**: *Games and settings*, *Benchmark: this PC and others*, *Start / stop benchmark in a game*
- **Reports** opens at the side: *History* (double-click a session there to open its report), *Last session report*, *Stutter replay*, *What is happening now*, *Weekly report*, *What it has learned*, *What would an upgrade bring?*, *Did it help? Note a change* (compares your sessions before and after it)
- **Health** opens at the side, with a count when something new happened: *Problems and fixes*, *Hardware health*, *Sanity check* (drivers, updates, crashes; exports a report)
- *Settings*, *Check for updates* (changes to *Install update* when a new version is out) and *Exit*

## Settings

Double-click the tray icon to open **Settings**. Every change applies at once. Its thirteen pages are in five groups at the side: **Look** (Appearance, Layout, Profiles), **Screens** (Cockpit, Phone), **Playing** (Game mode, Behaviour, Alerts, Performance), **Connections**, and **System** (Updates and startup, Hotkeys, Privacy and data). *Search settings* above them finds a setting on any page; under them you pick the profile your changes go into. On or off settings are switches, and each window has one main button in the colour of your theme.

| Page | What is on it |
|---|---|
| **Appearance** | Language, theme (with a preview), position, a left/right nudge, monitor, wide bar, size and opacity |
| **Layout** | What the notch shows and in what order, for each place it appears (see below) |
| **Profiles** | Saved looks, and which game uses which profile |
| **Cockpit** | The Cockpit on or off, its screen and theme, arranging its cards, and the goal for your games' settings |
| **Phone** | The Cockpit in the browser of a phone or tablet |
| **Connections** | Music, TeamSpeak, Discord, OBS and Twitch |
| **Game mode** | Power plan, refresh rate, sound output and Cockpit theme while a game runs |
| **Behaviour** | Pre-flight scan, session summary, auto-optimizer, always-on, Minecraft fullscreen fix, recording for the replay, recognising apps, animations, theme motion |
| **Alerts** | Which alerts to show, voice, how long alerts stay, and the temperature and ping levels where readings turn amber and red |
| **Performance** | How hard NotchHUD works: Light, Balanced or Smooth, or each number on its own, and the low memory mode (see below) |
| **Updates and startup** | Update checks and start with Windows |
| **Hotkeys** | The shortcuts, and which ones another program holds |
| **Privacy and data** | Helping to improve NotchHUD, what is sent and deleting it, the data folder, reset layout |

### Layout

Pick a place and tick the readings you want, then use the arrows to put them in order. Separators are added between groups for you.

| Place | Readings you can show |
|---|---|
| **Game notch** | Game icon, frame-time graph, FPS, average, 1% and 0.1% lows, frame time, smoothness ring, stutters, CPU and GPU temperature, CPU, GPU, VRAM and RAM meters, ping, clock, session time, status chip, total power, GPU hot spot, GPU fan, network traffic, battery |
| **Desktop notch** | Clock, date, CPU and GPU temperature, CPU, GPU and RAM meters, ping, throttling chip, Spotify track, network traffic, battery |
| **Wide bar: game side** | Game icon and name, FPS, average, lows, frame time, graph, smoothness ring, stutters, status chip |
| **Wide bar: system side** | Throttling chip, CPU and GPU load with temperature, their clocks and power, VRAM, RAM, ping, GPU hot spot, GPU fan, network traffic, battery |

### Profiles

A profile keeps a theme, position, nudge, size, opacity, wide-bar choice and all four layouts. Settings edits go into the profile in use.

- Switch from the tray menu's **Profile** submenu, with **Ctrl+Alt+F7**, or by double-clicking one in Settings. The profile you pick becomes the default.
- **Game profiles:** give a game its own profile and NotchHUD switches to it while that game is running, then back to your default when it closes. Pick the game from the ones in your history, or the one running now.
- **Export** a profile to a `.json` file to back it up or share it, and **Import** one back.

Settings from earlier versions become a profile called *Default*.

## Scripting

Scripts and other programs can control NotchHUD through files in `%LOCALAPPDATA%\NotchHUD`.

**`command.txt`** holds one word. NotchHUD reads it and deletes it within a second. A word it does not know is written to the log and ignored.

| Command | Effect |
|---|---|
| `quit` | Exit NotchHUD |
| `wide` | Toggle the wide detail bar |
| `always` | Toggle always-on mode |
| `update` | Check for an update, or install it if one was found |
| `cockpit` | Open / close the Cockpit |
| `games` | Open / close Games and settings |
| `panel` | Toggle the details panel |
| `bench` | Start / stop a benchmark |
| `hide` | Show / hide the notch |
| `settings` | Open / close Settings |
| `history` | Open / close History |
| `problems` | Open / close Problems and fixes |
| `replay`, `week`, `upgrade`, `compare` | Open Stutter replay, the Weekly report, the upgrade advice or the benchmark |
| `arrange` | Arrange the cards of the Cockpit |
| `here` | Bring the notch back into view. Starting NotchHUD a second time does this too |
| `nextprofile` | Switch to the next profile |
| `profile <name>` | Switch to a profile by name |

```powershell
Set-Content "$env:LOCALAPPDATA\NotchHUD\command.txt" wide
```

**`notify.txt`** shows your own message on the notch. Write one line per notice as `kind|title|detail`, where kind is `ok`, `warn`, `error` or `info`.

```powershell
Add-Content "$env:LOCALAPPDATA\NotchHUD\notify.txt" "ok|Render finished|scene.blend in 4:12"
```

## Updates

NotchHUD checks this repository's [latest release](../../releases/latest) 30 seconds after it starts and then every 6 hours. When a newer version is out, it tells you on the notch, but not while you are in a game.

To install the update, choose **Install update** in the tray menu. NotchHUD closes, puts the new version in place and starts again. The download is checked against the SHA-256 checksum GitHub publishes for it before anything runs. It downloads the same kind of package you installed: an installed copy runs the new setup silently, the portable exe replaces itself, and the zip version copies the new files over its folder. Settings and history are kept. You can also check at any time with **Check for updates**, or turn automatic checks off in Settings.

## Install

Every [release](../../releases/latest) has three downloads:

| Download | Size | Needs .NET | Best for |
|---|---|---|---|
| **`NotchHUD-x.y.z-setup.exe`** | ~42 MB | No | Most people. Installs to Program Files with a Start menu entry, an optional desktop shortcut, the option to start at sign-in, the PawnIO sensor driver, and an uninstaller. Lets you choose the theme, what NotchHUD may do and Help improve before installing |
| **`NotchHUD-x.y.z-portable.exe`** | ~51 MB | No | One file you can keep anywhere, such as a USB stick. Nothing is installed |
| **`NotchHUD-x.y.z-win-x64.zip`** | ~4 MB | Yes, the [.NET 10 Desktop Runtime (x64)](https://dotnet.microsoft.com/download/dotnet/10.0) | A small download if you already have .NET 10 |

Run it and accept the administrator prompt. Administrator rights are needed to read hardware sensors and Windows frame-timing events.

**CPU temperature needs the [PawnIO](https://pawnio.eu) driver.** The installer offers to install it, and the option is ticked by default when the driver is missing. With the portable or zip download, install it yourself with `winget install namazso.PawnIO` or from pawnio.eu.

**The installer asks before it installs.** In English, Turkish, German or Spanish, a new install asks for the theme (with a picture of each) and where the notch sits; what NotchHUD may do while you play (auto-optimizer, stutter-replay recording, learning, recognising apps); which alerts you want and what it may look up online (update checks, lyrics from lrclib.net); and whether it may help improve NotchHUD, off unless you tick it. The last page lists what is on and off. NotchHUD takes the answers over at its first start. An update asks nothing, except Help improve if it was never answered. Everything can be changed later in Settings.

All three keep their settings and history in `%LOCALAPPDATA%\NotchHUD`, so you can switch between them without losing anything. Uninstalling keeps that folder too.

## Build from source

Building needs the .NET 10 SDK:

```
git clone https://github.com/cagatay-softgineer/NotchHUD.git
cd NotchHUD
dotnet build -c Release
```

The program is built to `bin\Release\net10.0-windows\win-x64\NotchHUD.exe`.

To build all three release downloads into `dist\`, install [Inno Setup 6](https://jrsoftware.org/isinfo.php) (`winget install JRSoftware.InnoSetup`) and run:

```
.\build-release.ps1
```

To run all tests, see [tests/README.md](tests/README.md):

```
powershell -ExecutionPolicy Bypass -File tests/run.ps1
```

What changed in each version is in the [changelog](CHANGELOG.md), what may come next in the [backlog](docs/BACKLOG.md).

The script ends by running the three finished programs once and stops at any error. The version comes from `<Version>` in `NotchHUD.csproj`. Upload all three files to the release with their names unchanged, because the updater finds its download by the end of the file name.

| File | Contents |
|---|---|
| `NotchWindow.cs` | The overlay: layout, drawing, animation, tray, hotkeys |
| `NotchCockpit.cs` | What the overlay does for the Cockpit: opening it, gathering its readings, reading the running game's settings |
| `CockpitForm.cs`, `CockpitView.cs`, `CockpitCards.cs`, `CockpitArt.cs` | The Cockpit: its window, layouts, cards, and the backdrop and frames of each theme |
| `Games.cs`, `games.json` | Finds games and reads their settings; the list of games, settings and requirements, written by `tools/make-games.py` |
| `GameAdvice.cs`, `GamesForm.cs` | Works out the recommended settings, and the window for them |
| `Apply.cs` | Writes recommended settings into a game's file and takes them back |
| `CockpitPlan.cs`, `CockpitEdit.cs`, `CockpitSocial.cs` | Arranging the Cockpit's cards; its cards for music, voice chat and streams |
| `BlackBox.cs`, `Replay.cs`, `ReplayForm.cs`, `NotchReplay.cs` | Records sessions second by second, explains each stutter, and the window for it |
| `Forecast.cs` | When video memory will be full |
| `Media.cs`, `Links.cs`, `NotchLinks.cs` | What is playing; TeamSpeak, Discord, OBS and Twitch |
| `Lyrics.cs` | Timed lyrics from lrclib.net for the Cockpit |
| `CockpitKaraoke.cs` | Lyrics on the Cockpit's main card in place of the clock, karaoke style |
| `PhoneServer.cs`, `phone.html` | The Cockpit for phones: a small web server and its page |
| `GameMode.cs` | Automatic game mode |
| `Upgrade.cs`, `Week.cs` | The upgrade advice and the weekly report |
| `Bench.cs`, `BenchForm.cs`, `Friends.cs`, `Community.cs`, `server/` | The benchmark, its window, comparing with others, and the server for that |
| `Lang.cs`, `Controls.cs`, `lang/`, `tools/texts` | Languages: matching sentences, controls that show them, the files, and a check for missing texts |
| `FrameTracker.cs` | ETW present events, frame statistics, scene detection |
| `Sensors.cs` | Hardware sensors, throttling, health readings |
| `Health.cs` | Throttle detector and health alerts |
| `Events.cs` | Windows event log watch |
| `Guide.cs` | Why each problem happens and how to fix it. After a change, run `NotchHUD.exe --guide docs/TROUBLESHOOTING.md` |
| `Explain.cs` | What crash codes, blue screens, driver reports, file and download errors mean |
| `Problems.cs`, `ProblemsForm.cs` | The list of what went wrong, and its window |
| `Improve.cs`, `tools/insights.py` | Reports that help improve NotchHUD: the question, what is sent, and what to learn from it |
| `Live.cs` | Network probe, per-process GPU usage, the *What is happening now* window |
| `Smart.cs` | Advisor, insights, session records and reports |
| `Learner.cs`, `LearnedForm.cs` | Learns from the history: normal ranges, forecast scores, lasting changes; and the window that shows it |
| `SanityCheck.cs` | Whole-PC sanity check, its window and report export |
| `PcModel.cs`, `computers.json` | Recognises the laptop, PC or motherboard and knows its driver page; makers, links and the newest GeForce drivers. `tools/make-computers.py` collects the names, `NotchHUD.Tests.exe computers` writes the lists, `tools/newest-drivers.py` refreshes the drivers before a release |
| `DriveHealth.cs` | Asks an NVMe drive for its health through Windows, when the sensor library gets nonsense |
| `Detective.cs` | Finds out what stutters go together with |
| `Changes.cs`, `ChangesForm.cs` | Changes you note, whether they helped, and the window for it |
| `Optimizer.cs` | Efficiency mode for background programs |
| `Settings.cs` | The Settings window |
| `Layout.cs` | Layout modules, profiles and game profiles |
| `Dialogs.cs` | Hardware health and Report windows |
| `HistoryForm.cs` | History window, its charts, comparison and CSV export |
| `Hardware.cs`, `hardware.json` | Recognises processors and graphics cards; the list of generations and temperature limits. Raise `updated` when you add a part |
| `KmtGpu.cs` | Graphics readings and limits straight from Windows |
| `Hotkeys.cs` | Global shortcuts |
| `Canvas.cs` | The memory the overlay is drawn into |
| `Processes.cs` | Fast list of running programs |
| `Program.cs` | Entry point, config, safe file writing |
| `Themes.cs` | Theme definitions: palette, shape, edge, texture, fonts and part styles |
| `Preview.cs` | `NotchHUD.exe --preview <folder>` renders every theme to PNG (developer aid) |
| `Update.cs` | Update check and installer for all three install kinds |
| `assets\NotchHUD.ico` | App icon (exe, installer, windows); redraw with `python tools\make-icon.py` (needs Pillow) |
| `installer\NotchHUD.iss` | Inno Setup script for the installer: its pages, texts in four languages, and the `setup.json` the app takes over (`Config.FromSetup`). Its pictures come from `NotchHUD.exe --setup-art`; `ISCC /DTryPages` builds a copy that runs without admin, to look at the pages |
| `build-release.ps1` | Builds the setup, portable and zip downloads |
| `tests\` | The tests and `run.ps1`, which runs them |

## Data and privacy

Everything stays on your PC. Settings, history and a log are kept in `%LOCALAPPDATA%\NotchHUD` (`config.json`, `history.json`, `session.json` while a game runs, `changes.json`, `hardware.json`, `games.json`, `computers.json`, `gamepaths.json`, `applied.json` with copies of changed game settings in `backups`, the last 20 session recordings in `replays`, `bench.json`, `friends.json`, `gamemode.json` while a game mode is on, `apps.json` with the time spent in known apps, `told.json` and `log.txt`; `.bak` files are the previous copy, used if a file is damaged). An update is unpacked in `C:\ProgramData\NotchHUD`, where only administrators can write, and removed after the next start. A file that could not be read is put aside as `.unread-…` or `.damaged`, never written over. The only network traffic is ping (ICMP) to 1.1.1.1 and to your router, an empty connection to 1.1.1.1 on port 443 when no ping is answered, and the update check, which reads this repository's latest release, `hardware.json` and `games.json` from GitHub (it can be turned off in Settings). Nothing about your PC is sent unless you press *Share my results*, or say yes to the question whether you want to help improve NotchHUD; both can show you all of it first. What you switch on yourself adds: the phone view answers devices in your own network, TeamSpeak, Discord and OBS are spoken to on this PC, Discord's login goes to discord.com, a Twitch chat comes from twitch.tv, and lyrics send the title, artist, album and length of the song that plays to lrclib.net. Their passwords and keys are encrypted for your Windows account.

To move the Cockpit with the music, NotchHUD listens to what your speakers play while something is playing, and keeps only how loud it is, for the last few seconds (six, to find the tempo). The microphone is used only when you press *Measure with the microphone*, for four seconds, and only its loudness is kept until the delay is worked out. Nothing of either is saved or sent.

To know your games, NotchHUD reads the lists of installed games of the launchers and the graphics settings files of games it knows. It keeps the settings a session was played with in `history.json`. For apps it reads Windows' list of installed programs and, for OBS Studio, the encoder of the profile in use.

## Troubleshooting

Open **Problems and fixes** in the tray menu first. The full list is in [docs/TROUBLESHOOTING.md](docs/TROUBLESHOOTING.md). The most common ones:

- **No FPS shown**: run NotchHUD as administrator. Some games with anti-cheat protection block frame-timing events.
- **No CPU temperature** (shows "–" or 0): the PawnIO driver is missing. Run the installer again and keep *Install the PawnIO sensor driver* ticked, or run `winget install namazso.PawnIO`, then restart NotchHUD.
- **Missing temperatures**: some motherboards and laptops don't expose their sensors. NotchHUD shows "–" for those.
- **Wrong drive temperature**: NotchHUD uses the drive's *Composite* reading, the same one Samsung Magician and CrystalDiskInfo show. If it still differs, open an issue with your drive model.
- **Hotkeys do nothing**: another program may already be using them. **Settings → Hotkeys** shows which; pick other keys there.

## Support

NotchHUD is free. If it helps you, you can [buy me a coffee](https://www.buymeacoffee.com/chato); the button is also in the Settings window, under the list of pages.

## License

[MIT](LICENSE). NotchHUD uses [LibreHardwareMonitorLib](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor) (MPL-2.0) and [Microsoft.Diagnostics.Tracing.TraceEvent](https://github.com/microsoft/perfview) (MIT) and [QRCoder](https://github.com/Shane32/QRCoder) (MIT).
