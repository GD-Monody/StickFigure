using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;

namespace LittleCoal
{
    static class Decor
    {
        static Color C(int rgb) {return Color.FromArgb(255,(rgb>>16)&255,(rgb>>8)&255,rgb&255);}

        public static void Tile(Graphics g,Block b,int x,int y,int width)
        {
            if(!MinecraftArt.Ready || b==Block.Air) return;
            Bitmap texture=MinecraftArt.Get(b);
            var state=g.Save();
            g.InterpolationMode=InterpolationMode.NearestNeighbor;
            g.PixelOffsetMode=PixelOffsetMode.Half;
            g.DrawImage(texture,new Rectangle(x,y,width,width),0,0,texture.Width,texture.Height,GraphicsUnit.Pixel);
            g.Restore(state);
        }

        // One depth step of the oblique projection: the same vector a cube recedes by.
        public static int Dx(int w) { return (int)Math.Round(w*.26); }
        public static int Dy(int w) { return (int)Math.Round(w*.24); }

        static bool Occupied(List<Piece> pieces,int col,int row,int layer)
        {
            foreach(Piece b in pieces)
                if(b.Col==col && b.Row==row && b.Layer==layer) return true;
            return false;
        }

        // Cube view of one texture: lit top, darkened side, gradient on the front.
        // depth runs from 0 on the nearest layer to 1 on the farthest; far blocks are dimmed.
        public static void Block3D(Graphics g,Block b,int x,int y,int w,double depth,bool top,bool side,bool face)
        {
            if(!MinecraftArt.Ready || b==Block.Air) return;
            Bitmap texture=MinecraftArt.Get(b);
            Bitmap cap=b==Block.Grass?MinecraftArt.Get(Block.GrassTop):b==Block.Timber?MinecraftArt.Get(Block.TimberTop):texture;
            float d=Dx(w), h=Dy(w);
            double shade=Pet.Limit(depth,0,1);
            if(b==Block.Lamp) shade*=.35;
            int veil=(int)Math.Round(shade*104);
            RectangleF source=new RectangleF(0,0,texture.Width,texture.Height);
            var state=g.Save();
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.InterpolationMode=InterpolationMode.NearestNeighbor;
            g.PixelOffsetMode=PixelOffsetMode.Half;
            if(top)
            {
                PointF backLeft=new PointF(x+d,y-h), backRight=new PointF(x+w+d,y-h);
                PointF frontRight=new PointF(x+w,y), frontLeft=new PointF(x,y);
                RectangleF capRect=new RectangleF(0,0,cap.Width,cap.Height);
                if(b==Block.Grass)
                {
                    // The jar stores grass_block_top as greyscale; colour it like the in-game biome tint.
                    ColorMatrix tint=new ColorMatrix(new float[][]{
                        new float[]{.52f,0,0,0,0},new float[]{0,.78f,0,0,0},new float[]{0,0,.36f,0,0},
                        new float[]{0,0,0,1,0},new float[]{0,0,0,0,1}});
                    using(var attr=new ImageAttributes())
                    {
                        attr.SetColorMatrix(tint);
                        g.DrawImage(cap,new PointF[]{backLeft,backRight,frontLeft},capRect,GraphicsUnit.Pixel,attr);
                    }
                }
                else g.DrawImage(cap,new PointF[]{backLeft,backRight,frontLeft},capRect,GraphicsUnit.Pixel);
                PointF[] lit={backLeft,backRight,frontRight,frontLeft};
                using(var light=new SolidBrush(Color.FromArgb(52,255,255,255))) g.FillPolygon(light,lit);
                if(veil>0) using(var dim=new SolidBrush(Color.FromArgb(veil,8,6,12))) g.FillPolygon(dim,lit);
                using(var rim=new Pen(Color.FromArgb(95,255,255,255),Math.Max(1f,w/22f))) g.DrawLine(rim,backLeft,backRight);
            }
            if(side)
            {
                PointF backTop=new PointF(x+w+d,y-h), frontTop=new PointF(x+w,y);
                PointF backBottom=new PointF(x+w+d,y+w-h), frontBottom=new PointF(x+w,y+w);
                g.DrawImage(texture,new PointF[]{backTop,frontTop,backBottom},source,GraphicsUnit.Pixel);
                PointF[] dark={backTop,frontTop,frontBottom,backBottom};
                using(var shadow=new SolidBrush(Color.FromArgb(92,8,6,14))) g.FillPolygon(shadow,dark);
                if(veil>0) using(var dim=new SolidBrush(Color.FromArgb(veil,8,6,12))) g.FillPolygon(dim,dark);
                using(var rim=new Pen(Color.FromArgb(100,0,0,0),Math.Max(1f,w/22f))) g.DrawLine(rim,backTop,backBottom);
            }
            if(face)
            {
                var front=new Rectangle(x,y,w,w);
                g.DrawImage(texture,front,0,0,texture.Width,texture.Height,GraphicsUnit.Pixel);
                using(var gloss=new LinearGradientBrush(front,Color.White,Color.Black,90f))
                {
                    ColorBlend blend=new ColorBlend();
                    blend.Positions=new float[]{0f,.42f,1f};
                    blend.Colors=new Color[]{Color.FromArgb(38,255,255,255),Color.FromArgb(0,0,0,0),Color.FromArgb(70,0,0,0)};
                    gloss.InterpolationColors=blend;
                    g.FillRectangle(gloss,front);
                }
                if(veil>0) using(var dim=new SolidBrush(Color.FromArgb(veil,8,6,12))) g.FillRectangle(dim,front);
                using(var edge=new Pen(Color.FromArgb(80,0,0,0),Math.Max(1f,w/24f))) g.DrawRectangle(edge,x,y,w,w);
            }
            g.Restore(state);
        }

