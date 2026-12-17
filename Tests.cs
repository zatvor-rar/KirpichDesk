using System;
using System.Linq;
using System.IO;

class Tests {
    static int checks;
    static void Check(bool ok, string name) {
        if (!ok) throw new Exception(name);
        checks++;
    }
    static void Main() {
        var utc = new DateTime(2026,12,31,21,0,0,DateTimeKind.Utc);
        var now = Desk.Moscow(utc);
        Check(now == new DateTime(2027,1,1), "Moscow midnight");
        Check(Desk.Boot(now, 4320000010L) == now.AddDays(-50).AddMilliseconds(-10), "64 bit boot");
        Check(Desk.Duration(90061000) == "1 д 01:01:01", "uptime");
        var d = new Desk();
        Action<long,uint,string> tick = (ms,idle,name) => d.Sample(now.AddMilliseconds(ms),ms,idle,name);
        tick(0,0,"private"); tick(1000,0,"private");
        Check(!d.Enabled && d.Active == 0 && !d.Top.Any(), "opt in");
        d.Enabled = true;
        tick(2000,0,"A"); tick(3000,60000,"A"); tick(4000,60001,"A");
        tick(5000,0,"B"); tick(30000,0,"B");
        Check(d.Active == 1000, "idle, resume and gaps");
        tick(31500,0,"B"); tick(32700,0,"C"); tick(34400,0,"D"); tick(35400,0,"a");
        Check(string.Join(",",d.Top.Select(x=>x.Key)) == "A,D,B" && d.Top.First().Value == 2000, "ranking");
        d.Enabled=false; d.Enabled=true; tick(36400,0,"A");
        Check(d.Active==6400, "no bridging opt out");
        string file = Path.GetTempFileName();
        try {
            d.Click(); d.Click(); d.Snow=false; d.Save(file);
            var next=Desk.Load(file);
            Check(next.Enabled && !next.Snow && next.Coins==2 && next.Active==6400 && next.Top.Count()==3,"round trip");
            next.Sample(now.AddDays(1),37400,0,"A");
            Check(next.Active==0 && !next.Top.Any() && next.Coins==2,"daily reset");
            File.WriteAllText(file,"broken");
            Check(!Desk.Load(file).Enabled,"fail closed");
        } finally { File.Delete(file); }
        Console.WriteLine("OK: " + checks);
    }
}
