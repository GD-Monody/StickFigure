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
        IntPtr climbFrameId;
        Rectangle climbFrame;
        double climbEdgeX,climbLandX,climbFromY,climbToY,pendingX;
        public double climbUpTime,climbMantleTime;
        int climbSide;
        bool climbPending,climbWalk,tripWalk,tripDropShelf;
        int tripRetries;
        public bool Explore=true;
        public double Balance;
        public bool OnShelf { get { return support.Valid && !InWindow; } }
        public bool OnControl { get { return support.Valid && support.Control; } }
        public IntPtr StandingOn { get { return support.Id; } }
        public bool Travelling { get { return destination.Valid || returning || Busy || pendingTrip.Valid || Action==Act.Climb; } }
        public bool CanVisit { get { return !Air && Action!=Act.Held && Action!=Act.Climb && Action!=Act.Windup && PickWindow().Valid; } }
        public bool CanClimb { get { return Member>=0 && !Air && Action!=Act.Held && Action!=Act.Climb && Action!=Act.Windup && PickSurface(true).Valid; } }
        public double ClimbSpeed { get { return 72*Scale; } }
        public double ClimbStandX { get { return climbEdgeX-climbSide*12*Scale; } }
        public double GroundDistance {
            get {
                Ledge floor=FirstBelow(Y,X);
                return Math.Max(0,((floor.Valid?floor.Top:Area.Bottom)-Y)/Scale);
            }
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
            climbFrameId=IntPtr.Zero;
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
            if(Action==Act.Climb)
            {
                if(!UpdateClimbFrame()) { Drop(); return; }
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

        // Keep the wall, its landing point and the target attached while a window moves or
        // another window slides in front of it. Returning false drops the climber.
        bool UpdateClimbFrame()
        {
            if(support.Valid && InWindow)
            {
                if(!destination.Valid || !destination.Control) return false;
                double oldLeft=destination.Left;
                Ledge u=TrackInside(destination,ref destinationX);
                if(!u.Valid) return false;
                double dy=u.Top-climbTop.Top, dx=u.Left-oldLeft;
                destination=u;
                climbTop=u;
                climbEdgeX=climbSide>0 ? u.Left-2*Scale : u.Right+2*Scale;
                double raw=climbSide>0 ? u.Left+InsetFor(u)+2*Scale : u.Right-InsetFor(u)-2*Scale;
                climbLandX=Limit(raw,ClampWalk(-1000000),ClampWalk(1000000));
                climbFromY+=dy;
                climbToY=u.Top;
                X+=dx;
                Y+=dy;
                return true;
            }
            Ledge top=new Ledge();
            foreach(Ledge s in surfaces)
            {
                if(s.Id!=climbFrameId || s.Inside || s.Control) continue;
                double moved=climbLandX+s.Frame.Left-climbFrame.Left;
                if(s.Left<=moved && moved<=s.Right) { top=s; break; }
            }
            if(!top.Valid)
            {
                foreach(Ledge s in surfaces)
                {
                    if(s.Id!=climbFrameId || s.Inside || s.Control) continue;
                    if(climbLandX>=s.Left-2*Scale && climbLandX<=s.Right+2*Scale) { top=s; break; }
                }
            }
            if(!top.Valid) return false;
            double shiftX=top.Frame.Left-climbFrame.Left, shiftY=top.Frame.Top-climbFrame.Top;
            if(shiftX!=0 || shiftY!=0)
            {
                climbFrame=top.Frame;
                climbEdgeX+=shiftX;
                climbLandX+=shiftX;
                climbFromY+=shiftY;
                X+=shiftX;
                Y+=shiftY;
            }
            climbTop=top;
            climbToY=top.Top;
            if(destination.Valid)
            {
                Ledge u;
                if(destination.Inside || destination.Control) u=TrackInside(destination,ref destinationX);
                else u=Track(destination,ref destinationX);
                if(u.Valid) destination=u;
                else if(destination.Inside || destination.Control) return false;
            }
            return true;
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
            climbFrameId=top.Id;
            climbFrame=top.Frame;
            climbSide=side;
            climbEdgeX=edgeX;
            climbLandX=landX;
            climbToY=top.Top;
        }

        // Walk to the foot of the wall (if needed) and climb the exposed edge of the window.
        bool TryClimbWindow(IntPtr windowId)
        {
            if(InWindow || OnShelf || support.Control) return false;
            double reachMin=ClampWalk(-1000000), reachMax=ClampWalk(1000000);
            Rectangle wf=new Rectangle();
            bool haveFrame=false;
            foreach(WindowFrame f in frames)
                if(f.Id==windowId) { wf=f.Bounds; haveFrame=true; break; }
            bool found=false;
            Ledge planLand=new Ledge();
            double planWall=0, planLandX=0;
            int planSide=0;
            double planDist=double.MaxValue, planWidth=0;
            foreach(Ledge land in surfaces)
            {
                if(land.Id!=windowId || land.Inside || land.Control) continue;
                Rectangle bounds=haveFrame ? wf : land.Frame;
                if(bounds.Width<=0) continue;
                for(int pass=0;pass<2;pass++)
                {
                    int side=pass==0 ? -1 : 1;
                    if(side<0 && land.Left>bounds.Left+4*Scale) continue;
                    if(side>0 && land.Right<bounds.Right-4*Scale) continue;
                    double wallX=side<0 ? bounds.Left-2*Scale : bounds.Right+2*Scale;
                    int facing=side<0 ? 1 : -1;
                    double standX=wallX-facing*12*Scale;
                    if(standX<reachMin-2*Scale || standX>reachMax+2*Scale) continue;
                    double inset=Math.Max(22*Scale,InsetFor(land));
                    if(land.Right-land.Left<inset*2) inset=(land.Right-land.Left)*.5;
                    double landX=side<0 ? land.Left+inset : land.Right-inset;
                    double dist=Math.Abs(standX-X);
                    double width=land.Right-land.Left;
                    if(!found || dist<planDist-2*Scale || (Math.Abs(dist-planDist)<=2*Scale && width>planWidth))
                    {
                        found=true;
                        planLand=land;
                        planWall=wallX;
                        planLandX=landX;
                        planSide=facing;
                        planDist=dist;
                        planWidth=width;
                    }
                }
            }
            if(!found) return false;
            StartClimbPlan(planLand,planSide,planWall,planLandX);
            double stand=planWall-planSide*12*Scale;
            if(Math.Abs(stand-X)>3*Scale)
            {
                approaching=true;
                Face(stand>X?1:-1);
                WalkTo(Limit(stand,reachMin,reachMax),30);
            }
            else PrepareTrip();
            return true;
        }

        // Climb the side edge of a control that sits inside the current window.
        bool TryClimbControl()
        {
            Ledge c=destination;
            if(!c.Control) return false;
            double reachMin=ClampWalk(-1000000), reachMax=ClampWalk(1000000);
            double inset=InsetFor(c);
            int first=X<=(c.Left+c.Right)*.5 ? -1 : 1;
            for(int pass=0;pass<2;pass++)
            {
                int side=pass==0 ? first : -first;
                double wallX=side<0 ? c.Left-2*Scale : c.Right+2*Scale;
                int facing=side<0 ? 1 : -1;
                double standX=wallX-facing*12*Scale;
                if(standX<reachMin-2*Scale || standX>reachMax+2*Scale) continue;
                double landX=side<0 ? c.Left+inset+2*Scale : c.Right-inset-2*Scale;
                landX=Limit(landX,reachMin,reachMax);
                if(!c.Contains(landX,0)) continue;
                StartClimbPlan(c,facing,wallX,landX);
                climbFrameId=IntPtr.Zero;
                if(Math.Abs(standX-X)>3*Scale)
                {
                    approaching=true;
                    Face(standX>X?1:-1);
                    WalkTo(Limit(standX,reachMin,reachMax),30);
                }
                else PrepareTrip();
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
                    if(gap>50*Scale && TryClimbControl()) return;
                    if(gap<=72*Scale) { StartJump(); return; }
                    CancelTrip(); VX=VY=0; Change(Act.Idle,1);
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
                if(top-landTop>72*Scale) { CancelTrip(); VX=VY=0; Change(Act.Idle,1); return; }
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
            if(climbPending && climbTop.Valid)
            {
                climbPending=false;
                X=ClimbStandX;
                Face(climbSide);
                climbFromY=Y;
                climbToY=climbTop.Top;
                double gap=Math.Max(0,climbFromY-climbToY);
                climbUpTime=Math.Max(.25,gap/ClimbSpeed);
                climbMantleTime=Math.Max(.22,Math.Abs(climbLandX-climbEdgeX)/(150*Scale))+.12;
                if(!InWindow) Leave();
                Change(Act.Climb,climbUpTime+climbMantleTime);
                return;
            }
            StartJump();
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

        void ClimbStep()
        {
            if(!climbTop.Valid || (climbFrameId==IntPtr.Zero && !(support.Valid && InWindow))) { Drop(); return; }
            double up=Math.Max(.01,climbUpTime);
            if(Age<up)
            {
                double t=Limit(Age/up,0,1);
                double e=t<.5 ? 2*t*t : 1-2*(1-t)*(1-t);
                Y=climbFromY+(climbToY-climbFromY)*e;
                X=ClimbStandX;
                return;
            }
            double m=Limit((Age-up)/Math.Max(.01,climbMantleTime),0,1);
            if(m<1)
            {
                double e=m*m*(3-2*m);
                X=ClimbStandX+(climbLandX-ClimbStandX)*e;
                Y=climbToY-6.5*Scale*Math.Sin(Math.PI*e);
                return;
            }
            X=climbLandX;
            Y=climbToY;
            VX=VY=0;
            support=climbTop;
            Balance=0;
            Impact=.16; Dust=.16;
            climbFrameId=IntPtr.Zero;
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
