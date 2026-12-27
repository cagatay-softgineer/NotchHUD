"""Writes games.json: what NotchHUD knows about games.

The system requirements come from Steam's public store API, word for word as the publisher wrote them.
The settings (which file, which key, what each value means, what it costs) and the rough strength of
graphics cards are kept in this file.

    python tools/make-games.py            fetch the requirements again and write games.json
    python tools/make-games.py cache.json use requirements saved earlier
    python tools/make-games.py --keep     keep the requirements in games.json
"""
import concurrent.futures, datetime, html, json, pathlib, re, sys, time, urllib.request

ROOT = pathlib.Path(__file__).resolve().parent.parent

# ------------------------------------------------------------------ graphics cards
# Rough strength in games, GeForce GTX 1060 6 GB = 100. General knowledge rounded to coarse steps, not a
# benchmark: only used to compare a card with the one a publisher recommends, until there are measured sessions.
N = {  # NVIDIA
 '8500': 1, '8600': 2, '9600': 4, '9800': 6, '450': 14, '460': 20, '470': 26, '480': 30, '550 Ti': 16, '560': 24, '560 Ti': 28, '570': 32, '580': 36,
 '650': 16, '650 Ti': 24, '660': 36, '660 Ti': 40, '670': 48, '680': 52, '750': 26, '750 Ti': 32, '760': 46, '770': 56, '780': 70, '780 Ti': 82,
 '950': 42, '960': 50, '970': 85, '980': 100, '980 Ti': 125, '1030': 18, '1050': 45, '1050 Ti': 55, '1060': 100, '1070': 135, '1070 Ti': 150, '1080': 165, '1080 Ti': 210,
 '1630': 45, '1650': 65, '1650 Super': 90, '1660': 110, '1660 Super': 125, '1660 Ti': 125, '2050': 75, '2060': 155, '2060 Super': 175, '2070': 180, '2070 Super': 205, '2080': 215, '2080 Super': 230, '2080 Ti': 265,
 '3050': 110, '3060': 170, '3060 Ti': 235, '3070': 265, '3070 Ti': 285, '3080': 345, '3080 Ti': 385, '3090': 395, '3090 Ti': 430,
 '4050': 140, '4060': 205, '4060 Ti': 250, '4070': 335, '4070 Super': 385, '4070 Ti': 415, '4070 Ti Super': 445, '4080': 520, '4080 Super': 530, '4090': 670,
 '5050': 160, '5060': 245, '5060 Ti': 290, '5070': 400, '5070 Ti': 500, '5080': 590, '5090': 850,
}
A = {  # AMD: RX, then older
 'RX 460': 40, 'RX 470': 85, 'RX 480': 95, 'RX 550': 25, 'RX 560': 45, 'RX 570': 85, 'RX 580': 100, 'RX 590': 110, 'RX Vega 56': 135, 'RX Vega 64': 155, 'Radeon VII': 200,
 'RX 5300': 80, 'RX 5500 XT': 95, 'RX 5500': 90, 'RX 5600 XT': 160, 'RX 5600': 150, 'RX 5700 XT': 205, 'RX 5700': 180,
 'RX 6400': 60, 'RX 6500 XT': 80, 'RX 6600 XT': 220, 'RX 6600': 190, 'RX 6650 XT': 230, 'RX 6700 XT': 275, 'RX 6700': 245, 'RX 6750 XT': 290, 'RX 6800 XT': 390, 'RX 6800': 340, 'RX 6900 XT': 420, 'RX 6950 XT': 445,
 'RX 7600 XT': 240, 'RX 7600': 225, 'RX 7700 XT': 330, 'RX 7700': 300, 'RX 7800 XT': 395, 'RX 7900 GRE': 425, 'RX 7900 XTX': 590, 'RX 7900 XT': 500,
 'RX 9060 XT': 295, 'RX 9060': 260, 'RX 9070 XT': 530, 'RX 9070': 465, 'RX 9070 GRE': 420,
 'HD 2600': 1, 'HD 3600': 2, 'HD 4870': 12, 'HD 5450': 3, 'HD 5570': 6, 'HD 5850': 24, 'HD 5870': 28, 'HD 6450': 3, 'HD 6850': 24, 'HD 6950': 32, 'HD 6970': 36, 'HD 7750': 16, 'HD 7790': 32, 'HD 7850': 36, 'HD 7870': 45, 'HD 7950': 52, 'HD 7970': 62,
 'R7 250': 14, 'R7 360': 30, 'R7 370': 40, 'R9 270': 45, 'R9 270X': 48, 'R9 280': 55, 'R9 280X': 65, 'R9 285': 58, 'R9 290': 85, 'R9 290X': 92, 'R9 380': 62, 'R9 380X': 70, 'R9 390': 95, 'R9 390X': 100, 'R9 Fury': 115,
}
I = {'Arc A310': 45, 'Arc A380': 60, 'Arc A580': 155, 'Arc A750': 175, 'Arc A770': 195, 'Arc B570': 210, 'Arc B580': 240}
BUILT_IN = [(r'Radeon.*8060S', 190), (r'Radeon.*8050S', 160), (r'Radeon.*890M', 75), (r'Radeon.*(880M|780M)', 60), (r'Radeon.*(760M|680M)', 48), (r'Radeon.*(740M|660M)', 30),
            (r'Arc.*B390', 85), (r'Arc.*(140[VT]|130[VT])', 60), (r'Arc.*Graphics', 50), (r'Iris.*Xe', 25), (r'Iris', 14), (r'Vega 1[01]', 24), (r'Vega [3-8]\b|Radeon(\(TM\))? Graphics', 16), (r'UHD|HD Graphics|HD \d{3}\b', 8)]


def power_table():
    out = []
    names = [f"GeForce {'RTX' if m[0] in '2345' and len(m.split(' ')[0]) == 4 else 'GTX'} {m}" for m in N] + [m if m.startswith('Radeon') else 'Radeon ' + m for m in A] + list(I)
    more = r'(?! ?(?:TI|SUPER|XTX?|GRE)\b)'
    def model(m):
        num, *rest = m.split(' ')
        return num + ''.join(' ?' + r.upper() for r in rest), rest
    for m, p in N.items():
        body, rest = model(m)
        tail = more if 'Super' not in rest else ''
        pre = r'(?:GTX|GTS|GT|GEFORCE|NVIDIA) ?' if len(m.split(' ')[0]) == 3 else r'(?<!HD )(?<!HD)(?<!RX )(?<!RX)(?<!\d)'
        out.append((pre + body + tail + r'(?!\d)', p))
    for m, p in A.items():
        fam, body = m.split(' ', 1)
        b = body.upper().replace(' ', ' ?')
        if fam == 'RX' and body[0].isdigit():
            pre = r'(?:RX|RADEON|AMD) ?' if len(body.split(' ')[0]) == 3 else r'(?<!HD )(?<!HD)(?<!NVIDIA )(?<!GEFORCE )(?<!X)(?<!\d)'
        elif fam == 'RX': pre = r'(?:RX )?'
        elif fam == 'HD': pre = r'(?:HD|AMD|ATI) ?'
        else: pre = fam.upper() + ' ?'
        out.append((pre + b + more + r'(?!\d|X\b)', p))
    for m, p in I.items(): out.append((m.upper().replace('ARC ', r'(?:ARC|INTEL) ?') + r'(?!\d)', p))
    return [{'match': m, 'power': p, 'name': n, **({'recent': True} if re.match(r'GeForce RTX 5|Radeon RX 9|Arc B', n) else {})} for (m, p), n in zip(out, names)] + [{'match': m, 'power': p, 'builtIn': True} for m, p in BUILT_IN]


