using System;
using System.Drawing;

namespace LittleCoal
{
    sealed partial class Pet
    {
        static readonly Ledge[] empty=new Ledge[0];
        Ledge[] surfaces=empty;
        Ledge support,destination;
        double destinationX,nextVisit,flightGravity;
        bool approaching,returning;
        Ledge climbTop,pendingTrip;
        const double GripOffset=20,GripHeight=88;
        double climbEdgeX,climbLandX,climbFromY,climbToY,pendingX;
        public double climbUpTime,climbMantleTime;
        int climbSide;
        bool climbPending,climbWalk,tripWalk,tripDropShelf;
        int tripRetries;
        public bool Explore=true;
        public double Balance;
        public bool OnShelf { get { return support.Valid && !InWindow; } }
        public bool OnControl { get { return support.Valid && support.Control; } }

        // While a pet stands on (or jumps toward) a UI-Automation platform, follow
        // that element's live rectangle so scrolling content keeps the pet attached.
        public string UiTrackKey {
            get {
                if(support.Valid && support.Control && !string.IsNullOrEmpty(support.Key)) return support.Key;
                if(destination.Valid && destination.Control && !string.IsNullOrEmpty(destination.Key)) return destination.Key;
                return null;
            }
        }
        public IntPtr StandingOn { get { return support.Id; } }
        // Pets on a window ledge, inside a client, climbing a window edge or
        // flying towards one belong to the window layer. The sofa sits in front
        // of that layer, so it hides them instead of being covered by them.
        public bool WindowLayer {
            get {
                if(InWindow || OnShelf || Action==Act.Climb || Action==Act.PressButton) return true;
                if(Air) return destination.Valid || support.Inside;
                return false;
            }
        }
        public bool NeedsBackLayer { get { return BehindWindow || DesktopBuilder || WindowLayer; } }
        public bool Travelling { get { return LifeBusy || Partner!=null || destination.Valid || returning || Busy || pendingTrip.Valid || Action==Act.Climb; } }
        public bool CanVisit { get { return !Air && Action!=Act.Held && Action!=Act.Climb && Action!=Act.Windup && PickWindow().Valid; } }
        public bool CanClimb { get { return Member>=0 && !Air && Action!=Act.Held && Action!=Act.Climb && Action!=Act.Windup && PickSurface(true).Valid; } }
        public double ClimbSpeed { get { return 72*Scale; } }
        public double ClimbStandX { get { return climbEdgeX-climbSide*GripOffset*Scale; } }
        public double GroundDistance {
            get {
                Ledge floor=FirstBelow(Y,X);
                return Math.Max(0,((floor.Valid?floor.Top:Area.Bottom)-Y)/Scale);
            }
        }

        // Is there a window hanging above the pet, close enough that looking up makes sense?
        public bool WindowOverhead()
        {
            if(InWindow) return false;
            double head=Y-112*Scale;
            foreach(WindowFrame w in frames)
            {
                if(!w.Ready) continue;
                if(X<w.Bounds.Left+12*Scale || X>w.Bounds.Right-12*Scale) continue;
                if(w.Bounds.Bottom>head || w.Bounds.Bottom<head-460*Scale) continue;
                return true;
            }
            return false;
        }

        Ledge FirstBelow(double from,double x)
        {
            if(returning) return new Ledge();
            if(destination.Valid && Air && !tripDropShelf) return destination;
            if(InWindow) return support;
            Ledge found=new Ledge();
            foreach(Ledge s in surfaces)
                if(s.Top>=from && (!found.Valid || s.Top<found.Top) && s.Contains(x,14*Scale)) found=s;
            return found;
        }

        void CancelTrip()
        {
            destination=new Ledge();
            approaching=returning=false;
            flightGravity=0;
            climbPending=false;
            climbWalk=tripWalk=tripDropShelf=false;
            climbTop=new Ledge();
        }

        void Leave()
        {
            support=new Ledge();
            Balance=0;
        }

