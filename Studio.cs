using System;
using System.Collections.Generic;
using System.Drawing;

namespace LittleCoal
{
    enum Block { Air, Dirt, Grass, Stone, Timber, Plank, Glass, Roof, Brick, Leaf, Lamp, Door, DoorTop, Gem,
        Pick, Book, NetherWart, Cookie, Bench, Furnace, Shelf, Apple, GrassTop, TimberTop,
        WhiteWool, WhiteTerracotta, StrippedOak, DarkOak, DarkOakLog, Birch,
        Iron, StoneBricks, RedWool, YellowWool, LitLamp, Web, Vines, OakLeaves, Shutter, Jungle }
    struct Piece
    {
        public int Col,Row,Layer;
        public Block Tile;
        public char Detail;
        public Piece(int c,int r,Block b):this(c,r,0,b) {}
        public Piece(int c,int r,int layer,Block b) { Col=c; Row=r; Layer=layer; Tile=b; Detail='\0'; }
    }

    sealed partial class Plot
    {
        public const int Back=-1, Mid=0, Front=1;
        public readonly List<Piece> Built=new List<Piece>();
        public readonly Queue<Piece> Plan=new Queue<Piece>();
        public int Start;
        public double Cooldown;
        public Pet Worker;
        public int Style=-1;
        public int Completed;
        // Front-most layer of the current structure; farther layers share the same 2D grid and just light darker.
        public int Anchor, Pending;
        public bool Dismantle { get { return Plan.Count>0 && Plan.Peek().Tile==Block.Air; } }

        void Add(int col,int row,int layer,Block tile)
        {
            Plan.Enqueue(new Piece(col,row,layer,tile));
            if(tile!=Block.Air && layer>Pending) Pending=layer;
        }
        void Add(int col,int row,Block tile) { Add(col,row,Mid,tile); }

