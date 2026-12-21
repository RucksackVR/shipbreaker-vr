# ShipbreakerVR Launcher

A single small exe (`ShipbreakerVR-Launcher.exe`, about 90 KB, .NET Framework 4.8, which every Windows 10/11 has) that
players download and put anywhere. It

- finds the game (Steam with every library, GOG, Epic; or a folder chosen by hand; the Xbox / Game Pass version cannot
  take mods),
- lists the mod's releases on GitHub and installs, updates, switches back to an older version or removes the mod,
- installs a release ZIP from disk (test builds),
- updates itself from GitHub,
- sets the folder for the mod's own posters (`BepInEx\ShipbreakerVR-Poster`), opens it, and puts a shortcut to it on
  the desktop,
- starts the game (through Steam for a Steam copy).

The window is in English; the flag at the top right opens a menu with German, Spanish, French, Italian, Portuguese (Brazil) and Chinese (see "Language" below).

## What installing and removing do

- A release ZIP holds the files in the game's layout (see `tools/build-release.sh`). The launcher copies them and
  writes an installation record into the game folder, not next to itself, so a launcher that was deleted and
  downloaded again knows exactly what to update and remove:
  - `BepInEx\ShipbreakerVR-Installation.json` for the launcher: version, source, date, launcher version, every
    installed file with size and SHA-256, whether BepInEx was there before the mod, and a history of installs and
    updates;
  - `ShipbreakerVR-Installation.txt` in the game folder, the same for people: what is installed, what is kept, how to
    remove it by hand, the file list and the history.
  The launcher also uses the record to find missing or changed files ("Reinstall" repairs them).
- **Update** = removal of the old version plus installation of the new one, as one step. Files the new version no
  longer has are gone afterwards.
- **Removal** deletes the listed files, the folders that belong to the mod alone (`BepInEx\plugins\ShipbreakerVR`,
  `Shipbreaker_Data\UnitySubsystems\UnityOpenXR`) and BepInEx's loader (`winhttp.dll`, `doorstop_config.ini`,
  `.doorstop_version`, `BepInEx\core`, `BepInEx\cache`). BepInEx stays when other BepInEx plugins, patchers or scripts
  are installed, or when it was in the game folder before the launcher first installed the mod. An installation made by hand (no list) is removed by the list of files the releases up to 0.34 had.
- **Always kept:** `BepInEx\config` (the mod's own config file only goes when the player ticks "also delete the mod's
  settings"), the own posters, and the save games (they are not in the game folder at all, but in
  `%USERPROFILE%\AppData\LocalLow\Blackbird Interactive`). Settings files a ZIP might carry never overwrite existing ones.
- Every file that is removed or overwritten is first moved to `ShipbreakerVR-launcher-backup` in the game folder. If
  anything fails, the game folder is put back as it was; on success the backup is deleted.
- Nothing happens while the game is running, and the window cannot be closed while the game folder is being changed.
- A developer build in `BepInEx\scripts` (ScriptEngine) is left alone; the launcher warns that it would load twice.

## Safety: what the launcher can touch at all

The launcher changes files in a folder full of other people's files (the game's, other mods'), sometimes as
administrator. So which paths it may touch is decided in one place (`GamePaths`) and enforced for every single file
and folder by `FileTransaction`, whatever asks for it: a release ZIP, the installation record or a journal.

- **Only the mod's places.** `BepInEx\plugins\ShipbreakerVR`, `Shipbreaker_Data\UnitySubsystems\UnityOpenXR`, the two
  OpenXR DLLs in `Shipbreaker_Data\Plugins\x86_64`, the three documents and `images\*.svg` in the game folder, the
  installation record, BepInEx's loader (`winhttp.dll`, `doorstop_config.ini`, `.doorstop_version`, `BepInEx\core`,
  `BepInEx\cache`, `BepInEx\LogOutput.log`) and, to create only, `BepInEx\config`. Anything else is refused: the game's
  own files, other mods' folders, every path outside the game folder.
- **Plain paths only.** No drive letter, no `..`, no wildcards, no device names, nothing that ends in a dot or space;
  the resolved path must lie inside the game folder, and no folder on the way to it may be a junction or symbolic link
  (a link could lead anywhere on the PC). The game folder itself is never a drive, a Windows folder, the programs
  folder or the user's folder.
