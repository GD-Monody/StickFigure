using System;
using System.Drawing;
using System.Drawing.Imaging;

namespace LittleCoal
{
    static class SparChecks
    {
        static readonly Rectangle screen=new Rectangle(0,0,1200,600);
        static readonly Point far=new Point(-5000,-5000);
        static void Check(bool pass,string name)
        {
            if(!pass) { Console.Error.WriteLine("FAIL "+name); throw new Exception(name); }
            Console.WriteLine("OK  spar: "+name);
        }

        static void Advance(Pet a,Pet b,int ticks)
        {
            for(int i=0;i<ticks;i++)
            {
                a.Step(.01,far);
                b.Step(.01,far);
                a.Meet(b);
            }
        }
        static V World(Pet p,V v) { return new V(p.X+v.X*p.Scale*p.Facing,p.Y+v.Y*p.Scale); }
        public static void Run()
        {
            foreach(double scale in new[]{.75,1,1.5,2.175})
            {
                var a=new Pet(screen,scale,7,2);
                var b=new Pet(screen,scale,11,0);
                a.X=850; b.X=350;
                Check(a.StartSpar(b) && !b.CanSpar(a),"reserve pair at "+scale);
                int contacts=0;
                for(int i=0;i<1800 && a.Partner!=null;i++)
                {
                    Advance(a,b,1);
                    if(a.Action!=Act.Spar || b.Action!=Act.Spar) continue;
                    double t=a.RoundTime;
                    Pose pa=Drawing.Sample(a),pb=Drawing.Sample(b);
                    if(Math.Abs(t-b.RoundTime)>.001 || a.Facing!=-b.Facing) throw new Exception("out of sync");
                    foreach(Pose s in new[]{pa,pb})
                        if(s.LeftFoot.Y>0 || s.RightFoot.Y>0 || s.LeftKnee.Y>-2.79 || s.RightKnee.Y>-2.79 || s.Head.Y<-135 ||
                           double.IsNaN(s.Head.X)) throw new Exception("invalid spar pose");
                    foreach(double hit in new[]{.69,1.1,4.15,5.4})
                    {
                        if(Math.Abs(t-hit)>.004) continue;
                        V first=World(a,hit==1.1?pa.LeftHand:pa.RightHand);
                        V second=World(b,hit==4.15?pb.RightFoot:pb.RightHand);
                        if((first-second).Length>.01) throw new Exception("missed contact "+hit);
                        contacts++;
                    }
                }
                Check(contacts==4 && a.Partner==null && b.Partner==null && a.Y==screen.Bottom && b.Y==screen.Bottom,
                    "two punches, flying kick, fist bump and release at "+scale);
            }
            var red=new Pet(screen,1,12,0);
            var blue=new Pet(screen,1,15,3);
            red.X=190; blue.X=250;
            red.StartSpar(blue);
            Advance(red,blue,55);
            double frozen=red.RoundTime;
            for(int i=0;i<100;i++) red.Step(.01,far);
            Check(Math.Abs(red.RoundTime-frozen)<=.011,"paused partner freezes both poses within one tick");
            blue.Grab();
            Check(red.Partner==null && red.Action==Act.Idle && blue.Action==Act.Held,"drag releases partner");
            blue.Home();
            red.StartSpar(blue);
            blue.Command(Act.Wave);
            Check(red.Partner==null && blue.Action==Act.Wave,"cancel while approaching");
            red.StartSpar(blue);
            blue.Scale=1.5;
            Advance(red,blue,1);
            Check(red.Partner==null && blue.Partner==null,"scale change safely ends round");
            var studio=new Studio(screen,1,92);
            red.Room=blue.Room=studio;
            var host=new WindowFrame(new IntPtr(71),new Rectangle(450,160,580,300),true);
            blue.Grab(); blue.X=690; blue.Y=400;
            blue.SetLedges(WindowMap.Visible(new[]{host},screen,1),new[]{host});
            blue.ReleaseInside(new Point(690,380));
            Check(blue.InWindow && red.StartSpar(blue),"call a partner out of a window");
            int touches=0;
            for(int i=0;i<1600 && red.Partner!=null;i++)
            {
                Advance(red,blue,1);
                if(red.RoundTime<.69 || red.RoundTime>.72) continue;
                if((World(red,Drawing.Sample(red).RightHand)-World(blue,Drawing.Sample(blue).RightHand)).Length<.01)
                    touches++;
            }
            Check(touches>0 && !blue.InWindow && red.Partner==null,"different sizes meet at the same contact point");
            red.Command(Act.Combo);
            bool high=false,sweep=false,flying=false;
            for(int i=0;i<512;i++)
            {
                red.Step(.01,far);
                var pose=Drawing.Sample(red);
                high|=pose.RightFoot.X>44 && pose.RightFoot.Y<-63;
                sweep|=pose.RightFoot.X>45 && pose.RightFoot.Y>-12 && pose.LeftHand.Y>-5;
                flying|=pose.LeftFoot.Y<-32 && pose.RightFoot.X>40;
            }
            Check(high && sweep && flying && red.Action==Act.Idle,"solo combo finishes after high, sweep and flying kicks");
            blue.Scale=1;
            studio.Time=150;
            for(int i=0;i<50 && red.Partner==null;i++)
            {
                red=new Pet(screen,1,i,0){Room=studio,X=700};
                blue=new Pet(screen,1,19,3){Room=studio,X=755};
                red.Command(Act.Walk); blue.Command(Act.Idle); red.VX=100;
                red.Meet(blue);
            }
            Check(red.Partner==blue && studio.NextSpar>studio.Time,"spontaneous sparring has a shared cooldown");
            red.EndSpar();
            studio.AutoSpar=false;
            studio.Time=300;
            red.Time=blue.Time=12;
            red.Command(Act.Walk); blue.Command(Act.Idle); red.VX=100;
            red.Meet(blue);
            Check(red.Action==Act.HighFive && blue.Action==Act.HighFive,"disabled sparring preserves normal greetings");
        }

