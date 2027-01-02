# Supported hardware

Processors and graphics cards released from 2016 to December 2026, newest first. NotchHUD recognises all **1,926** models listed here (1,532 processors, 394 graphics cards): each name, written the way Windows shows it, was run through the program's own recognition code, and none was missed.

This describes version 1.7.1 and newer. Version 1.7.0 recognises the same models once its daily list refresh has run, but shows no clock speed on Intel processors, reads 10 to 27° too high on the Ryzen 7 2700X, Ryzen 1600X to 1800X and Threadripper 1000 and 2000, and does not know the 68° limit of those Threadrippers.

**Not sure about your PC?** Right-click the NotchHUD tray icon and open *Hardware health*. It shows what NotchHUD recognised, the temperature limit it uses and where that limit comes from.

- [What works on what](#what-works-on-what)
- [AMD processors](#amd-processors) · [Intel processors](#intel-processors)
- [NVIDIA graphics](#nvidia-graphics) · [AMD graphics](#amd-graphics) · [Intel graphics](#intel-graphics) · [Integrated graphics](#integrated-graphics)
- [Memory, motherboards, drives and laptops](#memory-motherboards-drives-and-laptops)
- [Not supported](#not-supported)
- [How this list was made](#how-this-list-was-made) · [A part is missing or wrong](#a-part-is-missing-or-wrong)

## What works on what

You need 64-bit Windows 10 or 11 on an Intel or AMD processor, administrator rights, and the PawnIO driver for processor temperature (the installer offers it).

FPS, smoothness, freezes, scene detection, ping, history, alerts and the sanity check work the same on every PC below. Only sensor readings depend on the hardware:

| Readings | You get | Applies to |
|---|---|---|
| **Full** | Temperature, load, clock speed, power, throttling warnings | Every AMD Ryzen, Threadripper and Zen-based Athlon; Intel from 6th gen to Core Ultra 200, except the ones below |
| **Load only** | Processor load. No temperature, clock or power yet | Intel Panther Lake, Wildcat Lake, Arc G3, Core Ultra 200U, Xeon 600 |
| **None** | No processor readings | AMD A-series, FX, E2 and Athlon X4 from before Ryzen |

*Load only* and *None* are gaps in the sensor library NotchHUD uses ([LibreHardwareMonitor](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor) 0.9.6), not in the hardware. They close when a newer version of the library is built in.

All graphics cards below report through the driver of NVIDIA, AMD or Intel, so install that driver and not only the one from Windows. Which extras appear (fan, power, hot spot) differs per card.

**What has really been tested:** a Ryzen 7 9800X3D with a Radeon RX 570. For everything else, recognition is checked by name and the readings are taken from the sensor library's source code. If yours behaves differently, please [open an issue](https://github.com/cagatay-softgineer/NotchHUD/issues).

### About the limits

The **Limit** column is the maker's maximum temperature. NotchHUD calls a part hot 5° below it.

- **AMD processors**: from AMD's specification table. "95° assumed" means AMD publishes no number.
- **Intel processors**: read from the processor itself while running, so no list is needed.
- **Graphics cards**: the driver's own limit when it reports one, otherwise the number in the table. "Hot at 85°" means no published number was found, so a general one is used.

## AMD processors

### Desktop
| Generation | Released | Models | Readings | Limit |
|---|---|---|---|---|
| Zen 5 (Gorgon Point desktop) | 2026 | **Ryzen AI 7** 450G, 450GE<br>**Ryzen AI 7 PRO** 450G, 450GE<br>**Ryzen AI 5** 440G, 440GE, 435G, 435GE<br>**Ryzen AI 5 PRO** 440G, 440GE, 435G, 435GE | Full | 95° |
| Zen 4 (Phoenix desktop) | 2024–2026 | **Ryzen 7** 8705G, 8700F, 8700G, 8695F, 8695G<br>**Ryzen 7 PRO** 8705G, 8705GE, 8700G, 8700GE, 8695G, 8695GE<br>**Ryzen 5** 8605G, 8600G, 8595G, 8505G, 8505GE, 8500G, 8500GE, 8495G, 8495GE, 8400F, 8395F<br>**Ryzen 5 PRO** 8605G, 8605GE, 8600G, 8600GE, 8595G, 8505G, 8505GE, 8500G, 8500GE, 8495G, 8495GE<br>**Ryzen 3** 8305G, 8305GE, 8300G, 8300GE, 8295GE<br>**Ryzen 3 PRO** 8305G, 8305GE, 8300G, 8300GE, 8295GE | Full | 95° |
| Zen 5 (Granite Ridge) | 2024–2026 | **Ryzen 9** 9950X, 9950X3D, 9950X3D2 Dual Edition, 9900X, 9900X3D<br>**Ryzen 9 PRO** 9965, 9965X3D, 9955, 9945<br>**Ryzen 7** 9850X3D, 9800X3D, 9700F, 9700X<br>**Ryzen 7 PRO** 9755, 9755X3D, 9745<br>**Ryzen 5** 9600, 9600X, 9500F<br>**Ryzen 5 PRO** 9655, 9645 | Full | 95° |
| Zen 4 with 3D V-Cache | 2023–2026 | **Ryzen 9** 7950X3D, 7900X3D<br>**Ryzen 7** 7800X3D, 7700X3D<br>**Ryzen 5** 7600X3D, 7500X3D | Full | 89° |
| Zen 4 (Raphael) | 2022–2026 | **Ryzen 9** 7950X, 7900, 7900X<br>**Ryzen 9 PRO** 7945<br>**Ryzen 7** 7700, 7700X<br>**Ryzen 7 PRO** 7745<br>**Ryzen 5** 7600, 7600X, 7500, 7500F, 7400, 7400F<br>**Ryzen 5 PRO** 7645, 7445 | Full | 95° |
| Zen 3 with 3D V-Cache (Vermeer) | 2022–2025 | **Ryzen 7** 5800X3D, 5700X3D<br>**Ryzen 5** 5600X3D, 5500X3D | Full | 90° |
| Zen 3 (Cezanne) | 2022 | **Ryzen 5** 5500 | Full | 90° |
| Zen 3 (Cezanne) | 2021–2024 | **Ryzen 7** 5705G, 5705GE, 5700, 5700G, 5700GE<br>**Ryzen 7 PRO** 5755G, 5755GE, 5750G, 5750GE<br>**Ryzen 5** 5605G, 5605GE, 5600G, 5600GE, 5600GT, 5500GT<br>**Ryzen 5 PRO** 5655G, 5655GE, 5650G, 5650GE<br>**Ryzen 3** 5305G, 5305GE, 5300G, 5300GE, 5100<br>**Ryzen 3 PRO** 5355G, 5355GE, 5350G, 5350GE | Full | 95° |
| Zen 2 (Renoir) | 2020–2026 | 4800S, 4700S<br>**Ryzen 7** 4700G, 4700GE, 4700LE<br>**Ryzen 7 PRO** 4750G, 4750GE<br>**Ryzen 5** 4600G, 4600GE, 4500<br>**Ryzen 5 PRO** 4655G, 4655GE, 4650G, 4650GE<br>**Ryzen 3** 4300G, 4300GE, 4100<br>**Ryzen 3 PRO** 4355G, 4355GE, 4350G, 4350GE | Full | 95° |
| Zen 3 (Vermeer) | 2020–2026 | **Ryzen 9** 5900<br>**Ryzen 9 PRO** 5945<br>**Ryzen 7** 5800<br>**Ryzen 7 PRO** 5845<br>**Ryzen 5** 5600F, 5600T, 5600X, 5600XT, 5500F<br>**Ryzen 5 PRO** 5645 | Full | 95° |
| Zen 3 (Vermeer) | 2020–2024 | **Ryzen 9** 5950X, 5900X, 5900XT<br>**Ryzen 7** 5800X, 5800XT, 5700X<br>**Ryzen 5** 5600 | Full | 90° |
| Zen 2 (Matisse) | 2019–2020 | **Ryzen 9** 3950X, 3900, 3900X, 3900XT<br>**Ryzen 9 PRO** 3900<br>**Ryzen 7** 3800X, 3800XT, 3700X<br>**Ryzen 7 PRO** 3700<br>**Ryzen 5** 3600, 3600X, 3600XT, 3500, 3500X<br>**Ryzen 5 PRO** 3600<br>**Ryzen 3** 3300X, 3100 | Full | 95° |
| Zen+ (Picasso) | 2019–2020 | **Ryzen 5** 3400G, 3400GE<br>**Ryzen 5 PRO** 3400G, 3400GE, 3350G, 3350GE<br>**Ryzen 3** 3200G, 3200GE<br>**Ryzen 3 PRO** 3200G, 3200GE | Full | 95° |
| Zen or Zen+ (Athlon) | 2018–2020 | **Athlon Gold** 3150G, 3150GE<br>**Athlon Gold PRO** 3150G, 3150GE<br>**Athlon Silver PRO** 3125GE<br>**Athlon Silver** 3050GE<br>**Athlon** 3000G, 320GE, 300GE, 240GE, 220GE, 200GE<br>**Athlon PRO** 300GE, 200GE | Full | 95° |
| Zen (Raven Ridge) | 2018–2019 | **Ryzen 5** 2400G, 2400GE<br>**Ryzen 5 PRO** 2400G, 2400GE<br>**Ryzen 3** 2200G, 2200GE<br>**Ryzen 3 PRO** 2200G, 2200GE, 2100GE | Full | 95° |
| Zen+ (Pinnacle Ridge) | 2018 | **Ryzen 7** 2700, 2700E<br>**Ryzen 7 PRO** 2700, 2700X<br>**Ryzen 5** 2600, 2600E, 2600X, 2500X<br>**Ryzen 5 PRO** 2600<br>**Ryzen 3** 2300X | Full | 95° |
| Zen+ (Pinnacle Ridge) | 2018 | **Ryzen 7** 2700X | Full | 85° |
| Zen (Summit Ridge) | 2017 | **Ryzen 7** 1800X, 1700, 1700X<br>**Ryzen 7 PRO** 1700, 1700X<br>**Ryzen 5** 1600, 1600X, 1500X, 1400<br>**Ryzen 5 PRO** 1600, 1500<br>**Ryzen 3** 1300X, 1200<br>**Ryzen 3 PRO** 1300, 1200 | Full | 95° |
| Excavator (Bristol Ridge, Stoney Ridge) | 2016–2017 | **A12** 9800, 9800E<br>**PRO A12** 9800, 9800E<br>**A10** 9700, 9700E<br>**PRO A10** 9700, 9700E<br>**A8** 9600<br>**PRO A8** 9600<br>**A6** 9550, 9500, 9500E<br>**PRO A6** 9500, 9500E | None | – |
| Excavator (Carrizo, Bristol Ridge) | 2016–2018 | **PRO A12** 8870, 8870E<br>**PRO A10** 8770, 8770E<br>**A8** 7680<br>**A6** 7480<br>**PRO A6** 8570, 8570E<br>**Athlon X4** 970, 950, 940, 845, 835 | None | – |

### Laptop
| Generation | Released | Models | Readings | Limit |
|---|---|---|---|---|
| Zen 5 (Gorgon Point) | 2026 | **Ryzen AI 9** 465<br>**Ryzen AI 9 HX** 475, 470<br>**Ryzen AI 9 HX PRO** 475, 470<br>**Ryzen AI 9 PRO** 465<br>**Ryzen 7** 449<br>**Ryzen AI 7** 450, 445<br>**Ryzen AI 7 PRO** 450<br>**Ryzen 5** 439<br>**Ryzen AI 5** 435, 430<br>**Ryzen AI 5 PRO** 440, 435 | Full | 100° |
| Zen 4 (Hawk Point refresh) | 2026 | **Ryzen 9** 180<br>**Ryzen 7** 165, 155<br>**Ryzen 5** 125 | Full | 95° assumed |
| Zen 5 (Gorgon Halo) | 2026 | **Ryzen AI Max+ PRO** 495<br>**Ryzen AI Max PRO** 490, 485 | Full | 100° |
| Zen 4 (Hawk Point refresh) | 2025–2026 | **Ryzen 9** 270<br>**Ryzen 7** 260, 253, 250, 249, 217, 156<br>**Ryzen 7 PRO** 253, 250, 249, 217<br>**Ryzen 5** 240, 230, 225, 224, 220, 216, 126<br>**Ryzen 5 PRO** 230, 225, 224, 220, 216, 215<br>**Ryzen 3** 210, 205<br>**Ryzen 3 PRO** 210, 205 | Full | 100° |
| Zen 5 (Strix Halo) | 2025–2026 | **Ryzen AI Max+** 395, 392, 388<br>**Ryzen AI Max+ PRO** 395<br>**Ryzen AI Max** 390, 385<br>**Ryzen AI Max PRO** 390, 385, 380 | Full | 100° |
| Zen 5 (Fire Range) | 2025 | **Ryzen 9** 9955HX, 9955HX3D, 9850HX | Full | 100° |
| Zen 5 (Strix Point, Krackan) | 2024–2025 | **Ryzen AI 9** 365<br>**Ryzen AI 9 HX** 375, 370<br>**Ryzen AI 9 HX PRO** 375, 370<br>**Ryzen AI 7** 350, 345<br>**Ryzen AI 7 PRO** 360, 350<br>**Ryzen AI 5** 340, 330<br>**Ryzen AI 5 PRO** 340 | Full | 100° |
| Zen 4 | 2023–2025 | **Ryzen 9** 8945HS, 8945HX, 8940HX, 7945HX, 7940H, 7940HS, 7940HX, 7845HX<br>**Ryzen 9 PRO** 8945HS, 7940HS<br>**Ryzen 7** 8845HS, 8840U, 8840HS, 8840HX, 8745H, 8745HS, 8745HX, 7840H, 7840U, 7840HS, 7840HX, 7745HX, 7445HS<br>**Ryzen 7 PRO** 8845HS, 8840U, 8840HS, 7840U, 7840HS<br>**Ryzen 5** 8645HS, 8640U, 8640HS, 8540U, 7645HX, 7640H, 7640U, 7640HS, 7545U, 7540U<br>**Ryzen 5 PRO** 8645HS, 8640U, 8640HS, 8540U, 7640U, 7640HS, 7545U, 7540U<br>**Ryzen 3** 8440U, 7440U | Full | 100° |
| Zen 3+ (Rembrandt refresh) | 2023–2025 | **Ryzen 7** 7736U, 7735H, 7735U, 7735HS, 7435H, 7435HS, 170, 160<br>**Ryzen 7 PRO** 7735U<br>**Ryzen 5** 7535H, 7535U, 7535HS, 7533HS, 7235H, 7235HS, 150, 130<br>**Ryzen 5 PRO** 7535U<br>**Ryzen 3** 7335U, 110<br>**Ryzen 3 PRO** 7335U | Full | 95° |
| Zen 3 (Barcelo refresh) | 2023 | **Ryzen 7** 7730U<br>**Ryzen 7 PRO** 7730U<br>**Ryzen 5** 7530U, 7430U<br>**Ryzen 5 PRO** 7530U<br>**Ryzen 3** 7330U<br>**Ryzen 3 PRO** 7330U | Full | 95° |
| Zen 4 with 3D V-Cache | 2023 | **Ryzen 9** 7945HX3D | Full | 89° |
| Zen 2 (Mendocino) | 2022–2026 | **Athlon Gold** 7220C, 7220U, 20<br>**Athlon Silver** 7120C, 7120U, 10<br>**Ryzen 5** 7525U, 7520C, 7520U, 40<br>**Ryzen 3** 7320C, 7320U, 30 | Full | 95° assumed |
| Zen 3+ (Rembrandt) | 2022 | **Ryzen 9** 6980HS, 6980HX, 6900HS, 6900HX<br>**Ryzen 9 PRO** 6950H, 6950HS<br>**Ryzen 7** 6800H, 6800U, 6800HS<br>**Ryzen 7 PRO** 6860Z, 6850H, 6850U, 6850HS<br>**Ryzen 5** 6600H, 6600U, 6600HS<br>**Ryzen 5 PRO** 6650H, 6650U, 6650HS | Full | 95° |
| Zen 3 (Barcelo) | 2022 | **Ryzen 7** 5825C, 5825U<br>**Ryzen 7 PRO** 5875U<br>**Ryzen 5** 5625C, 5625U<br>**Ryzen 5 PRO** 5675U<br>**Ryzen 3** 5425C, 5425U, 5125C<br>**Ryzen 3 PRO** 5475U | Full | 95° |
| Zen 3 (Cezanne) | 2021–2023 | **Ryzen 9** 5980HS, 5980HX, 5900HS, 5900HX<br>**Ryzen 7** 5800H, 5800U, 5800HS<br>**Ryzen 7 PRO** 5850U<br>**Ryzen 5** 5600H, 5600U, 5600HS, 5560U, 5500H<br>**Ryzen 5 PRO** 5650U<br>**Ryzen 3** 5400U<br>**Ryzen 3 PRO** 5450U | Full | 105° |
| Zen 2 (Lucienne) | 2021 | **Ryzen 7** 5700U<br>**Ryzen 5** 5500U<br>**Ryzen 3** 5300U | Full | 105° |
| Zen (Athlon) | 2021 | **Athlon PRO** 3145B, 3045B | Full | 100° |
| Zen 2 (Renoir) | 2020–2021 | **Ryzen 9** 4900H, 4900HS<br>**Ryzen 7** 4980U, 4800H, 4800U, 4800HS, 4700U<br>**Ryzen 7 PRO** 4750U<br>**Ryzen 5** 4680U, 4600H, 4600U, 4600HS, 4500U<br>**Ryzen 5 PRO** 4650U<br>**Ryzen 3** 4300U<br>**Ryzen 3 PRO** 4450U | Full | 105° |
| Zen (Dali) | 2020 | **Athlon Silver** 3050e<br>3020e | Full | 95° assumed |
| Zen or Zen+ (Picasso, Dali) | 2019–2026 | **Ryzen 7** 3780U, 3750H, 3700C, 3700U<br>**Ryzen 5** 3580U, 3550H, 3501U, 3500C, 3500U, 3450U<br>**Ryzen 3** 3350U, 3300U, 3250C, 3200U, 3100U | Full | 105° |
| Zen or Zen+ (Athlon) | 2019–2021 | 3015e, 3015Ce<br>**Athlon** 300U<br>**Athlon PRO** 200U | Full | 105° |
| Zen or Zen+ (Picasso, Dali) | 2019–2020 | **Ryzen 7 PRO** 3700U<br>**Ryzen 5 PRO** 3500U<br>**Ryzen 3** 3250U<br>**Ryzen 3 PRO** 3300U | Full | 95° |
| Zen or Zen+ (Athlon) | 2020 | **Athlon Gold** 3150C, 3150U<br>**Athlon Silver** 3050C, 3050U<br>**Athlon PRO** 300U | Full | 95° |
| Zen (Raven Ridge) | 2017–2018 | **Ryzen 7** 2800H, 2700U<br>**Ryzen 7 PRO** 2700U<br>**Ryzen 5** 2600H, 2500U<br>**Ryzen 5 PRO** 2500U<br>**Ryzen 3** 2300U, 2200U<br>**Ryzen 3 PRO** 2300U | Full | 95° |
| Excavator (Bristol Ridge, Stoney Ridge) | 2016–2020 | **FX** 9830P, 9800P<br>**A12** 9730P, 9720P, 9700P<br>**PRO A12** 9830B, 9800B<br>**A10** 9630P, 9620P, 9600P<br>**PRO A10** 9730B, 9700B<br>**A9** 9430, 9425, 9420, 9410, 9400<br>**PRO A8** 9630B, 9600B<br>**A6** 9400, 9225, 9220, 9220C, 9210, 9200, 9200e<br>**PRO A6** 9500B, 8350B, 7350B<br>**A4** 9125, 9120, 9120C<br>**PRO A4** 5350B, 4350B<br>**E2** 9010, 9000, 9000e | None | – |
| Excavator (Carrizo, Bristol Ridge) | 2016 | **PRO A12** 8830B<br>**PRO A10** 8730B<br>**PRO A6** 8530B | None | – |

### Handheld
| Generation | Released | Models | Readings | Limit |
|---|---|---|---|---|
| Zen 5 (Ryzen Z2, handheld) | 2025 | Ryzen Z2 Extreme, Ryzen AI Z2 Extreme | Full | 95° assumed |
| Zen 3+ (Ryzen Z2, handheld) | 2025 | Ryzen Z2 Go | Full | 95° assumed |
| Zen 2 (Ryzen Z2, handheld) | 2025 | Ryzen Z2 A | Full | 95° assumed |
| Zen 4 (Ryzen Z2, handheld) | 2025 | Ryzen Z2 | Full | 95° assumed |
| Zen 4 (Ryzen Z1, handheld) | 2023 | Ryzen Z1, Ryzen Z1 Extreme | Full | 95° assumed |
| Zen 2 (Steam Deck) | 2022–2023 | Custom APU 0932 (Steam Deck OLED), Custom APU 0405 (Steam Deck LCD) | Full | 95° assumed |

The Steam Deck is supported when it runs Windows.

### Threadripper
| Generation | Released | Models | Readings | Limit |
|---|---|---|---|---|
| Zen 5 (Shimada Peak) | 2025 | **Ryzen Threadripper PRO** 9995WX, 9985WX, 9975WX, 9965WX, 9955WX, 9945WX<br>**Ryzen Threadripper** 9980X, 9970X, 9960X | Full | 95° |
| Zen 4 (Storm Peak) | 2023 | **Ryzen Threadripper PRO** 7995WX, 7985WX, 7975WX, 7965WX, 7955WX, 7945WX<br>**Ryzen Threadripper** 7980X, 7970X, 7960X | Full | 95° |
| Zen 3 (Chagall) | 2022 | **Ryzen Threadripper PRO** 5995WX, 5975WX, 5965WX, 5955WX, 5945WX | Full | 95° |
| Zen 2 (Castle Peak) | 2020 | **Ryzen Threadripper PRO** 3995WX, 3975WX, 3955WX, 3945WX | Full | 90° |
| Zen 2 (Castle Peak) | 2019–2020 | **Ryzen Threadripper** 3990X, 3970X, 3960X | Full | 95° |
| Zen+ (Colfax) | 2018 | **Ryzen Threadripper** 2990WX, 2970WX, 2950X, 2920X | Full | 68° |
| Zen (Whitehaven) | 2017 | **Ryzen Threadripper** 1950X, 1920X, 1900X | Full | 68° |

## Intel processors

### Desktop
| Generation | Released | Models | Readings | Limit |
|---|---|---|---|---|
| Arrow Lake | 2024–2026 | **Core Ultra 9** 285, 285K, 285T<br>**Core Ultra 7** 270K Plus, 265, 265F, 265K, 265T, 265KF, 260K<br>**Core Ultra 5** 250K Plus, 250KF Plus, 245, 245K, 245T, 245KF, 235, 235T, 225, 225F, 225T | Full | From the processor |
| Raptor Lake (Intel 300) | 2024 | Processor 300, Processor 300T | Full | From the processor |
| Raptor Lake Refresh | 2023–2024 | **Core i9** 14900, 14900F, 14900K, 14900T, 14900KF, 14900KS<br>**Core i7** 14790F, 14700, 14700F, 14700K, 14700T, 14700KF<br>**Core i5** 14600, 14600K, 14600T, 14600KF, 14500, 14500T, 14490F, 14400, 14400F, 14400T<br>**Core i3** 14100, 14100F, 14100T | Full | From the processor |
| Raptor Lake | 2022–2023 | **Core i9** 13900, 13900F, 13900K, 13900T, 13900KF, 13900KS<br>**Core i7** 13790F, 13700, 13700F, 13700K, 13700T, 13700KF<br>**Core i5** 13600, 13600K, 13600T, 13600KF, 13500, 13500T, 13490F, 13400, 13400F, 13400T<br>**Core i3** 13100, 13100F, 13100T | Full | From the processor |
| Alder Lake | 2021–2022 | **Core i9** 12900, 12900F, 12900K, 12900T, 12900KF, 12900KS<br>**Core i7** 12700, 12700F, 12700K, 12700T, 12700KF<br>**Core i5** 12600, 12600K, 12600T, 12600KF, 12500, 12500T, 12490F, 12400, 12400F, 12400T<br>**Core i3** 12300, 12300T, 12100, 12100F, 12100T | Full | From the processor |
| Rocket Lake | 2021 | **Core i9** 11900, 11900F, 11900K, 11900T, 11900KF<br>**Core i7** 11700, 11700F, 11700K, 11700T, 11700KF<br>**Core i5** 11600, 11600K, 11600T, 11600KF, 11500, 11500T, 11400, 11400F, 11400T | Full | From the processor |
| Tiger Lake | 2021 | **Core i9** 11900KB<br>**Core i7** 11700B<br>**Core i5** 11500B<br>**Core i3** 11100B | Full | From the processor |
| Comet Lake | 2020–2021 | **Core i9** 10910, 10900, 10900F, 10900K, 10900T, 10900KF, 10900TE, 10850K<br>**Core i7** 10700, 10700F, 10700K, 10700T, 10700KF<br>**Core i5** 10600, 10600K, 10600T, 10600KF, 10505, 10500, 10500T, 10400, 10400F, 10400T<br>**Core i3** 10325, 10320, 10305, 10305T, 10300, 10300T, 10105, 10105F, 10105T, 10100, 10100F, 10100T | Full | From the processor |
| Coffee Lake Refresh | 2018–2019 | **Core i9** 9900, 9900K, 9900T, 9900KF, 9900KS<br>**Core i7** 9700, 9700F, 9700K, 9700T, 9700KF<br>**Core i5** 9600, 9600K, 9600T, 9600KF, 9500, 9500F, 9500T, 9400, 9400F, 9400T<br>**Core i3** 9350K, 9350KF, 9320, 9300, 9300T, 9100, 9100F, 9100T | Full | From the processor |
| Coffee Lake | 2017–2019 | **Core i7** 8700, 8700K, 8700T, 8086K<br>**Core i5** 8600, 8600K, 8600T, 8500, 8500T, 8400, 8400T<br>**Core i3** 8350K, 8300, 8300T, 8100, 8100F, 8100T | Full | From the processor |
| Kaby Lake | 2017 | **Core i7** 7700, 7700K, 7700T<br>**Core i5** 7600, 7600K, 7600T, 7500, 7500T, 7400, 7400T<br>**Core i3** 7350K, 7320, 7300, 7300T, 7100, 7100T | Full | From the processor |
| Skylake | 2015–2016 | **Core i7** 6785R, 6700, 6700K, 6700T<br>**Core i5** 6685R, 6600, 6600K, 6600T, 6585R, 6500, 6500T, 6402P, 6400, 6400T<br>**Core i3** 6320, 6300, 6300T, 6100, 6100T, 6098P | Full | From the processor |

### Core X (high-end desktop)
| Generation | Released | Models | Readings | Limit |
|---|---|---|---|---|
| Cascade Lake-X | 2019 | **Core i9** 10980XE, 10940X, 10920X, 10900X | Full | From the processor |
| Skylake-X refresh | 2018–2019 | **Core i9** 9990XE, 9980XE, 9960X, 9940X, 9920X, 9900X, 9820X<br>**Core i7** 9800X | Full | From the processor |
| Skylake-X | 2017 | **Core i9** 7980XE, 7960X, 7940X, 7920X, 7900X<br>**Core i7** 7820X, 7800X | Full | From the processor |
| Kaby Lake | 2017 | **Core i7** 7740X<br>**Core i5** 7640X | Full | From the processor |
| Broadwell-E | 2016 | **Core i7** 6950X, 6900K, 6850K, 6800K | Full | From the processor |

### Laptop
| Generation | Released | Models | Readings | Limit |
|---|---|---|---|---|
| Panther Lake | 2026 | **Core Ultra 9** 386H<br>**Core Ultra X9** 388H, 378H<br>**Core Ultra 7** 366H, 365, 356H, 355<br>**Core Ultra X7** 368H, 358H<br>**Core Ultra 5** 338H, 336H, 335, 332, 325, 322 | Load only | – |
| Wildcat Lake | 2026 | **Core 7** 360, 350<br>**Core 5** 330, 320, 315<br>**Core 3** 304 | Load only | – |
| Arrow Lake | 2025–2026 | **Core Ultra 9** 290HX Plus, 285H, 285HX, 275HX<br>**Core Ultra 7** 270HX Plus, 265H, 265HX, 255H, 255HX<br>**Core Ultra 5** 245HX, 235H, 235HX, 225H | Full | From the processor |
| Raptor Lake refresh (Core Series 1 and 2) | 2024–2026 | **Core 9** 270H<br>**Core 7** 250H, 250U, 240H, 230H, 150U<br>**Core 5** 220H, 220U, 210H, 205H, 120U<br>**Core 3** 100U | Full | From the processor |
| Arrow Lake | 2025 | **Core Ultra 7** 265U, 255U<br>**Core Ultra 5** 235U, 225U | Load only | – |
| Lunar Lake | 2024 | **Core Ultra 9** 288V<br>**Core Ultra 7** 268V, 266V, 258V, 256V<br>**Core Ultra 5** 238V, 236V, 228V, 226V | Full | From the processor |
| Raptor Lake Refresh | 2024 | **Core i9** 14900HX<br>**Core i7** 14700HX, 14650HX<br>**Core i5** 14500HX, 14450HX | Full | From the processor |
| Meteor Lake | 2023 | **Core Ultra 9** 185H<br>**Core Ultra 7** 165H, 165U, 164U, 155H, 155U<br>**Core Ultra 5** 135H, 135U, 134U, 125H, 125U, 115U | Full | From the processor |
| Raptor Lake | 2023–2026 | **Core i9** 13980HX, 13950HX, 13905H, 13900H, 13900HK, 13900HX<br>**Core i7** 13850HX, 13800H, 13705H, 13700H, 13700HX, 13650HX, 13645HX, 13620H, 1370P, 1365U, 1360P, 1355U<br>**Core i5** 13600H, 13600HX, 13505H, 13500H, 13500HX, 13450HX, 13420H, 1350P, 1345U, 1340P, 1335U, 1334U<br>**Core i3** 1315U, 1305U | Full | From the processor |
| Alder Lake | 2022 | **Core i9** 12950HX, 12900H, 12900HK, 12900HX<br>**Core i7** 12850HX, 12800H, 12800HX, 12700H, 12650H, 12650HX, 1280P, 1270P, 1265U, 1260P, 1260U, 1255U, 1250U<br>**Core i5** 12600H, 12600HX, 12500H, 12450H, 12450HX, 1250P, 1245U, 1240P, 1240U, 1235U, 1230U<br>**Core i3** 1220P, 1215U, 1210U | Full | From the processor |
| Tiger Lake | 2020–2021 | **Core i9** 11980HK, 11950H, 11900H<br>**Core i7** 11850H, 11800H, 11600H, 11390H, 11375H, 11370H, 1195G7, 1185G7, 1180G7, 1165G7, 1160G7<br>**Core i5** 11500H, 11400H, 11320H, 11300H, 11260H, 1155G7, 1145G7, 1140G7, 1135G7, 1130G7<br>**Core i3** 1125G4, 1120G4, 1115G4, 1110G4 | Full | From the processor |
| Comet Lake | 2019–2020 | **Core i9** 10980HK, 10885H<br>**Core i7** 10875H, 10870H, 10850H, 10810U, 10750H, 10710U, 10610U, 10510U<br>**Core i5** 10500H, 10400H, 10310U, 10300H, 10210U, 10200H<br>**Core i3** 10110U | Full | From the processor |
| Ice Lake | 2019–2020 | **Core i7** 1068G7, 1068NG7, 1065G7, 1060G7<br>**Core i5** 1038NG7, 1035G7, 1035G4, 1035G1, 1030G7, 1030NG7, 1030G4<br>**Core i3** 1005G1, 1000G4, 1000NG4, 1000G1 | Full | From the processor |
| Amber Lake | 2018–2021 | **Core i7** 10510Y, 8500Y<br>**Core i5** 10310Y, 10210Y, 8310Y, 8210Y, 8200Y<br>**Core i3** 10110Y, 10100Y<br>**Core m3** 8100Y | Full | From the processor |
| Coffee Lake Refresh | 2019 | **Core i9** 9980HK, 9880H<br>**Core i7** 9850H, 9750H, 9750HF<br>**Core i5** 9400H, 9300H, 9300HF | Full | From the processor |
| Whiskey Lake | 2018–2019 | **Core i7** 8665U, 8565U<br>**Core i5** 8365U, 8265U<br>**Core i3** 8145U | Full | From the processor |
| Kaby Lake-G | 2018 | **Core i7** 8809G, 8709G, 8706G, 8705G<br>**Core i5** 8305G | Full | From the processor |
| Cannon Lake | 2018 | **Core i3** 8121U | Full | From the processor |
| Coffee Lake | 2018–2019 | **Core i9** 8950HK<br>**Core i7** 8850H, 8750H, 8700B, 8569U, 8559U, 8557U<br>**Core i5** 8500B, 8400B, 8400H, 8300H, 8279U, 8269U, 8260U, 8259U, 8257U<br>**Core i3** 8140U, 8109U, 8100B, 8100H | Full | From the processor |
| Kaby Lake Refresh | 2017–2018 | **Core i7** 8650U, 8550U<br>**Core i5** 8350U, 8250U<br>**Core i3** 8130U | Full | From the processor |
| Kaby Lake | 2016–2018 | **Core i7** 7920HQ, 7820HK, 7820HQ, 7700HQ, 7660U, 7600U, 7567U, 7560U, 7500U, 7Y75<br>**Core i5** 7440HQ, 7360U, 7300U, 7300HQ, 7287U, 7267U, 7260U, 7200U, 7Y57, 7Y54<br>**Core i3** 7167U, 7130U, 7100H, 7100U, 7020U<br>**Core m3** 7Y32, 7Y30 | Full | From the processor |
| Skylake | 2015–2016 | **Core i7** 6970HQ, 6920HQ, 6870HQ, 6820HK, 6820HQ, 6770HQ, 6700HQ, 6660U, 6650U, 6600U, 6567U, 6560U, 6500U, 6498DU<br>**Core m7** 6Y75<br>**Core i5** 6440HQ, 6360U, 6350HQ, 6300U, 6300HQ, 6287U, 6267U, 6260U, 6200U, 6198DU<br>**Core m5** 6Y57, 6Y54<br>**Core i3** 6167U, 6157U, 6100H, 6100U, 6006U<br>**Core m3** 6Y30 | Full | From the processor |

### Handheld
| Generation | Released | Models | Readings | Limit |
|---|---|---|---|---|
| Panther Lake (Arc G3, handheld) | 2026 | **Arc** G3, G3 Extreme | Load only | – |

### Pentium, Celeron and N-series
| Generation | Released | Models | Readings | Limit |
|---|---|---|---|---|
| Alder Lake-N or Twin Lake | 2023–2025 | N250, N200, N150, N100, N97, N95, N50<br>**Core 3** N355, N350<br>**Core i3** N305, N300 | Full | From the processor |
| Alder Lake (Pentium, Celeron) | 2022 | **Pentium Gold** 8505, 8500, G7400, G7400E, G7400T, G7400TE<br>**Celeron** 7305, 7300, G6900, G6900E, G6900T, G6900TE | Full | From the processor |
| Jasper Lake | 2021 | **Pentium Silver** N6005, N6000<br>**Celeron** N5105, N5100, N5095, N4505, N4500 | Full | From the processor |
| Tiger Lake (Pentium, Celeron) | 2020 | **Pentium Gold** 7505<br>**Celeron** 6305, 6305E | Full | From the processor |
| Ice Lake (Pentium) | 2020 | **Pentium** 6805 | Full | From the processor |
| Comet Lake (Pentium, Celeron) | 2019–2021 | **Pentium Gold** G6605, G6600, G6505, G6505T, G6500, G6500T, 6405U, G6405, G6405T, G6400, G6400E, G6400T, G6400TE<br>**Celeron** G5925, G5920, G5905, G5905T, G5900, G5900E, G5900T, G5900TE, 5305U, 5205U | Full | From the processor |
| Coffee Lake (Pentium, Celeron) | 2018–2019 | **Pentium Gold** G5620, G5600, G5600E, G5600T, G5500, G5500T, G5420, G5420T, 5405U, G5400, G5400T<br>**Celeron** G4950, G4932E, G4930, G4930E, G4930T, G4920, G4900, G4900T, 4305U, 4305UE, 4205U | Full | From the processor |
| Kaby Lake (Pentium, Celeron) | 2017–2021 | **Pentium Gold** 6500Y, 4425Y, 4417U, 4415U, 4415Y, 4410Y<br>**Pentium** G4620, G4600, G4600T, G4560, G4560T<br>**Celeron** 3965U, 3965Y, G3950, G3930, G3930E, G3930T, G3930TE, 3867U, 3865U | Full | From the processor |
| Gemini Lake | 2017–2019 | **Pentium Silver** J5040, N5030, J5005, N5000<br>**Celeron** J4125, N4120, J4115, J4105, N4100, J4025, N4020, J4005, N4000 | Full | From the processor |
| Apollo Lake | 2016 | **Pentium** J4205, N4200<br>**Celeron** J3455, N3450, J3355, N3350 | Full | From the processor |
| Skylake (Pentium, Celeron) | 2015–2016 | **Pentium** G4520, G4500, G4500T, 4405U, 4405Y, G4400, G4400T, G4400TE<br>**Celeron** 3955U, G3920, G3902E, G3900, G3900E, G3900T, G3900TE, 3855U | Full | From the processor |
| Braswell | 2016 | **Pentium** J3710, N3710<br>**Celeron** J3160, N3160, J3060, N3060, N3010 | Full | From the processor |

### Workstation (Xeon W and E)
| Generation | Released | Models | Readings | Limit |
|---|---|---|---|---|
| Granite Rapids (Xeon 600) | 2026 | **Xeon** 698X, 696X, 678X, 676X, 674X, 658X, 656, 654, 638, 636, 634 | Load only | – |
| Sapphire Rapids (Xeon W) | 2023–2024 | **Xeon w9** 3595X, 3575X, 3495X, 3475X<br>**Xeon w7** 3565X, 3555, 3545, 3465X, 3455, 3445, 2595X, 2575X, 2495X, 2475X<br>**Xeon w5** 3535X, 3525, 3435X, 3425, 2565X, 2555X, 2545, 2465X, 2455X, 2445<br>**Xeon w3** 2535, 2525, 2435, 2425, 2423 | Full | From the processor |
| Raptor Lake (Xeon E) | 2023 | **Xeon E** 2488, 2486, 2478, 2468, 2456, 2436, 2434, 2414 | Full | From the processor |
| Rocket Lake or Tiger Lake (Xeon) | 2021 | **Xeon E** 2388G, 2386G, 2378, 2378G, 2374G, 2356G, 2336, 2334, 2324G, 2314<br>**Xeon W** 1390, 1390P, 1390T, 1370, 1370P, 1350, 1350P | Full | From the processor |
| Ice Lake (Xeon W) | 2021 | **Xeon W** 3375, 3365, 3345, 3335, 3323 | Full | From the processor |
| Comet Lake (Xeon W) | 2020 | **Xeon W** 1290, 1290E, 1290P, 1290T, 1290TE, 1270, 1270E, 1270P, 1270TE, 1250, 1250E, 1250P, 1250TE | Full | From the processor |
| Cascade Lake (Xeon W) | 2019 | **Xeon W** 3275, 3275M, 3265, 3265M, 3245, 3245M, 3235, 3225, 3223, 2295, 2275, 2265, 2255, 2245, 2235, 2225, 2223 | Full | From the processor |
| Coffee Lake (Xeon E) | 2018 | **Xeon E** 2288G, 2286G, 2286M, 2278G, 2278GE, 2278GEL, 2276G, 2276M, 2276ME, 2276ML, 2274G, 2254ME, 2254ML, 2246G, 2244G, 2236, 2234, 2226G, 2226GE, 2224, 2224G, 2186G, 2186M, 2176G, 2176M, 2174G, 2146G, 2144G, 2136, 2134, 2126G, 2124, 2124G, 2104G | Full | From the processor |
| Kaby Lake (Xeon E3) | 2017 | **Xeon E3** 1535M v6, 1505L v6, 1505M v6, 1501L v6, 1501M v6, 1285 v6, 1280 v6, 1275 v6, 1270 v6, 1245 v6, 1240 v6, 1230 v6, 1225 v6, 1220 v6, 1205 v6 | Full | From the processor |
| Skylake (Xeon W) | 2017 | **Xeon W** 3175X, 2195, 2190B, 2175, 2155, 2150B, 2145, 2140B, 2135, 2133, 2125, 2123, 2104, 2102 | Full | From the processor |
| Skylake (Xeon E3) | 2015 | **Xeon E3** 1585 v5, 1585L v5, 1578L v5, 1575M v5, 1565L v5, 1558L v5, 1545M v5, 1535M v5, 1515M v5, 1505L v5, 1505M v5, 1280 v5, 1275 v5, 1270 v5, 1268L v5, 1260L v5, 1245 v5, 1240 v5, 1240L v5, 1235L v5, 1230 v5, 1225 v5, 1220 v5 | Full | From the processor |

## NVIDIA graphics

\* NVIDIA ended regular game drivers for these generations in October 2025 or earlier. Maxwell and Pascal still get [security updates until October 2028](https://engadget.com/gaming/pc/nvidia-is-ending-support-for-its-gtx-10--9--and-7-series-gpus-173112051.html). NotchHUD knows this and accepts a driver up to two years old on them.

### Desktop
| Generation | Released | Models | Limit |
|---|---|---|---|
| Blackwell | 2025 | **GeForce RTX** 5090, 5090 D, 5090 D V2 | 90° |
| Blackwell | 2025 | **GeForce RTX** 5060 Ti, 5050 | 87° |
| Blackwell | 2025 | **GeForce RTX** 5080, 5070 Ti | 88° |
| Blackwell | 2025 | **GeForce RTX** 5060 | 89° |
| Blackwell | 2025 | **GeForce RTX** 5070 | 85° |
| Ada Lovelace | 2022–2024 | **GeForce RTX** 4090, 4090 D, 4080, 4080 Super, 4070, 4070 Ti, 4070 Super, 4070 Ti Super, 4060, 4060 Ti | 90° |
| Ampere | 2022 | **GeForce RTX** 3090 Ti | 92° |
| Ampere | 2020–2022 | **GeForce RTX** 3090, 3080, 3080 Ti, 3070, 3070 Ti, 3060, 3060 Ti, 3050 | 93° |
| Turing | 2018–2022 | **GeForce RTX** 2080, 2080 Ti, 2080 SUPER, 2070, 2070 SUPER, 2060, 2060 SUPER<br>**GeForce GTX** 1660, 1660 Ti, 1660 Super, 1650, 1650 Super, 1630<br>TITAN RTX | Hot at 85° |
| Pascal * | 2016–2021 | **GeForce GTX** 1080, 1080 Ti, 1070, 1070 Ti, 1060, 1050, 1050 Ti<br>**GeForce GT** 1030, 1010<br>TITAN Xp, TITAN X (Pascal) | Hot at 85° |
| Maxwell * | 2016 | **GeForce GTX** 950 | Hot at 85° |
| Kepler * | 2016–2017 | **GeForce GTX** 760<br>**GeForce GT** 720, 710 | Hot at 85° |
| Fermi * | 2016 | **GeForce GT** 610 | Hot at 85° |

The GTX 950, GTX 760, GT 720, GT 710 and GT 610 are here because new editions of these older cards, mostly for PC makers, came out in 2016 or 2017.

### Laptop
| Generation | Released | Models | Limit |
|---|---|---|---|
| Blackwell | 2025 | **GeForce RTX** 5090, 5080, 5070, 5070 Ti, 5060, 5050 | Hot at 85° |
| Ada Lovelace | 2023 | **GeForce RTX** 4090, 4080, 4070, 4060, 4050 | Hot at 85° |
| Ampere | 2021–2022 | **GeForce RTX** 3080, 3080 Ti, 3070, 3070 Ti, 3060, 3050, 3050 Ti, 2050<br>**GeForce MX** 570 | Hot at 85° |
| Turing | 2019–2022 | **GeForce RTX** 2080, 2080 Super, 2070, 2070 Super, 2060<br>**GeForce GTX** 1660 Ti, 1650, 1650 Ti, 1630<br>**GeForce MX** 550, 450 | Hot at 85° |
| Pascal * | 2016–2020 | **GeForce GTX** 1080, 1070, 1060, 1050, 1050 Ti<br>**GeForce MX** 350, 330, 250, 230, 150 | Hot at 85° |
| Maxwell * | 2016–2017 | **GeForce** 940MX, 930MX, 920MX<br>**GeForce MX** 130, 110 | Hot at 85° |

Max-Q versions are included.

### Workstation
| Generation | Released | Models | Limit |
|---|---|---|---|
| Blackwell | 2025 | **RTX PRO** 6000 Blackwell, 5000 Blackwell, 4500 Blackwell, 4000 Blackwell, 3000 Blackwell, 2000 Blackwell, 1000 Blackwell, 500 Blackwell | Hot at 85° |
| Ada Lovelace | 2022–2024 | **RTX** 6000 Ada Generation, 5880 Ada Generation, 5000 Ada Generation, 4500 Ada Generation, 4000 Ada Generation, 4000 SFF Ada Generation, 3500 Ada Generation, 3000 Ada Generation, 2000 Ada Generation, 1000 Ada Generation, 500 Ada Generation | Hot at 85° |
| Ampere | 2020–2024 | **RTX** A6000, A5500, A5000, A4500, A4000, A3000, A2000, A1000, A500, A400 | Hot at 85° |
| Turing | 2018–2022 | **Quadro RTX** 8000, 6000, 5000, 4000, 3000<br>**Quadro** T2000, T1200, T1000, T600, T550, T500<br>T1000, T600, T400 | Hot at 85° |
| Volta * | 2017–2018 | **Quadro** GV100<br>TITAN V | Hot at 85° |
| Pascal * | 2016–2019 | **Quadro** P6000, P5200, P5000, P4200, P4000, P3200, P3000, P2200, P2000, P1000, P620, P600, P500, P400, GP100 | Hot at 85° |
| Maxwell * | 2016–2017 | **Quadro** M5500, M2200, M2000, M1200, M620, M520, M500M | Hot at 85° |

Desktop and laptop versions share one row.

## AMD graphics

\* AMD ships only occasional driver fixes for these generations. NotchHUD accepts a driver up to two years old on them.

### Desktop
| Generation | Released | Models | Limit |
|---|---|---|---|
| RDNA 4 | 2025–2026 | **Radeon RX** 9070, 9070 XT, 9070 GRE, 9060, 9060 XT, 9050 | Hot at 85° |
| RDNA 3 | 2022–2025 | **Radeon RX** 7900 XT, 7900 GRE, 7900 XTX, 7800 XT, 7700, 7700 XT, 7650 GRE, 7600, 7600 XT, 7400 | Hot at 85° |
| RDNA 2 (Steam Deck) | 2022–2023 | Custom GPU 0932 (Steam Deck OLED), Custom GPU 0405 (Steam Deck LCD) | Hot at 85° |
| RDNA 2 | 2020–2023 | **Radeon RX** 6950 XT, 6900 XT, 6800, 6800 XT, 6750 XT, 6750 GRE 12GB, 6750 GRE 10GB, 6700, 6700 XT, 6650 XT, 6600, 6600 XT, 6500 XT, 6400, 6300 | Hot at 85° |
| RDNA 1 | 2019–2020 | **Radeon RX** 5700, 5700 XT, 5700 XT 50th Anniversary Edition, 5600, 5600 XT, 5500, 5500 XT, 5300, 5300 XT | Hot at 85° |
| Vega * | 2017–2019 | **Radeon RX Vega** 64, 56<br>Radeon VII | Hot at 85° |
| Polaris * | 2016–2020 | **Radeon RX** 590, 590 GME, 580, 580 2048SP, 570, 560, 560D, 560 XT, 550, 550X, 550 640SP, 550X 640SP, 540, 480, 470, 470D, 460 | Hot at 85° |
| GCN * | 2016–2017 | **Radeon** 530, 520<br>**Radeon RX** 455<br>**Radeon R7** 450, 435, 430, 350<br>**Radeon R5** 435, 430 | Hot at 85° |

### Laptop
| Generation | Released | Models | Limit |
|---|---|---|---|
| RDNA 3 | 2023–2024 | **Radeon RX** 7900M, 7800M, 7700S, 7600M, 7600S, 7600M XT | Hot at 85° |
| RDNA 2 | 2021–2023 | **Radeon RX** 6850M XT, 6800M, 6800S, 6700M, 6700S, 6650M, 6650M XT, 6600M, 6600S, 6550M, 6550S, 6500M, 6450M, 6300M | Hot at 85° |
| RDNA 1 | 2019–2020 | **Radeon RX** 5700M, 5600M, 5500M, 5300M | Hot at 85° |
| Vega * | 2018 | Radeon RX Vega M GH, Radeon RX Vega M GL | Hot at 85° |
| Polaris * | 2016–2019 | **Radeon RX** 640, 580, 580X, 570, 570X, 560, 560X, 550, 540, 540X, 470, 460<br>**Radeon** 630, 625, 620, 550X, 540, 540X, 535 | Hot at 85° |
| GCN * | 2016–2019 | **Radeon** 610, 530, 530X, 520<br>**Radeon R9** M485X, M470, M470X<br>**Radeon R7** M465, M465X, M460, M445, M440, M435<br>**Radeon R5** M430, M420 | Hot at 85° |

### Workstation
| Generation | Released | Models | Limit |
|---|---|---|---|
| RDNA 4 | 2025–2026 | **Radeon AI Pro** R9700, R9700S, R9600, R9600D | Hot at 85° |
| RDNA 3 | 2023–2024 | **Radeon Pro** W7900, W7900 Dual Slot, W7800, W7800 48GB, W7700, W7600, W7500 | Hot at 85° |
| RDNA 2 | 2021–2022 | **Radeon Pro** W6800, W6800X, W6800X Duo, W6600, W6600M, W6600X, W6500M, W6400, W6300, W6300M | Hot at 85° |
| RDNA 1 | 2019–2020 | **Radeon Pro** 5700, W5700, W5700X, 5700 XT, 5600M, 5500M, W5500, W5500M, W5500X, 5500 XT, 5300, 5300M | Hot at 85° |
| Vega * | 2016–2019 | **Radeon Pro WX** 9100, 8200<br>**Radeon Pro** Vega 64, Vega 64X, Vega 56, Vega 48, Vega 20, Vega 16<br>Radeon Pro SSG, Radeon Pro Vega II, Radeon Pro Vega II Duo, Radeon Vega Frontier Edition | Hot at 85° |
| Polaris * | 2016–2019 | **Radeon Pro WX** 7130, 7100, 5100, 4170, 4150, 4130, 4100, 3200, 3100, 2100<br>**Radeon Pro** 580, 580X, 575, 575X, 570, 570X, 560, 560X, 555, 555X, 460, 455, 450 | Hot at 85° |
| Fiji or Polaris * | 2016 | Radeon Pro Duo | Hot at 85° |

Radeon Pro cards made for Apple computers count when the computer runs Windows.

## Intel graphics

### Desktop
| Generation | Released | Models | Limit |
|---|---|---|---|
| Battlemage | 2024–2025 | **Arc** B580, B570 | Hot at 85° |
| Alchemist | 2022–2023 | **Arc** A770, A750, A580, A380, A310 | Hot at 85° |

### Laptop
| Generation | Released | Models | Limit |
|---|---|---|---|
| Alchemist | 2022–2023 | **Arc** A770M, A730M, A570M, A550M, A530M, A370M, A350M | Hot at 85° |

### Workstation
| Generation | Released | Models | Limit |
|---|---|---|---|
| Battlemage | 2025–2026 | **Arc Pro** B70, B65, B60, B50 | Hot at 85° |
| Alchemist | 2022–2023 | **Arc Pro** A60, A60M, A50, A40, A30M | Hot at 85° |

## Integrated graphics

Graphics built into the processor are recognised as such. When the PC also has a graphics card, NotchHUD shows the card. Integrated graphics have no temperature limit of their own; the processor's applies.

| Maker | Names |
|---|---|
| AMD | Radeon 8040S, 8050S, 8060S, 8065S<br>Radeon 890M, 880M, 860M, 840M, 820M<br>Radeon 780M, 760M, 740M<br>Radeon 680M, 660M, 610M<br>Radeon Vega 3, 6, 7, 8, 9, 10, 11 and RX Vega 10, 11<br>Radeon Graphics; Radeon R2 to R7 Graphics |
| Intel | Arc B390, B370<br>Arc 140V, 130V, 140T, 130T; Arc Graphics; Intel Graphics<br>Iris Xe, Iris Plus, Iris Pro, Iris<br>UHD Graphics 600 to 770; UHD Graphics<br>HD Graphics 500 to 630 |

## Memory, motherboards, drives and laptops

These are not matched against a list, so new models work without an update. Over 10,000 laptops, PCs and motherboards with a support rate and links to their drivers are in [SUPPORTED-COMPUTERS.md](SUPPORTED-COMPUTERS.md).

| Part | What NotchHUD reads | Works with |
|---|---|---|
| Memory | Size, type, speed, number of modules | DDR3, DDR4, DDR5, LPDDR3, LPDDR4, LPDDR5 |
| Motherboard | Maker, model, BIOS version, fan speeds | Any board for the name and BIOS; fan speeds when the sensor library knows the board's monitoring chip (ITE, Nuvoton, Winbond, Fintek) |
| Drives | Temperature, life left, spare capacity | NVMe and SATA drives that report SMART. Many USB enclosures hide it |
| Battery | Charge and wear | Laptops and handhelds |
| Network | Traffic and ping | Any adapter Windows shows |

## Not supported

- **Windows on Arm**: Snapdragon X and NVIDIA RTX Spark (N1X) PCs. NotchHUD and its sensor driver are made for Intel and AMD processors.
- **32-bit Windows, Windows 8.1 and older, Linux, SteamOS and macOS.**

**Not listed, but may work:** server parts (EPYC, Xeon Scalable, data-centre cards), embedded processors, and hardware from before 2016. FPS and smoothness do not depend on the model.

**Announced, not on sale yet:** desktop Zen 6 (expected in the first half of 2027) and Intel Nova Lake.

## How this list was made

- **AMD processors**: models and temperature limits from AMD's [processor specifications](https://www.amd.com/en/products/specifications/processors.html), completed with Wikipedia's [Ryzen](https://en.wikipedia.org/wiki/List_of_AMD_Ryzen_processors), [Athlon](https://en.wikipedia.org/wiki/List_of_AMD_Athlon_processors) and [APU](https://en.wikipedia.org/wiki/List_of_AMD_processors_with_3D_graphics) lists. All 558 limits AMD publishes for these models match what NotchHUD uses. 25 models without a published limit get the one of their generation.
- **Intel processors**: Wikipedia's lists of Core [desktop](https://en.wikipedia.org/wiki/List_of_Intel_Core_desktop_processors) and [mobile](https://en.wikipedia.org/wiki/List_of_Intel_Core_mobile_processors), [Pentium](https://en.wikipedia.org/wiki/List_of_Intel_Pentium_processors), [Celeron](https://en.wikipedia.org/wiki/List_of_Intel_Celeron_processors) and [Xeon](https://en.wikipedia.org/wiki/List_of_Intel_Xeon_processors) processors.
- **Graphics cards**: Wikipedia's [NVIDIA](https://en.wikipedia.org/wiki/List_of_Nvidia_graphics_processing_units), [AMD](https://en.wikipedia.org/wiki/List_of_AMD_graphics_processing_units) and [Intel Arc](https://en.wikipedia.org/wiki/Intel_Arc) lists and AMD's [graphics specifications](https://www.amd.com/en/products/specifications/graphics.html). GeForce RTX 30, 40 and 50 limits from [this overview](https://bottleneckpc.com/blog/gpu-temperature-limits), not from NVIDIA itself.
- **Readings**: the source code of LibreHardwareMonitor 0.9.6.

*Released* is the year the models in that row came out, as far as the sources give one. 6th gen Core from late 2015 is included because its generation continued in 2016. Models that only some PC makers or regions got can be missing even though NotchHUD recognises their generation.

## A part is missing or wrong

[Open an issue](https://github.com/cagatay-softgineer/NotchHUD/issues) with the name shown in *Hardware health*.

To add it yourself, put a line in [`hardware.json`](../hardware.json), raise `updated`, and add the model here. The first matching line wins, so special cases go above general ones. Every copy of NotchHUD from 1.7.0 on fetches the list once a day.