        public static void Draw(Graphics g,Studio room)
        {
            if(!room.Visible) return;
            if(room.Sofa)
            {
                var saved=g.Save();
                g.TranslateTransform((float)room.Couch,room.Area.Bottom);
                g.ScaleTransform((float)room.Scale,(float)room.Scale);
                Drawing.Couch(g);
                g.Restore(saved);
            }
            int size=room.Unit;
            foreach(Plot site in room.Plots)
            {
                var built=site.Built;
                if(built.Count>0)
                {
                    int minRow=int.MaxValue,maxRow=int.MinValue,minCol=int.MaxValue,maxCol=int.MinValue;
                    int minLayer=int.MaxValue,maxLayer=int.MinValue;
                    foreach(Piece b in built)
                    {
                        if(b.Row<minRow) minRow=b.Row;
                        if(b.Row>maxRow) maxRow=b.Row;
                        if(b.Col<minCol) minCol=b.Col;
                        if(b.Col>maxCol) maxCol=b.Col;
                        if(b.Layer<minLayer) minLayer=b.Layer;
                        if(b.Layer>maxLayer) maxLayer=b.Layer;
                    }
                    int dx=Dx(size),dy=Dy(size);
                    // Farthest layer first; inside a layer low rows first so the block
                    // above-right paints over the top face tucked behind it.
                    for(int layer=minLayer;layer<=maxLayer;layer++)
                        for(int row=minRow;row<=maxRow;row++)
                            for(int col=minCol;col<=maxCol;col++)
                            {
                                Piece found=default(Piece);
                                bool has=false;
                                foreach(Piece b in built) if(b.Col==col && b.Row==row && b.Layer==layer) { found=b; has=true; break; }
                                if(!has) continue;
                                int behind=Math.Max(0,site.Anchor-layer);
                                int bx=(int)site.Start+col*size+behind*dx, by=room.Area.Bottom-(row+1)*size-behind*dy;
                                double depth=Math.Min(1,behind*.45);
                                Block3D(g,found.Tile,bx,by,size,depth,
                                    !Occupied(built,col,row+1,layer),!Occupied(built,col+1,row,layer),!Occupied(built,col,row,layer+1));
                            }
                }
                Pet p=site.Worker;
                if(p==null || p.Action!=Act.Work || site.Plan.Count==0) continue;
                Piece item=site.Plan.Peek();
                double f=Pet.Limit((p.Progress-.35)/.48,0,1);
                double endX=p.WorkX,endY=p.Y+p.WorkY;
                if(site.Dismantle)
                {
                    using(var crack=new Pen(Color.FromArgb(170,33,20,15),2f))
                    {
                        if(f>.05) g.DrawLines(crack,new PointF[]{new V(endX-size*.4,endY-size*.4),new V(endX+2,endY-4),new V(endX-3,endY+3),new V(endX+6,endY+size*.43)});
                        if(f>.42) g.DrawLine(crack,new V(endX+1,endY-2),new V(endX+size*.47,endY-7));
                    }
                }
                else if(p.Progress>=.35)
                {
                    double x=(p.X+30*p.Scale)*(1-f)+endX*f;
                    double y=(p.Y-64*p.Scale)*(1-f)+endY*f-28*room.Scale*Math.Sin(Math.PI*f);
                    int w=(int)Math.Round(size*(.45+f*.55));
                    Block3D(g,item.Tile,(int)Math.Round(x-w*.5),(int)Math.Round(y-w*.5),w,0,true,true,true);
                }
                if(f>.86)
                {
                    double u=Pet.Limit((p.Progress-.76)*4.2,0,1);
                    using(var spark=new SolidBrush(site.Dismantle?C(0xc59560):C(0xffdf83)))
                        for(int i=0;i<7;i++)
                            g.FillRectangle(spark,(float)(endX+Math.Sin(i*4)*(size*.45+u*16)),(float)(endY+Math.Cos(i*4)*size*.5-u*16+u*u*21),3,3);
                }
            }
        }

