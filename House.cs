using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Diagnostics;
using System.Windows.Forms;
using System.Runtime.InteropServices;

namespace LittleCoal
{
    // The house borrows the cast. The five real windows keep their current jobs,
    // routes and animation clocks suspended until the house is minimized.
    sealed class HouseWindow : Form
    {
        readonly Desktop[] team;
        readonly Studio room;
        readonly Timer timer=new Timer();
        readonly Stopwatch watch=new Stopwatch();
        readonly Episodes play=new Episodes();
        int selection, hover=-1;
        bool borrowed, outdoor;
        double nextEvent=94;
        double nextHide=140;
        int lastSlot=-1;
        public bool Showing {get{return borrowed;}}
        public bool Outside {get{return outdoor;}}
        internal static readonly string[] Titles={"在家","恶作剧","练习场","开饭啦","矿车","放映室"};
        [StructLayout(LayoutKind.Sequential)] struct LastInput {public uint size,tick;}
        [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LastInput input);
        static bool Idle()
        {
            var input=new LastInput{size=8};
            return GetLastInputInfo(ref input) && unchecked((uint)Environment.TickCount-input.tick)>55000;
        }
        internal static int Slot(int hour)
        {
            if(hour<6 || hour>=23) return 4;
            if(hour<10) return 1;
            if(hour>=11 && hour<14) return 2;
            if(hour>=19) return 3;
            return 0;
        }
        internal bool ShouldHide()
        {
            if(room.Time<nextHide) return false;
            nextHide=room.Time+180+room.Rng.Next(120);
            return Idle() && room.Visible;
        }
        internal void Schedule()
        {
            if(borrowed || room.Time<nextEvent || !room.Daily || !room.Visible) return;
            nextEvent=room.Time+8;
            int slot=Slot(DateTime.Now.Hour);
            if(slot!=lastSlot && slot!=0)
            {
                if(slot==1 || slot==4)
                {
                    bool any=false;
                    foreach(var d in team) if(d.Available && d.pet.FreeToPlay)
                    {
                        d.pet.DailyAction(slot==1?Act.Stretch:Act.Sleep);
                        any=true;
                    }
                    if(any) lastSlot=slot;
                    return;
                }
                if(!Array.TrueForAll(team,d=>d!=null && d.Available)) return;
                lastSlot=slot;
                RunOutside(slot==2?3:5);
            }
            else if(Idle() && Array.TrueForAll(team,d=>d!=null && d.Available))
                RunOutside(1+room.Rng.Next(4));
            else { lastSlot=slot; return; }
            nextEvent=room.Time+145+room.Rng.Next(110);
        }

