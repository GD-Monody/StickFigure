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

        public static void Tile(Graphics g,Block b,int x,int y,int width)
        {
            if(!MinecraftArt.Ready || b==Block.Air) return;
            Sprite(g,MinecraftArt.Get(b),x,y,width);
        }
        internal static void Tinted(Graphics g,Bitmap texture,int x,int y,int width,Color color)
        {
            if(texture==null) return;
            var state=g.Save();
            g.InterpolationMode=InterpolationMode.NearestNeighbor;
            g.PixelOffsetMode=PixelOffsetMode.Half;
            using(var colors=new ImageAttributes())
            {
                colors.SetColorMatrix(new ColorMatrix {Matrix00=color.R/255f,Matrix11=color.G/255f,
                    Matrix22=color.B/255f,Matrix33=color.A/255f});
                g.DrawImage(texture,new Rectangle(x,y,width,width),0,0,texture.Width,texture.Height,GraphicsUnit.Pixel,colors);
            }
            g.Restore(state);
        }
        public static void Sprite(Graphics g,Bitmap texture,int x,int y,int width)
        {
            if(texture==null) return;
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

        public static void Draw(Graphics g,Studio room,bool includeSeat=true)
        {
            if(!room.Visible) return;
            if(includeSeat && room.Sofa)
            {
                var saved=g.Save();
                g.TranslateTransform((float)room.Couch,room.CouchY);
                g.ScaleTransform((float)room.Scale,(float)room.Scale);
                Drawing.Couch(g);
                g.Restore(saved);
            }
            // Desktop plots share one mask, including the flying blocks and
            // placement effects. Restore it before painting window-owned plots.
            var desktop=g.Save();
            if(room.DesktopBehind)
                foreach(WindowFrame w in room.Frames)
                    if(w.Bounds.IntersectsWith(room.Area)) g.ExcludeClip(w.Bounds);
            if(!g.IsVisibleClipEmpty)
                foreach(Plot site in room.Plots)
                    if(site.Occupied && !site.Hidden) DrawSite(g,room,site);
            g.Restore(desktop);
            foreach(Plot site in room.Windows)
            {
                if(site.Hidden || !site.Occupied) continue;
                var state=g.Save();
                g.SetClip(site.Client,CombineMode.Intersect);
                foreach(WindowFrame w in room.Frames)
                {
                    if(w.Id==site.Host) break;
                    if(w.Bounds.IntersectsWith(site.Client)) g.ExcludeClip(w.Bounds);
                }
                DrawSite(g,room,site);
                g.Restore(state);
            }
        }

        static void DrawSite(Graphics g,Studio room,Plot site)
        {
            int size=site.Size;
            GraphicsState rotor=null;
            var lights=site.Built.FindAll(tile=>tile.Tile==Block.Lamp || tile.Tile==Block.LitLamp);
            // Commit order already matches the painter's order. Each tile is drawn once.
            foreach(Piece tile in site.Built)
            {
                if(rotor==null && site.Turning && tile.Layer==Plot.Front && tile.Detail=='w')
                {
                    rotor=g.Save();
                    float pivotX=site.Start+8.5f*size,pivotY=site.Floor-10.5f*size;
                    g.TranslateTransform(pivotX,pivotY);
                    g.RotateTransform((float)((room.Time*16)%360));
                    g.TranslateTransform(-pivotX,-pivotY);
                }
                int behind=Math.Max(0,site.Anchor-tile.Layer);
                double bright=behind==0?1.0:behind==1?.80:.62;
                if(tile.Tile==Block.Lamp || tile.Tile==Block.LitLamp) bright=Math.Max(bright,.96-behind*.05);
                else
                {
                    double glow=0;
                    foreach(Piece lp in lights)
                    {
                        double dx=lp.Col-tile.Col, dy=lp.Row-tile.Row;
                        double dist=Math.Sqrt(dx*dx+dy*dy);
                        if(dist<4.5) glow=Math.Max(glow,1-dist/4.5);
                    }
                    bright=Math.Min(1.18,bright+glow*.5);
                }
                int bx=site.Start+tile.Col*size, by=site.Floor-(tile.Row+1)*size;
                if(site.Guest!=null && site.Guest.Action==Act.Visit &&
                    (tile.Tile==Block.Door || tile.Tile==Block.DoorTop) && tile.Col==site.DoorColumn)
                {
                    var door=g.Save();
                    g.FillRectangle(Brushes.SaddleBrown,bx,by,size,size);
                    g.TranslateTransform(bx,by);
                    g.ScaleTransform((float)(1-.9*site.Guest.DoorOpen),1);
                    Lit(g,tile.Tile,0,0,size,bright);
                    g.Restore(door);
                }
                else if(tile.Detail!='\0') MillArt.Draw(g,tile,bx,by,size,bright);
                else Lit(g,tile.Tile,bx,by,size,bright);
            }
            if(rotor!=null) g.Restore(rotor);
            Pet p=site.Worker;
            if(p==null || p.Action!=Act.Work || site.Plan.Count==0) return;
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
        int rendered=-1,height;
        long nextScreen;
        public Backdrop(Studio shared)
        {
            room=shared;
            ShowInTaskbar=false;
            TopMost=true;
            FormBorderStyle=FormBorderStyle.None;
            StartPosition=FormStartPosition.Manual;
            Text="五色 · 沙发与方块";
            layer=new Layer(room.Area.Width,height=room.Height);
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
                    layer=new Layer(bounds.Width,height=room.Height);
                }
            }
            room.SyncWindows(room.MaskDesktop ? WindowMap.RefreshFrames(false) : WindowMap.Snapshot);
            int needed=room.Height;
            if(needed>height || needed<height-3*room.Unit)
            {
                layer.Dispose();
                height=Math.Min(room.Area.Height,needed+room.Unit);
                layer=new Layer(room.Area.Width,height);
                rendered=-1;
            }
            bool animating=false;
            foreach(Plot site in room.AllPlots)
                if(!site.Hidden && (site.Worker!=null && site.Worker.Action==Act.Work ||
                    site.Guest!=null && site.Guest.Action==Act.Visit || site.Turning)) { animating=true; break; }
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
