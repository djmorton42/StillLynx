# Architecture

StillLynx makes a finish image of a FinishLynx race with its own overlays: a vertical line at each skater's finish time, labelled with the lane and the time. It reads the race's `.lif` results, has a second FinishLynx open the event through the FinishLynx remote-control protocol, exports the image, and draws the lines.

Status: built (version 0.1.0) and tested against a fake FinishLynx. The checks on equipment ("Checks before building") are not done yet: the points that depend on them are listed in "Assumptions until the checks are done".

## Background

- The FinishLynx remote-control protocol is in `FinishLynx-Remote-Control.pdf` next to this repository (in `~/source/speedskating`).
- The app talks to a FinishLynx that is not being used for scoring or capturing, the "render FinishLynx", with remote control on (a port).
- The app and the render FinishLynx always run on the same computer (decided 2026-12-21). The app connects to `127.0.0.1`, and FinishLynx opens the event by the same full path the app sees. Reason: no host, shared folders or path translation to set up.
- The event directory (`Lynx.evt`, `Lynx.ppl`, `.evn`, `.iNN`) and the results (`.lif`) are a local folder on the render computer. The scoring computer reaches it with a mapped network drive. The two folders can be the same.
- The export is manual: the operator clicks Export Image only after the race is scored. Which event each FinishLynx has open is coordinated by the operators, as it is today. Reason: only the operator knows when a race is no longer being scored.
- This is a separate app, not part of GcpvLynx. Reason: GcpvLynx moves data between GCPV and FinishLynx; images are not part of that.

### FinishLynx files

- A race (event) is `<title> (<race>-<round>-<heat>).evn`, plus one image file per camera with the same base name: `.i01`, `.i02`, … Example: `M 1000 Semi 38D (38D-1-1).evn`, `.i01`, `.i02`. Samples: `~/source/speedskating/GCPVTest/NeoJrFinishLynx/current_backup_day2`.
- The `.evn` has the event data; the images are only in the `.iNN` files. Copying an event means copying all of them.
- A result file is `<race>-<round>-<heat 2 digits>.lif`, for example `38D-1-01.lif`. The heat is zero-padded in the `.lif` name but not in the `.evn` name.
- `.lif` format: CSV. First line: race number, round, heat, event name, …, start time of day (`2B,1,1,"Groupe 2 Women 1500m Heat (1 + 3)",,,,,,,9:12:00.7395`). Each other line: place, ID, lane, last name, first name, affiliation, time, license, delta, then more fields (`1,28,4,DEROME,Emily,Longueuil,2:47.652,,2:47.652,...`). A place can be a code (`DNF`, `DQ`) and the time empty. The text can be UTF-8, UTF-16 (with a byte order mark) or Latin-1.

### Remote-control facts already tested

Tested 2026-12-16/17 against a FinishLynx with a two-camera event, using `etc/lynxrc.py`.

- ASCII `Name=Value;` pairs, CR LF at the end. FinishLynx echoes every character it receives, then sends one line: `Reply=Ok;...`, `Reply=Error;` or `Reply=Unknown;`. No error details. The reply comes when the action is done.
- `Command=ImageGetInfo;Window=1;Options=;` (empty = all fields) replies, for example, `Reply=Ok;Orientation=Right;Zoom=200%;ImageSize=5867,1279;Origin=2553,330;WindowSize=728,447;Hash=3060,694;Time=3:01.7886;Rate=1000;FirstTime=2:46.8726;LastTime=3:16.5986;`
- Times are race times (from the start), like the `.lif` times.
- `Hash=x,y` is in image coordinates at the current zoom, not window coordinates.
- Zoom 100% is native: one captured frame per pixel column. Both cameras were 640 px high at 100%.
- The cameras use auto-capture: they record only while there is motion, and the gaps are cut out of the image. Time to column is not linear, and only FinishLynx knows it (`HashTime` then `ImageGetInfo`).
- The cameras have different frame rates (1000 and 1600 fps) and their own gaps. Each window needs its own columns.
- `Command=ImageExport;Window=n;Area=0a,0a,-1a,-1a;File=name;` exports the whole image of a window at the current zoom, in 0.4–1.1 s. A name without an extension gets `.jpg`.
- The export has no FinishLynx overlays (no hash line, no labels).
- `ImageExport` with a time outside `FirstTime`–`LastTime` still replies `Ok`. `Ok` does not prove the image is right.
- `File=C:\claude_test_7_abspath` replied `Error` (probably no write access to C:\).