        // Reattach only to the exposed fragment containing the same local point.
        Ledge Track(Ledge old,ref double x)
        {
            if(old.Inside) return TrackInside(old,ref x);
            foreach(Ledge s in surfaces)
            {
                if(s.Id!=old.Id) continue;
                double moved=x+s.Frame.Left-old.Frame.Left;
                if(moved<Left || moved>Right || !s.Contains(moved,2*Scale)) continue;
                x=moved;
                return s;
            }
            return new Ledge();
        }

        public void SetLedges(Ledge[] visible,WindowFrame[] snapshot=null)
        {
            PushByWindow(snapshot);
            surfaces=visible;
            frames=snapshot??noWindows;
            if(support.Valid)
            {
                double before=X;
                Ledge now=Track(support,ref X);
                if(!now.Valid) { if(InWindow) BackToFloor(); else Drop(); return; }
                Y=Air?Limit(Y+now.Top-support.Top,now.Frame.Top+104*Scale,now.Top):(Action==Act.Climb?Y:now.Top);
                support=now;
                Balance=Limit(Balance+(before-X)/Scale*.10,-1,1);
                if(Action==Act.Walk && !Follow) target=ClampWalk(target+X-before);
            }
            if(Action==Act.Climb || climbPending)
            {
                if(!UpdateClimbFrame())
                {
                    if(Air || Action==Act.Climb) Drop();
                    else { CancelTrip(); VX=VY=0; Change(Act.Idle,1); }
                }
                return;
            }
            if(!destination.Valid) return;
            Ledge updated=Track(destination,ref destinationX);
            if(!updated.Valid || (Air && !updated.Inside && (updated.Top!=destination.Top || !updated.Contains(destinationX,12*Scale))))
            {
                if(Air) Drop();
                else { CancelTrip(); VX=VY=0; Change(Act.Idle,1); }
                return;
            }
            if(Air && updated.Inside)
            {
                X=Limit(X+updated.Left-destination.Left,Left,Right);
                Y=Limit(Y+updated.Top-destination.Top,Area.Top+96*Scale,VY<0?Area.Bottom:updated.Top);
            }
            destination=updated;
            // Adjust the horizontal aim while the destination window is being moved.
            if(Air)
            {
                double remaining=SpinDuration-Age;
                if(remaining>.04 && Math.Abs(destinationX-X)<remaining*1100*Scale)
                    VX=(destinationX-X)/remaining;
                else if(!destination.Contains(destinationX,12*Scale) || Math.Abs(destinationX-X)>65*Scale)
                    Drop();
            }
        }

        // A visible piece of the top edge isn't necessarily a real corner.
        // The entire route to the lip must run along an exposed physical side.
        bool ReachableEdge(Ledge s,int facing,out double edge,out double land)
        {
            Rectangle wall=s.Wall;
            edge=facing>0?wall.Left:wall.Right;
            land=edge+facing*(InsetFor(s)+2*Scale);
            double stand=edge-facing*GripOffset*Scale;
            if(wall.Height<102*Scale || s.Top!=wall.Top ||
               (facing>0?s.Left!=wall.Left:s.Right!=wall.Right) ||
               !s.Contains(land,0) || stand<Left || stand>Right ||
               land<Left || land>Right) return false;
            if(s.Control && (!InWindow || support.Id!=s.Id ||
                Math.Abs(ClampWalk(stand)-stand)>.01)) return false;
            foreach(WindowFrame w in frames)
            {
                if(w.Id==s.Id) break;
                var cover=w.Bounds;
                if(cover.Bottom>wall.Top && cover.Top<wall.Bottom &&
                   cover.Left<Math.Max(stand,edge)+2*Scale &&
                   cover.Right>Math.Min(stand,edge)-2*Scale) return false;
            }
            return true;
        }

