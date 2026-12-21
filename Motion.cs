using System;
using System.Drawing;

namespace LittleCoal
{
    enum Act { Idle, Walk, Wave, Reach, Sit, Sleep, Snack, Jump, Flip, Fall, Held, Land, Lineup, HighFive, Windup, Stretch, Perch, Lounge, Work, Look, BalancePose, Yawn, Think, Dance, Clap,
        Bow, Salute, Scratch, Cheer, Point, ShadowBox, Kick, March, Cartwheel, Roll, Handstand, Climb, LookUp, PressButton, Spar, Combo,
        Hobby, Ride, Hang, Visit }

    // Positions and velocities are in desktop pixels. The rig uses scale-independent units.
    sealed partial class Pet
    {
        readonly Random random;
        public readonly int Member;
        public static readonly string[] Names = { "小红", "小绿", "小橙", "小蓝", "小黄" };
        public static readonly Color[] Colors = {
            Color.FromArgb(220,19,0), Color.FromArgb(96,183,0), Color.FromArgb(255,110,2),
            Color.FromArgb(37,193,255), Color.FromArgb(255,198,1)
        };
        static readonly double[] speeds = { 107, 92, 84, 65, 77 };
        static readonly double[] formation = { -105.56, -56.42, 0, 55.38, 102.70 };
        double greetAfter;
        public double X, Y, VX, VY, Time, Age, Phase, Scale, GazeX, GazeY, Sway;
        public int Facing = 1;
        public Act Action = Act.Idle;
        public bool Follow, Stay, Rest;
        public Rectangle Area;
        public double Heart, Impact, Dust, SpinDuration, Seated;
        public double Pressure, Lean, HandX=27, HandY=-82, Swing, SwingRate;
        public double StepLength { get { return Member<0 ? (Follow?39:31) : stride; } }
        public double Pace=1;
        public bool Running;
        public bool Tiptoe;
        double stride=32;
        public double StopAt,StopUntil;
        public Pose StopPose;
        public int RestFacing;
        public double Progress { get { return Limit(Age/Math.Max(.001,duration),0,1); } }
        public Pose Previous;
        public double BlendTime, BlendStart;
        Act jumpKind;
        Act? afterLanding;
        double jumpVelocity;
        double target, duration, nextGreeting, nextJump, stillTime, lastMouseX, lastMouseY;
        public double Left { get { return Area.Left + 36 * Scale; } }
        public double Right { get { return Area.Right - 36 * Scale; } }
        public bool Air { get { return Action == Act.Jump || Action == Act.Fall || Action == Act.Flip || Action==Act.PressButton; } }

        public Pet(Rectangle area, double scale, int seed, int member = -1)
        {
            Member = member;
            Area = area;
            Scale = scale;
            random = new Random(seed);
            Home();
        }

        public void Home()
        {
            StopActivity();
            Leave();
            CancelTrip();
            pendingTrip=new Ledge();
            tripRetries=0;
            nextVisit=Time+4+Math.Max(0,Member)*2.35;
            Rest = Follow = Stay = false;
            X = Area.Left + Area.Width * .74;
            Y = Area.Bottom;
            Facing = -1;
            VX = VY = 0;
            Seated = 0;
            afterLanding=null;
            Swing=SwingRate=Pressure=Lean=Phase=Heart=Dust=0;
            if (Member < 0) Change(Act.Wave, 2.1);
            else
            {
                X = Area.Left + Area.Width*.5 + formation[Member]*Math.Min(Scale, Area.Width/270.0);
                Facing=1;
                Change(Act.Lineup, 2.25 + Member*.17);
            }
            BlendTime=0;
            StopUntil=0;
        }

        public static double Limit(double value, double lo, double hi)
        {
            return Math.Max(lo, Math.Min(hi, value));
        }

        void Transition(double seconds, bool mirror)
        {
            if (Member<0) return;
            Previous=Drawing.Sample(this);
            if(mirror) Previous.Mirror();
            BlendStart=Time;
            BlendTime=seconds;
        }

        void Face(int side)
        {
            if(side==Facing) return;
            Transition(.15,true);
            Facing=side;
        }