- **A release ZIP** with a single file outside those places is not installed at all, and nothing changes. A newer
  release with a new kind of file therefore needs a newer launcher first; the message says so.
- **The installation record** lies in the game folder, where anything can write. Entries that do not name one of the
  mod's places are passed over, so a damaged or tampered record can at worst name the mod's own files.
- **Someone else's BepInEx stays as it is.** When BepInEx was there before the mod, or other plugins, patchers or
  scripts use it, the ZIP's loader files do not replace the existing ones (only missing ones are added), and removal
  leaves the loader. What the mod itself once brought stays listed as its own, so it goes with the mod once nobody
  else uses it.
- **Someone else's document of the same name stays.** An `INSTALL.md` or `images\...svg` that is in the game folder
  without having been the mod's is neither replaced nor removed later.
- **Settings** are created when missing and never replaced; of them only the mod's own file is ever deleted, on request.
- **A run that was cut short** (the PC went off, the program was ended): each step is written to a journal in the
  backup folder before it is done. The next launcher finds the journal, offers to put the game folder back as it was
  before that run, and does so in any case before its next change.
- **No other programs for file work.** The poster folder's junction is made through Windows itself, not with
  `cmd /c mklink`; Explorer is started by its full path.

The tests in `LauncherTests.cs` under "Safety" try each of these against a made-up game folder: foreign files in a
ZIP, a tampered record, a tampered journal, links in the way, Windows and drive roots as the "game folder".

## Own posters

The mod reads its pictures from `BepInEx\ShipbreakerVR-Poster`. When the player picks another folder, the launcher
moves the pictures there and turns `BepInEx\ShipbreakerVR-Poster` into a junction to it. That works with every release
of the mod and needs no administrator; removing or updating the mod leaves the junction and the pictures alone, and
"Default folder" only removes the junction. Network folders do not work for junctions.

## Releases the launcher understands

Repositories are set in `LauncherConfig.cs` (`DefaultModRepo`, `DefaultLauncherRepo`). Until the final organization is
set up they can be changed without a new build in `%APPDATA%\ShipbreakerVR-Launcher\settings.ini`:

```
ModRepo=owner/name
LauncherRepo=owner/name
```

- **Mod:** a release with an asset `ShipbreakerVR-<version>.zip` (e.g. `ShipbreakerVR-0.35.0.zip`). Releases marked as
  pre-release, or with a suffix (`ShipbreakerVR-0.35.0-test.zip`), show only with "Show test versions".
- **Launcher:** only a release tagged `launcher-v<version>` (e.g. `launcher-v0.2.0`) with an asset
  `ShipbreakerVR-Launcher.exe`. The launcher offers the update when that version is higher than its own
  (`<Version>` in the csproj). If both live in one repository, mark launcher releases so they do not become GitHub's
  "Latest" release of the mod (or keep the launcher in its own repository).
- GitHub's SHA-256 of an asset is checked after the download (assets uploaded since mid-2025 have one).
- The public API allows 60 requests per hour per computer; the launcher makes one or two per start.

## Update notices

On start (and with the refresh button, a circular arrow) the launcher asks GitHub for releases. Two bars appear above the sections when there is
something new:

- **Mod-Update**: the newest release (test versions only when "Show test versions" is on) is newer than the installed
  mod. "Update now" installs it the same way as the install button; settings, posters and save games stay.
- **Launcher-Update**: a `launcher-v<version>` release with `ShipbreakerVR-Launcher.exe` is newer than the running
  launcher. "Update launcher" downloads it, replaces the exe and restarts it.

"What's new?" opens the release page. So the launcher can be the one download people get; new mod and launcher
versions reach them from there.

## Trademark notice, small screens, game search

- Under the header's stripes: a small-print notice that Hardspace: Shipbreaker is a trademark of Blackbird
  Interactive and that ShipbreakerVR is an unofficial fan mod, not affiliated with or endorsed by them.
- The window scrolls when it is lower than its content (laptops, large Windows scaling); on a big screen the log
  takes the room that is left.
