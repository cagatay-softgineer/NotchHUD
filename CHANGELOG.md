# Changelog

What changed in each version. Downloads and full notes are on the [releases page](https://github.com/cagatay-softgineer/NotchHUD/releases). Versions follow [semantic versioning](https://semver.org).

## 3.1.1 (2026-12-27)

### Fixed
- **Java pauses were shown a hundred times too long** in games on Java 17 or newer, which is Minecraft 1.18 and later. NotchHUD blamed "Java tidying up its memory" for stutters it had nothing to do with. The reading now agrees with Java's own log to within a few percent on Java 8, 17, 21 and 25.
- Recordings made by 3.0.0 to 3.1.0 are corrected when *Stutter replay* opens them. Events already in the history keep their old wording.
- A Java pause now counts as a possible cause from 12 ms on, the length from which a frame counts as a stutter. Before, it took a pause of 25 ms.

### Development
- The tests are part of the repository: `tests/run.ps1`.

## 3.1.0 (2026-12-27)
- **Help improve NotchHUD, if you like:** anonymous measurements for the developer. Off until you say yes; shown in full, switched off and deleted under *Settings → Advanced*.
- Fixed: cut-off shortcut names and buttons on the Advanced settings page.

## 3.0.2 (2026-12-26)
- The website lists all shared PCs, and a tick box decides whether yours is one of them.

## 3.0.1 (2026-12-26)
- Fixed: *Share my results* stayed grey for the first half minute, unclear messages about the comparison server, and crashes of older versions listed as current problems.

## 3.0.0 (2026-12-26)
- **Apply and Undo** for game settings, **Stutter replay**, the **Cockpit on a phone or tablet**, cards you can arrange, cards for music, TeamSpeak, Discord, OBS and Twitch, **automatic game mode**, **update tracking**, **upgrade advice**, **weekly report**, a **benchmark** to compare PCs, and Turkish, German and Spanish.
- Better forecast of full video memory.

## 2.0.0 (2026-12-25)
- **The Cockpit** for the second monitor, in the look of each of the 21 themes.
- **Games and settings:** knows 116 games, reads the settings of 19 and says what suits your PC.
- Fixed: with the notch hidden, one alert could block all later ones.

## 1.9.0 (2026-12-25)
- **Problems and fixes:** why something went wrong and how to fix it, for alerts, crashes, blue screens and NotchHUD itself.
- **Finds out why games stutter**, and **Did it help?** compares sessions before and after a change.
- Fixed: a crash under *Settings → Layout*, old driver reports counted as new, the start-up task that did not start on battery.

## 1.8.0 (2026-12-25)
- **Learns from your sessions:** the normal FPS range of each game, which forecasts to believe, lasting changes, and background programs that go with slower sessions.

## 1.7.1 (2026-12-25)
- A list of 1,926 supported processors and graphics cards, all of them recognised.
- Fixed: Intel clock speeds, and temperatures 10 to 27° too high on some early Ryzen and Threadripper processors.

## 1.7.0 (2026-12-25)
- Redraws only when something changed, recognises your hardware and its temperature limits, history window, editable shortcuts, sessions that survive a crash.

## 1.6.1 (2026-12-22)
- A new icon.

## 1.6.0 (2026-12-22)
- **Sanity check** of the whole PC.

Earlier versions are on the [releases page](https://github.com/cagatay-softgineer/NotchHUD/releases).
