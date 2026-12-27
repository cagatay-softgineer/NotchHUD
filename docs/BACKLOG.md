# Backlog

Ideas that came from measurements, reports and looking at other tools, with the most useful first. What is done moves to the [changelog](../CHANGELOG.md).

Value and effort: 1 (small) to 5 (large). Risk is the risk of breaking something or saying something wrong.

| # | Idea | Problem | Value | Effort | Risk | Status |
|---|---|---|---|---|---|---|
| 1 | Name shader compilation as a cause of stutters | A common cause in Direct3D 12 games. NotchHUD says "nothing stood out". Windows can report when a game compiles; PresentMon 2.6 shows it | 5 | 3 | Trace cost must be measured; needs a Direct3D 12 test program | next |
| 2 | Name "the game is loading new parts of the world" as a cause | In a recorded Minecraft session, seconds with disk reads of 1 to 5 MB/s stutter in 43% against 12% otherwise, and seconds with a jump in the game's processor load in 28 to 45%. The limit of 8 MB/s misses them | 5 | 2 | Needs a check for false alarms on shifted recordings | next |
| 3 | Advice on Java itself | NotchHUD knows how long Java stops the game, but not which collector and how much memory it has. Java's counters tell. In our test program, ZGC stood still 0 ms where G1 took about 870 ms | 4 | 2 | ZGC needs more memory and processor time: offer it as something to try and measure, not as a rule | next |
| 4 | Video memory forecast in games that hover near full | On a card with 4 GB, 1 of 19 warnings in Minecraft came true, 0 of 5 with the forecast of 3.0. They are muted after a while, but still wrong | 3 | 3 | Fewer false alarms may cost right ones; replay recordings to judge | planned |
| 5 | Frames made by frame generation | FSR and DLSS frame generation raise the FPS counter without making the game react faster. Steam's monitor and CapFrameX tell them apart | 4 | 4 | Cannot be tested on the developer's graphics card | needs hardware |
| 6 | Telling fans apart | Two fans can both be called "Fan #2" when two chips report them | 2 | 1 | None | planned |
| 7 | Installer keeps changes to the start-up task | Each update creates the task anew, and NotchHUD corrects it 20 seconds after the start | 1 | 2 | Autostart must never get lost | planned |
| 8 | Import and export of recordings in the format of PresentMon and CapFrameX | People who compare benchmarks use these tools | 2 | 3 | Recordings hold seconds, not single frames | idea |

## Not planned

- **Drawing inside the game.** Anti-cheat software may take it for a cheat, and the notch works without it.
- **Overclocking and fan control.** MSI Afterburner and Fan Control do that well, and a mistake there can harm hardware.
