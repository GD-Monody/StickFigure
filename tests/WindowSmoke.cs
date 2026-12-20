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
                return ok ? 0:1;
            }
            Application.EnableVisualStyles();
            int x=area.Left+area.Width/6, y=area.Top+area.Height/2,w=area.Width/3;
            int height=area.Height/3;
            using(var a=new Stage(new Rectangle(x,y,w,height),"A"))
            using(var b=new Stage(new Rectangle(x+w+50,y-90,w/2,height),"B"))
            using(var timer=new Timer())
            {
                int phase=0;
                bool ok=true;
                timer.Interval=440;
                timer.Tick+=delegate {
                    timer.Stop();
                    ok&=Inspect(a,b,phase);
                    if(phase==0) b.Left=x+w/4;
                    else if(phase==1) b.Hide();
                    else { a.Close(); return; }
                    phase++;
                    timer.Start();
                };
                a.Shown+=delegate { b.Show(); timer.Start(); };
                Application.Run(a);
                return ok?0:1;
            }
        }
    }
}