        public void Design(Random rng,int kind)
        {
            if(Plan.Count>0) return;
            Style=kind;
            Pending=0;
            bool mirror=rng.Next(2)==0;
            Block baseBlock=rng.Next(2)==0 ? Block.Stone : Block.Brick;
            if(kind==0)
            {
                // House: front facade, dark interior wall behind the windows, roof rows step back through all three layers.
                int width=rng.Next(2)==0?5:7;
                int left=(9-width)/2;
                int door=mirror?1:width-2;
                for(int j=0;j<3;j++)
                    for(int k=0;k<width;k++)
                    {
                        int x=j%2==0?k:width-1-k;
                        Block b=x==0 || x==width-1 ? Block.Timber :
                            j==2 ? Block.Plank : x==door ? (j==0?Block.Door:Block.DoorTop) :
                            j==0 ? baseBlock : Math.Abs(x-door)==1 ? Block.Plank : Block.Glass;
                        if(j==0 && x>0 && x<width-1 && x!=door)
                            b=Math.Abs(x-door)==1?Block.Bench:Math.Abs(x-door)==2?Block.Furnace:Block.Shelf;
                        Add(left+x,j,Front,b);
                    }
                Block roof=mirror?Block.Roof:Block.Brick;
                for(int x=left-1;x<=left+width;x++)
                    Add(x,3,Front,roof);
                for(int x=left;x<=left+width-1;x++)
                    Add(x,4,Front,x==4?Block.Lamp:roof);
                for(int j=0;j<3;j++)
                    for(int k=1;k<width-1;k++)
                        Add(left+k,j,Back,Block.Plank);
                for(int x=left+1;x<=left+width-2;x++)
                    Add(x,5,Mid,roof);
                for(int x=left+2;x<=left+width-3;x++)
                    Add(x,6,Back,roof);
            }
            else if(kind==1)
            {
                // Bridge: near deck, then two darker plank courses receding underneath it; piers and lamps in front.
                int height=rng.Next(2,4);
                for(int i=0;i<height;i++) { Add(1,i,Front,baseBlock); Add(7,i,Front,baseBlock); }
                Add(2,height-1,Front,Block.Timber); Add(6,height-1,Front,Block.Timber);
                for(int i=0;i<9;i++) { Add(i,height,Front,Block.Plank); Add(i,height-1,Mid,Block.Plank); Add(i,height-2,Back,Block.Plank); }
                foreach(int c in new[]{0,8}) { Add(c,height+1,Front,Block.Timber); Add(c,height+2,Front,Block.Lamp); }
            }
            else if(kind==2)
            {
                // Minecraft-style tree: an irregular crown built from overlapping leaf lumps.
                // Each layer gets its own outline, so the silhouette stays lumpy and asymmetric.
                int center=rng.Next(3,6), h=rng.Next(4,6);
                for(int k=-1;k<=1;k++) Add(center+k,0,Front,Block.Grass);
                Add(center-2,0,Mid,Block.Grass); Add(center+2,0,Mid,Block.Grass);
                Add(center-3,0,Back,Block.Grass); Add(center+3,0,Back,Block.Grass);
                for(int i=1;i<h;i++) Add(center,i,Mid,Block.Timber);
                // Three overlapping elliptical lumps with random offsets and sizes.
                double[,] lumps=new double[3,4];
                for(int j=0;j<3;j++)
                {
                    int side=j==0?0:(j==1?1:-1);
                    double spread=(j==0?0.7:1.7)+rng.NextDouble()*0.8;
                    lumps[j,0]=center+(j==0?(rng.NextDouble()-.5)*1.4:side*spread);
                    lumps[j,1]=h+1.0+j*0.55+(rng.NextDouble()-.5)*0.9;
                    lumps[j,2]=(j==0?2.4:1.4)+rng.NextDouble()*0.6;
                    lumps[j,3]=(j==0?2.1:1.2)+rng.NextDouble()*0.6;
                }
                bool[,] cover=new bool[9,10], mid=new bool[9,10], back=new bool[9,10];
                for(int col=1;col<=7;col++)
                    for(int row=1;row<=9;row++)
                        for(int j=0;j<3;j++)
                        {
                            double dx=(col-lumps[j,0])/lumps[j,2], dy=(row-lumps[j,1])/lumps[j,3];
                            if(dx*dx+dy*dy<=1.0) cover[col,row]=true;
                        }
                // Main crown: cover minus trunk cells, with a few boundary corners nibbled away.
                for(int col=1;col<=7;col++)
                    for(int row=h-1;row<=9;row++)
                    {
                        if(!cover[col,row]) continue;
                        if(col==center && row<=h-1) continue;
                        bool edge=col==1 || col==7 || row==9 || !cover[col-1,row] || !cover[col+1,row] || (row>0 && !cover[col,row-1]) || !cover[col,row+1];
                        if(edge && rng.NextDouble()<0.22) continue;
                        mid[col,row]=true;
                    }
                // Back crown: a slightly larger outline; only parts outside the main crown show.
                for(int col=1;col<=7;col++)
                    for(int row=h-1;row<=9;row++)
                    {
                        bool outer=false;
                        for(int j=0;j<3;j++)
                        {
                            double dx=(col-lumps[j,0])/(lumps[j,2]+0.7), dy=(row-lumps[j,1])/(lumps[j,3]+0.6);
                            if(dx*dx+dy*dy<=1.0) outer=true;
                        }
                        if(!outer || mid[col,row]) continue;
                        if(col==center && row<=h-1) continue;
                        back[col,row]=true;
                    }
                // Trim isolated back leaves so nothing floats free of the crown.
                for(int pass=0;pass<2;pass++)
                    for(int col=1;col<=7;col++)
                        for(int row=h-1;row<=9;row++)
                        {
                            if(!back[col,row]) continue;
                            bool linked=false;
                            for(int dc=-1;dc<=1 && !linked;dc++)
                                for(int dr=-1;dr<=1 && !linked;dr++)
                                {
                                    if(dc==0 && dr==0) continue;
                                    int c2=col+dc, r2=row+dr;
                                    if(c2<0 || c2>8 || r2<0 || r2>9) continue;
                                    if(mid[c2,r2] || back[c2,r2]) linked=true;
                                }
                            if(!linked) back[col,row]=false;
                        }
                for(int col=1;col<=7;col++)
                    for(int row=1;row<=9;row++)
                        if(back[col,row]) Add(col,row,Back,Block.Leaf);
                for(int col=1;col<=7;col++)
                    for(int row=1;row<=9;row++)
                        if(mid[col,row]) Add(col,row,Mid,Block.Leaf);
                // Sunlit leaves on the upper-left side, a handful per tree.
                int front=0;
                for(int row=9;row>=h-1 && front<7;row--)
                    for(int col=1;col<=7 && front<7;col++)
                        if(mid[col,row] && col<=lumps[0,0]+0.6 && rng.NextDouble()<0.30)
                        {
                            Add(col,row,Front,Block.Leaf);
                            front++;
                        }
                if(front==0 && mid[center,h]) Add(center,h,Front,Block.Leaf);
            }
            else if(kind==3)
            {
                // Tower: facade and crown in front, two darker crown tiers peeking out above and between.
                int height=rng.Next(4,7);
                for(int j=0;j<height;j++)
                {
                    Add(3,j,Front,baseBlock);
                    Add(4,j,Front,j==height-1?Block.Lamp:j%2==0?Block.Glass:Block.Gem);
                    Add(5,j,Front,baseBlock);
                }
                for(int i=2;i<=6;i++) Add(i,height,Front,Block.Stone);
                for(int i=2;i<=6;i+=2) Add(i,height+1,Front,baseBlock);
                for(int i=3;i<=5;i++) Add(i,height+1,Mid,Block.Stone);
                Add(3,height+2,Mid,baseBlock); Add(5,height+2,Mid,baseBlock);
                for(int i=3;i<=5;i++) Add(i,height+2,Back,Block.Stone);
                Add(4,height+3,Back,baseBlock);
            }
            else if(kind==4)
            {
                // Plains white-walled cottage: stripped-oak corners, stone footing, white terracotta walls.
                int width=7, left=1, door=mirror?1:5;
                for(int j=0;j<3;j++)
                    for(int k=0;k<width;k++)
                    {
                        int x=j%2==0?k:width-1-k;
                        Block b=x==0 || x==width-1 ? Block.StrippedOak :
                            x==door && j<=1 ? (j==0?Block.Door:Block.DoorTop) :
                            j==0 ? (x==3?Block.Bench:Block.Stone) :
                            x==2 || x==4 ? Block.Glass : Block.WhiteTerracotta;
                        Add(left+x,j,Front,b);
                    }
                Block roof=mirror?Block.Roof:Block.Brick;
                for(int x=left-1;x<=left+width;x++) Add(x,3,Front,roof);
                for(int x=left;x<=left+width-1;x++) Add(x,4,Front,x==left+3?Block.Lamp:roof);
                for(int j=0;j<3;j++)
                    for(int k=1;k<width-1;k++) Add(left+k,j,Back,Block.WhiteTerracotta);
                for(int x=left+1;x<=left+width-2;x++) Add(x,5,Mid,roof);
                for(int x=left+2;x<=left+width-3;x++) Add(x,6,Back,roof);
            }
            else if(kind==5)
            {
                // Watchtower: dark-oak frame on a cobblestone footing, birch walls, open top deck.
                for(int j=0;j<6;j++)
                    for(int k=0;k<5;k++)
                    {
                        int x=j%2==0?k:4-k;
                        Block b=x==0 || x==4 ? Block.DarkOakLog :
                            x==2 && j<=1 ? (j==0?Block.Door:Block.DoorTop) :
                            j==0 ? Block.Stone :
                            j==3 ? Block.DarkOak :
                            x==2 && (j==2 || j==4) ? Block.Glass : Block.Birch;
                        Add(2+x,j,Front,b);
                    }
                for(int i=1;i<=7;i++) Add(i,6,Front,Block.Stone);
                Add(1,7,Front,Block.DarkOak); Add(3,7,Front,Block.DarkOak); Add(4,7,Front,Block.Lamp);
                Add(5,7,Front,Block.DarkOak); Add(7,7,Front,Block.DarkOak);
                for(int i=2;i<=6;i++) Add(i,6,Mid,Block.Stone);
                for(int i=3;i<=5;i++) Add(i,6,Back,Block.Stone);
                Add(2,7,Mid,Block.DarkOak); Add(6,7,Mid,Block.DarkOak); Add(4,7,Back,Block.DarkOak);
            }
            else if(kind==6)
            {
                // Tent: white wool A-frame with dark-oak posts, lamp posts and a crafting table.
                Add(1,0,Front,Block.DarkOakLog); Add(7,0,Front,Block.DarkOakLog);
                Add(2,0,Front,Block.WhiteWool); Add(3,0,Front,Block.WhiteWool);
                Add(4,0,Front,Block.Glass); Add(5,0,Front,Block.WhiteWool); Add(6,0,Front,Block.Bench);
                Add(1,1,Front,Block.DarkOakLog); Add(7,1,Front,Block.DarkOakLog);
                Add(2,1,Front,Block.WhiteWool); Add(3,1,Front,Block.WhiteWool);
                Add(4,1,Front,Block.Glass); Add(5,1,Front,Block.WhiteWool); Add(6,1,Front,Block.WhiteWool);
                for(int i=2;i<=6;i++) Add(i,2,Front,Block.WhiteWool);
                for(int i=3;i<=5;i++) Add(i,3,Front,Block.WhiteWool);
                Add(4,4,Front,Block.WhiteWool);
                Add(1,2,Front,Block.Lamp); Add(7,2,Front,Block.Lamp);
                for(int i=3;i<=5;i++) Add(i,2,Mid,Block.WhiteWool);
                Add(4,3,Mid,Block.WhiteWool);
                for(int i=2;i<=6;i++) Add(i,0,Back,Block.WhiteTerracotta);
                for(int i=3;i<=5;i++) Add(i,1,Back,Block.WhiteTerracotta);
                Add(4,2,Back,Block.WhiteTerracotta);
            }
            else Blueprint(kind,mirror);
            // Remove the old work in reverse order, then build from back to
            // front. Each horizontal course reverses the direction of travel.
            var pending=new List<Piece>(Plan);
            pending.Sort(delegate(Piece a,Piece b) {
                int depth=a.Layer.CompareTo(b.Layer);
                if(depth!=0) return depth;
                int row=a.Row.CompareTo(b.Row);
                if(row!=0) return row;
                return (a.Row%2==0?1:-1)*a.Col.CompareTo(b.Col);
            });
            Plan.Clear();
            for(int i=Built.Count-1;i>=0;i--)
                Plan.Enqueue(new Piece(Built[i].Col,Built[i].Row,Built[i].Layer,Block.Air));
            foreach(Piece piece in pending) Plan.Enqueue(piece);
            if(Built.Count==0) Anchor=Pending;
        }

