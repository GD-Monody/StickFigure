using System;
using System.Drawing;
using System.Windows.Forms;
using System.Diagnostics;

namespace LittleCoal
{
    sealed class Stage : Form
    {
        protected override bool ShowWithoutActivation {get{return true;}}
        public Stage(Rectangle r,string label)
        {
            StartPosition=FormStartPosition.Manual;
            Bounds=r;
            TopMost=true;
            Text="五色 · 窗沿测试 "+label;
            BackColor=Color.FromArgb(36,43,58);
            Controls.Add(new Label{Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleCenter,
                ForeColor=Color.White,Text="正在检查窗沿和窗口内部，测试完成后自动关闭"});
        }
    }

    static class WindowSmoke
    {
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern IntPtr WindowFromPoint(Point point);

        static bool Inspect(Stage a,Stage b,int phase)
        {
            var args=a.Handle+" "+b.Handle+" "+phase;
            var info=new ProcessStartInfo(Application.ExecutablePath,args);
            info.UseShellExecute=false;
            info.CreateNoWindow=true;
            info.RedirectStandardOutput=true;
            using(var check=Process.Start(info))
            {
                Console.WriteLine(check.StandardOutput.ReadToEnd());
                check.WaitForExit();
                return check.ExitCode==0;
            }
        }
        [STAThread]
        public static int Main(string[] args)
        {
            var area=Screen.PrimaryScreen.WorkingArea;
            if(args.Length==3)
            {
                var a=new IntPtr(long.Parse(args[0]));
                var b=new IntPtr(long.Parse(args[1]));
                int phase=int.Parse(args[2]);
                double scale;
                using(Graphics g=Graphics.FromHwnd(IntPtr.Zero)) scale=g.DpiX/96;
                Ledge[] scene=WindowMap.Capture(area,scale,true);
                var back=Array.FindAll(scene,s=>s.Id==a);
                var front=Array.FindAll(scene,s=>s.Id==b);
                Console.WriteLine("Phase {0}: back segments {1}, front segments {2}",phase,back.Length,front.Length);
                bool ok=back.Length==(phase==1?2:1) && front.Length==(phase==2?0:1);
                var frames=WindowMap.Snapshot;
                var host=Array.Find(frames,f=>f.Id==a);
                if(phase==0)
                {
                    var climber=new Pet(area,scale,54,2);
                    climber.Explore=false;
                    climber.X=host.Bounds.Left-20*scale;
                    climber.SetLedges(back,frames);
                    bool trip=climber.VisitWindow(), jumped=false, caught=false;
                    for(int tick=0;tick<1600 && !climber.OnShelf;tick++)
                    {
                        if(tick%5==0) climber.SetLedges(back,frames);
                        climber.Step(.01,Point.Empty);
                        jumped|=climber.Action==Act.Jump;
                        if(climber.Action!=Act.Climb) continue;
                        if(climber.Y>host.Bounds.Bottom+8*scale) return 1;
                        caught=true;
                    }
                    ok&=trip && jumped && caught && climber.StandingOn==a;
                    Console.WriteLine("Real window side: jumped {0}, grabbed {1}, on top {2}",jumped,caught,climber.OnShelf);
                }
                var point=new Point(host.Client.Left+host.Client.Width/2,host.Client.Top+24);
                var p=new Pet(area,scale,137,2);
                p.Grab();
                p.X=point.X;
                p.Y=point.Y+60*scale;
                p.SetLedges(scene,frames);
                bool entered=p.ReleaseInside(point);
                for(int i=0;i<90;i++) p.Step(.01,Point.Empty);
                bool attached=entered && p.InWindow && p.StandingOn==(phase==1?b:a);
                Console.WriteLine("Client {0}, landed in visible window: {1}",host.Client,attached);
                ok&=attached;
                if(phase==0 && attached && MinecraftArt.Ready)
                {
                    var room=new Studio(area,scale,76);
                    var plot=room.Plots[0];
                    plot.Start=host.Bounds.Left-room.Unit/2;
                    plot.Floor=host.Client.Bottom-8;
                    plot.Built.Add(new Piece(0,0,Block.Stone));
                    room.SyncWindows(new[]{host});
                    using(var mask=new Bitmap(2*room.Unit,2*room.Unit))
                    using(var canvas=Graphics.FromImage(mask))
                    {
                        canvas.TranslateTransform(room.Unit-host.Bounds.Left,room.Unit-plot.Floor);
                        Decor.Draw(canvas,room,false);
                        bool masked=mask.GetPixel(room.Unit-4,room.Unit/2).A!=0 &&
                            mask.GetPixel(room.Unit+4,room.Unit/2).A==0;
                        Console.WriteLine("Desktop clipped at measured frame: "+masked);
                        ok&=masked;
                    }
                    room.SyncWindows(frames);
                    p.Room=room;
                    bool assigned=p.VisitStudio(false,true,true);
                    for(int i=0;i<1600 && p.Site!=null && p.Site.Built.Count==0;i++)
                        p.Step(.01,Point.Empty);
                    bool building=assigned && p.Site!=null && p.Site.Built.Count>0 &&
                        p.Site.Host==a && host.Client.Contains(p.Site.Footprint);
                    Console.WriteLine("Construction inside measured client: "+building);
                    ok&=building;
                }
                return ok ? 0:1;
            }
            Application.EnableVisualStyles();
            int x=area.Left+area.Width/6, y=area.Top+area.Height/2,w=area.Width/3;
            int height=area.Height/3;
            var studio=new Studio(area,1,123);
            studio.MoveSofa(x,area.Top+180);
            using(var seat=new SofaWindow(studio))
            using(var a=new Stage(new Rectangle(x,y,w,height),"A"))
            using(var b=new Stage(new Rectangle(x+w+50,y-90,w/2,height),"B"))
            using(var timer=new Timer())
            {
                int phase=0;
                bool ok=true;
                timer.Interval=440;
                timer.Tick+=delegate {
                    timer.Stop();
                    bool hit=WindowFromPoint(new Point(studio.Couch+100,studio.CouchY-46))==seat.Handle;
                    bool corner=WindowFromPoint(studio.SofaRect.Location)==seat.Handle;
                    Console.WriteLine("Seat phase {0}: upholstery {1}, corner {2}",phase,hit,corner);
                    ok&=hit==(phase!=2) && !corner;
                    ok&=Inspect(a,b,phase);
                    if(phase==0) { b.Left=x+w/4; studio.MoveSofa(x+w,area.Top+240); }
                    else if(phase==1) { b.Hide(); studio.Sofa=false; }
                    else { a.Close(); return; }
                    phase++;
                    timer.Start();
                };
                a.Shown+=delegate { b.Show(); seat.Show(); timer.Start(); };
                Application.Run(a);
                return ok?0:1;
            }
        }
    }
}