## Checks before building

Do these on the render FinishLynx with `etc/lynxrc.py` (`python3 etc/lynxrc.py HOST PORT 'Command=...;' ...`) and a scored race copied to a temporary folder. Write the results in this file.

1. **EventOpen of a copy.** Copy a race's `.evn` and `.iNN` files to a new folder. Does `Command=EventOpen;File=<absolute path>;` open it, with the images (`ImageGetInfo` gives `ImageSize`, `FirstTime`, `LastTime` for each window)? Does a name with spaces and parentheses need quotes (`File="C:\...\M 1000 Semi 38D (38D-1-1).evn";`)?
2. **Export by absolute path.** Does `ImageExport` with `File=<temp folder>\38D-w1.jpg` write there? Must the folder exist? Can the app read the file as soon as the reply comes?
3. **Columns match.** At zoom 100%, is the JPEG `ImageSize` wide and high? Is column x of the JPEG the column that `Hash=x` names, for an `Orientation=Left` window and a `Right` window? Test: `HashTime` at a skater's `.lif` time, read `Hash`, and check that the skater's torso is at that column in the JPEG.
4. **HashTime and .lif times.** After `ImageDraw;HashTime=<lif time>;`, is the `Time` from `ImageGetInfo` within one frame (1/Rate s) of the `.lif` time? What happens with a time in a capture gap (nearest frame, probably)?
5. **Window count.** What does `ImageGetInfo;Window=3;` reply for a two-camera event (`Error`?)?
6. **Nothing else is written.** After an export, does the render FinishLynx write anything outside the temporary folder (a `.lif`, backups)? It may write inside the temporary folder; that is fine.
7. **Locks.** While the render FinishLynx has the copy open, can the folder be deleted? (Expected: no, on Windows.) After it opens another event, can it?

If 1, 2 or 3 fails, stop and rethink.

### Assumptions until the checks are done

The app was built before the checks. It assumes:

- Check 1 answered (2026-12-21): `EventOpen` opens an unquoted full path with spaces and parentheses (`File=C:\...\M 1000 Semi 38D (38D-1-1).evn;` replied `Ok`). A file name alone (`File=M 1000 Semi 38D (38D-1-1).evn;`) replied `Error`: FinishLynx does not look in its events folder for it, unlike `ImageExport`. That was tried on branch `event-name-only` and dropped.
- Check 1: `EventOpen` accepts an absolute path without quotes. First result on equipment (2026-12-17): `EventOpen` with the path in double quotes (`File="C:\...\M 1000 Semi 38D (38D-1-1).evn";`) made FinishLynx show "error opening file", probably because it reads the quotes as part of the name. Since then, only a value with `;` is quoted, and the copy of the event and its images is named after the race (`38D.evn`, `38D.i01`, …), so the path has no spaces or parentheses unless the temporary folder has them. Still to confirm: that the unquoted absolute path opens, and that FinishLynx finds the renamed images (the `.evn` is binary and has no image file names in plain text).
- Second result on equipment (2026-12-17): the copy opened, then the export stopped with `Unknown` to `Command=ImageDraw;Window=1;Zoom=100%;`. Each `ImageDraw` form (`Zoom=100%`, `Window=1;Zoom=200%`, `Zoom=Reduce`, `HashTime=…`, `Window=1;HashTime=…`) replied `Ok` when sent alone from the Command box, one connection each. Suspected cause: a late or second reply to an earlier command on the export's one connection (for example the camera count's `ImageGetInfo` for a window that does not exist), read as the reply to `ImageDraw`. Since then the client takes only a reply after the echo of its own command, and each export writes `remote-control.log` (every command and the raw data received) to its folder. To confirm with the log.
- Third result on equipment (2026-12-17, `remote-control.log` of race 1A):
  - FinishLynx runs each command twice. It executes the packet at the CR; the LF that follows is an empty packet, which the protocol says repeats the last request. The repeat's output (`\r\n` + the same reply again) arrives when the next command is sent, before that command's echo. This explains the `Unknown` to `ImageDraw`: it was the repeat of `ImageGetInfo;Window=3`. The client skips replies before the echo, so the export now gets the right replies. Not yet tried: sending CR alone, which would stop the repeats (EventOpen ran twice, 0.2 s and 0.5 s).
  - Check 5: `ImageGetInfo` for a window that does not exist replies `Unknown`.
  - `ImageDraw;Window=1;Zoom=100%;` works: window 1 went from 5867 × 1279 (200 %) to 2934 × 640. Orientation `Right`: later times are further left (2:46.90 at x = 2905, 3:16.49 at x = 106).
  - Check 4: `HashTime` lands within one frame of the time (2:46.9000 → 2:46.9006, 1000 fps).
  - Check 2: `ImageExport` with `File=C:\Users\etiming\AppData\Local\FinishImageExporter\tmp\1A-…\cam1.jpg` replied `Error`, though the folder exists and is writable. Earlier, a name without a folder worked. FinishLynx may accept only a name, written to a folder of its own. To find out where.
