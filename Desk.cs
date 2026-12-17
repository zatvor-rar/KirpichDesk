using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

sealed class Desk {
    public static DateTime Moscow(DateTime utc) { return DateTime.SpecifyKind(utc.AddHours(3), DateTimeKind.Unspecified); }
    public static DateTime Boot(DateTime now, long ms) { return now.AddMilliseconds(-ms); }
    public static string Duration(long ms) {
        var t = TimeSpan.FromMilliseconds(ms);
        return (t.Days > 0 ? t.Days + " д " : "") + t.ToString(@"hh\:mm\:ss");
    }

    public bool Snow = true;
    public long Coins { get; private set; }
    public void Click() { if(Coins<long.MaxValue) Coins++; }
    public int Level { get; private set; }
    public long Price { get { return 10L*(Level+1L); } }
    int remainder;
    public bool Buy() {
        if(Coins<Price || Level==int.MaxValue) return false;
        Coins-=Price; Level++; return true;
    }
    public void Earn(long awakeMs) {
        if(Level==0 || awakeMs<=0) return;
        long periods=awakeMs/5000;
        remainder+=(int)(awakeMs%5000);
        periods+=remainder/5000; remainder%=5000;
        Coins=periods>(long.MaxValue-Coins)/Level ? long.MaxValue : Coins+periods*Level;
    }
    public void Reset() { Coins=Level=remainder=0; }
    public readonly Timeline History=new Timeline();
    public long Active { get; private set; }
    bool enabled;
    public bool Enabled {
        get { return enabled; }
        set { enabled=value; previous=null; }
    }
    DateTime day;
    long? previous;
    public void BreakSample() { previous=null; }
    readonly Dictionary<string,long> totals = new Dictionary<string,long>(StringComparer.OrdinalIgnoreCase);
    public IEnumerable<KeyValuePair<string,long>> Top {
        get { return Ranked.Take(3); }
    }
    public IEnumerable<KeyValuePair<string,long>> Ranked {
        get { return totals.OrderByDescending(p=>p.Value).ThenBy(p=>p.Key).Take(15); }
    }

    public void Sample(DateTime now, long tick, uint idle, string process) {
        if (now.Date != day) {
            day=now.Date; totals.Clear(); Active=0; previous=null;
        }
        if (!Enabled || idle>60000) { previous=null; return; }
        long elapsed=tick-(previous ?? tick);
        previous=tick;
        // Never credit a long pause (sleep, blocked UI, debugger) to one app.
        if (elapsed<=0 || elapsed>2000) return;
        Active+=elapsed;
        if (String.IsNullOrEmpty(process)) return;
        long old;
        totals.TryGetValue(process,out old);
        totals[process]=old+elapsed;
    }

    public void Save(string path) {
        string tmp=path+".tmp";
        using (var w=new BinaryWriter(File.Create(tmp))) {
            w.Write("KD1"); w.Write(Coins); w.Write(Snow); w.Write(Enabled);
            w.Write(day.Ticks); w.Write(Active); w.Write(totals.Count);
            foreach (var item in totals) { w.Write(item.Key); w.Write(item.Value); }
            w.Write("KD2"); w.Write(Level); w.Write(remainder); History.Write(w);
        }
        if (File.Exists(path)) File.Replace(tmp,path,null);
        else File.Move(tmp,path);
    }
    public static Desk Load(string path) {
        try {
            using (var r=new BinaryReader(File.OpenRead(path))) {
                if (r.ReadString()!="KD1") return new Desk();
                var d=new Desk { Coins=r.ReadInt64(), Snow=r.ReadBoolean(), Enabled=r.ReadBoolean(),
                    day=new DateTime(r.ReadInt64()), Active=r.ReadInt64() };
                int count=r.ReadInt32();
                for(int i=0;i<count;i++) d.totals.Add(r.ReadString(),r.ReadInt64());
                if(r.BaseStream.Position<r.BaseStream.Length) try {
                    if(r.ReadString()=="KD2") {
                        int level=r.ReadInt32(), rest=r.ReadInt32();
                        if(level>=0 && rest>=0 && rest<5000) { d.Level=level; d.remainder=rest; }
                        d.History.Read(r);
                    }
                } catch(IOException) {} catch(ArgumentException) {} catch(FormatException) {}
                return d;
            }
        } catch (IOException) {} catch (ArgumentException) {} catch (FormatException) {} catch (UnauthorizedAccessException) {}
        return new Desk();
    }
}

enum Power : byte { Sleep, Shutdown, Boot, Wake }
sealed class Interval {
    public DateTime Start;
    public DateTime? End;
    public bool Interrupted;
    public bool Open { get { return !End.HasValue && !Interrupted; } }
}

// Store boundaries, not derived rows: late log records can split a saved interval.
sealed class Timeline {
    const int Limit=8192;
    readonly SortedSet<long> points=new SortedSet<long>();
    readonly List<Interval> boots=new List<Interval>(), awake=new List<Interval>();
    bool dirty;
    public List<Interval> Boots { get { Build(); return boots; } }
    public List<Interval> Awake { get { Build(); return awake; } }
    public void Add(DateTime utc,Power kind) {
        // Use the sub-millisecond ticks to order simultaneous boundaries.
        long key=utc.Ticks/10000*10000+(int)kind;
        if(!points.Add(key)) return;
        if(points.Count>Limit) points.Remove(points.Min);
        dirty=true;
    }
    static void Close(List<Interval> rows,DateTime? end) {
        var current=rows.LastOrDefault();
        if(current==null || !current.Open) return;
        current.End=end; current.Interrupted=!end.HasValue;
    }
    static bool Start(List<Interval> rows,DateTime time) {
        var last=rows.LastOrDefault();
        if(last!=null && last.Open && (time-last.Start).TotalSeconds<90) return false;
        Close(rows,null); rows.Add(new Interval { Start=time }); return true;
    }
    void Build() {
        if(!dirty) return;
        dirty=false; boots.Clear(); awake.Clear();
        foreach(long key in points) {
            var t=new DateTime(key/10000*10000,DateTimeKind.Utc);
            switch((Power)(key%10000)) {
                case Power.Shutdown: Close(boots,t); Close(awake,t); break;
                case Power.Sleep: Close(awake,t); break;
                case Power.Boot:
                    if(Start(boots,t)) { Close(awake,null); Start(awake,t); }
                    break;
                case Power.Wake:
                    // Windows can send a second resume when the user returns much later.
                    if(awake.Count==0 || !awake.Last().Open) Start(awake,t);
                    break;
            }
        }
    }
    public void Write(BinaryWriter w) {
        w.Write(points.Count); foreach(long key in points) w.Write(key);
    }
    public void Read(BinaryReader r) {
        int n=r.ReadInt32(); if(n<0 || n>Limit) return;
        for(int i=0;i<n;i++) {
            long key=r.ReadInt64();
            if(key>=0 && key<=DateTime.MaxValue.Ticks && key%10000<4) points.Add(key);
        }
        dirty=true;
    }
}
