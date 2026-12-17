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
        Check(!Radio.Valid("file:///local") && Radio.Valid("https://example.org/live"),"stream scheme");
        using(var q=new Radio()) {
            Check(q.Names.Count==10,"catalog");
            q.Adjust(200); Check(q.Volume==100,"slider");
            q.Adjust(-200); Check(q.Volume==0,"mute");
        }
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
            using(var w=new BinaryWriter(File.Create(file))) {
                w.Write("KD1"); w.Write(30L); w.Write(false); w.Write(true);
                w.Write(now.Ticks); w.Write(800L); w.Write(1); w.Write("old"); w.Write(800L);
            }
            var bank=Desk.Load(file);
            Check(bank.Top.Single().Key=="old" && bank.Enabled && !bank.Snow && bank.Coins==30,"legacy KD1");
            Check(bank.Buy() && bank.Coins==20 && bank.Level==1,"first investment");
            bank.Earn(4999); Check(bank.Coins==20,"no early payout");
            bank.Earn(1); Check(bank.Coins==21,"five awake seconds");
            Check(bank.Buy() && bank.Coins==1 && !bank.Buy(),"rising price and insufficient funds");
            bank.Earn(12700); bank.Save(file); bank=Desk.Load(file); bank.Earn(2300);
            Check(bank.Coins==7 && bank.Level==2,"multiple periods and saved remainder");
            bank.Reset(); bank.Earn(10000);
            Check(bank.Level==0 && bank.Coins==0 && bank.Active==800 && bank.Enabled,"isolated reset");
            bank.Sample(now,0,0,null);
            for(int i=1;i<=20;i++) bank.Sample(now, i*i,0,"p"+i);
            Check(bank.Ranked.Count()==15 && bank.Ranked.ElementAt(1).Key=="p20" && bank.Ranked.Last().Key=="p7","expanded ranking");
            var h=bank.History;
            h.Add(utc,Power.Boot); h.Add(utc.AddHours(5),Power.Wake);
            h.Add(utc.AddHours(2),Power.Sleep); h.Add(utc.AddHours(2).AddSeconds(2),Power.Sleep);
            h.Add(utc.AddHours(5),Power.Wake); h.Add(utc.AddHours(5).AddSeconds(4),Power.Wake);
            h.Add(utc.AddHours(6),Power.Shutdown);
            h.Add(utc.AddHours(7),Power.Boot);
            bank.Save(file); h=Desk.Load(file).History;
            Check(h.Boots.Count==2 && h.Boots[0].End==utc.AddHours(6),"boot spans sleep");
            Check(h.Awake.Count==3 && h.Awake[0].End==utc.AddHours(2) && h.Awake[1].Start==utc.AddHours(5) && h.Awake[1].End==utc.AddHours(6),"missed events, duplicate sources and shutdown");
            Check(h.Awake.Last().End==null && h.Awake.Last().Start==utc.AddHours(7),"current interval");
            h.Add(utc.AddHours(8),Power.Sleep);
            Check(h.Awake.Last().End==utc.AddHours(8) && h.Boots.Last().End==null,"sleep closes only awake");
            h.Add(utc.AddDays(1),Power.Boot);
            Check(h.Boots[1].Interrupted && !h.Boots[1].Open && h.Boots.Last().Open,"missing shutdown is unknown");
#if WINDOWS_LOG_TESTS
            var log=new Timeline();
            string xml="<Event xmlns='http://schemas.microsoft.com/win/2004/08/events/event'><System><EventID>1</EventID>"+
                "<TimeCreated SystemTime='2020-03-03T13:02:00.0000000Z'/></System><EventData>"+
                "<Data Name='SleepTime'>2020-03-03T10:00:00Z</Data><Data Name='WakeTime'>2020-03-03T13:00:00Z</Data></EventData></Event>";
            PowerLog.Import(log,xml); PowerLog.Import(log,xml);
            log.Add(new DateTime(2020,3,3,8,0,0,DateTimeKind.Utc),Power.Boot);
            Check(log.Awake.Count==2 && log.Awake[0].End.Value.Hour==10 && log.Awake[1].Start.Minute==0,"paired XML event, not log delivery time");
            log.Add(new DateTime(2020,3,3,13,5,0,DateTimeKind.Utc),Power.Wake);
            Check(log.Awake.Count==2,"delayed resume notification without a sleep");
#endif
        } finally { File.Delete(file); }
        Console.WriteLine("OK: " + checks);
    }
}