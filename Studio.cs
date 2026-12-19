using System;
using System.Collections.Generic;
using System.Drawing;

namespace LittleCoal
{
    enum Block { Air, Dirt, Grass, Stone, Timber, Plank, Glass, Roof, Brick, Leaf, Lamp, Door, DoorTop, Gem,
        Pick, Book, NetherWart, Bench, Furnace, Shelf, Apple, GrassTop, TimberTop }
    struct Piece
    {
        public int Col,Row,Layer;
        public Block Tile;
        public Piece(int c,int r,Block b) { Col=c; Row=r; Layer=0; Tile=b; }
        public Piece(int c,int r,int layer,Block b) { Col=c; Row=r; Layer=layer; Tile=b; }
    }

    sealed class Plot
    {
        public const int Back=-1, Mid=0, Front=1;
        public readonly List<Piece> Built=new List<Piece>();
        public readonly Queue<Piece> Plan=new Queue<Piece>();
        public double Start, Cooldown;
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
            for(int i=Built.Count-1;i>=0;i--)
                Plan.Enqueue(new Piece(Built[i].Col,Built[i].Row,Built[i].Layer,Block.Air));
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
                // Tree: grass in front, trunk and main canopy in the middle, a darker leaf cap behind.
                int center=rng.Next(3,6);
                for(int i=-2;i<=2;i++) Add(center+i,0,Front,Block.Grass);
                int h=rng.Next(3,5);
                for(int i=1;i<=h;i++) Add(center,i,Mid,Block.Timber);
                for(int j=-1;j<=1;j++)
                {
                    int spread=j==1?1:2;
                    for(int k=-spread;k<=spread;k++)
                        if(j==1 || k!=0) Add(center+k,h+j,Mid,Block.Leaf);
                }
                for(int k=-2;k<=2;k++) Add(center+k,h+2,Back,Block.Leaf);
                Add(center-2,h+1,Back,Block.Leaf); Add(center+2,h+1,Back,Block.Leaf);
                Add(center-1,h-1,Front,Block.Leaf); Add(center+1,h-1,Front,Block.Leaf);
                Add(center-1,h,Front,Block.Leaf); Add(center+1,h,Front,Block.Leaf);
                Add(center+(mirror?2:-2),h-2,Front,Block.Lamp);
            }
            else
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
            if(Built.Count==0) Anchor=Pending;
        }

        public void Commit()
        {
            Piece item=Plan.Dequeue();
            if(item.Tile==Block.Air)
            {
                Built.RemoveAt(Built.Count-1);
                if(Built.Count==0) Anchor=Pending;
            }
            else Built.Add(item);
            if(Plan.Count==0) Completed++;
        }
    }

    sealed class Studio
    {
        public readonly Random Rng;
        public Rectangle Area;
        public double Scale;
        public bool Sofa=true, Auto=true, Visible=true;
        public readonly List<Plot> Plots=new List<Plot>();
        public int Revision;
        public double Time;
        public int Unit { get { return (int)Math.Round(32*Scale); } }
        public double Couch { get { return Area.Left+12*Scale; } }
        public int Height { get { return 10*Unit; } }
        public Studio(Rectangle area,double scale,int seed)
        {
            Scale=scale;
            Rng=new Random(seed);
            Layout(area);
        }

        public void Layout(Rectangle area)
        {
            Area=area;
            double left=Area.Left+384*Scale;
            double width=Area.Right-left-46*Scale;
            int count=width>=22*Unit ? 2 : width>=9*Unit ? 1 : 0;
            while(Plots.Count>count)
            {
                Plot plot=Plots[Plots.Count-1];
                if(plot.Worker!=null) plot.Worker.StopActivity();
                Plots.Remove(plot);
            }
            while(Plots.Count<count) Plots.Add(new Plot());
            for(int i=0;i<count;i++)
                Plots[i].Start=Math.Round(left+(i+.5)*width/count-4.5*Unit);
            Revision++;
        }

        public Plot Free(bool manual)
        {
            if(!MinecraftArt.Ready) return null;
            Plot best=null;
            foreach(Plot plot in Plots)
                if(plot.Worker==null && (manual || Time>=plot.Cooldown) &&
                    (best==null || plot.Plan.Count>0 || (best.Plan.Count==0 && plot.Completed<best.Completed))) best=plot;
            return best;
        }

        public void Clear()
        {
            foreach(Plot plot in Plots)
            {
                if(plot.Worker!=null) plot.Worker.StopActivity();
                plot.Plan.Clear();
                plot.Built.Clear();
                plot.Anchor=plot.Pending=0;
                plot.Cooldown=Time+15;
                plot.Completed=0;
            }
            Revision++;
        }
    }

    sealed partial class Pet
    {
        public Studio Room;
        public Plot Site;
        public bool HeadingHome;
        public bool Busy { get { return Site!=null || HeadingHome; } }
        double nextActivity;
        bool firstVisit=true;
        static readonly double[] seats={102,276,44,216,159};
        public double SeatX { get { return Room.Couch+seats[Member]*Room.Scale; } }
        public double WorkX
        {
            get { return Site.Start+(Site.Plan.Peek().Col+.5)*Room.Unit; }
        }
        public double WorkY
        {
            get { return -(Site.Plan.Peek().Row+.5)*Room.Unit; }
        }

        public void StopActivity()
        {
            if(!Busy) return;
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
        }

        public bool VisitStudio(bool couch,bool manual)
        {
            if(Room==null || !Room.Visible || Area!=Room.Area || Action==Act.Held) return false;
            if(couch && !Room.Sofa) return false;
            Plot plot=couch?null:Room.Free(manual);
            if(!couch && plot==null) return false;
            StopActivity();
            if(OnShelf || InWindow || Air) BackToFloor();
            else Command(Act.Idle);
            Follow=Stay=Rest=false;
            if(couch) HeadingHome=true;
            else
            {
                Site=plot;
                Site.Worker=this;
                int style=Site.Style<0 ? (Room.Plots.IndexOf(Site)==0?0:Room.Rng.Next(1,4))
                    : (Site.Style+Room.Rng.Next(1,4))%4;
                Site.Design(Room.Rng,style);
            }
            firstVisit=false;
            return true;
        }

        bool StudioStep()
        {
            if(Room==null) return false;
            if(Room.Area!=Area || !Room.Visible) { StopActivity(); return false; }
            if(!Busy && !Follow && !Stay && !Rest && Action==Act.Idle && !Travelling &&
                !OnShelf && !InWindow && Age>.26 && Time>=nextActivity && Time>2.8+Member*.26)
            {
                bool couch=firstVisit ? Member!=0 && Member!=3 : random.NextDouble()<.52;
                if(!((Room.Auto || couch) && VisitStudio(couch,false)))
                    nextActivity=Time+5+random.NextDouble()*6;
            }
            if(!Busy) return false;
            if(Action==Act.Walk) return false;
            if(Action==Act.Lounge)
            {
                if(Age>=duration) StopActivity();
                return true;
            }
            if(Action==Act.Work)
            {
                if(Age<duration) return true;
                Site.Commit();
                Room.Revision++;
                if(Site.Plan.Count==0)
                {
                    Plot finished=Site;
                    StopActivity();
                    finished.Cooldown=Room.Time+55+random.NextDouble()*40;
                    Heart=1.2;
                    Change(Act.Wave,1.8);
                    return true;
                }
            }
            double goal=HeadingHome ? SeatX : WorkX-46*Scale;
            goal=Limit(goal,Left,Right);
            if(Math.Abs(X-goal)>2.5*Scale) WalkTo(goal,35);
            else
            {
                X=goal;
                VX=0;
                Face(HeadingHome && (Member==1 || Member==3)?-1:1);
                Change(HeadingHome?Act.Lounge:Act.Work,HeadingHome?17+random.NextDouble()*8:Site.Dismantle?.68:.83);
            }
            return true;
        }
    }
}
