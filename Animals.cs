using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace LittleCoal
{
    static partial class Drawing
    {
        // Model faces are laid out as cuboid nets, not flat sprites. The torso
        // runs vertically on the atlas, so turn it onto its side in world space.
        static void Torso(Graphics g,Bitmap skin,int u,int v,int height)
        {
            var state=g.Save();
            int width=height==8?18:16;
            g.TranslateTransform(-width/2,-height-(height==8?6:5));
            g.RotateTransform(90);
            g.DrawImage(skin,new Rectangle(0,-width,height,width),u,v,height,16,GraphicsUnit.Pixel);
            g.Restore(state);
        }
        static void Limb(Graphics g,Bitmap skin,int u,int v,int w,int h,int x,int y,double degrees)
        {
            var state=g.Save();
            g.TranslateTransform(x,y);
            g.RotateTransform((float)degrees);
            g.DrawImage(skin,new Rectangle(-w/2,0,w,h),u,v,w,h,GraphicsUnit.Pixel);
            g.Restore(state);
        }
        internal static void Animal(Graphics g,float x,float y,double t,bool cat)
        {
            Bitmap skin=cat?MinecraftArt.Cat:MinecraftArt.Pig;
            if(skin==null) return;
            var state=g.Save();
            g.TranslateTransform(x,y);
            float k=cat?1.4f:1.65f;
            g.ScaleTransform(k,k);
            g.SmoothingMode=SmoothingMode.None;
            g.InterpolationMode=InterpolationMode.NearestNeighbor;
            g.PixelOffsetMode=PixelOffsetMode.Half;
            double step=Sin(8*t)*10, sniff=Sin(4*t)*2;
            if(cat)
            {
                Limb(g,skin,10,15,2,6,-5,-6,step);
                Limb(g,skin,42,2,2,10,5,-10,-step);
                Limb(g,skin,2,16,2,8,7,-9,213+sniff);
                Torso(g,skin,20,6,6);
                Limb(g,skin,8,15,2,6,-6,-6,-step);
                Limb(g,skin,40,2,2,10,6,-10,step);
                g.TranslateTransform(-8,-11); g.RotateTransform((float)sniff);
                // Tabby: one visible eye, projecting muzzle, staggered ears.
                g.DrawImage(skin,new Rectangle(-5,-5,2,2),2,10,2,2,GraphicsUnit.Pixel);
                g.DrawImage(skin,new Rectangle(-5,-4,7,5),10,5,5,4,GraphicsUnit.Pixel);
                g.DrawImage(skin,new Rectangle(-2,-6,2,3),8,10,2,3,GraphicsUnit.Pixel);
                g.DrawImage(skin,new Rectangle(-5,-3,2,1),5,6,2,1,GraphicsUnit.Pixel);
                g.DrawImage(skin,new Rectangle(-6,-2,3,2),3,26,3,2,GraphicsUnit.Pixel);
            }
            else
            {
                Limb(g,skin,0,20,4,6,-4,-6,step);
                Limb(g,skin,0,20,4,6,6,-6,-step);
                Torso(g,skin,28,16,8);
                Limb(g,skin,4,20,4,6,-6,-6,-step);
                Limb(g,skin,4,20,4,6,6,-6,step);
                g.TranslateTransform(-9,-11); g.RotateTransform((float)sniff);
                // Match the supplied three-quarter profile. The broad side of
                // the head shows the ear; the narrow end carries eyes and nose.
                g.DrawImage(skin,new Rectangle(-2,-5,6,8),16,8,8,8,GraphicsUnit.Pixel);
                g.DrawImage(skin,new Rectangle(-6,-5,4,8),8,8,8,8,GraphicsUnit.Pixel);
                g.DrawImage(skin,new RectangleF(-7,-1,2.4f,3),new RectangleF(17,17,3,3),GraphicsUnit.Pixel);
            }
            g.Restore(state);
        }
        static void Feeding(Graphics g,V hand,double t)
        {
            bool fish=t>=3.2;
            double part=t%3.2;
            double sniff=Beat(part,.1,1.2,2.1,3.15);
            double pigX=45+1.4*Sin(t*2),catX=83+Sin(t*2-1);
            Animal(g,(float)pigX,0,t,false);
            Animal(g,(float)catX,0,t+.6,true);
            V mouth=fish?new V(catX-20,-16):new V(pigX-26,-17);
            if(part<2.05)
            {
                double u=Ease((part-.55)/1.1);
                V food=hand+(mouth-hand)*u+new V(0,-9*Sin(Math.PI*u));
                int size=(int)(16-10*Ease((part-1.65)/.4));
                Decor.Sprite(g,fish?MinecraftArt.Fish:MinecraftArt.Carrot,(int)food.X-size/2,(int)food.Y-size/2,size);
            }
            else Decor.Sprite(g,MinecraftArt.Heart,(int)mouth.X-5,(int)(mouth.Y-32+sniff*8),12);
        }
    }
}
