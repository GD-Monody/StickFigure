using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Automation;

namespace LittleCoal
{
    sealed partial class Studio
    {
        public bool Daily=true;
        public HouseWindow House;
    }

    sealed partial class Plot
    {
        public Pet Guest;
        public int DoorColumn {
            get {
                if(Hidden || Plan.Count!=0 || Worker!=null) return -1;
                foreach(var tile in Built) if(tile.Tile==Block.Door) return tile.Col;
                return -1;
            }
        }
        public bool Turning { get { return Built.Count>0 && IsMill && Plan.Count==0; } }
    }

    sealed partial class Pet
    {
        static readonly string[] hobbies={"逗小猪和猫","敲音符盒","画一幅会消失的画","用下界疣酿药","接通红石灯"};
        public string HobbyName { get { return hobbies[Member]; } }
        double nextLife=20;
        internal void DailyAction(Act act)
        {
            Command(act);
            Rest=false;
        }
        internal Plot visiting;
        Rectangle icon;
        IntPtr iconView;
        bool hiding;
        public bool LifeBusy { get { return GoingInside || Action==Act.Ride || Action==Act.Hang || Action==Act.Hobby ||
            Action==Act.Visit || visiting!=null || hiding; } }
        public double HangOffset { get { return Action==Act.Hang ? 104*Scale : 0; } }
        internal bool FreeToPlay { get { return Member>=0 && !Travelling && !Stay && !Rest && !Follow &&
            (Action==Act.Idle || Action==Act.Walk) && !InWindow && !OnShelf; } }

        void StopLife()
        {
            CancelEntry();
            if(visiting!=null) { visiting.Guest=null; visiting=null; Room.Revision++; }
            hiding=false;
            if(Action==Act.Ride) Drop();
            else if(LifeBusy) Change(Act.Idle,1);
        }
        public void Pastime()
        {
            if(Air || Action==Act.Held || Action==Act.Climb) return;
            Command(Act.Idle);
            if(Air) return;
            Face(X+95*Scale>Area.Right?-1:1);
            Change(Act.Hobby,6.4);
        }
        public void RideMouse()
        {
            if(Action==Act.Held) return;
            StopActivity();
            Leave(); CancelTrip(); pendingTrip=new Ledge(); afterLanding=null;
            Follow=Stay=Rest=false;
            VX=VY=0;
            Change(Act.Ride,5);
            BlendTime=0;
        }
        public bool CanHang {get{return OnShelf && !OnControl && !Air && !Travelling && Y+132*Scale<Area.Bottom;}}
        public void Hang()
        {
            if(!CanHang) return;
            Command(Act.Idle);
            Change(Act.Hang,4.5); BlendTime=0;
        }
        public Plot NearestDoor()
        {
            if(Room==null || OnShelf || InWindow || Air || Area!=Room.Area || Action==Act.Climb || Action==Act.Held) return null;
            Plot result=null;
            double best=double.MaxValue;
            foreach(Plot site in Room.Plots)
            {
                int col=site.DoorColumn;
                if(col<0 || site.Guest!=null) continue;
                double distance=Math.Abs(X-(site.Start+(col+.5)*site.Size));
                if(distance<best) { result=site; best=distance; }
            }
            return result;
        }
        double DoorX {get{return visiting.Start+(visiting.DoorColumn+.5)*visiting.Size;}}
        public void VisitDoor()
        {
            Plot house=NearestDoor();
            if(house==null) return;
            Command(Act.Idle);
            if(Air) return;
            Follow=Stay=false;
            visiting=house; house.Guest=this;
            WalkTo(DoorX,35);
        }
        public double DoorOpen {get{return Action==Act.Visit ? Math.Min(1,Math.Min(Age,4-Age)*2.5) : 0;}}
        public void ClipLife(Graphics g,Point origin)
        {
            if(Action==Act.Ride)
            {
                var mouse=System.Windows.Forms.Cursor.Position;
                g.ExcludeClip(new Rectangle(mouse.X-origin.X-5,mouse.Y-origin.Y-5,11,11));
            }
            if(Action==Act.Visit && visiting!=null)
            {
                double u=Limit((Math.Min(Age,4-Age)-.32)*1.65,0,1);
                int cut=(int)Math.Round(104*Scale*u);
                g.SetClip(new Rectangle(0,0,(int)Math.Ceiling(302*Scale),Math.Max(0,(int)(154*Scale)-cut)),CombineMode.Intersect);
            }
            if(hiding && Action==Act.Look && Age>.45)
            {
                Rectangle mask=icon;
                mask.Offset(-origin.X,-origin.Y);
                g.ExcludeClip(mask);
            }
        }