# ------------------------------------------------------------------ settings
# most: the highest step worth recommending. values run from the cheapest to the most demanding. gpu/cpu/vram: 0 nothing, 1 a little, 2 noticeable, 3 a lot.
LOW4, LOW5 = '0=Low;1=Medium;2=High;3=Epic', '0=Very low;1=Low;2=Medium;3=High;4=Ultra'
WORDS = 'Low;Medium;High;Ultra'


def s(key, name, values, gpu=0, cpu=0, vram=0, role='', note='', most=0):
    d = {'key': key, 'name': name, 'values': values}
    for k, v in (('gpu', gpu), ('cpu', cpu), ('vram', vram), ('role', role), ('note', note), ('most', most)):
        if v: d[k] = v
    return d


def unreal(values):
    return [
        s('sg.ResolutionQuality', 'Resolution scale', '50=50%;67=67%;75=75%;83=83%;100=100%', gpu=3, role='scale'),
        s('sg.TextureQuality', 'Textures', values, vram=3, role='texture'),
        s('sg.ShadowQuality', 'Shadows', values, gpu=3, cpu=1),
        s('sg.GlobalIlluminationQuality', 'Global illumination', values, gpu=3),
        s('sg.ReflectionQuality', 'Reflections', values, gpu=2),
        s('sg.EffectsQuality', 'Effects', values, gpu=2, cpu=1),
        s('sg.PostProcessQuality', 'Post-processing', values, gpu=2),
        s('sg.FoliageQuality', 'Foliage', values, gpu=2, cpu=1),
        s('sg.ShadingQuality', 'Shading', values, gpu=1),
        s('sg.AntiAliasingQuality', 'Anti-aliasing', values, gpu=1),
        s('sg.ViewDistanceQuality', 'View distance', values, gpu=1, cpu=3),
        s('bUseVSync', 'V-Sync', 'False=Off;True=On', role='vsync'),
        s('FrameRateLimit', 'Frame limit', '', role='cap'),
        s('ResolutionSizeX', 'Width', '', role='width'), s('ResolutionSizeY', 'Height', '', role='height'),
    ]


SOURCE1 = [
    s('setting.gpu_mem_level', 'Models and textures', '0=Low;1=Medium;2=High', vram=2, role='texture'),
    s('setting.gpu_level', 'Shader detail', '0=Low;1=Medium;2=High;3=Very high', gpu=2),
    s('setting.cpu_level', 'Effect detail', '0=Low;1=Medium;2=High', cpu=2),
    s('setting.csm_quality_level', 'Shadows', '0=Very low;1=Low;2=Medium;3=High', gpu=2, cpu=1),
    s('setting.mat_antialias', 'Anti-aliasing', '0=Off;1=Off;2=2x MSAA;4=4x MSAA;8=8x MSAA', gpu=2, vram=1),
    s('setting.mat_forceaniso', 'Texture filtering', '0=Bilinear;1=Trilinear;2=2x;4=4x;8=8x;16=16x', gpu=1),
    s('setting.mat_queue_mode', 'Multicore rendering', '0=Off;-1=On;2=On', role='on', note='Uses more than one processor core.'),
    s('setting.mat_vsync', 'V-Sync', '0=Off;1=On', role='vsync'),
    s('setting.defaultres', 'Width', '', role='width'), s('setting.defaultresheight', 'Height', '', role='height'),
]
RDR = 'kSettingLevel_Low=Low;kSettingLevel_Medium=Medium;kSettingLevel_High=High;kSettingLevel_Ultra=Ultra'
NVHX = '0=Normal;1=High;2=Very high'
WILLOW = [
    s('DynamicShadows', 'Dynamic shadows', 'False=Off;True=On', gpu=2, cpu=1),
    s('MaxShadowResolution', 'Shadow resolution', '512=512;1024=1024;2048=2048;4096=4096', gpu=2, vram=1),
    s('AmbientOcclusion', 'Ambient occlusion', 'False=Off;True=On', gpu=2),
    s('PhysXLevel', 'PhysX effects', '0=Low;1=Medium;2=High', gpu=2, cpu=3),
    s('DepthOfField', 'Depth of field', 'False=Off;True=On', gpu=1),
    s('Bloom', 'Bloom', 'False=Off;True=On', gpu=1),
    s('MaxAnisotropy', 'Texture filtering', '0=Off;1=Off;2=2x;4=4x;8=8x;16=16x', gpu=1),
    s('FoliageDrawRadiusMultiplier', 'Foliage distance', '0.5=Short;1.0=Normal;2.0=Far', gpu=1, cpu=1),
    s('MotionBlur', 'Motion blur', 'False=Off;True=On', role='blur'),
    s('UseVsync', 'V-Sync', 'False=Off;True=On', role='vsync'),
    s('ResX', 'Width', '', role='width'), s('ResY', 'Height', '', role='height'),
]
UE_FILE = '{local}/%s/Saved/Config/WindowsClient/GameUserSettings.ini|{local}/%s/Saved/Config/Windows/GameUserSettings.ini|{local}/%s/Saved/Config/WindowsNoEditor/GameUserSettings.ini'

