using System; using System.Reflection; using System.Drawing; using System.Windows.Forms; using System.IO; using System.Linq;
class M {
  const BindingFlags BF = BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
  static object F(object o,string n){ return o.GetType().GetField(n,BF).GetValue(o); }
  [STAThread] static void Main(){
    var asm = Assembly.LoadFrom("HPC-CopySync.exe");
    asm.GetType("RobocopyUI.Theme").GetMethod("Apply").Invoke(null, new object[]{"HPC", false});
    var cur = asm.GetType("RobocopyUI.AppPrefs").GetProperty("Current", BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic).GetValue(null);
    cur.GetType().GetField("Language").SetValue(cur, "de");
    var f = (Form)Activator.CreateInstance(asm.GetType("RobocopyUI.MainForm"), BF, null, new object[]{Activator.CreateInstance(asm.GetType("RobocopyUI.CliOptions"), true)}, null);
    f.StartPosition = FormStartPosition.Manual; f.Location = new Point(0,0); f.Size = new Size(1440, 950);
    int n=0;
    f.Shown += (s,e) => { var t = new Timer{Interval=400}; t.Tick += (s2,e2) => {
        var tiles = F(f,"tiles"); var map = (System.Collections.IDictionary)F(tiles,"tiles");
        if (n==2) { f.GetType().GetMethod("ResetDashboard",BF).Invoke(f,null); }
        if (n>=4) { var sw = new StringWriter();
          foreach (string id in new[]{"paths","mode","opt","cmd","actions","out"}) { var c=(Control)map[id]; if (c.Parent==null) continue; var r=c.RectangleToScreen(c.ClientRectangle); sw.WriteLine(id+" "+r.X+" "+r.Y+" "+r.Width+" "+r.Height); }
          File.WriteAllText("state.tmp", sw.ToString()); File.Copy("state.tmp","state.txt",true); }
        if (File.Exists("snap.req")) { File.Delete("snap.req"); var r=f.RectangleToScreen(f.ClientRectangle); var b=new Bitmap(r.Width,r.Height); using(var g=Graphics.FromImage(b)) g.CopyFromScreen(r.Location,Point.Empty,r.Size); b.Save("mouse_"+n+".png"); }
        if (File.Exists("quit.req")) f.Close();
        n++; }; t.Start(); };
    Application.Run(f);
  }
}
