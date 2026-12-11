# E-Mail über Microsoft 365 und Gmail: App-Registrierung

HPC Copy&Sync sendet den Bericht nach geplanten Aufgaben wahlweise über einen SMTP-Server oder über
**Microsoft 365 / Outlook.com** bzw. **Gmail / Google Workspace** mit moderner Anmeldung (OAuth 2.0).
Dafür braucht das Programm eine **App-Registrierung** beim jeweiligen Anbieter. Deren öffentliche Kennung
(App-ID bzw. Client-ID) ist in das Programm eingebaut (Klasse `OAuthApps` in `src/MailOAuth.cs`):

- Microsoft: die App-ID steht im Quelltext.
- Google: Client-ID und Clientschlüssel kommen beim Bauen aus den Umgebungsvariablen `HPC_GOOGLE_CLIENT_ID` und
  `HPC_GOOGLE_CLIENT_SECRET`, auf GitHub aus den gleichnamigen **Actions-Secrets** (Repository › Settings › Secrets and
  variables › Actions). Der Grund: Der Push-Schutz von GitHub lässt Google-Client-IDs nicht ins öffentliche Repository.

Fehlt eine Registrierung, fragt der Dialog **Extras › Einstellungen › E-Mail-Versand** nach einer eigenen App-ID.
Eine eigene Registrierung (z. B. im eigenen Mandanten) lässt sich auch dann verwenden: in `email.json` im Datenordner
`ClientId` (und bei Google `ClientSecret`) eintragen – dann zeigt der Dialog die Felder an.

Diese Anleitung gilt für beides: für highlight-pc (Registrierung, die mit dem Programm ausgeliefert wird)
und für Unternehmen, die lieber eine eigene Registrierung in ihrem Mandanten verwenden.

## Wie die Anmeldung funktioniert

- Ablauf: OAuth 2.0 Autorisierungscode mit PKCE (RFC 7636) für Desktop-Programme (RFC 8252). Das Programm öffnet die
  Anmeldeseite im Standardbrowser und nimmt die Rückleitung auf einem zufälligen Port von `localhost` bzw. `127.0.0.1` entgegen.
- Berechtigungen: nur **E-Mails senden** (Microsoft Graph `Mail.Send`, Gmail `gmail.send`) plus das Nötigste, um die
  Absenderadresse zu ermitteln. Kein Lesezugriff auf das Postfach.
- Versand über **Microsoft Graph** (`/me/sendMail`) bzw. die **Gmail API** (`users.messages.send`), nicht über SMTP.
  So hängt der Versand weder von SMTP AUTH im Mandanten ab noch von der Abschaltung der Kennwort-Anmeldung.
- Das Aktualisierungs-Token liegt mit Windows-DPAPI verschlüsselt in `email-token-microsoft.dat` bzw.
  `email-token-google.dat` im Datenordner. Nur dasselbe Windows-Konto kann es entschlüsseln.

## Microsoft 365 / Outlook.com (Microsoft Entra)

1. [Microsoft Entra Admin Center](https://entra.microsoft.com) › **Anwendungen › App-Registrierungen › Neue Registrierung**.
2. Name: `HPC Copy&Sync`.
3. Unterstützte Kontotypen:
   - für die mitgelieferte Registrierung: **Konten in allen Organisationsverzeichnissen und persönliche Microsoft-Konten**,
   - für eine eigene Registrierung nur im eigenen Unternehmen: **Nur Konten in diesem Organisationsverzeichnis**
     (das Programm meldet über `common` an; das funktioniert auch mit einer Ein-Mandanten-App, wenn sich ein Konto dieses Mandanten anmeldet).
4. Umleitungs-URI: Plattform **Öffentlicher Client/nativ (mobil und Desktop)**, Wert `http://localhost`
   (Microsoft lässt bei `localhost` jeden Port zu).
5. **API-Berechtigungen › Berechtigung hinzufügen › Microsoft Graph › Delegierte Berechtigungen**:
   `Mail.Send`, `User.Read`, `offline_access`. Keine Anwendungsberechtigungen.
6. Kein geheimer Clientschlüssel und kein Zertifikat – das Programm ist ein öffentlicher Client.
7. Für die mitgelieferte Registrierung: **Branding und Eigenschaften** ausfüllen (Name, Logo, Startseite, Datenschutz)
   und die **Herausgeberüberprüfung** (Publisher Verification) mit der ID aus dem Microsoft AI Cloud Partner Program durchführen.
   Viele Unternehmen erlauben Benutzern die Zustimmung nur für Apps überprüfter Herausgeber.
8. Die **Anwendungs-ID (Client-ID)** von der Übersichtsseite in `OAuthApps.MicrosoftClientId` eintragen bzw. im Dialog als App-ID.

Wenn sich Benutzer nicht selbst zustimmen dürfen, erteilt ein Administrator einmal die Zustimmung für das Unternehmen
(**Unternehmensanwendungen › HPC Copy&Sync › Berechtigungen › Administratorzustimmung erteilen**). Das Postfach braucht eine
Exchange-Online-Lizenz.

## Gmail / Google Workspace (Google Cloud)

1. [Google Cloud Console](https://console.cloud.google.com) › neues Projekt, z. B. `HPC Copy&Sync`.
2. **APIs und Dienste › Bibliothek › Gmail API › Aktivieren**.
3. **Google Auth Platform**:
   - **Branding**: App-Name, Support-Adresse, Logo, Startseite, Datenschutzerklärung, autorisierte Domain (`highlight-pc.de`).
   - **Zielgruppe**: **Extern**. Danach **App veröffentlichen** (Status „In Produktion“). Im Status „Test“ laufen die
     Freigaben nach 7 Tagen ab, und nur eingetragene Testnutzer können sich anmelden.
   - **Datenzugriff**: Bereiche `openid`, `.../auth/userinfo.email` und `https://www.googleapis.com/auth/gmail.send`.
   - **Clients › Client erstellen**: Anwendungstyp **Desktop-App**. Client-ID und Clientschlüssel notieren.
4. Client-ID und Clientschlüssel als Actions-Secrets `HPC_GOOGLE_CLIENT_ID` und `HPC_GOOGLE_CLIENT_SECRET` anlegen
   (bzw. im Dialog als App-ID und App-Schlüssel eintragen). Bei Desktop-Apps ist der Clientschlüssel laut Google kein Geheimnis;
   Googles Token-Endpunkt verlangt ihn trotzdem.
5. `gmail.send` ist ein **sensibler Bereich**: Für die öffentliche Nutzung prüft Google die App (Datenschutzerklärung,
   Domain-Bestätigung, kurzes Video der Anmeldung). Bis dahin sehen Benutzer den Hinweis „Google hat diese App nicht
   überprüft“ (weiter über **Erweitert**), und es können sich höchstens 100 Konten anmelden.
   Für Google Workspace kann der Administrator die App unter **Sicherheit › API-Steuerung** als vertrauenswürdig einstufen.

## Prüfen

Nach dem Eintragen: Programm bauen, **Extras › Einstellungen › E-Mail-Versand**, Anbieter wählen, **Anmelden …**,
im Browser zustimmen, **Testmail senden**. Fehler stehen im Dialog und im Diagnoseprotokoll (Hilfe › Diagnoseprotokoll öffnen).
