using System;
using System.Drawing;
using System.Windows.Forms;

namespace LittleCoal
{
    static class WindowChecks
    {
        static Rectangle area=new Rectangle(0,0,1200,800);
        static Point far=new Point(4000,2000);

        static WindowFrame Frame(int id,int x,int y,int w,int h)
        {
            return new WindowFrame(new IntPtr(id),new Rectangle(x,y,w,h),true);
        }
        static void Assert(bool ok,string label)
        {
            if(!ok) throw new Exception(label);
            Console.WriteLine("OK  "+label);
        }
        static void Sim(Pet p,Ledge[] map,int ticks)
        {
            for(int i=0;i<ticks;i++)
            {
                if(i%5==0) p.SetLedges(map);
                p.Step(.01,far);
                if(double.IsNaN(p.Y) || p.X<p.Left-.001 || p.X>p.Right+.001 ||
                   p.Y>p.Area.Bottom+.001 || p.Y<p.Area.Top+94*p.Scale) throw new Exception("window bounds");
            }
        }
        static Pet Place(int member,Rectangle bounds,int x,int y,Ledge[] map)
        {
            Pet p=new Pet(bounds,1,97+member,member);
            p.Explore=false;
            p.Grab();
            p.X=x;
            p.Y=y;
            p.SetLedges(map);
            p.Release(0,0);
            return p;
        }
        public static void Run()
        {
            WindowFrame a=Frame(1,380,220,300,425),b=Frame(2,130,390,850,240);
            Ledge[] map=WindowMap.Visible(new[]{a,b},area,1);
            Assert(map.Length==3 && !Array.Exists(map,s=>s.Id==b.Id && s.Contains(500,0)),"occlusion splits a background ledge");
            var max=new WindowFrame(new IntPtr(3),area,false);
            Assert(WindowMap.Visible(new[]{max,a,b},area,1).Length==0,"maximized foreground blocks hidden ledges");
            var p=Place(2,area,470,140,map);
            Sim(p,map,70);
            Assert(p.StandingOn==a.Id && p.Y==220,"first exposed edge catches a fall");
            p.Perch();
            Sim(p,map,68);
            Assert(Drawing.Sample(p).LeftFoot.Y>15 && Drawing.Sample(p).RightFoot.Y>15,"feet dangle over the edge");
            var moved=WindowMap.Visible(new[]{Frame(1,600,270,300,360),b},area,1);
            p.SetLedges(moved);
            Assert(p.StandingOn==a.Id && p.X==690 && p.Y==270,"standing on the same moving window");
            var backOnly=WindowMap.Visible(new[]{b},area,1);
            Sim(p,backOnly,75);
            Assert(p.StandingOn==b.Id && p.Y==390,"minimizing a window drops the pet onto the one below");
            Sim(p,moved,100);
            Assert(!p.OnShelf && p.Y==800,"covered support is released");
            var two=WindowMap.Visible(new[]{Frame(1,75,490,320,230),Frame(2,820,165,290,360)},area,1);
            p=Place(2,area,245,800,two);
            Sim(p,two,50);
            for(int n=0;n<3;n++)
            {
                Assert(p.VisitWindow(),"plan trip "+n);
                int steps=0;
                while(p.Travelling && steps++<2600) Sim(p,two,1);
                Assert(p.StandingOn.ToInt32()==1+n%2,"land on intended window "+n);
                Sim(p,two,45);
            }
            p.BackToFloor();
            Sim(p,two,130);
            Assert(!p.OnShelf && p.Y==800,"manual return ignores intervening windows");
            p.VisitWindow();
            for(int i=0;i<900 && p.Action!=Act.Climb;i++) Sim(p,two,1);
            Sim(p,new Ledge[0],260);
            Assert(!p.Travelling && !p.OnShelf && p.Y==800,"destination closed while climbing");
            var free=new Pet(area,1,54,0);
            bool first=false,second=false;
            for(int i=0;i<900;i++)
            {
                Sim(free,two,5);
                first|=free.StandingOn==a.Id;
                second|=free.StandingOn==b.Id;
            }
            Assert(first && second,"autonomous travel between two windows");
            // New windows need a moment to settle before pets may land on them.
            WindowFrame fresh=new WindowFrame(new IntPtr(9),new Rectangle(60,200,500,380),true,false);
            Assert(WindowMap.Visible(new[]{fresh},area,1).Length==0,"a window that has not settled offers no ledge");
            IntPtr watchId=new IntPtr(424242);
            Rectangle probeRect=new Rectangle(760,420,320,200);
            bool seen=WindowMap.Admission(watchId,probeRect,probeRect,1000);
            bool settling=WindowMap.Admission(watchId,probeRect,probeRect,1600);
            bool settled=WindowMap.Admission(watchId,probeRect,probeRect,2250);
            Assert(!seen && !settling && settled,"a new window must settle for a moment before it is ready");
            IntPtr movingId=new IntPtr(424243);
            WindowMap.Admission(movingId,probeRect,probeRect,1000);
            Rectangle widen=new Rectangle(760,420,420,260);
            bool waiting=WindowMap.Admission(movingId,widen,widen,1700);
            bool readyAgain=WindowMap.Admission(movingId,widen,widen,3000);
            Assert(!waiting && readyAgain,"a settling window that changes shape waits again");
            IntPtr movedId=new IntPtr(424244);
            WindowMap.Admission(movedId,probeRect,probeRect,1000);
            WindowMap.Admission(movedId,probeRect,probeRect,2500);
            Rectangle shifted=new Rectangle(800,460,320,200);
            Assert(WindowMap.Admission(movedId,shifted,shifted,2600),"an admitted window stays ready when dragged later");
            var onScreen=Screen.PrimaryScreen.WorkingArea;
            using(Graphics display=Graphics.FromHwnd(IntPtr.Zero))
                Console.WriteLine("Visible ledge segments on primary screen: "+WindowMap.Capture(onScreen,display.DpiX/96,true).Length);
        }

