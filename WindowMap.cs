using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;

namespace LittleCoal
{
    // IDs refer to actual windows, not to the pieces left after clipping.
    // Key is set for UI controls: those ledges live inside their host window at Surface.
    struct Ledge
    {
        public readonly IntPtr Id;
        public readonly Rectangle Frame,Wall;
        public readonly int Left,Right;
        public readonly bool Inside;
        public readonly int Surface;
        public readonly string Key;
        public int Top { get { return Surface; } }
        public bool Valid { get { return Id!=IntPtr.Zero; } }
        public bool Control { get { return Key!=null; } }
        public Ledge(IntPtr id, Rectangle frame,int left,int right,bool inside=false)
        {
            Id=id; Frame=Wall=frame; Left=left; Right=right; Inside=inside;
            Surface=inside?frame.Bottom-4:frame.Top;
            Key=null;
        }
        public Ledge(IntPtr id, Rectangle frame,int left,int right,int top,string key,Rectangle wall)
        {
            Id=id; Frame=frame; Left=left; Right=right; Inside=true;
            Surface=top; Wall=wall;
            Key=key??"";
        }
        public bool Contains(double x,double inset)
        {
            if(inset>0 && Control) inset=Math.Min(inset,(Right-Left)*.25);
            return x>=Left+inset && x<=Right-inset;
        }
    }

    struct WindowFrame
    {
        public IntPtr Id;
        public Rectangle Bounds,Client;
        public bool CanStand;
        public bool Ready;
        public WindowFrame(IntPtr id,Rectangle bounds,bool canStand)
        {
            Id=id; Bounds=Client=bounds; CanStand=canStand; Ready=true;
        }
        public WindowFrame(IntPtr id,Rectangle bounds,bool canStand,bool ready)
        {
            Id=id; Bounds=Client=bounds; CanStand=canStand; Ready=ready;
        }
    }

