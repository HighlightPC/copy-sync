using System; using System.Reflection; using System.Drawing; using System.Windows.Forms; using System.Threading; using System.Collections.Generic; using System.Linq;
// args: zoom width height columns outprefix [old]
class T {
  static Assembly asm; static int fails=0;
  const BindingFlags BF = BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
  static object F(object o,string n){ return o.GetType().GetField(n,BF).GetValue(o); }
  static object Call(object o,string n,params object[] a){ return o.GetType().GetMethods(BF).First(m=>m.Name==n && m.GetParameters().Length==a.Length).Invoke(o,a); }
  static void Pump(int ms=300){ for(int i=0;i<ms/25;i++){ Application.DoEvents(); Thread.Sleep(25);} Application.RaiseIdle(EventArgs.Empty); Application.DoEvents(); }
  static void Check(string what, bool ok, string detail=""){ Console.WriteLine((ok?"ok    ":"FAIL  ")+what+(detail!=""?"  ["+detail+"]":"")); if(!ok) fails++; }
  static void Snap(Form f,string file){ Pump(200); var r=f.RectangleToScreen(f.ClientRectangle); var b=new Bitmap(r.Width,r.Height); using(var g=Graphics.FromImage(b)) g.CopyFromScreen(r.Location,Point.Empty,r.Size); b.Save(file); }
  static string pre; static bool old;
  [STAThread] static void Main(string[] a){
    float zoom=float.Parse(a[0], System.Globalization.CultureInfo.InvariantCulture); int W=int.Parse(a[1]), H=int.Parse(a[2]), cols=int.Parse(a[3]); pre=a[4]; old=a.Length>5;
    asm = Assembly.LoadFrom("HPC-CopySync.exe");
    var theme = asm.GetType("RobocopyUI.Theme");
    theme.GetField("Scale").SetValue(null, zoom); theme.GetField("FontZoom",BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public).SetValue(null, zoom);
    theme.GetMethod("Apply").Invoke(null, new object[]{"HPC", false});
    var cur = asm.GetType("RobocopyUI.AppPrefs").GetProperty("Current", BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic).GetValue(null);
    cur.GetType().GetField("Language").SetValue(cur, "de"); cur.GetType().GetField("Dark").SetValue(cur, false);
    var fc = cur.GetType().GetField("Columns"); if (fc!=null) fc.SetValue(cur, cols);
    var cli = Activator.CreateInstance(asm.GetType("RobocopyUI.CliOptions"), true);
    var f = (Form)Activator.CreateInstance(asm.GetType("RobocopyUI.MainForm"), BF, null, new object[]{cli}, null);
    f.StartPosition = FormStartPosition.Manual; f.Location = new Point(0,0); f.MinimumSize=Size.Empty; f.Size = new Size(W, H);
    f.Shown += (s,e) => { var t = new System.Windows.Forms.Timer{Interval=1500}; t.Tick += (s2,e2) => { t.Stop(); try { Run(f); } catch(Exception ex){ Console.WriteLine("EXC "+ex); fails++; } Console.WriteLine(fails==0?"BESTANDEN":"FEHLER: "+fails); f.Close(); }; t.Start(); };
    Application.Run(f);
    Environment.Exit(fails==0?0:1);
  }
  // Abstand zwischen dem untersten sichtbaren Element und der Kachel-Unterkante
  static int Gap(Control card){ int lb=0; Rectangle cr=card.RectangleToScreen(card.ClientRectangle);
    Action<Control> w=null; w=c=>{ foreach(Control k in c.Controls){ if(!k.Visible) continue; var r=k.RectangleToScreen(k.ClientRectangle);
      for (Control p=c; p!=null && p!=card; p=p.Parent) r.Intersect(p.RectangleToScreen(p.ClientRectangle));
      bool leaf = k.Controls.Count==0 || k.GetType().Name=="ToggleSwitch" || k.GetType().Name=="FieldBox" || k.GetType().Name=="HpcCombo" || k.GetType().Name=="CodePanel";
      if(leaf){ if(r.Bottom>lb && r.Height>0) lb=r.Bottom; } else w(k);} }; w(card);
    return cr.Bottom - lb; }
  static void Run(Form f){
    var tiles = F(f,"tiles"); var map = (System.Collections.IDictionary)F(tiles,"tiles");
    Func<string,Control> tile = id => (Control)map[id];
    float sc=(float)asm.GetType("RobocopyUI.Theme").GetField("Scale").GetValue(null);
    int allowed=(int)Math.Round(14*sc)+6;
    Snap(f, pre+"_haupt.png");
    var pills = new List<RadioButton>(); Action<Control> walk=null; walk=c=>{ foreach(Control k in c.Controls){ if(k.GetType().Name=="NavPill") pills.Add((RadioButton)k); walk(k);} }; walk(f);
    foreach (var id in new[]{"paths","mode","actions","cmd"}) { int g=Gap(tile(id)); Check(id+": Leerraum unten "+g+" px", g<=allowed && g>=0); }
    for(int i=0;i<pills.Count;i++){ pills[i].Checked=true; Pump(400); int g=Gap(tile("opt")); Check("Optionen/"+pills[i].Text+": Leerraum unten "+g+" px (h="+tile("opt").Height+")", g<=allowed && g>=0);
      if (i==0) Snap(f, pre+"_opt"+i+".png"); }
    pills[0].Checked=true; Pump(400);
    if (old) return;
    // flacher ziehen: Seite rollt, Kachel bleibt ohne Leerraum
    Call(tiles,"BeginSize","opt",true,-1,new Point(0,500)); Call(tiles,"DragSize",new Point(0,400)); Call(tiles,"EndSize"); Pump(500);
    { int g=Gap(tile("opt")); Check("Optionen flacher gezogen: Leerraum "+g+" px (h="+tile("opt").Height+")", g<=allowed && g>=0); }
    Snap(f, pre+"_optflach.png");
    // höher als Inhalt ziehen: bleibt beim Inhalt
    int hAuto=0; Call(tiles,"ResetHeight","opt"); Pump(500); hAuto=tile("opt").Height;
    Call(tiles,"BeginSize","opt",true,-1,new Point(0,500)); Call(tiles,"DragSize",new Point(0,700)); Call(tiles,"EndSize"); Pump(500);
    Check("Optionen höher gezogen: bleibt beim Inhalt", tile("opt").Height==hAuto, hAuto+" -> "+tile("opt").Height);
    // Start-Kachel: Unterkante zieht nicht
    int ha=tile("actions").Height; Call(tiles,"BeginSize","actions",true,-1,new Point(0,500)); Call(tiles,"DragSize",new Point(0,600)); Call(tiles,"EndSize"); Pump(400);
    Check("Steuerung: Höhe bleibt am Inhalt", tile("actions").Height==ha, ha+" -> "+tile("actions").Height);
    // Spaltengrenzen ziehen
    var root=(Control)F(f,"rootTable"); var hosts=(Panel[])F(tiles,"Hosts");
    int n=hosts.Length; Check("Spalten: "+n, n==(int)F(tiles,"Columns"));
    for (int gap=0; gap<n-1; gap++){ int w0=hosts[gap].Width; int sx=root.PointToScreen(new Point(hosts[gap].Parent.Left+ (hosts[gap].Parent==root?0:0) + w0 - 60, 0)).X;
      var gx = root.PointToScreen(new Point(0,0)).X; int[] cw=((TableLayoutPanel)root).GetColumnWidths(); int left=root.Padding.Left; for(int k=0;k<gap;k++) left+=cw[k];
      sx = gx + left + cw[gap] - 60;
      Call(tiles,"BeginSize",(string)((System.Collections.IList)((Array)F(tiles,"cols")).GetValue(gap))[0],false,gap,new Point(0,0)); Call(tiles,"DragSize",new Point(sx,0)); Call(tiles,"EndSize"); Pump(400);
      Check("Grenze "+gap+" ziehen", hosts[gap].Width < w0-30, w0+" -> "+hosts[gap].Width); }
    Snap(f, pre+"_breiten.png");
  }
}
