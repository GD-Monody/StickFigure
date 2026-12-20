using System;
using System.Drawing;
using System.Diagnostics;
using System.Windows.Forms;

namespace LittleCoal
{
    sealed partial class Studio
    {
        bool sofa=true,couchPlaced;
        Ledge sofaSupport;
        double sofaBottom,sofaSpeed;
        public bool Sofa {
            get { return sofa; }
            set { if(sofa!=value) { sofa=value; DetachSofa(); Revision++; } }
        }
        public int Couch { get; private set; }
        public int CouchY { get; private set; }
        internal bool SofaFalling { get { return !sofaSupport.Valid && CouchY<Area.Bottom; } }
        public Rectangle SofaRect {
            get { return new Rectangle(Couch,CouchY-(int)Math.Ceiling(99*Scale),
                (int)Math.Ceiling(320*Scale),(int)Math.Ceiling(99*Scale)); }
        }
        public void MoveSofa(double x,double y)
        {
            Couch=(int)Math.Round(Pet.Limit(x,Area.Left,Area.Right-320*Scale));
            CouchY=(int)Math.Round(Pet.Limit(y,Area.Top+112*Scale,Area.Bottom));
            couchPlaced=true;
            DetachSofa();
        }
        internal void DetachSofa()
        {
            sofaSupport=new Ledge();
            sofaBottom=CouchY;
            sofaSpeed=0;
        }

        // Require a continuous strip under the middle half of the seat.
        bool SupportsSofa(Ledge ledge,int left)
        {
            return !ledge.Inside && ledge.Contains(left+160*Scale,80*Scale);
        }

        internal void StepSofa(double dt,Ledge[] ledges)
        {
            if(!Sofa || !Visible || CouchY>=Area.Bottom) return;
            if(sofaSupport.Valid)
            {
                foreach(var edge in ledges)
                {
                    if(edge.Id!=sofaSupport.Id) continue;
                    int x=Couch+edge.Frame.Left-sofaSupport.Frame.Left;
                    if(x<Area.Left || x+SofaRect.Width>Area.Right || !SupportsSofa(edge,x)) continue;
                    Couch=x;
                    sofaBottom=CouchY=edge.Top;
                    sofaSupport=edge;
                    return;
                }
                sofaSupport=new Ledge();
            }

            // Sweep the whole descent. Z order differs from the order of heights.
            double gravity=2450*Scale;
            double next=sofaBottom+sofaSpeed*dt+gravity*dt*dt*.5;
            sofaSpeed+=gravity*dt;
            int floor=Area.Bottom;
            foreach(var edge in ledges)
            {
                if(edge.Top<sofaBottom || edge.Top>next || edge.Top>=floor || !SupportsSofa(edge,Couch)) continue;
                floor=edge.Top;
                sofaSupport=edge;
            }
            sofaBottom=Math.Min(next,floor);
            if(sofaBottom==floor) sofaSpeed=0;
            CouchY=(int)Math.Floor(sofaBottom);
        }
        public void ResetSofa()
        {
            Sofa=true;
            MoveSofa(Area.Left+12*Scale,Area.Bottom);
        }
    }