        [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Point point);
        public void HideByIcon(IntPtr list,Rectangle bounds)
        {
            if(!FreeToPlay || !Area.Contains(bounds) || bounds.Bottom<Area.Top+112*Scale) return;
            Command(Act.Idle);
            iconView=list; icon=bounds; hiding=true;
            WalkTo(Limit(bounds.Left+bounds.Width*.5,Left,Right),35);
        }
        bool LifeStep(Point mouse)
        {
            if(Member<0) return false;
            if(GoingInside && EntryStep()) return true;
            if(Action==Act.Ride)
            {
                if(Age>=duration || !Area.Contains(mouse)) {Drop(); return true;}
                Facing=mouse.X<Left? -1:1;
                X=Limit(mouse.X-19*Facing*Scale,Left,Right);
                Y=Limit(mouse.Y+100*Scale,Area.Top+105*Scale,Area.Bottom);
                return true;
            }
            if(Action==Act.Hang)
            {
                if(!OnShelf || Age>=duration || Y+105*Scale>Area.Bottom) Drop();
                return true;
            }
            if(hiding)
            {
                int mid=icon.Left+icon.Width/2;
                if(WindowFromPoint(new Point(icon.Left+3,icon.Top+4))!=iconView)
                {
                    hiding=false;
                    if(Action==Act.Look) {Drop();return true;}
                    Change(Act.Idle,1);VX=0;return true;
                }
                if(Action==Act.Look)
                {
                    if(Age>=duration) { hiding=false; Drop(); }
                    else {
                        double f=Limit(Age/.52,0,1);
                        X=Limit(mid+Math.Sin(Age*3)*icon.Width*.38*f,Left,Right);
                        Y=Area.Bottom+(icon.Bottom-Area.Bottom)*f*(2-f)-Math.Sin(f*Math.PI)*14*Scale;
                    }
                    return true;
                }
                if(Math.Abs(X-Limit(mid,Left,Right))<4*Scale)
                {
                    VX=0; Change(Act.Look,3.5);
                    return true;
                }
                if(Action!=Act.Walk) hiding=false;
            }
            if(visiting!=null)
            {
                if(visiting.DoorColumn<0 || !Room.Plots.Contains(visiting) || Air || OnShelf || InWindow)
                { StopLife(); return false; }
                if(Action==Act.Visit)
                {
                    if(Age>=duration) { StopLife(); Change(Act.Wave,1.4); }
                    return true;
                }
                if(Math.Abs(X-DoorX)<4*Scale)
                { X=DoorX; VX=0; Change(Act.Visit,4); Room.Revision++; return true; }
                if(Action!=Act.Walk) StopLife();
            }
            if(Action==Act.Hobby)
            {
                if(Age>=duration) Change(Act.Idle,1.2);
                return true;
            }
            if(Room==null || !Room.Daily || Stay || Follow || Rest || Travelling || Time<nextLife ||
                Action!=Act.Idle || Age<.2) return false;
            nextLife=Time+34+random.NextDouble()*53;
            if(CanHang) Hang();
            else if(!OnShelf && !InWindow && random.NextDouble()<.36 && NearestDoor()!=null) VisitDoor();
            else Pastime();
            return Action!=Act.Walk;
        }