        public void Commit()
        {
            Piece item=Plan.Dequeue();
            if(item.Tile==Block.Air)
            {
                Built.RemoveAt(Built.Count-1);
                if(Built.Count==0)
                {
                    Anchor=Pending;
                    if(PendingMillX.HasValue) { Start=PendingMillX.Value; PendingMillX=null; }
                }
            }
            else Built.Add(item);
            if(Plan.Count==0) Completed++;
        }
    }

    sealed partial class Studio
    {
        public readonly Random Rng;
        public Rectangle Area;
        public double Scale;
        public bool Auto=true, Visible=true;
        public readonly List<Plot> Plots=new List<Plot>();
        public int Revision;
        public double Time;
        public int Unit { get { return (int)Math.Round(32*Scale); } }

        public Studio(Rectangle area,double scale,int seed)
        {
            Scale=scale;
            Rng=new Random(seed);
            Layout(area);
        }

        public void Layout(Rectangle area)
        {
            Area=area;
            MoveSofa(couchPlaced?Couch:Area.Left+12*Scale,couchPlaced?CouchY:Area.Bottom);
            int count=Math.Max(0,Math.Min(5,(int)((Area.Width-350*Scale)/(9*Unit+18*Scale))));
            while(Plots.Count>count)
            {
                var last=Plots[Plots.Count-1];
                if(last.Worker!=null) last.Worker.StopActivity();
                Plots.Remove(last);
            }
            while(Plots.Count<count) Plots.Add(new Plot());
            foreach(var plot in Plots) { plot.Size=Unit; plot.Floor=Area.Bottom; plot.Start=-100000; }
            // Reflow wide buildings first when the work area changes.
            foreach(bool wide in new[]{true,false})
                foreach(var plot in Plots)
                {
                    if(plot.NeedsTwoLots!=wide) continue;
                    plot.Hidden=!Place(plot,false,wide) && plot.Occupied;
                    if(plot.Hidden && plot.Worker!=null) plot.Worker.StopActivity();
                    if(plot.PendingMillX.HasValue) plot.PendingMillX=plot.Start;
                }
            Revision++;
        }

