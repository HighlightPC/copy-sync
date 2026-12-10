# Security

## Supported versions

Security fixes are provided for the latest released version.

## Reporting a vulnerability

Please do **not** open a public issue for security problems.

Use GitHub's private reporting instead: tab **Security** › **Report a vulnerability** in this repository.
Describe what you found, how it can be reproduced and which version is affected. You will get an answer as soon as possible.

## Good to know

- The program runs `robocopy` and, if you use them, the Windows Task Scheduler and your own commands before/after a task – with the rights of the account that starts it.
- Tasks that run **with highest privileges** are sealed: a checksum of the profile and the task options is stored in the task itself and verified at every start. If the files were changed afterwards, the task does not start. For such tasks, install the program "for all users" (Program Files), so that the program file cannot be replaced without administrator rights.
- Switches that delete files (`/MIR`, `/PURGE`, `/MOV`, `/MOVE`) under "Additional parameters" always trigger a confirmation, also in profiles from other people.
- Do not put passwords into the commands before/after a task – they are written to the log.
- The program itself stores no passwords. Logons to network shares – including the passwords of login profiles (entries `HPC Copy&Sync/Netz/<name>`) – are kept by Windows (Credential Manager); task passwords are kept by the Windows Task Scheduler.
- Two-way sync with deletions keeps a list of file names, sizes and dates of both folders in the settings folder (`Abgleich`). It contains no file contents.
- "Read open files via a shadow copy" creates a Windows shadow copy of the source drive (administrator only) and removes it after the run; leftovers of an interrupted run are removed at the next start.
- The downloads are currently not code-signed. Compare the SHA-256 checksums (`SHA256SUMS.txt`) of the release if you want to be sure that a download is unchanged.
- Profiles and language packs from other people are data, but treat them like any file from an unknown source: look at them before you use them.
