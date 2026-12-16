<p align="center">
  <img src="assets/logo.png" width="128" alt="Subtitle UTF-8 Fixer logo">
</p>

<h1 align="center">Subtitle UTF-8 Fixer</h1>

<p align="center">
  A Windows service and tray app that watches your movie and TV folders and, next to every new subtitle file,<br>
  writes a clean <b>UTF-8 copy with a language code</b>: <code>Movie.srt</code> → <code>Movie.he.srt</code>.
</p>

<p align="center">
  <img src="docs/screenshots/main-activity.png" width="760" alt="Main window: recent activity">
</p>

## Why

Subtitles downloaded from the internet are often saved in old regional encodings (Windows-1255 for Hebrew, Windows-1251 for Russian, Windows-1250 for Polish, GBK for Chinese, and so on). TVs, Plex, Jellyfin, Kodi and most players expect UTF-8. Given anything else, they show `àðé ìà éåãò` or `Ïðèâåò` instead of the actual text. File names often don't say which language a subtitle is in either, so players can't label or pick it.

Subtitle UTF-8 Fixer handles both automatically, as soon as a file appears:

- **It works out the real encoding.** It checks the text itself instead of guessing from the file name or the system locale.
- **It works out the language from the text** and adds the standard code to the name: `.he`, `.en`, `.fr`, `.ru`, `.zh` and so on.
- **It never touches the original.** It writes a new file next to it, so torrents keep seeding and nothing is lost.

## Features

- **Runs as a Windows Service.** It starts with Windows, before you sign in, and restarts itself if it ever crashes.
- **Watches any number of folders**, subfolders included. It reacts to new files, whole folders moved in, and partial downloads that get renamed (`.!qB`, `.part`).
- **Waits for files to finish.** A file is only processed once it's complete and nothing is writing to it.
- **Catches up.** It scans everything when it starts, when you add a folder, and every few hours, so files that arrived while it was off are handled too.
- **Tray icon and main window:**
  - live status, with **Scan now** and **Pause/Resume** buttons
  - recent activity (double-click a row to show the file in Explorer)
  - adding and removing folders
  - notifications and start with Windows.
- **Tray icon states:** green ✓ watching, grey ❚❚ paused, orange ! needs attention, red × service not running.
- **Safe by design:**
  - originals are opened read-only
  - existing files are never overwritten
  - running it twice changes nothing
  - files it can't identify with confidence are left alone and listed under "Needs attention".

## What it does to a file

| You have | You get (next to it) |
|---|---|
| `Movie.srt` (Hebrew, Windows-1255) | `Movie.he.srt` (UTF-8) |
| `Movie.srt` (Polish, Windows-1250) | `Movie.pl.srt` |
| `Show.S01E01.srt` (Chinese, GBK) | `Show.S01E01.zh.srt` |
| `Movie.srt` (UTF-8, but no language code) | `Movie.fr.srt`, copied with the code added |
| `Movie.srt` (UTF-8 holding garbled text: `àðé`, `Ïðèâåò`, `trÃ¨s`) | the repaired text, e.g. `Movie.he.srt` |
| `Movie.Heb.srt` (Windows-1255) | `Movie.he.srt` (the tag is normalised) |
| `Movie.he.srt` (Windows-1255) | `Movie.utf8.he.srt`, because the name is already taken |
| `Movie.en.srt` (already UTF-8) | nothing to do |
| VobSub `.sub`/`.idx` (images) | nothing to do |

Copies are written as UTF-8 with a BOM, which the widest range of TVs and players read correctly. The copy keeps the original's date.

## Supported languages and encodings

**Encodings:**
- UTF-8, with or without a BOM, and UTF-16
- Windows-1250 (Central European), 1251 (Cyrillic), 1252 (Western), 1253 (Greek), 1254 (Turkish), 1255 (Hebrew), 1256 (Arabic), 1257 (Baltic) and 874 (Thai)
- Shift_JIS (Japanese), GBK (Simplified Chinese), Big5 (Traditional Chinese) and CP949/EUC-KR (Korean)
- Repairs UTF-8 files that hold garbled text: a legacy file that was misread and saved again, or text encoded twice.

**Languages detected from the text (41):**
- **Latin script:** English, French, Spanish, Portuguese, Italian, German, Dutch, Swedish, Danish, Norwegian, Finnish, Estonian, Polish, Czech, Slovak, Hungarian, Romanian, Croatian, Serbian, Slovenian, Turkish, Lithuanian, Latvian, Indonesian, Malay, Vietnamese
- **Other scripts:**
  - Cyrillic: Russian, Ukrainian, Bulgarian, Serbian, Macedonian, Belarusian
  - Hebrew
  - Arabic script: Arabic, Persian, Urdu
  - Greek, Thai, Hindi
  - Chinese, Japanese, Korean