PROFILES = {
    'unreal': {'format': 'ini', 'files': [UE_FILE.replace('%s', '{project}')], 'settings': unreal(LOW4)},
    'pubg': {'format': 'ini', 'files': [UE_FILE.replace('%s', 'TslGame')], 'settings': [
        s('ScreenScale', 'Render scale', '70=70;80=80;90=90;100=100;110=110;120=120', gpu=3, role='scale')] + unreal(LOW5)[1:] + [
        s('bMotionBlur', 'Motion blur', 'False=Off;True=On', role='blur')]},
    'valorant': {'format': 'ini', 'files': ['{local}/VALORANT/Saved/Config/*/Windows/RiotUserSettings.ini', '{local}/VALORANT/Saved/Config/*/WindowsClient/GameUserSettings.ini'], 'settings': [
        s('EAresIntSettingName::MaterialQuality', 'Materials', '0=Low;1=Medium;2=High', gpu=2),
        s('EAresIntSettingName::TextureQuality', 'Textures', '0=Low;1=Medium;2=High', vram=2, role='texture'),
        s('EAresIntSettingName::DetailQuality', 'Detail', '0=Low;1=Medium;2=High', gpu=1, cpu=2),
        s('EAresIntSettingName::UIQuality', 'Interface', '0=Low;1=Medium;2=High', gpu=1),
        s('EAresIntSettingName::BloomQuality', 'Bloom', '0=Off;1=On', gpu=1),
        s('bUseVSync', 'V-Sync', 'False=Off;True=On', role='vsync'),
        s('ResolutionSizeX', 'Width', '', role='width'), s('ResolutionSizeY', 'Height', '', role='height')]},
    'cs2': {'format': 'valve', 'files': ['{steam}/userdata/*/730/local/cfg/cs2_video.txt'], 'settings': [
        s('setting.msaa_samples', 'Anti-aliasing (MSAA)', '0=Off;2=2x;4=4x;8=8x', gpu=3, vram=1, most=2),
        s('setting.videocfg_shadow_quality', 'Shadow quality', '0=Low;1=Medium;2=High;3=Very high', gpu=2, cpu=1),
        s('setting.videocfg_dynamic_shadows', 'Dynamic shadows', '0=Sun only;1=All', gpu=1, cpu=1, note='With All you can see the shadows of players.'),
        s('setting.videocfg_texture_detail', 'Models and textures', '0=Low;1=Medium;2=High', vram=3, role='texture'),
        s('setting.shaderquality', 'Shader detail', '0=Low;1=High', gpu=2),
        s('setting.videocfg_particle_detail', 'Particles', '0=Low;1=Medium;2=High;3=Very high', gpu=1, cpu=1),
        s('setting.videocfg_ao_detail', 'Ambient occlusion', '0=Off;1=Low;2=Medium;3=High', gpu=2),
        s('setting.r_texturefilteringquality', 'Texture filtering', '0=Bilinear;1=Trilinear;2=2x;3=4x;4=8x;5=16x', gpu=1),
        s('setting.videocfg_hdr_detail', 'High dynamic range', '3=Performance;-1=Quality', gpu=1),
        s('setting.videocfg_fsr_detail', 'FSR upscaling', '4=Performance;3=Balanced;2=Quality;1=Ultra quality;0=Off', gpu=3, role='upscaler'),
        s('setting.mat_vsync', 'V-Sync', '0=Off;1=On', role='vsync'),
        s('setting.defaultres', 'Width', '', role='width'), s('setting.defaultresheight', 'Height', '', role='height')]},
    'l4d2': {'format': 'valve', 'files': ['{game}/left4dead2/cfg/video.txt'], 'settings': SOURCE1},
    'csgo': {'format': 'valve', 'files': ['{steam}/userdata/*/730/local/cfg/video.txt|{game}/csgo/cfg/video.txt'], 'settings': SOURCE1},
    'portal2': {'format': 'valve', 'files': ['{game}/portal2/cfg/video.txt'], 'settings': SOURCE1},
    'gta5': {'format': 'xml', 'files': ['{docs}/Rockstar Games/GTAV Enhanced/settings.xml|{docs}/Rockstar Games/GTA V/settings.xml'], 'settings': [
        s('Raytracing_Enabled', 'Ray tracing', 'false=Off;true=On', gpu=3, role='rt'),
        s('TextureQuality', 'Textures', NVHX, vram=3, role='texture'),
        s('ShadowQuality', 'Shadows', '1=Normal;2=High;3=Very high', gpu=2, cpu=1),
        s('GrassQuality', 'Grass', '0=Normal;1=High;2=Very high;3=Ultra', gpu=3),
        s('ReflectionQuality', 'Reflections', '0=Normal;1=High;2=Very high;3=Ultra', gpu=2),
        s('PostFX', 'Post effects', '0=Normal;1=High;2=Very high;3=Ultra', gpu=2),
        s('SSAOType', 'Ambient occlusion', '0=Off;1=Normal;2=High', gpu=1),
        s('Tessellation', 'Tessellation', '0=Off;1=Normal;2=High;3=Very high', gpu=1),
        s('ShaderQuality', 'Shaders', NVHX, gpu=1), s('WaterQuality', 'Water', NVHX, gpu=1), s('ParticleQuality', 'Particles', NVHX, gpu=1),
        s('AnisotropicFiltering', 'Texture filtering', '0=Off;2=2x;4=4x;8=8x;16=16x', gpu=1),
        s('Shadow_LongShadows', 'Long shadows', 'false=Off;true=On', gpu=2),
        s('CityDensity', 'Population density', '0=Lowest;0.5=Half;1=Full', cpu=3), s('LodScale', 'Distance scaling', '0=Lowest;0.5=Half;1=Full', gpu=1, cpu=3),
        s('ScreenWidth', 'Width', '', role='width'), s('ScreenHeight', 'Height', '', role='height')]},
    'rdr2': {'format': 'xml', 'files': ['{docs}/Rockstar Games/Red Dead Redemption 2/Settings/system.xml'], 'settings': [
        s('textureQuality', 'Textures', RDR, vram=3, role='texture'),
        s('volumetricsQuality', 'Volumetrics', RDR, gpu=3), s('lightingQuality', 'Lighting', RDR, gpu=2), s('waterQuality', 'Water', RDR, gpu=3),
        s('reflectionQuality', 'Reflections', RDR, gpu=3), s('mirrorQuality', 'Mirrors', RDR, gpu=1), s('shadowQuality', 'Shadows', RDR, gpu=2), s('farShadowQuality', 'Far shadows', RDR, gpu=1),
        s('ambientLightingQuality', 'Global illumination', RDR, gpu=2), s('ssao', 'Ambient occlusion', RDR, gpu=2), s('particleQuality', 'Particles', RDR, gpu=1),
        s('treeQuality', 'Trees', RDR, gpu=2), s('tessellation', 'Tessellation', RDR, gpu=1), s('furDisplayQuality', 'Fur', RDR, gpu=1),
        s('msaa', 'MSAA', '0=Off;1=2x;2=4x;3=8x', gpu=3, most=1), s('grassLod', 'Grass distance', '0=Lowest;2=Low;4=Medium;6=High;10=Full', gpu=2, cpu=1),
        s('motionBlur', 'Motion blur', 'false=Off;true=On', role='blur'), s('vSync', 'V-Sync', '0=Off;1=On', role='vsync'),
        s('screenWidth', 'Width', '', role='width'), s('screenHeight', 'Height', '', role='height')]},
    'cyberpunk': {'format': 'options', 'files': ['{local}/CD Projekt Red/Cyberpunk 2077/UserSettings.json'], 'settings': [
        s('RayTracedPathTracing', 'Path tracing', 'False=Off;True=On', gpu=3, role='rt'), s('RayTracing', 'Ray tracing', 'False=Off;True=On', gpu=3, role='rt'),
        s('TextureQuality', 'Textures', 'Low;Medium;High', vram=3, role='texture'),
        s('VolumetricFogResolution', 'Volumetric fog', WORDS, gpu=3), s('ScreenSpaceReflectionsQuality', 'Screen space reflections', 'Off;Low;Medium;High;Ultra;Insane', gpu=3),
        s('VolumetricCloudsQuality', 'Volumetric clouds', 'Off;Medium;High;Ultra', gpu=2), s('AmbientOcclusion', 'Ambient occlusion', 'Off;Low;Medium;High', gpu=2),
        s('LocalShadowsQuality', 'Local shadows', 'Off;Low;Medium;High', gpu=2), s('CascadedShadowsResolution', 'Sun shadows', 'Low;Medium;High', gpu=2), s('CascadedShadowsRange', 'Shadow distance', 'Low;Medium;High', gpu=1, cpu=1),
        s('MirrorQuality', 'Mirrors', 'Low;Medium;High', gpu=1), s('SubsurfaceScatteringQuality', 'Skin detail', 'Low;Medium;High', gpu=1), s('LODPreset', 'Level of detail', 'Low;Medium;High', gpu=1, cpu=2),
        s('CrowdDensity', 'Crowd density', 'Low;Medium;High', cpu=3), s('Anisotropy', 'Texture filtering', '1=Off;4=4x;8=8x;16=16x', gpu=1),
        s('ResolutionScaling', 'Upscaling', 'DLSS;FSR2=FSR 2;FSR3=FSR 3;FSR4=FSR 4;XESS=XeSS;Off', gpu=3, role='upscaler'),
        s('VSync', 'V-Sync', 'UI-Settings-Video-QualitySetting-Off=Off;30;60;UI-Settings-Video-QualitySetting-On=On', role='vsync'),
        s('MotionBlur', 'Motion blur', 'Off;Low;High', role='blur'), s('Resolution', 'Resolution', '', role='size')]},
    'willow': {'format': 'ini', 'files': ['{docs}/My Games/{docfolder}/WillowGame/Config/WillowEngine.ini'], 'settings': WILLOW},
    'borderlands3': {'format': 'ini', 'files': ['{docs}/My Games/Borderlands 3/Saved/Config/WindowsNoEditor/GameUserSettings.ini'], 'settings': [
        s('TextureStreamingQuality', 'Texture streaming', WORDS, vram=3, role='texture'),
        s('VolumetricFogMode', 'Volumetric fog', 'Off;Medium;High;Ultra', gpu=3), s('ScreenSpaceReflectionsMode', 'Screen space reflections', 'Off;Medium;High;Ultra', gpu=3),
        s('ShadowQualityMode', 'Shadows', WORDS, gpu=2, cpu=1), s('MaterialQuality', 'Materials', WORDS, gpu=2), s('AmbientOcclusionQualityMode', 'Ambient occlusion', 'Off;Medium;High;Ultra', gpu=2),
        s('FoliageMode', 'Foliage', WORDS, gpu=2), s('EnvironmentDetailMode', 'Environment detail', WORDS, gpu=1, cpu=1), s('TerrainMode', 'Terrain', WORDS, gpu=1), s('CharacterDetailMode', 'Characters', WORDS, gpu=1, cpu=1),
        s('DrawDistanceMode', 'Draw distance', WORDS, gpu=1, cpu=3), s('ResolutionScale', 'Resolution scale', 'Scale_50=50%;Scale_75=75%;Scale_100=100%', gpu=3, role='scale'),
        s('bEnableCameraMotionBlur', 'Motion blur', 'False=Off;True=On', role='blur'), s('bUseVSync', 'V-Sync', 'False=Off;True=On', role='vsync'),
        s('ResolutionSizeX', 'Width', '', role='width'), s('ResolutionSizeY', 'Height', '', role='height')]},
    'mw3': {'format': 'cfg', 'files': ['{game}/players2/config.cfg'], 'settings': [
        s('r_picmip', 'Textures', '3=Low;2=Normal;1=High;0=Extra', vram=2, role='texture'), s('r_aaSamples', 'Anti-aliasing', '1=Off;2=2x;4=4x', gpu=2, vram=1),
        s('sm_enable', 'Shadows', '0=Off;1=On', gpu=2), s('r_ssao', 'Ambient occlusion', '0_Off=Off;1_Low=Low;2_High=High', gpu=2), s('r_dof_enable', 'Depth of field', '0=Off;1=On', gpu=1),
        s('r_texFilterAnisoMax', 'Texture filtering', '1=Off;2=2x;4=4x;8=8x;16=16x', gpu=1), s('r_vsync', 'V-Sync', '0=Off;1=On', role='vsync'), s('r_mode', 'Resolution', '', role='size')]},
    'minecraft': {'format': 'colon', 'files': ['{instance}/options.txt', '{instance}/config/iris.properties|{instance}/config/oculus.properties'], 'settings': [
        s('enableShaders', 'Shader pack', 'false=Off;true=On', gpu=3, vram=2, role='rt', note='Shader packs can cut the frame rate to a fraction.'),
        s('renderDistance', 'Render distance', '6=6 chunks;8=8 chunks;10=10 chunks;12=12 chunks;16=16 chunks;20=20 chunks;24=24 chunks;32=32 chunks', gpu=3, cpu=2, vram=2),
        s('simulationDistance', 'Simulation distance', '5=5 chunks;6=6 chunks;8=8 chunks;10=10 chunks;12=12 chunks;16=16 chunks', cpu=3),
        s('graphicsMode', 'Graphics', '0=Fast;1=Fancy;2=Fabulous', gpu=2, most=1), s('entityDistanceScaling', 'Entity distance', '0.5=50%;0.75=75%;1.0=100%;1.25=125%;1.5=150%;2.0=200%', gpu=1, cpu=2),
        s('renderClouds', 'Clouds', 'false=Off;fast=Fast;true=Fancy', gpu=1), s('particles', 'Particles', '2=Minimal;1=Decreased;0=All', gpu=1, cpu=1), s('entityShadows', 'Entity shadows', 'false=Off;true=On', gpu=1),
        s('biomeBlendRadius', 'Biome blend', '0=Off;1=3x3;2=5x5;3=7x7;4=9x9;5=11x11;6=13x13;7=15x15', cpu=1), s('mipmapLevels', 'Mipmaps', '0=Off;1=1;2=2;3=3;4=4', gpu=0),
        s('enableVsync', 'V-Sync', 'false=Off;true=On', role='vsync'), s('maxFps', 'Frame limit', '', role='cap')]},
}

