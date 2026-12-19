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

        // Terraria-style flat tile: the texture stays a 2D square, lighting decides how bright it reads.
        // brightness < 1 lays a cool dark veil over the tile; > 1 adds a warm lamp glow.
        public static void Lit(Graphics g,Block b,int x,int y,int width,double brightness)
        {
            if(!MinecraftArt.Ready || b==Block.Air) return;
            Bitmap texture=MinecraftArt.Get(b);
            var state=g.Save();
            g.InterpolationMode=InterpolationMode.NearestNeighbor;
            g.PixelOffsetMode=PixelOffsetMode.Half;
            g.DrawImage(texture,new Rectangle(x,y,width,width),0,0,texture.Width,texture.Height,GraphicsUnit.Pixel);
            if(brightness<.999)
                using(var shade=new SolidBrush(Color.FromArgb((int)Math.Round(Math.Min(1,1-Math.Max(0,brightness))*255),6,10,26)))
                    g.FillRectangle(shade,x,y,width,width);
            else if(brightness>1.001)
                using(var glow=new SolidBrush(Color.FromArgb((int)Math.Round(Math.Min(1,brightness-1)*255),255,244,214)))
                    g.FillRectangle(glow,x,y,width,width);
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
                    // Every layer shares the same 2D grid; the farthest layer is painted first
                    // and a nearer block simply covers it. Depth is read from the lighting:
                    // near layer full brightness, then two darker background steps, with lamp glow.
                    for(int layer=minLayer;layer<=maxLayer;layer++)
                        for(int row=minRow;row<=maxRow;row++)
                            for(int col=minCol;col<=maxCol;col++)
                            {
                                Piece found=default(Piece);
                                bool has=false;
                                foreach(Piece b in built) if(b.Col==col && b.Row==row && b.Layer==layer) { found=b; has=true; break; }
                                if(!has) continue;
                                int behind=Math.Max(0,site.Anchor-layer);
                                double bright=behind==0?1.0:behind==1?.80:.62;
                                if(found.Tile==Block.Lamp) bright=Math.Max(bright,.96-behind*.05);
                                else
                                {
                                    double glow=0;
                                    foreach(Piece lp in built)
                                    {
                                        if(lp.Tile!=Block.Lamp) continue;
                                        double dx=lp.Col-col, dy=lp.Row-row;
                                        double dist=Math.Sqrt(dx*dx+dy*dy);
                                        if(dist<4.5) glow=Math.Max(glow,1-dist/4.5);
                                    }
                                    bright=Math.Min(1.18,bright+glow*.5);
                                }
                                int bx=(int)site.Start+col*size, by=room.Area.Bottom-(row+1)*size;
                                Lit(g,found.Tile,bx,by,size,bright);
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
                    Lit(g,item.Tile,(int)Math.Round(x-w*.5),(int)Math.Round(y-w*.5),w,1.0);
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
                if(p.Progress<.35) Lit(g,p.Site.Plan.Peek().Tile,(int)hand.X-5,(int)hand.Y-11,15,1.0);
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
