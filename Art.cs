using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

partial class MainWindow {
    readonly Bitmap wall;
    static readonly Color Cream=Rgb(0xfff4de), Gold=Rgb(0xffce70), Soft=Rgb(0xc9bdc7), Mint=Rgb(0x75e3c4);
    static Color Rgb(int n) { return Color.FromArgb(255,n>>16,(n>>8)&255,n&255); }
    static void Box(Graphics g,Color color,int x,int y,int w,int h,int radius) {
        int d=radius*2;
        using(var path=new GraphicsPath()) using(var b=new SolidBrush(color)) {
            path.AddArc(x,y,d,d,180,90); path.AddArc(x+w-d,y,d,d,270,90);
            path.AddArc(x+w-d,y+h-d,d,d,0,90); path.AddArc(x,y+h-d,d,d,90,90);
            path.CloseFigure(); g.FillPath(b,path);
        }
    }
    static void Dot(Graphics g,Color color,float x,float y,float r) {
        using(var b=new SolidBrush(color)) g.FillEllipse(b,x-r,y-r,2*r,2*r);
    }
    static void Glow(Graphics g,Color color,int x,int y,int r) {
        using(var p=new GraphicsPath()) {
            p.AddEllipse(x-r,y-r,r*2,r*2);
            using(var b=new PathGradientBrush(p)) {
                b.CenterColor=color; b.SurroundColors=new[]{Color.FromArgb(0,color)}; g.FillPath(b,p);
            }
        }
    }
    static void LabelAt(Graphics g,string text,int x,int y,int width,int size,Color color,bool bold=false,StringAlignment align=StringAlignment.Near) {
        using(var f=new Font("Segoe UI",size,bold ? FontStyle.Bold : FontStyle.Regular,GraphicsUnit.Pixel))
        using(var b=new SolidBrush(color)) using(var fmt=new StringFormat()) {
            fmt.Alignment=align; fmt.LineAlignment=StringAlignment.Center;
            fmt.FormatFlags=StringFormatFlags.NoWrap; fmt.Trimming=StringTrimming.EllipsisCharacter;
            g.DrawString(text,f,b,new RectangleF(x,y-size,width,size*2),fmt);
        }
    }
    static Bitmap Wall() {
        var image=new Bitmap(920,600);
        using(var g=Graphics.FromImage(image)) {
            g.SmoothingMode=SmoothingMode.AntiAlias; g.Clear(Rgb(0x261922));
            var rng=new Random(24);
            int[] bricks={0x60303a,0x542935,0x67343c,0x592c39,0x472632};
            for(int row=0; row<14; row++) for(int x=-65*(row%2); x<920; x+=130) {
                int y=row*46-9;
                Box(g,Rgb(0x81464a),x,y,126,42,5);
                Box(g,Rgb(bricks[rng.Next(bricks.Length)]),x,y+2,126,40,5);
                for(int j=0;j<20;j++) Dot(g,Color.FromArgb(24,Color.Black),x+rng.Next(126),y+rng.Next(42),rng.Next(1,3));
            }
            using(var b=new LinearGradientBrush(new Point(0,0),new Point(0,600),Color.FromArgb(50,14,13,31),Color.FromArgb(200,14,13,31))) g.FillRectangle(b,0,0,920,600);
            Glow(g,Color.FromArgb(100,255,124,44),230,292,245);
            Color[] lights={Gold,Mint,Rgb(0xff5366),Rgb(0x81baff),Rgb(0xffab45)};
            using(var pen=new Pen(Rgb(0x171421),4)) {
                int last=0;
                for(int x=0;x<920;x++) {
                    int y=(int)(6+34*Math.Abs(Math.Sin(Math.PI*x/307)));
                    g.DrawLine(pen,x-1,last,x,y); last=y;
                    if(x%48!=24) continue;
                    Color c=lights[x/48%5];
                    Glow(g,c,x,y+14,38); Box(g,Rgb(0x272030),x-5,y,10,10,3);
                    Box(g,c,x-7,y+8,14,20,7); Dot(g,Cream,x-2,y+15,3);
                }
            }
        }
        return image;
    }
    static void Poly(Graphics g,int color,params Point[] pts) {
        using(var b=new SolidBrush(Rgb(color))) g.FillPolygon(b,pts);
    }
    void Brick(Graphics g,long age) {
        using(var b=new SolidBrush(Color.FromArgb(110,16,10,22))) g.FillEllipse(b,108,345,260,32);
        var state=g.Save();
        int bounce=age<300 ? (int)(15*Math.Sin(age*Math.PI/300)) : 0;
        g.TranslateTransform(109,207-bounce-(hover==0 ? 5 : 0));
        Poly(g,0x4a1b22,new Point(0,48),new Point(66,0),new Point(261,0),new Point(261,111),new Point(195,160),new Point(0,160));
        Poly(g,0xffac65,new Point(4,49),new Point(68,4),new Point(256,4),new Point(192,49));
        Poly(g,0xb03d30,new Point(193,51),new Point(257,6),new Point(257,108),new Point(193,155));
        for(int i=0;i<3;i++) {
            int x=52+i*56;
            using(var b=new SolidBrush(Rgb(0xffd593))) g.FillEllipse(b,x,17,42,21);
            using(var b=new SolidBrush(Rgb(0x92352a))) g.FillEllipse(b,x,15,42,20);
            using(var b=new SolidBrush(Rgb(0xd25632))) g.FillEllipse(b,x+6,24,30,11);
        }
        Box(g,Rgb(0xdb5034),4,49,188,107,6); Box(g,Rgb(0xff7748),4,49,188,99,6);
        Box(g,Rgb(0xffc683),8,49,180,5,2);
        for(int i=0;i<2;i++) {
            int x=58+i*80;
            Dot(g,Rgb(0x411f2a),x,94,10); Dot(g,Cream,x-3,91,3); Dot(g,Rgb(0xff5146),x+i*30-15,111,8);
            Box(g,Rgb(0xed5935),15+i*140,68+i*65,21,5,2);
        }
        using(var p=new Pen(Rgb(0x411f2a),5)) { p.StartCap=p.EndCap=LineCap.Round; g.DrawArc(p,82,94,32,26,15,150); }
        g.Restore(state);
        if(age<800) LabelAt(g,"+1",327,237-(int)(age/12),80,30,Gold,true,StringAlignment.Center);
    }
    void Switch(Graphics g,int i,string text,bool on) {
        Rectangle r=targets[i]; int x=r.X+10;
        if(hover==i) Box(g,Color.FromArgb(22,Color.White),r.X,r.Y,r.Width,r.Height,12);
        Box(g,on ? Mint : Rgb(0x605766),x,552,44,24,12);
        Dot(g,on ? Rgb(0x1c342f) : Cream,x+(on ? 32 : 12),564,9);
        LabelAt(g,text,x+54,564,r.Width-64,16,Cream,true);
    }
    protected override void OnPaint(PaintEventArgs e) {
        Graphics g=e.Graphics; g.SmoothingMode=SmoothingMode.AntiAlias;
        g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        g.DrawImageUnscaled(wall,0,0);
        long ms=clock.ElapsedMilliseconds;
        if(desk.Snow) for(int i=0;i<92;i++) {
            float x=(float)((i*197)%920+14*Math.Sin(ms/1600.0+i));
            float y=(float)((i*71+ms*(0.014+i%6*0.006))%600);
            Dot(g,Color.FromArgb(100+i%4*35,Color.White),x,y,1+i%3);
        }
        LabelAt(g,"Здравствуйте,",22,117,426,29,Cream,false,StringAlignment.Center);
        LabelAt(g,"Кирпич",22,161,426,49,Gold,true,StringAlignment.Center);
        Brick(g,ms-lastClick);
        Box(g,Rgb(0x281e2a),117,393,236,60,30);
        Dot(g,Rgb(0xe98e36),152,424,19); Dot(g,Gold,152,421,17); Dot(g,Rgb(0xf4a637),152,421,13);
        LabelAt(g,"К",134,421,36,19,Cream,true,StringAlignment.Center);
        LabelAt(g,desk.Coins.ToString("N0"),179,421,158,26,Gold,true,StringAlignment.Center);
        LabelAt(g,"Нажмите на кирпич  •  +1 монета",10,478,450,16,Cream,false,StringAlignment.Center);
        Box(g,Rgb(0x191925),464,90,425,191,22);
        LabelAt(g,"МОСКВА   /   UTC+3",487,117,350,14,Gold,true);
        LabelAt(g,now.ToString("HH:mm:ss"),483,159,380,46,Cream,true);
        g.DrawLine(Pens.DimGray,490,197,862,197);
        LabelAt(g,"Запуск Windows",487,221,170,16,Soft);
        LabelAt(g,Desk.Boot(now,uptime).ToString("dd.MM.yyyy  HH:mm:ss"),648,221,218,16,Cream,true,StringAlignment.Far);
        LabelAt(g,"Время работы",487,252,170,16,Soft);
        LabelAt(g,Desk.Duration(uptime),648,252,218,16,Cream,true,StringAlignment.Far);
        Box(g,Rgb(0x191925),464,297,425,213,22);
        LabelAt(g,"АКТИВНОСТЬ СЕГОДНЯ",487,327,236,14,Mint,true);
        LabelAt(g,desk.Enabled ? Desk.Duration(desk.Active) : "Выкл.",720,327,146,21,Cream,true,StringAlignment.Far);
        if(!desk.Enabled) {
            LabelAt(g,"Учёт выключен",480,381,394,22,Cream,true,StringAlignment.Center);
            LabelAt(g,"Включите учёт активности внизу, чтобы",480,420,394,16,Soft,false,StringAlignment.Center);
            LabelAt(g,"увидеть время за ПК и топ-3 приложений.",480,445,394,16,Soft,false,StringAlignment.Center);
        } else {
            LabelAt(g,"Топ-3 процессов  •  по московскому времени",487,361,388,15,Soft);
            int y=392;
            foreach(var pair in desk.Top) {
                LabelAt(g,pair.Key,487,y,248,16,Cream,true);
                LabelAt(g,Desk.Duration(pair.Value),737,y,129,16,Soft,false,StringAlignment.Far);
                Box(g,Mint,490,y+16,Math.Max(4,(int)(370.0*pair.Value/desk.Active)),4,2); y+=39;
            }
            if(y==392) LabelAt(g,"Пока нет данных",488,425,365,16,Soft);
        }
        Box(g,Rgb(0x15141f),0,528,920,82,8);
        Switch(g,1,"Снег",desk.Snow); Switch(g,2,"Учёт активности",desk.Enabled); Switch(g,3,"Автозапуск при входе в Windows",startup);
        if(selected>=0) ControlPaint.DrawFocusRectangle(g,targets[selected],Cream,Color.Black);
        if(saveError) { Box(g,Rgb(0x922d30),290,491,340,36,10); LabelAt(g,"Не удалось сохранить данные",290,509,340,16,Cream,true,StringAlignment.Center); }
    }
}
