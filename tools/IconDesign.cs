using System;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace LittleCoal
{
    // All geometry uses a 512-unit grid. Render each shell size independently.
    static class IconDesign
    {
        static readonly int[] sizes = {16,20,24,32,40,48,64,80,96,128,256};
        static Color RGB(int value) { return Color.FromArgb(255, Color.FromArgb(value)); }
        static LinearGradientBrush Ramp(float top, float bottom, int a, int b)
        {
            return new LinearGradientBrush(new PointF(0,top),new PointF(0,bottom),RGB(a),RGB(b));
        }

        static GraphicsPath Plate(float inset)
        {
            var path=new GraphicsPath();
            path.AddBezier(256,4, 57,4, 4,4, 4,184);
            path.AddLine(4,184,4,328);
            path.AddBezier(4,328, 4,504, 43,508, 209,508);
            path.AddLine(209,508,303,508);
            path.AddBezier(303,508, 469,508, 508,504, 508,328);
            path.AddLine(508,328,508,184);
            path.AddBezier(508,184, 508,4, 455,4, 256,4);
            path.CloseFigure();
            float k=1-inset/252;
            using(var m=new Matrix(k,0,0,k,256*(1-k),256*(1-k))) path.Transform(m);
            return path;
        }

        static void Glow(Graphics g, int x,int y,int r,int rgb,int opacity)
        {
            using(var p=new GraphicsPath())
            {
                p.AddEllipse(x-r,y-r,r*2,r*2);
                using(var b=new PathGradientBrush(p))
                {
                    b.CenterColor=Color.FromArgb(opacity,RGB(rgb));
                    b.SurroundColors=new[]{Color.FromArgb(0,RGB(rgb))};
                    g.FillPath(b,p);
                }
            }
        }

        static void Spark(Graphics g, int x,int y,int r)
        {
            var state=g.Save();
            g.TranslateTransform(x,y);
            g.ScaleTransform(r/40f,r/40f);
            using(var p=new GraphicsPath())
            using(var b=Ramp(-41,41,0xfffffe,0xffcf56))
            {
                for(int i=0;i<4;i++)
                {
                    p.AddBezier(0,-40, 6,-11, 9,-7, 40,0);
                    using(var m=new Matrix()) { m.Rotate(90); p.Transform(m); }
                }
                g.FillPath(b,p);
            }
            g.Restore(state);
        }

        static void Stroke(Graphics g,Brush b,float w,params int[] pts)
        {
            using(var pen=new Pen(b,w))
            {
                pen.StartCap=pen.EndCap=LineCap.Round;
                pen.LineJoin=LineJoin.Round;
                for(int i=0;i<pts.Length-2;i+=6)
                    g.DrawBezier(pen,pts[i],pts[i+1],pts[i+2],pts[i+3],pts[i+4],pts[i+5],pts[i+6],pts[i+7]);
            }
        }

        static void Friends(Graphics g,int size,bool right)
        {
            var state=g.Save();
            if(right) { g.TranslateTransform(512,0); g.ScaleTransform(-1,1); }
            bool small=size<=32;
            using(var far=Ramp(265,514,right?0xffeb45:0xff5745,right?0xff9300:0xcc0525))
            using(var near=Ramp(342,514,right?0x5feaff:0xb3fc37,right?0x0082ff:0x3bb810))
            {
                if(size<=20)
                {
                    g.FillEllipse(far,15,277,91,91);
                    g.FillEllipse(near,85,380,100,100);
                    g.Restore(state);
                    return;
                }
                int r=small?47:41;
                Stroke(g,far,small?34:25, 53,334, 24,365, 11,398, 13,470);
                if(!small) Stroke(g,far,22, 36,361, 53,391, 64,407, 106,420);
                g.FillEllipse(far,58-r,320-r,r*2,r*2);
                r=small?55:48;
                Stroke(g,near,small?41:30, 129,414, 105,445, 89,484, 93,526);
                if(!small)
                {
                    Stroke(g,near,26, 109,448, 74,457, 58,480, 55,510);
                    Stroke(g,near,25, 109,449, 157,485, 198,445, 208,413);
                }
                g.FillEllipse(near,130-r,412-r,r*2,r*2);
            }
            g.Restore(state);
        }

        static void Hero(Graphics g,int size)
        {
            bool small=size<=32;
            float width=small?45:35;
            using(var orange=Ramp(21,391,0xffbc35,0xff5106))
            using(var head=Drawing.MakeOrangeHead(false))
            {
                float k=(small?183:173)/33.5f;
                using(var m=new Matrix(k,0,0,k,266,123)) head.Transform(m);
                Stroke(g,orange,width, 230,211, 172,180, 130,195, 87,230);
                Stroke(g,orange,width, 234,210, 308,263, 375,244, 416,148);
                Stroke(g,orange,width+2, 235,199, 218,230, 213,257, 216,290);
                Stroke(g,orange,width, 216,287, 191,343, 163,352, 130,297);
                Stroke(g,orange,width, 216,288, 320,277, 341,288, 288,363);
                g.FillPath(orange,head);
                if(small) using(var p=new Pen(orange,9)) g.DrawPath(p,head);
            }
        }

        static Bitmap Render(int size)
        {
            int scale=size>=128?4:8;
            using(var hi=new Bitmap(size*scale,size*scale,PixelFormat.Format32bppPArgb))
            using(var g=Graphics.FromImage(hi))
            using(var tile=Plate(0))
            using(var sky=Ramp(0,512,0x242551,0x060b21))
            {
                g.SmoothingMode=SmoothingMode.AntiAlias;
                g.PixelOffsetMode=PixelOffsetMode.Half;
                g.ScaleTransform(hi.Width/512f,hi.Height/512f);
                g.FillPath(sky,tile);
                g.SetClip(tile);
                Glow(g,58,24,308,0x4566ff,112);
                Glow(g,294,118,245,0xde5443,58);
                Glow(g,446,444,240,0x076cec,88);
                Glow(g,412,83,81,0xffce45,90);
                if(size>=48)
                {
                    Spark(g,93,111,19);
                    Spark(g,456,46,11);
                }
                if(size>20) Spark(g,418,83,36);
                Friends(g,size,false);
                Friends(g,size,true);
                Hero(g,size);
                g.ResetClip();
                if(size>=40)
                using(var rim=Plate(2))
                using(var b=new LinearGradientBrush(new Point(0,0),new Point(0,508),
                    Color.FromArgb(92,215,235,255),Color.FromArgb(18,120,170,255)))
                using(var p=new Pen(b,4)) g.DrawPath(p,rim);
                var result=new Bitmap(size,size,PixelFormat.Format32bppArgb);
                using(var dst=Graphics.FromImage(result))
                {
                    dst.InterpolationMode=InterpolationMode.HighQualityBicubic;
                    dst.PixelOffsetMode=PixelOffsetMode.Half;
                    dst.DrawImage(hi,new Rectangle(0,0,size,size));
                }
                return result;
            }
        }

        // Small frames are 32-bit DIBs with a 1-bit transparency mask for the shell.
        static byte[] Pack(Bitmap bmp)
        {
            int n=bmp.Width;
            using(var stream=new MemoryStream())
            using(var w=new BinaryWriter(stream))
            {
                if(n==256) bmp.Save(stream,ImageFormat.Png);
                else
                {
                    w.Write(40); w.Write(n); w.Write(n*2);
                    w.Write((ushort)1); w.Write((ushort)32);
                    w.Write(0); w.Write(n*n*4);
                    for(int i=0;i<4;i++) w.Write(0);
                    for(int y=n-1;y>=0;y--)
                        for(int x=0;x<n;x++) w.Write(bmp.GetPixel(x,y).ToArgb());
                    for(int y=n-1;y>=0;y--)
                    {
                        byte[] row=new byte[(n+31)/32*4];
                        for(int x=0;x<n;x++) if(bmp.GetPixel(x,y).A==0)
                            row[x/8]|=(byte)(128>>(x%8));
                        w.Write(row);
                    }
                }
                return stream.ToArray();
            }
        }

        static void Main()
        {
            byte[][] frames=new byte[sizes.Length][];
            for(int i=0;i<sizes.Length;i++)
            using(var bmp=Render(sizes[i]))
            {
                frames[i]=Pack(bmp);
                if(sizes[i]==256) bmp.Save("FiveColors.png",ImageFormat.Png);
            }
            using(var w=new BinaryWriter(File.Create("FiveColors.ico")))
            {
                w.Write((ushort)0); w.Write((ushort)1); w.Write((ushort)sizes.Length);
                int offset=6+16*sizes.Length;
                for(int i=0;i<sizes.Length;i++)
                {
                    w.Write((byte)sizes[i]); w.Write((byte)sizes[i]); w.Write((ushort)0);
                    w.Write((ushort)1); w.Write((ushort)32);
                    w.Write(frames[i].Length); w.Write(offset);
                    offset+=frames[i].Length;
                }
                foreach(var frame in frames) w.Write(frame);
            }
        }
    }
}