    // A separate layered window gives only the visible upholstery a mouse target.
    // Buildings and the transparent corners still pass input to the desktop.
    sealed class SofaWindow : Form
    {
        readonly Studio room;
        readonly Layer layer;
        readonly Desktop[] team;
        readonly Stopwatch elapsed=Stopwatch.StartNew();
        readonly ContextMenuStrip menu=new ContextMenuStrip();
        readonly Timer timer=new Timer();
        Point grab;
        bool dragging,painted;
        Rectangle last;
        WindowFrame[] seatFrames;
        public SofaWindow(Studio studio,Desktop[] team)
        {
            room=studio;
            this.team=team;
            ShowInTaskbar=false;
            TopMost=true;
            FormBorderStyle=FormBorderStyle.None;
            StartPosition=FormStartPosition.Manual;
            Text="五色 · 沙发";
            Cursor=Cursors.SizeAll;
            layer=new Layer(room.SofaRect.Width,room.SofaRect.Height);
            menu.Items.Add("移走沙发",null,delegate {room.Sofa=false; RefreshSeat();});
            menu.Items.Add("放回左下角",null,delegate {room.ResetSofa(); RefreshSeat();});
            timer.Interval=40;
            timer.Tick+=delegate {
                double dt=Math.Min(.07,elapsed.Elapsed.TotalSeconds);
                elapsed.Restart();
                if(!dragging && room.Visible && room.Sofa && room.CouchY<room.Area.Bottom)
                    room.StepSofa(dt,WindowMap.Visible(WindowMap.RefreshFrames(false),room.Area,room.Scale));
                RefreshSeat();
            };
            Shown+=delegate { RefreshSeat(); timer.Start(); };
        }
        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams {
            get { var cp=base.CreateParams; cp.ExStyle|=0x08080080; return cp; }
        }
        protected override void WndProc(ref Message m)
        {
            // Accept the click without activating the sofa over its occupants.
            if(m.Msg==0x21) { m.Result=(IntPtr)3; return; } // WM_MOUSEACTIVATE, MA_NOACTIVATE
            base.WndProc(ref m);
        }
        void RaisePets()
        {
            foreach(var d in team)
                if(d!=null && !d.IsDisposed && d.Visible) d.BringToFront();
        }
        static bool SameMask(WindowFrame[] a,WindowFrame[] b)
        {
            if(a==b) return true;
            if(a==null || b==null || a.Length!=b.Length) return false;
            for(int i=0;i<a.Length;i++)
                if(a[i].Id!=b[i].Id || a[i].Bounds!=b[i].Bounds) return false;
            return true;
        }
        void RefreshSeat()
        {
            bool visible=room.Sofa && room.Visible;
            timer.Interval=visible && !dragging && room.SofaFalling ? 16 : 40;
            if(!visible) { if(Visible) Hide(); painted=false; return; }
            if(!Visible) Show();
            WindowFrame[] frames=room.DesktopBehind ? WindowMap.RefreshFrames(false) : null;
            bool maskChanged=!SameMask(frames,seatFrames);
            if(!painted || last!=room.SofaRect || maskChanged)
            {
                // Moving the seat keeps its Z order. Repaint it only when the seat
                // or the covering windows change, so windows also hide the sofa.
                if(painted && last!=room.SofaRect) Location=room.SofaRect.Location;
                layer.PaintSeat(Handle,room,frames);
                seatFrames=frames;
                if(!painted) RaisePets();
                // Reposition occupants now, without waiting for their animation timers.
                foreach(var d in team)
                    if(d!=null && !d.IsDisposed && d.Visible) d.SyncSeat();
                painted=true;
                last=room.SofaRect;
            }
        }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            if(e.Button==MouseButtons.Right) { menu.Show(Cursor.Position); return; }
            if(e.Button!=MouseButtons.Left) return;
            BeginDrag(Cursor.Position);
        }
        internal void BeginDrag(Point p)
        {
            RaisePets();
            room.DetachSofa();
            grab=new Point(p.X-room.Couch,p.Y-room.CouchY);
            dragging=true;
            Capture=true;
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            DragTo(Cursor.Position);
        }
        internal void DragTo(Point p)
        {
            if(!dragging) return;
            room.MoveSofa(p.X-grab.X,p.Y-grab.Y);
            RefreshSeat();
        }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            if(e.Button==MouseButtons.Left) EndDrag();
        }
        internal void EndDrag()
        {
            if(!dragging) return;
            dragging=false;
            Capture=false;
            elapsed.Restart();
            RefreshSeat();
        }
        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            if(!Capture) EndDrag();
            base.OnMouseCaptureChanged(e);
        }
        protected override void Dispose(bool disposing)
        {
            if(disposing) { timer.Dispose(); menu.Dispose(); layer.Dispose(); }
            base.Dispose(disposing);
        }
    }
}