- Fourth result on equipment (2026-12-17): `Command=ImageExport;Window=1;Area=0a,0a,-1a,-1a;File=fietest;` replied `Ok` and wrote `fietest.jpg` to the FinishLynx output folder, where it writes the `.lif` files. Check 2 answered: `ImageExport` takes a name only. Since then the export sends `File=fie-<export folder>-cam<w>;`, moves the image from the results folder (which must be the FinishLynx output folder) into the export folder, and at the end deletes any `fie-<export folder>-cam*.jpg` still in the results folder.
- Line end: the protocol says a packet ends with CR LF (`<Newline> := <0x0d><0x0a>`), and a CR LF with nothing before it runs the last packet again. The third result shows FinishLynx running each packet at its CR and then reading the LF as that empty packet. Since then a command ends with CR alone. Confirmed on equipment (log of race 1B): no reply before an echo, each command ran once. A fallback that sent the LF when no echo came within 1 s was removed: FinishLynx echoes a command together with its reply, when the command is done (`ImageExport` of a 5721 px camera took 1 s), so the fallback fired wrongly.
- Checks by hand: Settings has a Command box that sends one command as typed and shows the reply. Reason: the FinishLynx computer has no Python for `etc/lynxrc.py`.
- Check 2: `ImageExport` writes to an absolute path in an existing folder. The app reads the file after the reply, and tries again for up to 2 s if it is missing or incomplete.
- Check 3: the JPEG is `ImageSize` wide and high, and its column x is `Hash=x`, for both orientations. A JPEG of another size stops the export with an error; an orientation problem would not be detected.
- Check 5: `ImageGetInfo` for a window that does not exist replies something other than `Ok`. If it replies `Ok` (for example with window 1's values), the export makes images for windows that do not exist, up to 9.
- The default remote-control port is 7001 (the example in "Errors"). Change it in Settings if the render FinishLynx uses another.

## Platform and projects

Same as GcpvLynx (`~/source/speedskating/GcpvLynx`, see its `architecture.md`):

- .NET 10, Avalonia 12, CommunityToolkit.Mvvm, xUnit v3. `Directory.Build.props`: nullable, implicit usings, warnings as errors.
- Windows 10 and 11 are the target. Development and tests also run on macOS.
- The app always uses the light theme (`RequestedThemeVariant="Light"`).
- Projects:
  - `StillLynx.Core`: `.lif` reading, finding events, the remote-control client, the export steps, the overlay drawing. No UI code.
  - `StillLynx.App`: the Avalonia UI.
  - `StillLynx.Tests`.
- Put all logic in Core. Reason: it can be tested without the UI.
- Image library: SkiaSharp (MIT). Avalonia ships it already. Do not use ImageSharp (licence).

### Code to copy from GcpvLynx

Copy, do not reference GcpvLynx projects. Reason: two small apps that release on their own.

- `GcpvLynx.Core/Lynx/LifFile.cs` (`LifFile.Parse`, `ParseTime`, `Decode`, `InRaceOrder`) and its tests.
- `GcpvLynx.Core/Lynx/LifFolderScanner.cs` (reads settled `.lif` files of a folder, polled every 2 s) and its tests.
- `GcpvLynx.Core/Pat/RaceNumber.cs` (race number order and comparison: `05a` is `5A`).
- `GcpvLynx.Core/Search/WildcardSearch.cs` if the race list gets a search box.
- Look: `GcpvLynx.App/Styles/Colours.axaml`, `Styles/MessageBar.axaml` with `Views/MessageBar.cs`, the `FluentTheme` palette in `App.axaml` (accent `#1777B0`), the `panel` style class, grid row styles. Keep the GcpvLynx UI rules: named brushes only, one accent button per screen, white buttons with navy text, alternate row backgrounds.
- `Services/UserPreferencesStore.cs` pattern: JSON settings in the user's application data folder, source-generated JSON, written to `.tmp` then replaced.
- Localization as in GcpvLynx (English and Quebec French, `Strings.resx`/`Strings.fr.resx`, `{Binding L[Key]}`, a test that the keys match). Reason: the same operators use both apps.

## Settings

File > Settings… The window has no OK or Cancel; a change is saved at once (as in GcpvLynx). Four tabs: Folders, FinishLynx, Image, Labels.

- **Results folder**: the folder with the `.lif` files.
- **Events folder**: the folder with the `.evn` and `.iNN` files. Often the same as the results folder.
- **FinishLynx remote control**: the port (the host is always `127.0.0.1`). A Test button sends `ImageGetInfo` and shows the reply or the error. A Command box sends one command as typed and shows the reply. **Write a log of the commands** (default on): each export writes its remote-control log to `StillLynx\logs` in local application data, named after its export id (`38D-20261217-101500.log`). The newest 200 are kept.
- **Output folder**: where the finished images go.
- **Image**: crop around the finish (default) or full image; margin in pixels (default 300); cut out long gaps between finishes (default off) and the gap margin (default 150); finish line colour (`#RRGGBB` or a swatch, default `#FFE000`), dashed (default off) and dark outline (default on); line at the last split (default on), its colour (default `#00E5FF`), dashed and dark outline, set apart from the finish line's.
- **Labels**: a template for the finish labels (default `{skater}  {time}`) and one for the split labels (default `{skater}  {split}`). Fields: `{skater}` (`L4`, or `#28` without a lane), `{lane}`, `{place}`, `{id}`, `{last}`, `{first}`, `{affiliation}`, `{time}`, `{delta}`, `{split}`, `{lap}` (the last split's lap time), any case. An unknown field stays as typed, so a typing mistake shows on the image. An empty field leaves no run of spaces. An Insert field menu puts a field at the caret; an example under each box uses a sample result.

The main window shows a warning bar when a folder is not set or missing, with a button that opens the Settings window.

## Race list

- One row per `.lif` file in the results folder (not in subfolders; a merged race is one row, see "Merged races"), in race number order (`LifFile.InRaceOrder`). `LifFolderScanner` polls every 2 s and reads a file only when it has settled. Reason: the folder can be on a network drive, and FinishLynx writes the file while scoring.
- Columns: race number, event name, finishers (results with a time), changed (file write time, local clock with seconds), event file (found / not found / more than one), last export (time, or empty).
- Last export is the write time of the first camera's image (`<race>-cam1.jpg`) in the output folder. Reason: it survives a restart of the app.
- The event file of a race: in the events folder, the `.evn` whose name ends with `(<race>-<round>-<heat>).evn`, with race, round and heat from the `.lif` first line. Compare race numbers with `RaceNumber` rules and round and heat as numbers (`1` = `01`). Reason: the title before the parentheses can change.
- Selecting a race shows it in the panel below, in two tabs:
  - **Results**: place, lane, ID, name, time, as on the GcpvLynx FinishLynx Results tab.
  - **Log** (third tab): the race's export logs, newest first in a list by export time, as text; Open (usual text editor) and Open Log Folder. A failed export of the selected race shows this tab.
  - **Images**: the race's finished images in the output folder (`<race>-cam<n>.jpg`, every camera, in camera order), with the count on the tab. A chip per camera; Fit, Fit height (default; a finish image is wide, so it scrolls across) and Actual size; Open (also a double click on the image) opens the file in the usual image app. The image is read into memory, so the file stays free for the next export. The camera stays when another race is selected. A new export shows this tab and camera 1; an image whose write time changes is read again.
- **Export Image** (accent button, also Ctrl+E / Cmd+E and a double click on a row; not in the File menu, which has Refresh, Settings and Exit): exports the selected race. Disabled when no race is selected, the race has no event file or more than one, a setting is missing, or an export runs.
- F5 / File > Refresh reads the folders again.
- **Auto-export** (switch beside Refresh; green while on; off at each start): after each scan, exports one at a time, oldest change first, each race with one event file and a finisher whose settled `.lif` is newer than its first image (or has no image). This also catches up on races that changed while it was off. A settled file is one unchanged for 2 s; a file written again with the same contents is no change. A failed automatic export is tried again only when the `.lif` changes. An automatic export does not change the selected race or tab. Reason for off at start: each export opens a race in the render FinishLynx, so the operator turns it on only when nobody uses that copy.

## Merged races

GcpvLynx can merge a race with one skater into the race before it, so FinishLynx times 10C and 10D as one event, `10CD`. After the race it unmerges `10CD-1-01.lif` into `10C-1-01.lif` and `10D-1-01.lif` (the merged file becomes `.lif.bak`), with the lanes and places of each race. FinishLynx still has only `(10CD-1-1).evn`, so neither file has an event of its own. Without the rules below, 10C and 10D showed "Not found" and auto-export left them out without a message.

- **Which events there are**: the `.evn` names (`EventRaces.Match`), not `Lynx.evt`. Reason: `Lynx.evt` is written again during a meet and loses races already skated (in the samples, `current_backup_day1` has 103 events and a `Lynx.evt` with 16 races). A `.evn` name has the merged race number, and the file stays.
- A merged race number is a number and two or more letters in order (`10CD`, `15ABC`; not `12SF`).
- When a `.lif` has no event of its own and a merged event (same round and heat) has its race, the files of all races of that event are **one row and one export**, named after the event: race `10CD`, `10CD-cam1.jpg`. If each race has its own event, they stay apart: they were skated apart.
- If the merged `.lif` is there (not unmerged, or scored again after the unmerge), it has the results, unless the files of all the races are there and one is newer.
- **Who is in which race**: the files of the races tell it. For a merged `.lif` without them, `Lynx.evt` in the events folder does: GcpvLynx adds each lone skater after the others, so the last skater of `10CD` is the one of 10D. Skaters are matched by FinishLynx ID, not by lane: an unmerge gives the lone skater the lane of their own race, so both races can have a lane 1. If neither tells it, the image is made without the distinction and the message bar says so. It is not guessed.
- A race of the event without a `.lif`: the Event file column says "No .lif for 10D" in red, auto-export waits, and an export by hand notes it in the footer and the message bar. Reason: an image without one of the skaters is wrong.
- Two merged events with the same race (`15AB` and `15ABC`): "More than one", as for two events of one race.
- On the image: the header has `10C + 10D`; the finish lines and label borders of the first race have the finish colour, those of the second race magenta (then orange and green, for more races); their labels start with the race (`10D  L1  3:14.746`), also in the footer; the legend has an entry for each race. A colour that looks like the operator's finish or split colour is used last. Split lines keep the split colour; the label tells the race. Reason for both colour and text: the image must be clear in black and white too.
- The Results tab has a Race column for a merged race.
- With GcpvLynx's Auto unmerge on, auto-export can export a merged race twice: from `10CD-1-01.lif`, then from the unmerged files. The second replaces the first; the lone skater's lane is then the lane of their own race.
- Not seen yet: the `.evn` of a merged race on equipment. The name `(10CD-1-1).evn` follows from the other events and from `10CD-1-01.lif`.

## Export steps

`StillLynx.Core/Export/FinishImageExport.cs`. One export at a time. It runs in the background; the message bar shows each step ("Reading the results of 38D…", "Opening the event in FinishLynx…", "Camera 2 of 2…").

No copy of the race is made: FinishLynx opens the `.evn` in the events folder. Reason (decided 2026-12-19): once a race is saved the scoring computer almost never opens it again, an operator who needs to turns auto-export off, follow-up scoring is done on the secondary computer, and FinishLynx does not lock an event it opens. Versions 0.1.x copied each race to a temporary folder; the app deletes those leftovers at start.

The export id is `<race>-<yyyyMMdd-HHmmss>`, with `-2`, `-3`, … if that log already exists. It names the log and the images FinishLynx exports.

1. **Read the `.lif`** (each `.lif` of a merged race) once (`LifFile.Parse`), opened read-only with `FileShare.ReadWrite | FileShare.Delete` (FinishLynx can have it open); retry twice after 1 s. The marks are the results with a time (`LifResult.TimeValue` not null). Results without a time (DNF, DQ) get no line and are listed in the footer. A missing `.evn` stops the export here.
2. **Connect** to the render FinishLynx (5 s timeout).
3. **EventOpen** the `.evn` by its full path. Not quoted, though the name has spaces and parentheses: confirmed on equipment (see check 1). A file name alone replies `Error`.
4. **Find the windows**: `ImageGetInfo` for window 1, 2, … until it does not reply `Ok`, at most 9. None: stop ("The event has no image").
5. **For each window w:**
   1. `ImageDraw;Window=w;Zoom=100%;` then `ImageGetInfo;Window=w;Options=;` → width, height, orientation, rate, first and last time.
   2. For each mark with time t:
      - t before `FirstTime` or after `LastTime`: no line; the footer lists it as "not in the image".
      - Else `ImageDraw;Window=w;HashTime=<t>;` then `ImageGetInfo;Window=w;Options=96;` → `Hash` x and the frame `Time`.
      - If |frame time − t| > 2 / rate: the time is in a capture gap. Draw the line dotted (whatever line style is chosen); the footer lists it as approximate.
   3. `ImageExport;Window=w;Area=0a,0a,-1a,-1a;File=stilllynx-<export id>-cam<w>;`. A name only: FinishLynx writes it to its output folder (the results folder) and replies `Error` for a path.
   4. Read it from the results folder, opened exclusively (so not while FinishLynx still writes it); retry for up to 2 s. If it is missing or not width × height, stop with an error.
   5. Draw the overlays (next section) and write the result to the output folder.
6. **At the end**, also after an error: delete `stilllynx-<export id>-cam*.jpg` from the results folder, and write the log.

Do not keep anything from one export to the next in FinishLynx. Each export opens the event again. Reason: someone can use the render FinishLynx in between.

Errors stop the export and name the step: "Could not connect to FinishLynx at 127.0.0.1:7001", "FinishLynx did not open the event (EventOpen replied Error)", "FinishLynx did not export camera 2". The Log tab shows the commands and replies.

## Remote-control client

`StillLynx.Core/RemoteControl/LynxRemoteClient.cs`.

- `TcpClient`; one connection per export, closed at the end.
- `SendAsync(command)`: writes `command + "\r"` (ASCII; CR alone, see "Line end"); reads lines until a `Reply=` after the echo of the command. A reply before the echo is left over from an earlier command and is skipped. Timeout 30 s per command.
- Each export logs the connection (commands, raw data received, replies, skipped lines) to `<export id>.log` in the log folder (see Settings).
- One command at a time. Reason: the protocol has no request IDs.
- Reply: `Ok`, `Error` or `Unknown`, and the `Name=Value` pairs. `Error` and `Unknown` throw `LynxRemoteException` with the command.
- Only a value with `;` is quoted (`File="...";`). A quoted path made FinishLynx fail to open the file (check 1).
- Times are written as `m:ss.ffff` (invariant culture) and read with `LifFile.ParseTime`.
- Helpers: `EventOpenAsync(path)`, `GetImageInfoAsync(window, options)`, `SetZoomAsync(window, percent)`, `HashTimeAsync(window, time)`, `ExportAsync(window, path)`.

## Overlays

`StillLynx.Core/Render/FinishImageRenderer.cs`, with SkiaSharp. Input: the JPEG and the marks `(x, lane, time text, approximate)`. Output: a JPEG (quality 92).

- **Crop**: from the first mark − margin to the last mark + margin, clamped to the image; or the full image (setting). Reason: with auto-capture the image also holds every lap crossing before the finish.
- **Cut gaps** (with crop, a setting): where two neighbouring finish columns are more than 2 × gap margin + 12 px apart, the stretch between them is cut out, keeping the gap margin next to each finish. The pieces are joined by a 12 px dark band with a zigzag. Marks in a cut (splits) are not drawn. Reason: lapped skaters pass between the finishers.
- **Line**: 1 px, full height, at column x: yellow with a 1 px dark outline each side, so it shows on ice and on dark suits. Dashed if approximate.
- **Split line**: at each result's last split in the `.lif` (field 11, `time (lap),…`; the last item with a time), in the split colour, when that time is on the camera's image; a split on no image is left out without a note. It is drawn under a finish line on the same column. Split labels go in rows up from the bottom of the image, finish labels in rows down from the top; each label has a border in its line's colour (an empty label, from an empty template, has no box), and the header has a legend (a sample of each colour, "Finish" and "Last split") at its right. Settings > Labels: the two legend texts (default: those words in the app's language; empty: no entry). Default labels puts the templates and legend texts back. The crop follows the finish lines only; a split outside it is not drawn. Settings > Image: the colour (`#RRGGBB`, or a swatch) and whether to draw the outline. Without the outline the frames beside the line stay visible.
- Check 3 (2026-12-17): the lines were on the skaters on both cameras.
- **Label** at the top of the line: lane and time, `L4  2:47.652` (the time as in the `.lif`). White text on a dark, slightly transparent box. Labels that would overlap go on a second or third row. Lines so close that a label beside one would cover the next form a group: the left half of the group's labels go left of the group, the rest right of it, so no label covers a line of the group; a label not beside its own line has a leader to it (a line in its colour at the label's middle, with a dot on its line). Reason: skaters can finish within a few pixels of each other, and a label between two lines was ambiguous.
- **Header** above the image (not over it): race number, event name, camera (window number), the time of the export.
- **Footer**: results without a time (`DNF  L5`) and marks not in the image or approximate.
- **JPEG**: colour at full resolution (4:4:4). Reason: the usual 4:2:0 halves the colour resolution, and a 1 px yellow line turns grey.
- **File**: `<race>-cam<w>.jpg` in the output folder, for example `38D-cam1.jpg`. An existing file is replaced (write to `.tmp`, then replace). Reason: an export after a correction replaces the old image.
- The message bar at the end says where the files are and has an Open Folder button.

