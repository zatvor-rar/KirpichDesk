using System;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;

sealed class Radio : IDisposable {
    public static readonly string[,] Stations={
        {"Rammstein Radio","https://stream02.pcradio.ru/Rammstein-med"},
        {"Fallout","https://fallout.fm:8444/falloutfm1.ogg"},
        {"GachiBass","https://radio.gachibass.us.to/fisting"},
        {"GachiBass Russian","http://gachi-radio.labile.cc/fisting"},
        {"RETROFM","http://retroserver.streamr.ru:8043/retro256.mp3"},
        {"NASHERADIO","http://nashe.streamr.ru/nashe-128.mp3"},
        {"PANKI HOY","http://nashe1.hostingradio.ru/nashepunks.mp3"},
        {"SHANSON BEZ CENZURY","http://chanson.hostingradio.ru:8041/chanson-uncensored128.mp3"},
        {"DOROGNOE","http://dorognoe.hostingradio.ru:8000/radio"},
        {"RADIO DACHA","https://listen9.vdfm.ru:8000/dacha"}
    };
    object player,controls,settings,errors;
    readonly Stopwatch waiting=new Stopwatch();
    public int Volume=50, Current=-1;
    public bool Paused;
    public string Status="Выберите станцию и нажмите «Играть»";
    static object Get(object obj,string name) {
        return obj.GetType().InvokeMember(name,BindingFlags.GetProperty,null,obj,null);
    }
    static void Set(object obj,string name,object value) {
        obj.GetType().InvokeMember(name,BindingFlags.SetProperty,null,obj,new[]{value});
    }
    static void Call(object obj,string name) {
        obj.GetType().InvokeMember(name,BindingFlags.InvokeMethod,null,obj,null);
    }
    public void Play(int index) {
        try {
            if(player==null) {
                player=Activator.CreateInstance(Type.GetTypeFromProgID("WMPlayer.OCX",true));
                controls=Get(player,"controls"); settings=Get(player,"settings"); errors=Get(player,"error");
                Set(settings,"autoStart",false); Set(settings,"enableErrorDialogs",false); Set(settings,"volume",Volume);
            }
            if(index!=Current || !Paused) {
                Call(errors,"clearErrorQueue"); Set(player,"URL",Stations[index,1]);
            }
            Call(controls,"play"); Current=index; Paused=false;
            Status="Подключение…"; waiting.Restart();
        } catch(Exception) { Fail("Проверьте Windows Media Player и поток"); }
    }
    public void Pause() {
        if(Current<0) return;
        if(Paused) { Play(Current); return; }
        try { Call(controls,"pause"); Paused=true; Status="Пауза"; }
        catch(Exception) { Fail("Пауза недоступна для этого потока"); }
    }
    public void Adjust(int delta) {
        Volume=Math.Max(0,Math.Min(100,Volume+delta));
        try { if(settings!=null) Set(settings,"volume",Volume); }
        catch(Exception) { Fail("Ошибка громкости WMP"); }
    }
    public void Poll() {
        if(Current<0) return;
        try {
            int state=Convert.ToInt32(Get(player,"playState"));
            if(Convert.ToInt32(Get(errors,"errorCount"))>0) { Fail("Ошибка потока: сеть или кодек WMP"); return; }
            if(Paused) {
                if(state!=2) { Call(controls,"stop"); Current=-1; Paused=false; Status="Пауза недоступна • поток остановлен"; }
            } else if(state==3) { Status="В эфире"; waiting.Restart(); }
            else if(waiting.ElapsedMilliseconds>20000) Fail("Нет сигнала • проверьте сеть и кодек");
            else Status="Буферизация…";
        } catch(Exception) { Fail("Ошибка Windows Media Player"); }
    }
    void Fail(string message) { Dispose(); Status=message; }
    public void Dispose() {
        if(player!=null) try { Call(player,"close"); } catch(Exception) {}
        foreach(object part in new[]{errors,settings,controls,player})
            if(part!=null) try { Marshal.FinalReleaseComObject(part); } catch(Exception) {}
        errors=settings=controls=player=null; Current=-1; Paused=false;
    }
}
