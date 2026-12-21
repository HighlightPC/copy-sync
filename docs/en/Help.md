# HPC Copy&Sync – Help

This guide explains the program step by step – with pictures and in plain words.
Inside the program you can open it at any time with the **F1** key.

## Contents

- [What does Copy&Sync do?](#was)
- [Getting started – in 4 steps](#erste-schritte)
- [The window at a glance](#fenster)
- [Source and destination](#pfade)
- [The mode: Copy, Move, Synchronize, Two-way sync](#modus)
- [Synchronizing safely: delete guard, preview, two-way sync](#sync)
- [Options](#optionen)
- [The robocopy command](#befehl)
- [Test run, Start, Pause and Stop](#starten)
- [Understanding the result](#ergebnis)
- [The output](#ausgabe)
- [Report as PDF or HTML](#bericht)
- [Profiles and queue](#profile)
- [Scheduling tasks – automatic backups](#aufgaben)
- [Network drive, NAS and administrator](#netz)
- [OneDrive and other cloud folders](#cloud)
- [Settings, language and appearance](#einstellungen)
- [Help dots](#hilfepunkte)
- [Keyboard shortcuts](#tasten)
- [Command line (for advanced users)](#befehlszeile)
- [Portable version](#portabel)
- [Frequently asked questions](#faq)

<a id="was"></a>
## What does Copy&Sync do?

Copy&Sync copies, moves and synchronizes folders – for example your photos to an external hard disk or a network drive (NAS).

What makes it special:

- **Dates are kept.** Files and folders keep their original dates (“Created” and “Modified”). With normal copying in Explorer, folders often get today's date.
- **You see beforehand what will happen.** A test run shows everything without changing anything.
- **The program double-checks.** If you wish, it verifies after copying that everything really arrived.

Behind the scenes the Windows tool **robocopy** does the work. It is part of Windows and very reliable – but hard to use on its own. Copy&Sync takes care of that for you.

> [!NOTE]
> Requirement: Windows 10 or Windows 11. You do not need to install anything else.

<a id="erste-schritte"></a>
## Getting started – in 4 steps

1. **Choose the source** – the folder you want to copy.
2. **Choose the destination** – the folder to copy into.
3. Click **Test run** (or press **F6**). The program shows what it would do. Nothing is changed yet.
4. Click **Start** (or press **F5**). Now the copying really happens.

![The main window](../img/en/fenster.png)

> [!TIP]
> Always do a test run before the first real run. That way there are no surprises.

<a id="fenster"></a>
## The window at a glance

The window consists of tiles, the **building blocks**:

| Tile | What for? |
| --- | --- |
| **Source and destination** | Where from and where to? |
| **Mode** | Copy, Move or Synchronize |
| **Options** | Fine tuning in six sections |
| **Robocopy command** | The command the program runs |
| **Controls** | Start, test run, preview, pause, stop |
| **Progress tile** | Speed curve with forecast and six readings (hidden at first) |
| **Output** | Line by line, what is happening right now |

At the very top you find the menu (File, Run, Tools, View, Help). During a run the **progress bar in the dark header** shows percent, a small speed curve, speed, time left and amount of data, plus pause and stop. The moon symbol at the top right switches on dark mode. At the very bottom, the status line shows the latest message.

**Your own dashboard:** drag any tile by its title line (⠿) to another place or into another column, and hide it with **✕**. Choose two or three columns under **View › Three columns** or in the settings under **Dashboard**. Every tile is as tall as its content. Drag the edge towards the neighbouring column (or the gap in between) to make a column wider or narrower. Options, Robocopy command and the progress tile can also be dragged flatter or taller at the bottom edge (the options then scroll); a double-click on the bottom edge restores the automatic height. Bring hidden blocks back under **View › Building blocks** or with **Customize view** (right in the menu bar), where you can also switch off the progress bar in the header. **View › Lock tiles** protects the layout, **Reset layout** restores the original.

<a id="pfade"></a>
## Source and destination

![Source and destination](../img/en/pfade.png)

- **Source** is the folder that is copied from.
- **Destination** is the folder that is copied to. If it does not exist yet, the program creates it.

This is how you choose a folder:

- click **Browse …** and pick the folder, or
- drag the folder with the mouse from Explorer into the field, or
- type the path, e.g. `D:\Photos`.

**Open** shows the folder in Explorer.

The button with the **two arrows** between the fields swaps source and destination. That is handy when you want to copy data back.

A network drive is entered like this: with a drive letter (`Z:\Backup`) or as a network path (`\\NAS\Backup\Photos`).

<a id="modus"></a>
## The mode: Copy, Move, Synchronize, Two-way sync

![The three modes](../img/en/modus.png)

Every mode has its icon. What it does appears as a hint when the mouse rests on the tile.

| Mode | What happens? | In the source | In the destination |
| --- | --- | --- | --- |
| **Copy** | New and changed files go to the destination. | everything stays | nothing is deleted |
| **Move** | First it copies, then it deletes in the source. | is deleted | nothing is deleted |
| **Synchronize** | The destination becomes an exact image of the source. | everything stays | extra items are **deleted** |
| **Two-way sync** | Both folders are brought to the same state – in both directions. The newer file wins. | new items from the destination are added | new items from the source are added |

Move is marked in orange, Synchronize in violet, Two-way sync in blue (teal in the blue "Ocean" design) – so you can see at a glance which mode is active.

> [!WARNING]
> **Move** and **Synchronize** delete files. That is why the program asks before starting. Do a test run first (F6).

![Confirmation before synchronizing](../img/en/rueckfrage.png)

> [!TIP]
> With **Options › Security › Keep versions** nothing gets lost: whatever would be deleted or overwritten is first put into a versions folder.

<a id="sync"></a>
## Synchronizing safely: delete guard, preview, two-way sync

### The delete guard

A classic accident: the source happens to be empty (drive not mounted, wrong folder) – and Synchronize wipes the whole destination. The **delete guard** prevents this. It stops **before** deleting

- if the source contains no files at all, or
- if a conspicuous number of files would be deleted – by default from 50 % (and at least 10 files).

In the window the program then asks you. A scheduled task or a command-line run stops, deletes nothing and reports exit code 16. Set it under **Options › Security › Delete guard**. It is switched on for all profiles, including existing ones.

### Preview of changes

The **Preview** button next to “Test run” (or **Run › Preview of changes**, Shift+F6) lists what would happen: *New*, *Changed*, *Will be deleted*. On the left you see the top-level folders – untick one and it is left out of this run. **Start now** carries out exactly what is shown.

![Preview of changes](../img/en/vorschau.png)

- **Tick in front of each file:** without a tick the file is excluded permanently. **Tick all** and **Untick all** apply to the rows currently shown; the space bar toggles the selected rows.
- **Right-click** a file (or several selected ones) – *Exclude this file*, *Exclude all files of this type* or *Exclude this folder*. These exclusions are permanent: afterwards they appear under **Options › Filter** and are saved with the profile.
- **Save as profile …** stores the job as the preview shows it – with exclusions and unticked folders.
- **Add to queue …** saves it as a profile and appends it to the queue.

### Two-way sync

The **Two-way sync** mode is meant for two folders that are worked on at both ends (e.g. PC and USB disk, PC and NAS):

1. First the program copies from source to destination, then from destination to source.
2. If a file exists on both sides, the **newer** one wins.
3. In the simple form **nothing is deleted**. A file you delete on one side comes back from the other side on the next run.

If deletions should be carried over as well, switch on **Options › Security › Two-way sync: carry deletions over to the other side**. The program then remembers the state of both folders after every run:

- The **first run** deletes nothing yet – it only remembers the state.
- If a file is later missing on one side and **unchanged** on the other, it is removed there too.
- If it has been **changed** on the other side in the meantime, that is a conflict: nothing is deleted, the changed version is copied back.
- With **Keep versions**, deleted files are moved to the `_Versionen` folder and are not deleted for good.
- If one side is completely empty, the program always stops – even with the delete guard switched off.

> [!NOTE]
> Two-way sync compares size and modification date. If the same file is changed on **both** sides, the newer one wins – the older version is overwritten. Switch on **Keep versions** and it is kept as well.

### Watching folders

**Run › Watch folder – start on changes** keeps the program open and starts by itself as soon as something changes in the source (with Two-way sync: in source or destination). It waits until things have been quiet for 15 seconds. If a drive is not there at the moment (USB disk unplugged), the program waits and starts as soon as it is back. A second click on the menu item ends watching.

<a id="optionen"></a>
## Options

The options are divided into six sections. Click a name to show that section. For everyday use the defaults are fine – you do not have to change anything here.

<a id="zeitstempel"></a>
### Timestamps

![Options: Timestamps](../img/en/opt-zeitstempel.png)

- **Copy scope** – what is copied along. The default is almost always enough. You only need permissions in company networks.
- **Take over folder timestamps** – folders keep their dates as well.
- **Set folder timestamps again at the end** – Windows changes the date of a folder as soon as something is copied into it. That is why the program sets it correctly once more at the end. Please leave this on.
- **2-second tolerance** – switch on if the destination is a NAS, a USB stick or an SD card. Otherwise files are needlessly copied again on every run.
- **Ignore daylight saving time difference** – a difference of exactly one hour counts as equal.

<a id="kopieren"></a>
### Copy

![Options: Copy](../img/en/opt-kopieren.png)

- **Subfolders** – take all subfolders along (default), only those with content, or none.
- **On errors** – how often the program tries again and how long it waits in between.
- **Resume interrupted files** – helpful on an unstable network. A little slower.
- **Do not overwrite newer files in the destination** – protects files that are newer in the destination than in the source.
- **Skip junction points** – prevents endless loops. Please leave this on.
- **Backup mode** – also copies files you have no read permission for. Administrator only (see [Network drive, NAS and administrator](#netz)).
- **Read open files via a shadow copy (VSS)** – also copies files that are currently open (e.g. the Outlook data file, databases). Windows briefly freezes a state of the drive for this. Administrator only, and only if the source is on a local disk (not on the network). If it does not work, a note appears in the output and the program copies normally.

<a id="tempo"></a>
### Speed

![Options: Speed](../img/en/opt-tempo.png)

| Level | Suitable for |
| --- | --- |
| **Gentle** | You keep working on the PC meanwhile. |
| **Balanced** | Recommended for most cases. |
| **Fast** | NAS and SSD. |
| **Maximum** | Fast network, very many small files. |

- **Speed limit** – limits the speed in MB per second. This keeps the line free for others.
- **Copy large files unbuffered** – faster for very large files, e.g. videos.
- **SMB compression** – can be faster over Wi-Fi or a slow network.
- **Copy times** – copy only within a time window, e.g. at night from 22:00 to 06:00.

<a id="filter"></a>
### Filter

![Options: Filter](../img/en/opt-filter.png)

Here you decide **which** files are copied.

- **Only these files** – e.g. `*.jpg` for all JPG pictures. `*.*` means: all files.
- **Exclude files** – e.g. `*.tmp; Thumbs.db`.
- **Exclude folders** – e.g. `Temp`.
- **File age** and **File size** – only newer, older, smaller or larger files. `0` means: off.

With **Select …** you pick files or folders instead of typing names. If the selection lies inside the source, exactly that file or folder is excluded. A plain name such as `Thumbs.db` applies in all subfolders.

Separate several entries with a semicolon (`;`). The asterisk `*` stands for any characters.

<a id="sicherheit"></a>
### Security

![Options: Security](../img/en/opt-sicherheit.png)

- **After copying** – the verification.
  - *Fast*: Is every file there? Do size and date match? (recommended)
  - *Thorough*: additionally compares the content byte by byte. This takes as long as the copying.
- **Keep versions** – whatever would be deleted or overwritten in the destination is first moved to the `_Versionen` folder in the destination. After the set number of days the program clears old versions away.
- **Delete guard** – stops before deleting if the source is empty or too many files have disappeared (see [Synchronizing safely](#sync)).
- **Two-way sync: carry deletions over to the other side** – see [Two-way sync](#sync).
- **Calculate progress in advance** – the program counts before starting. Then you see percent and remaining time.
- **When finished** – do nothing, notify, or shut down the computer.

<a id="protokoll"></a>
### Log

![Options: Log](../img/en/opt-protokoll.png)

- **Log file** – additionally writes the whole output to a text file.
- **Report** – automatically creates a report as PDF or HTML after every run (see [Report](#bericht)).
- **Summary only** – no list of the individual files. Useful with very many files. Verification is then not possible. Progress, speed and time left appear as usual; only the counter "x of y files" is missing, because robocopy does not report the individual files.
- **Additional parameters** – for robocopy experts. The text is passed to robocopy unchanged.

<a id="befehl"></a>
## The robocopy command

![The robocopy command](../img/en/befehl.png)

This tile shows the command the program runs behind the scenes. It changes immediately when you change a setting.

You do not have to understand it. For experts it is handy: **Copy** puts it on the clipboard, e.g. for your own scripts.

It also works the other way round: **File › Paste robocopy command** reads an existing robocopy command and sets all switches accordingly.

<a id="starten"></a>
## Test run, Start, Pause and Stop

| Button | Key | What happens? |
| --- | --- | --- |
| **Test run** | F6 | Shows what would happen. Nothing is changed. |
| **Start** | F5 | Really carries out the job. |
| **Pause** | F8 | Halts. A second click continues. |
| **Stop** | Shift+F5 | Cancels. Whatever has been copied stays. |

After a test run you see how many files would be copied:

![Result of a test run](../img/en/testlauf.png)

During the run the tile shows a **speed curve**: horizontally the progress, vertically the speed. The curve only grows as far as data has really been copied – dips show where it was slow. A ball at the tip shows the current speed and the time left, the dashed line the **forecast** at the average speed with the expected time of day. Above it you see the percentage in large type and six readings: speed, time left, data, peak, files and elapsed time. The colour follows the task: Copy green, Move orange, Synchronize violet, Two-way sync blue; when paused it turns amber.

**When minimized**, the program icon in the taskbar shows the progress as a **percent tile** with a small equalizer that moves with the speed. If the transfer stalls, the equalizer stands still. The usual Windows progress bar also runs on the taskbar button. Both can be adjusted under **Tools › Settings**.

<a id="ergebnis"></a>
## Understanding the result

![Result after copying](../img/en/ergebnis.png)

| Field | Meaning |
| --- | --- |
| **Copied** | This many files were copied. |
| **Skipped** | These files were already up to date in the destination. |
| **Error** | These files could not be copied. |
| **Verified** | Result of the verification. The green check mark means: all identical. |

**If something did not work**, the heading turns red:

![Result with errors](../img/en/ergebnis-fehler.png)

A click on **Error list** (or **Ctrl+L**) shows every affected file – with the reason and a tip on what to do. **Retry** copies only these files once more.

![The error list](../img/en/fehlerliste.png)

Common reasons: the file is open in another program, or you lack the permission.

<a id="ausgabe"></a>
## The output

![The output](../img/en/ausgabe.png)

The output shows line by line what is happening. At the top right you choose the view:

- **Overview** – only the essentials.
- **All** – every single line, including every file.
- **Errors & warnings only** – problems only (also with **F9**).

**Clear** (to the left of the filter, also by right-clicking the output) only empties the display. Log files and reports are kept.

The colors help with reading:

| Color | Meaning |
| --- | --- |
| Green | completed successfully |
| Orange | warning, e.g. a retry |
| Red | error |
| Coral | will be deleted in the destination (when synchronizing) |

**F11** turns the output into a window of its own – handy for a second screen. **Tools › Save output** writes it to a text file.

<a id="bericht"></a>
## Report as PDF or HTML

A report summarizes what was copied: result, verification and errors. It is suitable as proof, e.g. for customers.

**File › Create report** (or **Ctrl+B**):

![Create report](../img/en/bericht.png)

Enter the title, the customer and who processed it and choose **Save as PDF** or **As HTML**.

It also works automatically after every run: **Options › Log › Report**. The reports are then stored in the folder `Documents\HPC CopySync Berichte`. **Tools › Open reports** takes you straight there.

> [!NOTE]
> The PDF is created with Microsoft Edge, which is part of Windows. If Edge is missing, the program saves the report as HTML.

<a id="profile"></a>
## Profiles and queue

A **profile** remembers all settings: source, destination, mode and options.

- **File › Save profile as** (Ctrl+S) – saves the current settings.
- **File › Load profile** (Ctrl+O) – brings them back.

In addition, the program remembers the settings from last time on its own.

With the **queue**, several profiles run one after another – e.g. first the photos, then the documents. **Run › Queue** (Ctrl+W):

![The queue](../img/en/warteschlange.png)

- **Add profiles** – bring saved profiles into the list.
- Use the arrows to change the order.
- **Start all** – works through the list from top to bottom.

<a id="aufgaben"></a>
## Scheduling tasks – automatic backups

Should the backup run by itself, e.g. every evening at 22:00? Then schedule a task.

**Run › Schedule task** (Ctrl+P):

![Schedule a task](../img/en/aufgabe-planen.png)

1. Give the task a **name**.
2. Under **When**, choose how often it should run: daily, on certain weekdays, monthly, once, at logon, when the computer starts or **when a drive is plugged in** (e.g. USB hard disk).
3. Enter the **time**.
4. Click **Create task**.

When you edit a task with one profile, **source**, **destination** and **mode** can be changed at the top as well. The task saves the changed job as its own profile; a profile stored elsewhere stays unchanged. Switching to Move, Synchronize or Two-way sync, or entering a mapped network drive, asks once for confirmation.

The other tabs are optional:

- **Conditions** – e.g. catch up on missed runs, not on battery, wait for the network drive.
- **Execution** – e.g. also run when nobody is logged on, or with highest privileges. A task with highest privileges is sealed: if its profile is changed later, it no longer starts until you save the task again under **Scheduled tasks › Edit**. This protects against another program secretly redirecting the task.
- **Before and after the run** – your own commands, shut down afterwards.
- **Notifications** – a message when something went wrong, an entry in the event log and a **report by e-mail** (see below).
- **Report** – save a backup record as **HTML**, **PDF** or **both** after each run, optionally in a folder of its own (empty = the profile's report folder). The reports are listed in the task **history** and deleted by **Clean up**. PDF needs Microsoft Edge or Google Chrome; without either, HTML is saved.

**Run › Scheduled tasks** (Ctrl+G) shows all tasks with the next run and the last result:

![Scheduled tasks](../img/en/aufgaben.png)

Here you can edit tasks, start them right away, pause, duplicate and delete them. **History** shows the latest runs.

> [!NOTE]
> **When a drive is plugged in** reacts to NTFS drives. If the drive from source or destination is not among them, nothing happens. For sticks with exFAT or FAT use **Run › Watch folder**.

**Report by e-mail** – proof that the backup ran, e.g. for management or a customer:

1. Set up outgoing mail once: **Tools › Settings › Report and e-mail › Set up e-mail …** and choose the **provider** at the top:
   - **Microsoft 365** (also Outlook.com, Hotmail) or **Gmail** (also Google Workspace): **Sign in …** opens the provider's sign-in page in the browser – with multi-factor authentication as usual. There you allow sending e-mail. Copy&Sync never sees your password and may only send, not read. Mail is sent from the signed-in account. The permission is stored encrypted in the data folder and only works for your Windows account. No app password is needed; Microsoft is phasing out password sign-in over SMTP for Microsoft 365 from the end of 2026.
   - **SMTP server** for all other providers: enter SMTP server, port 587, user, password and sender. The password is kept by the Windows Credential Manager. Port 465 is not supported.

   Then send a **test message**. It looks like the later reports: a coloured header with the result, the details below as an overview.
2. In the task under **Notifications › E-mail**, choose **On error** or **Always**, as **attachment** **HTML**, **PDF** or **HTML + PDF**, and enter the **recipients** (separate several with `;`).

The subject names the task, the result and the computer; the text lists source, destination, copied files, errors and verification for each job. The report is attached in the chosen format. If it was already saved (tab **Report** or the profile), exactly that file is attached. If sending fails, the reason is in the task's log and in the diagnostic log.

> [!NOTE]
> If the task runs under a different Windows account than the one you set up e-mail with, sign in again under that account (or store the password there). With Microsoft 365, an administrator may have to approve the app once for the organisation. If you want to use your own app registration, see [EMAIL-OAUTH.md](https://github.com/HighlightPC/copy-sync/blob/main/docs/EMAIL-OAUTH.md).

> [!TIP]
> The tasks live in the Windows Task Scheduler. The program does not have to be open for them. For network drives, prefer the network path (`\\NAS\Backup`) over a drive letter (`Z:`).

<a id="netz"></a>
## Network drive, NAS and administrator

**Network drive or NAS as destination**

- Switch on **Options › Timestamps › 2-second tolerance**.
- Does the NAS ask for a user name and password? **Tools › Connect to network share**. The password is kept by Windows, not by the program.
- Not every NAS stores the “Created” date. The “Modified” date is always kept.

**Several shares with different logins**

Under **Tools › Login profiles for network drives** you create one profile per share: name, share (`\\NAS\Backup`), user, password and – if you like – a drive letter.

- When a job needs one of these shares or this drive letter, the program connects it before the run – in the queue and in scheduled tasks running under your Windows account as well.
- With **Connect when the program starts** the share is available right after the start.
- **Connect** and **Disconnect** apply to the current Windows session only. Your network drives in Windows are not changed.
- The password is kept by Windows in the Credential Manager. The program does not write it to any file of its own.

> Windows allows only one login per server at a time. Two profiles with different users for the same server cannot be connected at the same time – the program then offers to disconnect the other connection.

If connecting fails, the program checks whether the server can be reached via SMB (port 445) and names the cause: SMB not enabled at the provider (Hetzner Storage Box: enable "Samba support"), port 445 blocked by the internet connection or a firewall, a wrong share name, or a drive letter that is already in use.

**WebDAV drives and large files**

On WebDAV drives (`\\server@SSL\DavWWWRoot`) Windows limits the file size: 50 MB by default, 4 GB at most. Larger files fail with **error 223**, also after every retry. The program checks this before copying, tells you how many files are too large and asks. For backups with large files, connect the share via SMB (`\\Server\Share`) instead.

**Access denied?**

Some folders may only be read by an administrator. **File › Restart as administrator** starts the program with more rights – your settings are kept. After that you can switch on **Backup mode** under **Options › Copy**.

To **always** start the program with administrator rights, switch on **Tools › Settings › General › Always start as administrator** (or choose it at the end of the setup). Windows then asks for confirmation at every start. Scheduled tasks and command-line runs are not affected. While the program runs as administrator, **Administrator** is shown in the title bar, in the header next to the version number and in the status bar.

**Checking timestamps**

**Tools › Compare timestamps** (F7) compares source and destination at any time and shows differences.

**Copy by right-click**

**Tools › Show in Explorer context menu** adds the program to the right-click menu of Explorer. A right-click on a folder then opens Copy&Sync with this folder as the source. On Windows 11 the entry is found under “Show more options”.

<a id="cloud"></a>
## OneDrive and other cloud folders

If the destination is inside OneDrive (or another synchronized folder), there are two special points:

- **The folder date.** Synchronization sometimes gives new folders today's date afterwards. Copy&Sync therefore keeps checking the folders after the run and sets the correct date again. The window has to stay open for this. You set the duration under **Tools › Settings › Recheck folder date in OneDrive**.
- **The “Sync pending” symbol.** If it stays on folders in Explorer although everything has been uploaded, **Tools › Clean up cloud status of destination folders** can help.

<a id="einstellungen"></a>
## Settings, language and appearance

**Tools › Settings** (Ctrl+,). Choose the section on the left; its settings are on the right. Drag the edge to make the window larger or smaller; a page that does not fit scrolls.

![The settings](../img/en/einstellungen.png)

**General**

- **Language** – German or English. On its very first start the program uses the language chosen in the setup, otherwise the language of Windows. More languages can be added as a language pack (see below).
- **Language packs** – your own translations, see below.
- **Ask for confirmation before Move and Synchronize** – the safety question before starting.
- **Always start as administrator** – see below.
- **Check for new versions** – once a week the program asks GitHub whether there is a new version and then offers to open the download page. Nothing is downloaded or installed, and no settings, paths or identifiers are sent – as with any web page, GitHub only sees the IP address. Check by hand at any time with **Help › Check for a new version**.

**Appearance**

- **Theme** – HPC Green, Ocean (blue) or Graphite (gray).
- **Dark mode** – a dark window, pleasant in the evening. Also with **Ctrl+D** or the symbol at the top right.

![Dark mode](../img/en/dunkel.png)

- **Slim scroll bars** – modern, narrow scroll bars. When switched off, the program uses the Windows scroll bars.
- **Show help dots** – the small “?” marks on the tiles.

**Dashboard**

- **Building blocks** – switch each tile on or off, plus **Progress in the header**. The switches take effect in the main window at once; **Cancel** restores the previous state. Both progress displays may be off.
- **Columns** – two or three. With three columns the output gets a column of its own.
- **Size of the tiles** – every tile is as tall as its content. Drag the **edge towards the neighbouring column** to make it wider or narrower. Where a small line shows at the **bottom edge** (options, command, progress), drag there to make the tile flatter or taller, the **corner** for both. A double-click on the bottom edge restores the automatic height. The output always fills the rest of its column.
- **Lock tiles** – nothing can be moved or hidden by accident any more. **Reset layout** restores the original.
- **View at program start** and **Wrap long lines** – for the output.

**Window and icon**

- **Show progress as icon** – when minimized, the program icon becomes a percent tile. Plus **Colour by task type** and **Motion shows the speed** (off: a calm tile without equalizer).
- **When minimizing** – to the taskbar or to the notification area next to the clock. A click on the icon in the notification area brings the window back, a right-click offers **Open** and **Exit**.
- **When closing (X)** – exit the program, go to the notification area or ask every time. While an operation is running, the program always asks before exiting.
**Network and cloud** – connect network drives at start and re-check the folder date in OneDrive (see above).

**Report and e-mail** – how many files the report lists at most, and **Set up e-mail …** for the report after scheduled tasks. Above it you see whether and how sending is set up.

**Your own language packs**

Under **General › Language packs**, **Export template** exports a file with all texts. Copy the file, rename it to `xx.lang.json` (`xx` = language code, e.g. `fr`) and enter the translations. The next time you open the settings, the language appears in the list.

<a id="hilfepunkte"></a>
## Help dots

Every tile has a small **?**. A click on it explains the tile in a few sentences. From there, **Open the full help** takes you straight to the matching place in this guide.

![A help dot](../img/en/hilfepunkt.png)

The question mark next to **Options** always explains the section that is currently shown.

<a id="tasten"></a>
## Keyboard shortcuts

| Key | Function |
| --- | --- |
| F1 | Open this help |
| F5 | Start |
| Shift+F5 | Stop |
| F6 | Test run |
| F7 | Compare timestamps |
| F8 | Pause / Resume |
| F9 | Show only errors and warnings |
| F11 | Output as a separate window |
| Ctrl+O | Load profile |
| Ctrl+S | Save profile |
| Ctrl+B | Create report |
| Ctrl+W | Queue |
| Ctrl+P | Schedule task |
| Ctrl+G | Scheduled tasks |
| Ctrl+L | Error list |
| Ctrl+D | Dark mode |
| Ctrl+, | Settings |
| Ctrl+Shift+V | Paste robocopy command |
| Ctrl+E | Export as PowerShell script |

<a id="befehlszeile"></a>
## Command line (for advanced users)

The program can also be started without clicks – e.g. from a shortcut or a script:

```
HPC-CopySync.exe Profile.json /start /beenden
```

| Argument | Meaning |
| --- | --- |
| `Profile.json` | a saved profile; several run one after another |
| `/start` | start immediately, without questions |
| `/testlauf` | only show what would happen (test run) |
| `/beenden` | close after the run |
| `/minimiert` | start with the window minimized |
| `/stopp-bei-fehler` | stop the queue at the first error |
| `/protokoll:File` | write the output to this file |
| `/ueberwachen` | stay open and start automatically on every change |
| `/quelle:Folder`, `/ziel:Folder` | set source and destination |

Without `/start` the profile is only loaded. The argument names are German and are the same in every language.

**Exit codes** – the program reports the result back to Windows:

| Code | Meaning |
| --- | --- |
| 0 to 7 | successful |
| 8 | error, cancelled, or differences found during verification |
| 16 | not started, e.g. profile missing, source not reachable or delete guard |

The numbers of robocopy itself are explained under **Help › Robocopy exit codes**.

**Setup without a window:** `HPC-CopySync-Setup-2.3.0.exe /still` installs for all users. The license terms count as accepted. Further arguments: `/ich` (only for me), `/ordner:"…"` (folder), `/desktop-`, `/kontext-`.

<a id="portabel"></a>
## Portable version

The portable version needs no installation. It runs, for example, straight from a USB stick.

1. Unpack the ZIP file `HPC-CopySync-Portable` – e.g. onto the USB stick.
2. Start `HPC-CopySync.exe`.

The program recognizes the portable version by the file **`portable.txt`** next to the exe. It then stores everything in the **`Daten`** subfolder beside it: settings, profiles, language packs, logs and reports. Nothing ends up in the Windows user profile. The status line shows “Portable”.

> [!NOTE]
> Two features still write to Windows on the respective PC if you use them: **scheduled tasks** and the **Explorer context menu**. Both remember where the program is stored. If the drive letter of the USB stick changes, they stop working. The program points this out beforehand.

If the folder is write-protected, the program uses the normal storage locations.

<a id="faq"></a>
## Frequently asked questions

**Are files copied again on every run?**
No. Whatever is already up to date in the destination is skipped. If it happens anyway, switch on **Options › Timestamps › 2-second tolerance**.

**Can I interrupt the job?**
Yes. **Pause** (F8) halts, **Stop** cancels. Whatever has been copied stays. At the next start the program carries on from there.

**I synchronized by mistake and files are missing in the destination.**
With **Keep versions** they are in the `_Versionen` folder in the destination. Without this option they are deleted. It is best to leave the option switched on permanently.

**A file cannot be copied.**
Open the **Error list** (Ctrl+L). Usually the file is open in another program. Close that program and click **Retry**.

**Where are my settings stored?**
In the folder `%APPDATA%\HPC CopySync`. For the portable version in the `Daten` folder next to the program. **Help › About** shows the location.

**The computer should switch off afterwards.**
**Options › Security › When finished › Shut down computer**.

**Where do I find the logs?**
**Tools › Open logs**.

**Something does not work, but no error message appears.**
Errors that the program catches and skips are written to the **diagnostic log**: **Help › Open diagnostic log**. The file `Diagnose.log` is in the `Protokolle` folder next to the settings and stays on your computer – nothing is sent anywhere. Attach the file when you report a problem to us. It can contain folder and file names; remove anything you do not want to share first.

**Does the program cost anything?**
No. Copy&Sync is open source (GPL-3.0 license) and free of charge – also for use in a company.
