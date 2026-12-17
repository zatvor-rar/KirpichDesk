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
    public void Click() { Coins++; }
    public long Active { get; private set; }
    bool enabled;
    public bool Enabled {
        get { return enabled; }
        set { enabled=value; previous=null; }
    }
    DateTime day;
    long? previous;
    readonly Dictionary<string,long> totals = new Dictionary<string,long>(StringComparer.OrdinalIgnoreCase);
    public IEnumerable<KeyValuePair<string,long>> Top {
        get { return totals.OrderByDescending(p=>p.Value).ThenBy(p=>p.Key).Take(3); }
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
                return d;
            }
        } catch (IOException) {} catch (ArgumentException) {} catch (FormatException) {} catch (UnauthorizedAccessException) {}
        return new Desk();
    }
}
