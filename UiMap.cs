using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Threading;
using System.Windows.Automation;

namespace LittleCoal
{
    // Scan geometry on a worker thread. Only CalculatorPlay can invoke a control.
    // The top edge of each visible control becomes a small ledge pets can climb onto.
    static class UiMap
    {
        internal sealed class Platform
        {
            public IntPtr Window;
            public string Key;
            public Rectangle Offset;
            public AutomationElement Element;
            public bool Hidden;
        }

        sealed class View
        {
            public int Generation;
            public WindowFrame[] Frames;
            public Rectangle Area;
        }

        static readonly object gate=new object();
        static readonly Stopwatch clock=Stopwatch.StartNew();
        static readonly ControlType[] kinds={
            ControlType.Button,ControlType.TabItem,ControlType.MenuItem,ControlType.CheckBox,
            ControlType.RadioButton,ControlType.ComboBox,ControlType.Edit,ControlType.ToolBar,
            ControlType.MenuBar,ControlType.Slider,ControlType.Tab,ControlType.Text,ControlType.ListItem
        };
        static Platform[] latest=new Platform[0];
        static View view;
        static Thread worker;
        static long lastScan;
        static int generation;
        static string trackKey;
        static Thread tracker;
        static volatile bool enabled=true;
        internal static bool Enabled {
            get { return enabled; }
            set { lock(gate) { enabled=value; if(!value) Clear(); } }
        }
        static void Clear()
        {
            generation++;
            view=null;
            latest=new Platform[0];
            trackKey=null;
        }

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern uint GetWindowThreadProcessId(IntPtr handle,out int pid);

        internal static bool AllowControls(string name)
        {
            return !string.IsNullOrWhiteSpace(name) && !name.Contains("哔哩") &&
                name.IndexOf("bilibili",StringComparison.OrdinalIgnoreCase)<0;
        }
        // Never wake Bilibili's accessibility provider, even while it has no title.
        // Keep its normal frame in WindowMap for occlusion and walking.
        static bool CanInspect(IntPtr handle)
        {
            int pid;
            if(!Enabled || GetWindowThreadProcessId(handle,out pid)==0 || pid<=0) return false;
            try {
                using(var app=Process.GetProcessById(pid)) return AllowControls(app.ProcessName);
            } catch(Exception) { return false; }
        }
        internal const int ScanInterval=900;

        internal static void Observe(WindowFrame[] frames,Rectangle area,string hot=null)
        {
            lock(gate)
            {
                if(!Enabled || frames==null || frames.Length==0) { Clear(); return; }
                view=new View { Frames=frames, Area=area, Generation=generation };
                trackKey=hot;
                if(worker==null || !worker.IsAlive)
                {
                    worker=new Thread(Loop);
                    worker.IsBackground=true;
                    worker.Priority=ThreadPriority.BelowNormal;
                    worker.Name="LittleCoal.UiMap";
                    worker.Start();
                }
                if(tracker==null || !tracker.IsAlive)
                {
                    tracker=new Thread(TrackLoop);
                    tracker.IsBackground=true;
                    tracker.Priority=ThreadPriority.BelowNormal;
                    tracker.Name="LittleCoal.UiTrack";
                    tracker.Start();
                }
            }
        }

        // Full scans are ~1 s apart and walk a whole window tree. While a pet stands
        // on (or is jumping to) one platform, follow just that element's rectangle at
        // ~50 Hz so scrolling text doesn't leave the pet hanging until the next scan.
        static void TrackLoop()
        {
            while(true)
            {
                string hot;
                lock(gate) { hot=trackKey; }
                if(hot!=null) { try { RefreshHot(hot); } catch(Exception) { } }
                Thread.Sleep(hot!=null?20:60);
            }
        }

        static void RefreshHot(string key)
        {
            Platform target=null;
            lock(gate)
            {
                for(int i=0;i<latest.Length;i++)
                    if(latest[i].Key==key) { target=latest[i]; break; }
            }
            if(target==null || target.Element==null) return;
            WindowFrame[] frames=WindowMap.Snapshot;
            if(frames==null) return;
            Rectangle host=Rectangle.Empty;
            bool found=false;
            for(int i=0;i<frames.Length;i++)
                if(frames[i].Id==target.Window) { host=frames[i].Bounds; found=true; break; }
            if(!found) return;
            try
            {
                object off=target.Element.GetCurrentPropertyValue(AutomationElement.IsOffscreenProperty);
                if(off is bool && (bool)off) { SetLive(target,true,Rectangle.Empty); return; }
                object box=target.Element.GetCurrentPropertyValue(AutomationElement.BoundingRectangleProperty);
                if(!(box is System.Windows.Rect)) return;
                System.Windows.Rect r=(System.Windows.Rect)box;
                if(double.IsNaN(r.X)||double.IsInfinity(r.X)||double.IsNaN(r.Y)||double.IsInfinity(r.Y)||
                   double.IsNaN(r.Width)||double.IsInfinity(r.Width)||double.IsNaN(r.Height)||double.IsInfinity(r.Height)) return;
                SetLive(target,false,new Rectangle((int)Math.Round(r.Left)-host.Left,(int)Math.Round(r.Top)-host.Top,
                    (int)Math.Round(r.Width),(int)Math.Round(r.Height)));
            }
            catch(Exception) { }
        }

