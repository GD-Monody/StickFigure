using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;

namespace LittleCoal
{
    static class MotionChecks
    {
        static readonly Point Far=new Point(5000,1000);
        static void Check(bool condition,string name)
        {
            if(!condition) throw new Exception(name);
            Console.WriteLine("OK  "+name);
        }
        static Pet Actor(int m,double x,double size)
        {
            var p=new Pet(new Rectangle(0,0,960,316),size,68+m,m);
            p.Command(Act.Idle);
            p.BlendTime=0;
            p.X=x;
            return p;
        }
        static void Advance(Pet p,int ticks)
        {
            for(int j=0;j<ticks;j++) p.Step(.01,Far);
        }

        public static void Run()
        {
            var p=Actor(2,90,1);
            p.WalkTo(460,8);
            Advance(p,5);
            Check(p.VX>0 && p.VX<60,"gradual acceleration");
            Advance(p,40);
            double slip=0;
            for(int i=0;i<350;i++)
            {
                var old=Drawing.Sample(p);
                double x=p.X;
                p.Step(.01,Far);
                var now=Drawing.Sample(p);
                if(old.RightFoot.Y==-2.75 && now.RightFoot.Y==-2.75)
                    slip=Math.Max(slip,Math.Abs((now.RightFoot.X+p.X)-(old.RightFoot.X+x)));
                if(old.LeftFoot.Y==-2.75 && now.LeftFoot.Y==-2.75)
                    slip=Math.Max(slip,Math.Abs((now.LeftFoot.X+p.X)-(old.LeftFoot.X+x)));
            }
            Check(slip<.001,"no sliding in steady planted steps");
            Advance(p,90);
            Check(Math.Abs(p.X-460)<2 && p.VX==0,"brake at destination");
            p.Command(Act.Flip);
            Advance(p,13);
            Check(Drawing.Sample(p).Hip.Y>-35 && p.Y==316,"grounded anticipation");
            Advance(p,48);
            double y=p.Y;
            p.Command(Act.Snack);
            Check(p.Y==y && p.Air,"airborne command does not teleport");
            Advance(p,100);
            Check(p.Y==316 && p.Action==Act.Snack,"command resumes after landing");
            var red=Actor(0,150,1);
            var green=Actor(1,204,1);
            red.WalkTo(260,2);
            red.VX=30;
            red.Meet(green);
            Advance(red,44); Advance(green,44);
            var a=Drawing.Sample(red).RightHand;
            var b=Drawing.Sample(green).RightHand;
            Check(Math.Abs(a.X+red.X-green.X+b.X)<.1 && Math.Abs(a.Y-b.Y)<.1,"palms meet");
            Check(Drawing.Foot(.83,48,true).Y<-2.75 && Drawing.Foot(1.83,48,true).Y<-2.75,
                "both feet leave the ground in a running stride");
            var runner=Actor(0,123,1);
            runner.Follow=true;
            Advance(runner,80);
            double speed=runner.VX;
            for(int j=0;j<65;j++)
            {
                runner.Step(.01,new Point(-300,270));
                if(Math.Abs(runner.VX-speed)>10.51) throw new Exception("instant reversal");
                speed=runner.VX;
            }
            Check(runner.Facing==-1 && speed<0,"slow down before changing direction");
            using(var bmap=new Bitmap(210,210))
            using(var canvas=Graphics.FromImage(bmap))
            {
                for(int m=0;m<5;m++)
                {
                    Pet actor=Actor(m,470,1);
                    for(int i=0;i<1800;i++)
                    {
                        if(i==20) actor.Pat();
                        if(i==137) actor.Grab();
                        if(i==160) { actor.Y=112; actor.Release(-280,-100); }
                        if(i==260) actor.Command(Act.Flip);
                        if(i==400) actor.Command(Act.Stretch);
                        if(i==500) actor.Command(Act.Snack);
                        Advance(actor,3);
                        canvas.Clear(Color.Transparent);
                        Drawing.Draw(canvas,actor,105,154,1);
                    }
                }
                Check(true,"9,000 frames of mixed actions");
            }
            using(var bmap=new Bitmap(240,240))
            using(var canvas=Graphics.FromImage(bmap))
            {
                Act[] extras={Act.Yawn,Act.Think,Act.Dance,Act.Clap};
                for(int m=0;m<5;m++)
                    foreach(Act act in extras)
                    {
                        Pet actor=Actor(m,130,1);
                        actor.Command(act);
                        for(int i=0;i<260;i++)
                        {
                            Advance(actor,1);
                            canvas.Clear(Color.Transparent);
                            Drawing.Draw(canvas,actor,120,154,1);
                        }
                    }
                Pet reader=Actor(0,130,1);
                reader.Action=Act.Lounge;
                reader.Age=1.2;
                reader.Time=3.5;
                for(int i=0;i<100;i++)
                {
                    Advance(reader,1);
                    canvas.Clear(Color.Transparent);
                    Drawing.Draw(canvas,reader,120,154,1);
                }
                Check(true,"new actions and page turn draw cleanly");
            }
            var dancer=Actor(1,300,1);
            dancer.Command(Act.Dance);
            double low=double.MaxValue,high=double.MinValue;
            for(int i=0;i<180;i++)
            {
                Advance(dancer,1);
                double x=Drawing.Sample(dancer).Chest.X;
                low=Math.Min(low,x); high=Math.Max(high,x);
            }
            Check(high-low>3,"dance sways on the beat");
            var clapper=Actor(0,300,1);
            clapper.Command(Act.Clap);
            double gap=100;
            for(int i=0;i<70;i++)
            {
                Advance(clapper,1);
                Pose s=Drawing.Sample(clapper);
                gap=Math.Min(gap,(s.RightHand-s.LeftHand).Length);
            }
            Check(gap<5,"clap hands meet");
            var thinker=Actor(2,300,1);
            thinker.Command(Act.Think);
            Advance(thinker,60);
            Pose thought=Drawing.Sample(thinker);
            Check((thought.RightHand-thought.Head).Length<19,"think hand rests at chin");
            Check((thought.LeftHand-thought.RightArm).Length<4 && Math.Abs(thought.LeftHand.Y-thought.LeftArm.Y)<1 && thought.LeftHand.X-thought.LeftArm.X>10,"think forearm folds level across the belly");
            Check(thought.LeftArm.Y>thought.Chest.Y+10 && thought.RightHand.Y<thought.Chest.Y-5,"think arm forms the folded triangle");
            Check((thought.Head-thought.Chest).Length>19,"orange think trace keeps the stretched neck of the reference");
            var solidThinker=Actor(4,300,1);
            solidThinker.Command(Act.Think);
            Advance(solidThinker,60);
            Pose solidThought=Drawing.Sample(solidThinker);
            Check((solidThought.Head-solidThought.Chest).Length<16,"solid figures keep a short neck while thinking");
            Check((solidThought.LeftHand-solidThought.RightArm).Length<4 && solidThought.LeftArm.Y>solidThought.Chest.Y+8,"solid thinker folds the belly forearm to the other elbow");
            Check((solidThought.RightHand-solidThought.Head).Length<14,"solid thinker rests the hand at the chin");
            var yawner=Actor(4,300,1);
            yawner.Command(Act.Yawn);
            Advance(yawner,90);
            Pose gape=Drawing.Sample(yawner);
            Check((gape.RightHand-gape.Head).Length<16,"yawn hand covers mouth");
            Act[] fresh={Act.Bow,Act.Salute,Act.Scratch,Act.Cheer,Act.Point,Act.ShadowBox,Act.Kick,Act.March,Act.Cartwheel,Act.Roll,Act.Handstand,Act.LookUp};
            using(var bmap=new Bitmap(240,240))
            using(var canvas=Graphics.FromImage(bmap))
            {
                for(int i=0;i<fresh.Length;i++)
                {
                    Pet actor=Actor(i%5,130,1);
                    actor.Command(fresh[i]);
                    int ticks=(int)Math.Round(Pet.Duration(fresh[i])*100)+30;
                    for(int j=0;j<ticks;j++)
                    {
                        Advance(actor,1);
                        canvas.Clear(Color.Transparent);
                        Drawing.Draw(canvas,actor,120,154,1);
                    }
                }
                Check(true,"new expressive actions draw cleanly");
            }
            var bower=Actor(0,300,1);
            double idleHead=Drawing.Sample(bower).Head.Y;
            bower.Command(Act.Bow);
            Advance(bower,77);
            Check(Drawing.Sample(bower).Head.Y-idleHead>3,"bow lowers the head");
            var saluter=Actor(1,300,1);
            saluter.Command(Act.Salute);
            Advance(saluter,70);
            Pose salute=Drawing.Sample(saluter);
            Check((salute.RightHand-salute.Head).Length<14,"salute hand reaches the brow");
            var scratcher=Actor(4,300,1);
            scratcher.Command(Act.Scratch);
            double scratchGap=100;
            for(int j=0;j<140;j++)
            {
                Advance(scratcher,1);
                Pose sp=Drawing.Sample(scratcher);
                scratchGap=Math.Min(scratchGap,(sp.RightHand-sp.Head).Length);
            }
            Check(scratchGap<18,"scratch hand reaches the head");
            var cheerer=Actor(1,300,1);
            cheerer.Command(Act.Cheer);
            Advance(cheerer,60);
            Pose joy=Drawing.Sample(cheerer);
            Check(joy.LeftHand.Y<joy.Head.Y && joy.RightHand.Y<joy.Head.Y,"cheer raises both hands overhead");
            var pointer=Actor(3,300,1);
            pointer.Command(Act.Point);
            Advance(pointer,60);
            Pose tip=Drawing.Sample(pointer);
            Check(tip.RightHand.X-tip.Chest.X>22,"point extends an arm forward");
            var boxer=Actor(0,300,1);
            boxer.Command(Act.ShadowBox);
            double reach=0;
            for(int j=0;j<190;j++)
            {
                Advance(boxer,1);
                Pose bp=Drawing.Sample(boxer);
                reach=Math.Max(reach,bp.RightHand.X-bp.Chest.X);
            }
            Check(reach>22,"shadow boxing throws punches");
            var kicker=Actor(2,300,1);
            kicker.Command(Act.Kick);
            double top=0;
            for(int j=0;j<120;j++)
            {
                Advance(kicker,1);
                top=Math.Min(top,Drawing.Sample(kicker).RightFoot.Y);
            }
            Check(top<-30,"kick lifts the foot high");
            var marcher=Actor(4,300,1);
            marcher.Command(Act.March);
            double liftLeft=0,liftRight=0;
            for(int j=0;j<150;j++)
            {
                Advance(marcher,1);
                Pose mp=Drawing.Sample(marcher);
                liftLeft=Math.Min(liftLeft,mp.LeftFoot.Y);
                liftRight=Math.Min(liftRight,mp.RightFoot.Y);
            }
            Check(liftLeft<-14 && liftRight<-14,"march lifts both feet in turn");
            var acrobat=Actor(1,300,1);
            acrobat.Command(Act.Cartwheel);
            Advance(acrobat,65);
            Check(acrobat.Action==Act.Cartwheel && acrobat.Progress>.4,"cartwheel keeps rotating on the ground");
            var roller=Actor(3,300,1);
            roller.Command(Act.Roll);
            Advance(roller,60);
            Check(roller.Action==Act.Roll,"roll stays grounded");
            var stander=Actor(0,300,1);
            stander.Command(Act.Handstand);
            Advance(stander,140);
            Pose hand=Drawing.Sample(stander);
            Check(hand.LeftFoot.Y<-90 && hand.RightFoot.Y<-85 && hand.LeftHand.Y>-6 && hand.RightHand.Y>-6,"handstand balances upside down");
            var gazer=Actor(1,300,1);
            double idleTop=Drawing.Sample(gazer).Head.Y;
            gazer.Command(Act.LookUp);
            Advance(gazer,70);
            Pose sky=Drawing.Sample(gazer);
            Check(sky.Head.Y<idleTop-2.5,"look up raises the chin");
            Check((sky.RightHand-sky.Head).Length<16,"look up shades the eyes with a hand");
            Check((sky.Head-sky.Chest).Length<16 && sky.RightHand.Y<sky.Head.Y,"solid heads shade their brow without stretching the neck");
            using(var sheet=new Bitmap(1200,675))
            using(var g=Graphics.FromImage(sheet))
            {
                g.Clear(Color.FromArgb(30,34,44));
                for(int row=0;row<3;row++)
                {
                    p=Actor(row==0?2:row==1?0:1,70,1);
                    if(row==2) p.Command(Act.Flip);
                    else
                    {
                        p.Follow=row==1;
                        p.WalkTo(890,7);
                        Advance(p,38);
                    }
                    for(int i=0;i<10;i++)
                    {
                        float scale=row==2?.91f:1.78f;
                        Drawing.Draw(g,p,60+120*i,218+row*225-(float)(316-p.Y)*scale,scale);
                        Advance(p,row==2?14:row==1?5:8);
                    }
                }
                sheet.Save("tests/motion.png",ImageFormat.Png);
            }
        }