        bool UpdateClimbFrame()
        {
            Ledge top=new Ledge();
            double x=0,land=0;
            foreach(Ledge s in surfaces)
            {
                if(s.Id!=climbTop.Id || s.Control!=climbTop.Control || s.Key!=climbTop.Key) continue;
                if(ReachableEdge(s,climbSide,out x,out land)) { top=s; break; }
            }
            if(!top.Valid) return false;
            double dy=top.Top-climbToY;
            if(destination.Inside && !destination.Control)
            {
                destination=TrackInside(destination,ref destinationX);
                if(!destination.Valid) return false;
            }
            else
            {
                destinationX=Limit(destinationX+top.Wall.Left-climbTop.Wall.Left,
                    top.Left+InsetFor(top),top.Right-InsetFor(top));
                destination=top;
            }
            climbTop=top;
            climbEdgeX=x;
            climbLandX=land;
            climbToY=top.Top;
            if(approaching)
            {
                target=ClimbStandX;
                return true;
            }
            if(Action==Act.Climb)
            {
                climbFromY+=dy;
                Y+=dy;
                if(Y>top.Wall.Bottom+10*Scale || Y>Area.Bottom) return false;
                PositionClimber();
                return true;
            }
            // Don't drag a jumping character through the air after a moving target.
            return Math.Abs(X-ClimbStandX)<=3*Scale;
        }

        double ClampWalk(double x)
        {
            if(InWindow) return LocalX(support,x);
            if(!OnShelf || Follow) return Limit(x,Left,Right);
            return Limit(x,Math.Max(Left,support.Left+20*Scale),Math.Min(Right,support.Right-20*Scale));
        }

        double InsetFor(Ledge s)
        {
            if(!s.Control) return 20*Scale;
            return Math.Min(10*Scale,Math.Max(0,(s.Right-s.Left)*.25));
        }

        static bool SamePlace(Ledge a,Ledge b)
        {
            return a.Id==b.Id && a.Control==b.Control && a.Key==b.Key && (!a.Control || a.Top==b.Top);
        }

        static bool SameSurface(Ledge a,Ledge b)
        {
            return a.Valid && b.Valid && a.Id==b.Id && a.Inside==b.Inside && a.Control==b.Control && a.Key==b.Key && Math.Abs(a.Top-b.Top)<.5;
        }

        Ledge PickWindow() { return PickSurface(false); }

        Ledge PickSurface(bool controls)
        {
            if(surfaces.Length==0) return new Ledge();
            int start=Math.Max(0,Member)%surfaces.Length;
            for(int i=0;i<surfaces.Length;i++)
                if(surfaces[i].Id==support.Id && surfaces[i].Control==support.Control && surfaces[i].Key==support.Key)
                {
                    start=(i+1)%surfaces.Length;
                    break;
                }
            for(int i=0;i<surfaces.Length;i++)
            {
                Ledge s=surfaces[(start+i)%surfaces.Length];
                if(s.Control!=controls) continue;
                if(controls)
                {
                    if(SamePlace(s,support)) continue;
                }
                else if(!InWindow && s.Id==support.Id) continue;
                double inset=InsetFor(s);
                if(Math.Max(Left,s.Left+inset)<=Math.Min(Right,s.Right-inset))
                    return s;
            }
            return new Ledge();
        }

        public bool ClimbUi()
        {
            if(Member<0 || Air || Action==Act.Held || Action==Act.Climb || Action==Act.Windup) return false;
            Ledge next=PickSurface(true);
            if(!next.Valid) return false;
            double inset=InsetFor(next);
            double min=Math.Max(Left,next.Left+inset), max=Math.Min(Right,next.Right-inset);
            PlanTrip(next,min+(max-min)*(Member+.5)/5);
            return true;
        }

        public bool VisitWindow()
        {
            if(Member<0 || Air || Action==Act.Held || Action==Act.Climb || Action==Act.Windup) return false;
            Ledge next=PickWindow();
            if(!next.Valid) return false;
            double inset=22*Scale;
            double min=Math.Max(Left,next.Left+inset), max=Math.Min(Right,next.Right-inset);
            PlanTrip(next,min+(max-min)*(Member+.5)/5);
            return true;
        }

        void PlanTrip(Ledge next,double x)
        {
            StopActivity();
            CancelTrip();
            Follow=Stay=Rest=false;
            afterLanding=null;
            destination=next;
            destinationX=x;
            tripRetries=0;
            pendingTrip=new Ledge();
            nextVisit=Time+12+random.NextDouble()*10;
            AdvanceTrip();
        }