**Language tags already in a file name are understood** in all common forms: `.he`, `.heb`, `.Hebrew`, `.Eng`, `_Eng`, `English.srt`, `English(SDH).srt`, `.en.forced`, `.pt-BR`/`pb`, `chs`/`cht` and so on. If the text is too short to tell its language, the name is used instead.

A file in a language outside this list isn't guessed: it's left alone and listed under "Needs attention".

### How the detection stays reliable

For a legacy file, every candidate code page is tried. One is accepted only if all three of these hold:
1. The decoded text clearly reads as a language.
2. That language is normally written in that code page.
3. Practically every accented or non-Latin character is a real letter of that language.

That last rule is what keeps English with a few `é` from turning into Hebrew, Polish `ł` from turning into `³`, and Russian from turning into Arabic. Close relatives such as Croatian/Serbian, Danish/Norwegian and Czech/Slovak trust the language already in the file name. A file that isn't clear enough is skipped and reported, never guessed.

## Install

**Requirements:** Windows 10 or 11 and the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0). The installer builds the app from this source.

Open PowerShell **as Administrator** in the repository folder and run:

```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\install.ps1 -Folders 'D:\Movies','D:\TV Shows'
```

The installer:
- builds the app and copies it to `C:\Program Files\SubtitleUtf8Fixer`
- registers the service (Automatic, Delayed Start, restarts on failure) and starts it
- sets the tray icon to start when you sign in, and starts it now.

`-Folders` is optional and only used on the first install. You can always add or remove folders in the tray app. Run the same command again to update: your settings are kept.

To uninstall:

```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\uninstall.ps1    # add -RemoveData to delete settings and logs
```

The fixed subtitle copies are ordinary files and stay where they are.

## Using it

Click the tray icon to open the main window:

| Recent activity | Watched folders | Options |
|---|---|---|
| ![Recent activity](docs/screenshots/main-activity.png) | ![Watched folders](docs/screenshots/main-folders.png) | ![Options](docs/screenshots/main-options.png) |

Right-click the icon for a quick menu.

## Files

| What | Where |
|---|---|
| Settings (watched folders) | `C:\ProgramData\SubtitleUtf8Fixer\settings.json` |
| Service log | `C:\ProgramData\SubtitleUtf8Fixer\logs\service-YYYYMMDD.log` |
| Tray preferences and errors | `%AppData%\SubtitleUtf8Fixer\` |

`settings.json` also holds `stabilitySeconds` (how long a file must stay unchanged, default 5) and `periodicRescanHours` (default 6, 0 turns it off).

## Preview without changing anything

The service exe has a dry-run mode. It lists what it *would* do to every subtitle in a folder and writes nothing:

```powershell
& "C:\Program Files\SubtitleUtf8Fixer\Service\SubtitleUtf8Fixer.Service.exe" --dry-run "D:\Movies"
```

## Building and development

```powershell
dotnet build
dotnet test
```

| Project | What it holds |
|---|---|
| `src/SubtitleUtf8Fixer.Core` | encoding and language detection, file naming, processing, settings, the pipe protocol |
| `src/SubtitleUtf8Fixer.Service` | the Windows Service: folder watchers, the processing queue, scans, and the named pipe for the tray |
| `src/SubtitleUtf8Fixer.Tray` | the tray icon and main window (WinForms) |
| `tests/SubtitleUtf8Fixer.Core.Tests` | xUnit tests: every language, in every encoding it's normally saved in |

**Running the service as a console app**, against a separate test setup:
```powershell
$env:SUBTITLEFIXER_DATA_DIR = "$env:TEMP\subfix-dev"; $env:SUBTITLEFIXER_PIPE = "SubtitleUtf8Fixer-dev"
dotnet run --project src/SubtitleUtf8Fixer.Service
```
To point the tray at it, set the same `SUBTITLEFIXER_PIPE` before starting the tray.

**Developer switches on the tray exe:**
- `--screenshot <folder> [--demo]` renders every tab of the main window to PNG files. `--demo` uses made-up data; that's how the images in this README were made.
- `--export-icon <folder>` regenerates `app.ico` and the logo previews. The logo is drawn in code, in `src/SubtitleUtf8Fixer.Tray/Logo.cs`.

## License

[MIT](LICENSE) © 2026 Ben