# ------------------------------------------------------------------ games: Steam number, then what the store page cannot know
LIGHT = {550, 620, 400, 220, 240, 10, 440, 413150, 105600, 1942280, 42680, 322330, 304930, 1145360, 367520, 1030300, 881100}  # made for graphics cards of 15 years ago, or drawn in 2D
FAST = 'fps'  # games where a high frame rate matters more than looks
KNOWN = {
    730: dict(profile='cs2', exe=['cs2'], goal=FAST), 550: dict(profile='l4d2', exe=['left4dead2'], goal=FAST), 620: dict(profile='portal2', exe=['portal2']),
    578080: dict(profile='pubg', exe=['TslGame'], goal=FAST), 1091500: dict(profile='cyberpunk', exe=['Cyberpunk2077']),
    3240220: dict(profile='gta5', exe=['GTA5_Enhanced']), 271590: dict(profile='gta5', exe=['GTA5']), 1174180: dict(profile='rdr2', exe=['RDR2']),
    729040: dict(profile='willow', exe=['BorderlandsGOTY'], docfolder='Borderlands Game of the Year'), 49520: dict(profile='willow', exe=['Borderlands2'], docfolder='Borderlands 2'),
    261640: dict(profile='willow', exe=['BorderlandsPreSequel'], docfolder='Borderlands The Pre-Sequel'), 397540: dict(profile='borderlands3', exe=['Borderlands3']),
    526870: dict(profile='unreal', project='FactoryGame', exe=['FactoryGameSteam-Win64-Shipping', 'FactoryGameEGS-Win64-Shipping']), 1144200: dict(profile='unreal', project='ReadyOrNot', exe=['ReadyOrNotSteam-Win64-Shipping']),
    42680: dict(profile='mw3', exe=['iw5sp']),
    570: dict(goal=FAST, exe=['dota2']), 1172470: dict(goal=FAST, exe=['r5apex', 'r5apex_dx12']), 359550: dict(goal=FAST, exe=['RainbowSix']), 1938090: dict(goal=FAST, exe=['cod']),
    440: dict(goal=FAST), 2767030: dict(goal=FAST, exe=['Marvel-Win64-Shipping']), 1203220: dict(goal=FAST), 2357570: dict(goal=FAST, exe=['Overwatch']), 252490: dict(exe=['RustClient']),
    1245620: dict(exe=['eldenring']), 1086940: dict(exe=['bg3', 'bg3_dx11']), 292030: dict(exe=['witcher3']), 1716740: dict(exe=['Starfield']), 753640: dict(exe=['OuterWilds']), 1942280: dict(exe=['Brotato']),
}
# Anti-cheat, or an online part that has it: their settings are read, never written.
PROTECTED = {730, 550, 578080, 3240220, 271590, 1174180, 42680}
# Address of the server in server/, such as https://notchhud.example.com. Empty while there is none.
COMMUNITY = 'https://notchhud.dreamywizards.com'
IDS = list(KNOWN) + [108600, 1017180, 590830, 346110, 2399830, 221100, 381210, 4000, 413150, 105600, 227300, 270880, 1551360, 2483190, 1966720, 1623730, 553850, 892970, 304930, 251570,
    322330, 230410, 1240440, 377160, 489830, 1151640, 2215430, 1817070, 1817190, 990080, 2050650, 883710, 1593500, 582010, 2246340, 1449850, 236390, 1063730, 218620, 739630, 1364780, 1778820,
    1466860, 281990, 1158310, 289070, 255710, 949230, 394360, 2358720, 2183900, 1145360, 1145350, 367520, 1030300, 1627720, 1938010, 400, 220, 240, 10, 2321470, 3164500, 1282100, 1172380, 1774580,
    552520, 2369390, 1172620, 107410, 1874880, 244210, 805550, 1295660, 1326470, 1284190, 534380, 1196590, 2124490, 2456740, 2322010]
