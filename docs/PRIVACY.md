# Privacy policy – HPC Copy&Sync

[Deutsch](#datenschutzerklärung--hpc-copysync)

This policy applies to the Windows program HPC Copy&Sync. Publisher: Highlight PC, <https://www.highlight-pc.de/>. For the website, see its own [privacy policy](https://www.highlight-pc.de/datenschutz/) (German).

**In short:** the program contains no usage statistics, advertising or tracking and sends nothing to Highlight PC. It connects to the internet only for the version check and for e-mail reports that you set up.

## Data stored on your computer

| Data | Purpose | Location |
| --- | --- | --- |
| Settings, profiles, scheduled tasks, history | run your copy jobs | `%APPDATA%\HPC CopySync`; portable version: folder `Daten` next to the program |
| Logs and reports: job, user name, computer name, paths, file names, errors, verification results | show and prove what was copied | logs in the settings folder; reports in `Documents\HPC CopySync Berichte` or a folder you choose; if you turn it on for a task, its result also goes to the Windows event log |
| Passwords for network drives and outgoing mail | sign in for you | Windows Credential Manager, for your Windows account on this computer |
| Sign-in for Microsoft 365 or Gmail (token and account name) | send e-mail reports | settings folder, encrypted by Windows (DPAPI) for your Windows account |

Your files are copied only between the folders you select. If one of them is on a network drive, the data goes to that server.

## Connections to the internet

| Function and purpose | Your choice | Recipient | Data sent |
| --- | --- | --- | --- |
| **Version check:** tells you about new versions. Nothing is downloaded or installed. | On by default, at most once a week. Can be turned off under Tools › Settings. You can also start it yourself. | GitHub (`api.github.com`) | IP address, program name and version |
| **E-mail reports:** tell you how a scheduled task went | Off until you set up outgoing mail and turn it on for a task | the mail server you enter (SMTP), or Microsoft 365 (Microsoft Graph) or Gmail (Gmail API) | sender and recipients; the message and the attached report contain task, result, computer name, user name, paths, file names, errors and verification results |
| **Sign-in to Microsoft 365 or Gmail:** needed to send through these accounts | Only if you choose this provider and agree in your browser | Microsoft or Google | the sign-in takes place in your browser. The program receives your e-mail address and the permission to send mail. It cannot read your mailbox. |

These providers process the data under their own terms: [GitHub](https://docs.github.com/site-policy/privacy-policies/github-general-privacy-statement), [Microsoft](https://privacy.microsoft.com/privacystatement), [Google](https://policies.google.com/privacy). If you use your own mail server, its operator is responsible. Highlight PC has no access to this data.

## Retention and deletion

- **Logs and reports of scheduled tasks** are deleted after 90 days by default. You can change the period for each task; 0 keeps them forever. Clean-up happens when the task runs.
- **Logs of command-line runs** in the settings folder are deleted after 90 days, at the next such run.
- **Other reports, profiles and settings** stay until you delete them.
- **Passwords for network drives** are deleted together with the sign-in profile in the program. You can delete all stored passwords in the Windows Credential Manager.
- **Uninstalling** keeps settings and profiles unless you choose to delete them; this also deletes logs and the stored Microsoft 365 or Gmail sign-in of the current Windows account. Reports in other folders and entries in the Windows Credential Manager remain; delete them yourself if you no longer need them.
- **E-mails already sent** stay with the sender's and recipients' mail providers.

## Disconnecting an account

"Log off" in the e-mail settings deletes the stored sign-in from your computer; after that the program can no longer send through this account. The permission at the provider remains until you remove it there: [Microsoft account](https://account.live.com/consent/Manage), [Microsoft 365 work or school account](https://myapps.microsoft.com/), [Google account](https://myaccount.google.com/permissions).

## Questions

Contact details: <https://www.highlight-pc.de/>

---

# Datenschutzerklärung – HPC Copy&Sync

Diese Erklärung gilt für das Windows-Programm HPC Copy&Sync. Herausgeber: Highlight PC, <https://www.highlight-pc.de/>. Für die Website gilt deren eigene [Datenschutzerklärung](https://www.highlight-pc.de/datenschutz/).

**Kurz gesagt:** Das Programm enthält keine Nutzungsstatistik, keine Werbung und kein Tracking und sendet nichts an Highlight PC. Ins Internet verbindet es sich nur für die Suche nach neuen Versionen und für E-Mail-Berichte, die Sie einrichten.

## Daten auf Ihrem Computer

| Daten | Zweck | Speicherort |
| --- | --- | --- |
| Einstellungen, Profile, geplante Aufgaben, Verlauf | Ihre Kopieraufträge ausführen | `%APPDATA%\HPC CopySync`; portable Version: Ordner `Daten` neben dem Programm |
| Protokolle und Berichte: Auftrag, Benutzername, Computername, Pfade, Dateinamen, Fehler, Prüfergebnisse | zeigen und nachweisen, was kopiert wurde | Protokolle im Einstellungsordner; Berichte unter `Dokumente\HPC CopySync Berichte` oder in einem Ordner Ihrer Wahl; wenn Sie es bei einer Aufgabe einschalten, steht deren Ergebnis auch im Windows-Ereignisprotokoll |
| Kennwörter für Netzlaufwerke und den Postausgang | Anmeldung für Sie | Windows-Anmeldeinformationsverwaltung, für Ihr Windows-Konto auf diesem Computer |
| Anmeldung bei Microsoft 365 oder Gmail (Token und Kontoname) | E-Mail-Berichte senden | Einstellungsordner, von Windows (DPAPI) für Ihr Windows-Konto verschlüsselt |

Ihre Dateien werden nur zwischen den Ordnern kopiert, die Sie wählen. Liegt einer davon auf einem Netzlaufwerk, gehen die Daten an diesen Server.

## Verbindungen ins Internet

| Funktion und Zweck | Ihre Wahl | Empfänger | Übertragene Daten |
| --- | --- | --- | --- |
| **Suche nach neuen Versionen:** weist Sie auf neue Versionen hin. Es wird nichts heruntergeladen oder installiert. | Anfangs eingeschaltet, höchstens einmal pro Woche. Unter Extras › Einstellungen abschaltbar. Sie können die Suche auch selbst starten. | GitHub (`api.github.com`) | IP-Adresse, Programmname und -version |
| **E-Mail-Berichte:** melden Ihnen, wie eine geplante Aufgabe gelaufen ist | Ausgeschaltet, bis Sie den Postausgang einrichten und den Bericht bei einer Aufgabe einschalten | der von Ihnen eingetragene Mailserver (SMTP) oder Microsoft 365 (Microsoft Graph) oder Gmail (Gmail API) | Absender und Empfänger; Nachricht und angehängter Bericht enthalten Aufgabe, Ergebnis, Computername, Benutzername, Pfade, Dateinamen, Fehler und Prüfergebnisse |
| **Anmeldung bei Microsoft 365 oder Gmail:** nötig, um über diese Konten zu senden | Nur wenn Sie diesen Anbieter wählen und im Browser zustimmen | Microsoft oder Google | Die Anmeldung läuft in Ihrem Browser. Das Programm erhält Ihre E-Mail-Adresse und die Erlaubnis, E-Mails zu senden. Ihr Postfach lesen kann es nicht. |

Diese Anbieter verarbeiten die Daten nach ihren eigenen Bestimmungen: [GitHub](https://docs.github.com/site-policy/privacy-policies/github-general-privacy-statement), [Microsoft](https://privacy.microsoft.com/privacystatement), [Google](https://policies.google.com/privacy). Bei einem eigenen Mailserver ist dessen Betreiber zuständig. Highlight PC hat keinen Zugriff auf diese Daten.

## Aufbewahrung und Löschung

- **Protokolle und Berichte geplanter Aufgaben** werden standardmäßig nach 90 Tagen gelöscht. Die Frist ist je Aufgabe einstellbar; 0 hebt sie dauerhaft auf. Aufgeräumt wird, wenn die Aufgabe läuft.
- **Protokolle von Befehlszeilen-Läufen** im Einstellungsordner werden nach 90 Tagen gelöscht, beim nächsten solchen Lauf.
- **Andere Berichte, Profile und Einstellungen** bleiben, bis Sie sie löschen.
- **Kennwörter für Netzlaufwerke** werden zusammen mit dem Anmeldeprofil im Programm gelöscht. Alle gespeicherten Kennwörter können Sie in der Windows-Anmeldeinformationsverwaltung löschen.
- **Beim Deinstallieren** bleiben Einstellungen und Profile erhalten, außer Sie wählen das Löschen; dann werden auch Protokolle und die gespeicherte Anmeldung bei Microsoft 365 oder Gmail des aktuellen Windows-Kontos gelöscht. Berichte in anderen Ordnern und Einträge in der Windows-Anmeldeinformationsverwaltung bleiben; löschen Sie diese bei Bedarf selbst.
- **Bereits versendete E-Mails** liegen bei den Mailanbietern von Absender und Empfängern.

## Konto trennen

„Abmelden“ in den E-Mail-Einstellungen löscht die gespeicherte Anmeldung von Ihrem Computer; danach kann das Programm nicht mehr über dieses Konto senden. Die Freigabe beim Anbieter bleibt bestehen, bis Sie sie dort entfernen: [Microsoft-Konto](https://account.live.com/consent/Manage), [Geschäfts- oder Schulkonto bei Microsoft 365](https://myapps.microsoft.com/), [Google-Konto](https://myaccount.google.com/permissions).

## Fragen

Kontakt: <https://www.highlight-pc.de/>
