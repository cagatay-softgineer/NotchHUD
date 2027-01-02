# Changelog

What changed in each version. Downloads and full notes are on the [releases page](https://github.com/cagatay-softgineer/NotchHUD/releases). Versions follow [semantic versioning](https://semver.org).

## 3.19.0 (2027-01-02)

### New
- **[Over 10,000 laptops, PCs and motherboards](docs/SUPPORTED-COMPUTERS.md)** by brand, each with a support rate, on GitHub and searchable on [the website](https://notchhud.dreamywizards.com/computers). The names come from the reports of real computers, from the makers and from open projects.
- **Links for your very PC.** The sanity check names your laptop or PC and leads to its drivers, its BIOS and its manual: straight to the page of the model at Lenovo, ASUS, Acer and ASRock, to the maker's search or support page elsewhere. New button *Drivers for this PC*.
- **GeForce drivers are compared with the newest one.** A driver half a year behind was called current. The list of newest versions is refreshed once a day, like the one of hardware.

### Changed
- Old drivers are one line in the sanity check instead of up to twelve, and no warning when Windows Update has nothing newer: age alone is no fault.
- A drive counts as *getting full* by the space that is left, not only by its share: 137 GB free on a 1 TB drive is room enough.
- Good temperatures and clock speeds no longer come with advice such as *clean the cooler*.
- An unknown USB device gets advice that fits, also for a part inside a laptop such as the camera.

### Fixed
- **A healthy SSD was reported with 0% life left, with the advice to replace it.** Behind Intel's RAID driver (RST, VMD), which many laptops with Intel processors use, the sensor library gets values that cannot be true. Windows is asked then, and if it does not know either, nothing is claimed. The alert on the notch is gone too.
- Drivers signed by their maker instead of Microsoft were called *unsigned*, with the advice to remove the program they came with.
- Day and month of driver dates were swapped on some PCs.
- Intel's chipset files were called 58 years old. Intel dates them 18 July 1968, the day it was founded.
- Windows Update's offers are compared with what is installed. Older versions and a BIOS that is in use already are no longer recommended.
- After low memory mode, NotchHUD's memory got normal priority even if it had started with a low one, as it does when it starts with Windows. It goes back to what it was.

### Development
- Suite `sane`: the sanity check against the values of a real laptop where 4 of 5 problems were none, and 36,590 real computers that have to be recognised.
- Suite `low` passes where programs start with a low memory priority, as on GitHub. Suite `update` waits up to 40 seconds for a file that is still in use, and says what runs from it.

## 3.18.0 (2027-01-01)

### New
- **Low memory mode.** When the PC runs short of memory, NotchHUD makes itself smaller: it gives back what it does not use, lets Windows take its memory before the game's, rests moving themes and the Cockpit's music effects, reads the sensors every 2 seconds and draws less often. In a test without the overlay on screen it went from 124 to 41 MB, and from 18 to 5 ms of processor time a second. FPS, frame times and stutters are measured the same, and your settings are left alone. It starts after 5 seconds with less than a tenth of the memory free (1 GB at least, 2 GB at most), or when Windows can hand out less than 1 GB more, page file included, and ends after a minute with room again. *Settings → Performance → Low memory mode*: *Automatic* (the default), *Always* or *Off*.

### Development
- Suite `low`: when the mode starts and ends, what it holds back and what it leaves alone, and that memory really goes back. `NotchHUD.Tests.exe memory` measures what each part keeps and what the mode saves.
- The *Problems and fixes* window stops its timer when it is thrown away without being closed. Only the tests do that, and suite `fix` could crash on it.

## 3.17.2 (2027-01-01)

### Fixed
- Music players were taken for games when their window was maximised: they got high priority, pushed other programs into efficiency mode and could end up in the history. Spotifast, foobar2000, AIMP, MusicBee, TIDAL, Deezer, Apple Music and other players are now known by name, and any other program stops counting as a game once Windows shows music or a video of it, unless it comes from a game's folder, is on NotchHUD's list or covers the whole screen.
- The optimizer leaves those music players alone while you play, as it did with Spotify, so that the sound does not crackle.

### Development
- Suite `first`: players with and without a known name, maximised and in full screen.

## 3.17.1 (2027-01-01)

### Changed
- **Games come first.** A game takes over from any app opened before it, and no app takes the place of a game that is still running: not with *Always on*, and not a program NotchHUD does not know whose window is maximised. Only another game does, or a program that covers the whole screen.

### Fixed
- With *Always on*, a game with a slow loading screen was taken for an app and stayed one, without history or optimizer. It becomes a game as soon as it runs.
- A game that lost its place while it was in the background was not measured again until NotchHUD was restarted.
- The crash reporter that opens from a game's folder (Unreal Engine, Unity) was taken for a game and given high priority.
- Games from NotchHUD's list are recognised in a small window outside the usual game folders too.
- A browser in full screen was made one pixel taller every two seconds, over and over. Only games are, so that the notch stays visible.

### Development
- Suite `first`: who is measured when apps and games take turns in front.

## 3.17.0 (2027-01-01)

### Changed
- **New music effects in the Cockpit, in place of the flashes.** While something plays, six effects move at once in the room around the cards, chosen on a design canvas: *Aurora*, soft light drifting behind the cards that breathes with the bass; *Glow*, the edges of the cards in the theme's two colours; *Orbit*, a light with a tail running around each card, one lap a bar; *Rings* spreading from the music card on every beat; *Embers*, sparks rising through the gaps with a burst on each kick; and *Horizon*, the sound as a glowing wave along the bottom with its reflection. The whole room no longer flashes on the beat. *Soft* makes all of them quieter, *Off* turns them off.

## 3.16.1 (2027-01-01)

### Changed
- **Set the delay by ear and eye.** The slider for the delay is gone. *Settings → Cockpit* has *− 10 ms* and *+ 10 ms* with the delay between them, and *Play a test beat*: it clicks on the output and a dot lights up with each click, as late as the delay says, so you can move it until the two come together.
- **Choose the output and the microphone.** *Sound output* sets the delay of any output Windows has switched on, not only the one in use, and the test beat and the measurement play on it. *Microphone* picks which one measures; microphones of Bluetooth headsets are not offered.
- **A measured delay waits for your yes.** After *Measure with the microphone* the page says what it found and what is set now, the test beat plays with the new delay, and *Use … ms* or *Keep … ms* decides. It can be adjusted with + and − first.

### Fixed
- Settings shows changes made while it is open, for example with a shortcut, from the tray menu or by a game switching the profile. Before, the page kept showing the old value until it was opened again.

### Development
- Suite `music`: the delay page as a user sets it (outputs, microphones, + and −, each output its own), and Settings following a change made elsewhere. Times of the drawing are shown, not checked, on GitHub, whose machines have no graphics card. `music live` lists this PC's outputs and microphones.

## 3.16.0 (2027-01-01)

### New
- **The Cockpit moves with the music.** While music or a video plays, the edges of the cards flash with the beat, a wave runs across the screen from the music card on every beat, the low end lights the edges of the screen, and the sound shows as bars along the bottom. Only the room around the cards moves: no card is drawn again for it, so their numbers stay as they are, and it costs 2 to 4 ms a picture at 2560×1440. *Settings → Cockpit → Move with the music*: *Lively* (the default), *Soft* or *Off*. It follows *Theme motion*, and in a game it moves at most 30 times a second.
- **It keeps to the beat, not to every sound.** NotchHUD finds the tempo from how the low end rises again and again over the last six seconds and keeps the flashes on it, so they stay even where the kick is quiet, at any volume and from 60 to 190 beats a minute. Music without a steady beat only glows, and flashes on hits that stand out clearly.
- **A delay for Bluetooth, for each output.** Bluetooth headphones and speakers play the sound 100 to 300 ms later than Windows sends it. *Delay the flashes* (0 to 500 ms) is kept for each output separately and used as soon as you switch to it; a Bluetooth device starts at 200 ms until you set it.
- **Measure the delay with a microphone.** *Measure with the microphone* plays eight clicks and hears them, once as they leave Windows and once through a microphone, on Windows' own time stamps, and sets the delay it finds. A Bluetooth headset's own microphone is not used, as it switches the headset into its call mode.
- Sound is only measured, never recorded: what the speakers play is listened to only while something plays, the microphone only for the four seconds of a measurement, and only loudness is kept in memory. Nothing of either is saved or sent.

### Development
- Suite `music`: beats in made-up songs at 96 to 174 beats a minute, very quiet, with swing, over a loud bass line and at 44.1, 48 and 96 kHz; none in noise, a steady tone or silence; the drawing stays off every card in every theme and size and puts the room back exactly; the delay, the delay for each output, and measuring the shift in clicks with noise, echo and a lost first click. `music live` also listens to this PC's speakers, `music tune` and `music tunelive` compare settings of the beat finder, `music pictures <folder>` draws the Cockpit at a beat in six themes.
- Settings pages in the tests show made-up sound outputs (`Listener.Pretend`), the same on every PC: *fit* failed on PCs whose sound devices have English names, such as *Headphones*. Suites `music` and `link` still use the real ones.

## 3.15.0 (2026-12-31)

### New
- **A new installer, in NotchHUD's own look.** The setup is dark like NotchHUD's windows, with a first page that says what NotchHUD is and pictures drawn by NotchHUD itself. It speaks English, Turkish, German and Spanish, and picks the language of Windows.
- **Choose everything before it is installed.** On a new install the setup asks four more things, each on its own page. *Choose a look*: the theme, with a picture of each theme's notch, and whether the notch sits left, in the centre or right. *While you play*: the auto-optimizer, recording sessions for the stutter replay, learning from earlier sessions and recognising apps, each with a line on what it does. *Alerts and online*: hardware health, Windows errors, network lag, the weekly report, checking GitHub for updates, and lyrics, which says it sends the song's title and artist to lrclib.net. *Help improve NotchHUD*: the same question NotchHUD asks, with what is sent and what never is, both ticks off unless you tick them, and a link to exactly what is sent. The last page lists what you turned on and what you left off.
- NotchHUD takes these answers over at its first start, so it does not ask about Help improve again, and starts in the language chosen in the setup. An update over an earlier install asks none of this, except Help improve when it was never answered. Updates from within NotchHUD stay silent and change nothing.

## 3.14.0 (2026-12-30)

### New
- **The tray menu in groups.** The 22 items in one long list are now five groups: *Show*, *Look* and *Games*, then *Reports* and *Health*, which open at the side. At the top the menu says the version and what NotchHUD sees now: the game, its FPS and the profile. Shortcuts stand in one column at the right, ticks are in the colour of your theme, and *Health* shows how many problems are new without opening it.
- **Settings in five groups, with a search.** The pages are grouped as *Look*, *Screens*, *Playing*, *Connections* and *System*. *Advanced* is split into three pages: *Updates and startup*, *Hotkeys*, and *Privacy and data*. *Search settings* above the pages finds a setting on any page: only the pages that have it stay, and Enter opens the first. The profile your changes go into is picked from a list at the bottom. Each page says in one line what it is for, and its settings are on cards.
- **One look for every window.** On or off settings are switches with the text at the left. Ticks and sliders are in the colour of your theme instead of Windows blue, and so are the bars of hours played in History. Each window has one main button in that colour (*Apply*, *Start the benchmark*, *Report*, *Run check*, *Yes, help*, *Add*), the others have a frame, and buttons that delete something are red and always ask first. Buttons have round corners. Dates are written the same way everywhere, as *19 Dec, 21:10*, with the year only when it is another one.

## 3.13.0 (2026-12-30)

### New
- **Tell us which games and apps to support next.** Help improve NotchHUD has a second tick, *Also name games and apps NotchHUD doesn't know yet*, in *Settings → Advanced* and in the question itself. It is off unless you tick it, also for everyone who already said yes. With it, the daily report also names games NotchHUD has no entry for, but only those installed through Steam or Epic, by their store name, and apps signed by a publisher Windows trusts, by product and publisher. Each comes with its exe name, sessions, hours, average FPS, 1% low and what the limit was. A program with neither, such as one you made yourself, is never named. *What is sent?* shows every letter of it.

## 3.12.0 (2026-12-30)

### New
- **Landscape on the phone.** Turn the phone sideways and the phone view becomes one screen of windows side by side, with no scrolling. Tap the layout button at the top right to change it on the phone itself: pick one of seven grids (two to six windows), choose which window goes in each place (frame rate, music with lyrics, frame times, graphics card, processor, memory, network, voice chat, stream, game settings and the four lists), and whether to use it when the phone is turned, always or never. Choosing a window that is already somewhere else swaps the two. Each phone keeps its own layout. A window with nothing to show for now, such as frame times on the desktop, keeps its place. Short windows keep what matters most, such as only the line being sung.

## 3.11.0 (2026-12-30)

### New
- **Lyrics on the phone.** The Cockpit on your phone shows the song's lyrics under the music: the line before and the next small, the one sung now big, with the word sung now inflating or growing as on the Cockpit. The PC sends the lyrics once a song and the song's place every second; the phone moves the words itself at its own screen's rate. They follow *Lyrics* in *Settings → Connections*, which now says it covers the phone too.
- **Buy me a coffee** button in the Settings window, under the list of pages. It opens buymeacoffee.com/chato in the browser.

## 3.10.0 (2026-12-30)

### New
- **Inflate, a new animation for the word sung now.** On the Cockpit's main card its letters swell one after another as it is sung, wobble back, and fill with the theme's colour; the whole word breathes in and out again, and the words beside it step aside to make room. It is the new default; the old one is still there as *Grow* in *Settings → Connections → The word sung now*. Scripts whose letters join, such as Arabic or Hindi, keep Grow.

### Fixed
- **Lyrics move smoothly.** They were drawn on a Windows timer that only ticks in steps of about 16 ms, so 30 pictures a second came out as about 21, and in a game, at half the rate, about 16. A precise timer of their own now keeps an even rate, never more than the Cockpit's screen shows. The rates are now 30, 60 and 144 a second in Light, Balanced and Smooth, and the same in a game. Settings kept from the choices before move up on their own; a number of your own stays.

## 3.9.0 (2026-12-30)

### Changed
- **Lyrics stay on in games and apps.** The Cockpit's main card keeps singing the same lyrics while a game runs or an app is in front; the frame rate goes small at the upper right, with the time a frame takes, and the average and lows stay below. Only a benchmark brings the big numbers back. In a game the words move at half the Cockpit's frame rate, as before.

### Fixed
- The three game test runs no longer share one made-up OBS folder, which could make two of them fail when run side by side.

## 3.8.0 (2026-12-27)

### New
- **Apps, not only games.** NotchHUD recognises 41 apps that work the graphics card or the processor hard, among them Blender, DaVinci Resolve, Premiere Pro, OBS Studio, HandBrake, Photoshop, Unreal Editor, Unity, Godot, AutoCAD, LM Studio, browsers, video players and Discord. While one is in front, the notch shows its name and kind and what matters for that kind: how much of the graphics card, its video encoder and decoder, the processor and the video memory the app takes (all its processes together), and its FPS while it draws. No *Always on* needed.
- **Checks for apps.** NotchHUD notices when the processor does work the graphics card could do, video is encoded on the processor, video plays without the graphics card, video memory or memory is full, or the PC throttles. It reads which encoder OBS Studio's profile uses. Each finding says where in the app to change it, shows on the notch while it lasts, and once more when the app closes.
- **Apps in Games and settings**, under their own heading: what each took over its last sessions, OBS Studio's encoder and the one to use on this card, what was found and the tips for that app.
- **A table of supported games and apps** with a support rate for each, in [docs/SUPPORTED-APPS-AND-GAMES.md](docs/SUPPORTED-APPS-AND-GAMES.md) and on the website. The rate adds up what NotchHUD does for the program: recognised by name, measured, knows what it needs, settings read, settings changed for you, advice.
- New settings in *Behaviour*: recognise apps, and browsers, video players and calls too. Both are on.

### Changed
- A known app is never taken for a game any more, also when it lives in a game's folder (Blender from Steam), and an app never takes over the session of a game you left for a moment.
- Time spent in apps is kept in `apps.json`, apart from the games: it never counts in History, lessons, the weekly report or shared results.

### Development
- `games.json` has an `apps` list; versions before this one ignore it. `tools/make-games.py --keep` writes the list and the table without asking Steam again, and also writes `server/site/support.js` for the website.
- Suite `game1`–`game3`: apps by process name and name start, lists without apps, bad entries dropped, installed apps, OBS profiles and encoders, findings and how long they need, the Games window with apps.
- The preview shows the notch for Blender, OBS Studio and a browser, and the Games window with apps.

## 3.7.0 (2026-12-27)

### New
- **Performance settings.** A new page in Settings chooses how hard NotchHUD itself works: **Light** uses the least processor and graphics card time, **Balanced** is how it always ran, **Smooth** moves most smoothly. Each number can also be set on its own, which makes it Custom: how often the notch shows new readings (1, 2 or 4 a second), the top frame rate of its animations (15 to 60) and of theme motion, how often temperatures, clocks and loads are read (every 1, 2 or 5 seconds), the top frame rate of the Cockpit's moving lyrics, and how often the Cockpit shows new readings while a game runs. FPS, frame times and stutters are measured the same whatever is chosen. The theme motion frame rate moved here from Advanced.
- **The cover of what plays** at the top left of the Cockpit's music card, as the player gives it to Windows (Spotify, Spotifast, browsers, video players). It is read again in the seconds after a new song starts, as players often send the picture a moment after the title; a note stands in its place while there is none.

### Development
- Suite `game1`–`game3`: the three choices and Custom, repairing bad numbers, reading a cover and making it small, and that a new cover draws the music card again.
- The preview's sample song has a made-up cover.

## 3.6.0 (2026-12-27)

### New
- **Karaoke on the main card.** While a song with lyrics plays and no game runs, the lyrics take the clock's place on the Cockpit's main card, in big letters: the word sung now lights up in the theme's colour, grows in and gets a line under it that shows how far it is sung; the words sung are bright and the ones to come dim, with the line before and the next small above and below. When a song times only its lines, the words are guessed to go by evenly. Every Cockpit style has it; in the round one the rings stay faintly behind. The clock comes back when the music pauses, and a little after the last line; while a game runs the lyrics stay on the music card.

### Development
- Suite `lyrics`: guessing the words of a plain line.
- Suite `game1`–`game3`: when the main card sings, that the music card then leaves the lyrics out, that only a moving word is drawn again, and what drawing the main card alone costs.
- The preview draws the main card singing in one theme of every style (`cockpit-karaoke-*.png`).

## 3.5.4 (2026-12-27)

### Improved
- **Lyrics move with the song.** A new line slides in from below while the last one leaves. A line too long for the music card is no longer cut off with "…": it scrolls along while it is sung, and fades out where the card ends. Where the lyrics time every word, the words light up one by one, with a line growing under the word being sung. The music card is then drawn on its own up to 30 times a second (15 while a game runs); with motion switched off in Settings nothing slides and a long line shows in two halves. All three lines now have letters of one size, so that a line does not jump as it moves up.

### Development
- Suite `lyrics`: reading timed words, how far a line is sung, where it ends.
- Suite `game1`–`game3`: the lyrics timer runs only while lyrics play with motion on; a scrolling line is drawn for every picture, a resting one not at all; what drawing the music card alone costs.
- The preview draws the music card at moments around a change of line (`cockpit-lyrics-*.png`).

## 3.5.3 (2026-12-27)

### Fixed
- **Arranging the Cockpit was not kept.** Since 3.0.0, pressing Done while no game ran put the cards straight back as they were: the arrangement was saved and then at once taken away again, by the step that should only take away a game's own one. Arrangements made while a game ran were kept.

### Development
- Suite `game1`–`game3`: arranging in the Cockpit window, from dragging an edge to Done, and that the new arrangement is the one that shows; keeping an arrangement for one game, for everything and resetting it.

## 3.5.2 (2026-12-27)

### Fixed
- **Update said another program had the file open.** Since 3.4.3, NotchHUD started by an update stayed in the folder the update is unpacked in, so the next update from within NotchHUD could not empty that folder and stopped. The new version now starts in its own folder, and an update steps out of that folder first. If you see this message in an older version, quit NotchHUD from the tray and start it again, then update.

### Development
- Suite `update`: emptying the update folder while the program is in it, and where the new version starts.

## 3.5.1 (2026-12-27)

### Fixed
- **Lyrics on a short music card.** When the card had no room under the progress bar, the lyrics did not show at all. Now they come first: the card leaves out the progress bar, then the play buttons on a narrow card, and at the smallest the line sung now takes the place of the artist.

### Development
- The online `lyrics` test also looks up a song the way Spotifast names it, with every artist in one field and the guest in the title.
- The preview draws a Cockpit with a short music card in a corner (`cockpit-<theme>-short-media.png`).

## 3.5.0 (2026-12-27)

### New
- **Lyrics in the Cockpit.** The music card shows three lines in time with the song: the one before, the one sung now (bright) and the next. When the card is small, only the line sung now. They come from [LRCLIB](https://lrclib.net), a free lyrics database, which Spotifast also uses. It is off until you tick it in Settings, Connections, because the title, artist, album and length of the song are sent there. Songs without timed lyrics, videos and radio show no lines.

### Development
- Suite `lyrics`: reading LRC files, the three lines at every edge, the background search with a stand-in for the site; with `-Online` also the real site.

## 3.4.10 (2026-12-27)

### Improved
- The anonymous report, for those who turned it on, can name *compiling shaders* and *a burst of work in the game itself* as what stutters went together with. Until now these two were left out, because the server did not know them.

## 3.4.9 (2026-12-27)

### Improved
- On its very first start NotchHUD says once which keys show the details, and that everything else is behind the icon next to the clock. Whoever has used it before does not see this.

### Fixed
- An empty history was crossed by vertical lines and had a scroll bar.

### Development
- Every push takes pictures of the first minute on a clean machine.

## 3.4.8 (2026-12-27)

### Fixed
- **The saved report of the PC check is in the language of the app.** Until now the web page was always in English. The text copied for a forum stays English on purpose.
- More English was left over in Turkish, German and Spanish than 3.4.7 claimed: explanations of crashes and blue screens, and links in the PC check. Verdicts such as *It helped: average FPS +48%, at least +32%, GPU peak −9°* had become partly English with 3.4.7.
- With a full history of 1,000 sessions its window took two seconds to open in these languages, and the notch stood still meanwhile. Finding a translation is 13 times faster now.

### Development
- The search for English left over no longer uses a list of words. A word counts when it is in the original and in what is shown, but nowhere else in the language. It also covers the guide, crashes, blue screens, game settings and the PC check. The suite `cost` measures what translating takes.

## 3.4.7 (2026-12-27)

### Fixed
- **English left over in Turkish, German and Spanish.** The note after a session ("3.4 times as often while the game compiles shaders"), what NotchHUD has learned, numbered steps under *Problems and fixes* and recommendations for games were partly English, although most translations were there. Some were not found inside longer sentences, eighteen were missing.
- Heads of columns were cut off in the history in these languages, and hours and minutes in charts were not translated.
- A session with a single stutter is no longer explained at length.

### Development
- A new test lets everything that writes sentences run on random data and looks for English in each language: 12,000 different sentences, and all windows. Before, 42 % of them had some left.
- The game with known numbers is also played at about 800 FPS in a small window.

## 3.4.6 (2026-12-27)

### Improved
- When most stutters of a short session came while a program was busy or the disk was read, NotchHUD says so and that it can still be chance. Until now it said that the game itself was the likely reason.

### Fixed
- **Drives are judged by their own warning temperature.** Every drive counted as too hot at 70°, although many NVMe drives are made for 80° and more. Drives that state no limit keep 60° and 70°.
- A drive that does not report its spare capacity (virtual drives, for example) was shown with 0 % and the advice to back it up and replace it.
- The life left of NVMe drives was listed twice.

### Development
- The game with known numbers has a fourth version, in which another program works in the background, and a benchmark of 90 seconds is compared frame by frame.

## 3.4.5 (2026-12-27)

### Fixed
- Lows of 3.4.4 and later are no longer compared with older ones, which could be too low after long stutters. Otherwise a new driver or setting could have been praised for what was only measured better. This covers *Did it help?*, *What it has learned* and comparing two sessions, where the change now reads *measured differently*.
- The timeline of a session names the frame rate of a cutscene without the moment in which the game speeds up again. A cutscene at 30 FPS was noted with 37.

### Development
- The game with known numbers is played in three versions at once: stutters from shaders at 60 FPS, stutters from the disk at more than 200 FPS, and a story at 144 FPS with loading screens, a cutscene and a freeze that must not count.

## 3.4.4 (2026-12-27)

### Fixed
- **1% and 0.1% lows of a session were too low after several long stutters.** All frames longer than 0.2 s counted as long as the longest of them. Sessions already in the history keep their numbers, so the first new ones can look a little better than old ones.
- Where a network blocks pings, the notch showed a red *LOST* and the note of a session said *Connection was laggy (0 ms, 100% lost)*. Now nothing is claimed about a connection that cannot be measured.
- Stutters at random moments were now and then taken for a timer and blamed on monitoring or RGB software.
- During the first five minutes NotchHUD no longer says that stutters likely come from the game itself. It says that it cannot tell yet.

### Development
- Every push plays a small Direct3D 12 game with a known frame rate and known stutters, and compares FPS, lows, stutters and their cause with what NotchHUD wrote into its history.

## 3.4.3 (2026-12-27)

### Security
- **Updates are unpacked where only administrators can write.** NotchHUD runs as administrator, but the downloaded installer waited in a folder of the user: malware that was already running without rights could have exchanged it after the check and gained rights. The folder is now `C:\ProgramData\NotchHUD`, made for each update and checked to belong to administrators alone.
- PowerShell and other tools of Windows are started by their whole path.

### Fixed
- An update could fail when the folder of NotchHUD has a curly apostrophe in its name.
- Columns of lists follow when an open window moves to a screen with another scaling, and back.
- Opening *What it has learned* right after a session could leave an older result in use until the next session.
- The uninstaller removes the folder of updates.

### Development
- Every push installs the real setup on a clean machine, starts NotchHUD with administrator rights, looks at its log, runs the setup over it again, quits and uninstalls it.

## 3.4.2 (2026-12-27)

### Fixed
- **Windows are readable on screens with scaling** (125 %, 150 % and more, as on most laptops). Only the letters grew there: texts were cut in half, labels lay under fields and buttons were too narrow. Now all of a window grows, columns of lists and drawings included. The notch itself always did.
- A window never opens larger than the screen. On short ones stutter replay and the benchmark make room for what matters.
- Two texts of the settings were too long in German and Spanish.

### Development
- Every push also opens all windows on a real screen with 150 % scaling.

## 3.4.1 (2026-12-27)

### Fixed
- **NotchHUD could freeze when *Games and settings* was made larger or smaller.** Versions 3.3.0 and 3.4.0 are affected: two parts of the program set the width of the same column and answered each other for ever.
- In small windows, buttons were cut off: *Apply* and *Undo* in *Games and settings*, *Add* and *Remove* in *Did it help?*, saving the picture of the weekly report. Some labels were too long for their buttons in German and Turkish.
- When another program ended the frame trace, NotchHUD could answer with a pop-up and the riddle "The instance name passed was not recognized as valid by a WMI data provider". It now says what happened, and starts measuring again without a pop-up, as it always did when Windows reported it the usual way.
- The date field in *Did it help?* is dark like the rest.

### Development
- Every push is built and tested on a clean Windows machine, and pictures of every window are kept for a week.
- A test opens every window at its smallest size in every language and looks for anything that is cut off.

## 3.4.0 (2026-12-27)

### New
- **The session report shows what happened:** the five numbers that matter, and the frame rate over the whole session with a dot for every event. Point at the graph to see the moment. Sessions from version 1.8.0 on have a graph.

### Better
- **Less memory:** the sensor library kept every reading of the last 24 hours, which nobody used, and .NET let up to 128 MB of garbage pile up on processors with a large cache.
- In the report, what cost frames comes first, and only its sign is red.

### Fixed
- **Many pieces of alerts, timelines and session notes stayed English** in Turkish, German and Spanish, among them the most frequent ones, such as "7 frame spikes in 10 s". The tool that looks for missing texts did not check them; now it does.

## 3.3.0 (2026-12-27)

### New
- **Stutter replay shows all reasons at a glance:** a bar with the share of each, such as Java, compiling shaders or other programs. A click on one lists only its stutters.

### Better
- **All windows are dark throughout:** list headers, scroll bars, drop-down lists and, on Windows 11, title bars were white before. The chosen line is easy to see, and the text on disabled buttons can be read.
- The last column of a list uses the free room, so fewer texts are cut off.
- *Video memory filling up* no longer warns about a level the game reached in earlier sessions, also when that was nearly all of it.
- Two fans of the same name are told apart by the chip that reports them.

### Fixed
- *Settings → Cockpit* said that NotchHUD never changes a game's files. Since 3.0.0 it does when you press *Apply*, and the text says so now.

## 3.2.0 (2026-12-27)

### New: two more reasons for stutters
- **Compiling shaders**, in Direct3D 12 games. Windows reports each time a game compiles, on the same clock as the frames.
- **A burst of work in the game itself**, such as building new parts of the world: the game suddenly needs far more processor time than usual.
- A session can have **two causes**, each with its share of the stutters.
- **Reading from the disk** is noticed from 1 MB in a second on instead of 8. A game that reads all the time is still not blamed for it.
- **Java advice fits the game's Java.** With Java 21 or newer, NotchHUD names the setting that makes the pauses nearly disappear, to try and compare.
- Stutter replay shows the new readings.

### Fixed
- Causes were compared with readings from a second or two later than the stutter. Both now belong to the same moment.
- Several sentences about stutters, and the end of long reports, stayed English in Turkish, German and Spanish.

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