ELSEWHERE = [  # not on Steam, or named after another program: no store page to quote
    dict(name='Call of Duty: Modern Warfare 3 (2011) - Multiplayer', steam=42690, light=True, exe=['iw5mp'], goal=FAST),
    dict(name='VALORANT', exe=['VALORANT-Win64-Shipping'], profile='valorant', protected=True, goal=FAST),
    dict(name='Counter-Strike: Global Offensive', exe=['csgo'], profile='csgo', protected=True, goal=FAST, light=True),
    dict(name='Minecraft', exe=['Minecraft'], profile='minecraft'),
    dict(name='Fortnite', exe=['FortniteClient-Win64-Shipping'], profile='unreal', project='FortniteGame', protected=True, goal=FAST),
]


# ------------------------------------------------------------------ apps
# Programs that are not games but work the graphics card or the processor hard. NotchHUD recognises them by the
# name of their process, shows what matters for their kind, and checks what it measured. Process names and menu
# paths are general knowledge about these programs, not read from them.
KINDS = {  # kind: (name, readings on the notch)
    '3d': ('3D', ['gpu', 'vram', 'cpu', 'fps']),
    'video': ('Video editing', ['gpu', 'vram', 'cpu', 'dec', 'enc']),
    'stream': ('Streaming and recording', ['enc', 'gpu', 'cpu', 'fps']),
    'encode': ('Video converter', ['enc', 'cpu', 'gpu']),
    'photo': ('Photo and drawing', ['gpu', 'vram', 'cpu']),
    'engine': ('Game engine', ['fps', 'gpu', 'vram', 'cpu']),
    'cad': ('CAD', ['fps', 'gpu', 'vram', 'cpu']),
    'ai': ('AI', ['gpu', 'vram', 'cpu']),
    'browser': ('Browser', ['gpu', 'dec', 'cpu', 'ram']),
    'player': ('Video player', ['dec', 'gpu', 'cpu', 'fps']),
    'call': ('Calls and chat', ['enc', 'cpu', 'gpu']),
}
CHROMIUM = 'Settings > System: turn on Use graphics acceleration when available, then start it again.'
APPS = [
    dict(name='Blender', kind='3d', exe=['blender'], tips=['Render on the graphics card: Edit > Preferences > System > Cycles Render Devices (OptiX for GeForce RTX, CUDA for older GeForce, HIP for Radeon, oneAPI for Arc), then Render Properties > Device > GPU Compute.']),
    dict(name='Cinema 4D', kind='3d', exe=['Cinema 4D'], installed=['Maxon Cinema 4D', 'Cinema 4D']),
    dict(name='Autodesk Maya', kind='3d', exe=['maya']),
    dict(name='Autodesk 3ds Max', kind='3d', exe=['3dsmax']),
    dict(name='Houdini', kind='3d', exe=['houdini', 'houdinifx', 'houdinicore']),
    dict(name='ZBrush', kind='3d', exe=['ZBrush'], installed=['Maxon ZBrush', 'ZBrush']),
    dict(name='Adobe Substance 3D Painter', kind='3d', exe=['Adobe Substance 3D Painter']),
    dict(name='Unreal Editor', kind='engine', exe=['UnrealEditor', 'UE4Editor'], installed=[], tips=['Edit > Editor Preferences > General > Performance: turn on Use Less CPU when in Background, so the editor rests while you are in another program.']),
    dict(name='Unity', kind='engine', exe=['Unity'], tips=['Edit > Preferences > General > Interaction Mode: Monitor Refresh Rate or Throttled keeps the editor from drawing as fast as it can.']),
    dict(name='Godot', kind='engine', exe=['Godot*'], installed=[], tips=['Editor > Editor Settings > Interface > Editor: leave Update Continuously off, so the editor only draws when something changes.']),
    dict(name='DaVinci Resolve', kind='video', exe=['Resolve'], tips=['Preferences > System > Memory and GPU > GPU processing mode: CUDA for GeForce, OpenCL for others.', 'For long footage from phones and cameras, make optimised or proxy media: they play back without stutter.']),
    dict(name='Adobe Premiere Pro', kind='video', exe=['Adobe Premiere Pro'], tips=['File > Project Settings > General > Renderer: Mercury Playback Engine GPU Acceleration.', 'Edit > Preferences > Media: turn on hardware accelerated decoding and encoding.']),
    dict(name='Adobe After Effects', kind='video', exe=['AfterFX'], tips=['File > Project Settings > Video Rendering and Effects > Use: Mercury GPU Acceleration.']),
    dict(name='VEGAS Pro', kind='video', exe=['vegas*']),
    dict(name='CapCut', kind='video', exe=['CapCut']),
    dict(name='Shotcut', kind='video', exe=['shotcut']),
    dict(name='Kdenlive', kind='video', exe=['kdenlive']),
    dict(name='OBS Studio', kind='stream', exe=['obs64'], read='obs', note='encoder read from the profile in use', tips=['Encode on the graphics card: Settings > Output > Encoder: NVIDIA NVENC, AMD HW or QuickSync instead of x264.']),
    dict(name='Streamlabs Desktop', kind='stream', exe=['Streamlabs OBS', 'Streamlabs Desktop'], installed=['Streamlabs'], tips=['Encode on the graphics card: Settings > Output > Video Encoder: a hardware encoder (NVENC, AMD or QuickSync) instead of x264.']),
    dict(name='HandBrake', kind='encode', exe=['HandBrake'], tips=['Video > Video Encoder: a hardware encoder (NVEnc, AMD VCE or QSV) is many times faster, at a somewhat larger file for the same quality.']),
    dict(name='Adobe Photoshop', kind='photo', exe=['Photoshop'], tips=['Edit > Preferences > Performance: turn on Use Graphics Processor.']),
    dict(name='Adobe Lightroom Classic', kind='photo', exe=['Lightroom'], tips=['Edit > Preferences > Performance > Use Graphics Processor: Auto.']),
    dict(name='Krita', kind='photo', exe=['krita'], tips=['Settings > Configure Krita > Display: turn on Canvas Graphics Acceleration.']),
    dict(name='GIMP', kind='photo', exe=['gimp*']),
    dict(name='Autodesk Fusion', kind='cad', exe=['Fusion360']),
    dict(name='AutoCAD', kind='cad', exe=['acad']),
    dict(name='SOLIDWORKS', kind='cad', exe=['SLDWORKS']),
    dict(name='FreeCAD', kind='cad', exe=['FreeCAD']),
    dict(name='LM Studio', kind='ai', exe=['LM Studio'], tips=['When loading a model, put as many layers on the graphics card as its memory holds (GPU offload). A model larger than the video memory runs mostly on the processor.']),
    dict(name='Google Chrome', kind='browser', exe=['chrome'], tips=[CHROMIUM]),
    dict(name='Microsoft Edge', kind='browser', exe=['msedge'], tips=['Settings > System and performance: turn on Use graphics acceleration when available, then start it again.']),
    dict(name='Mozilla Firefox', kind='browser', exe=['firefox'], tips=['Settings > General > Performance: untick Use recommended performance settings, then tick Use hardware acceleration when available.']),
    dict(name='Brave', kind='browser', exe=['brave'], tips=[CHROMIUM]),
    dict(name='Opera', kind='browser', exe=['opera'], tips=['Settings > Browser > System: turn on Use hardware acceleration when available.']),
    dict(name='VLC media player', kind='player', exe=['vlc'], tips=['Tools > Preferences > Input / Codecs > Hardware-accelerated decoding: Automatic.']),
    dict(name='mpv', kind='player', exe=['mpv'], installed=[], tips=['Put hwdec=auto in mpv.conf, so the graphics card decodes the video.']),
    dict(name='MPC-HC', kind='player', exe=['mpc-hc64', 'mpc-hc']),
    dict(name='PotPlayer', kind='player', exe=['PotPlayerMini64', 'PotPlayerMini']),
    dict(name='Discord', kind='call', exe=['Discord'], tips=['Settings > Advanced: turn on Hardware Acceleration, so screen sharing and video use the graphics card.']),
    dict(name='Zoom', kind='call', exe=['Zoom']),
    dict(name='Microsoft Teams', kind='call', exe=['ms-teams'], installed=[]),
]


