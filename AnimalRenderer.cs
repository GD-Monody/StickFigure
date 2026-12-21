using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace LittleCoal
{
    // Right-handed model coordinates: +X right, +Y down, -Z towards the nose.
    // Orthographic projection preserves square texels and parallel block edges.
    struct Axis3
    {
        public double X,Y,Z;
        public Axis3(double x,double y,double z) {X=x;Y=y;Z=z;}
        public static Axis3 operator +(Axis3 a,Axis3 b) {return new Axis3(a.X+b.X,a.Y+b.Y,a.Z+b.Z);}
        public static Axis3 operator -(Axis3 a,Axis3 b) {return new Axis3(a.X-b.X,a.Y-b.Y,a.Z-b.Z);}
        public static Axis3 operator *(Axis3 a,double k) {return new Axis3(a.X*k,a.Y*k,a.Z*k);}
    }

    struct Rig3
    {
        public Axis3 Origin,X,Y,Z;
        public Rig3(double x,double y,double size)
        {
            Origin=new Axis3(x,y,0);
            X=new Axis3(size,0,0);Y=new Axis3(0,size,0);Z=new Axis3(0,0,size);
        }
        public Axis3 Point(double x,double y,double z) {return Origin+X*x+Y*y+Z*z;}
        public Rig3 At(double x,double y,double z)
        {
            var r=this; r.Origin=Point(x,y,z); return r;
        }
        public Rig3 Yaw(double angle)
        {
            double c=Math.Cos(angle),s=Math.Sin(angle);
            var r=this; r.X=X*c-Z*s; r.Z=Z*c+X*s; return r;
        }
        public Rig3 Pitch(double angle)
        {
            double c=Math.Cos(angle),s=Math.Sin(angle);
            var r=this; r.Y=Y*c+Z*s; r.Z=Z*c-Y*s; return r;
        }
    }

    // The pet layer is now 302 logical pixels wide (302x202), so the pig and
    // cat can be drawn larger side by side. Rasterize just the animal area,
    // using the current desktop/house zoom for supersampling.
    sealed class AnimalRenderer
    {
        internal const int Left=10,Top=-56,Width=141,Height=58;
        readonly int samples,width,height;
        readonly int[] pixels;
        readonly float[] depth;
        internal sealed class Skin
        {
            internal readonly int Width,Height;
            internal readonly int[] Color;
            internal Skin(Bitmap bitmap)
            {
                Width=bitmap.Width; Height=bitmap.Height;
                Color=new int[Width*Height];
                for(int y=0;y<Height;y++)
                    for(int x=0;x<Width;x++) Color[y*Width+x]=bitmap.GetPixel(x,y).ToArgb();
            }
        }
        internal AnimalRenderer(int resolution)
        {
            samples=resolution; width=Width*samples; height=Height*samples;
            pixels=new int[width*height]; depth=new float[pixels.Length];
        }
        internal void Clear()
        {
            Array.Clear(pixels,0,pixels.Length);
            // Store inverse depth with a bias, so the clear value is zero.
            Array.Clear(depth,0,depth.Length);
        }
        internal int Pixel(int x,int y) {return pixels[(y-Top)*samples*width+(x-Left)*samples];}
        internal void Composite(Graphics g)
        {
            using(var frame=new Bitmap(width,height,PixelFormat.Format32bppArgb))
            {
                var data=frame.LockBits(new Rectangle(0,0,width,height),ImageLockMode.WriteOnly,frame.PixelFormat);
                try { Marshal.Copy(pixels,0,data.Scan0,pixels.Length); }
                finally { frame.UnlockBits(data); }
                var state=g.Save();
                g.InterpolationMode=InterpolationMode.HighQualityBilinear;
                g.PixelOffsetMode=PixelOffsetMode.Half;
                g.DrawImage(frame,new Rectangle(Left,Top,Width,Height),0,0,width,height,GraphicsUnit.Pixel);
                g.Restore(state);
            }
        }
        // Six faces of a Java entity cuboid. Each part carries its own local
        // basis; rotations about the neck also move the ears, muzzle and bite.
        internal void Box(Skin skin,Rig3 r,double x,double y,double z,int w,int h,int d,int u,int v)
        {
            Axis3 o=r.Point(x,y,z), a=r.X*w, b=r.Y*h, c=r.Z*d;
            Face(skin,o,a,b,u+d,v+d,w,h);
            Face(skin,o+a+c,a*(-1),b,u+2*d+w,v+d,w,h);
            Face(skin,o+c,c*(-1),b,u,v+d,d,h);
            Face(skin,o+a,c,b,u+d+w,v+d,d,h);
            Face(skin,o+c,a,c*(-1),u+d,v,w,d);
            Face(skin,o+b,a,c,u+d+w,v,w,d);
        }
        // Invert the projected edge basis once per visible face. Interpolate
        // depth at each sample rather than sorting parts by their centers.
        void Face(Skin skin,Axis3 o,Axis3 a,Axis3 b,int u,int v,int w,int h)
        {
            double det=a.X*b.Y-a.Y*b.X;
            if(det<.00001) return;
            double nx=a.Y*b.Z-a.Z*b.Y, ny=a.Z*b.X-a.X*b.Z;
            double norm=Math.Sqrt(nx*nx+ny*ny+det*det);
            double light=.76+.34*Math.Max(0,(.42*nx+.72*ny+.55*det)/norm);
            int shade=(int)(Math.Min(1.03,light)*256);
            double ox=(o.X-Left)*samples-.5,oy=(o.Y-Top)*samples-.5;
            int left=Math.Max(0,(int)Math.Ceiling(ox+(Math.Min(0,a.X)+Math.Min(0,b.X))*samples));
            int right=Math.Min(width-1,(int)Math.Floor(ox+(Math.Max(0,a.X)+Math.Max(0,b.X))*samples));
            int top=Math.Max(0,(int)Math.Ceiling(oy+(Math.Min(0,a.Y)+Math.Min(0,b.Y))*samples));
            int bottom=Math.Min(height-1,(int)Math.Floor(oy+(Math.Max(0,a.Y)+Math.Max(0,b.Y))*samples));
            double k=1/(samples*det),du=b.Y*k,dv=-a.Y*k;
            for(int y=top;y<=bottom;y++)
            {
                double s=(left-ox)*du-(y-oy)*b.X*k;
                double t=(left-ox)*dv+(y-oy)*a.X*k;
                for(int x=left,i=y*width+left;x<=right;x++,i++,s+=du,t+=dv)
                {
                    if(s<0 || s>=1 || t<0 || t>=1) continue;
                    float z=(float)(128-o.Z-a.Z*s-b.Z*t);
                    if(z<=depth[i]) continue;
                    int color=skin.Color[(v+(int)(t*h))*skin.Width+u+(int)(s*w)];
                    if((color>>24)==0) continue;
                    int red=Math.Min(255,((color>>16)&255)*shade>>8);
                    int green=Math.Min(255,((color>>8)&255)*shade>>8);
                    int blue=Math.Min(255,(color&255)*shade>>8);
                    pixels[i]=(color & unchecked((int)0xff000000)) | red<<16 | green<<8 | blue;
                    depth[i]=z;
                }
            }
        }
    }
}
