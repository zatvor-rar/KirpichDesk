using System;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;

partial class MainWindow {
    int bits,skin,offset;
    bool dragging;
    static readonly string[] skins={"Глина","Мята","Слива","Мёд"};
    void Drag(int x) { radio.Adjust((x-544)*100/225-radio.Volume); Invalidate(); }
    protected override void OnMouseUp(MouseEventArgs e) {
        if(dragging) { dragging=false; Capture=false; Store(); }
        base.OnMouseUp(e);
    }
    protected override void OnMouseCaptureChanged(EventArgs e) {
        if(!Capture && dragging) { dragging=false; Store(); }
        base.OnMouseCaptureChanged(e);
    }
    string Pref { get { return Path.ChangeExtension(file,"style"); } }
    void ReadPrefs() {
        if(!File.Exists(Pref)) return;
        try {
            using(var f=new BinaryReader(File.OpenRead(Pref))) {
                int s=f.ReadByte(), mask=f.ReadByte(), v=f.ReadByte(), count=f.ReadInt32();
                if(s>=skins.Length || count<10 || count>1000 || v>100) throw new InvalidDataException();
                var q=new Radio(); q.Names.Clear(); q.Links.Clear();
                for(int i=0;i<count;i++) {
                    string name=f.ReadString(), url=f.ReadString();
                    if(!Radio.Valid(url)) throw new InvalidDataException();
                    q.Names.Add(name); q.Links.Add(url);
                }
                radio.Names.Clear(); radio.Links.Clear(); radio.Names.AddRange(q.Names); radio.Links.AddRange(q.Links);
                skin=s; bits=mask; radio.Volume=v;
            }
        } catch(Exception) { radio.Status="Настройки не прочитаны • стандартный список"; }
    }
    void Store() {
        try {
            Directory.CreateDirectory(Path.GetDirectoryName(Pref));
            using(var f=new BinaryWriter(File.Create(Pref+".tmp"))) {
                f.Write((byte)skin); f.Write((byte)bits); f.Write((byte)radio.Volume); f.Write(radio.Names.Count);
                for(int i=0;i<radio.Names.Count;i++) { f.Write(radio.Names[i]); f.Write(radio.Links[i]); }
            }
            if(File.Exists(Pref)) File.Replace(Pref+".tmp",Pref,null); else File.Move(Pref+".tmp",Pref);
        } catch(Exception) { MessageBox.Show(this,"Не удалось записать настройки и станции."); }
    }
    void EditStation(bool add) {
        if(add && radio.Names.Count>=1000) { MessageBox.Show(this,"Лимит: 1000 станций"); return; }
        using(var f=new Form { Text=add ? "Добавить станцию" : "Редактор станции", ClientSize=new Size(460,205),
            StartPosition=FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false }) {
            var name=new TextBox { Left=20,Top=34,Width=420,MaxLength=64,Text=add ? "" : radio.Names[station] };
            var url=new TextBox { Left=20,Top=99,Width=420,MaxLength=2048,Text=add ? "" : radio.Links[station] };
            var ok=new Button { Left=308,Top=149,Width=132,Height=34,Text="Сохранить" };
            f.Controls.AddRange(new Control[]{new Label{Text="Название",Left=20,Top=12},name,
                new Label{Text="Прямая ссылка на аудиопоток HTTP(S)",Left=20,Top=77,Width=420},url,ok});
            f.AcceptButton=ok;
            ok.Click+=delegate {
                if(name.Text.Trim()=="" || !Radio.Valid(url.Text.Trim())) { MessageBox.Show(f,"Укажите название и прямой адрес http:// или https:// без пробелов и логина."); return; }
                f.DialogResult=DialogResult.OK;
            };
            if(f.ShowDialog(this)!=DialogResult.OK) return;
            if(add) { station=radio.Names.Count; offset=station/10*10; radio.Names.Add(""); radio.Links.Add(""); }
            if(station==radio.Current) radio.Stop("Адрес обновлён. Нажмите «Играть»");
            radio.Names[station]=name.Text.Trim(); radio.Links[station]=url.Text.Trim(); Store();
        }
    }
    MemoryStream data;
    Image clip;
    int[] delays;
    long started;
    void DropClip() { if(clip!=null) { clip.Dispose(); data.Dispose(); clip=null; } }
    void ChooseClip() {
        using(var d=new OpenFileDialog{ Filter="Анимированная GIF|*.gif",RestoreDirectory=true }) {
            if(d.ShowDialog(this)!=DialogResult.OK) return;
            try { LoadClip(d.FileName); }
            catch(Exception) { MessageBox.Show(this,"Нужна анимированная GIF до 16 МБ, не более 1600 × 1200 и 80 млн пикселей суммарно."); }
        }
    }
    void LoadClip(string path) {
        if(new FileInfo(path).Length>16777216) throw new InvalidDataException();
        var stream=new MemoryStream(File.ReadAllBytes(path)); Image img=null;
        try {
            img=Image.FromStream(stream);
            int n=img.GetFrameCount(FrameDimension.Time);
            if(img.RawFormat.Guid!=ImageFormat.Gif.Guid || n<2 || img.Width>1600 || img.Height>1200 || (long)n*img.Width*img.Height>80000000) throw new InvalidDataException();
            byte[] ticks=null;
            try { ticks=img.GetPropertyItem(0x5100).Value; } catch(ArgumentException) {}
            int[] ends=new int[n]; int sum=0;
            for(int i=0;i<n;i++) {
                int delay=ticks!=null && ticks.Length>=4*i+4 ? BitConverter.ToInt32(ticks,4*i)*10 : 100;
                ends[i]=sum+=Math.Max(40,Math.Min(60000,delay));
            }
            DropClip(); data=stream; clip=img; delays=ends; started=clock.ElapsedMilliseconds;
        } catch { if(img!=null) img.Dispose(); stream.Dispose(); throw; }
    }

