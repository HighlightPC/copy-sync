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
| `Integration.cs`, `ToolDialogs.cs` | Explorer context menu, network logon and other tools |

## Where the program stores data

| Mode | Folder |
| --- | --- |
| installed / normal | `%APPDATA%\HPC CopySync`, reports in `Documents\HPC CopySync Berichte` |
| portable (`portable.txt` next to the program) | `Daten` next to the program |

## Testing

There is no automated test suite in the repository yet. Before a release, please check at least:

1. a test run and a real run for Copy, Move and Synchronize with a small test folder,
2. that file and folder dates in the destination match the source,
3. the installer: install, update over an older version, uninstall,
4. the portable version: nothing is written outside the program folder,
5. both languages and light/dark mode.

Useful for automated checks: the environment variable `HPC_COPYSYNC_HELP_NOOPEN=1` prevents the help from opening a browser.

Development and the automated checks so far were done on Linux with Mono and a simulated `robocopy`; the publisher tests every release manually on Windows. Features that depend on Windows itself (Task Scheduler, OneDrive, native scroll bars, rounded menus on Windows 11) cannot be checked on Linux – please test changes in these areas on real Windows.

## Publishing a release

Releases are published by GitHub Actions on `main`:

1. Raise the version (`src/RobocopyUI.csproj`, `setup/Setup.csproj`, `setup/SetupEngine.cs`, `src/MainForm.cs`, `src/Sprachen/en.lang.json`, setup name in the help) and add a `## <version>` section to `CHANGELOG.md`.
2. Add the German release notes as `docs/release-notes/Neu-in-<version>.txt`.
3. Merge into `main`. The build then creates the tag `v<version>` and publishes the release with setup, portable ZIP, `SHA256SUMS.txt` and the release notes (`tools/publish_release.sh`). Without the release notes file nothing is published.
