# HPC Copy&Sync

[![Latest release](https://img.shields.io/github/v/release/HighlightPC/copy-sync?label=Release)](../../releases/latest) [![Build and tests](https://github.com/HighlightPC/copy-sync/actions/workflows/build.yml/badge.svg?branch=main)](https://github.com/HighlightPC/copy-sync/actions/workflows/build.yml) [![License: GPL-3.0](https://img.shields.io/badge/License-GPL--3.0-blue)](LICENSE) ![Windows 10 | 11](https://img.shields.io/badge/Windows-10%20%7C%2011-0078D4)

**Copy, move and synchronize folders on Windows – and keep the original dates.**

Copy&Sync is a friendly graphical front end for `robocopy`, the reliable copy tool that ships with Windows. It keeps the "Created" and "Modified" dates of files *and folders*, shows beforehand what will happen, and checks afterwards that everything really arrived.

🇩🇪 [Deutsche Fassung dieser Seite](README.de.md)

🌐 **Website with screenshots and download (German):** [highlight-pc.de/copy-sync](https://www.highlight-pc.de/copy-sync/)

![The main window](docs/img/en/fenster.png)

## Features

- **Accurate progress** – percent, speed and remaining time update live, also within large files and with multi-threading
- **Four clear modes** – Copy, Move, Synchronize (mirror) and Two-way sync, each explained in plain words
- **Safe synchronizing** – delete guard (stops when the source is empty or too much would be deleted), preview of changes as a list, two-way sync with optional propagation of deletions
- **Starts by itself** – watch a folder, or run a task when a drive is plugged in; open files can be read via a shadow copy (VSS)
- **Original timestamps** – for files and folders, including a final pass that restores folder dates Windows changes while copying
- **Test run first** – see what would be copied or deleted without changing anything
- **Verification** – quick (size and date) or thorough (byte by byte) after copying
- **Safety net** – keep versions of everything that would be overwritten or deleted
- **Error list** with reasons, tips and "Retry" for just the failed files
- **Reports** as PDF or HTML, e.g. as proof for customers – also by e-mail after scheduled tasks (SMTP, or Microsoft 365 and Gmail with browser sign-in)
- **Profiles, queue and scheduled tasks** – built on the Windows Task Scheduler
- **Network and NAS friendly** – UNC paths, login profiles for several shares, 2-second tolerance, speed limit, SMB compression
- **OneDrive aware** – re-checks folder dates in synchronized destinations
- **Modern interface** – light and dark mode, three themes, movable tiles, detachable output, slim scroll bars
- **Built-in illustrated help** (F1) and small "?" help dots on every tile
- **German and English**, extendable with your own language packs
- **Installer or portable** – a single `.exe`, no additional runtime to install on Windows 10/11

## Download

Download the latest version directly:

| File | Use it when … |
| --- | --- |
| [**Setup** (`HPC-CopySync-Setup-x.y.z.exe`)](https://highlight-pc.de/download/copy-sync/setup) | you want to install the program (for all users or just for you) |
| [**Portable** (`HPC-CopySync-Portable-x.y.z.zip`)](https://highlight-pc.de/download/copy-sync/portable) | you want to run it without installing, e.g. from a USB stick |

The links always lead to the newest file on the [Releases page](../../releases/latest) (via highlight-pc.de, which only counts the downloads – no cookies, no IP addresses stored).

**Requirements:** Windows 10 or Windows 11. `robocopy` and the .NET Framework 4.8 are already part of these systems.

**Checksum and virus scan (setup 2.3.0):** SHA-256 `241aeb50dd8874a19875a834f472dde03b4ea261e258347cd8a8ed4bc3feb088` · [result on VirusTotal](https://www.virustotal.com/gui/file/241aeb50dd8874a19875a834f472dde03b4ea261e258347cd8a8ed4bc3feb088). The checksums of all files are in `SHA256SUMS.txt` on the release.

> The downloads are not code-signed. Windows SmartScreen may therefore ask for confirmation on first start ("More info" › "Run anyway").

## Getting started

1. Choose the **source** folder.
2. Choose the **destination** folder.
3. Click **Test run** (F6) – nothing is changed yet.
4. Click **Start** (F5).

The complete, illustrated guide:

- 📘 [Help (English)](docs/en/Help.md)
- 📗 [Hilfe (Deutsch)](docs/de/Hilfe.md)

The same guide is built into the program – press **F1**.

## Screenshots

| Options | Result | Dark mode |
| --- | --- | --- |
| ![Options](docs/img/en/opt-tempo.png) | ![Result](docs/img/en/ergebnis.png) | ![Dark mode](docs/img/en/dunkel.png) |

## Portable version

Unpack the ZIP anywhere and start `HPC-CopySync.exe`. The file `portable.txt` next to the program switches on portable mode: settings, profiles, logs and reports are stored in the `Daten` folder beside the program, nothing is written to the Windows user profile. Details: [Help › Portable version](docs/en/Help.md#portabel).

## Command line

```
HPC-CopySync.exe Profile.json /start /beenden
```

Runs a saved profile without any clicks and returns an exit code – ideal for scripts. See [Help › Command line](docs/en/Help.md#befehlszeile).

## Languages

German is built in, English ships as a language pack inside the program. You can add further languages without programming: [docs/LANGUAGE-PACKS.md](docs/LANGUAGE-PACKS.md).

## Building from source

```
dotnet build src -c Release
dotnet build setup -c Release
```

Details, requirements and how the help is generated: [docs/BUILD.md](docs/BUILD.md).

## Project layout

| Folder | Content |
| --- | --- |
| `src/` | the program (C#, Windows Forms, .NET Framework 4.8) |
| `setup/` | the installer (embeds the program) |
| `docs/` | help in German and English, screenshots, developer notes |
| `tests/` | automated tests (`tools/run_tests.sh`) |
| `winget/` | package for the Windows package manager winget |
| `tools/` | scripts: build the help, run the tests, build a release |

## Project status

Copy&Sync is actively developed – the current version is on the [releases page](../../releases/latest), all changes are in the [CHANGELOG](CHANGELOG.md). The publisher tests every version on Windows before it is released. In addition, automated tests run for every change, above all for reading robocopy's output, the progress display and everything that deletes ([details](docs/BUILD.md#testing)). As with any tool that can delete files: please try it with test data first. Reports are very welcome.

## Contributing

Bug reports, ideas, translations and pull requests are welcome – see [CONTRIBUTING.md](CONTRIBUTING.md). What changed in which version: [CHANGELOG.md](CHANGELOG.md).

## License

HPC Copy&Sync is free software under the [GNU General Public License, version 3](LICENSE) (GPL-3.0).

- You may use it for any purpose – privately and in your company – free of charge.
- You may study, change and pass on the source code.
- If you distribute the program or a modified version, it must stay under the same license and the source code must be available.

The names "Highlight PC", "HPC" and "HPC Copy&Sync" and the Highlight PC logo are not part of that license. Modified versions need their own name and logo and must keep the reference "Based on HPC Copy&Sync by Highlight PC". Details: [NOTICE.md](NOTICE.md).

## Made by Highlight PC

HPC Copy&Sync is developed by **Highlight PC** ("Back to business!") and is given to the community free of charge.
Website: [www.highlight-pc.de](https://www.highlight-pc.de)

## Disclaimer

The program deletes files when you ask it to (Move, Synchronize). Always do a test run first and keep backups. The software is provided "as is", without warranty of any kind.

`robocopy` and Windows are products of Microsoft; this project is not affiliated with or endorsed by Microsoft. "Copy&Sync" is unrelated to other products with similar names.
