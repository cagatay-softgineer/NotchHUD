# Supported games

NotchHUD measures every game, and knows the **116** below by name. For **108** it has what the publisher asks for, and for **19** it reads the settings and recommends better ones. The list grows without a new version: NotchHUD fetches `games.json` from this repository once a day. Apps such as Blender, OBS Studio and DaVinci Resolve, and a table of how well each game and app is supported, are in [SUPPORTED-APPS-AND-GAMES.md](SUPPORTED-APPS-AND-GAMES.md).

## Settings are read

| Game | Settings |
|---|---|
| Borderlands 2 | Dynamic shadows, Shadow resolution, Ambient occlusion, PhysX effects, Depth of field, Bloom and 6 more |
| Borderlands 3 | Texture streaming, Volumetric fog, Screen space reflections, Shadows, Materials, Ambient occlusion and 10 more |
| Borderlands Game of the Year Enhanced | Dynamic shadows, Shadow resolution, Ambient occlusion, PhysX effects, Depth of field, Bloom and 6 more |
| Borderlands: The Pre-Sequel | Dynamic shadows, Shadow resolution, Ambient occlusion, PhysX effects, Depth of field, Bloom and 6 more |
| Call of Duty: Modern Warfare 3 (2011) | Textures, Anti-aliasing, Shadows, Ambient occlusion, Depth of field, Texture filtering and 2 more |
| Counter-Strike 2 | Anti-aliasing (MSAA), Shadow quality, Dynamic shadows, Models and textures, Shader detail, Particles and 7 more |
| Counter-Strike: Global Offensive | Models and textures, Shader detail, Effect detail, Shadows, Anti-aliasing, Texture filtering and 4 more |
| Cyberpunk 2077 | Path tracing, Ray tracing, Textures, Volumetric fog, Screen space reflections, Volumetric clouds and 13 more |
| Fortnite | Resolution scale, Textures, Shadows, Global illumination, Reflections, Effects and 9 more |
| Grand Theft Auto V Enhanced | Ray tracing, Textures, Shadows, Grass, Reflections, Post effects and 11 more |
| Grand Theft Auto V Legacy | Ray tracing, Textures, Shadows, Grass, Reflections, Post effects and 11 more |
| Left 4 Dead 2 | Models and textures, Shader detail, Effect detail, Shadows, Anti-aliasing, Texture filtering and 4 more |
| Minecraft | Shader pack, Render distance, Simulation distance, Graphics, Entity distance, Clouds and 6 more |
| Portal 2 | Models and textures, Shader detail, Effect detail, Shadows, Anti-aliasing, Texture filtering and 4 more |
| PUBG: BATTLEGROUNDS | Render scale, Textures, Shadows, Global illumination, Reflections, Effects and 10 more |
| Ready or Not | Resolution scale, Textures, Shadows, Global illumination, Reflections, Effects and 9 more |
| Red Dead Redemption 2 | Textures, Volumetrics, Lighting, Water, Reflections, Mirrors and 14 more |
| Satisfactory | Resolution scale, Textures, Shadows, Global illumination, Reflections, Effects and 9 more |
| VALORANT | Materials, Textures, Detail, Interface, Bloom, V-Sync and 2 more |

Minecraft: Java Edition covers every instance of the official launcher, CurseForge, Modrinth and Prism. A game that is not in the list, but keeps the usual settings file of the Unreal Engine, is read as well.

NotchHUD changes a file only when you press *Apply* in *Games and settings*, keeps a copy of it, and puts it back with *Undo*. It never writes to the files of games with anti-cheat: Call of Duty: Modern Warfare 3 (2011), Counter-Strike 2, Counter-Strike: Global Offensive, Fortnite, Grand Theft Auto V Enhanced, Grand Theft Auto V Legacy, Left 4 Dead 2, PUBG: BATTLEGROUNDS, Red Dead Redemption 2, VALORANT. A few settings of Cyberpunk 2077 (upscaling, V-Sync) can only be changed in the game's menu.

## Requirements are known

7 Days to Die, Age of Empires IV: Anniversary Edition, American Truck Simulator, Apex Legends, ARK: Survival Ascended, ARK: Survival Evolved, Arma 3, Arma Reforger, Assetto Corsa, Assetto Corsa Competizione, Baldur's Gate 3, Black Myth: Wukong, Brotato, Call of Duty, Cities: Skylines, Cities: Skylines II, Crusader Kings III, DayZ, Dead by Daylight, Deep Rock Galactic: Survivor, Don't Starve Together, Dota 2, Dying Light 2 Stay Human: Reloaded Edition, ELDEN RING, Euro Truck Simulator 2, Fallout 4, Far Cry 5, Far Cry 6, Forza Horizon 5, Forza Horizon 6, Garry's Mod, Ghost of Tsushima DIRECTOR'S CUT, God of War, God of War Ragnarök, Hades, Hades II, Half-Life 2, Halo Infinite, Hearts of Iron IV, HELLDIVERS 2, Hogwarts Legacy, Hollow Knight, Hollow Knight: Silksong, Horizon Zero Dawn Complete Edition, inZOI, Lethal Company, Lies of P, Marvel Rivals, Marvel’s Spider-Man Remastered, Marvel’s Spider-Man: Miles Morales, Monster Hunter Wilds, Monster Hunter: World, NARAKA: BLADEPOINT, New World: Aeternum, Outer Wilds, Overwatch, Palworld, PAYDAY 2, Phasmophobia, Project Zomboid, REMNANT II, Resident Evil 2, Resident Evil 4, Resident Evil Village, Rust, s&box, Schedule I, Sea of Thieves: 2026 Edition, Sid Meier's Civilization VII, Sid Meier’s Civilization VI, SILENT HILL 2, Sons Of The Forest, STAR WARS Jedi: Fallen Order, STAR WARS Jedi: Survivor, Stardew Valley, Starfield, Stellaris, Street Fighter 6, Team Fortress 2, TEKKEN 8, Terraria, The Elder Scrolls V: Skyrim Special Edition, The Long Drive, The Planet Crafter, The Witcher 3: Wild Hunt — Remastered, Tom Clancy's Rainbow Six Siege, Unturned, Valheim, War Thunder, Warframe, Warhammer 40,000: Space Marine 2, WILD HEARTS, Yu-Gi-Oh! Master Duel.

Without published requirements in the list: Call of Duty: Modern Warfare 3 (2011) - Multiplayer, Counter-Strike, Counter-Strike: Source, Portal. These get their advice once you have played.

## How a recommendation is made

1. **Before you play**, from the graphics card and memory the publisher recommends on the Steam store page, compared with yours. This is an estimate, and NotchHUD says so. It uses a rough table of how strong graphics cards are: general knowledge in coarse steps, not a benchmark.
2. **After five minutes of play**, from your own sessions: the average FPS, whether the graphics card, the processor or a cap was the limit, and how full the video memory was. Only sessions with the present graphics card, processor and settings count.
3. **What to change** follows from the limit. When the graphics card is the limit, the settings that cost it the most go down one or two steps. When the processor is, those that cost processor time do. Textures go down only when video memory is full. With plenty of FPS to spare, settings go up.
4. **After you change something**, the next session shows what it did, in *Games and settings* and under *Did it help?*.

How much a setting costs is general knowledge about games, in steps from 0 to 3, not measured per game.

## A game is missing or wrong

Open an issue with the name of the game and, if you know it, the place of its settings file. Or change `tools/make-games.py`, which writes `games.json` and this page.