        void Change(Act action, double seconds)
        {
            if(action==Act.Roll)
            {
                double ahead=(ClampWalk(X+Facing*110*Scale)-X)*Facing;
                double behind=(X-ClampWalk(X-Facing*110*Scale))*Facing;
                if(ahead<109*Scale && behind>ahead) Face(-Facing);
            }
            // Ground contact and takeoff have their own continuous poses.
            if(action==Act.Land || action==Act.Flip || action==Act.Jump || action==Act.Lineup)
                BlendTime=0;
            else Transition(action==Act.Fall || action==Act.Held || action==Act.Windup ? .085 : .16,false);
            if(action==Act.Walk && Action!=Act.Walk)
            {
                Phase=0;
                StopUntil=0;
                Running=Follow || (Busy && Math.Abs(target-X)>130*Scale);
                stride=Running?46:approaching||Busy?35:
                    (Member==0?34:Member==1?32:Member==3?28:31)*Math.Sqrt(Pace);
            }
            Action = action;
            Age = 0;
            duration = seconds;
        }

        public void Drop()
        {
            Y+=HangOffset;
            Leave();
            CancelTrip();
            Change(Act.Fall, 0);
        }

        public void Grab()
        {
            StopActivity();
            afterLanding=null;
            Leave();
            CancelTrip();
            pendingTrip=new Ledge();
            tripRetries=0;
            Rest = false;
            VX = VY = 0;
            Change(Act.Held, 0);
        }

        public void Release(double dx, double dy)
        {
            VX = Limit(dx, -880 * Scale, 880 * Scale);
            VY = Limit(dy, -680 * Scale, 780 * Scale);
            Drop();
        }

        public void Command(Act action)
        {
            if (Action == Act.Held) return;
            if (Action==Act.PressButton || Action==Act.Climb) Drop();
            StopActivity();
            Rest = action == Act.Sleep;
            if (Air)
            {
                if (action == Act.Wave) { Heart = 1.3; return; }
                afterLanding=action;
                return;
            }
            CancelTrip();
            pendingTrip=new Ledge();
            tripRetries=0;
            VX = VY = 0;
            if (action == Act.Flip || action == Act.Jump)
            {
                double ceiling=InWindow?support.Frame.Top:Area.Top;
                double height = Math.Min(action == Act.Flip ? 92 : 58, (Y - ceiling) / Scale - 108);
                if (height < 45) { Change(Act.Wave, 1.6); return; }
                jumpVelocity=-Math.Sqrt(2*1480*height);
                jumpKind=action;
                if (Member>=0) Change(Act.Windup,action==Act.Flip?.245:.195);
                else Launch();
                return;
            }
            Change(action, Duration(action));
        }

        public static double Duration(Act action)
        {
            switch(action)
            {
                case Act.Snack: return 2.6;
                case Act.Sleep: return 20;
                case Act.Stretch: return 2.45;
                case Act.Look: return 2.3;
                case Act.BalancePose: return 2.4;
                case Act.Yawn: return 2.4;
                case Act.Think: return 2.8;
                case Act.Dance: return 3.6;
                case Act.Clap: return 2.1;
                case Act.Perch: return 6;
                case Act.Bow: return 2.2;
                case Act.Salute: return 2.0;
                case Act.Scratch: return 2.8;
                case Act.Cheer: return 2.4;
                case Act.Point: return 2.2;
                case Act.ShadowBox: return 2.8;
                case Act.Kick: return 2.0;
                case Act.Combo: return 5.05;
                case Act.March: return 3.4;
                case Act.Cartwheel: return 1.3;
                case Act.Roll: return 1.38;
                case Act.Handstand: return 2.8;
                case Act.LookUp: return 2.9;
                default: return 1.8;
            }
        }

        void Launch()
        {
            if(climbPending) { JumpToGrip(); return; }
            if(destination.Valid) Aim();
            else
            {
                VY=jumpVelocity*Scale;
                SpinDuration=-2*jumpVelocity/1480;
            }
            if(!InWindow || destination.Valid) Leave();
            Change(jumpKind,SpinDuration);
        }

        public void WalkTo(double destination,double seconds,double pace=1,bool tiptoe=false)
        {
            Pace=pace;
            Tiptoe=tiptoe;
            target=ClampWalk(destination);
            Face(target<X?-1:1);
            Change(Act.Walk,seconds);
        }

        public void Stroll(double pace,bool tiptoe=false)
        {
            if(Air || Action==Act.Held || Action==Act.Climb) return;
            StopActivity();
            CancelTrip();
            Follow=Rest=Stay=false;
            double left=ClampWalk(Left),right=ClampWalk(Right);
            double end=(right-X>X-left)?right:left;
            WalkTo(X+(end-X)*.88,6.5,pace,tiptoe);
        }

