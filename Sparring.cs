using System;
using System.Drawing;

namespace LittleCoal
{
    sealed partial class Studio
    {
        public bool AutoSpar=true;
        internal double NextSpar=18;
    }

    sealed partial class Pet
    {
        internal Pet Partner { get; private set; }
        internal bool Attacker, SweepFirst;
        internal const double RoundLength=5.85;
        internal double SparTime;
        double mark,roundScale;
        int toward;
        Rectangle arena;

        internal bool CanSpar(Pet other)
        {
            return other!=null && other!=this && Member>=0 && other.Member>=0 &&
                Partner==null && other.Partner==null && Area==other.Area &&
                Action!=Act.Held && other.Action!=Act.Held &&
                Area.Width>=180*Math.Max(Scale,other.Scale) && Area.Height>=150*Math.Max(Scale,other.Scale);
        }

        internal bool StartSpar(Pet other)
        {
            if(!CanSpar(other)) return false;
            Pet left=X<=other.X?this:other, right=left==this?other:this;
            double lo=Area.Left+82*left.Scale,hi=Area.Right-82*right.Scale;
            double center=Limit((X+other.X)/2,lo,hi);
            if(Room!=null)
            {
                if(Room.Sofa && Room.CouchY>Area.Bottom-148*Math.Max(Scale,other.Scale) &&
                    center+82*right.Scale>Room.Couch && center-82*left.Scale<Room.SofaRect.Right)
                {
                    double a=Room.Couch-82*right.Scale,b=Room.SofaRect.Right+82*left.Scale;
                    if(a>=lo && (b>hi || center-a<b-center)) center=a;
                    else if(b<=hi) center=b;
                }
                Room.NextSpar=Room.Time+75;
            }
            bool sweep=random.Next(2)==0;
            left.PrepareRound(right,center,1,left==this,sweep);
            right.PrepareRound(left,center,-1,right==this,sweep);
            return true;
        }

        void PrepareRound(Pet other,double center,int side,bool lead,bool sweep)
        {
            if(support.Valid || Air || Action==Act.Climb || Y<Area.Bottom-1) BackToFloor();
            else Command(Act.Idle);
            Follow=Stay=Rest=false;
            Partner=other;
            toward=side;
            mark=center-side*30*Scale;
            roundScale=Scale;
            arena=Area;
            Attacker=lead;
            SweepFirst=sweep;
            SparTime=0;
        }

        internal void EndSpar()
        {
            if(Partner==null) return;
            Pet other=Partner;
            // Sample both final poses for blending before releasing the pair.
            LeaveRound();
            other.LeaveRound();
            Partner=other.Partner=null;
        }

        void LeaveRound()
        {
            if(Action==Act.Spar || Action==Act.Walk)
            {
                VX=VY=0;
                Change(Act.Idle,1.2);
            }
            greetAfter=Time+10;
            nextVisit=Math.Max(nextVisit,Time+3);
        }

        bool SparStep(double dt)
        {
            if(Area!=arena || Scale!=roundScale || Partner.Area!=arena || Partner.Scale!=Partner.roundScale)
            {
                EndSpar();
                return true;
            }
            if(Action!=Act.Spar)
            {
                if(Math.Abs(X-mark)>2*Scale)
                {
                    if(Action!=Act.Walk)
                    {
                        WalkTo(mark,60,1.25);
                        Running=Math.Abs(mark-X)>105*Scale;
                        if(Running) stride=46;
                    }
                    return false;
                }
                X=mark;
                VX=VY=0;
                Face(toward);
                Change(Act.Spar,RoundLength);
            }
            // Separate WinForms timers share the slower clock. A paused menu
            // cannot leave the other fighter punching an abandoned position.
            if(Partner.Action==Act.Spar)
            {
                SparTime=Math.Min(SparTime+dt,Partner.SparTime+.065);
                if(RoundTime>=RoundLength) EndSpar();
            }
            return true;
        }

        internal double RoundTime { get { return Action==Act.Combo?Age:Partner==null?StageClock:Math.Min(SparTime,Partner.SparTime); } }
    }

