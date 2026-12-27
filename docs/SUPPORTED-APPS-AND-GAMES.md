# Supported games and apps

NotchHUD knows **116 games** and **41 apps** by name. Every game is measured, also the ones not listed; apps are measured once they are recognised. *Support* says how much of what NotchHUD can do it does for that program. Games average **69%**, apps **53%**.

| What | Points | Games | Apps |
|---|---:|---|---|
| Recognised by name | 15 | 116 of 116 | 41 of 41 |
| Measured | 25 | 116 of 116 | 41 of 41 |
| Knows what it needs | 10 | 108 of 116 | 0 of 41 |
| Settings read | 20 | 19 of 116 | 1 of 41 |
| Settings changed for you | 15 | 9 of 116 | 0 of 41 |
| Advice | 15 | 116 of 116 | 41 of 41 |

- **Recognised by name**: NotchHUD shows the real name and knows what kind of program it is. Apps need *Recognise apps* in Settings, Notch; it is on unless you turn it off.
- **Measured**: for games FPS, 1% and 0.1% low, frame times and stutters. For apps what their kind needs: how busy the graphics card, its video encoder and decoder, the processor and the video memory are because of the app, and FPS while it draws.
- **Knows what it needs**: the graphics card, processor and memory the publisher asks for on the Steam store page.
- **Settings read**: NotchHUD reads the program's own settings file, and recommends better values.
- **Changed for you**: *Apply* in *Games and settings* writes the recommended values, with *Undo*. Never for games with anti-cheat.
- **Advice**: for games, what to change after five minutes of play. For apps, checks of what was measured, such as the processor doing work the graphics card could do, and where in the app to change it. Apps without that last part get 10 of the 15 points.

The table is written by `tools/make-games.py` together with `games.json`, which NotchHUD fetches once a day, so the list grows without a new version. How recommendations for games are made is in [SUPPORTED-GAMES.md](SUPPORTED-GAMES.md).

## Apps

| Name | Kind | Support | Measured | Needs | Settings read | Changed for you | Advice | Notes |
|---|---|---:|---|---|---|---|---|---|
| OBS Studio | Streaming and recording | 75% | readings, FPS | – | yes | – | checks, tips | encoder read from the profile in use |
| Adobe After Effects | Video editing | 55% | readings, FPS | – | – | – | checks, tips |  |
| Adobe Lightroom Classic | Photo and drawing | 55% | readings, FPS | – | – | – | checks, tips |  |
| Adobe Photoshop | Photo and drawing | 55% | readings, FPS | – | – | – | checks, tips |  |
| Adobe Premiere Pro | Video editing | 55% | readings, FPS | – | – | – | checks, tips |  |
| Blender | 3D | 55% | readings, FPS | – | – | – | checks, tips |  |
| Brave | Browser | 55% | readings, FPS | – | – | – | checks, tips |  |
| DaVinci Resolve | Video editing | 55% | readings, FPS | – | – | – | checks, tips |  |
| Discord | Calls and chat | 55% | readings, FPS | – | – | – | checks, tips |  |
| Godot | Game engine | 55% | readings, FPS | – | – | – | checks, tips |  |
| Google Chrome | Browser | 55% | readings, FPS | – | – | – | checks, tips |  |
| HandBrake | Video converter | 55% | readings, FPS | – | – | – | checks, tips |  |
| Krita | Photo and drawing | 55% | readings, FPS | – | – | – | checks, tips |  |
| LM Studio | AI | 55% | readings, FPS | – | – | – | checks, tips |  |
| Microsoft Edge | Browser | 55% | readings, FPS | – | – | – | checks, tips |  |
| Mozilla Firefox | Browser | 55% | readings, FPS | – | – | – | checks, tips |  |
| mpv | Video player | 55% | readings, FPS | – | – | – | checks, tips |  |
| Opera | Browser | 55% | readings, FPS | – | – | – | checks, tips |  |
| Streamlabs Desktop | Streaming and recording | 55% | readings, FPS | – | – | – | checks, tips |  |
| Unity | Game engine | 55% | readings, FPS | – | – | – | checks, tips |  |
| Unreal Editor | Game engine | 55% | readings, FPS | – | – | – | checks, tips |  |
| VLC media player | Video player | 55% | readings, FPS | – | – | – | checks, tips |  |
| Adobe Substance 3D Painter | 3D | 50% | readings, FPS | – | – | – | checks |  |
| AutoCAD | CAD | 50% | readings, FPS | – | – | – | checks |  |
| Autodesk 3ds Max | 3D | 50% | readings, FPS | – | – | – | checks |  |
| Autodesk Fusion | CAD | 50% | readings, FPS | – | – | – | checks |  |
| Autodesk Maya | 3D | 50% | readings, FPS | – | – | – | checks |  |
| CapCut | Video editing | 50% | readings, FPS | – | – | – | checks |  |
| Cinema 4D | 3D | 50% | readings, FPS | – | – | – | checks |  |
| FreeCAD | CAD | 50% | readings, FPS | – | – | – | checks |  |
| GIMP | Photo and drawing | 50% | readings, FPS | – | – | – | checks |  |
| Houdini | 3D | 50% | readings, FPS | – | – | – | checks |  |
| Kdenlive | Video editing | 50% | readings, FPS | – | – | – | checks |  |
| Microsoft Teams | Calls and chat | 50% | readings, FPS | – | – | – | checks |  |
| MPC-HC | Video player | 50% | readings, FPS | – | – | – | checks |  |
| PotPlayer | Video player | 50% | readings, FPS | – | – | – | checks |  |
| Shotcut | Video editing | 50% | readings, FPS | – | – | – | checks |  |
| SOLIDWORKS | CAD | 50% | readings, FPS | – | – | – | checks |  |
| VEGAS Pro | Video editing | 50% | readings, FPS | – | – | – | checks |  |
| ZBrush | 3D | 50% | readings, FPS | – | – | – | checks |  |
| Zoom | Calls and chat | 50% | readings, FPS | – | – | – | checks |  |