        static void SetLive(Platform target,bool hidden,Rectangle offset)
        {
            lock(gate)
            {
                if(!Enabled) return;
                for(int i=0;i<latest.Length;i++)
                    if(latest[i]==target)
                    {
                        target.Hidden=hidden;
                        if(!hidden) target.Offset=offset;
                        return;
                    }
            }
        }

        static void Loop()
        {
            while(true)
            {
                View current=null;
                lock(gate)
                {
                    if(view!=null && clock.ElapsedMilliseconds-lastScan>=ScanInterval)
                    {
                        current=view;
                        view=null;
                        lastScan=clock.ElapsedMilliseconds;
                    }
                }
                if(current!=null)
                {
                    try { Scan(current); } catch(Exception) { }
                }
                Thread.Sleep(120);
            }
        }

        static void Scan(View current)
        {
            var foundPlatforms=new List<Platform>();
            int budget=4;
            WindowFrame[] frames=current.Frames;
            for(int i=0;i<frames.Length && budget>0;i++)
            {
                WindowFrame window=frames[i];
                if(!window.Ready || !CanInspect(window.Id)) continue;
                if(!window.Bounds.IntersectsWith(current.Area)) continue;
                if(window.Bounds.Width<120 || window.Bounds.Height<90) continue;
                budget--;
                ScanWindow(window,foundPlatforms);
            }
            Platform[] result=foundPlatforms.ToArray();
            lock(gate) { if(Enabled && generation==current.Generation) latest=result; }
        }

        // Long wrapped chat text (outside a bubble container) is a solid strip a pet
        // can stand on. Short labels, timestamps and button captions stay labels.
        internal static bool TextLedge(int width,int height)
        {
            return width>=200 && height>=16 && height<=600 && width<=2000;
        }
        // The chat bubbles are plain Groups in the ControlView tree; only the RawView
        // keeps the class name (e.g. ve6bba_bubble) around the message text.
        static AutomationElement BubbleOf(AutomationElement el)
        {
            AutomationElement walk=el;
            for(int i=0;i<4 && walk!=null;i++)
            {
                try { walk=TreeWalker.RawViewWalker.GetParent(walk); } catch(Exception) { return null; }
                if(walk==null) return null;
                string cls=walk.GetCurrentPropertyValue(AutomationElement.ClassNameProperty) as string;
                if(!string.IsNullOrEmpty(cls) && cls.IndexOf("bubble",StringComparison.OrdinalIgnoreCase)>=0) return walk;
            }
            return null;
        }

