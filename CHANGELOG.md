# Changelog

All notable changes to HPC Copy&Sync. The newest version comes first.
The German release notes with all details ship with every release (`Neu-in-x.y.z.txt`).

## Unreleased

### Added
- **Reports for scheduled tasks:** new tab "Report" in the task dialog saves a backup record as HTML, PDF or both after each run, optionally in a folder of its own. The reports appear in the task history and are removed by "Clean up".
- **Edit the job of a scheduled task:** source, destination and mode can now be changed directly in the task dialog (tasks with one profile).
- **E-mail attachment format:** under Notifications › E-mail the attachment can be HTML, PDF or HTML + PDF (previously HTML, or PDF only if the profile saved one).

## 2.2.0

### Added
- **License page in the setup:** before installing, the setup shows the license terms (short version in German or English, then NOTICE and the full GPL-3.0 text). "Next" is available only after "I accept the license terms". A silent install (`/still`) counts as accepted.
- **About window:** links to the license terms (own window) and to the privacy policy on highlight-pc.de.

## 2.1.0

### Added
- **Three columns:** the main window can show two or three columns (Settings › Dashboard or View › Three columns). With three columns the output gets a column of its own; every tile can be dragged into any column and both column borders can be dragged wider or narrower.
- **Speed curve in the progress tile**: the curve grows with the real progress and shows the measured speed at every point, with a ball at the tip (speed and time left), a dashed forecast with the expected time of day, the percentage in large type and six readings (speed, time left, data, peak, files, elapsed time).
- **Progress as icon when minimized**: the program icon becomes a percent tile with a small equalizer that follows the measured speed (Settings: on/off, colour by task type, motion). The Windows progress bar on the taskbar button is always shown during a run.
- **Your own dashboard**: every tile (source and destination, mode, options, command, controls, progress) can be moved, hidden with ✕ and brought back under View › Building blocks or "Customize view" in the menu bar. The gap between the two columns can be dragged wider or narrower, the progress tile taller or flatter at its bottom edge (or Compact / Normal / Large).
- **Progress in the header**: percent, a small speed curve, speed, time left and data plus pause and stop in the dark header; the large progress tile is hidden at first and can be switched on.
- **Window behaviour** (Settings): minimize to the taskbar or to the notification area; the X button exits, goes to the notification area or asks every time.
- **The analysis before the copy shows how far it is:** "1,234 folders, 56,789 files scanned" – on large NAS folders it no longer looks as if the program hangs.
- **Report by e-mail after scheduled tasks** (task › Notifications › E-mail: on error or always) – proof of the backup with the result of each job and the report attached (HTML, or the PDF the profile saves). Outgoing mail is set up once under Settings › E-mail, with a test message; the password is kept by the Windows Credential Manager. SMTP with STARTTLS (port 587).
- **Microsoft 365 and Gmail with modern authentication (OAuth 2.0)** for the e-mail report: choose the provider, sign in once in the browser (multi-factor authentication works as usual) and allow sending. No password or app password is stored; the program may only send mail, not read it. Sending uses Microsoft Graph and the Gmail API instead of SMTP, so it keeps working after Microsoft switches off password sign-in for SMTP (from the end of 2026). The permission is stored encrypted with Windows (DPAPI) for the current Windows account. Own app registrations can be entered (see `docs/EMAIL-OAUTH.md`).
- **Notice of new versions:** once a week the program asks GitHub for the latest release and offers to open the download page (Settings › Start › "Check for new versions", on by default; Help › Check for a new version). Nothing is installed automatically; each new version is announced only once.
- **Diagnostic log** (Help › Open diagnostic log): errors the program catches and skips – before, they disappeared without a trace – are written to `Protokolle\Diagnose.log` with the place in the program, at most 1 MB, only on this computer. Unexpected errors are recorded there with all details, also when a window shows them.
- **Automated tests** for reading robocopy's output, the progress display, the delete guard, two-way sync, the command line and the version number (`tools/run_tests.sh`); they run for every change on GitHub.