## Games

| Name | Kind | Support | Measured | Needs | Settings read | Changed for you | Advice | Notes |
|---|---|---:|---|---|---|---|---|---|
| Borderlands 2 | Game | 100% | FPS, frame times | yes | yes | yes | after play |  |
| Borderlands 3 | Game | 100% | FPS, frame times | yes | yes | yes | after play |  |
| Borderlands Game of the Year Enhanced | Game | 100% | FPS, frame times | yes | yes | yes | after play |  |
| Borderlands: The Pre-Sequel | Game | 100% | FPS, frame times | yes | yes | yes | after play |  |
| Cyberpunk 2077 | Game | 100% | FPS, frame times | yes | yes | yes | after play |  |
| Portal 2 | Game | 100% | FPS, frame times | yes | yes | yes | after play | light on hardware |
| Ready or Not | Game | 100% | FPS, frame times | yes | yes | yes | after play |  |
| Satisfactory | Game | 100% | FPS, frame times | yes | yes | yes | after play |  |
| Minecraft | Game | 90% | FPS, frame times | – | yes | yes | after play | every launcher |
| Call of Duty: Modern Warfare 3 (2011) | Game | 85% | FPS, frame times | yes | yes | – | after play | anti-cheat: read only, light on hardware |
| Counter-Strike 2 | Game | 85% | FPS, frame times | yes | yes | – | after play | anti-cheat: read only, aims for high FPS |
| Grand Theft Auto V Enhanced | Game | 85% | FPS, frame times | yes | yes | – | after play | anti-cheat: read only |
| Grand Theft Auto V Legacy | Game | 85% | FPS, frame times | yes | yes | – | after play | anti-cheat: read only |
| Left 4 Dead 2 | Game | 85% | FPS, frame times | yes | yes | – | after play | anti-cheat: read only, aims for high FPS, light on hardware |
| PUBG: BATTLEGROUNDS | Game | 85% | FPS, frame times | yes | yes | – | after play | anti-cheat: read only, aims for high FPS |
| Red Dead Redemption 2 | Game | 85% | FPS, frame times | yes | yes | – | after play | anti-cheat: read only |
| Counter-Strike: Global Offensive | Game | 75% | FPS, frame times | – | yes | – | after play | anti-cheat: read only, aims for high FPS, light on hardware |
| Fortnite | Game | 75% | FPS, frame times | – | yes | – | after play | anti-cheat: read only, aims for high FPS |
| VALORANT | Game | 75% | FPS, frame times | – | yes | – | after play | anti-cheat: read only, aims for high FPS |
| 7 Days to Die | Game | 65% | FPS, frame times | yes | – | – | after play |  |
| Age of Empires IV: Anniversary Edition | Game | 65% | FPS, frame times | yes | – | – | after play |  |
| American Truck Simulator | Game | 65% | FPS, frame times | yes | – | – | after play |  |
| Apex Legends | Game | 65% | FPS, frame times | yes | – | – | after play | aims for high FPS |
| ARK: Survival Ascended | Game | 65% | FPS, frame times | yes | – | – | after play |  |
| ARK: Survival Evolved | Game | 65% | FPS, frame times | yes | – | – | after play |  |
| Arma 3 | Game | 65% | FPS, frame times | yes | – | – | after play |  |
| Arma Reforger | Game | 65% | FPS, frame times | yes | – | – | after play |  |
| Assetto Corsa | Game | 65% | FPS, frame times | yes | – | – | after play |  |
| Assetto Corsa Competizione | Game | 65% | FPS, frame times | yes | – | – | after play |  |
| Baldur's Gate 3 | Game | 65% | FPS, frame times | yes | – | – | after play |  |
| Black Myth: Wukong | Game | 65% | FPS, frame times | yes | – | – | after play |  |
| Brotato | Game | 65% | FPS, frame times | yes | – | – | after play | light on hardware |
| Call of Duty | Game | 65% | FPS, frame times | yes | – | – | after play | aims for high FPS |
| Cities: Skylines | Game | 65% | FPS, frame times | yes | – | – | after play |  |
| Cities: Skylines II | Game | 65% | FPS, frame times | yes | – | – | after play |  |
| Crusader Kings III | Game | 65% | FPS, frame times | yes | – | – | after play |  |
| DayZ | Game | 65% | FPS, frame times | yes | – | – | after play |  |
| Dead by Daylight | Game | 65% | FPS, frame times | yes | – | – | after play |  |
| Deep Rock Galactic: Survivor | Game | 65% | FPS, frame times | yes | – | – | after play |  |
| Don't Starve Together | Game | 65% | FPS, frame times | yes | – | – | after play | light on hardware |
| Dota 2 | Game | 65% | FPS, frame times | yes | – | – | after play | aims for high FPS |
| Dying Light 2 Stay Human: Reloaded Edition | Game | 65% | FPS, frame times | yes | – | – | after play |  |
| ELDEN RING | Game | 65% | FPS, frame times | yes | – | – | after play |  |
| Euro Truck Simulator 2 | Game | 65% | FPS, frame times | yes | – | – | after play |  |
| Fallout 4 | Game | 65% | FPS, frame times | yes | – | – | after play |  |
| Far Cry 5 | Game | 65% | FPS, frame times | yes | – | – | after play |  |
| Far Cry 6 | Game | 65% | FPS, frame times | yes | – | – | after play |  |
| Forza Horizon 5 | Game | 65% | FPS, frame times | yes | – | – | after play |  |
| Forza Horizon 6 | Game | 65% | FPS, frame times | yes | – | – | after play |  |
| Garry's Mod | Game | 65% | FPS, frame times | yes | – | – | after play |  |
| Ghost of Tsushima DIRECTOR'S CUT | Game | 65% | FPS, frame times | yes | – | – | after play |  |
| God of War | Game | 65% | FPS, frame times | yes | – | – | after play |  |
| God of War Ragnarök | Game | 65% | FPS, frame times | yes | – | – | after play |  |
| Hades | Game | 65% | FPS, frame times | yes | – | – | after play | light on hardware |
| Hades II | Game | 65% | FPS, frame times | yes | – | – | after play |  |
| Half-Life 2 | Game | 65% | FPS, frame times | yes | – | – | after play | light on hardware |
| Halo Infinite | Game | 65% | FPS, frame times | yes | – | – | after play |  |
| Hearts of Iron IV | Game | 65% | FPS, frame times | yes | – | – | after play |  |
| HELLDIVERS 2 | Game | 65% | FPS, frame times | yes | – | – | after play |  |
| Hogwarts Legacy | Game | 65% | FPS, frame times | yes | – | – | after play |  |
| Hollow Knight | Game | 65% | FPS, frame times | yes | – | – | after play | light on hardware |
| Hollow Knight: Silksong | Game | 65% | FPS, frame times | yes | – | – | after play | light on hardware |
| Horizon Zero Dawn Complete Edition | Game | 65% | FPS, frame times | yes | – | – | after play |  |
| inZOI | Game | 65% | FPS, frame times | yes | – | – | after play |  |
| Lethal Company | Game | 65% | FPS, frame times | yes | – | – | after play |  |
| Lies of P | Game | 65% | FPS, frame times | yes | – | – | after play |  |
| Marvel Rivals | Game | 65% | FPS, frame times | yes | – | – | after play | aims for high FPS |
| Marvel’s Spider-Man Remastered | Game | 65% | FPS, frame times | yes | – | – | after play |  |
| Marvel’s Spider-Man: Miles Morales | Game | 65% | FPS, frame times | yes | – | – | after play |  |
| Monster Hunter Wilds | Game | 65% | FPS, frame times | yes | – | – | after play |  |
| Monster Hunter: World | Game | 65% | FPS, frame times | yes | – | – | after play |  |
| NARAKA: BLADEPOINT | Game | 65% | FPS, frame times | yes | – | – | after play | aims for high FPS |
| New World: Aeternum | Game | 65% | FPS, frame times | yes | – | – | after play |  |
| Outer Wilds | Game | 65% | FPS, frame times | yes | – | – | after play |  |
| Overwatch | Game | 65% | FPS, frame times | yes | – | – | after play | aims for high FPS |
| Palworld | Game | 65% | FPS, frame times | yes | – | – | after play |  |
| PAYDAY 2 | Game | 65% | FPS, frame times | yes | – | – | after play |  |
| Phasmophobia | Game | 65% | FPS, frame times | yes | – | – | after play |  |
| Project Zomboid | Game | 65% | FPS, frame times | yes | – | – | after play |  |
| REMNANT II | Game | 65% | FPS, frame times | yes | – | – | after play |  |
| Resident Evil 2 | Game | 65% | FPS, frame times | yes | – | – | after play |  |
| Resident Evil 4 | Game | 65% | FPS, frame times | yes | – | – | after play |  |
| Resident Evil Village | Game | 65% | FPS, frame times | yes | – | – | after play |  |
| Rust | Game | 65% | FPS, frame times | yes | – | – | after play |  |
| s&box | Game | 65% | FPS, frame times | yes | – | – | after play |  |
| Schedule I | Game | 65% | FPS, frame times | yes | – | – | after play |  |
| Sea of Thieves: 2026 Edition | Game | 65% | FPS, frame times | yes | – | – | after play |  |
| Sid Meier's Civilization VII | Game | 65% | FPS, frame times | yes | – | – | after play |  |
| Sid Meier’s Civilization VI | Game | 65% | FPS, frame times | yes | – | – | after play |  |
| SILENT HILL 2 | Game | 65% | FPS, frame times | yes | – | – | after play |  |
| Sons Of The Forest | Game | 65% | FPS, frame times | yes | – | – | after play |  |
| STAR WARS Jedi: Fallen Order | Game | 65% | FPS, frame times | yes | – | – | after play |  |
| STAR WARS Jedi: Survivor | Game | 65% | FPS, frame times | yes | – | – | after play |  |
| Stardew Valley | Game | 65% | FPS, frame times | yes | – | – | after play | light on hardware |
| Starfield | Game | 65% | FPS, frame times | yes | – | – | after play |  |
| Stellaris | Game | 65% | FPS, frame times | yes | – | – | after play |  |
| Street Fighter 6 | Game | 65% | FPS, frame times | yes | – | – | after play |  |
| Team Fortress 2 | Game | 65% | FPS, frame times | yes | – | – | after play | aims for high FPS, light on hardware |
| TEKKEN 8 | Game | 65% | FPS, frame times | yes | – | – | after play |  |
| Terraria | Game | 65% | FPS, frame times | yes | – | – | after play | light on hardware |
| The Elder Scrolls V: Skyrim Special Edition | Game | 65% | FPS, frame times | yes | – | – | after play |  |
| The Long Drive | Game | 65% | FPS, frame times | yes | – | – | after play |  |
| The Planet Crafter | Game | 65% | FPS, frame times | yes | – | – | after play |  |
| The Witcher 3: Wild Hunt — Remastered | Game | 65% | FPS, frame times | yes | – | – | after play |  |
| Tom Clancy's Rainbow Six Siege | Game | 65% | FPS, frame times | yes | – | – | after play | aims for high FPS |
| Unturned | Game | 65% | FPS, frame times | yes | – | – | after play | light on hardware |
| Valheim | Game | 65% | FPS, frame times | yes | – | – | after play |  |
| War Thunder | Game | 65% | FPS, frame times | yes | – | – | after play |  |
| Warframe | Game | 65% | FPS, frame times | yes | – | – | after play |  |
| Warhammer 40,000: Space Marine 2 | Game | 65% | FPS, frame times | yes | – | – | after play |  |
| WILD HEARTS | Game | 65% | FPS, frame times | yes | – | – | after play |  |
| Yu-Gi-Oh! Master Duel | Game | 65% | FPS, frame times | yes | – | – | after play |  |
| Call of Duty: Modern Warfare 3 (2011) - Multiplayer | Game | 55% | FPS, frame times | – | – | – | after play | aims for high FPS, light on hardware |
| Counter-Strike | Game | 55% | FPS, frame times | – | – | – | after play | light on hardware |
| Counter-Strike: Source | Game | 55% | FPS, frame times | – | – | – | after play | light on hardware |
| Portal | Game | 55% | FPS, frame times | – | – | – | after play | light on hardware |

## Something is missing or wrong

Open an issue with the name of the program and, for an app, the name of its process in Task Manager (Details tab). Or add it to `APPS` or `IDS` in `tools/make-games.py`.