        // Where the pet has to stand before it can enter / climb to the target. A floor or a
        // control inside a window is reached through the window's exposed title bar.
        Ledge LandingFor(Ledge target)
        {
            if(!target.Inside) return target;
            Ledge best=new Ledge();
            double bestEdge=double.MaxValue;
            foreach(Ledge s in surfaces)
            {
                if(s.Id!=target.Id || s.Inside || s.Control) continue;
                double d=Math.Abs(destinationX-(s.Left+s.Right)*.5);
                if(d<bestEdge) { bestEdge=d; best=s; }
            }
            return best;
        }

        void StartClimbPlan(Ledge top,int side,double edgeX,double landX)
        {
            climbPending=true;
            climbTop=top;
            climbSide=side;
            climbEdgeX=edgeX;
            climbLandX=landX;
            climbToY=top.Top;
            if(Math.Abs(ClimbStandX-X)>3*Scale)
            {
                approaching=true;
                WalkTo(ClimbStandX,30);
            }
            else PrepareTrip();
        }

        bool TryClimbWindow(IntPtr windowId)
        {
            if(InWindow || OnShelf) return false;
            Ledge best=new Ledge();
            double distance=double.MaxValue, edge=0, land=0;
            int side=0;
            foreach(Ledge s in surfaces)
            {
                if(s.Id!=windowId || s.Inside || s.Control) continue;
                for(int facing=1;facing>=-1;facing-=2)
                {
                    double x,l;
                    if(!ReachableEdge(s,facing,out x,out l)) continue;
                    double d=Math.Abs(x-facing*GripOffset*Scale-X);
                    if(d>=distance) continue;
                    best=s; edge=x; land=l; side=facing; distance=d;
                }
            }
            if(!best.Valid) return false;
            StartClimbPlan(best,side,edge,land);
            return true;
        }

        bool TryClimbControl()
        {
            int first=X<=(destination.Left+destination.Right)*.5 ? 1 : -1;
            for(int pass=0;pass<2;pass++)
            {
                int facing=pass==0?first:-first;
                double x,l;
                if(!ReachableEdge(destination,facing,out x,out l)) continue;
                StartClimbPlan(destination,facing,x,l);
                return true;
            }
            return false;
        }

        void ExitWindowThenRetry()
        {
            if(tripRetries>=3) { CancelTrip(); VX=VY=0; Change(Act.Idle,1); return; }
            tripRetries++;
            Ledge next=destination;
            double x=destinationX;
            BackToFloor();
            pendingTrip=next;
            pendingX=x;
        }

        // Decide the next leg of the current journey from where the pet stands now.
        void AdvanceTrip()
        {
            if(!destination.Valid) { CancelTrip(); return; }
            if(SameSurface(support,destination))
            {
                double inset=InsetFor(destination);
                double lo=Math.Max(Left,destination.Left+inset), hi=Math.Min(Right,destination.Right-inset);
                if(lo>hi) lo=hi=(destination.Left+destination.Right)*.5;
                double x=Limit(destinationX,lo,hi);
                if(Math.Abs(x-X)>5*Scale) { Face(x>X?1:-1); tripWalk=true; WalkTo(x,30); return; }
                FinishTrip();
                return;
            }
            if(!InWindow && OnShelf && destination.Inside && !destination.Control && destination.Id==support.Id)
            {
                double x=ClampWalk(destinationX);
                if(Math.Abs(x-X)>5*Scale) { Face(x>X?1:-1); tripWalk=true; WalkTo(x,30); return; }
                StartJump();
                return;
            }
            double top=support.Valid ? support.Top : Area.Bottom;
            if(InWindow)
            {
                Ledge floor=support;
                if(destination.Control && destination.Id==floor.Id)
                {
                    double gap=floor.Top-destination.Top;
                    if(gap>=GripHeight*Scale && TryClimbControl()) return;
                    StartJump();
                    return;
                }
                ExitWindowThenRetry();
                return;
            }
            Ledge land=LandingFor(destination);
            double landTop=land.Valid ? land.Top : destination.Top;
            if(land.Valid && top-landTop>50*Scale)
            {
                if(OnShelf || support.Control) { ExitWindowThenRetry(); return; }
                if(TryClimbWindow(land.Id)) return;
                // No exposed side: jump directly to the visible landing spot.
            }
            StartJump();
        }