        public bool LowWindowOverDesk()
        {
            foreach(WindowFrame w in Frames)
            {
                if(w.Bounds.Right<=Area.Left || w.Bounds.Left>=Area.Right) continue;
                if((Area.Bottom-w.Bounds.Bottom)/Scale<Pet.CrouchTop) return true;
            }
            return false;
        }

        public Plot Free(bool manual,bool mill=false)
        {
            if(!MinecraftArt.Ready) return null;
            if(LowWindowOverDesk()) return null;
            Plot best=null;
            foreach(Plot plot in Plots)
                if(!plot.Hidden && plot.Worker==null && plot.Guest==null && (manual || Time>=plot.Cooldown) &&
                    (mill ? plot.Plan.Count==0 && Place(plot,true,true) : plot.Occupied || Place(plot,true)) &&
                    (best==null || plot.Plan.Count>0 || (best.Plan.Count==0 && plot.Completed<best.Completed))) best=plot;
            return best;
        }

        public void Clear()
        {
            foreach(Plot plot in AllPlots)
            {
                if(plot.Guest!=null) plot.Guest.StopActivity();
                if(plot.Worker!=null) plot.Worker.StopActivity();
                plot.Plan.Clear();
                plot.Built.Clear();
                plot.PendingMillX=null;
                plot.Style=-1;
                plot.Hidden=false;
                plot.Anchor=plot.Pending=0;
                plot.Cooldown=Time+15;
                plot.Completed=0;
            }
            Windows.Clear();
            Revision++;
        }
    }

