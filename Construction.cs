using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;

namespace LittleCoal
{
    sealed partial class Plot
    {
        public IntPtr Host;
        public Rectangle Client;
        public int Floor,Size;
        public double Fraction;
        public bool Hidden;
        public bool InWindow { get { return Host!=IntPtr.Zero; } }
        public bool Occupied { get { return Worker!=null || Built.Count>0 || Plan.Count>0; } }
        public Rectangle Footprint { get { return new Rectangle((int)Start,Floor-10*Size,9*Size,10*Size); } }

        // One character per block. Rows run from the foundation upwards on each layer.
        const string letters="sptwdlgrbafhcekm";
        static readonly Block[] materials={
            Block.Stone,Block.Plank,Block.Timber,Block.WhiteWool,Block.DarkOak,
            Block.Lamp,Block.Glass,Block.Roof,Block.Brick,Block.Leaf,Block.Furnace,
            Block.Shelf,Block.Bench,Block.Gem,Block.StrippedOak,Block.Birch
        };
        static readonly string[][] designs={
            // Conservatory with a sunken garden.
            new[]{"sssssssss/.aaaaaaa./.a.a.aaa./...a..a../......a..",
                  ".ttttttt./.t..a..t./.t..a..t./.t.....t./..ttttt../....l....",
                  "bbbbbbbbb/tgggtgggt/tgggtgggt/.gggtggg./..ggtgg../...ggg.../....g...."},
            // Striped market awning, stock and counter.
            new[]{".ppppppp./.thhchht./.tpppppt./.t....lt./.ttttttt.",
                  ".ttttttt./.t.....t./.t.....t./.t.....t./.bwbwbwb./..bwbwb..",
                  ".dmmmmmd./..fc..c../........./bwbwbwbwb/wbwbwbwbw"},
            // Red gate with dark curved eaves and two lamps.
            new[]{"..s...s../..b...b../..b...b../..b...b../..b...b../..bbbbb../...bbb...",
                  ".sss.sss./..t...t../..t...t../..t...t../..t.l.t../.ttttttt./..ddddd..",
                  ".sss.sss./..b...b../..b...b../..b...b../.bbbbbbb./.l..d..l./bbbbbbbbb/d.ddddd.d"},
            // Library with a skylight and reading alcove.
            new[]{"..sssss../..hhhhh../..hhhhh../..hhhhh../..ppppp../...glg...",
                  ".sssssss./.thhhhht./.thhhhht./.t.....t./.ttttttt./..tgggt../...ggg...",
                  ".dccpcpd./.d.....d./.d..l..d./.d.....d./rrrrrrrrr/.rr...rr./..rr.rr../...rrr..."},
            // Village well with a suspended bucket.
            new[]{"..sssss../..sgggs../..t...t../..t...t../..ttttt..",
                  ".sssssss./..eeeee../..k...k../..k.t.k../..k.t.k../.mmmmmmm./..mmmmm..",
                  "..sssss../.sssssss./..t.l.t../..t...t../..t...t../.rrrrrrr./..rrrrr../...rrr..."},
            // Observatory, glass dome with a brass-coloured rib.
            new[]{"..sssss../..bdddb../..bdedb../..bdddb../..bbbbb../...ddd.../...dld...",
                  ".sssssss./..tgggt../..tgggt../..tgggt../.ddddddd./.t..k..t./..t.k.t../...kkk...",
                  ".sssfsss./..b...b../..b.l.b../..b...b../sssssssss/.gggkggg./..ggkgg../...ggg.../....l...."}
        };
        public static int StyleCount { get { return 8+designs.Length; } }
        void Blueprint(int kind,bool mirror)
        {
            if(kind==MillStyle) { DesignMill(); return; }
            var design=designs[kind-8];
            for(int layer=Back;layer<=Front;layer++)
            {
                string[] rows=design[layer+1].Split('/');
                for(int r=0;r<rows.Length;r++)
                    for(int c=0;c<rows[r].Length;c++)
                    {
                        char code=rows[r][c];
                        if(code!='.') Add(mirror?8-c:c,r,layer,materials[letters.IndexOf(code)]);
                    }
            }
        }
    }

    sealed partial class Studio
    {
        public readonly List<Plot> Windows=new List<Plot>();
        public WindowFrame[] Frames=new WindowFrame[0];
        public bool DesktopBehind=true;
        public bool MaskDesktop {
            get { return Visible && DesktopBehind && Plots.Exists(p=>p.Occupied); }
        }
        public IEnumerable<Plot> AllPlots {
            get {
                foreach(var plot in Plots) yield return plot;
                foreach(var plot in Windows) yield return plot;
            }
        }
        public int Height {
            get {
                int h=11*Unit;
                foreach(Plot plot in Windows)
                    if(!plot.Hidden) h=Math.Max(h,Area.Bottom-plot.Footprint.Top+Unit);
                return Math.Min(Area.Height,h);
            }
        }