        void StartJump()
        {
            approaching=false;
            VX=VY=0;
            if(Math.Abs(destinationX-X)>5*Scale) Face(destinationX>X?1:-1);
            jumpKind=destination.Inside && !destination.Control && OnShelf && destination.Id==support.Id ? Act.Flip : Act.Jump;
            Change(Act.Windup,.28);
        }

        void PrepareTrip()
        {
            approaching=false;
            VX=VY=0;
            if(!climbPending) { StartJump(); return; }
            if(!climbTop.Valid || Math.Abs(X-ClimbStandX)>3*Scale || Y-climbToY<GripHeight*Scale)
            {
                climbPending=false;
                StartJump();
                return;
            }
            X=ClimbStandX;
            Face(climbSide);
            if(Y>climbTop.Wall.Bottom+8*Scale)
            {
                jumpKind=Act.Jump;
                Change(Act.Windup,.2);
                return;
            }
            BeginGrip();
        }

        void JumpToGrip()
        {
            double height=Math.Max(0,Y-climbTop.Wall.Bottom);
            SpinDuration=Math.Max(.12,Math.Sqrt(2*height/(1480*Scale)));
            flightGravity=2*height/(SpinDuration*SpinDuration);
            VY=-flightGravity*SpinDuration;
            VX=0;
            Change(Act.Jump,SpinDuration);
        }

        void BeginGrip()
        {
            if(!climbTop.Valid || Math.Abs(X-ClimbStandX)>3*Scale ||
               Y>climbTop.Wall.Bottom+8*Scale || Y<climbToY+GripHeight*Scale)
            {
                Drop();
                return;
            }
            X=ClimbStandX;
            climbPending=false;
            VX=VY=flightGravity=0;
            climbFromY=Y;
            climbUpTime=Math.Max(.12,(Y-climbToY-GripHeight*Scale)/ClimbSpeed);
            climbMantleTime=.78;
            Change(Act.Climb,climbUpTime+climbMantleTime);
        }

        void StepOffShelf()
        {
            climbWalk=false;
            tripWalk=false;
            approaching=false;
            VX=VY=0;
            tripDropShelf=true;
            Leave();
            Change(Act.Fall,0);
        }

        void FinishTripWalk()
        {
            tripWalk=false;
            if(destination.Valid && destination.Inside && !destination.Control && destination.Id==support.Id &&
               !support.Inside && !support.Control)
            {
                StartJump();
                return;
            }
            FinishTrip();
        }

        void FinishTrip()
        {
            CancelTrip();
            VX=VY=0;
            StopPose=Drawing.Sample(this);
            StopAt=Time;
            StopUntil=Time+.245;
            RestFacing=Facing;
            Change(Act.Idle,1.7);
        }

        public double Mantle { get { return Limit((Age-climbUpTime)/Math.Max(.01,climbMantleTime),0,1); } }
        public double GripX { get { return (climbEdgeX-X)*Facing/Scale; } }
        public double LipY { get { return (climbToY-Y)/Scale; } }
        public double ClimbTravel { get { return Math.Max(0,(climbFromY-Y)/Scale); } }
        public bool ReachingWall { get { return climbPending && Action==Act.Jump; } }

        void PositionClimber()
        {
            double t=Limit(Age/climbUpTime,0,1);
            double rise=t*t*(3-2*t);
            double m=Mantle;
            double over=Limit((m-.32)/.62,0,1);
            over=over*over*(3-2*over);
            X=ClimbStandX+(climbLandX-ClimbStandX)*over;
            Y=climbFromY+(climbToY+GripHeight*Scale-climbFromY)*rise
              -GripHeight*Scale*m*m*(3-2*m);
        }

