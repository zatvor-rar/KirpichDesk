using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

static class Windows {
    [DllImport("kernel32.dll")] internal static extern long GetTickCount64();
    [DllImport("kernel32.dll")] internal static extern bool QueryUnbiasedInterruptTime(out long time);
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
    long uptime, lastClick=-10000, lastAwakeTick=-1, awakeTime;
    DateTime awakeStart;
    bool asleep, logOk, released, lastUnbiased;
    int refreshIn;
    readonly Radio radio=new Radio();
    readonly NotifyIcon tray=new NotifyIcon();
    readonly ContextMenuStrip menu=new ContextMenuStrip();
    readonly Bitmap sprite, squint;
    readonly Icon smallIcon;
    DateTime now;
    bool startup, saveError;
    int hover=-1, selected=-1, seconds;
    int tab, station, page;
    bool expanded, showAwake;
    const int Rows=6;
    List<Interval> Sessions { get { return showAwake ? desk.History.Awake : desk.History.Boots; } }
    readonly Rectangle[] targets={ new Rectangle(100,166,272,197), new Rectangle(24,539,160,50),
        new Rectangle(227,539,275,50), new Rectangle(552,539,345,50),
        new Rectangle(32,78,142,40), new Rectangle(184,78,142,40), new Rectangle(336,78,142,40),
        new Rectangle(464,297,425,213), new Rectangle(87,461,258,37), new Rectangle(354,461,48,37),
        new Rectangle(52,147,204,39), new Rectangle(266,147,215,39),
        new Rectangle(610,459,109,38), new Rectangle(729,459,109,38),
        Rectangle.Empty,Rectangle.Empty,Rectangle.Empty,Rectangle.Empty,Rectangle.Empty,
        Rectangle.Empty,Rectangle.Empty,Rectangle.Empty,Rectangle.Empty,Rectangle.Empty,
        new Rectangle(472,310,170,48), new Rectangle(653,310,188,48),
        new Rectangle(472,398,50,42), new Rectangle(791,398,50,42),
        new Rectangle(488,78,105,40), new Rectangle(530,416,255,31),
        new Rectangle(472,463,175,34),new Rectangle(658,463,183,34),
        new Rectangle(49,460,84,34),new Rectangle(335,460,84,34),
        new Rectangle(42,466,152,42),new Rectangle(202,466,105,42),new Rectangle(315,466,96,42),
        new Rectangle(419,466,120,42),new Rectangle(547,466,130,42),new Rectangle(685,466,193,42) };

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
        desk=Desk.Load(file); ReadPrefs();
        for(int i=0;i<10;i++) targets[14+i]=new Rectangle(48,142+i*31,371,29);
        var assembly=typeof(MainWindow).Assembly;
        using(var stream=assembly.GetManifestResourceStream("Kirpich.png"))
        using(var image=Image.FromStream(stream)) sprite=new Bitmap(image);
        squint=Squint(sprite);
        using(var stream=assembly.GetManifestResourceStream("Kirpich.ico")) {
            Icon=new Icon(stream,32,32);
            using(var other=assembly.GetManifestResourceStream("Kirpich.ico")) smallIcon=new Icon(other,16,16);
        }
        menu.Items.Add("Открыть",null,delegate { RestoreWindow(); });
        menu.Items.Add("Выход",null,delegate { Close(); });
        tray.Icon=smallIcon; tray.Text="KirpichDesk • Кирпич"; tray.ContextMenuStrip=menu;
        tray.MouseClick+=delegate(object sender,MouseEventArgs e) { if(e.Button==MouseButtons.Left) RestoreWindow(); };
        Text="KirpichDesk 3.0  •  Кирпич";
        FormBorderStyle=FormBorderStyle.FixedSingle; MaximizeBox=false;
        StartPosition=FormStartPosition.CenterScreen;
        ClientSize=new Size(920,600); DoubleBuffered=true;
        BackColor=Rgb(0x291e2b);
        if(windows) try { startup=Windows.Startup(null); } catch(Exception) { Text+=" — автозапуск недоступен"; }
        wall=Wall();
        logOk=windows && PowerLog.Read(desk.History,2048);
        var boot=Desk.Boot(DateTime.UtcNow,windows ? Windows.GetTickCount64() : 0);
        var last=desk.History.Boots.LastOrDefault();
        if(last==null || !last.Open || last.Start<boot.AddMinutes(-2)) {
            if(last!=null && last.End>boot) boot=DateTime.UtcNow;
            desk.History.Add(boot,Power.Boot);
        }
        EnsureAwake();
        UpdateClock();
        Save();
        sample.Tick+=delegate {
            if(refreshIn>0 && --refreshIn==0) {
                logOk=windows && PowerLog.Read(desk.History,48);
                if(!asleep) EnsureAwake();
                Save();
            }
            UpdateClock(); radio.Poll();
            if(++seconds%15==0 && (desk.Enabled || desk.Level>0)) Save();
        };
        frame.Tick+=delegate {
            if(tab!=3 && !desk.Snow && clock.ElapsedMilliseconds-lastClick>850) frame.Stop();
            if(Visible) Invalidate();
        };
        sample.Start(); frame.Enabled=desk.Snow;
    }
    void RestoreWindow() {
        WindowState=FormWindowState.Normal; Show(); Activate(); tray.Visible=false;
        if(desk.Snow || tab==3) frame.Start();
    }
    protected override void OnResize(EventArgs e) {
        base.OnResize(e);
        if(!released && WindowState==FormWindowState.Minimized && tray.Icon!=null) {
            tray.Visible=true; Hide(); frame.Stop();
        }
    }
    void EnsureAwake() {
        var current=desk.History.Awake.LastOrDefault();
        if(current==null || !current.Open) desk.History.Add(DateTime.UtcNow,Power.Wake);
    }
    protected override void WndProc(ref Message m) {
        if(m.Msg==0x218 && desk!=null) { // WM_POWERBROADCAST
            int code=m.WParam.ToInt32();
            if(code==4 || code==7 || code==18 || code==6) {
                if(code==4) {
                    UpdateClock(); asleep=true;
                    desk.History.Add(DateTime.UtcNow,Power.Sleep);
                } else {
                    if(asleep) {
                        desk.History.Add(DateTime.UtcNow,Power.Wake);
                        asleep=false; refreshIn=6;
                    }
                    UpdateClock(); refreshIn=6;
                }
                desk.BreakSample();
                Save();
            }
        }
        base.WndProc(ref m);
    }
    void UpdateClock() {
        long tick=windows ? Windows.GetTickCount64() : clock.ElapsedMilliseconds;
        long raw=0;
        bool unbiased=windows && Windows.QueryUnbiasedInterruptTime(out raw);
        long awakeTick=unbiased ? raw/10000 : tick;
        long delta=lastAwakeTick<0 || unbiased!=lastUnbiased ? 0 : Math.Max(0,awakeTick-lastAwakeTick);
        long gap=tick-uptime;
        if(lastAwakeTick>=0 && (unbiased ? lastUnbiased && gap-delta>2000 : gap>5000)) {
            if(asleep) {
                // The suspend broadcast arrived, but the resume broadcast was lost.
                asleep=false; EnsureAwake(); refreshIn=5;
            } else if(refreshIn==0) {
                desk.History.Add(DateTime.UtcNow.AddMilliseconds(-gap),Power.Sleep);
                desk.History.Add(DateTime.UtcNow,Power.Wake); refreshIn=5;
            }
            if(!unbiased) delta=0;
        }
        if(!asleep) {
            desk.Earn(delta);
            var current=desk.History.Awake.LastOrDefault();
            if(current!=null && current.Open && current.Start!=awakeStart) {
                awakeStart=current.Start;
                awakeTime=Math.Max(0,Math.Min(awakeTick,(long)(DateTime.UtcNow-awakeStart).TotalMilliseconds));
            } else awakeTime+=delta;
        }
        lastAwakeTick=awakeTick; lastUnbiased=unbiased; uptime=tick;
        now=Desk.Moscow(DateTime.UtcNow);
        uint idle=desk.Enabled && windows && !asleep ? Windows.Idle(uptime) : uint.MaxValue;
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
        UpdateClock(); Save(); base.OnFormClosing(e);
    }
    protected override void Dispose(bool disposing) {
        if(disposing && !released) {
            released=true;
            sample.Dispose(); frame.Dispose(); radio.Dispose(); DropClip(); tray.Visible=false; tray.Dispose(); menu.Dispose();
            if(wall!=null) { wall.Dispose(); sprite.Dispose(); squint.Dispose(); smallIcon.Dispose(); Icon.Dispose(); }
        }
        base.Dispose(disposing);
    }
    int[] Actions() {
        var ids=new List<int>{4,5,6,28};
        if(tab==0) ids.AddRange(new[]{0,8,9,7});
        else if(tab==1) ids.AddRange(Enumerable.Range(10,4));
        else if(tab==3) ids.AddRange(Enumerable.Range(34,6));
        else {
            ids.AddRange(Enumerable.Range(14,Math.Min(10,radio.Names.Count-offset)));
            ids.AddRange(new[]{32,33,24,25,26,29,27,30,31});
        }
        ids.AddRange(new[]{1,2,3}); return ids.ToArray();
    }
    int Hit(Point pt) {
        foreach(int id in Actions()) if(targets[id].Contains(pt)) return id;
        return -1;
    }
    protected override void OnMouseMove(MouseEventArgs e) {
        if(dragging) Drag(e.X);
        int i=Hit(e.Location);
        if(hover!=i) { hover=i; Cursor=i<0 ? Cursors.Default : Cursors.Hand; Invalidate(); }
    }
    protected override void OnMouseLeave(EventArgs e) { hover=-1; Invalidate(); }
    protected override void OnMouseDown(MouseEventArgs e) {
        if(e.Button==MouseButtons.Left) { selected=-1;
            if(Hit(e.Location)==29) { dragging=true; Capture=true; Drag(e.X); return; }
            ActivateTarget(Hit(e.Location)); }
    }
    protected override bool ProcessCmdKey(ref Message msg, Keys key) {
        if(selected==29 && (key==Keys.Left || key==Keys.Right)) { ActivateTarget(key==Keys.Left ? 26 : 27); return true; }
        if(key==Keys.Tab || key==(Keys.Shift|Keys.Tab)) {
            var ids=Actions(); int pos=Array.IndexOf(ids,selected);
            selected=ids[(Math.Max(-1,pos)+(key==Keys.Tab ? 1 : pos<0 ? 0 : -1)+ids.Length)%ids.Length];
            Invalidate(); return true;
        }
        if(key==Keys.Escape && expanded) { ActivateTarget(7); return true; }
        if(key==Keys.Enter || key==Keys.Space) { ActivateTarget(selected<0 ? (tab==0 ? 0 : tab==3 ? 39 : tab+4) : selected); return true; }
        return base.ProcessCmdKey(ref msg,key);
    }
    void ActivateTarget(int id) {
        if(id==28 || (id>=4 && id<=6)) { tab=id==28 ? 3 : id-4; if(tab==3) frame.Start(); expanded=false; targets[7]=new Rectangle(464,297,425,213); hover=-1; Invalidate(); return; }
        if(id>=14 && id<24) { station=offset+id-14; Invalidate(); return; }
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
            case 7:
                expanded=!expanded; targets[7]=expanded ? new Rectangle(464,124,425,386) : new Rectangle(464,297,425,213); break;
            case 8:
                UpdateClock();
                if(!desk.Buy()) MessageBox.Show(this,"Недостаточно монет. Нажмите на кирпич, чтобы заработать ещё.","Вложение");
                break;
            case 9:
                if(MessageBox.Show(this,"Обнулить баланс и все вложения? Вернуть их будет нельзя.","Корзина",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)==DialogResult.Yes) desk.Reset();
                break;
            case 10: case 11: showAwake=id==11; page=0; break;
            case 12: page=Math.Max(0,page-1); break;
            case 13: if((page+1)*Rows<Sessions.Count) page++; break;

            case 30: case 31: EditStation(id==30); break;
            case 32: case 33:
                offset=Math.Max(0,Math.Min((radio.Names.Count-1)/10*10,offset+(id==32 ? -10 : 10)));
                station=offset; break;
            case 34: skin=(skin+1)%skins.Length; Store(); break;
            case 35: case 36: case 37: case 38: bits^=1<<(id-35); Store(); break;
            case 39: ChooseClip(); break;
            case 24: radio.Play(station); break;
            case 25: radio.Pause(); break;
            case 26: case 27: radio.Adjust(id==26 ? -5 : 5); Store(); break;
            default: return;
        }
        Save();
    }
}