        public void Pat()
        {
            Heart = 1.35;
            nextGreeting = Time + 5;
            Command(Act.Wave);
        }

        public void Meet(Pet other)
        {
            if (Travelling || other.Travelling || StandingOn!=other.StandingOn || support.Key!=other.support.Key || Member<0 || other.Member<0 || Air || other.Air || Action==Act.Held || other.Action==Act.Held ||
                Action==Act.Lineup || other.Action==Act.Lineup || Math.Abs(Y-other.Y)>6) return;
            double spacing=(Scale+other.Scale)*.5;
            double d=Math.Abs(X-other.X)/spacing;
            if (d>56) return;
            int side=X<=other.X ? 1 : -1;
            if(d<43 && !Stay && !Rest && !Follow && Action==Act.Walk && VX*side>0)
            {
                target=ClampWalk(X-side*130*Scale);
                return;
            }
            if (Stay || other.Stay || Rest || other.Rest || Follow || other.Follow ||
                Time<greetAfter || other.Time<other.greetAfter || d<46 ||
                !(Action==Act.Walk || Action==Act.Idle) || !(other.Action==Act.Walk || other.Action==Act.Idle) ||
                (VX-other.VX)*side<=0) return;
            if(Room!=null && Room==other.Room && Room.AutoSpar && Room.Time>=Room.NextSpar &&
                !support.Valid && !BehindWindow && !other.BehindWindow && random.Next(3)==0 &&
                StartSpar(other)) return;
            Face(side);
            other.Face(-side);
            double gap=Math.Abs(other.X-X);
            HandX=other.HandX=gap/(Scale+other.Scale);
            double contactY=(Y+other.Y)*.5-80*spacing;
            HandY=(contactY-Y)/Scale;
            other.HandY=(contactY-other.Y)/other.Scale;
            VX=other.VX=0;
            Change(Act.HighFive,1.05);
            other.Change(Act.HighFive,1.05);
            greetAfter=Time+9;
            other.greetAfter=other.Time+9;
        }

        void Choose()
        {
            double r = random.NextDouble();
            if (Stay || Follow) { Change(Act.Idle, 1); return; }
            if (Member<0)
            {
                if (r < .54)
                {
                    double left=ClampWalk(Left),right=ClampWalk(Right);
                    WalkTo(left + random.NextDouble() * (right - left),3 + random.NextDouble() * 4,1);
                }
                else if (r < .70) Change(Act.Sit, 4 + random.NextDouble() * 5);
                else if (r < .80) Change(Act.Sleep, 8);
                else if (r < .90) Command(Act.Jump);
                else Change(Act.Wave, 1.7);
                return;
            }
            if (OnShelf && r<.23) { Perch(); return; }
            if (r < .40)
            {
                bool quiet=r<.08;
                double left=ClampWalk(Left),right=ClampWalk(Right);
                WalkTo(left + random.NextDouble() * (right - left),3 + random.NextDouble() * 4,
                    quiet ? .62 : .72+.57*random.NextDouble(),quiet);
                return;
            }
            if (r < .45) { Change(Act.Look,2.3); return; }
            if (r < .49) { Change(Act.BalancePose,2.4); return; }
            if (r < .53) { Change(Act.Think,2.8); return; }
            if (r < .57) { Change(Act.Yawn,2.4); return; }
            if (r < .61) { Change(Act.Dance,3.6); return; }
            if (r < .65) { Change(Act.Clap,2.1); return; }
            if (r < .68) { Change(Act.Scratch,2.8); return; }
            if (r < .70) { Change(Act.Bow,2.2); return; }
            if (r < .72) { Change(Act.Salute,2.0); return; }
            if (r < .75) { Change(Act.Cheer,2.4); return; }
            if (r < .77) { Change(Act.Point,2.2); return; }
            if (r < .80) { Change(Act.ShadowBox,2.8); return; }
            if (r < .82) { Change(Act.Kick,2.0); return; }
            if (r < .85) { Change(Act.March,3.4); return; }
            if (r < .88) { Change(Act.Cartwheel,1.3); return; }
            if (r < .90) { Change(Act.Roll,Duration(Act.Roll)); return; }
            if (r < .92) { Change(Act.Handstand,2.8); return; }
            if (r < .945 && WindowOverhead()) { Change(Act.LookUp,2.9); return; }
            if (r < .955) { Change(Act.Sit, 4 + random.NextDouble() * 5); return; }
            if (r < .98) { Change(Act.Sleep, 8); return; }
            if (r < .995)
            {
                if (Member==0) Command(Act.Jump);
                if (Member==1) Change(Act.Wave,1.8);
                if (Member==2) Command(Act.Flip);
                if (Member==3) Command(Act.Snack);
                if (Member==4) Change(Act.Sit,4);
                return;
            }
            Change(Act.Stretch,2.45);
        }

