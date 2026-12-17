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
    static Bitmap Squint(Bitmap original) {
        var image=new Bitmap(original);
        using(var g=Graphics.FromImage(image))
        using(var skin=new SolidBrush(Rgb(0xff7947)))
        using(var ink=new SolidBrush(Rgb(0x311929))) {
            foreach(int x in new[]{6,16}) {
                g.FillRectangle(skin,x*8,128,24,32);
                g.FillRectangle(ink,x*8,144,24,8);
                g.FillRectangle(ink,(x==6 ? 5 : 19)*8,136,8,8);
            }
        }
        return image;
    }
    void Brick(Graphics g,long age) {
        using(var b=new SolidBrush(Color.FromArgb(110,16,10,22))) g.FillEllipse(b,108,338,260,26);
        int bounce=age<300 ? (int)(15*Math.Sin(age*Math.PI/300)) : 0;
        Dress(g,108,132-bounce-(hover==0 ? 5 : 0),256,age<245);
        if(age<800) LabelAt(g,"+1",352,232-(int)(age/12),72,30,Gold,true,StringAlignment.Center);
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
        ButtonAt(g,4,"Кирпич",tab==0); ButtonAt(g,5,"Сеансы",tab==1); ButtonAt(g,6,"Радио",tab==2);
        LabelAt(g,"МОСКВА   /   UTC+3",587,98,132,12,Gold,true,StringAlignment.Far);
        LabelAt(g,now.ToString("HH:mm:ss"),702,97,181,33,Cream,true,StringAlignment.Far);
        ButtonAt(g,28,"Хайп",tab==3);
        if(tab==3) Lounge(g,ms); else if(tab==0) Dashboard(g,ms); else if(tab==1) SessionPage(g); else RadioPage(g);
        Box(g,Rgb(0x15141f),0,528,920,82,8);
        Switch(g,1,"Снег",desk.Snow); Switch(g,2,"Учёт активности",desk.Enabled); Switch(g,3,"Автозапуск при входе в Windows",startup);
        if(selected>=0) using(var pen=new Pen(Cream,2)) { pen.DashStyle=DashStyle.Dot; g.DrawRectangle(pen,targets[selected]); }
        if(saveError) { Box(g,Rgb(0x922d30),290,491,340,36,10); LabelAt(g,"Не удалось сохранить данные",290,509,340,16,Cream,true,StringAlignment.Center); }
    }
    static readonly Color Panel=Rgb(0x191925);
    void ButtonAt(Graphics g,int id,string text,bool on=false) {
        var r=targets[id];
        Box(g,on ? Mint : hover==id ? Rgb(0x664556) : Rgb(0x392c40),r.X,r.Y,r.Width,r.Height,10);
        LabelAt(g,text,r.X+4,r.Y+r.Height/2,r.Width-8,16,on ? Panel : Cream,true,StringAlignment.Center);
    }
    void Dashboard(Graphics g,long ms) {
        if((bits&1)==0) LabelAt(g,"Здравствуйте, Кирпич!",22,141,426,21,Cream,true,StringAlignment.Center);
        Brick(g,ms-lastClick);
        Box(g,Panel,53,367,369,77,18);
        Dot(g,Rgb(0xe98e36),87,392,17); Dot(g,Gold,87,389,16); Dot(g,Rgb(0xf4a637),87,389,12);
        LabelAt(g,"К",69,389,36,18,Cream,true,StringAlignment.Center);
        LabelAt(g,desk.Coins.ToString("N0"),115,389,288,25,Gold,true);
        LabelAt(g,"+1 за клик     /     +"+desk.Level+" каждые 5 с",59,422,355,16,Mint,true,StringAlignment.Center);
        ButtonAt(g,8,"Вложить "+desk.Price+"   •   +1 / 5 с",false);
        ButtonAt(g,9,"");
        using(var p=new Pen(Rgb(0xff9383),2)) {
            g.DrawRectangle(p,371,475,14,16); g.DrawLine(p,368,471,388,471); g.DrawLine(p,375,468,381,468);
            g.DrawLine(p,376,478,376,488); g.DrawLine(p,380,478,380,488);
        }
        if(expanded) { Ranking(g); return; }
        Box(g,Panel,464,130,425,154,22);
        LabelAt(g,"СИСТЕМА",487,155,350,14,Gold,true);
        LabelAt(g,"Запуск Windows",487,187,170,16,Soft);
        LabelAt(g,Desk.Boot(now,uptime).ToString("dd.MM.yyyy  HH:mm:ss"),648,187,218,16,Cream,true,StringAlignment.Far);
        LabelAt(g,"Время работы",487,219,170,16,Soft);
        LabelAt(g,Desk.Duration(uptime),648,219,218,16,Cream,true,StringAlignment.Far);
        LabelAt(g,"Без сна",487,251,170,16,Mint);
        LabelAt(g,Desk.Duration(awakeTime),648,251,218,16,Mint,true,StringAlignment.Far);
        Box(g,Rgb(0x191925),464,297,425,213,22);
        LabelAt(g,"АКТИВНОСТЬ   /   ТОП-15  ›",487,327,236,14,hover==7 ? Gold : Mint,true);
        LabelAt(g,desk.Enabled ? Desk.Duration(desk.Active) : "Выкл.",720,327,146,21,Cream,true,StringAlignment.Far);
        if(!desk.Enabled) {
            LabelAt(g,"Учёт выключен",480,381,394,22,Cream,true,StringAlignment.Center);
            LabelAt(g,"Включите учёт активности внизу, чтобы",480,420,394,16,Soft,false,StringAlignment.Center);
            LabelAt(g,"увидеть время за ПК и топ-3 приложений.",480,445,394,16,Soft,false,StringAlignment.Center);
        } else {
            LabelAt(g,"Топ-3 за сегодня  •  нажмите для подробностей",487,361,388,15,Soft);
            int y=392;
            foreach(var pair in desk.Top) {
                LabelAt(g,pair.Key,487,y,248,16,Cream,true);
                LabelAt(g,Desk.Duration(pair.Value),737,y,129,16,Soft,false,StringAlignment.Far);
                Box(g,Mint,490,y+16,Math.Max(4,(int)(370.0*pair.Value/desk.Active)),4,2); y+=39;
            }
            if(y==392) LabelAt(g,"Пока нет данных",488,425,365,16,Soft);
        }
    }
    void Ranking(Graphics g) {
        Box(g,Panel,464,124,425,386,20);
        LabelAt(g,"ТОП-15  /  СЕГОДНЯ",485,148,220,15,Mint,true);
        LabelAt(g,"Свернуть  ×",702,148,165,15,Gold,true,StringAlignment.Far);
        int i=0;
        foreach(var pair in desk.Ranked) {
            int y=176+i*22;
            LabelAt(g,(++i).ToString("00"),485,y,32,14,Soft);
            LabelAt(g,pair.Key,521,y,225,15,Cream,true);
            LabelAt(g,Desk.Duration(pair.Value),747,y,118,15,Mint,false,StringAlignment.Far);
        }
        if(i==0) LabelAt(g,desk.Enabled ? "Пока нет данных" : "Учёт выключен",485,290,365,18,Soft,false,StringAlignment.Center);
    }
    static string Stamp(DateTime utc) { return Desk.Moscow(utc).ToString("dd.MM.yyyy  HH:mm:ss"); }
    void SessionPage(Graphics g) {
        Box(g,Panel,31,130,858,380,20);
        ButtonAt(g,10,"Работа Windows",!showAwake); ButtonAt(g,11,"Без сна",showAwake);
        LabelAt(g,(showAwake ? "Без сна   " : "С запуска   ")+Desk.Duration(showAwake ? awakeTime : uptime),487,166,370,19,Mint,true,StringAlignment.Far);
        LabelAt(g,showAwake ? "ПРОБУЖДЕНИЕ  /  МСК" : "ЗАПУСК  /  МСК",64,209,230,14,Gold,true);
        LabelAt(g,showAwake ? "СОН  /  МСК" : "ВЫКЛЮЧЕНИЕ  /  МСК",345,209,230,14,Gold,true);
        LabelAt(g,"ДЛИТЕЛЬНОСТЬ",642,209,212,14,Gold,true,StringAlignment.Far);
        var list=Sessions;
        page=Math.Min(page,Math.Max(0,(list.Count-1)/Rows));
        for(int i=0;i<Rows;i++) {
            int index=list.Count-1-page*Rows-i; if(index<0) break;
            var row=list[index]; int y=246+i*37;
            Box(g,Rgb(row.Open ? 0x20363b : i%2==0 ? 0x302637 : 0x242131),50,y-16,820,33,8);
            Dot(g,row.Open ? Mint : row.Interrupted ? Gold : Soft,66,y,4);
            var color=row.Open ? Mint : Cream;
            LabelAt(g,Stamp(row.Start),82,y,264,16,color);
            LabelAt(g,row.Open ? "Сейчас" : row.Interrupted ? "Завершение неизвестно" : Stamp(row.End.Value),345,y,274,16,color);
            long elapsed=Math.Max(0,(long)((row.End??DateTime.UtcNow)-row.Start).TotalMilliseconds);
            LabelAt(g,row.Interrupted ? "—" : Desk.Duration(row.Open && showAwake ? awakeTime : elapsed),614,y,240,16,color,true,StringAlignment.Far);
        }
        if(list.Count==0) LabelAt(g,"Здесь появятся сеансы Windows",80,326,760,19,Soft,true,StringAlignment.Center);
        LabelAt(g,(logOk ? "Журнал Windows" : "Оценка • журнал недоступен")+"    /    Стр. "+(page+1)+" из "+Math.Max(1,(list.Count+Rows-1)/Rows),61,478,530,15,Soft);
        ButtonAt(g,12,"‹ Новее"); ButtonAt(g,13,"Старее ›");
    }
    void RadioPage(Graphics g) {
        Box(g,Panel,31,130,405,380,20); Box(g,Panel,450,130,439,380,20);
        for(int i=0;i<10 && i+offset<radio.Names.Count;i++) ButtonAt(g,14+i,radio.Names[offset+i],station==offset+i);
        ButtonAt(g,32,"‹"); ButtonAt(g,33,"›");
        LabelAt(g,(offset/10+1)+" / "+((radio.Names.Count+9)/10),140,477,190,16,Soft,true,StringAlignment.Center);
        LabelAt(g,"РАДИО    /    VLC 3",472,167,395,15,Gold,true);
        LabelAt(g,radio.Names[station],472,207,395,23,Cream,true);
        LabelAt(g,radio.Status,472,249,395,14,Mint,true);
        if(radio.Current>=0) LabelAt(g,"Поток: "+radio.Names[radio.Current],472,277,396,15,Soft);
        ButtonAt(g,24,radio.Links[station]=="https://radioshanson.ru/" ? "На сайт ↗" : "Играть",true); ButtonAt(g,25,radio.Paused ? "Продолжить" : "Пауза");
        ButtonAt(g,26,"−"); ButtonAt(g,27,"+");
        LabelAt(g,"Громкость   "+radio.Volume+" %",522,407,269,16,Cream,true,StringAlignment.Center);
        Box(g,Rgb(0x43354a),544,427,225,6,3);
        if(radio.Volume>2) Box(g,Mint,544,427,225*radio.Volume/100,6,3);
        Dot(g,Cream,544+225*radio.Volume/100,430,10);
        ButtonAt(g,30,"+ Добавить"); ButtonAt(g,31,"Изменить");
    }
}