    static partial class Drawing
    {
        // Both roots stay 30 local units from the center line. Share a world
        // space contact point even when the two pets use different scales.
        static Pose SparPose(Pet p)
        {
            double t=p.RoundTime;
            bool solo=p.Action==Act.Combo;
            bool lead=solo || p.Attacker;
            double ratio=p.Partner==null?1:Math.Min(1,p.Partner.Scale/p.Scale);
            double bob=1.2*Sin(9*t+p.Member);
            V hip=new V(-1,-41+bob), chest=new V(4,-67+bob), neck=new V(4,p.Member==2?-14:-11);
            V l=new V(15,-57+bob),r=new V(26,-69+bob);
            V rear=new V(-21,-2.8),front=new V(18,-2.8);
            double jab=Beat(t,.54,.68,.74,.92);
            double cross=Beat(t,.96,1.08,1.14,1.42);
            double prep=Beat(t,.29,.49,.52,.68)+Beat(t,.78,.93,.96,1.08);
            bool reverse=!solo && p.SweepFirst;
            double high=t-(reverse?2.52:1.46);
            double low=t-(reverse?1.46:2.52);
            double kick=Beat(high,.29,.46,.53,.78);
            double sweep=Beat(low,.27,.43,.54,.83);
            double fly=Beat(t,3.93,4.12,4.22,4.51);
            double bump=Beat(t,5.04,5.33,5.51,5.82);
            double level=(66-13*Beat(t,.82,1.02,1.25,1.5))*ratio;
            double bend=Math.Min(19,66-level);
            // Jab, recoil, then drive the opposite shoulder through the guard.
            if(lead)
            {
                double punch=jab+cross;
                hip+=new V(-5,4)*prep+new V(6,2+bend)*punch;
                chest+=new V(-9,4)*prep+new V(10,1+bend)*punch;
                r+=new V(-11,3)*prep;
                l+=new V(-7,4)*prep;
                front+=new V(5,-5*Sin(punch*Math.PI))*punch;
                r=Mix(r,new V(30+10*ratio,-level),jab);
                l=Mix(l,new V(30+10*ratio,-level),cross);
                r=Mix(r,new V(22,-46+bend*.5),cross);
            }
            else
            {
                double block=Beat(t,.47,.65,.76,.92)+Beat(t,.91,1.06,1.16,1.41);
                double shock=Beat(t,.73,.81,.83,.97)+Beat(t,1.13,1.23,1.27,1.47);
                hip+=new V(-5,3)*shock+new V(0,bend)*block;
                chest+=new V(-10,4)*shock+new V(0,bend)*block;
                r=Mix(r,new V(30-10*ratio,-level),block);
                l=Mix(l,new V(11,-53+bend),block);
            }
            // Chamber the knee before the high counter. The other pet ducks
            // through the arc, then sweeps low as its opponent tucks both feet.
            if(solo ? t>=2.48 && t<3.54 : lead)
            {
                double duck=Beat(high,.12,.39,.59,.91);
                double down=Beat(low,.02,.32,.61,.99);
                hip=Mix(hip,new V(-8,-16),duck);
                chest=Mix(chest,new V(-5,-33),duck);
                r=Mix(r,new V(17,-24),duck);
                l=Mix(l,new V(-12,-19),duck);
                hip=Mix(hip,new V(3,-13),down);
                chest=Mix(chest,new V(-17,-28),down);
                l=Mix(l,new V(-26,-3),down);
                r=Mix(r,new V(9,-27),down);
                front=Mix(front,new V(7,-12),down);
                front=Mix(front,new V(48,-8),sweep);
                double brace=Beat(t,3.76,4.08,4.24,4.62);
                double recoil=Beat(t,4.21,4.38,4.44,4.89);
                hip+=new V(-5,4+bend)*brace+new V(-9,6)*recoil;
                chest+=new V(-6,bend)*brace+new V(-16,6)*recoil;
                r=Mix(r,new V(30-12*ratio,-level),brace);
                l=Mix(l,new V(22-10*ratio,-level+8),brace);
                rear+=new V(-10*recoil,-6*Sin(recoil*Math.PI));
            }
            else
            {
                double chamber=Beat(high,.04,.28,.68,.96);
                hip=Mix(hip,new V(5,-46),chamber);
                rear=Mix(rear,new V(-4,-2.8),chamber);
                rear.Y-=6*Sin(Math.PI*chamber);
                chest=Mix(chest,new V(-17,-65),chamber);
                l=Mix(l,new V(-39,-49),chamber);
                r=Mix(r,new V(5,-61),chamber);
                front=Mix(front,new V(17,-39),chamber);
                front=Mix(front,new V(46,-67),kick);
                front.Y-=7*Sin(kick*Math.PI);
                double hop=Pet.Limit((low-.18)/.62,0,1);
                double rise=4*hop*(1-hop);
                double load=Beat(low,0,.15,.18,.32)+Beat(low,.73,.81,.84,1.03);
                hip.Y+=11*load-22*rise;
                chest.Y+=12*load-20*rise;
                rear+=new V(10,-38)*rise;
                front+=new V(-8,-39)*rise;
                l=Mix(l,new V(-20,-72),rise);
                r=Mix(r,new V(29,-80),rise);
                double jump=Pet.Limit((t-3.78)/.86,0,1);
                double air=4*jump*(1-jump);
                double coil=Beat(t,3.53,3.74,3.78,3.95)+Beat(t,4.50,4.65,4.69,4.98);
                hip+=new V(-5,14)*coil+new V(4,-24+bend)*air;
                chest+=new V(1,15)*coil+new V(-19,-17+bend)*air;
                l.Y+=12*load+16*coil;
                r.Y+=12*load+16*coil;
                rear+=new V(5,-41+bend)*air;
                front+=new V(-7,-46+bend)*air;
                front=Mix(front,new V(30+12*ratio,-level),fly);
                l=Mix(l,new V(-37,-68+bend),air);
                r=Mix(r,new V(7,-84+bend),air);
            }
            r=Mix(r,new V(30,-58*ratio),bump);
            chest+=new V(6,4+Math.Min(16,58-58*ratio))*bump;
            hip.Y+=Math.Min(16,58-58*ratio)*bump;
            V backKnee=Joint(hip,rear,23,1),frontKnee=Joint(hip,front,23,1);
            // In the sweep the rear shin folds flat against the floor.
            backKnee.Y=Math.Min(backKnee.Y,-2.8);
            frontKnee.Y=Math.Min(frontKnee.Y,-2.8);
            return new Pose {
                Hip=hip,Chest=chest,Head=chest+neck,
                LeftHand=l,RightHand=r,LeftArm=Joint(chest,l,15,-1),RightArm=Joint(chest,r,15,-1),
                LeftFoot=rear,RightFoot=front,LeftKnee=backKnee,RightKnee=frontKnee
            };
        }