        void Fly(double dt)
        {
            if(climbPending)
            {
                double step=Math.Min(dt,Math.Max(0,SpinDuration-Age+dt));
                Y+=(VY+flightGravity*step*.5)*step;
                VY+=flightGravity*step;
                if(Age>=SpinDuration) BeginGrip();
                return;
            }
            double old = Y;
            X += VX * dt;
            if (X < Left || X > Right)
            {
                X = Limit(X, Left, Right);
                VX *= -.58;
            }
            double g=flightGravity>0 ? flightGravity : 1480*Scale;
            Y += (VY + g * dt * .5) * dt;
            VY += g * dt;
            if (Y < Area.Top + 96 * Scale && VY < 0) VY *= -.2;
            if(VY<0) return;
            Ledge below=FirstBelow(old,X);
            bool hit=below.Valid && old<=below.Top && Y>=below.Top && below.Contains(X,10*Scale);
            if(!hit && Y<Area.Bottom) return;
            support=hit?below:new Ledge();
            Y=hit?below.Top:Area.Bottom;
            bool mid=tripDropShelf;
            if(hit && destination.Valid && !mid) X=destinationX;
            if(hit) nextVisit=Time+8+random.NextDouble()*9;
            if(!mid) CancelTrip();
            Impact = Limit(VY / Scale / 700, .28, 1);
            Dust = .33;
            VX = VY = 0;
            Change(Act.Land,Member<0?.26:.36);
        }