        // Choose from available room along the taskbar. Keep enough space in each
        // gap for the remaining lots instead of committing to a fixed grid.
        public bool Place(Plot plot,bool probe=false)
        {
            if(plot.InWindow)
            {
                plot.Fraction=Rng.NextDouble();
                Fit(plot,plot.Client);
                return true;
            }
            int gap=(int)(8*Scale),width=9*Unit,step=width+gap;
            var spans=new List<Rectangle>();
            if(Sofa && CouchY>Area.Bottom-10*Unit) spans.Add(SofaRect);
            foreach(Plot other in Plots)
                if(other!=plot && other.Occupied && other.Start>=Area.Left) spans.Add(other.Footprint);
            spans.Sort((a,b)=>a.Left.CompareTo(b.Left));
            spans.Add(new Rectangle(Area.Right,0,1,1));
            var choices=new List<int>();
            int lo=Area.Left+gap;
            foreach(Rectangle span in spans)
            {
                int slots=(span.Left-lo)/step;
                if(probe && slots>0) return true;
                for(int i=0;i<slots;i++)
                    choices.Add(lo+i*step+Rng.Next(1+span.Left-lo-slots*step));
                lo=Math.Max(lo,span.Right+gap);
            }
            if(probe) return false;
            if(choices.Count>0) plot.Start=choices[Rng.Next(choices.Count)];
            else if(plot.Start<Area.Left) plot.Start=Area.Left+gap+Plots.IndexOf(plot)*step;
            return choices.Count>0;
        }

        static int WindowUnit(Rectangle client,double scale)
        {
            return Math.Min((int)(26*scale),Math.Min((client.Width-(int)(64*scale))/9,(client.Height-12)/10));
        }
        void Fit(Plot plot,Rectangle client)
        {
            plot.Client=client;
            plot.Size=WindowUnit(client,Scale);
            plot.Floor=client.Bottom-4;
            int margin=(int)(32*Scale);
            plot.Start=client.Left+margin+Math.Round(plot.Fraction*(client.Width-2*margin-9*plot.Size));
        }
        public Plot WindowSite(IntPtr id,Rectangle client,bool manual,bool reserve)
        {
            if(id==IntPtr.Zero || !MinecraftArt.Ready || WindowUnit(client,Scale)<12*Scale) return null;
            var site=Windows.Find(w=>w.Host==id);
            if(site!=null) return site.Worker==null && (manual || site.Cooldown<=Time)?site:null;
            if(Windows.Count>=5) return null;
            site=new Plot {Host=id,Fraction=.5};
            Fit(site,client);
            if(reserve) { Windows.Add(site); Revision++; }
            return site;
        }

        [DllImport("user32.dll")] static extern bool IsWindow(IntPtr h);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
        public void SyncWindows(WindowFrame[] frames)
        {
            if(frames==null || frames==Frames) return;
            var previous=Frames;
            Frames=frames;
            // A finished desktop building is otherwise static. Repaint its
            // exposed pixels on window movement even without any indoor plots.
            if(Windows.Count==0 && !MaskDesktop) return;
            bool dirty=previous.Length!=frames.Length;
            for(int j=0;!dirty && j<frames.Length;j++)
                dirty=frames[j].Id!=previous[j].Id || frames[j].Bounds!=previous[j].Bounds;
            for(int i=Windows.Count-1;i>=0;i--)
            {
                Plot plot=Windows[i];
                var w=Array.Find(frames,f=>f.Id==plot.Host);
                Rectangle client=Rectangle.Intersect(Area,w.Client);
                bool hidden=WindowUnit(client,Scale)<12*Scale;
                if(hidden && plot.Worker!=null) plot.Worker.StopActivity();
                if(w.Id==IntPtr.Zero && (!IsWindow(plot.Host) || !IsIconic(plot.Host)))
                {
                    Windows.RemoveAt(i);
                    dirty=true;
                    continue;
                }
                if(plot.Hidden!=hidden || (!hidden && client!=plot.Client))
                {
                    plot.Hidden=hidden;
                    if(!hidden) Fit(plot,client);
                    dirty=true;
                }
            }
            if(dirty) Revision++;
        }
    }
}