        static void DrawPair(Graphics g,Pet a,Pet b,int width,int height,float zoom)
        {
            g.Clear(Color.FromArgb(18,28,50));
            float y=height-9*zoom;
            using(var floor=new SolidBrush(Color.FromArgb(39,55,82)))
                g.FillRectangle(floor,0,y,width,height-y);
            using(var pen=new Pen(Color.FromArgb(92,121,157),1.5f))
                g.DrawLine(pen,0,y,width,y);
            foreach(var p in new[]{a,b})
                Drawing.Draw(g,p,width/2+(float)(p.X-600)*zoom,y,zoom);
        }
        public static void Preview(string encoder)
        {
            var a=new Pet(screen,1,18,2);
            var b=new Pet(screen,1,35,3);
            a.X=530; b.X=670;
            a.StartSpar(b);
            a.SweepFirst=b.SweepFirst=false;
            using(var sheet=new Bitmap(1440,1080))
            using(var grid=Graphics.FromImage(sheet))
            using(var cell=new Bitmap(288,270))
            using(var cg=Graphics.FromImage(cell))
            {
                double[] samples={.3,.52,.69,.92,1.11,1.74,1.93,2.07,2.81,2.99,3.27,3.73,3.95,4.15,4.31,4.48,4.66,5,5.42,5.8};
                int at=0;
                MotionChecks.Encode(encoder,"sparring.gif",656,424,202,delegate(Graphics g,int frame) {
                    for(int i=0;i<4;i++) { a.Step(1.0/120,far); b.Step(1.0/120,far); }
                    DrawPair(g,a,b,656,424,2.95f);
                    if(at<samples.Length && a.RoundTime>=samples[at])
                    {
                        DrawPair(cg,a,b,288,270,1.8f);
                        grid.DrawImageUnscaled(cell,at%5*288,at/5*270);
                        at++;
                    }
                });
                sheet.Save("tests/_spar.png",ImageFormat.Png);
            }
        }
    }
}
