# Backlog

Ideas that came from measurements, reports and looking at other tools, with the most useful first. What is done moves to the [changelog](../CHANGELOG.md).

Value and effort: 1 (small) to 5 (large). Risk is the risk of breaking something or saying something wrong.

| # | Idea | Problem | Value | Effort | Risk | Status |
|---|---|---|---|---|---|---|
| 1 | Frames made by frame generation | FSR and DLSS frame generation raise the FPS counter without making the game react faster. Steam's monitor and CapFrameX tell them apart | 4 | 4 | Cannot be tested on the developer's graphics card | needs hardware |
| 2 | Send the two new causes in the anonymous report | The server refuses words it does not know, so the app leaves "compiling shaders" and "a burst of work" out until the new server version runs | 2 | 1 | Server first, app second | waiting for the server |
| 3 | Import and export of recordings in the format of PresentMon and CapFrameX | People who compare benchmarks use these tools | 2 | 3 | Recordings hold seconds, not single frames | idea |

## Not planned

- **An installer that keeps changes to the start-up task.** Each update creates the task anew and NotchHUD corrects it 20 seconds after the start. Autostart that gets lost would be worse than that.
- **Drawing inside the game.** Anti-cheat software may take it for a cheat, and the notch works without it.
- **Overclocking and fan control.** MSI Afterburner and Fan Control do that well, and a mistake there can harm hardware.