        internal HouseWindow(Desktop[] actors,Studio studio)
        {
            team=actors; room=studio; room.House=this;
            Text="五色小屋";
            Icon=team[2].Icon;
            AutoScaleMode=AutoScaleMode.None;
            StartPosition=FormStartPosition.CenterScreen;
            BackColor=Color.FromArgb(33,34,38);
            DoubleBuffered=true;
            MinimumSize=new Size(440,348);
            float k=(float)Math.Min(.76*room.Scale,Math.Min(room.Area.Width/950.0,room.Area.Height/730.0));
            ClientSize=new Size((int)(820*k),(int)(562*k));
            timer.Interval=33;
            timer.Tick+=delegate {
                if(outdoor)
                {
                    if(watch.Elapsed.TotalSeconds>=Episodes.Length(selection)) EndOutside();
                    else room.Revision++;
                }
                else if(Visible && WindowState!=FormWindowState.Minimized) Invalidate();
            };
            VisibleChanged+=delegate { Sync(); };
            Resize+=delegate { if(IsHandleCreated) Sync(); };
            FormClosing+=delegate(object sender,FormClosingEventArgs e){
                if(e.CloseReason==CloseReason.UserClosing) { e.Cancel=true; Hide(); }
            };
            MouseLeave+=delegate {hover=-1; Invalidate();};
        }
        void Sync()
        {
            if(outdoor && Visible && WindowState!=FormWindowState.Minimized)
            {
                outdoor=false; selection=0; watch.Restart(); room.Revision++;
            }
            bool active=outdoor || Visible && WindowState!=FormWindowState.Minimized;
            if(active==borrowed) return;
            borrowed=active;
            if(active) {watch.Start(); timer.Start();}
            else {watch.Stop(); timer.Stop(); nextEvent=Math.Max(nextEvent,room.Time+35);}
            foreach(var d in team) if(d!=null && !d.IsDisposed) d.InHouse(active);
            room.Revision++;
        }
        public void Open()
        {
            if(outdoor) EndOutside();
            if(!Visible) Show();
            if(WindowState==FormWindowState.Minimized) WindowState=FormWindowState.Normal;
            Sync(); Activate();
        }
        public void Return()
        {
            if(outdoor) EndOutside();
            if(Visible && WindowState!=FormWindowState.Minimized) WindowState=FormWindowState.Minimized;
            Sync();
        }
        public void RunOutside(int index)
        {
            if(Visible) Hide();
            selection=index; outdoor=true; watch.Restart(); Sync();
            nextEvent=room.Time+180;
        }
        void EndOutside()
        {
            outdoor=false; selection=0; watch.Reset(); Sync();
        }
        public void DrawOutside(Graphics g)
        {
            if(!outdoor) return;
            var state=g.Save();
            float scale=(float)Math.Min(room.Scale*1.22,room.Area.Width/820.0);
            float width=room.Area.Width/scale;
            g.TranslateTransform(room.Area.Left+(room.Area.Width-820*scale)/2,room.Area.Bottom-496*scale);
            g.ScaleTransform(scale,scale);
            play.Draw(g,selection,watch.Elapsed.TotalSeconds,false,width);
            g.Restore(state);
        }
        float Zoom {get{return Math.Min(ClientSize.Width/820f,ClientSize.Height/562f);}}
        int Hit(Point p)
        {
            float z=Zoom;
            if(z<=0) return -1;
            float x=(p.X-ClientSize.Width*.5f)/z+410, y=(p.Y-ClientSize.Height*.5f)/z+281;
            return y>507 && y<562 && x>=8 && x<812 ? (int)((x-8)/134) : -1;
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            int id=Hit(e.Location);
            if(id!=hover) {hover=id; Cursor=id<0?Cursors.Default:Cursors.Hand; Invalidate();}
        }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            int id=Hit(e.Location);
            if(id>=0 && e.Button==MouseButtons.Left) {selection=id;watch.Restart();Invalidate();}
        }
        internal static void Render(Graphics g,Episodes episodes,int index,double t,int hot)
        {
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.FillRectangle(Brushes.Black,0,0,820,506);
            g.FillRectangle(Brushes.White,10,10,800,486);
            var state=g.Save();
            g.SetClip(new Rectangle(10,10,800,486),CombineMode.Intersect);
            episodes.Draw(g,index,t,true,820);
            g.Restore(state);
            using(var bg=new SolidBrush(Color.FromArgb(33,34,38))) g.FillRectangle(bg,0,506,820,56);
            using(var font=new Font("Microsoft YaHei UI",19,FontStyle.Bold,GraphicsUnit.Pixel))
            using(var format=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center})
            {
                for(int i=0;i<Titles.Length;i++)
                {
                    float x=8+i*134;
                    if(i==hot || i==index)
                    {
                        using(var brush=new SolidBrush(Color.FromArgb(i==index?58:45,47,43)))
                            g.FillRectangle(brush,x,512,130,44);
                    }
                    if(i==index) g.FillRectangle(Brushes.DarkOrange,x+38,554,54,3);
                    g.DrawString(Titles[i],font,i==index?Brushes.Orange:Brushes.WhiteSmoke,
                        new RectangleF(x,510,130,44),format);
                }
            }
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            float k=Zoom;
            if(k<=0 || outdoor) return;
            var g=e.Graphics;
            g.TranslateTransform((ClientSize.Width-820*k)*.5f,(ClientSize.Height-562*k)*.5f);
            g.ScaleTransform(k,k);
            Render(g,play,selection,watch.Elapsed.TotalSeconds,hover);
        }
        protected override void Dispose(bool disposing)
        {
            if(disposing) {timer.Dispose();room.House=null;}
            base.Dispose(disposing);
        }
    }
}
