# Backlog

Ideas that came from measurements, reports and looking at other tools, in the order they came up. What is done moves to the [changelog](../CHANGELOG.md).

Value and effort: 1 (small) to 5 (large). Risk is the risk of breaking something or saying something wrong.

| # | Idea | Problem | Value | Effort | Risk | Status |
|---|---|---|---|---|---|---|
| 1 | Frames made by frame generation | FSR and DLSS frame generation raise the FPS counter without making the game react faster. Steam's monitor and CapFrameX tell them apart | 4 | 4 | Cannot be tested on the developer's graphics card | needs hardware |
| 2 | Import and export of recordings in the format of PresentMon and CapFrameX | People who compare benchmarks use these tools | 2 | 3 | Recordings hold seconds, not single frames | idea |
| 3 | More checks in the sanity check: memory integrity, *Optimizations for windowed games*, memory running below its rated speed, graphics card on too few PCIe lanes, background recording | None of the five is looked at today, and each can cost FPS or add delay without a sign | 4 | 2 | Memory integrity protects the PC: say what it costs, never tell people to turn it off. Windows gives the base speed of memory, not the rated one, so read that from the part number. Judge PCIe by lanes, because the speed drops when idle | idea |
| 4 | A hotkey for *that felt bad*: marks the moment, keeps the seconds around it for the replay and compares marked moments with the rest | Many sessions with stutters end without a cause. What the player felt is a signal no sensor has | 4 | 2 | Few marks prove little: use the same test against chance as the cause finder | idea |
| 5 | Ping to the server of the game, next to 1.1.1.1 | The ping shown is to 1.1.1.1, so a slow game server or route looks fine | 4 | 4 | Many servers do not answer pings: say so and fall back. Never save or send the address. Reading it from the Kernel-Network events is not tried as admin yet | try first |
| 6 | An optional reminder after a time played or at an hour | *Session time* can be put on the notch, but nothing speaks up when it gets late | 3 | 1 | Off by default; wait for a menu or loading screen | idea |
| 7 | Energy for each session and game, with a price per kWh the player enters | Watts are shown live but not saved | 3 | 2 | Only processor and graphics card are measured, not the whole PC: say it | idea |
| 8 | Cooling that gets worse: temperature at the same watts, over months | Peak temperatures are compared, but a heavier game or a hot room looks like dust | 3 | 3 | Needs the watts from 7 and months of sessions; seasons look like wear | after 7 |
| 9 | A page for OBS Studio with FPS, temperatures and music on a clear background | Streamers cannot put NotchHUD in the picture without capturing the screen | 3 | 2 | Answer only on this PC | idea |
| 10 | How the picture reaches the screen: straight, or through the desktop | Going through the desktop can add delay | 3 | 4 | Needs more present events than are read now; easy to say something wrong | try first |
| 11 | Warn when the battery of the controller is low | It dies in the middle of a game | 3 | 3 | Xbox controllers are simple, PlayStation ones need a way of their own | idea |
| 12 | A picture of one session to share | Only the week can be saved as a picture | 2 | 1 | None known | idea |

## Not planned

- **An installer that keeps changes to the start-up task.** Each update creates the task anew and NotchHUD corrects it 20 seconds after the start. Autostart that gets lost would be worse than that.
- **Drawing inside the game.** Anti-cheat software may take it for a cheat, and the notch works without it.
- **Overclocking and fan control.** MSI Afterburner and Fan Control do that well, and a mistake there can harm hardware.