## Tests

- `.lif` reading and the scanner: copied with their tests.
- Event file matching: spaces and parentheses in names, zero-padded and not, none, two.
- Merged races: unmerged, still merged, scored again, a file missing, two merged events, `Lynx.evt` without the race.
- `LynxRemoteClient` with a fake server (`TcpListener` that echoes and replies from a script): echo and reply in one packet and in many small packets, `Error`, no reply (timeout), connection closed.
- Export steps with a fake client and file system: the commands and their order, window count, times outside the image, capture gaps, the paths as FinishLynx sees them, cleanup that skips locked folders.
- Renderer: lines at the right columns (read the pixels back), crop limits, labels that do not overlap.
- On equipment: checks 1–7, then one race exported and checked by eye.

## Build and packages

- `./test.sh`: all tests. `./run.sh`: build and run (on macOS from an app bundle, for the Dock icon).
- `./build.sh [version]`: runs the tests, then makes `dist/StillLynx-<version>-windows-x64.zip` (one self-contained exe, README, licence) and `dist/StillLynx-<version>-macos-arm64.zip` (a self-contained `StillLynx.app` for Apple Silicon, ad-hoc signed, not notarized). Run it on macOS: `codesign` signs the app there.
- GitHub Actions, as in GcpvLynx and WebLynx: `tests.yml` builds and tests on every push and pull request, on Windows and macOS, builds the packages, and starts the Windows exe to check that it shows a window. `release.yml` (run by hand, with major, minor or patch) takes the next version after the latest `v*` tag, runs `./build.sh <version>` on macOS, and makes the tag and a GitHub release with both zips.
- The Mac zip keeps extended attributes: `codesign --deep` stores the signatures of the `.dll` files in them. The Windows zip does not (they would be `._` files).
- `etc/strings.py` writes `Strings.resx` and `Strings.fr.resx`. `etc/icon/make-icon.cs` draws the icons (`dotnet run etc/icon/make-icon.cs`).
