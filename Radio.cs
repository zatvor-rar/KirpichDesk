using System;
using System.Diagnostics;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Runtime.InteropServices;

sealed class Radio : IDisposable {
    public static readonly string[,] Stations={
        {"Rammstein Radio","https://stream02.pcradio.ru/Rammstein-med"},
        {"Fallout","https://fallout.fm:8444/falloutfm1.ogg"},
        {"GachiBass","https://radio.gachibass.us.to/fisting"},
        {"GachiBass Russian","http://gachi-radio.labile.cc/fisting"},
        {"RETROFM","http://retroserver.streamr.ru:8043/retro256.mp3"},
        {"NASHERADIO","http://nashe.streamr.ru/nashe-128.mp3"},
        {"PANKI HOY","https://nashe1.hostingradio.ru/nashepunks.mp3"},
        {"Шансон без цензуры","https://radioshanson.ru/"},
        {"DOROGNOE","http://dorognoe.hostingradio.ru:8000/radio"},
        {"RADIO DACHA","https://listen9.vdfm.ru:8000/dacha"}
    };

    public readonly List<string> Names=new List<string>(), Links=new List<string>();
    public Radio() {
        for(int i=0;i<Stations.GetLength(0);i++) { Names.Add(Stations[i,0]); Links.Add(Stations[i,1]); }
    }
    public static bool Valid(string s) {
        Uri u;
        return Uri.TryCreate(s,UriKind.Absolute,out u) && (u.Scheme=="http" || u.Scheme=="https") &&
            u.Host.Length>0 && u.UserInfo.Length==0 && s.IndexOfAny(new[]{'\r','\n','\t',' '})<0;
    }
    IntPtr engine, player, module;
    [DllImport("kernel32.dll")] static extern bool FreeLibrary(IntPtr h);
    readonly Stopwatch waiting=new Stopwatch();
    public int Volume=50, Current=-1;
    public bool Paused;
    public string Status="Выберите станцию и нажмите «Играть»";
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern IntPtr LoadLibraryEx(string file,IntPtr reserved,int flags);
    [DllImport("libvlc",CallingConvention=CallingConvention.Cdecl)]
    static extern IntPtr libvlc_new(int count,IntPtr args);
    [DllImport("libvlc",CallingConvention=CallingConvention.Cdecl)]
    static extern void libvlc_release(IntPtr engine);
    [DllImport("libvlc",CallingConvention=CallingConvention.Cdecl)]
    static extern IntPtr libvlc_media_new_location(IntPtr engine,byte[] url);
    [DllImport("libvlc",CallingConvention=CallingConvention.Cdecl)]
    static extern void libvlc_media_release(IntPtr media);
    [DllImport("libvlc",CallingConvention=CallingConvention.Cdecl)]
    static extern IntPtr libvlc_media_player_new_from_media(IntPtr media);
    [DllImport("libvlc",CallingConvention=CallingConvention.Cdecl)]
    static extern void libvlc_media_player_release(IntPtr p);
    [DllImport("libvlc",CallingConvention=CallingConvention.Cdecl)]
    static extern int libvlc_media_player_play(IntPtr p);
    [DllImport("libvlc",CallingConvention=CallingConvention.Cdecl)]
    static extern int libvlc_media_player_get_state(IntPtr p);
    [DllImport("libvlc",CallingConvention=CallingConvention.Cdecl)]
    static extern int libvlc_audio_set_volume(IntPtr p,int volume);
    [DllImport("libvlc",CallingConvention=CallingConvention.Cdecl)]
    static extern int libvlc_audio_get_track_count(IntPtr p);

    bool Init() {
        if(engine!=IntPtr.Zero) return true;
        if(Environment.OSVersion.Platform==PlatformID.Win32NT) {
            string root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"VideoLAN","VLC");
            if(module==IntPtr.Zero) module=LoadLibraryEx(Path.Combine(root,"libvlc.dll"),IntPtr.Zero,8);
            if(module==IntPtr.Zero) {
                Status="Установите VLC 3 в Program Files ("+(IntPtr.Size*8)+" бит)"; return false;
            }
        }
        engine=libvlc_new(0,IntPtr.Zero);
        if(engine==IntPtr.Zero) Status="Ошибка VLC 3. Проверьте папку plugins";
        return engine!=IntPtr.Zero;
    }
    public void Play(int index) {
        Stop("Подключение…");
        try {
            if(Links[index]=="https://radioshanson.ru/") {
                Status="Временная ссылка • эфир на radioshanson.ru";
                Process.Start(new ProcessStartInfo(Links[index]){UseShellExecute=true}); return;
            }
            if(!Init()) return;
            var media=libvlc_media_new_location(engine,Encoding.UTF8.GetBytes(Links[index]+"\0"));
            if(media==IntPtr.Zero) { Status="VLC не принял адрес"; return; }
            try { player=libvlc_media_player_new_from_media(media); }
            finally { libvlc_media_release(media); }
            if(player==IntPtr.Zero || libvlc_media_player_play(player)!=0) { Stop("VLC не запустил поток"); return; }
            Current=index; waiting.Restart(); Adjust(0);
        } catch(Exception) { Stop("Проверьте версию и разрядность VLC 3"); }
    }
    public void Pause() {
        if(Current<0) { Status="Сначала запустите станцию"; return; }
        if(Paused) { Play(Current); return; }
        int i=Current;
        Stop("Пауза • продолжение с прямого эфира"); Current=i; Paused=true;
    }
    public void Adjust(int delta) {
        Volume=Math.Max(0,Math.Min(100,Volume+delta));
        if(player!=IntPtr.Zero) libvlc_audio_set_volume(player,Volume);
    }
    public void Poll() {
        if(player==IntPtr.Zero) return;
        int state=libvlc_media_player_get_state(player);
        if(state>=5) Stop("Нет эфира. Проверьте URL и сеть");
        else if(state==3 && libvlc_audio_get_track_count(player)>0) {
            if(waiting.IsRunning) Adjust(0);
            waiting.Reset(); Status="В эфире";
        } else {
            waiting.Start(); Status="Подключение…";
            if(waiting.Elapsed.TotalSeconds>18) Stop("Нет звука. Проверьте URL и сеть");
        }
    }
    public void Stop(string message) {
        if(player!=IntPtr.Zero) libvlc_media_player_release(player);
        player=IntPtr.Zero; Current=-1; Paused=false; Status=message;
    }
    public void Dispose() {
        Stop("");
        if(engine!=IntPtr.Zero) libvlc_release(engine);
        engine=IntPtr.Zero;
        if(module!=IntPtr.Zero) { FreeLibrary(module); module=IntPtr.Zero; }
    }
}