    sealed partial class Pet
    {
        public Studio Room;
        public Plot Site;
        public bool HeadingHome;
        public bool Busy { get { return Site!=null || HeadingHome; } }
        public double Duck, DuckTarget;
        public const double StandTop=98, CrouchTop=67;
        public bool BehindWindow;
        public bool BehindStay;
        public bool BehindExit;
        public bool DesktopBuilder
        {
            get
            {
                return Room!=null && Room.Visible && Room.Area==Area && Room.DesktopBehind
                    && Site!=null && !Site.InWindow
                    && !InWindow && !OnShelf && !Air && Action!=Act.Held && Action!=Act.Climb;
            }
        }
        double nextActivity;
        bool firstVisit=true;
        static readonly double[] seats={102,276,44,216,159};
        public double SeatX { get { return Room.Couch+seats[Member]*Room.Scale; } }
        public double WorkX
        {
            get { return Site.Start+(Site.Plan.Peek().Col+.5)*Site.Size; }
        }
        public double WorkY
        {
            get { return Site.Floor-Y-(Site.Plan.Peek().Row+.5)*Site.Size; }
        }

        public void StopActivity()
        {
            StopLife();
            EndSpar();
            BehindStay=false;
            BehindExit=false;
            if(!Busy) return;
            bool elevated=Action==Act.Lounge && Y<Area.Bottom-1;
            if(Site!=null)
            {
                Site.Worker=null;
                Site.Cooldown=Room.Time+4;
                Room.Revision++;
                Site=null;
            }
            HeadingHome=false;
            nextActivity=Time+16+random.NextDouble()*19;
            if(Action==Act.Work || Action==Act.Lounge || Action==Act.Walk)
            {
                VX=0;
                Change(Act.Idle,1.1);
            }
            if(elevated) Drop();
        }

