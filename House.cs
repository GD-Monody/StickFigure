using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Diagnostics;
using System.Windows.Forms;
using System.Runtime.InteropServices;

namespace LittleCoal
{
    sealed partial class Pet
    {
        internal double? StairPosition;
        internal bool GoingInside {get; private set;}
        double takeoffX,takeoffY;
        Point doorway;
        internal bool ApproachHouse()
        {
            if(!FreeToPlay || Room==null || Room.House==null || !Room.House.Showing) return false;
            doorway=Room.House.DoorPoint;
            if(!Area.Contains(doorway) || doorway.Y<Area.Top+110*Scale) return false;
            GoingInside=true;
            WalkTo(doorway.X,35,1.22);
            return true;
        }
        internal void CancelEntry()
        {
            if(!GoingInside) return;
            GoingInside=false;
            if(Action==Act.Jump) Drop();
            else if(Action==Act.Walk) {VX=0;Change(Act.Idle,1);}
        }
        bool EntryStep()
        {
            var house=Room.House;
            if(house==null || !house.Showing || !Room.Daily || house.DoorPoint!=doorway ||
                (Action!=Act.Walk && Action!=Act.Jump))
            {
                CancelEntry();
                return false;
            }
            if(Action==Act.Walk)
            {
                if(Math.Abs(X-doorway.X)>52*Scale) return false;
                takeoffX=X; takeoffY=Y;
                VX=VY=0;
                Change(Act.Jump,.32+Math.Sqrt(2*Math.Abs(Y-doorway.Y)/(1480*Scale)));
            }
            double t=Progress;
            X=takeoffX+(doorway.X-takeoffX)*t;
            Y=takeoffY+(doorway.Y-takeoffY)*t-740*Scale*duration*duration*t*(1-t);
            if(t>=1) {GoingInside=false; house.Admit(Member);}
            return true;
        }
    }

    // Only residents are painted here. Each guest owns one route and its own clock.
    sealed class Resident
    {
        readonly Random rng;
        internal readonly Pet Actor;
        internal double X=729, Y=496;
        const int bottom=496;
        double stair, target, elapsed, travel, wait, age, stay;
        bool upstairs, climbing, goingUp, targetUpper;
        int facing=-1;
        Act action=Act.Walk;
        internal bool Leaving {get; private set;}
        internal double Door {get{return Y==bottom?Pet.Limit(1-Math.Abs(X-729)/66,0,1):0;}}

        internal Resident(Pet actor,Random random)
        {
            Actor=actor; rng=random;
            stay=27+rng.Next(32);
            ChooseDestination();
            Actor.IndoorPose(action,0,0,facing,0);
        }
        void ChooseDestination()
        {
            targetUpper=rng.NextDouble()<(upstairs?.38:.64);
            target=75+rng.Next(565);
            action=Act.Walk; age=travel=0;
        }
        internal void Exit()
        {
            if(Leaving) return;
            Leaving=true; wait=0;
            targetUpper=false; target=729;
            if(climbing) goingUp=false;
            action=Act.Walk; age=travel=0;
        }
        bool MoveTo(double x,double dt)
        {
            double delta=x-X;
            if(delta==0) return true;
            facing=delta>0?1:-1;
            double amount=Math.Min(Math.Abs(delta),dt*(82+Actor.Member*5));
            travel+=amount;
            X+=facing*amount;
            return amount>=Math.Abs(delta);
        }
        void Rest()
        {
            Act[] choices={Act.Hobby,Act.Hobby,Act.Think,Act.Stretch,Act.Sit,Act.Look,
                Actor.Member==2?Act.Sleep:Actor.Member==1?Act.Dance:Act.Hobby};
            action=choices[rng.Next(choices.Length)];
            wait=action==Act.Hobby?6.4:action==Act.Sleep?8:2.5+rng.NextDouble()*1.4;
            facing=X>410?-1:1;
            age=0;
        }
        internal bool Advance(double dt)
        {
            elapsed+=dt; age+=dt;
            bool onStairs=climbing;
            if(elapsed>=stay) Exit();
            if(wait>0)
            {
                wait-=dt;
                if(wait<=0) ChooseDestination();
            }
            else if(climbing)
            {
                double was=stair;
                stair=Pet.Limit(stair+(goingUp?1:-1)*dt*2.65,0,Stairs.Count);
                X=Stairs.X(stair);
                Y=Stairs.Y(stair);
                travel+=Math.Abs(stair-was)*32;
                facing=goingUp?1:-1;
                if(stair==Stairs.Count || stair==0) {climbing=false;upstairs=stair==Stairs.Count;}
            }
            else if(upstairs!=targetUpper)
            {
                if(MoveTo(Stairs.X(upstairs?Stairs.Count:0),dt))
                {
                    climbing=true; goingUp=!upstairs; travel=0;
                }
            }
            else if(MoveTo(target,dt))
            {
                if(Leaving) return false;
                Rest();
            }
            Actor.IndoorPose(action,dt,age,facing,travel);
            Actor.StairPosition=onStairs?(double?)stair:null;
            return true;
        }
    }

