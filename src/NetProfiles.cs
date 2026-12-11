// HPC Copy&Sync – Anmeldeprofile für Netzlaufwerke und Freigaben (neu in 1.9)
// Mehrere Freigaben mit je eigenem Benutzer und (wahlweise) Laufwerksbuchstaben. Das Passwort liegt nie in einer Datei des
// Programms, sondern in der Windows-Anmeldeinformationsverwaltung (Eintrag „HPC Copy&Sync/Netz/<Name>“).
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace RobocopyUI
{
    [DataContract]
    public sealed class NetProfile
    {
        [DataMember] public string Name = "";
        [DataMember] public string Share = "";        // \\Server\Freigabe
        [DataMember] public string Letter = "";       // „Z:“ oder leer = ohne Laufwerksbuchstaben
        [DataMember] public string User = "";         // leer = Windows-Anmeldung
        [DataMember] public bool AutoConnect = true;  // beim Programmstart verbinden

        public string Server => NetShare.Server(Share);
        public NetProfile Clone() => (NetProfile)MemberwiseClone();
    }

    [DataContract]
    public sealed class NetProfileFile
    {
        [DataMember] public List<NetProfile> Profiles = new List<NetProfile>();

        public static string FilePath => Path.Combine(AppPaths.Data, "netzprofile.json");

        public static List<NetProfile> Load()
        {
            try
            {
                if (!File.Exists(FilePath)) return new List<NetProfile>();
                using var fs = File.OpenRead(FilePath);
                var f = (NetProfileFile)new DataContractJsonSerializer(typeof(NetProfileFile)).ReadObject(fs);
                var list = f?.Profiles ?? new List<NetProfile>();
                foreach (var p in list) { p.Name ??= ""; p.Share ??= ""; p.Letter ??= ""; p.User ??= ""; }
                return list.Where(p => p.Name.Length > 0 && NetShare.ShareRoot(p.Share) != null).ToList();
            }
            catch (Exception dx) { Diag.Ignored(dx); return new List<NetProfile>(); }
        }

        public static void Save(List<NetProfile> profiles)
        {
            Directory.CreateDirectory(AppPaths.Data);
            string tmp = FilePath + ".neu";
            using (var fs = File.Create(tmp))
                new DataContractJsonSerializer(typeof(NetProfileFile)).WriteObject(fs, new NetProfileFile { Profiles = profiles });
            if (File.Exists(FilePath)) File.Delete(FilePath);
            File.Move(tmp, FilePath);
        }

        /// <summary>Profil für einen Pfad: über den Laufwerksbuchstaben oder die Freigabe. Bei mehreren zuerst eines mit „automatisch verbinden“.</summary>
        public static NetProfile Match(List<NetProfile> profiles, string path)
        {
            string letter = NetShare.DriveLetter(path), share = NetShare.ShareRoot(path);
            IEnumerable<NetProfile> hits =
                letter != null ? profiles.Where(p => string.Equals(p.Letter, letter, StringComparison.OrdinalIgnoreCase)) :
                share != null ? profiles.Where(p => string.Equals(NetShare.ShareRoot(p.Share), share, StringComparison.OrdinalIgnoreCase)) :
                Enumerable.Empty<NetProfile>();
            return hits.OrderByDescending(p => p.AutoConnect).FirstOrDefault();
        }
    }

    /// <summary>Verbinden, Trennen und Passwort-Ablage in der Windows-Anmeldeinformationsverwaltung.</summary>
    public static class NetLogin
    {
        public const string TargetPrefix = "HPC Copy&Sync/Netz/";
        private const string LegacyPrefix = "HPC TrueCopy&Sync/Netz/";      // Version 1.9

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private class NETRESOURCE
        {
            public int dwScope, dwType = 1, dwDisplayType, dwUsage;   // dwType 1 = RESOURCETYPE_DISK
            public string lpLocalName, lpRemoteName, lpComment, lpProvider;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct CREDENTIAL
        {
            public int Flags, Type;
            public string TargetName, Comment;
            public System.Runtime.InteropServices.ComTypes.FILETIME LastWritten;
            public int CredentialBlobSize;
            public IntPtr CredentialBlob;
            public int Persist, AttributeCount;
            public IntPtr Attributes;
            public string TargetAlias, UserName;
        }

        [DllImport("mpr.dll", CharSet = CharSet.Unicode)]
        private static extern int WNetAddConnection2(NETRESOURCE res, string password, string user, int flags);
        [DllImport("mpr.dll", CharSet = CharSet.Unicode)]
        private static extern int WNetCancelConnection2(string name, int flags, bool force);
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool CredWrite(ref CREDENTIAL cred, int flags);
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool CredRead(string target, int type, int flags, out IntPtr credential);
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool CredDelete(string target, int type, int flags);
        [DllImport("advapi32.dll")]
        private static extern void CredFree(IntPtr buffer);

        private const int Generic = 1;           // CRED_TYPE_GENERIC

        // Nur für Tests außerhalb von Windows (wie NetShare.TestMode): Ablage und Verbindungen im Arbeitsspeicher.
        private static readonly Dictionary<string, string> testPasswords = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, NetProfile> testConnected = new Dictionary<string, NetProfile>(StringComparer.OrdinalIgnoreCase);

        /// <summary>Passwort in Windows ablegen. Rückgabe: null oder der Grund.</summary>
        public static string SavePassword(string name, string user, string password)
        {
            if (NetShare.TestMode) { lock (testPasswords) testPasswords[name] = password ?? ""; return null; }
            IntPtr blob = IntPtr.Zero;
            try
            {
                blob = Marshal.StringToCoTaskMemUni(password ?? "");
                var c = new CREDENTIAL
                {
                    Type = Generic,
                    TargetName = TargetPrefix + name,
                    UserName = (user ?? "").Trim(),
                    CredentialBlob = blob,
                    CredentialBlobSize = (password ?? "").Length * 2,
                    Persist = 2,                 // CRED_PERSIST_LOCAL_MACHINE: bleibt auf diesem PC, nur für dieses Windows-Konto lesbar
                    Comment = "Anmeldeprofil von HPC Copy&Sync"
                };
                return CredWrite(ref c, 0) ? null : $"Windows-Fehler {Marshal.GetLastWin32Error()}";
            }
            catch (Exception ex) { return ex.Message; }
            finally { if (blob != IntPtr.Zero) Marshal.ZeroFreeCoTaskMemUnicode(blob); }
        }

        /// <summary>Abgelegtes Passwort lesen; null = keines vorhanden (oder nicht lesbar).</summary>
        public static string ReadPassword(string name)
        {
            if (NetShare.TestMode) { lock (testPasswords) return testPasswords.TryGetValue(name, out var t) ? t : null; }
            IntPtr ptr = IntPtr.Zero;
            try
            {
                if ((!CredRead(TargetPrefix + name, Generic, 0, out ptr) || ptr == IntPtr.Zero) &&
                    (!CredRead(LegacyPrefix + name, Generic, 0, out ptr) || ptr == IntPtr.Zero)) return null;
                var c = (CREDENTIAL)Marshal.PtrToStructure(ptr, typeof(CREDENTIAL));
                return c.CredentialBlob == IntPtr.Zero || c.CredentialBlobSize <= 0 ? "" : Marshal.PtrToStringUni(c.CredentialBlob, c.CredentialBlobSize / 2);
            }
            catch (Exception dx) { Diag.Ignored(dx); return null; }
            finally { if (ptr != IntPtr.Zero) try { CredFree(ptr); } catch (Exception dx) { Diag.Ignored(dx); } }
        }

        public static bool HasPassword(string name) => ReadPassword(name) != null;

        public static void DeletePassword(string name)
        {
            if (NetShare.TestMode) { lock (testPasswords) testPasswords.Remove(name); return; }
            try { CredDelete(TargetPrefix + name, Generic, 0); } catch (Exception dx) { Diag.Ignored(dx); }
            try { CredDelete(LegacyPrefix + name, Generic, 0); } catch (Exception dx) { Diag.Ignored(dx); }
        }

        /// <summary>Besteht die Verbindung? Mit Buchstabe: der Buchstabe zeigt auf diese Freigabe; sonst: die Freigabe ist erreichbar.
        /// Kann bei nicht erreichbarem Server lange dauern – nur im Hintergrund aufrufen.</summary>
        public static bool IsConnected(NetProfile p)
        {
            if (NetShare.TestMode) { lock (testConnected) return testConnected.ContainsKey(p.Name); }
            try
            {
                if (p.Letter.Length == 0) return Directory.Exists(p.Share);
                if (!Directory.Exists(p.Letter + "\\")) return false;
                return string.Equals(NetShare.ToUnc(p.Letter + "\\").TrimEnd('\\'), p.Share.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);
            }
            catch (Exception dx) { Diag.Ignored(dx); return false; }
        }

        /// <summary>Steht die Verbindung des Profils über WebDAV statt über SMB? (Windows weicht darauf aus, wenn Port 445 gesperrt ist.)</summary>
        public static bool OverWebDav(NetProfile p)
        {
            if (NetShare.TestMode) return false;
            return WebDav.IsDav(p.Letter.Length > 0 ? p.Letter + "\\" : p.Share);
        }

        /// <summary>Verbinden – nur für diese Windows-Sitzung, nichts wird dauerhaft in Windows eingetragen. Rückgabe: 0 oder der Windows-Fehler.</summary>
        public static int Connect(NetProfile p)
        {
            string user = string.IsNullOrWhiteSpace(p.User) ? null : p.User.Trim();
            string pw = user == null ? null : ReadPassword(p.Name);
            if (NetShare.TestMode)
            {
                System.Threading.Thread.Sleep(500);
                if (p.Share.IndexOf("offline", StringComparison.OrdinalIgnoreCase) >= 0) return 53;
                if (pw == "falsch") return 1326;
                lock (testConnected)
                {
                    if (testConnected.Values.Any(o => o.Name != p.Name && string.Equals(o.Server, p.Server, StringComparison.OrdinalIgnoreCase)
                                                      && !string.Equals(o.User, p.User, StringComparison.OrdinalIgnoreCase))) return 1219;
                    testConnected[p.Name] = p.Clone();
                }
                return 0;
            }
            try
            {
                string letter = p.Letter.Length > 0 ? p.Letter : null;
                int rc = WNetAddConnection2(new NETRESOURCE { lpLocalName = letter, lpRemoteName = p.Share }, pw, user, 0);
                if (rc == 85 && letter != null && IsConnected(p)) return 0;      // Buchstabe zeigt schon auf diese Freigabe
                return rc;
            }
            catch (Exception) { return -1; }
        }

        /// <summary>Verbindung trennen. Rückgabe: 0 oder der Windows-Fehler (2250 „nicht verbunden“ gilt als erledigt).</summary>
        public static int Disconnect(NetProfile p, bool force = false)
        {
            if (NetShare.TestMode) { lock (testConnected) testConnected.Remove(p.Name); return 0; }
            try
            {
                int rc = WNetCancelConnection2(p.Letter.Length > 0 ? p.Letter : p.Share, 0, force);
                return rc == 2250 ? 0 : rc;
            }
            catch (Exception) { return -1; }
        }

        /// <summary>Windows erlaubt nur eine Anmeldung je Server (Fehler 1219): die eigenen Verbindungen zu diesem Server lösen.</summary>
        public static void ReleaseServer(NetProfile p, IEnumerable<NetProfile> all)
        {
            foreach (var o in all.Where(o => string.Equals(o.Server, p.Server, StringComparison.OrdinalIgnoreCase))) Disconnect(o);
            if (NetShare.TestMode) return;
            try { WNetCancelConnection2(p.Share, 0, false); } catch (Exception dx) { Diag.Ignored(dx); }
            try { WNetCancelConnection2(@"\\" + p.Server + @"\IPC$", 0, false); } catch (Exception dx) { Diag.Ignored(dx); }
        }
    }

    // =========================================================================
    //  Liste der Anmeldeprofile
    // =========================================================================
    internal sealed class NetProfilesDialog : HpcForm
    {
        private readonly ListView list;
        private readonly Label empty;
        private readonly FlatButton bEdit, bConnect, bDisconnect, bDelete;
        private List<NetProfile> profiles;
        private readonly Dictionary<string, bool?> state = new Dictionary<string, bool?>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> viaDav = new HashSet<string>(StringComparer.OrdinalIgnoreCase);     // verbunden, aber über WebDAV statt SMB
        private readonly Action<string> log;
        private bool working;

        public NetProfilesDialog(Action<string> log)
            : base("Netzwerk-Anmeldeprofile",
                   "Für jede Freigabe ein eigenes Profil: Benutzer, Passwort und auf Wunsch ein Laufwerksbuchstabe. " +
                   "Braucht ein Auftrag eine dieser Freigaben, verbindet HPC Copy&Sync sie selbst – auch in geplanten Aufgaben.", 900)
        {
            this.log = log;
            profiles = NetProfileFile.Load();
            var bNew = new FlatButton("+  Neu …", ButtonKind.Primary, 92, 34);
            bEdit = new FlatButton("Bearbeiten …", ButtonKind.Secondary, 110, 34);
            bConnect = new FlatButton("Verbinden", ButtonKind.Secondary, 100, 34);
            bDisconnect = new FlatButton("Trennen", ButtonKind.Secondary, 90, 34);
            bDelete = new FlatButton("Löschen", ButtonKind.Secondary, 84, 34);
            var bRefresh = new FlatButton("Aktualisieren", ButtonKind.Ghost, 100, 34);
            Toolbar(bNew, bEdit, bConnect, bDisconnect, bDelete, bRefresh);

            list = NewList(("Name", 170), ("Freigabe", 250), ("Laufwerk", 76), ("Benutzer", 170), ("Zustand", 164));
            var frame = Framed(list, Px(230));
            empty = new Label { Text = L.T("Noch kein Anmeldeprofil.\nMit „Neu …“ wird das erste angelegt."), ForeColor = Theme.Muted, BackColor = Theme.Card,
                                AutoSize = false, TextAlign = ContentAlignment.MiddleCenter };
            empty.SetBounds(Px(1), Px(40), frame.Width - Px(2), Px(60));
            list.Controls.Add(empty);

            AddText("Das Passwort verwahrt Windows (Anmeldeinformationsverwaltung) – HPC Copy&Sync schreibt es in keine eigene Datei. " +
                    "Windows erlaubt je Server nur eine Anmeldung gleichzeitig: Zwei Profile mit verschiedenen Benutzern für denselben Server " +
                    "lassen sich nicht zugleich verbinden.", Theme.Muted, Theme.Regular(8.75f));

            var close = AddButton("Schließen", ButtonKind.Secondary, 110, DialogResult.Cancel);
            CancelButton = close;
            Finish();

            bNew.Click += (s, e) => Edit(null);
            bEdit.Click += (s, e) => { if (Current() != null) Edit(Current()); };
            list.DoubleClick += (s, e) => { if (Current() != null) Edit(Current()); };
            bConnect.Click += async (s, e) => { if (Current() is NetProfile p) await ConnectProfile(p); };
            bDisconnect.Click += async (s, e) =>
            {
                if (!(Current() is NetProfile p) || working) return;
                Busy(true);
                int rc = await Task.Run(() => NetLogin.Disconnect(p));
                Busy(false);
                if (rc != 0) Warn(L.T("Die Verbindung konnte nicht getrennt werden:") + "\n\n" + NetShare.ErrorText(rc));
                else log?.Invoke($">>> Anmeldeprofil „{p.Name}“: getrennt ({Where(p)})");
                await Refresh(p.Name);
            };
            bDelete.Click += async (s, e) =>
            {
                if (!(Current() is NetProfile p) || working) return;
                if (HpcDialog.Show(this, null, $"Das Anmeldeprofil „{p.Name}“ löschen?\n\nDas in Windows abgelegte Passwort wird mit entfernt. Eine bestehende Verbindung bleibt bis zur Abmeldung.",
                                   MessageBoxIcon.Warning, MessageBoxButtons.YesNo, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
                profiles.Remove(p);
                if (!Store()) return;
                NetLogin.DeletePassword(p.Name);
                await Refresh(null);
            };
            bRefresh.Click += async (s, e) => await Refresh(Current()?.Name);
            list.SelectedIndexChanged += (s, e) => SyncButtons();
            Shown += async (s, e) => await Refresh(null);
            Fill(null);
        }

        private static string Where(NetProfile p) => p.Letter.Length > 0 ? p.Letter + " → " + p.Share : p.Share;
        private NetProfile Current() => list.SelectedIndices.Count > 0 && list.SelectedIndices[0] < profiles.Count ? profiles[list.SelectedIndices[0]] : null;

        private void Busy(bool on) { working = on; UseWaitCursor = on; SyncButtons(); }

        private void SyncButtons()
        {
            var p = Current();
            bEdit.Enabled = bDelete.Enabled = p != null && !working;
            bConnect.Enabled = bDisconnect.Enabled = p != null && !working;
        }

        private bool Store()
        {
            try { NetProfileFile.Save(profiles); return true; }
            catch (Exception ex) { Warn(L.T("Die Anmeldeprofile konnten nicht gespeichert werden:") + "\n\n" + ex.Message); profiles = NetProfileFile.Load(); return false; }
        }

        private void Fill(string select)
        {
            list.BeginUpdate();
            list.Items.Clear();
            int sel = 0;
            foreach (var p in profiles)
            {
                var it = new ListViewItem(p.Name) { UseItemStyleForSubItems = false };
                it.SubItems.Add(p.Share);
                it.SubItems.Add(p.Letter.Length > 0 ? p.Letter : "–");
                it.SubItems.Add(p.User.Length > 0 ? p.User : L.T("Windows-Anmeldung"));
                bool? st = state.TryGetValue(p.Name, out var v) ? v : null;
                bool dav = st == true && viaDav.Contains(p.Name);
                it.SubItems.Add(L.T(st == null ? "wird geprüft …" : dav ? "über WebDAV verbunden" : st == true ? "verbunden" : "nicht verbunden")).ForeColor =
                    st == null ? Theme.Muted : st == true && !dav ? Theme.Success : Theme.Warning;
                foreach (ListViewItem.ListViewSubItem si in it.SubItems) si.Font = list.Font;
                if (select != null && string.Equals(p.Name, select, StringComparison.OrdinalIgnoreCase)) sel = list.Items.Count;
                list.Items.Add(it);
            }
            list.EndUpdate();
            empty.Visible = profiles.Count == 0;
            if (profiles.Count > 0) list.Items[sel].Selected = true;
            SyncButtons();
        }

        /// <summary>Zustand aller Profile im Hintergrund prüfen (ein nicht erreichbarer Server darf das Fenster nicht blockieren).</summary>
        private async Task Refresh(string select)
        {
            state.Clear();
            Fill(select);
            foreach (var p in profiles.ToList())
            {
                var (ok, dav) = await Task.Run(() => { bool c = NetLogin.IsConnected(p); return (c, c && NetLogin.OverWebDav(p)); });
                if (IsDisposed) return;
                state[p.Name] = ok;
                if (dav) viaDav.Add(p.Name); else viaDav.Remove(p.Name);
                Fill(Current()?.Name ?? select);
            }
        }

        private async Task ConnectProfile(NetProfile p)
        {
            if (working) return;
            Busy(true);
            int rc = await Task.Run(() => NetLogin.Connect(p));
            Busy(false);
            if (rc == 1219 &&
                HpcDialog.Show(this, null, $"Zum Server „{p.Server}“ besteht schon eine Verbindung mit anderen Anmeldedaten. Windows erlaubt nur eine Anmeldung je Server.\n\n" +
                               "Bestehende Verbindungen dieses Programms zu dem Server trennen und mit diesem Profil neu verbinden?",
                               MessageBoxIcon.Warning, MessageBoxButtons.YesNo, MessageBoxDefaultButton.Button2) == DialogResult.Yes)
            {
                Busy(true);
                var all = profiles.ToList();
                rc = await Task.Run(() => { NetLogin.ReleaseServer(p, all); return NetLogin.Connect(p); });
                Busy(false);
            }
            if (rc != 0)
            {
                Busy(true);
                string why = await Task.Run(() => NetShare.Diagnose(rc, p.Share, p.Letter));     // prüft bei Bedarf Port 445
                Busy(false);
                Warn($"„{p.Name}“ " + L.T("wurde nicht verbunden:") + "\n\n" + L.T(why));
            }
            else
            {
                bool dav = await Task.Run(() => NetLogin.OverWebDav(p));
                log?.Invoke($">>> Anmeldeprofil „{p.Name}“: verbunden ({Where(p)})" + (dav ? " – " + WebDav.ConnectedNote(p.Server) : ""));
                if (dav) Warn($"„{p.Name}“ " + L.T("ist verbunden – aber über WebDAV, nicht über SMB.") + "\n\n" + L.T(WebDav.ConnectedNote(p.Server)));
            }
            await Refresh(p.Name);
        }

        private async void Edit(NetProfile existing)
        {
            if (working) return;
            using var dlg = new NetProfileEditDialog(existing, profiles);
            if (dlg.ShowDialog(this) != DialogResult.OK) return;
            var p = dlg.Result;
            string oldPw = existing != null ? NetLogin.ReadPassword(existing.Name) : null;
            if (existing != null) profiles[profiles.IndexOf(existing)] = p; else profiles.Add(p);
            if (!Store()) { await Refresh(null); return; }
            // Passwort: neues ablegen; bei leerem Feld das bisherige behalten (auch unter neuem Namen); ohne Benutzer keines.
            string pw = dlg.Password.Length > 0 ? dlg.Password : oldPw;
            if (existing != null && !string.Equals(existing.Name, p.Name, StringComparison.OrdinalIgnoreCase)) NetLogin.DeletePassword(existing.Name);
            if (p.User.Length == 0) NetLogin.DeletePassword(p.Name);
            else if (pw != null && (dlg.Password.Length > 0 || existing == null || !string.Equals(existing.Name, p.Name, StringComparison.OrdinalIgnoreCase)
                                    || !string.Equals(existing.User, p.User, StringComparison.OrdinalIgnoreCase)))
            {
                string err = NetLogin.SavePassword(p.Name, p.User, pw);
                if (err != null) Warn(L.T("Das Profil ist gespeichert – aber das Passwort konnte nicht in Windows abgelegt werden:") + "\n\n" + err);
            }
            if (dlg.ConnectNow) await ConnectProfile(p); else await Refresh(p.Name);
        }
    }

    // =========================================================================
    //  Ein Anmeldeprofil anlegen oder ändern
    // =========================================================================
    internal sealed class NetProfileEditDialog : HpcForm
    {
        public NetProfile Result { get; private set; }
        public string Password => tbPass.Text;
        public bool ConnectNow { get; private set; }

        private readonly TextBox tbName, tbShare, tbUser, tbPass;
        private readonly HpcCombo cbLetter;
        private readonly ToggleSwitch tAuto;
        private readonly Label lError;

        public NetProfileEditDialog(NetProfile existing, List<NetProfile> all)
            : base(existing == null ? "Neues Anmeldeprofil" : "Anmeldeprofil bearbeiten",
                   "Freigabe, Benutzer und – wenn gewünscht – ein Laufwerksbuchstabe. Verbunden wird nur für die laufende Windows-Sitzung; " +
                   "an den Netzlaufwerken in Windows ändert sich nichts.", 620)
        {
            TextBox Field(string label, string text, string hint = null)
            {
                RowLabel(label, Y, Px(34));
                var tb = new TextBox { Text = text ?? "" };
                var fb = new FieldBox(tb) { Anchor = AnchorStyles.Top | AnchorStyles.Left };
                fb.SetBounds(FieldX, Y, W - FieldX - Pad, Px(34));
                Controls.Add(fb);
                Y = fb.Bottom + Px(hint == null ? 10 : 2);
                if (hint != null) { AddText(hint, Theme.Muted, Theme.Regular(8.5f), FieldX); Y += Px(4); }
                return tb;
            }

            tbName = Field("Name", existing?.Name, "frei wählbar, z. B. „NAS Büro“ oder „Server Buchhaltung“");
            tbShare = Field("Freigabe", existing?.Share, "z. B. \\\\NAS\\Backup");

            RowLabel("Laufwerk", Y, Px(34));
            cbLetter = new HpcCombo(34) { Width = Px(250) };
            cbLetter.Items.Add(L.T("ohne Laufwerksbuchstaben"));
            for (char c = 'Z'; c >= 'D'; c--) cbLetter.Items.Add(c + ":");
            cbLetter.SelectedIndex = 0;
            if (!string.IsNullOrEmpty(existing?.Letter))
                for (int i = 1; i < cbLetter.Items.Count; i++)
                    if (string.Equals((string)cbLetter.Items[i], existing.Letter, StringComparison.OrdinalIgnoreCase)) cbLetter.SelectedIndex = i;
            cbLetter.Location = new Point(FieldX, Y);
            Controls.Add(cbLetter);
            Y = cbLetter.Bottom + Px(10);

            tbUser = Field("Benutzer", existing?.User, "z. B. max, NAS\\max oder max@firma.de – leer = mit der Windows-Anmeldung");
            tbPass = Field("Passwort", "", existing != null && existing.User.Length > 0
                ? "Leer lassen: Das bisher abgelegte Passwort bleibt."
                : "Wird in der Windows-Anmeldeinformationsverwaltung abgelegt, nicht in einer Datei des Programms.");
            tbPass.UseSystemPasswordChar = true;

            tAuto = new ToggleSwitch("Beim Programmstart verbinden",
                                     "Vor einem Lauf wird bei Bedarf immer verbunden – auch ohne diesen Schalter.")
                    { Checked = existing?.AutoConnect ?? true, BackColor = Theme.Card };
            tAuto.Location = new Point(FieldX - Px(2), Y);
            Controls.Add(tAuto);
            Y = tAuto.Bottom + Px(8);

            lError = AddText(" ", Theme.Error, Theme.SemiBold(9f), FieldX);
            lError.Height = Px(36);
            Y = lError.Bottom;

            var cancel = AddButton("Abbrechen", ButtonKind.Secondary, 100, DialogResult.Cancel);
            var save = AddButton("Speichern", ButtonKind.Secondary, 110);
            var ok = AddButton("Speichern und verbinden", ButtonKind.Primary, 190);
            Bar.Controls.SetChildIndex(ok, 0);
            Bar.Controls.SetChildIndex(save, 1);
            AcceptButton = ok; CancelButton = cancel;
            Finish();

            void Accept(bool connect)
            {
                string name = tbName.Text.Trim(), root = NetShare.ShareRoot(tbShare.Text.Trim());
                string letter = cbLetter.SelectedIndex > 0 ? (string)cbLetter.Items[cbLetter.SelectedIndex] : "";
                if (name.Length == 0) { Error("Bitte einen Namen für das Profil angeben."); tbName.Focus(); return; }
                if (name.Length > 60 || name.IndexOfAny(new[] { '\\', '/', '*', '?', '"', '<', '>', '|', ':' }) >= 0)
                { Error("Der Name darf höchstens 60 Zeichen haben und keines der Zeichen \\ / : * ? \" < > | enthalten."); tbName.Focus(); return; }
                if (all.Any(o => o != existing && string.Equals(o.Name, name, StringComparison.OrdinalIgnoreCase)))
                { Error("Ein Profil mit diesem Namen gibt es schon."); tbName.Focus(); return; }
                if (root == null) { Error("Bitte die Freigabe als \\\\Server\\Freigabe angeben."); tbShare.Focus(); return; }
                if (letter.Length > 0 && all.Any(o => o != existing && string.Equals(o.Letter, letter, StringComparison.OrdinalIgnoreCase)))
                { Error("Diesen Laufwerksbuchstaben verwendet schon ein anderes Profil."); return; }
                Result = new NetProfile { Name = name, Share = root, Letter = letter, User = tbUser.Text.Trim(), AutoConnect = tAuto.Checked };
                ConnectNow = connect;
                DialogResult = DialogResult.OK;
            }
            ok.Click += (s, e) => Accept(true);
            save.Click += (s, e) => Accept(false);
            Shown += (s, e) => tbName.Focus();
        }

        private void Error(string text) { lError.ForeColor = Theme.Error; lError.Text = L.T(text); }
    }
}
