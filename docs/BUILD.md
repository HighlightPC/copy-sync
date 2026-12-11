# Building HPC Copy&Sync

## Requirements

- [.NET SDK](https://dotnet.microsoft.com/download) 8 or newer (Windows or Linux)
- Python 3 – only if you change the help texts
- No external libraries: the program uses only the .NET Framework 4.8 and Windows itself. On the first build the SDK downloads the .NET Framework reference assemblies from NuGet (internet connection needed once).

## Build

The order matters, because the setup embeds the finished program:

```
dotnet build src -c Release
dotnet build setup -c Release
```

Results:

| File | Content |
| --- | --- |
| `src/bin/Release/net48/HPC-CopySync.exe` | the program – a single file that also runs without installation |
| `setup/bin/Release/net48/HPC-CopySync-Setup.exe` | the installer |

To build everything including the portable ZIP in one step (Linux, macOS, Git Bash or WSL):

```
tools/build_release.sh
```

The release files are written to `dist/`.

## Help

The help is written in Markdown and is the single source for both the online version and the help built into the program:

| File | Purpose |
| --- | --- |
| `docs/de/Hilfe.md`, `docs/en/Help.md` | the texts |
| `docs/img/de`, `docs/img/en` | the screenshots |
| `src/Hilfe/hilfe-de.html`, `hilfe-en.html` | generated single-file HTML, embedded in the program |

After changing a help text or a picture:

```
python3 tools/build_help.py
dotnet build src -c Release
```

The generated HTML files are checked in so that the program can be built without Python.

## Source overview

| File(s) | Content |
| --- | --- |
| `Program.cs` | start, command line, error log |
| `MainForm*.cs` | main window: layout, logic, queue, reports, tasks, tools |
| `Core.cs`, `Engine.cs` | options, robocopy command line, running and reading robocopy |
| `Safety.cs` | checks before a run, versions, verification |
| `Planner.cs`, `PlannerDialogs.cs`, `TaskDialogs.cs` | scheduled tasks (Windows Task Scheduler) |
| `Report.cs` | HTML and PDF reports |
| `Theme.cs`, `Dialogs.cs` | colors, controls and message boxes – shared with the setup |
| `Layout.cs`, `RunPanel.cs`, `Scroll.cs`, `SwapButton.cs`, `FolderPicker.cs` | further interface parts |
| `Help.cs` | help dots, pop-ups, opening the built-in help |
| `Lang.cs`, `Sprachen/` | language system and language packs |
| `Prefs.cs`, `AppPaths.cs` | program settings, data folders, portable mode |
| `Updates.cs` | notice of new versions (GitHub releases API, once a week) |
| `Mail.cs`, `MailDialog.cs` | report by e-mail after scheduled tasks (SMTP settings, message, sending) |
| `MailOAuth.cs` | Microsoft 365 / Gmail sign-in (OAuth 2.0 with PKCE, loopback redirect), token store (DPAPI), sending via Graph / Gmail API; app IDs in `OAuthApps` |
| `Diag.cs` | diagnostic log: errors that are caught and skipped (`catch (Exception dx) { Diag.Ignored(dx); }` instead of an empty `catch { }`) |
| `Integration.cs`, `ToolDialogs.cs` | Explorer context menu, network logon and other tools |

## Where the program stores data

| Mode | Folder |
| --- | --- |
| installed / normal | `%APPDATA%\HPC CopySync`, reports in `Documents\HPC CopySync Berichte` |
| portable (`portable.txt` next to the program) | `Daten` next to the program |

## Testing

### Automated tests

The folder `tests/` holds a small test program without external packages. It checks the parts that decide what is shown and what is deleted:

- reading robocopy's output (summary in German and English, sizes like `1,5 g`, file, folder, percent and error lines),
- the live progress (files, bytes, progress within a file, with and without `/MT`),
- delete guard, two-way sync with deletions, robocopy switches per mode, reading a robocopy command,
- the program's command line and exit codes,
- the same version number in every place (see "Publishing a release").

Run them with

```
tools/run_tests.sh            # all tests
tools/run_tests.sh Fortschritt   # only tests whose name contains "Fortschritt"
```

On Windows (Git Bash) the test program runs directly; on Linux and macOS it needs Mono (`mono-runtime` plus `libmono-system-windows-forms4.0-cil`, `libmono-system-runtime-serialization4.0-cil`, `libmono-system-management4.0-cil` and `libmono-system-xml-linq4.0-cil` on Ubuntu). GitHub Actions runs the tests for every pull request and every push; a failing test stops the build and therefore the release.

New robocopy output belongs in `tests/RoboOutput.cs` – as robocopy prints it, with anonymous paths.

### Manual check on Windows before a release

The tests use recorded robocopy output. Before a release, please check at least:

1. a test run and a real run for Copy, Move and Synchronize with a small test folder,
2. that file and folder dates in the destination match the source,
3. the installer: install, update over an older version, uninstall,
4. the portable version: nothing is written outside the program folder,
5. both languages and light/dark mode,
6. the progress display (a core feature) – percent, amount and remaining time must move steadily and never run ahead:
   - one large file (several GB) with the default settings (copied without `/MT`, percent within the file),
   - many small files with `/MT` (default),
   - a copy to a NAS or network share,
   - a retry: pull the network cable or lock a file (e.g. open a `.pst` in Outlook) during the copy – the display must pause, not jump ahead,
   - the analysis of a large folder: it shows how many folders and files it has scanned so far.

Useful for automated checks: the environment variable `HPC_COPYSYNC_HELP_NOOPEN=1` prevents the help from opening a browser.

Features that depend on Windows itself (Task Scheduler, OneDrive, native scroll bars, rounded menus on Windows 11) cannot be checked on Linux – please test changes in these areas on real Windows.

## Publishing a release

Releases are published by GitHub Actions on `main`:

1. Raise the version (`src/RobocopyUI.csproj`, `setup/Setup.csproj`, `setup/SetupEngine.cs`, `src/MainForm.cs`, `src/Sprachen/en.lang.json`, setup name in the help) and add a `## <version>` section to `CHANGELOG.md`.
2. Add the German release notes as `docs/release-notes/Neu-in-<version>.txt`.
3. Run `tools/run_tests.sh` – it also checks that the version number is the same everywhere.
4. Merge into `main`. The build then creates the tag `v<version>` and publishes the release with setup, portable ZIP, `SHA256SUMS.txt` and the release notes (`tools/publish_release.sh`). Without the release notes file nothing is published.
5. winget: after the release is published, run `python3 tools/winget_manifest.py` and submit the new manifests (see [winget/README.md](../winget/README.md), German).