### Changed
- **Every tile is exactly as tall as its content:** no more empty space below the last switch in the options tile (on Windows the tile was sized for the whole page, even when the page scrolled), and none below source/destination, mode and controls. These tiles can only be resized in width; the options can be dragged flatter (the page then scrolls) but never taller than their content. Command and progress tile keep their adjustable height; a double-click on the bottom edge restores the automatic height. The setting "Height of the progress tile" is gone.
- **Mode tile is compact:** one line per mode with its own icon; the description appears as a hint on hover. Start, Test run and Preview explain themselves on hover too.
- **Settings › Dashboard:** the switches are in two columns and take effect at once; both progress displays may be switched off.
- **Clear output** as a button next to the filter and in the right-click menu – only the display is emptied, log files and reports are kept.
- **E-mails in the style of the reports:** the test message and the report after scheduled tasks are now laid out like the HTML/PDF reports (dark header, coloured result band, key figures per job) – with a plain-text version for mail programs that show no HTML.
- **Header:** the line below the name is now just "Copy · Move · Synchronize"; the progress in the header never covers it and shortens its own text instead of cutting it off.
- **Options tile** is as high as the page shown – no empty space below short pages. The settings window is resizable, as high as the page shown, and language packs moved to General.
- **Narrow windows:** the mode tiles go two by two, switch descriptions wrap, the output filter moves below the title and the key figures in the progress tile get smaller instead of being cut off.
- **Settings reorganised**: sections on the left (General, Appearance, Dashboard, Window and icon, Network and cloud, Report and e-mail), one column per page, so long descriptions no longer overflow or overlap. The e-mail setup is under "Report and e-mail" and shows whether sending is set up.
- **Start, test run, preview, pause and stop** are a tile of their own ("Controls"), separate from the progress.
- **Two-way sync is now marked in blue** instead of teal, so it is clearly distinct from Copy (green). In the blue "Ocean" design it stays teal.

### Fixed
- **WebDAV behind an SMB path is recognized:** if port 445 is blocked, Windows silently connects `\\\\server\\share` via WebDAV. The program now looks at the network provider of the connection, not only at the path: sign-in profiles say "connected via WebDAV" with the consequences (slow, file size limit), and the check for files that are too large runs for such drives as well.
- **"Deleted in destination" shown while copying:** robocopy reports files that exist only in the destination as "*EXTRA" in every mode. During a plain copy the progress line called them "deleted in destination" although nothing is deleted (no /MIR, no /PURGE). It now says "only in the destination (kept)"; "deleted" appears only when synchronizing.
- **Verification counted failed files several times:** with multi-threaded copying robocopy names a file again at every retry (with " Retrying..." appended). Each attempt was counted as its own copied file – 13 files that could not be copied showed up as "52 differences", some with " Retrying..." in the name. Failed attempts no longer count, the suffix is cut off, and files robocopy could not copy are not reported a second time by the verification.
- **Error 223 on WebDAV drives is explained:** Windows limits the file size on WebDAV drives (50 MB by default, 4 GB at most). Before the copy starts the program now checks whether files exceed the limit, says how many and recommends SMB; after a run with error 223 the output explains the cause instead of leaving only robocopy's retries.
- **Sign-in profiles: "share not found" says why:** on errors 53 and 67 the program tests port 445 and names the cause – SMB not enabled at the provider (Hetzner Storage Box: Samba support), port 445 blocked, wrong share name – and points out when the drive letter is already used by another connection such as WebDAV.
- **"Summary only" (/NFL /NDL) no longer slows the copy down or loses the progress display.** Without the file list the analysis before the copy was skipped, so one big file was copied with /MT (about 40 % of the speed) and the old progress bar appeared. The analysis now runs in this mode too.
- **E-mail settings window** was too low on first opening and cut off the fields and buttons.
- **Progress after a retry:** when robocopy copies a file again after an error (e.g. a network interruption), the bytes of the failed attempt no longer count. Before, percent and remaining time could run ahead. A file that fails after all retries no longer counts as copied during the run. The display never runs backwards.

## 2.0.1

### Fixed
- **Progress during the copy is now live in every case.** Before, the display only counted files robocopy had reported: with multi-threading (/MT) a file is reported only when it is finished, so one big file (e.g. a 45 GB backup image) stayed at 0 % until the end, and without /MT a large file counted as done as soon as it started. Percent, amount, speed and remaining time now follow the bytes robocopy actually writes – within large files and with any number of threads. When the analysis finds at most 4 files of 256 MB or more on average, the program also copies without /MT and evaluates robocopy's own percentage (not with a log file or with /MT or /NP under extra switches).

### Changed
- Help: pictures retaken in German and English (Tools menu, paths, queue, confirmation, error list, report).

## 2.0.0

