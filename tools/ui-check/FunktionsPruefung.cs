using System; using System.Reflection; using System.Drawing; using System.Windows.Forms; using System.Threading; using System.Collections.Generic; using System.Linq;
class T {
  static Assembly asm; static int fails=0;
  const BindingFlags BF = BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
  static object F(object o,string n){ return o.GetType().GetField(n,BF).GetValue(o); }
  static object Call(object o,string n,params object[] a){ return o.GetType().GetMethods(BF).First(m=>m.Name==n && m.GetParameters().Length==a.Length
      && m.GetParameters().Select((p,i)=>a[i]==null || p.ParameterType.IsInstanceOfType(a[i])).All(x=>x)).Invoke(o,a); }
  static void Pump(int ms=250){ for(int i=0;i<ms/25;i++){ Application.DoEvents(); Thread.Sleep(25);} Application.RaiseIdle(EventArgs.Empty); Application.DoEvents(); }
  static void Check(string what, bool ok, string detail=""){ Console.WriteLine((ok?"ok    ":"FAIL  ")+what+(detail!=""?"  ["+detail+"]":"")); if(!ok) fails++; }
  static void Snap(Form f,string file){ Pump(150); var r=f.RectangleToScreen(f.ClientRectangle); var b=new Bitmap(r.Width,r.Height); using(var g=Graphics.FromImage(b)) g.CopyFromScreen(r.Location,Point.Empty,r.Size); b.Save(file); }
  [STAThread] static void Main(string[] a){
    asm = Assembly.LoadFrom("HPC-CopySync.exe");
    var theme = asm.GetType("RobocopyUI.Theme");
    theme.GetMethod("Apply").Invoke(null, new object[]{"HPC", false});
    var cur = asm.GetType("RobocopyUI.AppPrefs").GetProperty("Current", BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic).GetValue(null);
    cur.GetType().GetField("Language").SetValue(cur, "de"); cur.GetType().GetField("Dark").SetValue(cur, false); cur.GetType().GetField("Design").SetValue(cur, "HPC");
    var cli = Activator.CreateInstance(asm.GetType("RobocopyUI.CliOptions"), true);
    var f = (Form)Activator.CreateInstance(asm.GetType("RobocopyUI.MainForm"), BF, null, new object[]{cli}, null);
    f.StartPosition = FormStartPosition.Manual; f.Location = new Point(0,0); f.Size = new Size(1440, 950);
    f.Shown += (s,e) => { var t = new System.Windows.Forms.Timer{Interval=1200}; t.Tick += (s2,e2) => { t.Stop(); try { Run(f); } catch(Exception ex){ Console.WriteLine("EXC "+ex); fails++; } Console.WriteLine(fails==0?"ALLE PRUEFUNGEN BESTANDEN":"FEHLER: "+fails); f.Close(); }; t.Start(); };
    Application.Run(f);
    Environment.Exit(fails==0?0:1);
  }
  static void Run(Form f){
    var tiles = F(f,"tiles"); var map = (System.Collections.IDictionary)F(tiles,"tiles"); var prefs = F(f,"prefs");
    Func<string,Control> tile = id => (Control)map[id];
    Func<string,bool> shown = id => tile(id).Parent != null && tile(id).Visible && tile(id).Width > 0;
    // Ausgangslage: alles einblenden, Standardhöhen
    Call(f,"ResetDashboard"); Pump();
    Call(tiles,"SetHidden","run",false); Pump();
    Snap(f,"t0_start.png");

    // ---- 1. Höhe jeder Kachel ziehen ----
    foreach (var id in new[]{"cmd","run"}) {   // Quelle/Ziel, Modus, Steuerung: Höhe = Inhalt; Optionen nur flacher (KachelHoehen.cs)
      int h0 = tile(id).Height; var p = new Point(500,500);
      Call(tiles,"BeginSize",id,true,false,p); Call(tiles,"DragSize",new Point(500,560)); Call(tiles,"EndSize"); Pump();
      int h1 = tile(id).Height;
      Check("Höhe ziehen +60: "+id, Math.Abs(h1-h0-60)<=2, h0+" -> "+h1);
    }
    Snap(f,"t1_hoeher.png");
    // Optionen kleiner als der Inhalt: Seite rollt
    { int h0=tile("opt").Height; Call(tiles,"BeginSize","opt",true,false,new Point(0,500)); Call(tiles,"DragSize",new Point(0,340)); Call(tiles,"EndSize"); Pump();
      Check("Optionen flacher -160", Math.Abs(tile("opt").Height-(h0-160))<=2, h0+" -> "+tile("opt").Height); }
    { int h0=tile("run").Height; Call(tiles,"BeginSize","run",true,false,new Point(0,500)); Call(tiles,"DragSize",new Point(0,400)); Call(tiles,"EndSize"); Pump();
      Check("Fortschritt flacher -100", Math.Abs(tile("run").Height-(h0-100))<=2, h0+" -> "+tile("run").Height); }
    { int h0=tile("cmd").Height; Call(tiles,"BeginSize","cmd",true,false,new Point(0,500)); Call(tiles,"DragSize",new Point(0,470)); Call(tiles,"EndSize"); Pump();
      Check("Befehl flacher -30", Math.Abs(tile("cmd").Height-(h0-30))<=2, h0+" -> "+tile("cmd").Height); }
    Check("Höhen gespeichert", ((string)prefs.GetType().GetField("TileHeights").GetValue(prefs)).Contains("opt:"), (string)prefs.GetType().GetField("TileHeights").GetValue(prefs));
    Snap(f,"t2_gemischt.png");

    // ---- 2. Breite: am Rand ziehen ----
    var hosts = (Panel[])F(tiles,"Hosts"); int w0 = hosts[0].Width;
    var root = (Control)F(f,"rootTable"); int sx = root.PointToScreen(new Point((int)(root.Width*0.40),0)).X;
    Call(tiles,"BeginSize","paths",false,true,new Point(0,0)); Call(tiles,"DragSize",new Point(sx,0)); Call(tiles,"EndSize"); Pump();
    Check("Breite links schmaler (40 %)", hosts[0].Width < w0-80, w0+" -> "+hosts[0].Width);
    int w1 = hosts[0].Width; sx = root.PointToScreen(new Point((int)(root.Width*0.62),0)).X;
    Call(tiles,"BeginSize","out",false,true,new Point(0,0)); Call(tiles,"DragSize",new Point(sx,0)); Call(tiles,"EndSize"); Pump();
    Check("Breite über rechte Kachel (62 %)", hosts[0].Width > w1+150, w1+" -> "+hosts[0].Width);
    Check("Spalte gespeichert", (int)prefs.GetType().GetField("ColumnSplit").GetValue(prefs)==62, ""+prefs.GetType().GetField("ColumnSplit").GetValue(prefs));
    // Ecke: beides
    { int h0=tile("mode").Height; int ww=hosts[0].Width; sx = root.PointToScreen(new Point((int)(root.Width*0.50),0)).X;
      Call(tiles,"BeginSize","mode",true,true,new Point(0,300)); Call(tiles,"DragSize",new Point(sx,340)); Call(tiles,"EndSize"); Pump();
      Check("Ecke an Modus: Breite (Höhe folgt dem Inhalt)", hosts[0].Width<ww-50, h0+"->"+tile("mode").Height+", "+ww+"->"+hosts[0].Width); }
    Snap(f,"t3_breite.png");

    // ---- 3. Doppelklick: automatische Höhe ----
    Call(tiles,"ResetHeight","opt"); Pump();
    var pills = new List<RadioButton>(); Action<Control> walk=null; walk=c=>{ foreach(Control k in c.Controls){ if(k.GetType().Name=="NavPill") pills.Add((RadioButton)k); walk(k);} }; walk(f);
    int[] hs = new int[pills.Count];
    for(int i=0;i<pills.Count;i++){ pills[i].Checked=true; Pump(200); hs[i]=tile("opt").Height; }
    Check("Optionen automatisch: Höhe folgt der Seite", hs.Distinct().Count()>=4, string.Join(",",hs));
    pills[0].Checked=true; Pump();
    // kein Leerraum: unterstes Element der Seite endet knapp über dem Kachelrand
    { Control lowest=null; int lb=0; Action<Control> w2=null; w2=c=>{ foreach(Control k in c.Controls){ if(!k.Visible) continue; var r=k.RectangleToScreen(k.ClientRectangle); if(k.Controls.Count==0 && r.Bottom>lb){lb=r.Bottom;lowest=k;} w2(k);} }; w2(tile("opt"));
      int gap = tile("opt").RectangleToScreen(tile("opt").ClientRectangle).Bottom - lb;
      Check("Optionen ohne Leerraum unten", gap>=0 && gap<=40, "Abstand "+gap+" px"); }

    // ---- 4. Einstellungen: Schalter blenden sofort aus und ein ----
    var timer = new System.Windows.Forms.Timer{Interval=900};
    timer.Tick += (s,e) => { timer.Stop();
      Form dlg = Application.OpenForms.Cast<Form>().FirstOrDefault(x=>x.GetType().Name=="SettingsDialog");
      if (dlg==null){ Check("Einstellungsfenster offen", false); return; }
      var tt = (System.Collections.IDictionary)F(dlg,"tTiles"); var th=(CheckBox)F(dlg,"tHeader");
      foreach (var id in new[]{"cmd","run","mode"}) ((CheckBox)tt[id]).Checked=false; th.Checked=false; Pump();
      Check("Schalter aus: Befehl sofort weg", !shown("cmd")); Check("Schalter aus: Fortschrittskachel sofort weg", !shown("run")); Check("Schalter aus: Modus sofort weg", !shown("mode"));
      Check("Schalter aus: Kopfleisten-Fortschritt sofort weg", !((Control)F(f,"headerProgress")).Visible);
      Snap(dlg,"t4_einstellungen.png");
      ((CheckBox)tt["mode"]).Checked=true; Pump();
      Check("Schalter an: Modus sofort wieder da", shown("mode"));
      dlg.DialogResult=DialogResult.OK; };
    timer.Start();
    Call(f,"ShowSettings",Enum.Parse(asm.GetType("RobocopyUI.SettingsDialog+Page"),"Dashboard")); Pump();
    Action refetch = () => { var nf = Application.OpenForms.Cast<Form>().LastOrDefault(x=>x.GetType().Name=="MainForm" && !x.IsDisposed); if (nf!=null && nf!=f) { Console.WriteLine("      (Fenster wurde neu aufgebaut)"); f=nf; tiles=F(f,"tiles"); map=(System.Collections.IDictionary)F(tiles,"tiles"); prefs=F(f,"prefs"); } };
    refetch(); Pump(600);
    Check("Nach Speichern: Befehl bleibt aus", !shown("cmd"));
    Check("Nach Speichern: beide Fortschrittsanzeigen bleiben aus", !shown("run") && !((Control)F(f,"headerProgress")).Visible);
    Check("Nach Speichern: Modus sichtbar", shown("mode"));
    Check("Gespeichert", (string)prefs.GetType().GetField("HiddenTiles").GetValue(prefs)=="cmd,run" && !(bool)prefs.GetType().GetField("HeaderProgress").GetValue(prefs), (string)prefs.GetType().GetField("HiddenTiles").GetValue(prefs));
    Snap(f,"t5_ausgeblendet.png");
    // Abbrechen stellt wieder her
    var timer2 = new System.Windows.Forms.Timer{Interval=900};
    timer2.Tick += (s,e) => { timer2.Stop();
      Form dlg = Application.OpenForms.Cast<Form>().First(x=>x.GetType().Name=="SettingsDialog");
      var tt = (System.Collections.IDictionary)F(dlg,"tTiles"); ((CheckBox)tt["paths"]).Checked=false; ((CheckBox)tt["cmd"]).Checked=true; Pump();
      Check("Vorschau: Quelle/Ziel weg, Befehl da", !shown("paths") && shown("cmd"));
      dlg.DialogResult=DialogResult.Cancel; };
    timer2.Start();
    Call(f,"ShowSettings",Enum.Parse(asm.GetType("RobocopyUI.SettingsDialog+Page"),"Dashboard")); Pump();
    refetch();
    Check("Abbrechen: alter Stand zurück", shown("paths") && !shown("cmd"));
    // ✕ an der Kachel und Menü
    Call(f,"ToggleTile","cmd"); Pump(); Check("Menü Ansicht › Bausteine: Befehl wieder da", shown("cmd"));
    Call(f,"ResetDashboard"); Pump();
    Check("Zurücksetzen: Standard", shown("cmd") && !shown("run") && ((Control)F(f,"headerProgress")).Visible);
    Snap(f,"t6_zurueck.png");
  }
}