    static void P(Graphics g,int c,int x,int y,int w,int h) {
        using(var brush=new SolidBrush(Rgb(c))) g.FillRectangle(brush,x,y,w,h);
    }
    void Dress(Graphics g,int x,int y,int size,bool blink) {
        var saved=g.Save(); g.TranslateTransform(x,y); g.ScaleTransform(size/256f,size/256f);
        g.InterpolationMode=InterpolationMode.NearestNeighbor; g.PixelOffsetMode=PixelOffsetMode.Half;
        using(var attr=new ImageAttributes()) {
            var m=new ColorMatrix();
            if(skin==1) { m.Matrix00=.45f; m.Matrix11=1.6f; m.Matrix22=2.3f; }
            if(skin==2) { m.Matrix00=.76f; m.Matrix22=3.2f; }
            if(skin==3) { m.Matrix11=1.58f; m.Matrix22=.65f; }
            attr.SetColorMatrix(m); g.DrawImage(blink ? squint : sprite,new Rectangle(0,0,256,256),0,0,256,256,GraphicsUnit.Pixel,attr);
        }
        if((bits&1)!=0) {
            P(g,0x97263e,104,10,120,56); P(g,0xef394e,120,2,88,56); P(g,0xef394e,192,14,48,20);
            P(g,0xfffcde,232,26,24,24); P(g,0xfffcde,96,50,136,18);
        }
        if((bits&2)!=0) {
            P(g,0x191629,8,122,200,12);
            foreach(int k in new[]{26,106}) { P(g,0x191629,k,126,64,32); P(g,0x191629,k+8,158,48,8);
                for(int i=0;i<3;i++) P(g,0xffffff,k+8+i*8,130+i*8,8,8); }
        }
        if((bits&4)!=0) {
            P(g,0x224438,-32,182,76,42); P(g,0x70de76,-26,174,64,44);P(g,0xb6f572,-14,166,40,12);
            P(g,0x70de76,2,152,8,18); P(g,0x9ceb54,10,146,18,12);P(g,0x9ceb54,-14,140,16,14);
            foreach(int i in new[]{-14,16}) { P(g,0x15243a,i,186,8,12); P(g,0xffad81,i-4,200,12,6); }
            P(g,0x285235,0,198,8,4);
        }
        if((bits&8)!=0) for(int i=0;i<29;i++) {
            int v=70+(int)(22*Math.Abs(Math.Sin(i*Math.PI/14)));
            P(g,0x301c32,12+i*8,v,8,6);
            if(i%4==0) P(g,new[]{0xffc247,0xff525f,0x83ffcc,0xa9cbff}[i/4%4],10+i*8,v+5,12,14);
        }
        g.Restore(saved);
    }
    void Lounge(Graphics g,long ms) {
        P(g,0x281b30,32,132,856,324);
        for(int x=36;x<880;x+=32) P(g,0x553043,x,136,28,246);
        for(int i=0;i<5;i++) P(g,0x8c4950,36,380+i*15,848,12);
        P(g,0x49253c,226,392,444,48); P(g,0xb84d51,240,398,416,36);P(g,0xffaa62,248,405,400,4);
        for(int i=0;i<24;i++) P(g,0xffb978,258+16*i,420,8,6);
        // Masonry and glowing hearth
        for(int i=0;i<9;i++) for(int j=0;j<4;j++) P(g,(i+j)%2==0?0xab5450:0x93424a,64+j*58,146+i*28,54,24);
        P(g,0x442034,96,264,164,128);P(g,0x21172a,108,276,140,108);
        P(g,0x562838,48,230,260,26);P(g,0xffad68,48,222,260,10);
        P(g,0x743c42,48,376,260,24);P(g,0xf18952,48,376,260,8);
        for(int i=0;i<7;i++) {
            int h=34+(int)(21*Math.Sin(ms/146.0+i*4))+((i%2)*30);
            P(g,0xff5734,120+i*16,366-h,16,h);P(g,0xffce52,120+i*16,366-h/2,16,h/2);
            P(g,0xffdd76,122+i*16,350-(int)((ms/18+i*19)%72),4,5);
        }
        Glow(g,Color.FromArgb(106,255,140,37),176,340,176);
        foreach(int x in new[]{80,104,256}) { P(g,0xffde9d,x,192,12,30); P(g,0xff9a32,x+4,178,5,11); }
        // Velvet chair
        P(g,0x281329,344,212,208,190);P(g,0x84334d,352,202,192,182);P(g,0xc3535c,366,210,164,140);
        P(g,0xe37565,342,350,210,32); Dress(g,360,198,176,false);
        foreach(int x in new[]{322,528}) { P(g,0x411e34,x+8,378,26,32); P(g,0x953653,x,316,44,74);P(g,0xff8a70,x,316,44,14); }
        // CRT and sideboard
        P(g,0x3e2235,610,324,240,80);P(g,0xb26750,596,324,268,16);
        for(int i=0;i<2;i++) { P(g,0x80404a,620+i*112,346,104,42); P(g,0xe7a164,660+i*112,354,24,6); }
        P(g,0xba7559,596,156,268,168); P(g,0x271e34,604,164,252,152); P(g,0x38304a,612,172,212,136);
        for(int i=0;i<2;i++) P(g,0xe8a567,834,186+i*30,14,18);
        for(int i=0;i<7;i++) P(g,0x795260,832,254+i*7,18,3);
        if(clip==null) LabelAt(g,"Выберите GIF",612,240,212,18,Gold,true,StringAlignment.Center);
        else try {
            int t=(int)((ms-started)%delays[delays.Length-1]), k=0;
            while(k<delays.Length-1 && t>=delays[k]) k++;
            clip.SelectActiveFrame(FrameDimension.Time,k);
            double ratio=Math.Min(212.0/clip.Width,136.0/clip.Height);
            int w=Math.Max(1,(int)(clip.Width*ratio)), h=Math.Max(1,(int)(clip.Height*ratio));
            g.DrawImage(clip,718-w/2,240-h/2,w,h);
        } catch(Exception) { DropClip(); }
        ButtonAt(g,34,"Скин: "+skins[skin]);
        string[] labels={"Шапка","Очки","Питомец","Гирлянда"};
        for(int i=0;i<4;i++) ButtonAt(g,35+i,labels[i],(bits&(1<<i))!=0);
        ButtonAt(g,39,"Выбрать GIF…");
    }
}