        public void Step(double dt, Point mouse)
        {
            Time += dt;
            Age += dt;
            Heart = Math.Max(0, Heart - dt);
            Dust = Math.Max(0, Dust - dt);
            bool sitting = Action == Act.Sleep || Action == Act.Sit;
            Seated = Air || Action == Act.Held ? 0 : Limit(Seated + (sitting ? 2.8 : -4.5) * dt, 0, 1);
            double dx = (mouse.X - X) / Scale, dy = (mouse.Y - Y) / Scale + 77;
            bool nearby = dx * dx + dy * dy < 135 * 135;
            double blend = 1 - Math.Exp(-10 * dt);
            GazeX += (Limit(dx / 60, -1, 1) - GazeX) * blend;
            GazeY += (Limit(dy / 80, -1, 1) - GazeY) * blend;
            Balance*=Math.Exp(-7*dt);
            Sway += (Limit(VX / Scale / 560, -1, 1) - Sway) * blend;
            SwingRate+=((Action==Act.Held ? -Sway : 0)*95-Swing*95-SwingRate*8)*dt;
            Swing+=SwingRate*dt;
            Lean+=((Action==Act.Walk ? VX/Scale/222 : 0)-Lean)*blend;
            Pressure+=(0-Pressure)*blend;
            if (Math.Abs(mouse.X - lastMouseX) + Math.Abs(mouse.Y - lastMouseY) > 3)
            {
                stillTime = 0;
                lastMouseX = mouse.X;
                lastMouseY = mouse.Y;
            }
            else stillTime += dt;
            UpdateDuck(dt);
            if (Action == Act.Held) return;
            if (LifeStep(mouse)) return;
            if (Action == Act.PressButton) { StepButton(); return; }
            if (Action == Act.Climb) { ClimbStep(); return; }
            if (Air) { Fly(dt); return; }
            X = Limit(X, Left, Right);
            if (support.Valid && (OnShelf || support.Control) && !support.Contains(X,0))
            {
                Drop();
                return;
            }
            if (!support.Valid && Action!=Act.Lounge) Y = Area.Bottom;
            if(Action==Act.Roll && !Stay)
            {
                double advance=Drawing.RollTravel(Progress)-Drawing.RollTravel((Age-dt)/duration);
                X=ClampWalk(X+Facing*advance*Scale);
            }
            if(Action==Act.Windup)
            {
                if(Age>=duration) Launch();
                return;
            }
            if (Action == Act.Land)
            {
                if(Age<duration) return;
                if(pendingTrip.Valid) { ResumePendingTrip(); return; }
                tripRetries=0;
                if(afterLanding.HasValue)
                {
                    Act next=afterLanding.Value;
                    afterLanding=null;
                    Command(next);
                    return;
                }
                if(destination.Valid) { tripDropShelf=false; AdvanceTrip(); return; }
                if(InWindow && !Stay && !Rest && !Follow)
                {
                    Stroll(.9);
                    return;
                }
            }
            if (Partner!=null && SparStep(dt)) return;
            if (Partner==null && StudioStep()) return;
            if (Action == Act.HighFive && Age>=duration)
            {
                WalkTo(X-Facing*Scale*165,2);
            }
            if (Rest) { if (Action != Act.Sleep) Change(Act.Sleep, 20); return; }
            if (Action == Act.Snack && Age >= 1.85 && Age - dt < 1.85) Heart = 1.35;
            if (Action != Act.Walk && Action != Act.Idle)
            {
                if (Action == Act.Sleep && nearby && stillTime < .12) Change(Act.Wave, 1.3);
                if (Age < duration) return;
                // A short nap ends with a yawn before going back to idling.
                if (Action == Act.Sleep) Change(Act.Yawn, 2.4);
                else Change(Act.Idle, 1.3 + 1.8 * random.NextDouble());
            }
            if (ExploreNow()) return;
            if (nearby && Math.Abs(dx) > 14 && Action == Act.Idle) Face(dx > 0 ? 1 : -1);
            if (!Travelling && nearby && Time > nextGreeting && stillTime < .3 && Math.Abs(dx) < 64)
            {
                nextGreeting = Time + 5;
                VX = 0;
                Face(dx >= 0 ? 1 : -1);
                Change(Act.Reach, 1.05);
                return;
            }
            if (Follow)
            {
                if (Math.Abs(dx)>48)
                    target = ClampWalk(mouse.X - Math.Sign(dx) * 48 * Scale);
                else target=X;
                if (Math.Abs(dx)>65 && Math.Abs(target-X)>4*Scale && Action!=Act.Walk) WalkTo(target,1);
                if (Math.Abs(dx) < 68 && dy < -32 && Time > nextJump && stillTime < .6)
                {
                    nextJump = Time + 3;
                    Command(Act.Jump);
                    return;
                }
            }
            if (Action == Act.Walk)
            {
                double distance = (target - X) / Scale;
                double maxSpeed=Busy ? (Running ? 177 : 94) : approaching ? 145 : Follow ? 222 : Member<0 ? 82 : speeds[Member]*Pace;
                if(Member>=0)
                {
                    // Carry momentum through mid-stance, ease into each weight transfer.
                    maxSpeed*=1+.068*Math.Sin(Phase*2-.9)+.024*Math.Sin(Phase+.8)+.033*Math.Sin(Time*2.4+Member);
                    if(Age<.04 && !Follow && !Busy && !approaching && Math.Abs(VX)<1) return;
                }
                double acceleration=Follow ? 1050 : 530;
                double current=VX/Scale;
                double desired=Math.Sign(distance)*Math.Min(maxSpeed,Math.Sqrt(2*acceleration*Math.Abs(distance)));
                if (Stay || (!Follow && Age>=duration) || Math.Abs(distance)<1.2) desired=0;
                double speed=current+Limit(desired-current,-acceleration*dt,acceleration*dt);
                if (desired==0 && Math.Abs(speed)<.01)
                {
                    VX = 0;
                    if (approaching) { PrepareTrip(); return; }
                    if (climbWalk) { StepOffShelf(); return; }
                    if (tripWalk) { FinishTripWalk(); return; }
                    if(Member>=0 && !Busy)
                    {
                        StopPose=Drawing.Sample(this);
                        StopAt=Time;
                        StopUntil=Time+.245;
                        RestFacing=Facing;
                    }
                    Change(Act.Idle, 1.7);
                    return;
                }
                if(Math.Abs(speed)>1) Face(Math.Sign(speed));
                Pressure+=(speed-current)/maxSpeed;
                VX=speed*Scale;
                double old=X;
                X=ClampWalk(X+VX*dt);
                Phase+=Math.Abs(X-old)/Scale*Math.PI/StepLength;
            }
            else if (Age >= duration) Choose();
        }
    }
}
