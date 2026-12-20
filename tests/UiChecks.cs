using System;
using System.Drawing;
using System.Windows.Forms;

namespace LittleCoal
{
    static class UiChecks
    {
        static readonly Point far=new Point(4000,2000);
        static readonly Rectangle area=new Rectangle(0,0,1200,800);
        static WindowFrame Frame(int id,int x,int y,int w,int h,bool canStand=true)
        {
            var f=new WindowFrame(new IntPtr(id),new Rectangle(x,y,w,h),canStand);
            f.Client=Rectangle.FromLTRB(x+2,y+28,x+w-2,y+h-2);
            return f;
        }
        static UiMap.Platform Box(WindowFrame window,int left,int top,int w,int h,string key)
        {
            return new UiMap.Platform {
                Window=window.Id, Key=key,
                Offset=new Rectangle(left-window.Bounds.Left, top-window.Bounds.Top, w, h)
            };
        }
        static void Check(bool ok,string name)
        {
            if(!ok)
            {
                Console.Error.WriteLine("FAIL "+name);
                Environment.Exit(1);
            }
            Console.WriteLine("OK  "+name);
        }
        static void Map(Pet p,WindowFrame[] frames,UiMap.Platform[] platforms)
        {
            Ledge[] shelves=WindowMap.Visible(frames,p.Area,p.Scale);
            Ledge[] controls=UiMap.Project(frames,p.Area,p.Scale,platforms);
            Ledge[] all=new Ledge[shelves.Length+controls.Length];
            shelves.CopyTo(all,0);
            controls.CopyTo(all,shelves.Length);
            p.SetLedges(all,frames);
        }
        static void Advance(Pet p,int ticks,WindowFrame[] frames,UiMap.Platform[] platforms)
        {
            for(int i=0;i<ticks;i++)
            {
                Map(p,frames,platforms);
                p.Step(.01,far);
                if(double.IsNaN(p.X) || double.IsNaN(p.Y) || p.Y>p.Area.Bottom+.01 ||
                    p.X<p.Left-.01 || p.X>p.Right+.01)
                    Check(false,"ui bounds stay inside the screen");
            }
        }
        static void Land(Pet p,int ticks,WindowFrame[] frames,UiMap.Platform[] platforms)
        {
            p.Grab();
            p.X=250; p.Y=p.Area.Bottom;
            p.Release(0,0);
            Advance(p,ticks,frames,platforms);
        }
        public static void Run()
        {
            // 1) pure projection: filtering, culling by front windows, splitting
            WindowFrame host=Frame(11,100,200,700,480,true);
            WindowFrame front=Frame(12,150,200,120,90,true);
            WindowFrame cover=Frame(13,330,250,60,180,true);
            WindowFrame[] frames={front,cover,host};
            UiMap.Platform[] boxes={
                Box(host,300,330,200,34,"button"),
                Box(host,300,255,80,24,"title-pill"),
                Box(host,300,690,80,24,"bottom-pill"),
                Box(host,550,400,24,20,"tiny")
            };
            Ledge[] map=UiMap.Project(frames,area,1,boxes);
            Check(map.Length==2 && map[0].Control && map[0].Key=="button" && map[0].Top==330 &&
                  map[0].Left==300 && map[0].Right==330 && map[1].Left==390 && map[1].Right==500,
                  "ui: platform rects filtered and split around front windows");

            WindowFrame unready=Frame(14,100,200,700,480,true);
            unready.Ready=false;
            Ledge[] quiet=UiMap.Project(new[]{unready},area,1,new[]{ Box(unready,300,330,200,34,"late") });
            Check(quiet.Length==0,"ui: controls of a window that has not settled are ignored");

            // 2) climb from the taskbar onto a button, then follow layout and window moves
            WindowFrame win=Frame(21,100,200,760,500,false);
            WindowFrame[] one={win};
            UiMap.Platform[] two={ Box(win,320,360,220,36,"ok"), Box(win,600,420,34,26,"tiny") };
            Pet p=new Pet(area,1,51,2);
            p.Explore=false;
            Land(p,120,one,two);
            Check(!p.InWindow && p.Y==800,"ui: idle on taskbar before climbing");
            Check(p.CanClimb && p.ClimbUi(),"ui: climb action prepares a trip");
            for(int i=0;i<1400 && !p.OnControl;i++) Advance(p,1,one,two);
            Check(p.OnControl && p.InWindow && p.StandingOn==win.Id && Math.Abs(p.Y-360)<.01,
                  "ui: lands on the control's top edge");
            Check(p.X>=330 && p.X<=530,"ui: landing spot stays on the control");

            UiMap.Platform[] shifted={ Box(win,500,360,220,36,"ok"), Box(win,600,420,34,26,"tiny") };
            Map(p,one,shifted);
            Check(p.OnControl && Math.Abs(p.X-500)<.01,"ui: follows a layout shift within tolerance");
            Advance(p,300,one,shifted);
            Check(p.OnControl && p.Y==360 && p.X>=509.9 && p.X<=710.1,"ui: stroll confined to the control");

            double before=p.X;
            WindowFrame moved=Frame(21,60,200,760,500,false);
            UiMap.Platform[] movedBoxes={ Box(moved,460,360,220,36,"ok"), Box(moved,560,420,34,26,"tiny") };
            Map(p,new[]{moved},movedBoxes);
            Check(p.OnControl && Math.Abs(p.X-(before-40))<.01 && Math.Abs(p.Y-360)<.01,
                  "ui: control follows its host window");
            Advance(p,200,new[]{moved},movedBoxes);
            Check(p.OnControl && p.StandingOn==moved.Id,"ui: stays after the window moves");

            // 3) narrow control keeps its margins
            p.BackToFloor();
            Advance(p,140,one,two);
            Check(!p.InWindow && p.Y==800,"ui: back to taskbar");
            UiMap.Platform[] narrow={ Box(win,500,340,34,26,"narrow") };
            Map(p,one,narrow);
            Check(p.ClimbUi(),"ui: climb narrow control");
            for(int i=0;i<1400 && !p.OnControl;i++) Advance(p,1,one,narrow);
            Check(p.OnControl && Math.Abs(p.Y-340)<.01,"ui: land on narrow control");
            Check(p.X>=508.4 && p.X<=525.6,"ui: narrow control keeps margins");
            Advance(p,400,one,narrow);
            Check(p.OnControl && p.Y==340 && p.X>=508.4 && p.X<=525.6,"ui: stroll confined to narrow control");

            // 4) covering the control drops the pet to the taskbar
            WindowFrame lid=Frame(31,480,300,100,120,true);
            Map(p,new[]{lid,win},narrow);
            Check(!p.OnControl && !p.InWindow,"ui: covered control releases the pet");
            Advance(p,160,new[]{lid,win},narrow);
            Check(!p.InWindow && p.Y==800 && !p.OnControl,"ui: falls to taskbar when control is covered");

            // 5) element vanishing also drops the pet
            Map(p,one,two);
            Check(p.ClimbUi(),"ui: climb again");
            for(int i=0;i<1400 && !p.OnControl;i++) Advance(p,1,one,two);
            Check(p.OnControl,"ui: landed again");
            Map(p,one,new UiMap.Platform[0]);
            Advance(p,160,one,new UiMap.Platform[0]);
            Check(!p.InWindow && p.Y==800,"ui: falls to taskbar when the element disappears");

            // 6) clipped to the host window while on a control
            Map(p,one,two);
            Check(p.ClimbUi(),"ui: climb for clipping");
            for(int i=0;i<1400 && !p.OnControl;i++) Advance(p,1,one,two);
            Check(p.OnControl,"ui: standing for clipping");
            using(Bitmap b=new Bitmap(1200,800))
            using(Graphics g=Graphics.FromImage(b))
            {
                g.Clear(Color.Transparent);
                p.ClipToWindow(g,Point.Empty);
                g.Clear(Color.Red);
                Check(b.GetPixel(120,220).A==255 && b.GetPixel(900,500).A==0 && b.GetPixel(500,150).A==0,
                      "ui: pet is clipped to its host window");
            }

            // 7) automatic exploring climbs controls on a window without shelves
            WindowFrame tall=Frame(41,0,0,1200,800,false);
            UiMap.Platform[] autoBoxes={ Box(tall,300,420,160,34,"go"), Box(tall,800,300,120,30,"tab") };
            Pet a=new Pet(area,1,7,1);
            a.Explore=true;
            bool climbed=false;
            for(int i=0;i<20000;i++)
            {
                Map(a,new[]{tall},autoBoxes);
                a.Step(.01,far);
                climbed|=a.OnControl;
                if(double.IsNaN(a.X) || double.IsNaN(a.Y) || a.Y>a.Area.Bottom+.01 || a.X<a.Left || a.X>a.Right)
                    Check(false,"ui auto bounds stay inside the screen");
            }
            Check(climbed,"ui: exploring pet climbs controls on its own");

            // From inside the host, a floating button has no wall underneath it.
            foreach(int height in new[]{32,185})
            {
                var actor=new Pet(area,1,99,2);
                actor.Explore=false;
                var ui=new[]{Box(tall,320,330,180,height,"target")};
                var hosts=new[]{tall};
                Map(actor,hosts,ui);
                actor.Grab(); actor.X=220; actor.Y=750;
                actor.ReleaseInside(new Point(220,700));
                actor.Stay=true;
                Advance(actor,80,hosts,ui);
                Check(actor.ClimbUi(),"ui: request a floating control "+height);
                bool jumped=false,attached=false;
                for(int i=0;i<900 && !actor.OnControl;i++)
                {
                    Advance(actor,1,hosts,ui);
                    jumped|=actor.Action==Act.Jump;
                    if(actor.Action!=Act.Climb) continue;
                    if(!jumped || actor.Y>330+height+8) throw new Exception("grasped below control");
                    attached=true;
                }
                Check(jumped && attached==(height==185) && actor.OnControl && actor.Y==330,
                    "ui: respect actual control height "+height);
            }
        }
    }
}
