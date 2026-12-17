using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

static class Windows {
    [DllImport("kernel32.dll")] internal static extern long GetTickCount64();
    [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref Input input);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr handle,out uint pid);
    [StructLayout(LayoutKind.Sequential)] struct Input { public uint Size, Tick; }
    internal static uint Idle(long tick) {
        var input=new Input { Size=8 };
        return GetLastInputInfo(ref input) ? unchecked((uint)tick-input.Tick) : uint.MaxValue;
    }
    internal static string Foreground() {
        uint pid;
        if(GetWindowThreadProcessId(GetForegroundWindow(),out pid)==0 || pid==0) return null;
        try { using(var p=Process.GetProcessById((int)pid)) return p.ProcessName; }
        catch(ArgumentException) {} catch(InvalidOperationException) {} catch(System.ComponentModel.Win32Exception) {}
        return null;
    }
    const string Run=@"Software\Microsoft\Windows\CurrentVersion\Run";
    internal static bool Startup(bool? set) {
        string cmd="\""+Application.ExecutablePath+"\"";
        using(var key=set.HasValue ? Registry.CurrentUser.CreateSubKey(Run) : Registry.CurrentUser.OpenSubKey(Run)) {
            if(key==null) return false;
            if(set==true) key.SetValue("KirpichDesk",cmd);
            if(set==false) key.DeleteValue("KirpichDesk",false);
            return (key.GetValue("KirpichDesk") as string)==cmd;
        }
    }
}

partial class MainWindow : Form {
    readonly string file=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"KirpichDesk","state.bin");
    readonly Desk desk;
    readonly Timer sample=new Timer { Interval=1000 }, frame=new Timer { Interval=40 };
    readonly Stopwatch clock=Stopwatch.StartNew();
    readonly bool windows=Environment.OSVersion.Platform==PlatformID.Win32NT;
    long uptime, lastClick=-10000;
    DateTime now;
    bool startup, saveError;
    int hover=-1, selected=-1, seconds;
    readonly Rectangle[] targets={ new Rectangle(103,201,272,168), new Rectangle(24,539,160,50),
        new Rectangle(227,539,275,50), new Rectangle(552,539,345,50) };

    [STAThread] static void Main() {
        bool first;
        using(var mutex=new System.Threading.Mutex(true,"Local\\KirpichDesk.Window",out first)) {
            if(!first) return;
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            using(var form=new MainWindow()) Application.Run(form);
        }
    }
    public MainWindow() {
        desk=Desk.Load(file);
        Text="KirpichDesk  •  Кирпич";
        FormBorderStyle=FormBorderStyle.FixedSingle; MaximizeBox=false;
        StartPosition=FormStartPosition.CenterScreen;
        ClientSize=new Size(920,600); DoubleBuffered=true;
        BackColor=Rgb(0x291e2b);
        if(windows) try { startup=Windows.Startup(null); } catch(Exception) { Text+=" — автозапуск недоступен"; }
        wall=Wall();
        UpdateClock();
        sample.Tick+=delegate { UpdateClock(); if(++seconds%15==0 && desk.Enabled) Save(); };
        frame.Tick+=delegate {
            if(!desk.Snow && clock.ElapsedMilliseconds-lastClick>850) frame.Stop();
            if(WindowState!=FormWindowState.Minimized) Invalidate();
        };
        sample.Start(); frame.Enabled=desk.Snow;
    }
    void UpdateClock() {
        uptime=windows ? Windows.GetTickCount64() : clock.ElapsedMilliseconds;
        now=Desk.Moscow(DateTime.UtcNow);
        uint idle=desk.Enabled && windows ? Windows.Idle(uptime) : uint.MaxValue;
        desk.Sample(now,uptime,idle,idle<=60000 ? Windows.Foreground() : null);
        Invalidate();
    }
    void Save() {
        try {
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            desk.Save(file); saveError=false;
        } catch(IOException) { saveError=true; } catch(UnauthorizedAccessException) { saveError=true; }
        Invalidate();
    }
    protected override void OnFormClosing(FormClosingEventArgs e) {
        Save(); base.OnFormClosing(e);
    }
    protected override void Dispose(bool disposing) {
        if(disposing) { sample.Dispose(); frame.Dispose(); if(wall!=null) wall.Dispose(); }
        base.Dispose(disposing);
    }
    int Hit(Point pt) { return Array.FindIndex(targets,r=>r.Contains(pt)); }
    protected override void OnMouseMove(MouseEventArgs e) {
        int i=Hit(e.Location);
        if(hover!=i) { hover=i; Cursor=i<0 ? Cursors.Default : Cursors.Hand; Invalidate(); }
    }
    protected override void OnMouseLeave(EventArgs e) { hover=-1; Invalidate(); }
    protected override void OnMouseDown(MouseEventArgs e) {
        if(e.Button==MouseButtons.Left) { selected=-1; ActivateTarget(Hit(e.Location)); }
    }
    protected override bool ProcessCmdKey(ref Message msg, Keys key) {
        if(key==Keys.Tab || key==(Keys.Shift|Keys.Tab)) {
            selected=key==Keys.Tab ? (selected+1)%4 : (selected<1 ? 3 : selected-1);
            Invalidate(); return true;
        }
        if(key==Keys.Enter || key==Keys.Space) { ActivateTarget(Math.Max(0,selected)); return true; }
        return base.ProcessCmdKey(ref msg,key);
    }
    void ActivateTarget(int id) {
        switch(id) {
            case 0: desk.Click(); lastClick=clock.ElapsedMilliseconds; frame.Start(); break;
            case 1: desk.Snow=!desk.Snow; frame.Start(); break;
            case 2:
                if(!desk.Enabled && MessageBox.Show(this,"Считать активное время и сохранять имена процессов активного окна с длительностью за сегодня?\n\nТолько на этом компьютере, без заголовков окон. Простой свыше минуты не учитывается.","Учёт активности",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes) return;
                desk.Enabled=!desk.Enabled; UpdateClock(); break;
            case 3:
                try { if(windows) startup=Windows.Startup(!startup); }
                catch(Exception) { MessageBox.Show(this,"Не удалось изменить автозапуск.","KirpichDesk"); }
                break;
            default: return;
        }
        Save();
    }
}
