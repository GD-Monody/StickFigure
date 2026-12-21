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
            if(p.Action==Act.Ride || p.Action==Act.Hang)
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
                if(p.Member==0)
                {
                    double offer=Beat(t%3.2,.11,.67,.87,1.56);
                    d.Chest+=new V(4,2)*offer;
                    d.Head+=new V(5,3)*offer;
                    d.RightHand=new V(15+13*offer,-47-9*offer+2*Sin(4*t));
                }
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
        static void LifeProps(Graphics g,Pet p,Pose d)
        {
            if(p.Action!=Act.Hobby) return;
            double t=p.Age;
            V hand=d.RightHand;
            switch(p.Member)
            {
                case 0:
                    Feeding(g,hand,t);
                    break;
                case 1:
                    Decor.Sprite(g,MinecraftArt.NoteBlock,32,-33,33);
                    for(int i=0;i<4;i++) {
                        double u=(t*.63+i*.25)%1;
                        V at=new V(45+13*Sin(i+u*5),-37-u*78);
                        Color c=Color.FromArgb((int)(255*Sin(Math.PI*u)),Pet.Colors[i]);
                        Decor.Tinted(g,MinecraftArt.Note,(int)at.X-6,(int)at.Y-8,14,c);
                    }
                    break;
                case 2:
                    double f=Pet.Limit(t*1.55,0,5);
                    Color ink=Color.FromArgb((int)(255*Pet.Limit((6-t)/1.6,0,1)),Pet.Colors[2]);
                    for(int i=0;i<f;i++) Line(g,ink,2.6,star[i],star[i]+(star[i+1]-star[i])*Math.Min(1,f-i));
                    if(f<5) {
                        V tip=star[(int)f]+(star[(int)f+1]-star[(int)f])*(f-(int)f);
                        var brush=g.Save();
                        V diff=tip-hand;
                        g.TranslateTransform((float)hand.X,(float)hand.Y);
                        g.RotateTransform((float)(Math.Atan2(diff.Y,diff.X)*180/Math.PI+45));
                        int w=(int)Math.Max(13,diff.Length);
                        Decor.Sprite(g,MinecraftArt.Brush,-w/6,-5*w/6,w);
                        g.Restore(brush);
                    }
                    break;
                case 3:
                    Decor.Tile(g,Block.Furnace,19,-32,32);
                    Decor.Sprite(g,MinecraftArt.BrewingStand,18,-64,32);
                    for(int i=0;i<3;i++) {
                        double u=(t+i*.33)%1;
                        Decor.Sprite(g,MinecraftArt.Bubble,(int)(40+5*Sin(t*4+i)),(int)(-58-u*21),6);
                    }
                    Decor.Tile(g,Block.NetherWart,(int)hand.X-6,(int)hand.Y-7,14);
                    if(t>3.4) Decor.Sprite(g,MinecraftArt.Potion,(int)d.LeftHand.X-10,(int)d.LeftHand.Y-12,20);
                    break;
                case 4:
                    bool on=Sin(t*4)>0;
                    Decor.Tile(g,Block.Stone,16,-33,33);
                    var state=g.Save();
                    g.TranslateTransform(32,-33);
                    g.RotateTransform((float)(14*Sin(t*4)));
                    Decor.Sprite(g,MinecraftArt.Lever,-20,-40,40);
                    g.Restore(state);
                    state=g.Save();
                    g.TranslateTransform(49,-3);
                    g.RotateTransform(-90);
                    Decor.Tinted(g,MinecraftArt.Dust,-7,0,14,on?Color.Red:Color.Maroon);
                    g.Restore(state);
                    if(on) Decor.Tile(g,Block.LitLamp,62,-30,30);
                    else Decor.Sprite(g,MinecraftArt.LampOff,62,-30,30);
                    if(on) Oval(g,Color.FromArgb(54,255,205,69),new V(77,-15),22,22);
                    break;
            }
        }
    }
}