        static void Scene(Pet[] team,int frame)
        {
            if(frame==0)
            {
                team[0].WalkTo(390,4);
                team[1].WalkTo(120,4);
                team[2].Command(Act.Stretch);
                team[3].Command(Act.Snack);
                team[4].Command(Act.Sit);
            }
            if(frame==56) team[4].Command(Act.Wave);
            if(frame==65) team[2].Command(Act.Flip);
            if(frame==78) team[3].Command(Act.Stretch);
            if(frame==103) team[4].Command(Act.Jump);
            if(frame==115) team[0].Command(Act.Jump);
            if(frame==119) team[1].Command(Act.Wave);
            if(frame==123) team[2].Command(Act.Wave);
            if(frame==142) team[3].Command(Act.Wave);
            if(frame==156) team[4].Command(Act.Stretch);
            for(int i=0;i<4;i++)
            {
                foreach(var p in team) p.Step(1.0/120,Far);
                team[0].Meet(team[1]);
            }
        }

        public static void Preview(string encoder)
        {
            const int w=960,h=344;
            var team=new Pet[5];
            for(int i=0;i<5;i++)
            {
                team[i]=Actor(i,new int[]{60,380,540,710,885}[i],1.18);
                team[i].Facing=i%2==0 && i!=4?1:-1;
                team[i].Stay=i>=2;
            }
            using(var floor=new SolidBrush(Color.FromArgb(37,43,55)))
            using(var edge=new Pen(Color.FromArgb(80,91,106)))
                Encode(encoder,"motion.gif",w,h,195,delegate(Graphics g,int i) {
                    Scene(team,i);
                    g.Clear(Color.FromArgb(20,24,32));
                    g.FillRectangle(floor,0,316,w,28);
                    g.DrawLine(edge,0,316,w,316);
                    foreach(var pet in team)
                        Drawing.Draw(g,pet,(float)pet.X,(float)pet.Y,(float)pet.Scale);
                });
        }

