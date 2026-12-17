using System;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Xml;

static class PowerLog {
    [DllImport("wevtapi.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
    static extern IntPtr EvtQuery(IntPtr session,string path,string query,int flags);
    [DllImport("wevtapi.dll",SetLastError=true)]
    static extern bool EvtNext(IntPtr query,int count,[Out] IntPtr[] events,int timeout,int flags,out int returned);
    [DllImport("wevtapi.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
    static extern bool EvtRender(IntPtr context,IntPtr record,int flags,int bytes,StringBuilder xml,out int used,out int count);
    [DllImport("wevtapi.dll")] static extern bool EvtClose(IntPtr handle);

    const string Filter="*[System[(Provider[@Name='Microsoft-Windows-Kernel-General'] and (EventID=12 or EventID=13)) or " +
        "(Provider[@Name='Microsoft-Windows-Kernel-Power'] and (EventID=42 or EventID=107 or EventID=506 or EventID=507)) or " +
        "(Provider[@Name='Microsoft-Windows-Power-Troubleshooter'] and EventID=1)]]";

    static DateTime? Stamp(string text) {
        DateTime value;
        return DateTime.TryParse(text,CultureInfo.InvariantCulture,DateTimeStyles.AssumeUniversal|DateTimeStyles.AdjustToUniversal,out value)
            && value.Year>=2000 && value<=DateTime.UtcNow.AddMinutes(1) ? (DateTime?)value : null;
    }
    internal static void Import(Timeline history,string xml) {
        var doc=new XmlDocument { XmlResolver=null }; doc.LoadXml(xml);
        var system=doc.DocumentElement["System"];
        var t=Stamp(system["TimeCreated"].GetAttribute("SystemTime"));
        if(!t.HasValue) return;
        switch(system["EventID"].InnerText) {
            case "12": history.Add(t.Value,Power.Boot); break;
            case "13": history.Add(t.Value,Power.Shutdown); break;
            case "42": case "506": history.Add(t.Value,Power.Sleep); break;
            case "107": case "507": history.Add(t.Value,Power.Wake); break;
            case "1":
                DateTime? sleep=null, wake=null;
                foreach(XmlElement field in doc.GetElementsByTagName("Data")) {
                    if(field.GetAttribute("Name")=="SleepTime") sleep=Stamp(field.InnerText);
                    if(field.GetAttribute("Name")=="WakeTime") wake=Stamp(field.InnerText);
                }
                if(sleep<(wake??t.Value)) history.Add(sleep.Value,Power.Sleep);
                history.Add(wake??t.Value,Power.Wake); break;
        }
    }
    internal static bool Read(Timeline history,int limit) {
        IntPtr query=IntPtr.Zero;
        try {
            query=EvtQuery(IntPtr.Zero,"System",Filter,0x201); // channel, newest first
            if(query==IntPtr.Zero) return false;
            var records=new IntPtr[1]; var buffer=new StringBuilder(32768);
            bool found=false;
            for(int i=0;i<limit;i++) {
                int n,used,count;
                if(!EvtNext(query,1,records,500,0,out n)) return found && Marshal.GetLastWin32Error()==259;
                try {
                    buffer.Length=0;
                    if(!EvtRender(IntPtr.Zero,records[0],1,buffer.Capacity*2,buffer,out used,out count)) continue;
                    Import(history,buffer.ToString()); found=true;
                } catch(XmlException) {} finally { EvtClose(records[0]); }
            }
            return found;
        } catch(Exception) { return false; }
        finally { if(query!=IntPtr.Zero) EvtClose(query); }
    }
}