        static void Panel(Graphics g,WindowFrame window)
        {
            var r=window.Bounds;
            var state=g.Save();
            g.TranslateTransform(r.Left,r.Top);
            using(var bar=new SolidBrush(Color.FromArgb(68,78,102)))
            using(var body=new SolidBrush(Color.FromArgb(39,47,65)))
            using(var stroke=new Pen(Color.FromArgb(107,124,149),3))
            using(var dots=new SolidBrush(Color.FromArgb(176,195,221)))
            using(var accent=new SolidBrush(Color.FromArgb(92,143,183)))
            {
                g.FillRectangle(body,0,0,r.Width,r.Height);
                g.FillRectangle(bar,0,0,r.Width,25);
                for(int i=0;i<3;i++) g.FillEllipse(dots,12+12*i,10,6,6);
                g.DrawLine(stroke,r.Width-24,12,r.Width-12,12);
                if(window.Id.ToInt32()==1)
                {
                    for(int i=0;i<3;i++)
                    {
                        g.FillRectangle(accent,17+i*65,52,51,36);
                        g.FillRectangle(accent,17+i*65,46,22,8);
                        g.DrawLine(stroke,23+i*65,100,61+i*65,100);
                    }
                }
                else if(window.Id.ToInt32()==2)
                {
                    for(int i=0;i<8;i++)
                    {
                        int x=16+((i%4==1 || i%4==2)?20:0);
                        g.FillRectangle((i%4==0)?accent:bar,x,43+i*16,54+(i*47)%113,6);
                    }
                }
                else
                {
                    g.FillRectangle(accent,14,45,56,60);
                    for(int i=0;i<4;i++) g.DrawLine(stroke,84,48+i*17,182-i*9,48+i*17);
                }
            }
            g.Restore(state);
        }

        public static void Preview(string encoder)
        {
            var bounds=new Rectangle(0,0,860,443);
            var left=Frame(1,35,292,220,120);
            var mid=Frame(2,315,162,232,183);
            var right=Frame(3,610,268,208,127);
            var map=WindowMap.Visible(new[]{mid,right,left},bounds,1);
            var orange=Place(2,bounds,145,443,map);
            var red=Place(0,bounds,75,286,map);
            var green=Place(1,bounds,354,151,map);
            var blue=Place(3,bounds,300,442,map);
            var yellow=Place(4,bounds,797,441,map);
            Pet[] team={orange,red,green,blue,yellow};
            foreach(Pet p in team) { Sim(p,map,68); p.Stay=true; }
            red.Perch();
            blue.Command(Act.Snack);
            green.Command(Act.Wave);
            yellow.Command(Act.Sit);
            MotionChecks.Encode(encoder,"windows.gif",860,464,260,delegate(Graphics g,int frame)
            {
                double u=Pet.Limit((frame-157)/37.0,0,1);
                double f=u*u*(3-2*u);
                right=Frame(3,610-(int)(43*f),268-(int)(80*f),208,127);
                map=WindowMap.Visible(frame<224?new[]{mid,right,left}:new[]{mid,left},bounds,1);
                if(frame==4 || frame==54 || frame==108) orange.VisitWindow();
                if(frame==68) green.Command(Act.Stretch);
                if(frame==151) orange.Perch();
                if(frame==100) { blue.Stay=false; blue.WalkTo(489,4); }
                if(frame==146) yellow.Command(Act.Wave);
                if(frame==179) red.Command(Act.Stretch);
                if(frame==205) green.Command(Act.Wave);
                g.Clear(Color.FromArgb(20,25,36));
                g.FillRectangle(Brushes.DarkSlateGray,0,443,860,21);
                Panel(g,left); Panel(g,mid);
                if(frame<224) Panel(g,right);
                foreach(Pet pet in team)
                {
                    pet.SetLedges(map);
                    for(int k=0;k<4;k++) pet.Step(1.0/120,far);
                    Drawing.Draw(g,pet,(float)pet.X,(float)pet.Y,1);
                }
            });
        }
    }
}