def apps():
    out = []
    for a in sorted(APPS, key=lambda a: a['name'].lower()):
        d = {'name': a['name'], 'kind': a['kind'], 'exe': a['exe'], 'show': KINDS[a['kind']][1]}
        if 'installed' in a and a['installed'] != [a['name']]: d['installed'] = a['installed']
        for k in ('read', 'tips'):
            if a.get(k): d[k] = a[k]
        out.append(d)
    return out


# ------------------------------------------------------------------ how well each one is supported
# Points for what NotchHUD does for a program; the same scale for games and apps, so they can be compared.
POINTS = [('known', 'Recognised by name', 15), ('measured', 'Measured', 25), ('needs', 'Knows what it needs', 10),
          ('read', 'Settings read', 20), ('changed', 'Settings changed for you', 15), ('advice', 'Advice', 15)]


def support(games, app_list):
    rows = []
    for g in games:
        has = {'known': True, 'measured': True, 'needs': bool(g.get('min') or g.get('rec')), 'read': bool(g.get('profile')),
               'changed': bool(g.get('profile')) and not g.get('protected'), 'advice': True}
        notes = []
        if g.get('protected'): notes.append('anti-cheat: read only')
        if g['name'] == 'Minecraft': notes.append('every launcher')
        if g.get('goal') == FAST: notes.append('aims for high FPS')
        if g.get('light'): notes.append('light on hardware')
        rows.append({'name': g['name'], 'kind': 'Game', 'has': has, 'notes': notes, 'steam': g.get('steam', 0)})
    for a in app_list:
        has = {'known': True, 'measured': True, 'needs': False, 'read': bool(a.get('read')), 'changed': False, 'advice': True}
        notes = [KINDS[a['kind']][0]] + (['tips'] if a.get('tips') else []) + [x['note'] for x in APPS if x['name'] == a['name'] and x.get('note')]
        rows.append({'name': a['name'], 'kind': 'App', 'has': has, 'notes': notes, 'steam': 0})
    # An app without tips is checked, but NotchHUD cannot say where in it to change something: 10 of the 15.
    for r in rows: r['rate'] = sum(p for k, _, p in POINTS if r['has'][k]) - (5 if r['kind'] == 'App' and 'tips' not in r['notes'] else 0)
    rows.sort(key=lambda r: (-r['rate'], r['name'].lower()))
    return rows