- The game is searched in Steam (every library), GOG (registry and the usual GOG Games / GOG Galaxy folders) and
  Epic; a folder can be chosen by hand. A folder in Windows or one of its subfolders, a whole drive or a user folder
  is never taken, whether found, saved or chosen (GamePaths.Root).
- The posters' default folder is `BepInEx\ShipbreakerVR-Poster` in the game folder, created with the first install.

## Language

English by default. The flag at the top right of the header shows the language in use; a click opens a menu with
English, Deutsch, Español, Français, Italiano, Português (Brasil) and 简体中文. Choosing one rebuilds the window in the same place and saves
`Language=<code>` (`en`, `de`, `es`, `fr`, `it`, `pt`, `zh`) in `settings.ini`. `--language=<code>`, `--german` and `--english` on
the command line override it for one start.

The code holds every text in German and English (`Loc.T("…", "…")`, with values `Loc.F($"…", $"…")`). Spanish, French,
Italian, Portuguese (Brazil, as in the game) and Chinese are in `Translations.cs`, looked up by the English text; a test fails when a text of the code is missing
there or when the table holds one the code no longer uses. They are machine translations and should be read over by
native speakers. The license texts and the disclaimer stay in their original language. For Chinese the window uses
Microsoft YaHei UI, and the title card's typeface takes its characters from there too.

## Look

Dark panels with the yellow and the typeface of the mod's title card (Rajdhani, Indian Type Foundry, SIL Open Font
License 1.1; the fonts and `Fonts/Rajdhani-OFL.txt` are built into the exe). The header shows
"HARDSPACE SHIPBREAKER VR / MOD LAUNCHER" over a picture:

- `header.jpg` or `header.png` next to the exe or in `%APPDATA%\ShipbreakerVR-Launcher`, if there is one;
- otherwise a space scene drawn in code (made for the launcher).

No picture is built into the exe. A screenshot of the game shows the game's assets: do not put one into the repository
or a release without clearing that first (see "No game files" in `CLAUDE.md`); the file next to the exe is meant for
local testing. The game's logo is not used, only its name in the launcher's own typeface.

## Licenses and disclaimer

A button framed in yellow at the bottom of the window ("Licenses and disclaimer") opens a window with every license that matters
for launcher and mod, built into the exe from the repository at build time, so the exe handed on alone carries them:

- ShipbreakerVR (mod and launcher): `LICENSE` (MIT), `DISCLAIMER.md`, the trademark notice;
- built into the launcher: the Rajdhani typeface's SIL Open Font License (it asks for its text to be easy to see);
- installed with the mod: `THIRD-PARTY-NOTICES.md` and every file of `licenses/` (a new file there shows up by itself;
  a test checks that none is missing). When the mod is installed, a button opens its license folder in the game folder.

Markdown files are shown as running text (paragraphs joined, tables as blocks). Before the first installation the
disclaimer is shown to be agreed to; `DisclaimerAccepted` in `settings.ini` holds a fingerprint of its text, so a
changed disclaimer is asked for once more. The release ZIP also puts `THIRD-PARTY-NOTICES.md` into the mod's
`licenses` folder (`tools/build-release.sh`), so it is there even when another file of that name in the game folder
is left alone.

## Icon

The exe and every window carry the RucksackVR backpack (`RucksackVR.ico`, 16 to 256 px, made from the channel's
profile sketch with a transparent background).

## Building and testing

```
dotnet build launcher/ShipbreakerVR.Launcher -c Release
dotnet test launcher/ShipbreakerVR.Launcher.Tests -c Release
```

The exe is `launcher/ShipbreakerVR.Launcher/bin/Release/ShipbreakerVR-Launcher.exe`; only that file is distributed.
The tests run under .NET 8 and .NET Framework 4.8 and install into made-up game folders in the temp folder.
`--game <folder>` starts the launcher on a given game folder (for testing with a copy).

The launcher's own data: `%APPDATA%\ShipbreakerVR-Launcher` (`settings.ini`, `launcher.log`); downloads go to
`%TEMP%\ShipbreakerVR-Launcher`.

## Open points

- The exe is not code-signed: Windows SmartScreen shows "Windows protected your PC" on first start ("More info" → "Run
  anyway"), and some virus scanners distrust programs that download and replace themselves. Signing needs a
  certificate.
- The poster folder could later also be a setting in the mod's config instead of a junction.
