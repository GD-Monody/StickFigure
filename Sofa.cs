using System;
using System.Drawing;
using System.Windows.Forms;

namespace LittleCoal
{
    sealed partial class Studio
    {
        bool sofa=true,couchPlaced;
        public bool Sofa {
            get { return sofa; }
            set { if(sofa!=value) { sofa=value; Revision++; } }
        }
        public int Couch { get; private set; }
        public int CouchY { get; private set; }
        public Rectangle SofaRect {
            get { return new Rectangle(Couch,CouchY-(int)Math.Ceiling(99*Scale),
                (int)Math.Ceiling(320*Scale),(int)Math.Ceiling(99*Scale)); }
        }
        public void MoveSofa(double x,double y)
        {
            Couch=(int)Math.Round(Pet.Limit(x,Area.Left,Area.Right-320*Scale));
            CouchY=(int)Math.Round(Pet.Limit(y,Area.Top+112*Scale,Area.Bottom));
            couchPlaced=true;
            Revision++;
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
        readonly ContextMenuStrip menu=new ContextMenuStrip();
        readonly Timer timer=new Timer();
        Point grab;
        bool dragging,painted;
        Rectangle last;
        public SofaWindow(Studio studio)
        {
            room=studio;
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
            timer.Tick+=delegate { RefreshSeat(); };
            Shown+=delegate { RefreshSeat(); timer.Start(); };
        }
        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams {
            get { var cp=base.CreateParams; cp.ExStyle|=0x08080080; return cp; }
        }
        void RefreshSeat()
        {
            bool visible=room.Sofa && room.Visible;
            if(!visible) { if(Visible) Hide(); painted=false; return; }
            if(!Visible) Show();
            if(!painted || last!=room.SofaRect)
            {
                layer.PaintSeat(Handle,room);
                painted=true;
                last=room.SofaRect;
            }
        }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            if(e.Button==MouseButtons.Right) { menu.Show(Cursor.Position); return; }
            if(e.Button!=MouseButtons.Left) return;
            Point p=Cursor.Position;
            grab=new Point(p.X-room.Couch,p.Y-room.CouchY);
            dragging=true;
            Capture=true;
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            if(!dragging) return;
            Point p=Cursor.Position;
            room.MoveSofa(p.X-grab.X,p.Y-grab.Y);
            RefreshSeat();
        }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            if(e.Button==MouseButtons.Left) { dragging=false; Capture=false; }
        }
        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            if(!Capture) dragging=false;
            base.OnMouseCaptureChanged(e);
        }
        protected override void Dispose(bool disposing)
        {
            if(disposing) { timer.Dispose(); menu.Dispose(); layer.Dispose(); }
            base.Dispose(disposing);
        }
    }
}