        void ClimbStep()
        {
            if(!climbTop.Valid) { Drop(); return; }
            PositionClimber();
            if(Mantle<1) return;
            X=climbLandX;
            Y=climbToY;
            VX=VY=0;
            support=climbTop;
            Balance=0;
            Impact=.16; Dust=.16;
            if(destination.Valid && SameSurface(support,destination))
            {
                double inset=InsetFor(support);
                double lo=Math.Max(Left,support.Left+inset), hi=Math.Min(Right,support.Right-inset);
                if(lo>hi) lo=hi=(support.Left+support.Right)*.5;
                double x=Limit(destinationX,lo,hi);
                if(Math.Abs(x-X)>5*Scale) { Face(x>X?1:-1); tripWalk=true; WalkTo(x,30); return; }
                FinishTrip();
                return;
            }
            if(destination.Valid && destination.Id==support.Id && !support.Inside && !support.Control)
            {
                climbWalk=true;
                double inset=Math.Max(20*Scale,Math.Min(22*Scale,(support.Right-support.Left)*.25));
                double lo=Math.Min(support.Left+inset,support.Right-inset), hi=Math.Max(support.Left+inset,support.Right-inset);
                double x=Limit(destinationX,lo,hi);
                if(Math.Abs(x-X)>4*Scale) { Face(x>X?1:-1); WalkTo(x,30); return; }
                StepOffShelf();
                return;
            }
            FinishTrip();
        }

        void Aim()
        {
            // Two ballistic segments share an apex and gravity. Stretch the flight
            // time across wide gaps without letting the head pass above the screen.
            double end=destination.Top;
            double apex=Math.Max(Area.Top+106*Scale,Math.Min(Y,end)-16*Scale);
            double up=Math.Sqrt(2*Math.Max(1,Y-apex)), down=Math.Sqrt(2*Math.Max(1,end-apex));
            SpinDuration=Math.Max((up+down)/Math.Sqrt(1480*Scale),Math.Abs(destinationX-X)/(720*Scale));
            double root=(up+down)/SpinDuration;
            flightGravity=root*root;
            VY=-up*root;
            VX=(destinationX-X)/SpinDuration;
        }

        void ResumePendingTrip()
        {
            if(!pendingTrip.Valid || Air || Action==Act.Held || InWindow || Action==Act.Climb || Action==Act.Windup) return;
            Ledge next=pendingTrip;
            double x=pendingX;
            pendingTrip=new Ledge();
            PlanTrip(next,x);
        }

        public void BackToFloor()
        {
            if(Action==Act.Held) return;
            StopActivity();
            pendingTrip=new Ledge();
            Follow=Stay=Rest=false;
            afterLanding=null;
            nextVisit=Time+18;
            VX=VY=0;
            Drop();
            returning=true;
        }

        public void Perch()
        {
            if(!OnShelf || Air) return;
            Command(Act.Perch);
        }

        bool ExploreNow()
        {
            if(Member<0 || !Explore || Rest || Stay || Follow || Time<nextVisit ||
                Action!=Act.Idle || Age<.4 || (surfaces.Length==0 && frames.Length==0 && !InWindow)) return false;
            double r=random.NextDouble();
            if(InWindow)
            {
                if(r<.28 && ClimbUi()) return true;
                if(r<.54 && VisitWindow()) return true;
                if(r<.72 && EnterWindow()) return true;
                BackToFloor();
                return true;
            }
            if(OnShelf)
            {
                if(r<.30 && ClimbUi()) return true;
                if(r<.55 && EnterWindow()) return true;
                if(r<.78 && VisitWindow()) return true;
                nextVisit=Time+10+random.NextDouble()*8;
                if(random.NextDouble()<.36) { BackToFloor(); return true; }
                return false;
            }
            if(r<.45 && ClimbUi()) return true;
            if((surfaces.Length==0 || random.NextDouble()<.35) && EnterWindow()) return true;
            if(VisitWindow()) return true;
            nextVisit=Time+10+random.NextDouble()*8;
            return false;
        }
    }
}