        public static void Encode(string encoder,string file,int w,int h,int frames,Action<Graphics,int> render)
        {
            var options=new ProcessStartInfo(encoder,
                "-v error -y -f rawvideo -pix_fmt bgra -s "+w+"x"+h+" -r 30 -i pipe:0 "+
                "-filter_complex \"split[a][b];[a]palettegen=stats_mode=diff[p];[b][p]paletteuse=dither=none\" -loop 0 "+file);
            options.UseShellExecute=false;
            options.CreateNoWindow=true;
            options.RedirectStandardInput=true;
            using(var ff=Process.Start(options))
            using(var bitmap=new Bitmap(w,h))
            using(var g=Graphics.FromImage(bitmap))
            {
                var raw=new byte[w*h*4];
                using(Stream stdin=ff.StandardInput.BaseStream)
                {
                    for(int i=0;i<frames;i++)
                    {
                        render(g,i);
                        g.Flush();
                        var data=bitmap.LockBits(new Rectangle(0,0,w,h),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
                        Marshal.Copy(data.Scan0,raw,0,raw.Length);
                        bitmap.UnlockBits(data);
                        stdin.Write(raw,0,raw.Length);
                    }
                }
                ff.WaitForExit();
                Check(ff.ExitCode==0,"rendered animation");
            }
        }
    }
}