        public bool CanBuildInside {
            get { return InWindow && !OnControl && Room!=null && Room.Area==Area && !Air &&
                Action!=Act.Climb && Room.WindowSite(support.Id,support.Frame,true,false)!=null; }
        }
        public bool CanBuildMill {
            get {
                if(Room==null || Area!=Room.Area || Air || Action==Act.Climb) return false;
                if(!InWindow || OnControl) return Room.Free(true,true)!=null;
                var site=Room.WindowSite(support.Id,support.Frame,true,false);
                return site!=null && site.Plan.Count==0;
            }
        }
        public bool VisitStudio(bool couch,bool manual,bool inside=false,bool mill=false)
        {
            if(Room==null || !Room.Visible || Area!=Room.Area || Action==Act.Held) return false;
            if(couch && !Room.Sofa) return false;
            if(inside && (couch || !CanBuildInside)) return false;
            if(mill && !CanBuildMill) return false;
            Plot plot=couch?null:inside?Room.WindowSite(support.Id,support.Frame,manual,true):Room.Free(manual,mill);
            if(!couch && plot==null) return false;
            StopActivity();
            if(!inside && (OnShelf || InWindow || Air || Action==Act.Climb)) BackToFloor();
            else Command(Act.Idle);
            Follow=Stay=Rest=false;
            if(couch) HeadingHome=true;
            else
            {
                if(plot.Plan.Count==0)
                {
                    int style=mill ? Plot.MillStyle : plot.Style<0 ? Room.Rng.Next(Plot.StyleCount)
                        : (plot.Style+Room.Rng.Next(1,Plot.StyleCount))%Plot.StyleCount;
                    if(!plot.InWindow && style==Plot.MillStyle && !Room.Place(plot,false,true))
                    {
                        if(mill) return false;
                        // An autonomous builder can still use a single free lot.
                        style=Room.Rng.Next(Plot.StyleCount-1);
                        if(style>=Plot.MillStyle) style++;
                    }
                    plot.Design(Room.Rng,style);
                    if(plot.Built.Count==0 && (plot.InWindow || !plot.IsMill)) Room.Place(plot);
                }
                Site=plot;
                Site.Worker=this;
            }
            firstVisit=false;
            return true;
        }

        internal void AlignSeat()
        {
            X=Limit(SeatX,Left,Right);
            double t=Limit(Age/.58,0,1);
            Y=Area.Bottom+(Room.CouchY-Area.Bottom)*t*(2-t);
        }

        // Only a pet on a desktop building job (or waving goodbye after the last
        // block) uses the window's back layer. Ordinary idle or strolling pets stay
        // in front. The switch happens while ducking at the window's side edge.
        void UpdateDuck(double dt)
        {
            double want=0;
            bool under=false;
            bool onDesk=Room!=null && Room.Visible && Room.Area==Area && Room.DesktopBehind
                && !InWindow && !OnShelf && Action!=Act.Held && Action!=Act.Climb;
            bool involved=onDesk && (DesktopBuilder || BehindStay);
            if(involved)
            {
                double stand=StandTop, crouch=CrouchTop;
                const double band=34;
                double enterNeed=0;
                foreach(WindowFrame w in Room.Frames)
                {
                    if(w.Bounds.Top>=Y || w.Bounds.Bottom<=Y-stand*Scale) continue;
                    double available=(Y-w.Bounds.Bottom)/Scale;
                    double need=(stand-available)/(stand-crouch);
                    bool inside=X>w.Bounds.Left && X<w.Bounds.Right && w.Bounds.Bottom<Y;
                    if(inside)
                    {
                        under=true;
                        if(need>enterNeed) enterNeed=need;
                    }
                    if(Action!=Act.Walk) continue;
                    double edge=Math.Min(Math.Abs(X-w.Bounds.Left),Math.Abs(X-w.Bounds.Right));
                    if(edge>=band*Scale) continue;
                    // Duck only for the moment of crossing: approaching the window
                    // from outside, or still behind it and about to walk out. Once
                    // the layer switches, want drops to zero and the pet stands up.
                    bool toward;
                    if(inside)
                        toward=BehindWindow && ((Facing<0 && X-w.Bounds.Left<band*Scale)
                            || (Facing>0 && w.Bounds.Right-X<band*Scale));
                    else
                        toward=(X<=w.Bounds.Left && Facing>0) || (X>=w.Bounds.Right && Facing<0);
                    if(toward && need>want) want=need;
                }
                if(enterNeed>1.0001 || want>1.0001)
                {
                    // The gap below this window is smaller than the crouched head
                    // height. The pet cannot duck under it, so it stands in front
                    // and lets StudioStep drop the job instead of crouching forever.
                    BehindWindow=false; BehindStay=false; BehindExit=false;
                    want=0;
                }
                else if(under)
                {
                    if(BehindExit)
                    {
                        // After the farewell wave the pet ducks once more and steps
                        // back to the front layer in place. It must not depend on
                        // walking past a window edge: a maximized window can cover
                        // the whole walking range.
                        if(enterNeed>want) want=enterNeed;
                        if(Duck>=enterNeed-.03)
                        {
                            BehindStay=false; BehindExit=false; BehindWindow=false;
                            want=0;
                        }
                    }
                    else
                    {
                    // Slip into the back layer only once the head is low enough to
                    // clear the window's lower edge. A job that starts under a window
                    // makes the pet duck in place first.
                    if(!BehindWindow && (BehindStay || Duck>=enterNeed-.03)) BehindWindow=true;
                    if(!BehindWindow && enterNeed>want) want=enterNeed;
                    }
                }
                else { BehindWindow=false; BehindExit=false; }
                if(BehindStay && !under) { BehindStay=false; BehindExit=false; }
            }
            else { BehindWindow=false; BehindExit=false; }
            // BehindStay is set when the last block is placed and lasts while waving
            // and until the walk out actually passes the window edge. Without it a
            // pet that simply idles under a window would be hidden behind it.
            DuckTarget=Pet.Limit(want,0,1);
            Duck+=(DuckTarget-Duck)*(1-Math.Exp(-13*dt));
        }

