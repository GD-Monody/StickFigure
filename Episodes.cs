using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace LittleCoal
{
    // Timelines are sampled by elapsed seconds, never by frame count. All props
    // and actors use the same stage coordinates in the house and on the desktop.
    sealed class Episodes
    {
        readonly Pet[] cast=new Pet[5];
        static readonly double[] lengths={29,14,15,12,9,16};
        internal static double Length(int id) {return lengths[id];}
        double now;
        const int floor=496;
        public Episodes()
        {
            for(int i=0;i<5;i++) cast[i]=new Pet(new Rectangle(0,0,820,506),1,31+i,i);
        }
        static double F(double t,double start,double end)
        {
            double u=Pet.Limit((t-start)/(end-start),0,1);
            return u*u*(3-2*u);
        }
        static double Beat(double t,double start,double end)
        {
            return F(t,start,start+.45)*(1-F(t,end-.45,end));
        }
        static double Arc(double t) {return 4*t*(1-t);}
        static readonly Color charcoal=Color.FromArgb(39,40,44);
        static void Door(Graphics g,int x,int y,int w,int h,double open,bool pair)
        {
            using(var frame=new Pen(charcoal,2.4f))
            using(var trim=new Pen(charcoal,1.35f))
            {
                g.FillRectangle(Brushes.White,x,y,w,h);
                if(open>0) g.FillRectangle(Brushes.DarkSlateGray,x+1,y+1,w-2,h-2);
                for(int i=0;i<(pair?2:1);i++)
                {
                    var state=g.Save();
                    g.TranslateTransform(i==0 && pair ? x:x+w,y);
                    g.ScaleTransform((i==0 && pair?1:-1)*(float)(1-.88*open),1);
                    int a=pair?w/2:w;
                    g.FillRectangle(Brushes.White,0,0,a,h);
                    g.DrawRectangle(trim,0,0,a,h);
                    g.DrawRectangle(trim,10,11,a-20,h*.37f);
                    g.DrawLine(frame,a-10,h*.51f,a-10,h*.65f);
                    g.Restore(state);
                }
                g.DrawRectangle(frame,x,y,w,h);
            }
        }
        static void Interior(Graphics g,double t)
        {
            using(var pen=new Pen(charcoal,1.35f))
            {
                g.DrawRectangle(pen,107,10,9,486);
                g.DrawRectangle(pen,502,231,7,265);
                g.DrawRectangle(pen,169,193,84,53);
                g.DrawLine(pen,180,496,469,218);
                g.DrawLine(pen,184,10,403,229);
                for(int i=0;i<12;i++)
                {
                    int x=144+i*22, y=floor-i*21;
                    g.DrawLine(pen,x,y,x,y-21); g.DrawLine(pen,x,y-21,x+22,y-21);
                    int a=241+17*i,b=10+18*i;
                    g.DrawLine(pen,a,b,a,b+18); g.DrawLine(pen,a,b+18,a+17,b+18);
                }
                g.DrawRectangle(pen,408,226,124,18);
                g.FillRectangle(Brushes.White,10,244,800,12);
                g.DrawRectangle(pen,9,244,802,12);
            }
            Door(g,573,62,180,182,Beat(t,8.8,12.6),true);
            Door(g,680,280,98,216,Beat(t,21.6,25.5),false);
        }
        Pet Actor(Graphics g,int m,Act act,double x,double y,int facing,double age,
            double travel=0,bool run=false,float scale=1)
        {
            var p=cast[m];
            p.Cue(act,now,age,facing,travel/scale,run);
            p.X=x; p.Y=y;
            Drawing.Draw(g,p,(float)x,(float)y,scale);
            return p;
        }
        void Home(Graphics g,double t)
        {
            Actor(g,0,Act.Hobby,65,floor,1,t%6.4);
            Actor(g,1,Act.Hobby,67,244,1,t%6.4);
            Actor(g,3,Act.Hobby,573,floor,1,t%6.4);
            Actor(g,4,t%12<6?Act.Hobby:Act.Think,533,244,-1,t%6);
            // Each footfall advances one stair. The last step leads directly to
            // the landing; upstairs and downstairs exits share the same door.
            if(t<5.4 || t>=13 && t<18.4)
            {
                bool up=t<5.4;
                double step=(up?t:18.4-t)*12/5.4;
                double height=Math.Floor(step)+F(step%1,.08,.91);
                Actor(g,2,Act.Walk,133+22*step,496-21*height,up?1:-1,.8+t,
                    32*(up?step:12-step));
            }
            else if(t<13)
            {
                double u=F(t,5.4,9.9)-F(t,11.1,13);
                if(t<10 || t>11)
                    Actor(g,2,Act.Walk,397+266*u,244,t<10?1:-1,1+t,266*(t<10?u:1-u));
            }
            else
            {
                double u=F(t,18.4,22.6);
                if(t<22.6) Actor(g,2,Act.Walk,133+596*u,floor,1,t,596*u,true);
                else if(t>=24.6) {
                    double back=596*F(t,24.6,28.6);
                    Actor(g,2,Act.Walk,729-back,floor,-1,t-24.6,back,true);
                }
            }
        }
        void Prank(Graphics g,double t)
        {
            double lever=F(t,2.25,2.53), launch=F(t,2.53,2.75)*(1-F(t,2.86,3.32));
            double flight=Pet.Limit((t-2.53)/1.42,0,1);
            if(t<7)
            {
                Decor.Tile(g,Block.Stone,245,464,32);
                if(lever>.5) Decor.Tile(g,Block.LitLamp,285,464,32);
                else Decor.Sprite(g,MinecraftArt.LampOff,285,464,32);
                using(var wire=new Pen(lever>.5?Color.Red:Color.Maroon,4))
                    g.DrawLine(wire,275,491,345,491);
                using(var stick=new Pen(charcoal,6))
                    g.DrawLine(stick,261,463,(float)(245+31*lever),436);
                g.FillRectangle(Brushes.SlateGray,366,472-(float)launch*53,18,24+(float)launch*53);
                g.FillRectangle(Brushes.Sienna,335,469-(float)launch*53,80,10);
            }
            double chase=F(t,5.1,7.7)-F(t,7.7,10.2);
            double red=212+337*chase+85*F(t,9.5,10.7);
            double yellow=375+165*flight+134*chase-106*F(t,9.5,10.7);
            bool running=t>=5.1 && t<10.4;
            int dir=t<7.7?1:-1;
            if(t>2.1 && t<2.66) cast[0].Grip=new V(245+31*lever-red,-60);
            Actor(g,0,running?Act.Walk:t<1.9?Act.Scratch:t<3?Act.Point:t<5.1?Act.Clap:Act.Bow,
                red,floor,running?dir:1,t<3?t%1.9:t<5?(t-3)%2.1:running?1:(t-10.4)%2.2,red,true);
            var spin=g.Save();
            double y=floor-27*(1-flight)-164*Arc(flight);
            g.TranslateTransform((float)yellow,(float)y-48);
            g.RotateTransform((float)(360*F(flight,.06,.91)));
            g.TranslateTransform(0,48);
            Actor(g,4,t<2.53?Act.Think:t<3.96?Act.Fall:t<5.1?Act.BalancePose:running?Act.Walk:Act.Bow,
                0,0,running?dir:-1,t<4?t:t<5.1?t-4:t<10.4?1:(t-10.4)%2.2,yellow,true);
            g.Restore(spin);
            Actor(g,1,t>2.6?Act.Clap:Act.Look,68,floor,1,(t+.36)%2.1);
            Actor(g,3,t>2.6?Act.Cheer:Act.Look,752,floor,-1,t%2.4);
            double x=142+221*F(t,7,10.3);
            Actor(g,2,t<5.7?Act.Sleep:t<7?Act.Yawn:t<10.3?Act.Walk:t<12.5?Act.Wave:Act.Think,
                x,floor,1,t<7?t%5.7:t<10.3?t-7:(t-10.3)%2.2,x-142);
        }
        static PointF Hand(Pet p)
        {
            V hand=Drawing.Sample(p).RightHand;
            return new PointF((float)(p.X+p.Facing*hand.X),(float)(p.Y+hand.Y));
        }
        void Dojo(Graphics g,double t,bool indoors)
        {
            for(int i=0;i<3;i++)
            {
                int m=i==0?2:i==1?3:4;
                Actor(g,m,t<2?Act.Look:t<12?Act.Clap:Act.Cheer,i==2?728:78+84*i,
                    indoors?244:floor,i<2?1:-1,(t+.24*i)%2.1);
            }
            if(t<4.35)
            {
                cast[0].Attacker=true;cast[1].Attacker=false;
                cast[0].StageClock=cast[1].StageClock=t;
                Actor(g,0,Act.Spar,380,floor,1,t);
                Actor(g,1,Act.Spar,440,floor,-1,t);
                return;
            }
            double u=Pet.Limit((t-4.35)/.55,0,1);
            double roll=Pet.Limit((t-4.90)/1.38,0,1);
            double dodge=F(t,7.3,7.98)-F(t,8.44,9.2);
            double rejoin=F(t,9.25,11);
            double pivot=F(t,11.15,11.58);
            double release=Pet.Limit((t-11.58)/.69,0,1);
            double x=380-44*u-Drawing.RollTravel(roll)+256*rejoin;
            double y=floor-21*Arc(u)-84*dodge;
            if(t>=7.3 && t<=9.2)
            {
                g.FillRectangle(Brushes.SlateGray,177,412,105,8);
                g.FillRectangle(Brushes.Gainsboro,177,420,105,76);
                g.FillRectangle(Brushes.White,181,425,97,71);
            }
            var flip=g.Save();
            // Both hands meet at (457,436). Rotate about the grip until release,
            // then move the pivot along a ballistic arc and unroll on landing.
            if(t>=10.97 && t<11.58)
            {
                cast[0].Grip=new V(25,-60);
                cast[1].Grip=new V(26-36*pivot,-60-18*pivot);
            }
            g.TranslateTransform((float)(x-25-36*pivot-180*release),(float)(y-60-18*pivot*(1-release)-42*Arc(release)));
            g.RotateTransform((float)(-150*pivot-210*release));
            g.TranslateTransform(25,60);
            var red=Actor(g,0,t<4.90?Act.Fall:t<6.28?Act.Roll:t<7.3?Act.Point:
                t<9.25?Act.BalancePose:t<10.97?Act.Walk:t<11.58?Act.Idle:t<12.27?Act.Fall:Act.Bow,
                0,0,t<6.28 || t>=10.97 && t<12.27?-1:1,t<6.28?t-4.90:t<9.25?t-6.28:t<11?t-9.25:t-12.27,256*rejoin,true);
            red.X=x;red.Y=y;
            g.Restore(flip);
            double gx=440+96*F(t,5.8,7)-105*rejoin;
            var green=Actor(g,1,t<5.8?Act.BalancePose:t<7?Act.Walk:t<9.25?Act.Point:
                t<10.9?Act.Think:t<11.58?Act.Idle:t<12.27?Act.BalancePose:Act.Bow,gx,floor,t<10.85?-1:t<11.58?1:-1,
                t<7?t%2:t<9.25?.8:t<12.27?t-9.25:t-12.27,gx-440);
            if(t>=6.28 && t<10.85)
            {
                var r=Hand(red);var a=Hand(green);
                using(var bow=new Pen(Color.SaddleBrown,4))
                using(var iron=new Pen(Color.SlateGray,4))
                {
                    var state=g.Save();
                    g.TranslateTransform(a.X,a.Y);
                    g.RotateTransform(-45);
                    Decor.Sprite(g,MinecraftArt.Bow,-11,-11,48);
                    g.Restore(state);
                    if(t>=7.34 && t<8.14) {
                        float arrow=a.X-(float)((t-7.34)*620);
                        g.DrawLine(bow,arrow,435,arrow+38,435);
                        g.FillPolygon(Brushes.DarkSlateGray,new[]{new PointF(arrow,435),new PointF(arrow+9,430),new PointF(arrow+9,440)});
                    }
                    g.FillRectangle(Brushes.Sienna,r.X-39,r.Y-9,22,38);
                    g.DrawRectangle(iron,r.X-39,r.Y-9,22,38);
                    Decor.Sprite(g,MinecraftArt.Sword,(int)r.X-10,(int)r.Y-42,52);
                }
            }
        }
        void Dinner(Graphics g,double t)
        {
            Actor(g,3,t<5?Act.Hobby:Act.Snack,395,floor,1,t<5?t:(t-5)%2.6);
            int[] guests={0,1,2,4};
            for(int i=0;i<4;i++)
            {
                double serve=F(t,3+i*.62,4+i*.62);
                int x=i<2?97+138*i:562+(i-2)*140;
                Actor(g,guests[i],serve<1?Act.Cheer:Act.Snack,x,floor,i<2?1:-1,
                    serve<1?t%2.4:(t-4-i*.62)%2.6);
                if(serve>0 && serve<1) Decor.Tile(g,Block.Cookie,(int)(425+(x-425)*serve),420-(int)(100*Arc(serve)),22);
            }
        }
        void Train(Graphics g,double t,float width)
        {
            float left=410-width/2;
            var rails=g.Save();
            g.InterpolationMode=InterpolationMode.NearestNeighbor;
            g.PixelOffsetMode=PixelOffsetMode.Half;
            // Project one iron strip and four sleepers per 16 texels along the track.
            if(MinecraftArt.Rail!=null)
            {
                g.TranslateTransform(left,496); g.RotateTransform(-90);
                for(int i=0;i<width;i+=64)
                    g.DrawImage(MinecraftArt.Rail,new Rectangle(0,i,16,64),1,0,4,16,GraphicsUnit.Pixel);
            }
            g.Restore(rails);
            for(int i=0;i<5;i++)
            {
                double x=left-62+(width+560)*t/9-105*i;
                int a=(int)Math.Round(x);
                Actor(g,i,i%2==0?Act.Wave:Act.Cheer,a,477-Math.Abs(Math.Sin(t*10+i))*2,1,(t+i*.24)%2);
                Minecart(g,a,484);
            }
        }
        internal static void Minecart(Graphics g,int center,int bottom)
        {
            Bitmap atlas=MinecraftArt.Minecart;
            if(atlas==null) {Decor.Sprite(g,MinecraftArt.CartItem,center-48,bottom-90,96); return;}
            // The 16x8x2 wall unwraps as end, inside, end, outside.
            // The long exterior face starts at u=20, not u=2.
            var save=g.Save();
            g.InterpolationMode=InterpolationMode.NearestNeighbor;
            g.PixelOffsetMode=PixelOffsetMode.Half;
            int x=center-50, y=bottom-50;
            g.DrawImage(atlas,new Rectangle(x,y,10,40),0,2,2,8,GraphicsUnit.Pixel);
            g.DrawImage(atlas,new Rectangle(x+10,y,80,40),20,2,16,8,GraphicsUnit.Pixel);
            g.DrawImage(atlas,new Rectangle(x+90,y,10,40),18,2,2,8,GraphicsUnit.Pixel);
            g.DrawImage(atlas,new Rectangle(x,y+40,100,10),2,10,20,2,GraphicsUnit.Pixel);
            g.Restore(save);
        }
        void Cinema(Graphics g,double t)
        {
            var save=g.Save();
            g.TranslateTransform(133,496); g.ScaleTransform(1.18f,1.18f);
            Drawing.Couch(g);
            for(int i=0;i<5;i++) Actor(g,i,Act.Lounge,38+59*i,0,1,t+1);
            g.Restore(save);
            g.FillRectangle(Brushes.Black,580,339,186,111);
            g.FillRectangle(Brushes.MidnightBlue,586,345,174,99);
            g.FillRectangle(Brushes.Black,661,450,18,46);
            g.FillEllipse(Brushes.Gold,706,360,26,26);
            for(int i=0;i<7;i++) {
                float x=586+(float)((i*29+174-t*6)%174);
                g.FillEllipse(Brushes.White,x,350+i%3*12,2,2);
            }
            g.FillPolygon(Brushes.Teal,new[]{new Point(586,444),new Point(651,386),new Point(715,444)});
            g.FillPolygon(Brushes.DarkCyan,new[]{new Point(642,444),new Point(718,395),new Point(760,444)});
        }
        public void Draw(Graphics g,int id,double seconds,bool indoors,float width)
        {
            now=seconds;
            foreach(var actor in cast) actor.Grip=null;
            double t=seconds%Length(id);
            g.SmoothingMode=SmoothingMode.AntiAlias;
            if(indoors) Interior(g,id==0?t:0);
            switch(id)
            {
                case 0: Home(g,t);break;
                case 1: Prank(g,t);break;
                case 2: Dojo(g,t,indoors);break;
                case 3: Dinner(g,t);break;
                case 4: Train(g,t,width);break;
                case 5: Cinema(g,t);break;
            }
        }
    }
}
