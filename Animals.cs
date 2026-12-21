using System;
using System.Drawing;

namespace LittleCoal
{
    static partial class Drawing
    {
        const double Degree=Math.PI/180;
        [ThreadStatic] static AnimalRenderer animals;
        [ThreadStatic] static int animalResolution;

        static class AnimalSkins
        {
            internal static readonly AnimalRenderer.Skin Pig=MinecraftArt.Pig==null?null:new AnimalRenderer.Skin(MinecraftArt.Pig);
            internal static readonly AnimalRenderer.Skin Cat=MinecraftArt.Cat==null?null:new AnimalRenderer.Skin(MinecraftArt.Cat);
        }

        // Model dimensions are also the widths of the corresponding UV faces.
        // +Y is a leg's long axis. The body atlas runs from neck to rump along
        // that same axis, so its basis turns through a quarter turn.
        static double Approach(double part)
        {
            return Beat(part,0,1,2.2,3.2);
        }
        static void Leg(AnimalRenderer mesh,AnimalRenderer.Skin skin,Rig3 body,
            int side,bool back,bool cat,double part)
        {
            int width=cat?2:4, height=cat && !back?10:6;
            double x=side*(cat?1.15:3), z=back?6:-5;
            // Diagonal pairs take turns advancing. Counter the displacement of
            // the torso while planted, then lift the paw to its next foothold.
            double delay=(back?-side:side)>0?.48:0;
            double step=Beat(part,delay,delay+.52,2.2+delay,2.72+delay);
            double swing=Math.Asin((Approach(part)-step)*2.15/height);
            var joint=body.At(x,-height-.86*Sin(Math.PI*step),z).Pitch(swing);
            mesh.Box(skin,joint,-width*.5,0,-width*.5,width,height,width,
                cat?(back?8:40):0,cat?(back?13:0):16);
        }
        static Axis3 PigModel(AnimalRenderer mesh,Rig3 body,double t,double lift,double chew)
        {
            var skin=AnimalSkins.Pig;
            // The snout is a solid box extending one texel in front of the skull.
            var head=body.At(0,-12.25,-7.45).Yaw((-12+10*Sin(2.6*t)+8*lift)*Degree)
                .Pitch((2-19*lift+13*chew+3*Sin(4*t))*Degree);
            if(skin!=null)
            {
                mesh.Box(skin,body.At(0,-10,0).Pitch(Math.PI*.5),-5,-8,-4,10,16,8,28,8);
                for(int side=-1;side<=1;side+=2)
                {
                    Leg(mesh,skin,body,side,false,false,t);
                    Leg(mesh,skin,body,side,true,false,t);
                }
                mesh.Box(skin,head,-4,-4,-6,8,8,8,0,0);
                mesh.Box(skin,head,-2,0,-7,4,3,1,16,16);
            }
            return head.Point(0,2.1,-7.15);
        }
        static Axis3 CatModel(AnimalRenderer mesh,Rig3 body,double t,double lift,double chew)
        {
            var skin=AnimalSkins.Cat;
            var head=body.At(0,-11.3,-6.4).Yaw((-21+14*Sin(2.3*t+1)+9*lift)*Degree)
                .Pitch((-4-20*lift+13*chew+3*Sin(4*t))*Degree);
            if(skin!=null)
            {
                mesh.Box(skin,body.At(0,-8.5,0).Pitch(Math.PI*.5),-2,-8,-3,4,16,6,20,0);
                for(int side=-1;side<=1;side+=2)
                {
                    Leg(mesh,skin,body,side,false,true,t-3.2);
                    Leg(mesh,skin,body,side,true,true,t-3.2);
                    mesh.Box(skin,head,side==1?1.5:-2.5,-3.5,-1.2,1,1,2,side==1?6:0,10);
                }
                mesh.Box(skin,head,-2.5,-2.5,-4,5,4,5,0,0);
                mesh.Box(skin,head,-1.5,-.5,-6,3,2,2,0,24);
                var tail=body.At(0,-9.4,7.4).Yaw(.31*Sin(3*t)).Pitch(2.61+.12*Sin(2.6*t));
                mesh.Box(skin,tail,-.5,0,-.5,1,8,1,0,15);
                var tip=tail.At(0,7.65,0).Yaw(.46*Sin(3*t-.8)).Pitch(.46*Sin(3*t-.75)+.76);
                mesh.Box(skin,tip,-.5,0,-.5,1,8,1,4,15);
            }
            return head.Point(0,1,-6.1);
        }
        internal static V ModelAnimal(AnimalRenderer mesh,double t,bool cat)
        {
            double part=t-(cat?3.2:0);
            double lift=Beat(part,.15,.99,1.42,2.04);
            double chew=Beat(part,1.37,1.67,2.07,2.51)*(.63+.37*Sin(21*t));
            double scale=cat?2.13:2.58;
            // Straight side elevation: the camera looks along the model's X
            // axis (yaw 90°) with no tilt, so both animals read as profiles.
            double yaw=90*Degree;
            double pitch=0;
            double x=cat?117:56;
            // Project the nearest front hoof onto the taskbar or room floor.
            double near=(cat?2.15:5)*Math.Sin(yaw)+(cat?6:7)*Math.Cos(yaw);
            var body=new Rig3(x,-near*scale*Math.Sin(pitch),scale).Pitch(pitch).Yaw(yaw).At(0,0,-2.15*Approach(part));
            var mouth=cat?CatModel(mesh,body,t,lift,chew):PigModel(mesh,body,t,lift,chew);
            return new V(mouth.X,mouth.Y);
        }
        static void Feeding(Graphics g,V hand,double t)
        {
            double scale;
            using(var transform=g.Transform) scale=Math.Abs(transform.Elements[0]);
            int resolution=(int)Pet.Limit(Math.Ceiling(scale*2),3,10);
            if(animals==null || animalResolution!=resolution)
            {
                animals=new AnimalRenderer(resolution);
                animalResolution=resolution;
            }
            animals.Clear();
            V snout=ModelAnimal(animals,t,false);
            V muzzle=ModelAnimal(animals,t,true);
            animals.Composite(g);

            bool fish=t>=3.2;
            if((fish?AnimalSkins.Cat:AnimalSkins.Pig)==null) return;
            V mouth=fish?muzzle:snout;
            double part=t%3.2;
            if(part<2.05)
            {
                double u=Ease((part-.55)/1.1);
                V food=Mix(hand,mouth,u)+new V(-2*u,1.4*u-8*Sin(Math.PI*u));
                int size=(int)(16-9*Ease((part-1.05)/.54)-6*Ease((part-1.7)/.35));
                Decor.Sprite(g,fish?MinecraftArt.Fish:MinecraftArt.Carrot,(int)Math.Round(food.X-size*.5),(int)Math.Round(food.Y-size*.5),size);
            }
            else Decor.Sprite(g,MinecraftArt.Heart,(int)mouth.X-5,(int)(mouth.Y-24-8*(part-2.05)),12);
        }
    }
}