def write_table(rows, app_list):
    yes = lambda b: 'yes' if b else '–'
    games = [r for r in rows if r['kind'] == 'Game']
    apps_ = [r for r in rows if r['kind'] == 'App']
    avg = lambda v: round(sum(r['rate'] for r in v) / max(1, len(v)))
    kind_of = {a['name']: KINDS[a['kind']][0] for a in app_list}
    def table(v, app):
        head = '| Name | Kind | Support | Measured | Needs | Settings read | Changed for you | Advice | Notes |\n|---|---|---:|---|---|---|---|---|---|\n'
        return head + '\n'.join(
            f"| {r['name']} | {kind_of[r['name']] if app else 'Game'} | {r['rate']}% | {'readings, FPS' if app else 'FPS, frame times'} | {yes(r['has']['needs'])} | {yes(r['has']['read'])} | {yes(r['has']['changed'])} | {'checks, tips' if app and 'tips' in r['notes'] else 'checks' if app else 'after play'} | {', '.join(n for n in r['notes'] if n not in ('tips', kind_of.get(r['name'])))} |"
            for r in v)
    text = f'''# Supported games and apps

NotchHUD knows **{len(games)} games** and **{len(apps_)} apps** by name. Every game is measured, also the ones not listed; apps are measured once they are recognised. *Support* says how much of what NotchHUD can do it does for that program. Games average **{avg(games)}%**, apps **{avg(apps_)}%**.

| What | Points | Games | Apps |
|---|---:|---|---|
''' + '\n'.join(f"| {name} | {p} | {sum(r['has'][k] for r in games)} of {len(games)} | {sum(r['has'][k] for r in apps_)} of {len(apps_)} |" for k, name, p in POINTS) + f'''

- **Recognised by name**: NotchHUD shows the real name and knows what kind of program it is. Apps need *Recognise apps* in Settings, Notch; it is on unless you turn it off.
- **Measured**: for games FPS, 1% and 0.1% low, frame times and stutters. For apps what their kind needs: how busy the graphics card, its video encoder and decoder, the processor and the video memory are because of the app, and FPS while it draws.
- **Knows what it needs**: the graphics card, processor and memory the publisher asks for on the Steam store page.
- **Settings read**: NotchHUD reads the program's own settings file, and recommends better values.
- **Changed for you**: *Apply* in *Games and settings* writes the recommended values, with *Undo*. Never for games with anti-cheat.
- **Advice**: for games, what to change after five minutes of play. For apps, checks of what was measured, such as the processor doing work the graphics card could do, and where in the app to change it. Apps without that last part get 10 of the 15 points.

The table is written by `tools/make-games.py` together with `games.json`, which NotchHUD fetches once a day, so the list grows without a new version. How recommendations for games are made is in [SUPPORTED-GAMES.md](SUPPORTED-GAMES.md).

## Apps

{table(apps_, True)}

## Games

{table(games, False)}

## Something is missing or wrong

Open an issue with the name of the program and, for an app, the name of its process in Task Manager (Details tab). Or add it to `APPS` or `IDS` in `tools/make-games.py`.
'''
    (ROOT / 'docs' / 'SUPPORTED-APPS-AND-GAMES.md').write_text(text, encoding='utf-8', newline='\n')
    # The website shows the same table.
    site = {'points': [{'key': k, 'name': n, 'points': p} for k, n, p in POINTS],
            'rows': [{'name': r['name'], 'kind': kind_of.get(r['name'], 'Game') if r['kind'] == 'App' else 'Game', 'app': r['kind'] == 'App', 'rate': r['rate'],
                      'has': [k for k, _, _ in POINTS if r['has'][k]], 'notes': [n for n in r['notes'] if n not in ('tips', kind_of.get(r['name']))], 'tips': 'tips' in r['notes']} for r in rows]}
    (ROOT / 'server' / 'site' / 'support.js').write_text('// Written by tools/make-games.py: what NotchHUD supports, for the table on the website.\nwindow.SUPPORT = ' + json.dumps(site, ensure_ascii=False, separators=(',', ':')) + ';\n', encoding='utf-8', newline='\n')


def clean(h):
    return html.unescape(re.sub(r'<[^>]+>', '', re.sub(r'<br\s*/?>|</li>|</p>', '\n', h or '')))


def field(text, *names):
    for n in names:
        m = re.search(r'(?im)^\s*' + n + r'\s*:?\*?\s*:?\s*(.+)$', text)
        if m: return re.sub(r'[\s\ufeff]+', ' ', m.group(1).replace('®', '').replace('™', '')).strip()[:220]
    return ''


def fetch(i):
    for k in range(4):
        try:
            r = urllib.request.Request(f'https://store.steampowered.com/api/appdetails?appids={i}&l=english&filters=basic', headers={'User-Agent': 'Mozilla/5.0'})
            d = json.load(urllib.request.urlopen(r, timeout=20))[str(i)]
            if not d['success']: return i, None
            d = d['data']; q = d.get('pc_requirements') or {}
            out = {'name': d['name'], 'type': d['type']}
            for level in ('minimum', 'recommended'):
                t = clean(q.get(level) if isinstance(q, dict) else '')
                out[level] = {'gpu': field(t, 'Graphics', 'Video Card', 'Video'), 'cpu': field(t, 'Processor', 'CPU'), 'ram': field(t, 'Memory', 'RAM')}
            return i, out
        except Exception as e:
            error = e; time.sleep(3 + 4 * k)
    sys.exit(f'{i}: {error}')