        void PushByWindow(WindowFrame[] next)
        {
            if(next==null || next==frames || Room==null || !Room.Daily || !FreeToPlay || frames.Length==0) return;
            foreach(var w in next)
            {
                Rectangle b=w.Bounds;
                if(!w.CanStand || b.Bottom<Y-74*Scale || b.Top>Y-25*Scale) continue;
                foreach(var old in frames)
                {
                    if(old.Id!=w.Id || old.Bounds.Size!=b.Size) continue;
                    int dx=b.Left-old.Bounds.Left;
                    if(dx==0 || Math.Abs(dx)>180*Scale || old.Bounds.Bottom<Y-74*Scale) break;
                    if(dx>0 && X>=old.Bounds.Right && X<=b.Right || dx<0 && X<=old.Bounds.Left && X>=b.Left)
                    {
                        X=Limit((dx>0?b.Right:b.Left)+Math.Sign(dx)*12*Scale,Left,Right);
                        VX=0; Balance=Math.Sign(dx)*.8; Change(Act.BalancePose,.8);
                        return;
                    }
                    break;
                }
            }
        }
        // Keep the desktop coordinates untouched while drawing in house coordinates.
        internal void IndoorPose(Act act,double dt,double age,int side,double distance)
        {
            Time+=dt;
            if(Action!=act || Facing!=side)
            {
                if(Action!=Act.Held) Transition(.16,Facing!=side);
                else BlendTime=0;
            }
            Action=act; Facing=side; Age=age;
            duration=Duration(act); Running=Tiptoe=false; stride=32; Pace=1;
            Phase=Math.Abs(distance)*Math.PI/stride;
            Seated=Limit(Seated+(act==Act.Sleep || act==Act.Sit?3:-5)*dt,0,1);
            Lean=act==Act.Walk?side*.36:0;
            Heart=Dust=Duck=Balance=Pressure=StopUntil=GazeX=GazeY=0;
        }
    }

    // Only the desktop shell list is queried, on demand. No icon name or file is read.
    static class DesktopIcons
    {
        [DllImport("user32.dll",CharSet=CharSet.Unicode)]
        static extern IntPtr FindWindowEx(IntPtr parent,IntPtr last,string cls,string name);
        internal static void Find(Desktop owner)
        {
            if(!UiMap.Enabled) return;
            System.Threading.ThreadPool.QueueUserWorkItem(delegate {
                try {
                    foreach(string host in new[]{"Progman","WorkerW"})
                    {
                        IntPtr shell=IntPtr.Zero;
                        while((shell=FindWindowEx(IntPtr.Zero,shell,host,null))!=IntPtr.Zero)
                        {
                            var view=FindWindowEx(shell,IntPtr.Zero,"SHELLDLL_DefView",null);
                            if(view==IntPtr.Zero) continue;
                            var list=FindWindowEx(view,IntPtr.Zero,"SysListView32",null);
                            if(list==IntPtr.Zero || !UiMap.Enabled) continue;
                            var root=AutomationElement.FromHandle(list);
                            var walker=TreeWalker.ControlViewWalker;
                            var child=walker.GetFirstChild(root);
                            Rectangle chosen=Rectangle.Empty;
                            for(int i=0;i<32 && child!=null;i++,child=walker.GetNextSibling(child))
                            {
                                if(child.Current.ControlType!=ControlType.ListItem) continue;
                                var b=child.Current.BoundingRectangle;
                                if(b.IsEmpty || b.Width<20 || b.Height<20) continue;
                                var r=new Rectangle((int)b.Left,(int)b.Top,(int)b.Width,(int)b.Height);
                                if(r.Bottom>chosen.Bottom) chosen=r;
                            }
                            if(!chosen.IsEmpty) owner.BeginInvoke((Action)delegate {
                                if(UiMap.Enabled && owner.Visible) owner.pet.HideByIcon(list,chosen);
                            });
                            return;
                        }
                    }
                } catch(Exception) { } // Explorer may restart while enumerating.
            });
        }
    }
}
