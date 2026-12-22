using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace LittleCoal
{
    sealed partial class Pet
    {
        static readonly WindowFrame[] noWindows=new WindowFrame[0];
        WindowFrame[] frames=noWindows;
        public bool InWindow { get { return support.Inside; } }
        public bool CanEnter {
            get {
                double x;
                return Member>=0 && !Air && Action!=Act.Held && Action!=Act.Climb && Action!=Act.Windup && PickInside(out x).Valid;
            }
        }

        Ledge InsideFloor(WindowFrame window)
        {
            Rectangle r=Rectangle.Intersect(window.Client,Area);
            if(r.Width<112*Scale || r.Height<119*Scale) return new Ledge();
            return new Ledge(window.Id,r,r.Left,r.Right,true);
        }

        double LocalX(Ledge floor,double x)
        {
            if(floor.Control)
            {
                double margin=Math.Min(12*Scale,Math.Max(0,(floor.Right-floor.Left)*.25));
                double lo=floor.Left+margin, hi=floor.Right-margin;
                if(lo>hi) return (floor.Left+floor.Right)*.5;
                return Limit(x,lo,hi);
            }
            return Limit(x,floor.Left+38*Scale,floor.Right-38*Scale);
        }

        // Find a clear landing strip. The pet may subsequently walk behind another window.
        bool LandingSpot(int index,Ledge floor,out double x)
        {
            double margin=38*Scale;
            double ideal=LocalX(floor,floor.Id==support.Id?X:
                floor.Left+margin+(floor.Frame.Width-2*margin)*(Member+.5)/5);
            double best=double.MaxValue;
            x=ideal;
            double left=floor.Left+margin;
            while(left<=floor.Right-margin)
            {
                double start=floor.Right, end=floor.Right;
                for(int j=0;j<index;j++)
                {
                    Rectangle cover=frames[j].Bounds;
                    if(cover.Bottom<=floor.Top-108*Scale || cover.Top>=floor.Top ||
                       cover.Right+margin<=left || cover.Left>=start) continue;
                    start=cover.Left;
                    end=cover.Right;
                }
                double right=start-margin;
                if(right>=left)
                {
                    double candidate=Limit(ideal,left,right);
                    if(Math.Abs(candidate-ideal)<best)
                    {
                        x=candidate;
                        best=Math.Abs(candidate-ideal);
                    }
                }
                if(start==floor.Right) break;
                left=end+margin;
            }
            return best<double.MaxValue;
        }

        Ledge PickInside(out double x)
        {
            // Prefer the window under the pet's feet, otherwise the foremost open one.
            Ledge first=new Ledge();
            x=X;
            for(int i=0;i<frames.Length;i++)
            {
                if(!frames[i].Ready) continue;
                if(InWindow && frames[i].Id==support.Id) continue;
                Ledge floor=InsideFloor(frames[i]);
                double spot;
                if(!floor.Valid || !LandingSpot(i,floor,out spot)) continue;
                if(OnShelf && floor.Id==support.Id) { x=spot; return floor; }
                if(!first.Valid) { first=floor; x=spot; }
                if(!OnShelf) break;
            }
            return first;
        }

        public bool EnterWindow()
        {
            if(Member<0 || Air || Action==Act.Held || Action==Act.Climb || Action==Act.Windup) return false;
            double x;
            Ledge floor=PickInside(out x);
            if(!floor.Valid) return false;
            PlanTrip(floor,x);
            return true;
        }

        // Drop into the first window under the pointer. Never reach through a foreground dialog.
        public bool ReleaseInside(Point pointer)
        {
            if(Member<0 || Action!=Act.Held) return false;
            foreach(WindowFrame w in frames)
            {
                if(!w.Bounds.Contains(pointer)) continue;
                Ledge floor=InsideFloor(w);
                if(!floor.Valid || !floor.Frame.Contains(pointer)) return false;
                Release(0,0);
                support=floor;
                X=LocalX(floor,X);
                Y=Limit(Y,floor.Frame.Top+108*Scale,floor.Top);
                return true;
            }
            return false;
        }

        Ledge TrackInside(Ledge old,ref double x)
        {
            if(old.Control) return TrackControl(old,ref x);
            foreach(WindowFrame w in frames)
            {
                if(w.Id!=old.Id) continue;
                Ledge floor=InsideFloor(w);
                if(!floor.Valid) break;
                x=LocalX(floor,x+floor.Left-old.Left);
                return floor;
            }
            return new Ledge();
        }

        // The control is the same element as long as its runtime id survives. Follow the
        // host window's movement and the element's own layout shifts within the window.
        Ledge TrackControl(Ledge old,ref double x)
        {
            bool any=false;
            Ledge leftMost=new Ledge(), rightMost=new Ledge();
            double shift=0;
            foreach(Ledge s in surfaces)
            {
                if(!s.Control || s.Id!=old.Id || s.Key!=old.Key) continue;
                if(!any)
                {
                    any=true;
                    shift=s.Frame.Left-old.Frame.Left;
                    leftMost=rightMost=s;
                }
                else
                {
                    if(s.Left<leftMost.Left) leftMost=s;
                    if(s.Right>rightMost.Right) rightMost=s;
                }
            }
            if(!any) return new Ledge();
            double moved=x+shift;
            foreach(Ledge s in surfaces)
            {
                if(!s.Control || s.Id!=old.Id || s.Key!=old.Key) continue;
                if(s.Contains(moved,0)) { x=moved; return s; }
            }
            // A gap inside the span is a window covering the control: let the pet fall.
            if(moved<leftMost.Left && leftMost.Left-moved<=72*Scale)
            {
                x=leftMost.Left;
                return leftMost;
            }
            if(moved>rightMost.Right && moved-rightMost.Right<=72*Scale)
            {
                x=rightMost.Right;
                return rightMost;
            }
            return new Ledge();
        }

        // Clip the layered bitmap, including its hit-test pixels, in screen coordinates.
        public void ClipToWindow(Graphics g,Point origin)
        {
            Ledge floor=InWindow?support:destination;
            if(floor.Id==DesktopIconsMap.IconLayerId) return;
            if(!floor.Inside || (!InWindow && (!Air || VY<0))) return;
            Rectangle rect=floor.Frame;
            rect.Offset(-origin.X,-origin.Y);
            if(InWindow || (floor.Contains(X,0) && Y>=floor.Frame.Top+108*Scale))
                g.SetClip(rect,CombineMode.Intersect);
            foreach(WindowFrame w in frames)
            {
                if(w.Id==floor.Id) break;
                Rectangle cover=Rectangle.Intersect(floor.Frame,w.Bounds);
                if(cover.IsEmpty) continue;
                cover.Offset(-origin.X,-origin.Y);
                g.ExcludeClip(cover);
            }
        }

        // Desktop builders stay behind foreground windows while walking to and
        // working at a desktop site. The window cuts that part of the overlay away.
        public void ClipBehindWindows(Graphics g,Point origin)
        {
            if(!DesktopBuilder && !BehindWindow) return;
            double left=X-46*Scale, right=X+46*Scale;
            foreach(WindowFrame w in Room.Frames)
            {
                if(w.Bounds.Right<=left || w.Bounds.Left>=right) continue;
                if(w.Bounds.Bottom<=Y-112*Scale || w.Bounds.Top>=Y+2*Scale) continue;
                Rectangle clip=w.Bounds;
                clip.Offset(-origin.X,-origin.Y);
                g.ExcludeClip(clip);
            }
        }
    }
}