    sealed class HouseWindow : Form
    {
        readonly Desktop[] team;
        readonly Resident[] guests;
        readonly Studio room;
        readonly Timer timer=new Timer {Interval=33};
        readonly Stopwatch watch=new Stopwatch();
        double nextHide=140, nextVisit, last;
        int lastSlot=-1;
        bool active;
        internal bool ContainsMember(int member) { return guests[member]!=null; }
        internal bool Showing {get{return active;}}
        internal Point DoorPoint { get {
            return PointToScreen(new Point((int)(ClientSize.Width*.5+319*Zoom),(int)(ClientSize.Height*.5+243*Zoom)));
        }}
        [StructLayout(LayoutKind.Sequential)] struct LastInput {public uint size,tick;}
        [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LastInput input);
        internal bool ShouldHide()
        {
            if(room.Time<nextHide) return false;
            nextHide=room.Time+180+room.Rng.Next(120);
            var input=new LastInput{size=8};
            return room.Visible && GetLastInputInfo(ref input) && unchecked((uint)Environment.TickCount-input.tick)>55000;
        }
        // Only individual stretches and naps are time based. No scheduled scenes.
        internal void Schedule()
        {
            if(!room.Daily || !room.Visible || room.Time<30) return;
            int hour=DateTime.Now.Hour;
            int slot=hour<6 || hour>=23?2:hour<10?1:0;
            if(slot==lastSlot) return;
            if(slot!=0)
            {
                foreach(var d in team) if(d.Available)
                {
                    d.pet.DailyAction(slot==1?Act.Stretch:Act.Sleep);
                    break;
                }
            }
            lastSlot=slot;
        }
        internal HouseWindow(Desktop[] actors,Studio studio)
        {
            team=actors; room=studio; room.House=this;
            guests=new Resident[team.Length];
            Text="五色小屋"; Icon=team[2].Icon;
            AutoScaleMode=AutoScaleMode.None;
            StartPosition=FormStartPosition.CenterScreen;
            BackColor=Color.FromArgb(33,34,38);
            DoubleBuffered=true;
            MinimumSize=new Size(420,292);
            float k=(float)Math.Min(.76*room.Scale,Math.Min(room.Area.Width/950.0,room.Area.Height/670.0));
            ClientSize=new Size((int)(820*k),(int)(506*k));
            timer.Tick+=delegate {
                double now=watch.Elapsed.TotalSeconds;
                Step(Math.Min(.1,now-last));
                last=now;
            };
            VisibleChanged+=delegate { Sync(); };
            Resize+=delegate { if(IsHandleCreated) {Sync();Invalidate();} };
            FormClosing+=delegate(object sender,FormClosingEventArgs e){
                if(e.CloseReason==CloseReason.UserClosing) { e.Cancel=true; Hide(); }
            };
        }
        void Sync()
        {
            bool open=Visible && WindowState!=FormWindowState.Minimized;
            if(active==open) return;
            active=open;
            if(active) {last=0;nextVisit=1.2;watch.Restart(); timer.Start();}
            else {
                timer.Stop(); watch.Stop();
                for(int i=0;i<guests.Length;i++)
                {
                    team[i].pet.CancelEntry();
                    ReturnMember(i,false);
                }
            }
        }
        public void Open()
        {
            if(!Visible) Show();
            if(WindowState==FormWindowState.Minimized) WindowState=FormWindowState.Normal;
            Sync(); Activate();
        }
        internal void Admit(int i)
        {
            if(!active || guests[i]!=null || !team[i].Visible || team[i].IsDisposed) return;
            team[i].InHouse(true);
            guests[i]=new Resident(team[i].pet,room.Rng);
            nextVisit=9+room.Rng.Next(12);
            Invalidate();
        }
        internal void ReturnMember(int i,bool throughDoor=false)
        {
            if(guests[i]==null) return;
            guests[i]=null;
            if(team[i].IsDisposed) return;
            if(throughDoor && active)
            {
                Point point=DoorPoint;
                var p=team[i].pet;
                p.Area=Screen.FromPoint(point).WorkingArea;
                p.X=Pet.Limit(point.X,p.Left,p.Right);
                p.Y=Pet.Limit(point.Y,p.Area.Top+104*p.Scale,p.Area.Bottom);
            }
            team[i].InHouse(false);
            Invalidate();
        }
        internal void Step(double dt)
        {
            if(!active) return;
            for(int i=0;i<guests.Length;i++) if(guests[i]!=null && !guests[i].Advance(dt))
                ReturnMember(i,true);
            if(room.Daily && (nextVisit-=dt)<=0 && !Array.Exists(team,d=>d.pet.GoingInside))
            {
                nextVisit=2;
                int start=room.Rng.Next(team.Length);
                for(int n=0;n<team.Length;n++) {
                    int i=(start+n)%team.Length;
                    if(team[i].Available && team[i].pet.ApproachHouse()) break;
                }
            }
            if(Array.Exists(guests,r=>r!=null)) Invalidate();
        }
        float Zoom {get{return Math.Min(ClientSize.Width/820f,ClientSize.Height/506f);}}
        protected override void OnMouseDown(MouseEventArgs e)
        {
            if(e.Button!=MouseButtons.Right || Zoom<=0) return;
            double x=(e.X-ClientSize.Width*.5)/Zoom+410;
            double y=(e.Y-ClientSize.Height*.5)/Zoom+253;
            for(int i=guests.Length-1;i>=0;i--)
            {
                var r=guests[i];
                if(r!=null && Math.Abs(r.X-x)<35 && y<=r.Y && y>=r.Y-105) {r.Exit();break;}
            }
        }
        static readonly Color charcoal=Color.FromArgb(39,40,44);
        static void Door(Graphics g,int x,int y,int w,int h,double open,bool pair)
        {
            using(var frame=new Pen(charcoal,2.4f))
            using(var trim=new Pen(charcoal,1.35f))
            {
                g.FillRectangle(Brushes.White,x,y,w,h);
                if(open>0) g.FillRectangle(Brushes.DarkSlateGray,x+1,y+1,w-2,h-2);
                for(int i=0;i<(pair?2:1);i++)
                {
                    var state=g.Save();
                    g.TranslateTransform(i==0 && pair ? x:x+w,y);
                    g.ScaleTransform((i==0 && pair?1:-1)*(float)(1-.88*open),1);
                    int a=pair?w/2:w;
                    g.FillRectangle(Brushes.White,0,0,a,h);
                    g.DrawRectangle(trim,0,0,a,h);
                    g.DrawRectangle(trim,10,11,a-20,h*.37f);
                    g.DrawLine(frame,a-10,h*.51f,a-10,h*.65f);
                    g.Restore(state);
                }
                g.DrawRectangle(frame,x,y,w,h);
            }
        }
        static void Interior(Graphics g,double open)
        {
            using(var pen=new Pen(charcoal,1.35f))
            {
                g.DrawRectangle(pen,107,10,9,486);
                g.DrawRectangle(pen,502,231,7,265);
                g.DrawRectangle(pen,169,193,84,53);
                g.DrawLine(pen,180,496,469,218);
                g.DrawLine(pen,184,10,403,229);
                for(int i=0;i<Stairs.Count;i++)
                {
                    int x=(int)Stairs.X(i)+Stairs.Run/2, y=(int)Stairs.Y(i+1);
                    g.DrawLine(pen,x,y+Stairs.Rise,x,y); g.DrawLine(pen,x,y,x+Stairs.Run,y);
                    int a=241+17*i,b=10+18*i;
                    g.DrawLine(pen,a,b,a,b+18); g.DrawLine(pen,a,b+18,a+17,b+18);
                }
                g.DrawRectangle(pen,408,226,124,18);
                g.FillRectangle(Brushes.White,10,244,800,12);
                g.DrawRectangle(pen,9,244,802,12);
            }
            Door(g,573,62,180,182,0,true);
            Door(g,680,280,98,216,open,false);
        }

        internal static void Render(Graphics g,Resident[] residents)
        {
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.FillRectangle(Brushes.Black,0,0,820,506);
            g.FillRectangle(Brushes.White,10,10,800,486);
            var state=g.Save();
            g.SetClip(new Rectangle(10,10,800,486),CombineMode.Intersect);
            double door=0;
            foreach(var r in residents) if(r!=null) door=Math.Max(door,r.Door);
            Interior(g,door);
            foreach(var r in residents) if(r!=null) Drawing.Draw(g,r.Actor,(float)r.X,(float)r.Y,1);
            g.Restore(state);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            float k=Zoom;
            if(k<=0) return;
            var g=e.Graphics;
            g.TranslateTransform((ClientSize.Width-820*k)/2,(ClientSize.Height-506*k)/2);
            g.ScaleTransform(k,k);
            Render(g,guests);
        }
        protected override void Dispose(bool disposing)
        {
            if(disposing) {timer.Dispose();room.House=null;}
            base.Dispose(disposing);
        }
    }
}
