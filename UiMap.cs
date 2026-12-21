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
            ControlType.MenuBar,ControlType.Slider,ControlType.Tab
        };
        static Platform[] latest=new Platform[0];
        static View view;
        static Thread worker;
        static long lastScan;
        static int generation;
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

        internal static void Observe(WindowFrame[] frames,Rectangle area)
        {
            lock(gate)
            {
                if(!Enabled || frames==null || frames.Length==0) { Clear(); return; }
                view=new View { Frames=frames, Area=area, Generation=generation };
                if(worker==null || !worker.IsAlive)
                {
                    worker=new Thread(Loop);
                    worker.IsBackground=true;
                    worker.Priority=ThreadPriority.BelowNormal;
                    worker.Name="LittleCoal.UiMap";
                    worker.Start();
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
                for(int i=0;i<hits.Count && count<64;i++)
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
                        into.Add(new Platform { Window=window.Id, Key=key, Offset=new Rectangle(left,top,width,height) });
                        count++;
                    }
                    catch(Exception) { }
                }
            }
            catch(Exception) { }
        }

        internal static Ledge[] Visible(IList<WindowFrame> frames,Rectangle area,double scale)
        {
            Platform[] platforms;
            lock(gate) platforms=latest;
            return Project(frames,area,scale,platforms);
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
                    if(platform.Window!=window.Id) continue;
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