### Changed
- **New name: HPC Copy&Sync** (before: HPC TrueCopy&Sync). Program file `HPC-CopySync.exe`, folders `HPC CopySync`, task folder `\HPC CopySync\`, winget id `HighlightPC.CopySync`. Setup and program take over an existing installation: program folder, settings, profiles, login profiles, shortcuts, context menu and scheduled tasks are moved or retargeted.
- **Delete guard is on by default (50 %)** – also for existing profiles and tasks. An unattended run that would delete that much stops with exit code 16.

### Added
- **Delete guard** (Options › Security): stops before deleting when the source is empty or a conspicuous share of the files would be deleted (at least 10 files). The window asks; tasks and command-line runs stop.
- **Preview of changes** (button next to "Test run", Run menu, Shift+F6): list of new, changed and to-be-deleted files; top-level folders can be unticked for this run. For Synchronize and Two-way sync the button is highlighted and named as step 2.
- Preview: a tick box in front of every file, "Select all" / "Deselect all"; right-click excludes a file, a file type or a folder permanently (stored under Options › Filter); "Save as profile …" and "Add to queue …".
- Options › Filter: "Select …" buttons for files and folders.
- **Always start as administrator** (Settings, or on the last page of the setup: start normally, as administrator, or always as administrator). While running as administrator the program says so in the title bar, in the header and in the status bar.
- **New mode "Two-way sync"**: copies in both directions, the newer file wins, nothing is deleted.
- **Two-way sync with deletions** (Options › Security): the program remembers the state of both folders and carries deletions over; a file deleted on one side but changed on the other is kept and copied back. With "Keep versions" deleted files go to the versions folder.
- **Start on events**: "Watch folder – start on changes" (Run menu, command line `/ueberwachen`) and the new task trigger "When a drive is plugged in" (NTFS drives).
- **Read open files via a shadow copy (VSS)** (Options › Copy; administrator, local source drives).
- Settings › Report: limit for the file list in the report (100, 500, 1,000 or 5,000 files per job).

### Fixed
- PDF report: creation is more robust (temporary work folder, several attempts, the reason is shown when it fails).
- Setup: replaces program files that are locked or read-only when updating; no crash on the last page after a failed installation.

## 1.9.0

### Added
- **Login profiles for network drives** (Tools menu): any number of shares, each with its own user, password and optional drive letter. The program connects the share a job needs by itself – in the queue and in scheduled tasks as well. Passwords are kept in the Windows Credential Manager, never in a file of the program.

### Changed
- The program folder is now `HPC TrueCopySync` (before: `HPC TrueCopy`). The setup moves an existing installation, removes the old folder and retargets shortcuts, context menu and scheduled tasks. Settings, profiles and tasks are kept.

### Performance
- Source and destination are checked in the background – an unreachable NAS no longer freezes the window for 20–60 seconds.
- With "Keep versions" the folder tree is scanned one time less per run (the list pass also delivers the totals); folder timestamps of the source are collected while this runs.
- Folder timestamps are applied with one access per folder instead of several.
- The list of copied files is released after the run; the report lists the first 5,000 files and states the total.

## 1.8.1

### Added
- **Setup in German and English**: the language follows the Windows display language and can be switched on the first page (`/sprache:de|en` for silent installations).
- On its very first start the program uses the language chosen in the setup, otherwise the Windows display language.
- "About" window: license notice, link to the publisher.

### Security
An independent review of the source code led to these changes:
- Scheduled tasks with highest privileges are **sealed** (checksum of profile and options inside the task, verified at start); warning when the program is stored in a folder that can be changed without administrator rights.
- Uninstalling an "all users" installation no longer elevates a copy in `%TEMP%`; system programs (`cmd`, `explorer`, `shutdown`) are started with their full path.
- Delete switches under "Additional parameters" (`/MIR`, `/PURGE`, `/MOV`, `/MOVE`) always ask for confirmation and are included in the safety checks; switches in the file filter or exclusion lists are rejected.
- "Keep versions" also works when `/NC`, `/NS` or `/TS` are entered as additional parameters.
- "Source inside destination" is detected for mapped drives vs. UNC paths as well.
- PowerShell export: typographic quotation marks in folder names can no longer break the script.
- A task password is never passed on a command line; test hooks are inactive on Windows; files referenced in a task history are only opened or deleted if they are logs or reports; language packs can no longer stall the program (pattern time limit).

### Performance
- Output view "All": after very long runs only the last 30,000 lines are rebuilt in the window (the saved output stays complete) – no more multi-second freezes.
- "Keep versions": the list of affected files is evaluated in the background and much faster for large trees.
- Cleaning up old versions no longer follows folder links (junctions).

### Changed
- License: GNU General Public License, version 3 (see `NOTICE.md`).
- The OneDrive fix from 1.7.1 is confirmed on a real OneDrive; all functions were tested on Windows.

## 1.8.0

### Added
- **Illustrated help** in German and English, built into the program (F1, *Help › Open help*) and readable online in [`docs/`](docs/).
- **Help dots**: a small "?" on every tile opens a short explanation with a link to the matching help chapter. Can be switched off in the settings.
- **Swap button** between source and destination to reverse the direction.
- **Portable mode**: with a file `portable.txt` next to the program, all data is stored in the `Daten` folder beside it. Shipped as a separate portable ZIP.
- **Slim scroll bars** in the main window (can be switched off in the settings).

### Changed
- Menus and drop-down lists redesigned (rounded hover, own check marks, more spacing).
- Mode tiles: *Move* is now amber and *Synchronize* violet instead of red; the tiles grow with their text so nothing is cut off.
- More space between the title and the version badge in the header.

### Fixed
- The right-hand text of the status bar was cut off.
- Remaining German texts in the English interface (confirmation dialogs).

## 1.7.1

### Added
- OneDrive: folders that were already synchronized keep their "in sync" state after their date has been restored; *Tools › Clean up cloud status of the destination folders …* repairs folders that are already affected.

### Changed
- English language pack completed (composed messages, scheduler texts, reports).

## 1.7.0

### Added
- New name **HPC Copy&Sync** (file names, folders and task names stay unchanged, so existing profiles and tasks keep working).
- **Languages**: German and English, extendable with language packs (`xx.lang.json`).
- **Dark mode** and three themes (HPC Green, Ocean, Graphite).
- **Movable tiles**: drag any tile by its title to another position or column.
- **Detachable output**: show the output in its own window (F11), e.g. on a second screen.

## 1.6.4

### Added
- Output view "Overview" (program messages and result only) and a result line after every run.
- **Settings window** for everything that applies to the whole program (confirmations, output view, network drives, OneDrive re-check duration).

### Changed
- Long lines wrap instead of being cut off; shorter messages.

## 1.6.3

### Fixed
- Setup: a pointless "Cancel the installation?" question appeared during a normal installation.

## 1.6.2

### Added
- Folder dates in OneDrive and other synchronized destinations are read back and re-applied when the synchronization changes them.

### Changed
- Redesigned drop-down fields that are clearly recognizable as a selection.

## 1.6.1

### Fixed
- Network drives were missing in the folder picker when the program ran as administrator; persistent network drives are now connected for the elevated session.

## 1.6

### Added
- **Task scheduler**: daily, weekly, monthly, once, at logon, at system start; several times per day, repetition, validity period, preview of the next runs.
- Conditions (catch up missed runs, wait for source and destination, minimum free space, network), run without logon, time limit, retries, commands before and after the run, action when finished.
- Notifications, history per task, entries in the Windows event log (1000/1001/1002) for monitoring software.
- **Speed page**: presets, threads, priority, speed limit, unbuffered copying, SMB compression, copy hours.
- Command line switch `/aufgabe:Name`.

## 1.5

### Added
- **Copy report** as PDF or HTML (title, customer/order, editor, remark, optional file list); automatic report after every real run.
- **Restart as administrator** with the current settings; mapped network drives are converted to UNC paths.
- **Backup mode** (`/B`, `/ZB`) for files the account has no read permission for.
- **Installer** in Highlight PC design: for all users or just for the current user, shortcuts, Explorer context menu, entry under "Apps", update of an existing installation, silent mode (`/still`).

## 1.4

### Added
- **Keep versions**: whatever would be deleted or overwritten is first moved to `_Versionen` in the destination, with automatic clean-up after N days.
- **Error list** with error code, reason, tip and "Retry" for just the failed files.
- **Logon to network shares** (optionally stored in the Windows Credential Manager; the program itself stores no password).
- **Explorer context menu** "Copy with HPC CopySync …".
- Command line switches `/quelle:` and `/ziel:`.

## 1.3

### Added
- Output filter "Errors & warnings only" (F9) with counter.
- **Queue**: run several profiles one after another, optionally stop on error.
- **Scheduled tasks** via the Windows Task Scheduler (daily, weekdays, at logon) and a task overview.
- **Command line**: `HPC-CopySync.exe Profile.json /start /beenden /minimiert …` with exit codes; a log file for every unattended run.

## 1.2

### Added
- New name **HPC CopySync** (before: RobocopyUI); settings move to `%APPDATA%\HPC CopySync`.
- Real progress (percent, files, MB/s, remaining time), result card after every run, pause/resume (F8).
- Notification at the end, optional shutdown.
- **Verification** after copying: size and timestamp (quick) or byte by byte (thorough).
- Network options (threads, bandwidth limit, SMB compression, time window), filters by file age and size.
- Paste an existing robocopy command; export as PowerShell script.
- Colored output.

## 1.1

### Changed
- Interface in Highlight PC design (header with logo, tiles, colors).

## 1.0

### Added
- First version as "RobocopyUI": graphical interface for `robocopy` with source, destination, the modes Copy, Move and Synchronize, test run, profiles, and the restoring of folder timestamps after copying.