        public static void Tool(Graphics g,Pet p,V hand)
        {
            if(p.Action!=Act.Work || p.Site==null || p.Site.Plan.Count==0) return;
            if(!p.Site.Dismantle)
            {
                if(p.Progress<.35) Block3D(g,p.Site.Plan.Peek().Tile,(int)hand.X-5,(int)hand.Y-11,15,0,true,true,true);
                return;
            }
            var s=g.Save();
            g.TranslateTransform((float)hand.X,(float)hand.Y);
            g.RotateTransform((float)(-64+79*Math.Sin(p.Progress*Math.PI)));
            Tile(g,Block.Pick,-7,-25,32);
            g.Restore(s);
        }
    }

    // One passive layer behind the pets. The entire layer passes mouse input through.
    sealed class Backdrop : Form
    {
        readonly Studio room;
        readonly Timer timer=new Timer();
        readonly System.Diagnostics.Stopwatch clock=System.Diagnostics.Stopwatch.StartNew();
        Layer layer;
        int rendered=-1;
        long nextScreen;
        public Backdrop(Studio shared)
        {
            room=shared;
            ShowInTaskbar=false;
            TopMost=true;
            FormBorderStyle=FormBorderStyle.None;
            StartPosition=FormStartPosition.Manual;
            Text="五色 · 沙发与方块";
            layer=new Layer(room.Area.Width,room.Height);
            timer.Interval=40;
            timer.Tick+=delegate { RefreshArt(); };
            Shown+=delegate { RefreshArt(); timer.Start(); };
        }
        protected override bool ShowWithoutActivation { get {return true;} }
        protected override CreateParams CreateParams {
            get {var cp=base.CreateParams;cp.ExStyle|=0x080800A0;return cp;}
        }
        void RefreshArt()
        {
            room.Time=clock.Elapsed.TotalSeconds;
            if(clock.ElapsedMilliseconds>=nextScreen)
            {
                nextScreen=clock.ElapsedMilliseconds+750;
                Rectangle bounds=Screen.PrimaryScreen.WorkingArea;
                if(bounds!=room.Area)
                {
                    room.Layout(bounds);
                    layer.Dispose();
                    layer=new Layer(bounds.Width,room.Height);
                }
            }
            bool animating=room.Plots.Exists(s=>s.Worker!=null && s.Worker.Action==Act.Work);
            if(rendered==room.Revision && !animating) return;
            rendered=room.Revision;
            layer.PaintScene(Handle,room);
        }
        protected override void Dispose(bool disposing)
        {
            if(disposing){timer.Dispose();layer.Dispose();}
            base.Dispose(disposing);
        }
    }
}
