; Inno Setup script for NotchHUD. Built by build-release.ps1:
;   NotchHUD.exe --setup-art <art folder> assets\NotchHUD-256.png
;   ISCC.exe /DMyVersion=1.2.0 /DSourceDir=<self-contained publish folder> /DArtDir=<art folder> /DOutputDir=<dist> installer\NotchHUD.iss
;
; On a new install it also asks how NotchHUD should look, what it may do and whether it may help improve
; NotchHUD. The answers go to %LOCALAPPDATA%\NotchHUD\setup.json, which NotchHUD takes over at its next start
; (Config.FromSetup). An update over an earlier install asks none of it, except Help improve when that was
; never answered. Saved as UTF-8 with a byte order mark, for the Turkish, German and Spanish texts.

#ifndef MyVersion
  #define MyVersion "0.0.0"
#endif
#ifndef SourceDir
  #error SourceDir must point at the self-contained publish folder
#endif
#ifndef ArtDir
  #error ArtDir must point at the pictures made by NotchHUD.exe --setup-art
#endif
#ifndef OutputDir
  #define OutputDir "..\dist"
#endif

#define Side(p) ArtDir + "\side-" + p + ".png"
#define Corner(p) ArtDir + "\corner-" + p + ".png"

[Setup]
AppId={{6B0F3E7A-2C4D-4E7B-9A51-3D2F8C1E9B40}
AppName=NotchHUD
AppVersion={#MyVersion}
AppVerName=NotchHUD {#MyVersion}
AppPublisher=cagatay-softgineer
AppPublisherURL=https://notchhud.dreamywizards.com
AppComments=Free gaming overlay: FPS, temperatures and the reason a game stutters
AppContact=https://github.com/cagatay-softgineer/NotchHUD/issues
AppSupportURL=https://github.com/cagatay-softgineer/NotchHUD/issues
AppUpdatesURL=https://github.com/cagatay-softgineer/NotchHUD/releases
DefaultDirName={autopf}\NotchHUD
DefaultGroupName=NotchHUD
DisableProgramGroupPage=yes
DisableWelcomePage=no
LicenseFile=..\LICENSE
#ifdef TryPages
; Only for looking at the pages without administrator rights (ISCC /DTryPages). Never released this way.
PrivilegesRequired=lowest
#else
PrivilegesRequired=admin
#endif
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
OutputDir={#OutputDir}
OutputBaseFilename=NotchHUD-{#MyVersion}-setup
Compression=lzma2/max
SolidCompression=yes
; The colours of NotchHUD's own windows: always dark, no lines between the parts.
WizardStyle=modern dark hidebevels
WizardBackColor=#111114
WizardSizePercent=120,130
WizardImageFile={#Side("100")},{#Side("125")},{#Side("150")},{#Side("175")},{#Side("200")},{#Side("250")}
WizardSmallImageFile={#Corner("100")},{#Corner("125")},{#Corner("150")},{#Corner("175")},{#Corner("200")},{#Corner("250")}
ShowLanguageDialog=auto
SetupIconFile=..\assets\NotchHUD.ico
UninstallDisplayIcon={app}\NotchHUD.exe
UninstallDisplayName=NotchHUD
VersionInfoVersion={#MyVersion}
VersionInfoDescription=NotchHUD setup
VersionInfoProductName=NotchHUD
VersionInfoCompany=cagatay-softgineer
CloseApplications=no

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"
Name: "turkish"; MessagesFile: "compiler:Languages\Turkish.isl"
Name: "german"; MessagesFile: "compiler:Languages\German.isl"
Name: "spanish"; MessagesFile: "compiler:Languages\Spanish.isl"

[Messages]
english.WelcomeLabel2=This will install [name/ver]: the notch at the top of your screen with FPS, temperatures and alerts while you play.%n%nBefore anything is installed you choose how it looks, what it may do and whether it may help improve NotchHUD. Nothing is sent unless you say so.
turkish.WelcomeLabel2=[name/ver] kurulacak: oynarken ekranınızın üstünde FPS, sıcaklık ve uyarıları gösteren çentik.%n%nKurulumdan önce nasıl görüneceğini, neler yapabileceğini ve NotchHUD'u geliştirmeye yardım edip etmeyeceğini seçersiniz. Siz izin vermedikçe hiçbir şey gönderilmez.
german.WelcomeLabel2=[name/ver] wird installiert: die Notch oben am Bildschirm mit FPS, Temperaturen und Meldungen beim Spielen.%n%nBevor etwas installiert wird, wählen Sie, wie sie aussieht, was sie tun darf und ob sie helfen darf, NotchHUD zu verbessern. Ohne Ihr Ja wird nichts gesendet.
spanish.WelcomeLabel2=Se instalará [name/ver]: el notch en la parte de arriba de la pantalla con FPS, temperaturas y avisos mientras juegas.%n%nAntes de instalar nada eliges cómo se ve, qué puede hacer y si puede ayudar a mejorar NotchHUD. No se envía nada si no lo dices tú.

[CustomMessages]
english.GroupShortcuts=Shortcuts:
english.GroupStartup=Startup:
english.GroupSensors=Sensors:
english.TaskDesktop=Create a &desktop shortcut
english.TaskAutostart=Start NotchHUD when I sign in
english.TaskPawnio=Install the PawnIO sensor driver (needed for CPU temperature)
english.StartNow=Start NotchHUD now
english.PawnioStatus=Installing the PawnIO sensor driver...
english.LookCaption=Choose a look
english.LookDesc=How the notch looks and where it sits. You can change both at any time in Settings, Appearance.
english.ThemeLabel=Theme
english.PositionLabel=Position on the screen
english.PosLeft=Left
english.PosCenter=Center
english.PosRight=Right
english.PlayCaption=While you play
english.PlayDesc=What NotchHUD may do while a game runs. All of it can be changed later in Settings.
english.OptimizerName=Auto-optimizer: calm background apps while you play
english.OptimizerNote=The game gets a high priority, browsers and launchers go into Windows efficiency mode. Nothing is closed, and everything is put back when the game closes.
english.RecordName=Record sessions for the stutter replay (the last 20, on this PC only)
english.RecordNote=Second by second, so a stutter can be played back and explained.
english.LearnName=Learn from earlier sessions: what is normal, which alerts are right
english.LearnNote=Fewer false alarms after a few sessions of each game.
english.AppsName=Recognise apps such as Blender, OBS Studio and DaVinci Resolve
english.AppsNote=And show what matters for each of them, not only FPS.
english.AlertsCaption=Alerts and online
english.AlertsDesc=When NotchHUD speaks up, and what it may look up on the internet.
english.AlertsGroup=ALERTS
english.OnlineGroup=ONLINE
english.HealthName=Hardware health: throttling and failing parts
english.EventName=Windows errors: crashes, disk, driver, hardware faults
english.NetName=Network lag alerts (ping and packet loss)
english.WeekName=Weekly report on the first day of a new week
english.UpdatesName=Check GitHub for updates
english.UpdatesNote=Every few hours it asks GitHub which version is the newest. Updates are only installed when you say so.
english.LyricsName=Lyrics in the Cockpit and on the phone
english.LyricsNote=The line before, the one sung now and the next. Sends the song's title and artist to lrclib.net to find them.
english.ImproveCaption=Help improve NotchHUD
english.ImproveDesc=What it is for: parts and sensors NotchHUD does not know yet, better advice on settings, and fewer false warnings.
english.ImproveHead=May this PC send measurements to NotchHUD's developer?
english.ImproveSent=Sent, once a day at most: your processor and graphics card with their limits and silent sensors, memory size, graphics driver, versions of Windows and NotchHUD, benchmark scores, how often warnings were right, and for games in NotchHUD's list a summary with FPS, hours, stutters, temperatures, clock, resolution, quality and what the limit was.
english.ImproveNever=Never sent: your name, files, other programs, or when you played. It is kept under a random number, without your internet address.
english.ImproveYes=Yes, send measurements to help
english.ImproveNames=Also name games and apps NotchHUD doesn't know yet
english.ImproveNamesNote=Only games from Steam or Epic, by their store name, and apps signed by their publisher, by product and publisher. Programs without either are never named. So that support for them can be added.
english.ImproveLink=Read exactly what is sent, and how to delete it
english.MemoLook=Look:
english.MemoOn=Turned on:
english.MemoOff=Left off:
english.MemoImprove=Help improve NotchHUD

turkish.GroupShortcuts=Kısayollar:
turkish.GroupStartup=Başlangıç:
turkish.GroupSensors=Sensörler:
turkish.TaskDesktop=&Masaüstü kısayolu oluştur
turkish.TaskAutostart=Oturum açtığımda NotchHUD'u başlat
turkish.TaskPawnio=PawnIO sensör sürücüsünü kur (işlemci sıcaklığı için gerekli)
turkish.StartNow=NotchHUD'u şimdi başlat
turkish.PawnioStatus=PawnIO sensör sürücüsü kuruluyor...
turkish.LookCaption=Görünümü seçin
turkish.LookDesc=Çentiğin nasıl görüneceği ve nerede duracağı. İkisini de istediğiniz zaman Ayarlar, Görünüm'den değiştirebilirsiniz.
turkish.ThemeLabel=Tema
turkish.PositionLabel=Ekrandaki konumu
turkish.PosLeft=Sol
turkish.PosCenter=Orta
turkish.PosRight=Sağ
turkish.PlayCaption=Oynarken
turkish.PlayDesc=Bir oyun açıkken NotchHUD'un neler yapabileceği. Hepsi daha sonra Ayarlar'dan değiştirilebilir.
turkish.OptimizerName=Otomatik iyileştirici: oynarken arka plan uygulamalarını sakinleştir
turkish.OptimizerNote=Oyun yüksek öncelik alır, tarayıcılar ve başlatıcılar Windows verimlilik moduna geçer. Hiçbir şey kapatılmaz ve oyun kapanınca her şey eski haline döner.
turkish.RecordName=Takılma tekrarı için oturumları kaydet (son 20, yalnız bu bilgisayarda)
turkish.RecordNote=Saniye saniye, böylece bir takılma yeniden oynatılıp açıklanabilir.
turkish.LearnName=Önceki oturumlardan öğren: ne normal, hangi uyarılar doğru
turkish.LearnNote=Her oyunda birkaç oturumdan sonra daha az yanlış alarm.
turkish.AppsName=Blender, OBS Studio ve DaVinci Resolve gibi uygulamaları tanı
turkish.AppsNote=Ve her biri için yalnız FPS'i değil, önemli olanı göster.
turkish.AlertsCaption=Uyarılar ve internet
turkish.AlertsDesc=NotchHUD'un ne zaman uyaracağı ve internette neye bakabileceği.
turkish.AlertsGroup=UYARILAR
turkish.OnlineGroup=İNTERNET
turkish.HealthName=Donanım sağlığı: hız düşürme ve bozulan parçalar
turkish.EventName=Windows hataları: çökmeler, disk, sürücü, donanım arızaları
turkish.NetName=Ağ gecikmesi uyarıları (ping ve paket kaybı)
turkish.WeekName=Yeni haftanın ilk günü haftalık rapor
turkish.UpdatesName=Güncellemeler için GitHub'a bak
turkish.UpdatesNote=Birkaç saatte bir GitHub'a en yeni sürümün hangisi olduğunu sorar. Güncellemeler yalnız siz isteyince kurulur.
turkish.LyricsName=Cockpit’te ve telefonda şarkı sözleri
turkish.LyricsNote=Önceki satır, şu an söylenen ve sonraki. Sözleri bulmak için şarkının adını ve sanatçısını lrclib.net'e gönderir.
turkish.ImproveCaption=NotchHUD'u geliştirmeye yardım edin
turkish.ImproveDesc=Ne işe yarar: NotchHUD'un henüz tanımadığı parçalar ve sensörler, daha iyi ayar önerileri ve daha az yanlış uyarı.
turkish.ImproveHead=Bu bilgisayar NotchHUD'un geliştiricisine ölçüm gönderebilir mi?
turkish.ImproveSent=Gönderilenler (günde en fazla bir kez): sınırları ve veri vermeyen sensörleriyle işlemciniz ve ekran kartınız, bellek boyutu, ekran kartı sürücüsü, Windows ve NotchHUD sürümleri, test puanları, uyarıların ne sıklıkla doğru çıktığı ve NotchHUD listesindeki oyunlar için bir özet: FPS, saat, takılmalar, sıcaklıklar, saat hızı, çözünürlük, kalite ve neyin sınırladığı.
turkish.ImproveNever=Asla gönderilmeyenler: adınız, dosyalarınız, diğer programlar veya ne zaman oynadığınız. Rastgele bir numara altında, internet adresiniz olmadan saklanır.
turkish.ImproveYes=Evet, ölçüm göndererek yardım et
turkish.ImproveNames=NotchHUD'un henüz tanımadığı oyun ve uygulamaların adlarını da gönder
turkish.ImproveNamesNote=Yalnızca Steam veya Epic oyunları mağazadaki adlarıyla, yayıncısınca imzalanmış uygulamalar da ürün ve yayıncı adıyla gönderilir. İkisi de olmayan programların adı asla gönderilmez. Böylece onlara destek eklenebilir.
turkish.ImproveLink=Tam olarak neyin gönderildiğini ve nasıl silineceğini okuyun
turkish.MemoLook=Görünüm:
turkish.MemoOn=Açık:
turkish.MemoOff=Kapalı:
turkish.MemoImprove=NotchHUD'u geliştirmeye yardım

german.GroupShortcuts=Verknüpfungen:
german.GroupStartup=Start:
german.GroupSensors=Sensoren:
german.TaskDesktop=&Desktop-Verknüpfung erstellen
german.TaskAutostart=NotchHUD bei der Anmeldung starten
german.TaskPawnio=Sensortreiber PawnIO installieren (für die CPU-Temperatur nötig)
german.StartNow=NotchHUD jetzt starten
german.PawnioStatus=Sensortreiber PawnIO wird installiert...
german.LookCaption=Aussehen wählen
german.LookDesc=Wie die Notch aussieht und wo sie sitzt. Beides lässt sich jederzeit unter Einstellungen, Aussehen ändern.
german.ThemeLabel=Design
german.PositionLabel=Position auf dem Bildschirm
german.PosLeft=Links
german.PosCenter=Mitte
german.PosRight=Rechts
german.PlayCaption=Beim Spielen
german.PlayDesc=Was NotchHUD tun darf, während ein Spiel läuft. Alles lässt sich später in den Einstellungen ändern.
german.OptimizerName=Auto-Optimierer: Hintergrund-Apps beim Spielen beruhigen
german.OptimizerNote=Das Spiel bekommt hohe Priorität, Browser und Launcher gehen in den Effizienzmodus von Windows. Nichts wird geschlossen, und alles wird zurückgesetzt, wenn das Spiel endet.
german.RecordName=Sitzungen für die Ruckler-Wiedergabe aufzeichnen (die letzten 20, nur auf diesem PC)
german.RecordNote=Sekunde für Sekunde, damit sich ein Ruckler abspielen und erklären lässt.
german.LearnName=Aus früheren Sitzungen lernen: was normal ist, welche Meldungen stimmen
german.LearnNote=Weniger Fehlalarme nach ein paar Sitzungen pro Spiel.
german.AppsName=Apps wie Blender, OBS Studio und DaVinci Resolve erkennen
german.AppsNote=Und für jede zeigen, worauf es ankommt, nicht nur FPS.
german.AlertsCaption=Meldungen und Internet
german.AlertsDesc=Wann NotchHUD sich meldet und was es im Internet nachsehen darf.
german.AlertsGroup=MELDUNGEN
german.OnlineGroup=INTERNET
german.HealthName=Zustand der Hardware: Drosselung und defekte Teile
german.EventName=Windows-Fehler: Abstürze, Laufwerk, Treiber, Hardware
german.NetName=Meldungen bei Netzwerkproblemen (Ping und Paketverlust)
german.WeekName=Wochenbericht am ersten Tag einer neuen Woche
german.UpdatesName=Auf GitHub nach Updates sehen
german.UpdatesNote=Alle paar Stunden fragt es GitHub, welche Version die neueste ist. Updates werden nur installiert, wenn Sie es wollen.
german.LyricsName=Liedtext im Cockpit und auf dem Handy
german.LyricsNote=Die Zeile davor, die gerade gesungene und die nächste. Sendet Titel und Interpret des Lieds an lrclib.net, um den Text zu finden.
german.ImproveCaption=Helfen, NotchHUD zu verbessern
german.ImproveDesc=Wozu: Teile und Sensoren, die NotchHUD noch nicht kennt, bessere Tipps zu Einstellungen und weniger falsche Warnungen.
german.ImproveHead=Darf dieser PC Messwerte an den Entwickler von NotchHUD senden?
german.ImproveSent=Gesendet, höchstens einmal am Tag: Prozessor und Grafikkarte mit ihren Grenzwerten und stummen Sensoren, Speichergröße, Grafiktreiber, Versionen von Windows und NotchHUD, Benchmark-Punkte, wie oft Warnungen richtig waren, und für Spiele aus NotchHUDs Liste eine Übersicht mit FPS, Stunden, Rucklern, Temperaturen, Takt, Auflösung, Qualität und dem begrenzenden Teil.
german.ImproveNever=Nie gesendet: Ihr Name, Dateien, andere Programme oder wann Sie gespielt haben. Es liegt unter einer Zufallsnummer, ohne Ihre Internetadresse.
german.ImproveYes=Ja, Messwerte senden und helfen
german.ImproveNames=Auch Spiele und Apps nennen, die NotchHUD noch nicht kennt
german.ImproveNamesNote=Nur Spiele von Steam oder Epic mit ihrem Namen im Store und Apps, die ihr Herausgeber signiert hat, mit Produkt und Herausgeber. Programme ohne beides werden nie genannt. Damit sie unterstützt werden können.
german.ImproveLink=Genau nachlesen, was gesendet wird und wie man es löscht
german.MemoLook=Aussehen:
german.MemoOn=Eingeschaltet:
german.MemoOff=Ausgeschaltet:
german.MemoImprove=Helfen, NotchHUD zu verbessern

spanish.GroupShortcuts=Accesos directos:
spanish.GroupStartup=Inicio:
spanish.GroupSensors=Sensores:
spanish.TaskDesktop=Crear un acceso directo en el &escritorio
spanish.TaskAutostart=Iniciar NotchHUD al iniciar sesión
spanish.TaskPawnio=Instalar el controlador de sensores PawnIO (necesario para la temperatura de la CPU)
spanish.StartNow=Iniciar NotchHUD ahora
spanish.PawnioStatus=Instalando el controlador de sensores PawnIO...
spanish.LookCaption=Elige un aspecto
spanish.LookDesc=Cómo se ve el notch y dónde se coloca. Puedes cambiar las dos cosas cuando quieras en Ajustes, Apariencia.
spanish.ThemeLabel=Tema
spanish.PositionLabel=Posición en la pantalla
spanish.PosLeft=Izquierda
spanish.PosCenter=Centro
spanish.PosRight=Derecha
spanish.PlayCaption=Mientras juegas
spanish.PlayDesc=Lo que NotchHUD puede hacer mientras hay un juego abierto. Todo se puede cambiar después en Ajustes.
spanish.OptimizerName=Optimizador automático: calma las apps de fondo mientras juegas
spanish.OptimizerNote=El juego recibe prioridad alta y los navegadores y launchers pasan al modo de eficiencia de Windows. No se cierra nada, y todo vuelve a su estado al cerrar el juego.
spanish.RecordName=Grabar sesiones para la repetición de tirones (las últimas 20, solo en este PC)
spanish.RecordNote=Segundo a segundo, para poder repetir y explicar un tirón.
spanish.LearnName=Aprender de sesiones anteriores: qué es normal, qué avisos aciertan
spanish.LearnNote=Menos falsas alarmas tras unas cuantas sesiones de cada juego.
spanish.AppsName=Reconocer apps como Blender, OBS Studio y DaVinci Resolve
spanish.AppsNote=Y mostrar lo que importa en cada una, no solo los FPS.
spanish.AlertsCaption=Avisos e internet
spanish.AlertsDesc=Cuándo avisa NotchHUD y qué puede consultar en internet.
spanish.AlertsGroup=AVISOS
spanish.OnlineGroup=INTERNET
spanish.HealthName=Salud del hardware: ralentización y piezas que fallan
spanish.EventName=Errores de Windows: fallos, disco, controlador, hardware
spanish.NetName=Avisos de red (ping y pérdida de paquetes)
spanish.WeekName=Informe semanal el primer día de una semana nueva
spanish.UpdatesName=Buscar actualizaciones en GitHub
spanish.UpdatesNote=Cada pocas horas pregunta a GitHub cuál es la versión más nueva. Las actualizaciones solo se instalan cuando tú lo dices.
spanish.LyricsName=Letra en el Cockpit y en el móvil
spanish.LyricsNote=La línea anterior, la que se canta ahora y la siguiente. Envía el título y el artista de la canción a lrclib.net para encontrar la letra.
spanish.ImproveCaption=Ayuda a mejorar NotchHUD
spanish.ImproveDesc=Para qué sirve: piezas y sensores que NotchHUD aún no conoce, mejores consejos de ajustes y menos avisos falsos.
spanish.ImproveHead=¿Puede este PC enviar mediciones a quien desarrolla NotchHUD?
spanish.ImproveSent=Se envía, como mucho una vez al día: tu procesador y tarjeta gráfica con sus límites y los sensores que no dan nada, la memoria, el controlador gráfico, las versiones de Windows y NotchHUD, los puntos de la prueba, cuántas veces acertaron los avisos y, de los juegos de la lista de NotchHUD, un resumen con FPS, horas, tirones, temperaturas, frecuencia, resolución, calidad y qué limitaba.
spanish.ImproveNever=Nunca se envía: tu nombre, archivos, otros programas ni cuándo jugaste. Se guarda con un número aleatorio, sin tu dirección de internet.
spanish.ImproveYes=Sí, enviar mediciones para ayudar
spanish.ImproveNames=Nombrar también los juegos y apps que NotchHUD aún no conoce
spanish.ImproveNamesNote=Solo juegos de Steam o Epic, con su nombre en la tienda, y apps firmadas por su editor, con el producto y el editor. Los programas sin ninguna de las dos cosas nunca se nombran. Así se les puede dar soporte.
spanish.ImproveLink=Lee exactamente qué se envía y cómo borrarlo
spanish.MemoLook=Aspecto:
spanish.MemoOn=Activado:
spanish.MemoOff=Desactivado:
spanish.MemoImprove=Ayudar a mejorar NotchHUD

; Theme names, and what each theme looks like in every language (About<name>).
#include ArtDir + "\themes.iss"

[Tasks]
Name: "desktopicon"; Description: "{cm:TaskDesktop}"; GroupDescription: "{cm:GroupShortcuts}"; Flags: unchecked
Name: "autostart"; Description: "{cm:TaskAutostart}"; GroupDescription: "{cm:GroupStartup}"
Name: "pawnio"; Description: "{cm:TaskPawnio}"; GroupDescription: "{cm:GroupSensors}"; Check: not PawnIOInstalled

[Files]
Source: "{#SourceDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "..\LICENSE"; DestDir: "{app}"; DestName: "LICENSE.txt"; Flags: ignoreversion
Source: "..\README.md"; DestDir: "{app}"; Flags: ignoreversion
; Official signed PawnIO setup (https://pawnio.eu), downloaded and hash-checked by build-release.ps1.
Source: "redist\PawnIO_setup.exe"; DestDir: "{tmp}"; Flags: deleteafterinstall; Tasks: pawnio
; One picture per theme for the Look page, taken out only when shown.
Source: "{#ArtDir}\theme-*.png"; Flags: dontcopy

[Icons]
Name: "{autoprograms}\NotchHUD"; Filename: "{app}\NotchHUD.exe"
Name: "{autodesktop}\NotchHUD"; Filename: "{app}\NotchHUD.exe"; Tasks: desktopicon

[Run]
; Same scheduled task NotchHUD's own "Start with Windows" setting creates (runs elevated at sign-in, no UAC prompt).
Filename: "{sys}\schtasks.exe"; Parameters: "/Create /TN ""NotchHUD"" /TR ""\""{app}\NotchHUD.exe\"""" /SC ONLOGON /RL HIGHEST /F"; Flags: runhidden; Tasks: autostart
Filename: "{tmp}\PawnIO_setup.exe"; Parameters: "-install -silent"; StatusMsg: "{cm:PawnioStatus}"; Flags: waituntilterminated; Tasks: pawnio
; NotchHUD requires admin, so it must inherit setup's elevated token. Without runascurrentuser a
; postinstall entry runs as the original, non-elevated user and Windows refuses to start it.
Filename: "{app}\NotchHUD.exe"; Description: "{cm:StartNow}"; Flags: nowait postinstall skipifsilent runascurrentuser

[UninstallRun]
Filename: "{sys}\schtasks.exe"; Parameters: "/Delete /TN ""NotchHUD"" /F"; Flags: runhidden; RunOnceId: "RemoveTask"
Filename: "{sys}\taskkill.exe"; Parameters: "/IM NotchHUD.exe /F"; Flags: runhidden; RunOnceId: "StopApp"
Filename: "{sys}\netsh.exe"; Parameters: "advfirewall firewall delete rule name=""NotchHUD phone view"""; Flags: runhidden; RunOnceId: "RemoveFirewallRule"

[UninstallDelete]
; Where updates are unpacked. Settings and history in the user's folder stay.
Type: filesandordirs; Name: "{commonappdata}\NotchHUD"

[Code]
const
  PrivacyUrl = 'https://github.com/cagatay-softgineer/NotchHUD/wiki/Data-and-Privacy';
  ThemeList = '{#ThemeList}';

type
  TChoice = record
    Key: String;      // the setting in NotchHUD's config
    Name: String;     // custom message with its name
    Box: TNewCheckBox;
  end;

var
  LookPage, PlayPage, AlertsPage, ImprovePage: TWizardPage;
  ThemeBox: TNewComboBox;
  ThemePicture: TBitmapImage;
  ThemeAbout: TNewStaticText;
  PosLeft, PosCenter, PosRight: TNewRadioButton;
  Choices: array of TChoice;
  ImproveYes, ImproveNames: TNewCheckBox;
  ImproveNamesNote: TNewStaticText;
  Themes: TArrayOfString;
  FirstInstall, AskImprove: Boolean;

// Ask a running NotchHUD to quit (it saves the current session), then make sure it is gone.
procedure StopNotchHUD();
var
  ResultCode, I: Integer;
begin
  SaveStringToFile(ExpandConstant('{localappdata}\NotchHUD\command.txt'), 'quit', False);
  for I := 1 to 20 do
  begin
    Sleep(250);
    Exec(ExpandConstant('{cmd}'), ExpandConstant('/C {sys}\tasklist.exe /FI "IMAGENAME eq NotchHUD.exe" | {sys}\find.exe /I "NotchHUD.exe" >nul'), ExpandConstant('{sys}'), SW_HIDE, ewWaitUntilTerminated, ResultCode);
    if ResultCode <> 0 then Exit;
  end;
  Exec(ExpandConstant('{sys}\taskkill.exe'), '/IM NotchHUD.exe /F', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
end;

// PawnIO is the driver the sensor library uses to read CPU temperature.
function PawnIOInstalled(): Boolean;
begin
  Result := RegKeyExists(HKLM, 'SYSTEM\CurrentControlSet\Services\PawnIO');
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  StopNotchHUD();
  Result := '';
end;

{ ---- Building the pages ---- }

function Dim(): Integer;
begin
  Result := $B0A6A6; // NotchHUD's dim text, (166,166,176), as BGR
end;

// A text that wraps to the width of the page. Dim texts are grey, like the notes under NotchHUD's settings.
function Words(Page: TWizardPage; const Text: String; Left, Top: Integer; IsDim, Bold: Boolean): TNewStaticText;
begin
  Result := TNewStaticText.Create(Page);
  Result.Parent := Page.Surface;
  Result.AutoSize := False;
  Result.WordWrap := True;
  Result.Left := Left;
  Result.Top := Top;
  Result.Width := Page.SurfaceWidth - Left;
  Result.Caption := Text;
  if IsDim then
  begin
    Result.StyleElements := Result.StyleElements - [seFont];
    Result.Font.Color := Dim();
  end;
  if Bold then Result.Font.Style := [fsBold];
  Result.AdjustHeight();
end;

function Group(Page: TWizardPage; const Text: String; Top: Integer): Integer;
var
  T: TNewStaticText;
begin
  T := Words(Page, Text, 0, Top, True, True);
  T.Font.Size := T.Font.Size - 1;
  T.AdjustHeight();
  Result := T.Top + T.Height + ScaleY(4);
end;

// A setting as a tick with its note under it. Returns where the next one goes.
function Choice(Page: TWizardPage; const Key, Name, Note: String; On: Boolean; Top: Integer): Integer;
var
  I: Integer;
  T: TNewStaticText;
begin
  I := GetArrayLength(Choices);
  SetArrayLength(Choices, I + 1);
  Choices[I].Key := Key;
  Choices[I].Name := Name;
  Choices[I].Box := TNewCheckBox.Create(Page);
  Choices[I].Box.Parent := Page.Surface;
  Choices[I].Box.Left := 0;
  Choices[I].Box.Top := Top;
  Choices[I].Box.Width := Page.SurfaceWidth;
  Choices[I].Box.Height := ScaleY(18);
  Choices[I].Box.Caption := CustomMessage(Name);
  Choices[I].Box.Checked := On;
  Result := Top + ScaleY(20);
  if Note <> '' then
  begin
    T := Words(Page, CustomMessage(Note), ScaleX(18), Result, True, False);
    Result := T.Top + T.Height;
  end;
  Result := Result + ScaleY(10);
end;

procedure ShowTheme(Sender: TObject);
var
  Name, Picture: String;
begin
  if ThemeBox.ItemIndex < 0 then Exit;
  Name := Themes[ThemeBox.ItemIndex];
  Picture := ExpandConstant('{tmp}\theme-' + Name + '.png');
  try
    if not FileExists(Picture) then ExtractTemporaryFile('theme-' + Name + '.png');
    ThemePicture.PngImage.LoadFromFile(Picture);
  except
    Log('No picture for theme ' + Name);
  end;
  ThemeAbout.Caption := CustomMessage('About' + Name);
end;

procedure MakeLookPage();
var
  I, Y: Integer;
  T: TNewStaticText;
begin
  LookPage := CreateCustomPage(wpSelectTasks, CustomMessage('LookCaption'), CustomMessage('LookDesc'));
  Themes := StringSplit(ThemeList, ['|'], stExcludeEmpty);

  T := Words(LookPage, CustomMessage('ThemeLabel'), 0, 0, True, True);
  ThemeBox := TNewComboBox.Create(LookPage);
  ThemeBox.Parent := LookPage.Surface;
  ThemeBox.Style := csDropDownList;
  ThemeBox.Top := T.Top + T.Height + ScaleY(4);
  ThemeBox.Width := ScaleX(200);
  for I := 0 to GetArrayLength(Themes) - 1 do ThemeBox.Items.Add(Themes[I]);
  ThemeBox.ItemIndex := 0;
  ThemeBox.OnChange := @ShowTheme;

  ThemeAbout := Words(LookPage, '', ThemeBox.Left + ThemeBox.Width + ScaleX(14), ThemeBox.Top + ScaleY(3), True, False);
  ThemeAbout.Height := ScaleY(32);

  Y := ThemeBox.Top + ThemeBox.Height + ScaleY(10);
  ThemePicture := TBitmapImage.Create(LookPage);
  ThemePicture.Parent := LookPage.Surface;
  ThemePicture.BackColor := clNone;
  ThemePicture.Stretch := True;
  ThemePicture.Top := Y;
  ThemePicture.Width := LookPage.SurfaceWidth;
  ThemePicture.Height := LookPage.SurfaceWidth * 200 div 920;

  Y := ThemePicture.Top + ThemePicture.Height + ScaleY(14);
  T := Words(LookPage, CustomMessage('PositionLabel'), 0, Y, True, True);
  Y := T.Top + T.Height + ScaleY(6);
  PosLeft := TNewRadioButton.Create(LookPage);
  PosCenter := TNewRadioButton.Create(LookPage);
  PosRight := TNewRadioButton.Create(LookPage);
  PosLeft.Caption := CustomMessage('PosLeft');
  PosCenter.Caption := CustomMessage('PosCenter');
  PosRight.Caption := CustomMessage('PosRight');
  PosLeft.Parent := LookPage.Surface;
  PosCenter.Parent := LookPage.Surface;
  PosRight.Parent := LookPage.Surface;
  PosLeft.Top := Y; PosCenter.Top := Y; PosRight.Top := Y;
  PosLeft.Width := ScaleX(110); PosCenter.Width := ScaleX(110); PosRight.Width := ScaleX(110);
  PosLeft.Left := 0;
  PosCenter.Left := ScaleX(120);
  PosRight.Left := ScaleX(240);
  PosCenter.Checked := True;
  ShowTheme(nil);
end;

procedure MakePlayPage();
var
  Y: Integer;
begin
  PlayPage := CreateCustomPage(LookPage.ID, CustomMessage('PlayCaption'), CustomMessage('PlayDesc'));
  Y := Choice(PlayPage, 'Optimizer', 'OptimizerName', 'OptimizerNote', True, 0);
  Y := Choice(PlayPage, 'Record', 'RecordName', 'RecordNote', True, Y);
  Y := Choice(PlayPage, 'Learn', 'LearnName', 'LearnNote', True, Y);
  Choice(PlayPage, 'Apps', 'AppsName', 'AppsNote', True, Y);
end;

procedure MakeAlertsPage();
var
  Y: Integer;
begin
  AlertsPage := CreateCustomPage(PlayPage.ID, CustomMessage('AlertsCaption'), CustomMessage('AlertsDesc'));
  Y := Group(AlertsPage, CustomMessage('AlertsGroup'), 0);
  Y := Choice(AlertsPage, 'HealthWatch', 'HealthName', '', True, Y) - ScaleY(4);
  Y := Choice(AlertsPage, 'EventWatch', 'EventName', '', True, Y) - ScaleY(4);
  Y := Choice(AlertsPage, 'NetWatch', 'NetName', '', True, Y) - ScaleY(4);
  Y := Choice(AlertsPage, 'WeekReport', 'WeekName', '', True, Y) + ScaleY(6);
  Y := Group(AlertsPage, CustomMessage('OnlineGroup'), Y);
  Y := Choice(AlertsPage, 'CheckUpdates', 'UpdatesName', 'UpdatesNote', True, Y);
  Choice(AlertsPage, 'Lyrics', 'LyricsName', 'LyricsNote', False, Y);
end;

procedure ImproveClick(Sender: TObject);
begin
  ImproveNames.Enabled := ImproveYes.Checked;
  if not ImproveYes.Checked then ImproveNames.Checked := False;
end;

procedure PrivacyClick(Sender: TObject);
var
  Code: Integer;
begin
  ShellExecAsOriginalUser('open', PrivacyUrl, '', '', SW_SHOWNORMAL, ewNoWait, Code);
end;

procedure MakeImprovePage();
var
  Y: Integer;
  T: TNewStaticText;
begin
  ImprovePage := CreateCustomPage(AlertsPage.ID, CustomMessage('ImproveCaption'), CustomMessage('ImproveDesc'));
  T := Words(ImprovePage, CustomMessage('ImproveHead'), 0, 0, False, True);
  T := Words(ImprovePage, CustomMessage('ImproveSent'), 0, T.Top + T.Height + ScaleY(6), True, False);
  T := Words(ImprovePage, CustomMessage('ImproveNever'), 0, T.Top + T.Height + ScaleY(6), True, False);
  Y := T.Top + T.Height + ScaleY(12);

  ImproveYes := TNewCheckBox.Create(ImprovePage);
  ImproveYes.Parent := ImprovePage.Surface;
  ImproveYes.Top := Y;
  ImproveYes.Width := ImprovePage.SurfaceWidth;
  ImproveYes.Height := ScaleY(18);
  ImproveYes.Caption := CustomMessage('ImproveYes');
  ImproveYes.Checked := False;
  ImproveYes.OnClick := @ImproveClick;

  ImproveNames := TNewCheckBox.Create(ImprovePage);
  ImproveNames.Parent := ImprovePage.Surface;
  ImproveNames.Left := ScaleX(18);
  ImproveNames.Top := Y + ScaleY(22);
  ImproveNames.Width := ImprovePage.SurfaceWidth - ScaleX(18);
  ImproveNames.Height := ScaleY(18);
  ImproveNames.Caption := CustomMessage('ImproveNames');
  ImproveNames.Checked := False;
  ImproveNames.Enabled := False;
  ImproveNamesNote := Words(ImprovePage, CustomMessage('ImproveNamesNote'), ScaleX(36), ImproveNames.Top + ScaleY(20), True, False);

  T := Words(ImprovePage, CustomMessage('ImproveLink'), 0, ImproveNamesNote.Top + ImproveNamesNote.Height + ScaleY(10), False, False);
  T.StyleElements := T.StyleElements - [seFont];
  T.Font.Color := $FFC85C; // NotchHUD's link colour, #5cc8ff, as BGR
  T.Font.Style := [fsUnderline];
  T.Cursor := crHand;
  T.AutoSize := True;
  T.OnClick := @PrivacyClick;
end;

procedure InitializeWizard();
var
  Config: AnsiString;
begin
  // A new install is asked everything. An update only asks about Help improve, and only when it was never answered.
  FirstInstall := not FileExists(ExpandConstant('{localappdata}\NotchHUD\config.json'));
  AskImprove := FirstInstall;
  if not FirstInstall then
    AskImprove := not LoadStringFromFile(ExpandConstant('{localappdata}\NotchHUD\config.json'), Config)
      or (Pos('"ImproveAsked":true', Config) = 0);
#ifdef TryPages
  FirstInstall := True;
  AskImprove := True;
#endif
  MakeLookPage();
  MakePlayPage();
  MakeAlertsPage();
  MakeImprovePage();
end;

function ShouldSkipPage(PageID: Integer): Boolean;
begin
  Result := False;
  if (PageID = LookPage.ID) or (PageID = PlayPage.ID) or (PageID = AlertsPage.ID) then Result := not FirstInstall
  else if PageID = ImprovePage.ID then Result := not AskImprove;
end;

{ ---- What was chosen ---- }

function Position(): String;
begin
  if PosLeft.Checked then Result := 'Left'
  else if PosRight.Checked then Result := 'Right'
  else Result := 'Center';
end;

function PositionName(): String;
begin
  if PosLeft.Checked then Result := CustomMessage('PosLeft')
  else if PosRight.Checked then Result := CustomMessage('PosRight')
  else Result := CustomMessage('PosCenter');
end;

function Flag(On: Boolean): String;
begin
  if On then Result := 'true' else Result := 'false';
end;

function LanguageCode(): String;
begin
  if ActiveLanguage() = 'turkish' then Result := 'tr'
  else if ActiveLanguage() = 'german' then Result := 'de'
  else if ActiveLanguage() = 'spanish' then Result := 'es'
  else Result := 'en';
end;

function UpdateReadyMemo(Space, NewLine, MemoUserInfoInfo, MemoDirInfo, MemoTypeInfo, MemoComponentsInfo, MemoGroupInfo, MemoTasksInfo: String): String;
var
  I: Integer;
  OnList, OffList: String;
begin
  Result := MemoDirInfo;
  if MemoTasksInfo <> '' then Result := Result + NewLine + NewLine + MemoTasksInfo;
  if FirstInstall then
  begin
    Result := Result + NewLine + NewLine + CustomMessage('MemoLook') + NewLine + Space + Themes[ThemeBox.ItemIndex] + ', ' + PositionName();
    for I := 0 to GetArrayLength(Choices) - 1 do
      if Choices[I].Box.Checked then OnList := OnList + NewLine + Space + CustomMessage(Choices[I].Name)
      else OffList := OffList + NewLine + Space + CustomMessage(Choices[I].Name);
  end;
  if AskImprove then
    if ImproveYes.Checked then OnList := OnList + NewLine + Space + CustomMessage('MemoImprove')
    else OffList := OffList + NewLine + Space + CustomMessage('MemoImprove');
  if OnList <> '' then Result := Result + NewLine + NewLine + CustomMessage('MemoOn') + OnList;
  if OffList <> '' then Result := Result + NewLine + NewLine + CustomMessage('MemoOff') + OffList;
end;

// The answers, for NotchHUD to take over at its next start. Nothing is written for a silent install,
// which asks nothing, or for an update that asked nothing.
procedure CurStepChanged(CurStep: TSetupStep);
var
  I: Integer;
  Json: String;
begin
  if (CurStep <> ssPostInstall) or WizardSilent() or not (FirstInstall or AskImprove) then Exit;
  Json := '{';
  if FirstInstall then
  begin
    Json := Json + '"Accent":"' + Themes[ThemeBox.ItemIndex] + '","Position":"' + Position() + '","Language":"' + LanguageCode() + '"';
    for I := 0 to GetArrayLength(Choices) - 1 do
      Json := Json + ',"' + Choices[I].Key + '":' + Flag(Choices[I].Box.Checked);
  end;
  if AskImprove then
  begin
    if FirstInstall then Json := Json + ',';
    Json := Json + '"Improve":' + Flag(ImproveYes.Checked) + ',"ImproveNames":' + Flag(ImproveNames.Checked);
  end;
  Json := Json + '}';
  ForceDirectories(ExpandConstant('{localappdata}\NotchHUD'));
  if not SaveStringToFile(ExpandConstant('{localappdata}\NotchHUD\setup.json'), Json, False) then
    Log('Could not save the choices for NotchHUD');
end;