        static void ScanWindow(WindowFrame window,List<Platform> into)
        {
            // A window that is still loading may not answer window messages; walking its
            // automation tree at that moment can stall the application, so wait for it.
            if(!Enabled || !WindowMap.Responding(window.Id,150)) return;
            try
            {
                AutomationElement root=AutomationElement.FromHandle(window.Id);
                if(root==null) return;
                try { CalculatorPlay.Observe(window.Id,root); } catch(Exception) { }
                var tests=new Condition[kinds.Length];
                for(int i=0;i<kinds.Length;i++)
                    tests[i]=new PropertyCondition(AutomationElement.ControlTypeProperty,kinds[i]);
                Condition any=new OrCondition(tests);
                AutomationElementCollection hits=root.FindAll(TreeScope.Descendants,any);
                if(hits==null || hits.Count==0) return;
                var keys=new Dictionary<string,bool>();
                int count=0;
                for(int i=0;i<hits.Count && count<256;i++)
                {
                    try
                    {
                        AutomationElement el=hits[i];
                        object off=el.GetCurrentPropertyValue(AutomationElement.IsOffscreenProperty);
                        if(off is bool && (bool)off) continue;
                        object box=el.GetCurrentPropertyValue(AutomationElement.BoundingRectangleProperty);
                        if(!(box is System.Windows.Rect)) continue;
                        System.Windows.Rect r=(System.Windows.Rect)box;
                        if(double.IsNaN(r.X)||double.IsInfinity(r.X)||double.IsNaN(r.Y)||double.IsInfinity(r.Y)||
                           double.IsNaN(r.Width)||double.IsNaN(r.Height)) continue;
                        int left=(int)Math.Round(r.Left)-window.Bounds.Left;
                        int top=(int)Math.Round(r.Top)-window.Bounds.Top;
                        int width=(int)Math.Round(r.Width), height=(int)Math.Round(r.Height);
                        ControlType hitType=el.GetCurrentPropertyValue(AutomationElement.ControlTypeProperty) as ControlType;
                        if(hitType==ControlType.Text)
                        {
                            AutomationElement bubble=null;
                            try { bubble=BubbleOf(el); } catch(Exception) { }
                            if(bubble!=null)
                            {
                                object bubbleBox=bubble.GetCurrentPropertyValue(AutomationElement.BoundingRectangleProperty);
                                if(!(bubbleBox is System.Windows.Rect)) continue;
                                System.Windows.Rect br=(System.Windows.Rect)bubbleBox;
                                if(double.IsNaN(br.X)||double.IsInfinity(br.X)||double.IsNaN(br.Y)||double.IsInfinity(br.Y)||
                                   double.IsNaN(br.Width)||double.IsNaN(br.Height)) continue;
                                left=(int)Math.Round(br.Left)-window.Bounds.Left;
                                top=(int)Math.Round(br.Top)-window.Bounds.Top;
                                width=(int)Math.Round(br.Width); height=(int)Math.Round(br.Height);
                                el=bubble;
                            }
                            else if(!TextLedge(width,height)) continue;
                        }
                        else if(hitType==ControlType.ListItem && !TextLedge(width,height)) continue;
                        if(width<18 || height<8 || width>4000 || height>2000) continue;
                        if(top<-8 || top>window.Bounds.Height || left+width<0 || left>window.Bounds.Width) continue;
                        string key=null;
                        object ids=el.GetCurrentPropertyValue(AutomationElement.RuntimeIdProperty);
                        int[] rid=ids as int[];
                        if(rid!=null && rid.Length>0) key=string.Join(".",rid);
                        if(string.IsNullOrEmpty(key))
                        {
                            ControlType type=el.GetCurrentPropertyValue(AutomationElement.ControlTypeProperty) as ControlType;
                            key=(type==null?"ui":type.ProgrammaticName)+"@"+left+","+top;
                        }
                        if(keys.ContainsKey(key)) continue;
                        keys[key]=true;
                        into.Add(new Platform { Window=window.Id, Key=key, Offset=new Rectangle(left,top,width,height), Element=el });
                        count++;
                    }
                    catch(Exception) { }
                }
            }
            catch(Exception) { }
        }

        internal static Ledge[] Visible(IList<WindowFrame> frames,Rectangle area,double scale)
        {
            lock(gate) return Project(frames,area,scale,latest);
        }

        // Turns scanned control rectangles into ledges for the current window layout.
        // Rectangles are clipped to the host window, cut by windows in front of it and
        // kept only where the pet has headroom and a usable width to stand on.
        internal static Ledge[] Project(IList<WindowFrame> frames,Rectangle area,double scale,Platform[] platforms)
        {
            if(platforms==null || platforms.Length==0) return new Ledge[0];
            var ledges=new List<Ledge>();
            var pieces=new List<Rectangle>();
            for(int i=0;i<frames.Count;i++)
            {
                WindowFrame window=frames[i];
                if(!window.Ready) continue;
                Rectangle bounds=window.Bounds;
                if(!bounds.IntersectsWith(area)) continue;
                for(int p=0;p<platforms.Length;p++)
                {
                    Platform platform=platforms[p];
                    if(platform.Window!=window.Id || platform.Hidden) continue;
                    Rectangle r=platform.Offset;
                    r.Offset(bounds.Location);
                    Rectangle wall=r;
                    r=Rectangle.Intersect(r,Rectangle.Intersect(bounds,area));
                    if(r.Width<30*scale || r.Height<=0) continue;
                    if(r.Top<bounds.Top+108*scale || r.Top<area.Top+108*scale || r.Top>area.Bottom-20*scale) continue;
                    pieces.Clear();
                    pieces.Add(r);
                    for(int j=0;j<i && pieces.Count>0;j++)
                    {
                        Rectangle cover=frames[j].Bounds;
                        if(cover.Top>r.Top || cover.Bottom<=r.Top) continue;
                        for(int k=pieces.Count-1;k>=0;k--)
                        {
                            Rectangle part=pieces[k];
                            if(cover.Left>=part.Right || cover.Right<=part.Left) continue;
                            pieces.RemoveAt(k);
                            if(cover.Left>part.Left)
                                pieces.Add(new Rectangle(part.Left,part.Top,cover.Left-part.Left,part.Height));
                            if(cover.Right<part.Right)
                                pieces.Add(new Rectangle(cover.Right,part.Top,part.Right-cover.Right,part.Height));
                        }
                    }
                    foreach(Rectangle part in pieces)
                        if(part.Width>=30*scale)
                            ledges.Add(new Ledge(window.Id,bounds,part.Left,part.Right,part.Top,platform.Key,wall));
                }
            }
            return ledges.ToArray();
        }
    }
}
