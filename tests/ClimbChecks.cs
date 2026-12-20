using System;
using System.Drawing;

namespace LittleCoal
{
    static class ClimbChecks
    {
        static readonly Point far=new Point(5000,4000);
        static readonly Rectangle area=new Rectangle(0,0,1400,960);
        static void Require(bool ok,string message)
        {
            if(!ok) throw new Exception(message);
            Console.WriteLine("OK  "+message);
        }
        static void Map(Pet p,params WindowFrame[] windows)
        {
            p.SetLedges(WindowMap.Visible(windows,p.Area,p.Scale),windows);
        }
        static Pet Place(Rectangle screen,WindowFrame window,double x,double scale)
        {
            var p=new Pet(screen,scale,42,2);
            p.Explore=false;
            p.Grab(); p.X=x; p.Y=screen.Bottom;
            p.Release(0,0);
            Map(p,window);
            for(int i=0;i<45;i++) p.Step(.01,far);
            if(!p.VisitWindow()) throw new Exception("window is unavailable");
            return p;
        }
        static bool Touch(Pet p,V limb,Rectangle wall)
        {
            double x=p.X+limb.X*p.Facing*p.Scale, y=p.Y+limb.Y*p.Scale;
            int edge=p.Facing>0?wall.Left:wall.Right;
            return Math.Abs(x-edge)<.01 && y>=wall.Top-.01 && y<=wall.Bottom+.01;
        }
        static void CheckContact(Pet p,Rectangle wall)
        {
            Pose pose=Drawing.Sample(p);
            if(!(Touch(p,pose.LeftHand,wall)||Touch(p,pose.RightHand,wall)) ||
               !(Touch(p,pose.LeftFoot,wall)||Touch(p,pose.RightFoot,wall)))
                throw new Exception("empty grip at "+p.X+","+p.Y+" on "+wall);
        }
        public static void Run()
        {
            var idle=new Pet(area,1,42,2); idle.Explore=false;
            Require(!idle.WindowLayer && !idle.NeedsBackLayer,"taskbar idle pet stays in front of the sofa");
            var win=new WindowFrame(new IntPtr(71),new Rectangle(380,260,480,340),true);
            foreach(double scale in new[]{.75,1,1.45,2.175})
            foreach(int side in new[]{1,-1})
            {
                var p=Place(area,win,side==1?245:1020,scale);
                int grips=0;
                bool jump=false;
                for(int i=0;i<1800 && !p.OnShelf;i++)
                {
                    if(i%4==0) Map(p,win);
                    p.Step(.01,far);
                    jump|=p.Action==Act.Jump;
                    if((jump || p.Action==Act.Climb) && !(p.WindowLayer && p.NeedsBackLayer))
                        throw new Exception("window trip left the window layer at "+p.Action);
                    if(p.Action!=Act.Climb || p.Mantle>0) continue;
                    if(!jump || p.Facing!=side) throw new Exception("missing takeoff or wrong side");
                    CheckContact(p,win.Bounds);
                    grips++;
                }
                Require(grips>20 && p.OnShelf && p.Y==win.Bounds.Top,"floating window contact "+side+" at "+scale);
                Require(p.WindowLayer && p.NeedsBackLayer,"window ledge belongs behind the sofa");
            }
            var grounded=new WindowFrame(win.Id,new Rectangle(380,260,480,700),true);
            var q=Place(area,grounded,880,1);
            for(int i=0;i<80;i++) q.Step(.01,far);
            Require(q.Action==Act.Climb && q.Facing==-1,"start on a wall that reaches the taskbar");
            var bigger=new WindowFrame(win.Id,new Rectangle(380,260,610,700),true);
            Map(q,bigger);
            CheckContact(q,bigger.Bounds);
            Require(q.X==1010,"right hand follows the resized right edge");
            var block=new WindowFrame(new IntPtr(72),new Rectangle(965,500,120,450),true);
            Map(q,block,bigger);
            Require(q.Air && !q.Travelling,"release when only the side is obscured");

            q=Place(area,grounded,115,1);
            var moved=new WindowFrame(win.Id,new Rectangle(610,260,480,700),true);
            for(int i=0;i<900 && q.Action!=Act.Climb;i++)
            {
                Map(q,moved);
                double before=q.X;
                q.Step(.01,far);
                if(Math.Abs(q.X-before)>4) throw new Exception("snapped onto a moving wall");
            }
            Require(q.Action==Act.Climb && q.X==590,"re-aim walk before attaching");
            Map(q,new WindowFrame(win.Id,new Rectangle(610,260,480,180),true));
            Require(q.Air && !q.Travelling,"release if the bottom shrinks above the grip");

            var low=new WindowFrame(win.Id,new Rectangle(380,260,480,72),true);
            q=Place(area,low,360,1);
            for(int i=0;i<400 && !q.OnShelf;i++)
            {
                q.Step(.01,far);
                if(q.Action==Act.Climb) throw new Exception("climbed a short floating panel");
            }
            Require(q.OnShelf,"jump to short panel without inventing a wall");
        }

        public static void Preview(string encoder)
        {
            var screen=new Rectangle(0,0,540,476);
            var host=new WindowFrame(new IntPtr(71),new Rectangle(182,145,292,185),true);
            Pet p=Place(screen,host,91,1.15);
            MotionChecks.Encode(encoder,"climb.gif",540,494,175,delegate(Graphics g,int frame)
            {
                Map(p,host);
                for(int i=0;i<4;i++) p.Step(1.0/120,far);
                var r=host.Bounds;
                g.Clear(Color.FromArgb(20,28,45));
                using(var bg=new SolidBrush(Color.FromArgb(40,59,85)))
                {
                    g.FillRectangle(bg,r);
                    bg.Color=Color.FromArgb(78,107,142);
                    g.FillRectangle(bg,r.Left,r.Top,r.Width,28);
                    bg.Color=Color.FromArgb(58,84,115);
                    for(int i=0;i<4;i++) g.FillRectangle(bg,r.Left+22,r.Top+51+26*i,149+(i*67)%88,10);
                    bg.Color=Color.FromArgb(33,45,69);
                    g.FillRectangle(bg,0,476,540,18);
                }
                for(int i=0;i<3;i++) g.FillEllipse(Brushes.LightSteelBlue,r.Left+11+15*i,r.Top+10,8,8);
                Drawing.Draw(g,p,(float)p.X,(float)p.Y,(float)p.Scale);
            });
        }
    }
}
