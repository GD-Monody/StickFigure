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
        public bool Explore=true;
        public double Balance;
        public bool OnShelf { get { return support.Valid && !InWindow; } }
        public bool OnControl { get { return support.Valid && support.Control; } }
        public IntPtr StandingOn { get { return support.Id; } }
        public bool Travelling { get { return destination.Valid || returning || Busy; } }
        public bool CanVisit { get { return !Air && Action!=Act.Held && PickWindow().Valid; } }
        public bool CanClimb { get { return Member>=0 && !Air && Action!=Act.Held && PickSurface(true).Valid; } }
        public double GroundDistance {
            get {
                Ledge floor=FirstBelow(Y,X);
                return Math.Max(0,((floor.Valid?floor.Top:Area.Bottom)-Y)/Scale);
            }
        }

        Ledge FirstBelow(double from,double x)
        {
            if(returning) return new Ledge();
            if(destination.Valid && Air) return destination;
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
                Y=Air?Limit(Y+now.Top-support.Top,now.Frame.Top+104*Scale,now.Top):now.Top;
                support=now;
                Balance=Limit(Balance+(before-X)/Scale*.10,-1,1);
                if(Action==Act.Walk && !Follow) target=ClampWalk(target+X-before);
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
            if(Member<0 || Air || Action==Act.Held) return false;
            Ledge next=PickSurface(true);
            if(!next.Valid) return false;
            double inset=InsetFor(next);
            double min=Math.Max(Left,next.Left+inset), max=Math.Min(Right,next.Right-inset);
            PlanTrip(next,min+(max-min)*(Member+.5)/5);
            return true;
        }

        public bool VisitWindow()
        {
            if(Member<0 || Air || Action==Act.Held) return false;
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
            double approach=ClampWalk(destinationX);
            nextVisit=Time+12+random.NextDouble()*10;
            if(Math.Abs(approach-X)>(OnShelf?150:95)*Scale)
            {
                approaching=true;
                WalkTo(approach,30);
            }
            else PrepareTrip();
        }

        void PrepareTrip()
        {
            approaching=false;
            VX=VY=0;
            if(Math.Abs(destinationX-X)>5*Scale) Face(destinationX>X?1:-1);
            jumpKind=destination.Inside && !destination.Control && OnShelf && destination.Id==support.Id ? Act.Flip : Act.Jump;
            Change(Act.Windup,.28);
        }

        void Aim()
        {
            // Two ballistic segments share an apex and gravity. Stretch the flight
            // time across wide gaps without letting the head pass above the screen.
            double end=destination.Top;
            double apex=Math.Max(Area.Top+106*Scale,Math.Min(Y,end)-95*Scale);
            double up=Math.Sqrt(2*Math.Max(1,Y-apex)), down=Math.Sqrt(2*Math.Max(1,end-apex));
            SpinDuration=Math.Max((up+down)/Math.Sqrt(1480*Scale),Math.Abs(destinationX-X)/(720*Scale));
            double root=(up+down)/SpinDuration;
            flightGravity=root*root;
            VY=-up*root;
            VX=(destinationX-X)/SpinDuration;
        }

        public void BackToFloor()
        {
            if(Action==Act.Held) return;
            StopActivity();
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