def write_doc(games):
    read = [g for g in games if g.get('profile')]
    asked = [g for g in games if g.get('min') or g.get('rec')]
    plain = [g for g in games if not g.get('profile') and not (g.get('min') or g.get('rec'))]
    rows = lambda v: '\n'.join(f"| {g['name']} | {', '.join(s['name'] for s in PROFILES[g['profile']]['settings'][:6])} and {max(0, len(PROFILES[g['profile']]['settings']) - 6)} more |" for g in v)
    text = f'''# Supported games

NotchHUD measures every game, and knows the **{len(games)}** below by name. For **{len(asked)}** it has what the publisher asks for, and for **{len(read)}** it reads the settings and recommends better ones. The list grows without a new version: NotchHUD fetches `games.json` from this repository once a day. Apps such as Blender, OBS Studio and DaVinci Resolve, and a table of how well each game and app is supported, are in [SUPPORTED-APPS-AND-GAMES.md](SUPPORTED-APPS-AND-GAMES.md).

## Settings are read

| Game | Settings |
|---|---|
{rows(read)}

Minecraft: Java Edition covers every instance of the official launcher, CurseForge, Modrinth and Prism. A game that is not in the list, but keeps the usual settings file of the Unreal Engine, is read as well.

NotchHUD changes a file only when you press *Apply* in *Games and settings*, keeps a copy of it, and puts it back with *Undo*. It never writes to the files of games with anti-cheat: {', '.join(g['name'] for g in read if g.get('protected'))}. A few settings of Cyberpunk 2077 (upscaling, V-Sync) can only be changed in the game's menu.

## Requirements are known

{', '.join(g['name'] for g in asked if not g.get('profile'))}.

Without published requirements in the list: {', '.join(g['name'] for g in plain)}. These get their advice once you have played.

## How a recommendation is made

1. **Before you play**, from the graphics card and memory the publisher recommends on the Steam store page, compared with yours. This is an estimate, and NotchHUD says so. It uses a rough table of how strong graphics cards are: general knowledge in coarse steps, not a benchmark.
2. **After five minutes of play**, from your own sessions: the average FPS, whether the graphics card, the processor or a cap was the limit, and how full the video memory was. Only sessions with the present graphics card, processor and settings count.
3. **What to change** follows from the limit. When the graphics card is the limit, the settings that cost it the most go down one or two steps. When the processor is, those that cost processor time do. Textures go down only when video memory is full. With plenty of FPS to spare, settings go up.
4. **After you change something**, the next session shows what it did, in *Games and settings* and under *Did it help?*.

How much a setting costs is general knowledge about games, in steps from 0 to 3, not measured per game.

## A game is missing or wrong

Open an issue with the name of the game and, if you know it, the place of its settings file. Or change `tools/make-games.py`, which writes `games.json` and this page.
'''
    (ROOT / 'docs' / 'SUPPORTED-GAMES.md').write_text(text, encoding='utf-8', newline='\n')


def write_names(games):
    """The names as the app sends them (Name in Community.cs). The website shows no others."""
    names = [re.sub(r'\s+', ' ', re.sub(r"[^\w .,:;'&!?()+\-/@™®·°\[\]]", ' ', g['name'])).strip()[:80].strip() for g in games]
    (ROOT / 'server' / 'games.txt').write_text('\n'.join(names) + '\n', encoding='utf-8', newline='\n')


def main():
    ids = list(dict.fromkeys(IDS))
    have = {}
    old = json.loads((ROOT / 'games.json').read_text(encoding='utf-8'))
    if sys.argv[1:] == ['--keep']:  # the requirements already in games.json, without asking Steam again
        have = {g['steam']: {'name': g['name'], 'type': 'game', 'minimum': g.get('min', {}), 'recommended': g.get('rec', {})} for g in old['games'] if g.get('steam')}
    elif len(sys.argv) > 1: have = {int(k): v for k, v in json.load(open(sys.argv[1], encoding='utf-8')).items()}
    missing = [i for i in ids if i not in have]
    with concurrent.futures.ThreadPoolExecutor(3) as ex: have.update(ex.map(fetch, missing))
    games = []
    for i in ids:
        d = have.get(i)
        if not d: print('no store page:', i); continue
        g = {'name': re.sub(r' +', ' ', re.sub('[®™©]', '', d['name'])).strip(), 'steam': i, **KNOWN.get(i, {})}
        if i in LIGHT: g['light'] = True
        if i in PROTECTED: g['protected'] = True
        for short, level in (('min', 'minimum'), ('rec', 'recommended')):
            q = {k: v.replace('®', '').replace('™', '').replace('\ufeff', '') for k, v in d[level].items() if v and k != 'disk'}
            if q: g[short] = q
        games.append(g)
    games += ELSEWHERE
    games.sort(key=lambda g: g['name'].lower())
    # The app only takes a list with a later date than its own, so a second list on one day gets the next day's.
    day = max(datetime.date.today(), datetime.date.fromisoformat(old['updated']) + datetime.timedelta(days=1))
    out = {'updated': day.isoformat(), 'community': COMMUNITY,
           'about': "What NotchHUD knows about games. 'min' and 'rec' are the publisher's own words from the Steam store page. 'power' is a rough strength of graphics cards, GeForce GTX 1060 6 GB = 100: general knowledge in coarse steps, not a benchmark. Written by tools/make-games.py; change it there.",
           'power': power_table(), 'profiles': PROFILES, 'games': games, 'apps': apps()}
    def lines(v): return '[\n' + ',\n'.join('    ' + json.dumps(x, ensure_ascii=False) for x in v) + '\n  ]'
    prof = '{\n' + ',\n'.join(f'    {json.dumps(k)}: {{ "format": {json.dumps(p["format"])}, "files": {json.dumps(p["files"])}, "settings": [\n' + ',\n'.join('      ' + json.dumps(x, ensure_ascii=False) for x in p['settings']) + ' ] }' for k, p in PROFILES.items()) + '\n  }'
    text = '{\n' + f'  "updated": {json.dumps(out["updated"])},\n  "community": {json.dumps(COMMUNITY)},\n  "about": {json.dumps(out["about"])},\n  "power": {lines(out["power"])},\n  "profiles": {prof},\n  "games": {lines(games)},\n  "apps": {lines(out["apps"])}\n}}\n'
    assert json.loads(text) == out
    write_table(support(games, out['apps']), out['apps'])
    if {**old, 'updated': ''} == {**out, 'updated': ''}: return print('nothing new, the list stays as it is')
    (ROOT / 'games.json').write_text(text, encoding='utf-8', newline='\n')
    write_doc(games)
    write_names(games)
    print(len(games), 'games,', len(out['apps']), 'apps,', len(out['power']), 'graphics cards,', len(PROFILES), 'settings formats,', len(text) // 1024, 'KB')


if __name__ == '__main__': main()
