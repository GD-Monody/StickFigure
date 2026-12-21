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
                // Each inspection runs in a new process. Observe once before
                // waiting for WindowMap's new-window settling interval.
                WindowMap.RefreshFrames(true);
                System.Threading.Thread.Sleep(WindowMap.SettleMs+60);
                Ledge[] scene=WindowMap.Capture(area,scale,true);
                var back=Array.FindAll(scene,s=>s.Id==a);
                var front=Array.FindAll(scene,s=>s.Id==b);
                Console.WriteLine("Phase {0}: back segments {1}, front segments {2}",phase,back.Length,front.Length);
                bool ok=back.Length==(phase==1?2:1) && front.Length==(phase==2?0:1);
                var frames=WindowMap.Snapshot;
                var host=Array.Find(frames,f=>f.Id==a);
                if(phase==0)
                {
                    var sofaRoom=new Studio(area,scale,23);
                    sofaRoom.MoveSofa(host.Bounds.Left+(host.Bounds.Width-320*scale)/2,area.Top+115*scale);
                    sofaRoom.StepSofa(2,WindowMap.Visible(frames,area,scale));
                    bool landed=sofaRoom.CouchY==host.Bounds.Top;
                    Console.WriteLine("Sofa landed on measured window: "+landed);
                    ok&=landed;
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
            CalculatorPlay.Enabled=false;
            var homeRoom=new Studio(area,1,82);
            var cast=new Desktop[5];
            try
            {
                for(int i=0;i<5;i++) cast[i]=new Desktop(i,cast,homeRoom);
                using(var small=new HouseWindow(cast,homeRoom))
                {
                    foreach(var actor in cast) actor.Show();
                    homeRoom.Daily=false;
                    var red=cast[0].pet;
                    red.Area=area;
                    red.X=area.Left+area.Width*.22;
                    red.Pastime();
                    for(int pass=0;pass<2;pass++)
                    {
                        red.Facing=pass==0?1:-1;
                        red.Age=pass==0?1.4:4.6;
                        for(int j=0;j<6;j++) {System.Threading.Thread.Sleep(20);Application.DoEvents();}
                        var pig=new Point((int)(red.X+red.Facing*48*red.Scale),(int)(red.Y-28*red.Scale));
                        var cat=new Point((int)(red.X+red.Facing*114*red.Scale),(int)(red.Y-24*red.Scale));
                        bool rendered=WindowFromPoint(pig)==cast[0].Handle && WindowFromPoint(cat)==cast[0].Handle;
                        Console.WriteLine("Pig and cat on the desktop layer, direction {0}: {1}",red.Facing,rendered);
                        if(!rendered) return 1;
                    }
                    small.Open(); Application.DoEvents();
                    bool empty=small.Showing && Array.TrueForAll(cast,d=>d.Visible);
                    small.Admit(2);small.Admit(0);Application.DoEvents();
                    bool mixed=small.ContainsMember(0) && small.ContainsMember(2) && !cast[0].Visible &&
                        !cast[2].Visible && cast[4].Visible;
                    small.ReturnMember(0);
                    bool single=cast[0].Visible && !cast[2].Visible && small.Showing;
                    for(int j=0;j<1800;j++) small.Step(.05);
                    bool walkedOut=cast[2].Visible && !small.ContainsMember(2);
                    foreach(var d in cast) {d.pet.Home();d.pet.Command(Act.Idle);}
                    homeRoom.Daily=true;
                    bool approached=false,jumped=false;
                    for(int j=0;j<2200;j++)
                    {
                        small.Step(.01);
                        foreach(var actor in cast) if(actor.pet.GoingInside)
                        {
                            approached|=actor.pet.Action==Act.Walk;
                            jumped|=actor.pet.Action==Act.Jump;
                            actor.pet.Step(.01,Point.Empty);
                        }
                    }
                    int count=Array.FindAll(cast,d=>!d.Visible).Length;
                    bool natural=approached && jumped && count>0 && count<5;
                    small.WindowState=FormWindowState.Minimized; Application.DoEvents();
                    bool outside=!small.Showing && Array.TrueForAll(cast,d=>d.Visible);
                    small.Open(); Application.DoEvents();
                    small.Admit(3); Application.DoEvents();
                    small.Close(); Application.DoEvents();
                    bool closed=!small.Showing && !small.Visible && Array.TrueForAll(cast,d=>d.Visible);
                    Console.WriteLine("House empty / mixed / single / walk out / autonomous / minimize / close: {0} {1} {2} {3} {4} {5} {6}",
                        empty,mixed,single,walkedOut,natural,outside,closed);
                    if(!empty || !mixed || !single || !walkedOut || !natural || !outside || !closed) return 1;
                    using(var popup=new PetMenu())
                    {
                        var parent=new ToolStripMenuItem("子菜单");
                        popup.Items.Add(parent);
                        parent.DropDownItems.Add("测试");
                        var location=new Point(area.Left+100,area.Top+120);
                        popup.Popup(cast[1],location);
                        Application.DoEvents();
                        parent.ShowDropDown(); Application.DoEvents();
                        var sub=parent.DropDown.Bounds;
                        popup.CheckOutside(new Point(sub.Left+6,sub.Top+6),true,false);
                        bool kept=popup.Visible && parent.DropDown.Visible;
                        popup.CheckOutside(new Point(area.Right-8,area.Bottom-8),true,false);
                        bool clicked=!popup.Visible && !parent.DropDown.Visible;
                        popup.Popup(cast[1],location);
                        bool reopened=popup.Visible;
                        small.Open(); Application.DoEvents();
                        for(int j=0;j<12 && popup.Visible;j++){System.Threading.Thread.Sleep(20);Application.DoEvents();}
                        bool lost=!popup.Visible;
                        Console.WriteLine("Menu submenu / outside / reopen / switch windows: {0} {1} {2} {3}",kept,clicked,reopened,lost);
                        if(!kept || !clicked || !reopened || !lost) return 1;
                        small.Close();
                    }
                }
            }
            finally { foreach(var actor in cast) if(actor!=null) actor.Dispose(); }
            int x=area.Left+area.Width/6, y=area.Top+area.Height/2,w=area.Width/3;
            int height=area.Height/3;
            double dpi;
            using(Graphics g=Graphics.FromHwnd(IntPtr.Zero)) dpi=g.DpiX/96;
            var studio=new Studio(area,dpi,123);
            studio.MoveSofa(x,area.Top+180*dpi);
            var team=new Desktop[2];
            using(var rider=new Desktop(0,team,studio))
            using(var rival=new Desktop(1,team,studio))
            using(var seat=new SofaWindow(studio,team))
            using(var a=new Stage(new Rectangle(x,y,w,height),"A"))
            using(var b=new Stage(new Rectangle(x+w+50,y-90,w/2,height),"B"))
            using(var timer=new Timer())
            {
                int phase=0;
                team[0]=rider;
                team[1]=rival;
                bool ok=true,paired=false;
                var round=new Stopwatch();
                timer.Interval=440;
                timer.Tick+=delegate {
                    timer.Stop();
                    if(phase==3)
                    {
                        paired|=rider.pet.Action==Act.Spar && rival.pet.Action==Act.Spar && rider.pet.RoundTime>4.1;
                        if(rider.pet.Partner!=null && round.Elapsed.TotalSeconds<12) { timer.Start(); return; }
                        bool finished=paired && rider.pet.Partner==null && rival.pet.Partner==null;
                        Console.WriteLine("Live two-window sparring and release: "+finished);
                        ok&=finished;
                        a.Close();
                        return;
                    }
                    bool hit=WindowFromPoint(new Point(studio.Couch+(int)(170*dpi),studio.CouchY-(int)(46*dpi)))==seat.Handle;
                    bool corner=WindowFromPoint(studio.SofaRect.Location)==seat.Handle;
                    Console.WriteLine("Seat phase {0}: upholstery {1}, corner {2}",phase,hit,corner);
                    ok&=hit==(phase!=2) && !corner;
                    ok&=Inspect(a,b,phase);
                    if(phase==0)
                    {
                        b.Left=x+w/4;
                        var actor=rider.pet;
                        actor.Area=area;
                        actor.X=actor.SeatX;
                        actor.VisitStudio(true,true);
                        for(int i=0;i<100;i++) actor.Step(.01,Point.Empty);
                        rider.Show();
                        seat.BringToFront();
                        seat.BeginDrag(new Point(studio.Couch+80,studio.CouchY-50));
                        seat.DragTo(new Point(x+w+80,area.Top+240));
                        var head=new Point(studio.Couch+(int)(107*dpi),studio.CouchY-(int)(71*dpi));
                        bool front=actor.Action==Act.Lounge && actor.Y==studio.CouchY &&
                            actor.X==actor.SeatX && WindowFromPoint(head)==rider.Handle;
                        Console.WriteLine("Seated pet above sofa during drag: "+front);
                        ok&=front;
                        seat.EndDrag();
                    }
                    else if(phase==1)
                    {
                        var head=new Point(studio.Couch+(int)(107*dpi),studio.CouchY-(int)(71*dpi));
                        bool follows=rider.pet.Y==studio.CouchY && WindowFromPoint(head)==rider.Handle;
                        Console.WriteLine("Seated pet above sofa after release: "+follows);
                        ok&=follows;
                        b.Hide(); studio.Sofa=false;
                    }
                    else {
                        rival.Show();
                        studio.Auto=false;
                        rider.pet.Area=rival.pet.Area=area;
                        rider.pet.Home(); rival.pet.Home();
                        ok&=rider.pet.StartSpar(rival.pet);
                        round.Start();
                        timer.Interval=100;
                    }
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
