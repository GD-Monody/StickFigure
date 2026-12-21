using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace LittleCoal
{
    static partial class Drawing
    {
        static void LifePose(Pet p,ref Pose d)
        {
            double t=p.Age;
            if(p.Grip.HasValue)
            {
                d.RightHand=p.Grip.Value;
                d.LeftHand=d.Chest+new V(12,19);
                d.Chest+=new V(4,3);
            }
            else if(p.Action==Act.Ride || p.Action==Act.Hang)
            {
                bool ride=p.Action==Act.Ride;
                V pin=new V(ride?19:0,ride?-100:-104);
                double sway=(ride?8:22)*Sin(3.8*t);
                d.Chest=pin+new V(-sway*.39,27);
                d.Head=d.Chest+new V(-10,-10);
                d.Hip=d.Chest+new V(-sway*.5,27-3*Math.Abs(sway)/22);
                d.LeftHand=ride ? d.Chest+new V(-19,16+5*Sin(5*t)) : pin+new V(-12,0);
                d.RightHand=ride ? pin : pin+new V(12,0);
                d.LeftFoot=d.Hip+new V(-10-sway*.5,38+4*Sin(t*4));
                d.RightFoot=d.Hip+new V(11-sway*.55,33-6*Sin(t*4));
                d.LeftKnee=Joint(d.Hip,d.LeftFoot,23,1);
                d.RightKnee=Joint(d.Hip,d.RightFoot,23,1);
            }
            else if(p.Action==Act.Hobby && p.Member!=1)
            {
                if(p.Member==2) d.RightHand=SketchTip(t);
                if(p.Member==0) d.RightHand=new V(23+6*Sin(t*5),-54+5*Sin(t*4));
                if(p.Member==3) d.RightHand=new V(26+6*Sin(t*6),-56+4*Sin(t*3));
                if(p.Member==4) d.RightHand=new V(29+6*Sin(t*4),-57);
                d.LeftHand=d.Chest+new V(-16,21+3*Sin(4*t));
                d.Head+=new V(4,2);
            }
            else return;
            d.LeftArm=Joint(d.Chest,d.LeftHand,16,-1);
            d.RightArm=Joint(d.Chest,d.RightHand,16,1);
        }

        static readonly V[] star={new V(49,-97),new V(63,-54),new V(27,-80),new V(71,-80),new V(35,-54),new V(49,-97)};
        static V SketchTip(double t)
        {
            double f=Pet.Limit(t*1.55,0,4.999);
            int i=(int)f;
            return (star[i]+(star[i+1]-star[i])*(f-i))*.49+new V(3,-34);
        }
        internal static void Animal(Graphics g,float x,float y,double t,bool cat)
        {
            var state=g.Save();
            g.TranslateTransform(x,y-(float)(Math.Abs(Sin(t*5))*2));
            g.SmoothingMode=SmoothingMode.None;
            Brush coat=cat?Brushes.Peru:Brushes.LightCoral;
            Brush shade=cat?Brushes.SaddleBrown:Brushes.IndianRed;
            int h=cat?10:14;
            for(int i=-1;i<=1;i+=2)
                g.FillRectangle(shade,7*i-2+(int)(3*i*Sin(8*t)),-9,5,9);
            g.FillRectangle(coat,-12,-h-5,25,h);
            g.FillRectangle(shade,12,-h-5,6,3);
            g.FillRectangle(shade,16,-h-5-(cat?12:4),3,cat?14:6);
            g.FillRectangle(coat,-20,-h-11,16,15);
            if(cat) {g.FillRectangle(shade,-20,-h-15,4,5);g.FillRectangle(shade,-8,-h-15,4,5);}
            g.FillRectangle(Brushes.Black,-19,-h-6,3,3);
            g.FillRectangle(Brushes.Black,-10,-h-6,3,3);
            g.FillRectangle(cat?Brushes.Bisque:Brushes.Pink,-17,-h-3,9,5);
            g.FillRectangle(shade,-16,-h-2,2,2); g.FillRectangle(shade,-11,-h-2,2,2);
            g.Restore(state);
        }
        static void LifeProps(Graphics g,Pet p,Pose d)
        {
            if(p.Action!=Act.Hobby) return;
            double t=p.Age;
            V hand=d.RightHand;
            switch(p.Member)
            {
                case 0:
                    Animal(g,40+(float)Sin(t*2)*9,0,t,false);
                    Animal(g,75+(float)Sin(t*2-1)*5,0,t+.6,true);
                    if(t<3) Decor.Tile(g,Block.Apple,(int)hand.X-6,(int)hand.Y-6,13);
                    else Heart(g,new V(44,-42+Sin(t*4)*4),6);
                    break;
                case 1:
                    Decor.Sprite(g,MinecraftArt.NoteBlock,32,-33,33);
                    for(int i=0;i<4;i++) {
                        double u=(t*.63+i*.25)%1;
                        V at=new V(45+13*Sin(i+u*5),-37-u*78);
                        Color c=Color.FromArgb((int)(255*Sin(Math.PI*u)),Pet.Colors[i]);
                        Oval(g,c,at,4,3); Line(g,c,2,at+new V(3,0),at+new V(3,-12),at+new V(9,-9));
                    }
                    break;
                case 2:
                    double f=Pet.Limit(t*1.55,0,5);
                    Color ink=Color.FromArgb((int)(255*Pet.Limit((6-t)/1.6,0,1)),Pet.Colors[2]);
                    for(int i=0;i<f;i++) Line(g,ink,2.6,star[i],star[i]+(star[i+1]-star[i])*Math.Min(1,f-i));
                    if(f<5) Line(g,Color.DimGray,3,hand,star[(int)f]+(star[(int)f+1]-star[(int)f])*(f-(int)f));
                    break;
                case 3:
                    Decor.Tile(g,Block.Furnace,19,-32,32);
                    g.FillRectangle(Brushes.DarkSlateGray,16,-47,38,16);
                    g.FillRectangle(Brushes.MediumOrchid,19,-46,32,4);
                    Line(g,Color.SaddleBrown,3,hand,new V(33-5*Sin(t*6),-43));
                    for(int i=0;i<4;i++) {
                        double u=(t+i*.25)%1;
                        Oval(g,Color.FromArgb((int)(190*(1-u)),174,76,213),new V(41+6*Sin(i+t*3),-47-u*26),2+u,2+u);
                    }
                    Decor.Tile(g,Block.NetherWart,57,-18,19);
                    if(t>3.4) {
                        Oval(g,Color.CadetBlue,d.LeftHand,8,8);
                        Oval(g,Color.DarkViolet,d.LeftHand,6,6);
                        Line(g,Color.SlateGray,6,d.LeftHand+new V(0,-6),d.LeftHand+new V(0,-10));
                    }
                    break;
                case 4:
                    bool on=Sin(t*4)>0;
                    Decor.Tile(g,Block.Stone,16,-33,33);
                    Line(g,Color.DimGray,5,new V(32,-33),hand);
                    Line(g,on?Color.Red:Color.Maroon,3,new V(49,-3),new V(62,-3));
                    if(on) Decor.Tile(g,Block.LitLamp,62,-30,30);
                    else Decor.Sprite(g,MinecraftArt.LampOff,62,-30,30);
                    if(on) Oval(g,Color.FromArgb(54,255,205,69),new V(77,-15),22,22);
                    break;
            }
        }
    }
}