        static void SparEffects(Graphics g,Pet p,Pose pose)
        {
            double t=p.RoundTime;
            double high=t-(p.Action==Act.Spar && p.SweepFirst?2.52:1.46);
            if((p.Action==Act.Combo || !p.Attacker) && high>.29 && high<.63)
            {
                double arc=Beat(high,.29,.46,.49,.63);
                using(var pen=new Pen(Color.FromArgb((int)(175*arc),Pet.Colors[p.Member]),1.8f))
                    g.DrawArc(pen,-45,-96,100,100,24-(float)(58*arc),(float)(34*arc));
            }
            if(p.Action==Act.Combo) return;
            double hit=t<1?.68:t<2?1.08:t<5?4.12:5.33;
            double f=(t-hit)/.15;
            if(f<0 || f>1 || p.Attacker==(hit==4.12)) return;
            V center=hit==4.12?pose.RightFoot:hit==1.08?pose.LeftHand:pose.RightHand;
            Color flash=Color.FromArgb((int)(245*(1-f)),255,223,125);
            for(int i=0;i<6;i++)
            {
                double a=.42+i*Math.PI/3;
                V dir=new V(Math.Cos(a),Sin(a));
                Line(g,flash,1.9,center+dir*(5+8*f),center+dir*(13+6*f));
            }
        }
    }
}
