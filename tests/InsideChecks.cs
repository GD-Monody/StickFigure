using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace LittleCoal
{
    static class InsideChecks
    {
        static readonly Point far=new Point(4000,2000);
        static readonly Rectangle area=new Rectangle(0,0,1200,800);
        static WindowFrame Frame(int id,int x,int y,int w,int h)
        {
            var f=new WindowFrame(new IntPtr(id),new Rectangle(x,y,w,h),true);
            f.Client=Rectangle.FromLTRB(x+2,y+28,x+w-2,y+h-2);
            return f;
        }
        static void Check(bool ok,string name)
        {
            if(!ok) throw new Exception(name);
            Console.WriteLine("OK  "+name);
        }
        static void Map(Pet p,params WindowFrame[] frames)
        {
            p.SetLedges(WindowMap.Visible(frames,p.Area,p.Scale),frames);
        }
        static void Advance(Pet p,int ticks,params WindowFrame[] frames)
        {
            for(int i=0;i<ticks;i++)
            {
                if(i%5==0) Map(p,frames);
                p.Step(.01,far);
                if(double.IsNaN(p.Y)||p.Y>p.Area.Bottom+.01 || p.X<p.Left || p.X>p.Right)
                    throw new Exception("inside bounds");
            }
        }
        static Pet Hold(Rectangle screen,int member,int x,int y)
        {
            var pet=new Pet(screen,1,341+member,member);
            pet.Explore=false;
            pet.Grab();
            pet.X=x; pet.Y=y;
            return pet;
        }
        public static void Run()
        {
            var a=Frame(11,180,185,590,435);
            var b=Frame(12,410,235,470,465);
            var max=new WindowFrame(new IntPtr(13),area,false);
            var p=Hold(area,2,500,400);
            Map(p,b,a);
            Check(!p.ReleaseInside(new Point(500,241)),"title bar blocks drop through to another app");
            Check(p.ReleaseInside(new Point(500,355)) && p.StandingOn==b.Id,"drop enters foremost client");
            Advance(p,110,b,a);
            Check(p.InWindow && p.Y==694 && p.Action==Act.Walk,"land and walk inside client");
            Check(p.WindowLayer && p.NeedsBackLayer,"inside a window belongs behind the sofa");
            p.Stay=true;
            p.Command(Act.Idle);
            var moved=Frame(12,340,170,470,465);
            double x=p.X;
            Map(p,moved);
            Check(p.X==x-70 && p.Y==629,"interior stays attached during move");
            p.Command(Act.Flip);
            Advance(p,57,moved);
            Check(p.Air && p.InWindow && p.Y<560,"local flip stays attached");
            var small=Frame(12,220,190,245,224);
            Advance(p,150,small);
            Check(p.InWindow && p.Y==408 && p.X>=260 && p.X<=425,"resize mid-flip and land inside");
            using(var bitmap=new Bitmap(300,260))
            using(var g=Graphics.FromImage(bitmap))
            {
                var cover=Frame(14,300,280,205,202);
                Map(p,cover,small);
                p.ClipToWindow(g,new Point(200,180));
                g.Clear(Color.Transparent);
                g.FillRectangle(Brushes.Red,0,0,300,260);
                Check(bitmap.GetPixel(55,120).A==255 && bitmap.GetPixel(145,130).A==0 &&
                    bitmap.GetPixel(42,22).A==0 && bitmap.GetPixel(66,245).A==0,"clip to visible client pixels");
            }
            Advance(p,150);
            Check(!p.InWindow && !p.OnShelf && p.Y==800,"host removed returns to taskbar");
            Check(!p.WindowLayer && !p.NeedsBackLayer,"pet back on the taskbar returns to the front layer");
            Map(p,max);
            Check(!p.CanVisit && p.EnterWindow(),"maximized client without ledges");
            Advance(p,520,max);
            Check(p.InWindow && p.Y==796,"maximized landing");
            p.BackToFloor();
            Advance(p,75,max);
            Check(!p.InWindow && p.Y==800,"exit maximized client");
            p=Hold(area,1,355,123);
            p.Release(0,0);
            Advance(p,90,a);
            Check(p.OnShelf && p.EnterWindow(),"enter from matching title bar");
            Advance(p,48,a);
            Check(p.Action==Act.Flip,"vault over sill");
            Advance(p,155,a);
            Check(p.InWindow && !p.OnShelf && p.StandingOn==a.Id,"finish vault in original window");
            Map(p,b,a);
            Check(p.EnterWindow(),"transfer between interiors");
            Advance(p,1800,b,a);
            Check(p.InWindow && p.StandingOn==b.Id && p.Y==694,"arrive in second window");
            p.Home();
            Map(p,a);
            Check(p.EnterWindow(),"enter from taskbar");
            bool climbed=false,jumpedBeforeGrip=false;
            double prev=p.Y,climbStep=0;
            for(int i=0;i<4000 && !p.InWindow;i++)
            {
                Advance(p,1,a);
                if(!climbed && p.Action==Act.Jump) jumpedBeforeGrip=true;
                if(p.Action==Act.Climb)
                {
                    if(p.Y>a.Bounds.Bottom+8*p.Scale) throw new Exception("grabbed an absent side");
                    climbed=true;
                    climbStep=Math.Max(climbStep,Math.Abs(p.Y-prev));
                }
                prev=p.Y;
            }
            Check(climbed && jumpedBeforeGrip,"jump across the gap before climbing into the window");
            Check(climbStep>0 && climbStep<3.0*Math.Max(1,p.Scale),"climb moves steadily");
            Check(p.InWindow && p.StandingOn==a.Id && Math.Abs(p.Y-614)<1,"climb ends on the window floor");
            p.Home();
            Map(p,a);
            p.EnterWindow();
            for(int i=0;i<4000 && p.Action!=Act.Climb;i++) Advance(p,1,a);
            Check(p.Action==Act.Climb,"climbing begins on the way up");
            Map(p);
            Advance(p,400);
            Check(!p.Travelling && !p.InWindow && p.Y==800,"target closed while climbing");
            p=new Pet(area,1,81,2);
            bool arrived=false,left=false;
            for(int i=0;i<1000;i++)
            {
                Advance(p,5,max);
                arrived|=p.InWindow;
                left|=arrived && !p.InWindow;
            }
            Check(arrived && left,"autonomous entry and exit");
        }

        static void Panel(Graphics g,WindowFrame f,bool front)
        {
            Rectangle r=f.Bounds;
            using(var shadow=new SolidBrush(Color.FromArgb(50,0,0,0)))
                g.FillRectangle(shadow,r.Left+4,r.Top+6,r.Width,r.Height);
            using(var bg=new SolidBrush(Color.Transparent))
            {
                bg.Color=front?Color.FromArgb(55,74,106):Color.FromArgb(55,66,91);
                g.FillRectangle(bg,r);
                bg.Color=front?Color.FromArgb(32,47,73):Color.FromArgb(26,34,53);
                g.FillRectangle(bg,f.Client);
                bg.Color=Color.FromArgb(175,195,220);
                g.FillRectangle(bg,r.Left+10,r.Top+8,12,12);
                g.FillRectangle(bg,r.Left+30,r.Top+12,front?59:96,4);
                g.FillRectangle(bg,r.Right-57,r.Top+14,10,2);
                g.DrawLine(Pens.Silver,r.Right-24,r.Top+10,r.Right-16,r.Top+18);
                g.DrawLine(Pens.Silver,r.Right-24,r.Top+18,r.Right-16,r.Top+10);
                if(front)
                {
                    for(int i=0;i<3;i++)
                    {
                        int x=r.Left+17+i*68;
                        bg.Color=Color.FromArgb(96,158,205);
                        g.FillRectangle(bg,x,r.Top+54,47,30);
                        g.FillRectangle(bg,x,r.Top+49,20,8);
                        bg.Color=Color.FromArgb(90,112,145);
                        g.FillRectangle(bg,x+5,r.Top+93,37,4);
                    }
                }
                else
                {
                    for(int i=0;i<6;i++)
                    {
                        bg.Color=i%3==0?Color.FromArgb(85,137,175):Color.FromArgb(64,87,120);
                        g.FillRectangle(bg,r.Left+18+(i%3)*15,r.Top+48+i*14,55+(i*43)%115,5);
                    }
                }
            }
        }
        public static void Preview(string encoder)
        {
            var screen=new Rectangle(0,0,760,442);
            var a=Frame(1,55,132,515,269);
            var b=Frame(2,495,176,235,248);
            var orange=Hold(screen,2,280,116);
            orange.Release(0,0);
            Advance(orange,70,b,a);
            var blue=Hold(screen,3,572,327);
            Map(blue,b,a);
            blue.ReleaseInside(new Point(572,299));
            blue.Stay=true;
            Advance(blue,80,b,a);
            var green=Hold(screen,1,122,289);
            Map(green,b,a);
            green.ReleaseInside(new Point(122,260));
            green.Stay=true;
            Advance(green,80,b,a);
            MotionChecks.Encode(encoder,"inside.gif",760,464,225,delegate(Graphics g,int frame)
            {
                double t=Pet.Limit((frame-73)/42.0,0,1);
                double u=Pet.Limit((frame-96)/28.0,0,1)-Pet.Limit((frame-136)/30.0,0,1);
                a=Frame(1,55+(int)(65*t*t*(3-2*t)),132-(int)(66*t*t*(3-2*t)),515,269);
                b=Frame(2,515-(int)(126*u*u*(3-2*u)),176,235,248);
                WindowFrame[] scene=frame<183?new[]{b,a}:new[]{b};
                if(frame==5) orange.EnterWindow();
                if(frame==36) green.Command(Act.Wave);
                if(frame==61) blue.Command(Act.Flip);
                if(frame==125) orange.WalkTo(282,4,1.22);
                if(frame==125) green.Command(Act.Look);
                if(frame==147) blue.Command(Act.Wave);
                using(var sky=new LinearGradientBrush(new Point(0,0),new Point(760,464),
                    Color.FromArgb(24,27,51),Color.FromArgb(43,76,119))) g.FillRectangle(sky,0,0,760,464);
                g.FillRectangle(Brushes.MidnightBlue,0,442,760,22);
                if(frame<183) Panel(g,a,false);
                Panel(g,b,true);
                foreach(Pet pet in new[]{orange,blue,green})
                {
                    Map(pet,scene);
                    for(int k=0;k<4;k++) pet.Step(1.0/120,far);
                    var saved=g.Save();
                    pet.ClipToWindow(g,Point.Empty);
                    Drawing.Draw(g,pet,(float)pet.X,(float)pet.Y,1);
                    g.Restore(saved);
                }
            });
        }
    }
}