        bool LowWindowHere()
        {
            foreach(WindowFrame w in Room.Frames)
            {
                if(X<=w.Bounds.Left || X>=w.Bounds.Right || w.Bounds.Bottom>=Y) continue;
                if((Y-w.Bounds.Bottom)/Scale<CrouchTop) return true;
            }
            return false;
        }

        bool StudioStep()
        {
            if(Room==null) return false;
            if(Room.Area!=Area || !Room.Visible) { StopActivity(); return false; }
            if(DesktopBuilder && LowWindowHere()) { StopActivity(); return true; }
            if(BehindStay && !Busy && Action==Act.Wave && Age>=duration) BehindExit=true;
            if(HeadingHome && !Room.Sofa) { StopActivity(); return true; }
            if(Site!=null && Site.InWindow && (!InWindow || OnControl || Site.Host!=support.Id || Site.Hidden))
            { StopActivity(); return true; }
            if(InWindow && !Busy && !Stay && !Follow && !Rest && !Travelling &&
                Action==Act.Idle && Age>.28 && Time>=nextActivity && Room.Auto && CanBuildInside)
            {
                nextActivity=Time+12;
                if(random.NextDouble()<.66) VisitStudio(false,false,true);
            }
            if(!Busy && !Follow && !Stay && !Rest && Action==Act.Idle && !Travelling &&
                !OnShelf && !InWindow && Age>.26 && Time>=nextActivity && Time>2.8+Member*.26)
            {
                bool couch=Room.Sofa && (firstVisit ? Member!=0 && Member!=3 : random.NextDouble()<.52);
                if(!((Room.Auto || couch) && VisitStudio(couch,false)))
                    nextActivity=Time+5+random.NextDouble()*6;
            }
            if(!Busy) return false;
            if(Action==Act.Walk) return false;
            if(Action==Act.Lounge)
            {
                AlignSeat();
                if(Age>=duration) StopActivity();
                return true;
            }
            if(Action==Act.Work)
            {
                if(Age<duration) return true;
                Site.Commit();
                if(Site.Built.Count==0 && Site.Plan.Count>0 && (Site.InWindow || !Site.IsMill))
                    Room.Place(Site);
                Room.Revision++;
                if(Site.Plan.Count==0)
                {
                    Plot finished=Site;
                    StopActivity();
                    finished.Cooldown=Room.Time+55+random.NextDouble()*40;
                    Heart=1.2;
                    BehindStay=true;
                    Change(Act.Wave,1.8);
                    return true;
                }
            }
            double goal=HeadingHome ? SeatX : WorkX-46*Scale;
            goal=ClampWalk(goal);
            double reach=HeadingHome || !Site.IsMill ? 2.5 : 19;
            if(Math.Abs(X-goal)>reach*Scale) WalkTo(goal,35);
            else
            {
                if(HeadingHome || !Site.IsMill) X=goal;
                VX=0;
                Face(HeadingHome && (Member==1 || Member==3)?-1:1);
                Change(HeadingHome?Act.Lounge:Act.Work,HeadingHome?17+random.NextDouble()*8:
                    Site.IsMill?(Site.Dismantle?.26:.36):(Site.Dismantle?.68:.83));
            }
            return true;
        }
    }
}
