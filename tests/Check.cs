using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;

namespace LittleCoal
{
    static class Check
    {
        static Rectangle area=new Rectangle(0,0,1800,1000);
        static void Require(bool ok,string name)
        {
            if (!ok) throw new Exception(name);
            Console.WriteLine("OK  "+name);
        }
        static void Advance(Pet pet,int ticks,Point mouse)
        {
            for (int i=0;i<ticks;i++) pet.Step(.01,mouse);
        }
        static void Preview()
        {
            Act[] poses={Act.Idle,Act.Wave,Act.Walk,Act.Jump,Act.Snack,Act.Sleep};
            using (Bitmap b=new Bitmap(1140,310))
            using (Graphics g=Graphics.FromImage(b))
            {
                g.Clear(Color.FromArgb(245,243,233));
                g.FillRectangle(Brushes.MidnightBlue,570,0,570,310);
                for(int i=0;i<poses.Length;i++)
                {
                    Pet p=new Pet(area,1,5);
                    p.Command(poses[i]);
                    p.Facing=1;
                    p.Time=p.Age=i==1?.57:1.6;
                    if(i==2) p.Phase=.36;
                    if(i==5) p.Seated=1;
                    if(i==4) p.Age=.85;
                    if(i==1) p.Heart=1;
                    Drawing.Draw(g,p,i==5?1019:95+i*190,i==3?214:265,1.9f);
                }
                b.Save("preview.png",ImageFormat.Png);
            }
        }
        static void CheckFive()
        {
            using (var closeup=new Bitmap(396,569))
            using (var canvas=Graphics.FromImage(closeup))
            {
                var orange=new Pet(area,1,1,2);
                const float scale=194f/33.5f;
                float x=288-64*.26f*scale;
                float y=148+(274*.26f-.85f*(float)Math.Sin(2*1.37*3))*scale;
                canvas.Clear(Color.Black);
                Drawing.Draw(canvas,orange,x,y,scale);
                Require(closeup.GetPixel(227,68).R>230 && closeup.GetPixel(363,207).R<50 &&
                    closeup.GetPixel(240,97).R<50 && closeup.GetPixel(339,185).R<50 &&
                    closeup.GetPixel(243,193).R<50,
                    "hand-drawn outer and inner contours");
                closeup.Save("tests/orange.png",ImageFormat.Png);
                foreach(int facing in new int[] {-1,1})
                {
                    orange.Facing=facing;
                    orange.Command(Act.Wave);
                    for (int i=0;i<18;i++)
                    {
                        orange.Age=i*.1;
                        orange.Time=orange.BlendStart+orange.Age;
                        canvas.Clear(Color.Transparent);
                        Drawing.Draw(canvas,orange,198,450,4);
                        if(closeup.GetPixel(198+facing*8,94).A!=0)
                            throw new Exception("obstructed head opening");
                    }
                }
                Console.WriteLine("OK  waving in both directions");
            }
            Pet[] team=new Pet[5];
            using (var b=new Bitmap(1044,531))
            using (var g=Graphics.FromImage(b))
            {
                g.Clear(Color.Transparent);
                for(int i=0;i<5;i++)
                {
                    Pet p=team[i]=new Pet(new Rectangle(0,0,1044,475),1/.26,100+i,i);
                    Drawing.Draw(g,p,(float)p.X,(float)p.Y,(float)p.Scale);
                }
                Require(b.GetPixel(586,201).A==0 && b.GetPixel(586,147).R>240,"orange ring has transparent center");
                Require(b.GetPixel(130,138).R==220 && b.GetPixel(276,140).G==183 &&
                    b.GetPixel(786,222).B==255 && b.GetPixel(904,190).G==198,"reference colors");
                using (var result=new Bitmap(b.Width,b.Height))
                using (var canvas=Graphics.FromImage(result))
                {
                    canvas.Clear(Color.Black);
                    canvas.DrawImageUnscaled(b,0,0);
                    result.Save("five.png",ImageFormat.Png);
                }
                g.Clear(Color.FromArgb(36,39,47));
                for(int i=0;i<5;i++)
                {
                    Pet p=new Pet(area,1,5,i);
                    p.Command(new Act[]{Act.Jump,Act.Wave,Act.Walk,Act.Snack,Act.Sleep}[i]);
                    if(i==0) Advance(p,46,Point.Empty);
                    else p.Age=p.Time=.68;
                    p.Phase=.6;
                    if(i==4) p.Seated=1;
                    Drawing.Draw(g,p,115+i*181,i==0?350:440,3.15f);
                }
                b.Save("tests/actions.png",ImageFormat.Png);
            }
            Pet a1=new Pet(area,1,1,0),a2=new Pet(area,1,2,1);
            a1.X=500; a2.X=554;
            a1.Command(Act.Walk); a2.Command(Act.Idle);
            a1.VX=92;
            a1.Meet(a2);
            Require(a1.Action==Act.HighFive && a2.Action==Act.HighFive && a1.Facing!=a2.Facing,"paired high five");
            Advance(a1,160,Point.Empty); Advance(a2,160,Point.Empty);
            Require(a2.X-a1.X>100,"part after greeting");
            foreach(Pet pet in team) pet.Home();
            for(int i=0;i<6000;i++)
                foreach(Pet pet in team)
                {
                    pet.Step(.01,Point.Empty);
                    foreach(Pet friend in team) if(friend!=pet) pet.Meet(friend);
                    if(double.IsNaN(pet.X) || pet.X<pet.Left || pet.X>pet.Right) throw new Exception("group bounds");
                }
            Require(Array.TrueForAll(team,p=>p.Action!=Act.Lineup),"five independent simulations");
        }
        [STAThread]
        static void Main(string[] args)
        {
            UiMap.Enabled=false;
            if(args.Length==2 && args[1]=="--animals") {LifeChecks.AnimalPreview(args[0]);return;}
            if(args.Length==1 && args[0]=="--home") {LifeChecks.Preview();return;}
            using (var tray=Desktop.MakeIcon(true))
            using (var image=tray.ToBitmap())
            {
                Require(tray.Size==SystemInformation.SmallIconSize,"tray icon at system size");
                Require(image.GetPixel(0,0).A<30 && image.GetPixel(image.Width/2,image.Height/2).A==255,
                        "tray icon transparency");
            }
            Pet p=new Pet(area,1,43);
            Rectangle ledge = new Rectangle(200,450,800,430);
            p.SetLedges(new[]{new Ledge(new IntPtr(1),ledge,ledge.Left,ledge.Right)});
            p.Grab();
            p.X=550; p.Y=200;
            p.Release(0,0);
            Advance(p,80,Point.Empty);
            Require(p.OnShelf && p.Y==450,"land on window");
            p.Command(Act.Flip);
            Advance(p,110,Point.Empty);
            Require(p.OnShelf && p.Y==450,"flip returns to ledge");
            p.SetLedges(new Ledge[0]);
            Advance(p,122,Point.Empty);
            Require(!p.OnShelf && p.Y==1000,"fall to taskbar when ledge disappears");
            p.Follow=true;
            Advance(p,500,new Point(1150,991));
            Require(Math.Abs(p.X-1150)<67,"follow and leave cursor space");
            p.Command(Act.Sleep);
            Advance(p,3000,Point.Empty);
            Require(p.Action==Act.Sleep,"sleep until woken");
            p.Pat();
            Require(p.Heart>0 && p.Action==Act.Wave && !p.Rest,"wake and wave");
            p.Command(Act.Snack);
            Advance(p,207,Point.Empty);
            Require(p.Action==Act.Snack && p.Heart>1,"cookie");
            p.Home();
            Random random=new Random(160);
            int walked=0;
            for(int i=0;i<20000;i++)
            {
                if (i%1300==0) { p.Grab(); p.Y=170; p.Release(random.Next(-800,800),-578); }
                p.Step(.01,new Point(0,0));
                if (p.Action==Act.Walk) walked++;
                if (p.X<p.Left-.1 || p.X>p.Right+.1 || p.Y<80 || p.Y>area.Bottom) throw new Exception("bounds");
            }
            Require(walked>0,"roaming, toss and edge collisions");
            Preview();
            CheckFive();
            MotionChecks.Run();
            WindowChecks.Run();
            InsideChecks.Run();
            UiChecks.Run();
            ClimbChecks.Run();
            StudioChecks.Run();
            CreativeChecks.Run();
            SparChecks.Run();
            LifeChecks.Run();
            Require(!UiMap.AllowControls("哔哩哔哩") && !UiMap.AllowControls("BiLiBiLi.exe") &&
                !UiMap.AllowControls(null) && UiMap.AllowControls("CalculatorApp"),"Bilibili is geometry-only before UI Automation");
            if(args.Length==2 && args[1]=="--spar") { SparChecks.Preview(args[0]); return; }
            if (args.Length>0)
            {
                try { MotionChecks.Preview(args[0]); WindowChecks.Preview(args[0]); StudioChecks.Preview(args[0]); InsideChecks.Preview(args[0]); ClimbChecks.Preview(args[0]); CreativeChecks.Preview(args[0]); }
                catch(Exception ex)
                {
                    Console.Error.WriteLine(ex.GetType().Name+" "+ex.Message+" "+ex.StackTrace);
                    Environment.ExitCode=1;
                }
            }
            using (var layer=new Layer(1.5)) { }
            Console.WriteLine("Preview ready");
        }
    }
}