    static class WindowMap
    {
        [StructLayout(LayoutKind.Sequential)]
        struct Rect { public int L,T,R,B; }
        delegate bool Visitor(IntPtr h,IntPtr param);
        [DllImport("user32.dll")] static extern bool EnumWindows(Visitor callback,IntPtr param);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] static extern bool IsZoomed(IntPtr h);
        [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr h,out Rect r);
        [DllImport("user32.dll")] static extern bool ClientToScreen(IntPtr h,ref Point p);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
        [DllImport("user32.dll",EntryPoint="GetWindowLongW")] static extern int Style(IntPtr h,int index);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h,StringBuilder text,int count);
        [DllImport("dwmapi.dll",EntryPoint="DwmGetWindowAttribute")] static extern int Bounds(IntPtr h,int attr,out Rect rect,int size);
        [DllImport("dwmapi.dll",EntryPoint="DwmGetWindowAttribute")] static extern int Cloak(IntPtr h,int attr,out int flags,int size);
        [DllImport("user32.dll",SetLastError=true)] static extern IntPtr SendMessageTimeout(IntPtr h,uint msg,IntPtr wParam,IntPtr lParam,uint flags,uint timeout,out IntPtr result);

        // All five timers run on the same UI thread. Only enumerate once per refresh.
        static readonly Stopwatch clock=Stopwatch.StartNew();
        static readonly List<WindowFrame> windows=new List<WindowFrame>();
        internal static WindowFrame[] Snapshot { get; private set; }
        static readonly StringBuilder kind=new StringBuilder(128);
        static readonly uint self=(uint)Process.GetCurrentProcess().Id;
        static long refreshAt;
        sealed class Watch
        {
            public Rectangle Bounds,Client;
            public long Since,First;
            public bool Admitted;
        }
        // A window that has just appeared (or is still settling) is not a landing place yet.
        // Once admitted it stays admitted for its lifetime, so dragging it later is still fine.
        static readonly Dictionary<IntPtr,Watch> watches=new Dictionary<IntPtr,Watch>();
        internal const int SettleMs=1200;
        internal static bool Responding(IntPtr h,uint timeoutMs)
        {
            IntPtr result;
            return SendMessageTimeout(h,0,IntPtr.Zero,IntPtr.Zero,0x0002,timeoutMs,out result)!=IntPtr.Zero;
        }
        static bool Read(IntPtr h, IntPtr unused)
        {
            uint pid;
            if(!IsWindowVisible(h) || IsIconic(h)) return true;
            GetWindowThreadProcessId(h,out pid);
            if(pid==self) return true;
            int ex=Style(h,-20);
            // Ignore tooltips, click-through overlays and the other desktop pets.
            if((ex & (0x80|0x20|0x08000000))!=0) return true;
            int cloaked;
            if(Cloak(h,14,out cloaked,4)==0 && cloaked!=0) return true;
            Rect r;
            if(Bounds(h,9,out r,16)!=0 || r.R-r.L<40 || r.B-r.T<25) return true;
            kind.Clear();
            GetClassName(h,kind,kind.Capacity);
            string cls=kind.ToString();
            if(cls=="Progman" || cls=="WorkerW" || cls=="Shell_TrayWnd" ||
               cls=="Shell_SecondaryTrayWnd" || cls=="#32768" || cls=="Windows.UI.Core.CoreWindow") return true;
            var frame=new WindowFrame(h,Rectangle.FromLTRB(r.L,r.T,r.R,r.B),!IsZoomed(h));
            Rect client;
            Point origin=Point.Empty;
            frame.Client=Rectangle.Empty;
            if(GetClientRect(h,out client) && ClientToScreen(h,ref origin))
                frame.Client=Rectangle.Intersect(frame.Bounds,new Rectangle(origin.X,origin.Y,client.R,client.B));
            frame.Ready=false;
            windows.Add(frame);
            return true;
        }

        internal static WindowFrame[] RefreshFrames(bool force)
        {
            if(force || clock.ElapsedMilliseconds>=refreshAt)
            {
                windows.Clear();
                EnumWindows(Read,IntPtr.Zero);
                Settle();
                Snapshot=windows.ToArray();
                refreshAt=clock.ElapsedMilliseconds+42;
            }
            return Snapshot;
        }

        // Time from stopwatch; a window must keep the same bounds and client area for
        // SettleMs before pets may land on it or UI Automation may read its controls.
        internal static bool Admission(IntPtr id,Rectangle bounds,Rectangle client,long now)
        {
            Watch w;
            if(!watches.TryGetValue(id,out w))
            {
                w=new Watch { First=now };
                watches[id]=w;
            }
            if(w.Bounds!=bounds || w.Client!=client)
            {
                w.Bounds=bounds; w.Client=client; w.Since=now;
            }
            if(!w.Admitted && now-w.Since>=SettleMs && now-w.First>=SettleMs) w.Admitted=true;
            return w.Admitted;
        }

        static void Settle()
        {
            long now=clock.ElapsedMilliseconds;
            for(int i=0;i<windows.Count;i++)
            {
                WindowFrame f=windows[i];
                f.Ready=Admission(f.Id,f.Bounds,f.Client,now);
                windows[i]=f;
            }
            if(watches.Count>windows.Count)
            {
                var live=new HashSet<IntPtr>();
                foreach(WindowFrame f in windows) live.Add(f.Id);
                var gone=new List<IntPtr>();
                foreach(IntPtr id in watches.Keys) if(!live.Contains(id)) gone.Add(id);
                foreach(IntPtr id in gone) watches.Remove(id);
            }
        }

        public static Ledge[] Capture(Rectangle area,double scale,bool force,string hot=null)
        {
            RefreshFrames(force);
            Ledge[] shelves=Visible(windows,area,scale);
            Ledge[] controls=new Ledge[0];
            if(UiMap.Enabled)
            {
                UiMap.Observe(Snapshot,area,hot);
                controls=UiMap.Visible(Snapshot,area,scale);
            }
            Ledge[] icons=DesktopIconsMap.Ledges(area,scale);
            if(controls.Length==0 && icons.Length==0) return shelves;
            Ledge[] all=new Ledge[shelves.Length+controls.Length+icons.Length];
            shelves.CopyTo(all,0);
            controls.CopyTo(all,shelves.Length);
            icons.CopyTo(all,shelves.Length+controls.Length);
            return all;
        }

        // Enumerated from front to back. Even a maximized window with no usable
        // top edge hides the ledges of other windows behind it.
        internal static Ledge[] Visible(IList<WindowFrame> frames,Rectangle area,double scale)
        {
            var ledges=new List<Ledge>();
            var pieces=new List<Ledge>();
            for(int i=0;i<frames.Count;i++)
            {
                WindowFrame window=frames[i];
                Rectangle r=window.Bounds;
                if(!window.CanStand || !window.Ready || r.Top<area.Top+112*scale || r.Top>area.Bottom-36*scale ||
                   r.Height<55*scale || r.Width<90*scale || !area.IntersectsWith(r)) continue;
                pieces.Clear();
                pieces.Add(new Ledge(window.Id,r,Math.Max(r.Left,area.Left),Math.Min(r.Right,area.Right)));
                for(int j=0;j<i && pieces.Count>0;j++)
                {
                    Rectangle cover=frames[j].Bounds;
                    if(cover.Top>r.Top || cover.Bottom<=r.Top) continue;
                    for(int k=pieces.Count-1;k>=0;k--)
                    {
                        Ledge part=pieces[k];
                        if(cover.Left>=part.Right || cover.Right<=part.Left) continue;
                        pieces.RemoveAt(k);
                        if(cover.Left>part.Left) pieces.Add(new Ledge(part.Id,r,part.Left,cover.Left));
                        if(cover.Right<part.Right) pieces.Add(new Ledge(part.Id,r,cover.Right,part.Right));
                    }
                }
                foreach(Ledge part in pieces)
                    if(part.Right-part.Left>=60*scale) ledges.Add(part);
            }
            return ledges.ToArray();
        }
    }
}
