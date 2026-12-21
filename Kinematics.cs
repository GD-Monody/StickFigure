using System;

namespace LittleCoal
{
    // Coordinates are local to the root, in the direction of travel, with y=0 at the ground.
    struct Pose
    {
        public V Head,Chest,Hip,LeftArm,LeftHand,RightArm,RightHand,LeftKnee,LeftFoot,RightKnee,RightFoot;

        static void Reverse(ref V a,ref V b)
        {
            V swap=a;
            a=new V(-b.X,b.Y);
            b=new V(-swap.X,swap.Y);
        }
        public void Mirror()
        {
            Hip.X=-Hip.X;
            Chest.X=-Chest.X;
            Head.X=-Head.X;
            Reverse(ref LeftArm,ref RightArm);
            Reverse(ref LeftHand,ref RightHand);
            Reverse(ref LeftKnee,ref RightKnee);
            Reverse(ref LeftFoot,ref RightFoot);
        }
    }

    static partial class Drawing
    {
        static readonly double[] tilt={6,3,7,5,2};
        static readonly double[] armDelay={.08,-.06,.16,.32,.12};
        static readonly double[] bounce={2.7,3.3,2.45,1.7,2.1};
        static readonly double[] breathRate={3.7,3.4,3.1,2.7,3.05};

        static double Beat(double t,double start,double peak,double release,double end)
        {
            return Ease((t-start)/(peak-start))*Ease((end-t)/(end-release));
        }

        // A stride has two steps. During support x decreases exactly by the distance
        // traveled by the root. A cubic swing matches that velocity at both ends.
        internal static V Foot(double phase,double length,bool run)
        {
            double q=phase%2, stance=run?.68:1.0;
            double x=(stance*.5-q)*length, y=-2.75;
            if(q>stance)
            {
                double u=(q-stance)/(2-stance);
                x+=2*length*Ease(u);
                double arc=Sin(Math.PI*u);
                y-=(run?22:10)*arc*arc*(1.15-.6*u);
                if(run) x-=8*arc*arc;
            }
            return new V(x,y);
        }

        static V StepFoot(Pet p,double phase,int leg)
        {
            double stance=p.Running?.68:1.0;
            double q=phase%2;
            double step=Math.Floor(phase/2)*2-leg;
            // Each touchdown has a small, persistent stride variation. Only
            // interpolate between footprints while this foot is off the ground.
            double seed=p.Member*2.38+step*2.15;
            double f=Ease((q-stance)/(2-stance));
            V point=Foot(phase,p.StepLength,p.Running);
            point.X+=1.85*((1-f)*Sin(seed)+f*Sin(seed+4.3));
            if(q>stance)
            {
                double swing=(q-stance)/(2-stance);
                double roll=Sin(swing*Math.PI);
                point.X-=roll*roll*(p.Tiptoe?6:2.5)*Sin(swing*2*Math.PI);
                point.Y-=(p.Tiptoe?10:1.7)*roll*roll*(1+.3*Sin(seed));
            }
            return point;
        }

        static V SwingHand(double angle,bool run,double strength,double bias)
        {
            // The elbow leads the wrist. It folds on the forward stroke, then
            // opens as the hand trails past the hip.
            double s=Sin(angle), bend=run?1.36:.38;
            double upper=(run?.96:.62)*strength*s-bend*.55+bias;
            double lower=(run?.83:.58)*strength*Sin(angle-.46)+bend*.45+.24*s+bias;
            return new V(15*(Sin(upper)+Sin(lower)),15*(Math.Cos(upper)+Math.Cos(lower)));
        }

        static Pose BlendPose(Pose from,Pose to,double f)
        {
            to.Hip=Mix(from.Hip,to.Hip,f);
            to.Chest=Mix(from.Chest,to.Chest,f);
            to.Head=Mix(from.Head,to.Head,f);
            to.LeftArm=Mix(from.LeftArm,to.LeftArm,f);
            to.RightArm=Mix(from.RightArm,to.RightArm,f);
            to.LeftHand=Mix(from.LeftHand,to.LeftHand,f);
            to.RightHand=Mix(from.RightHand,to.RightHand,f);
            to.LeftKnee=Mix(from.LeftKnee,to.LeftKnee,f);
            to.RightKnee=Mix(from.RightKnee,to.RightKnee,f);
            to.LeftFoot=Mix(from.LeftFoot,to.LeftFoot,f);
            to.RightFoot=Mix(from.RightFoot,to.RightFoot,f);
            return to;
        }

        static Pose Lineup(int m,double t)
        {
            V breath=new V(0,.85*Sin(t*3));
            return new Pose {
                Head=Reference(m,0)+breath,Chest=Reference(m,1)+breath,Hip=Reference(m,2),
                LeftArm=Reference(m,3)+breath,LeftHand=Reference(m,4)+breath,
                RightArm=Reference(m,5)+breath,RightHand=Reference(m,6)+breath,
                LeftKnee=Reference(m,7),LeftFoot=Reference(m,8),
                RightKnee=Reference(m,9),RightFoot=Reference(m,10)
            };
        }

        // Advance in wall coordinates. Each planted limb stays put until
        // its partner takes over, even as the torso accelerates.
        static V Grip(double travel,double x,double y)
        {
            double phase=travel%28;
            double reach=Ease((phase-14)/14);
            return new V(x-6*Sin(Math.PI*reach),y+phase-28*reach);
        }

        static Pose WallPose(Pet p,bool catching)
        {
            double m=catching?0:p.Mantle, edge=catching?20:p.GripX;
            double lip=catching?-88:p.LipY;
            double d=catching?0:p.ClimbTravel;
            double fold=Beat(m,.14,.59,.73,1), rise=Ease(m/.22);
            double lean=Sin(m*Math.PI);
            V hip=new V(-2-3*lean,-46+18*fold);
            V chest=hip+new V(5+10*lean,-27+5*fold);
            V head=chest+new V(-3+12*lean,p.Member==2?-14:-11);
            V lh=Mix(Grip(d,edge,-88),new V(edge+2,lip-2),rise);
            V rh=Mix(Grip(d+14,edge,-88),new V(edge+7,lip-2),rise);
            V lf=Grip(d+14,edge,-22),rf=Grip(d,edge,-22);
            // Transfer weight from fingers to one bent leg before standing.
            rf=Mix(rf,new V(edge+10,lip-2.75),Ease((m-.32)/.28));
            rf=Mix(rf,new V(10,-2.75),Ease((m-.68)/.32));
            lf=Mix(lf,new V(-10,-2.75),Ease((m-.59)/.36));
            lh=Mix(lh,chest+new V(-14,24),Ease((m-.52)/.29));
            rh=Mix(rh,chest+new V(14,24),Ease((m-.67)/.24));
            return new Pose {
                Hip=hip,Chest=chest,Head=head,LeftHand=lh,RightHand=rh,
                LeftArm=Joint(chest,lh,15,-1),RightArm=Joint(chest,rh,15,-1),
                LeftFoot=lf,RightFoot=rf,LeftKnee=Joint(hip,lf,23,1),RightKnee=Joint(hip,rf,23,1)
            };
        }

        // Low, forward-leaning crouch for passing under a foreground window.
        // Pet.Duck blends the normal pose into this one while clearing the edge.
        static Pose DuckPose(Pet p)
        {
            double breath=Sin(p.Time*3.1+p.Member*.7);
            Pose d=new Pose();
            d.Hip=new V(0,-29+breath*.4);
            d.Chest=new V(18,-48+breath*.4);
            d.Head=new V(29,-56+breath*.35);
            d.LeftHand=new V(25,-22+breath*.3);
            d.RightHand=new V(30,-21+breath*.3);
            d.LeftFoot=new V(-12,-2.75);
            d.RightFoot=new V(12,-2.75);
            d.LeftArm=Joint(d.Chest,d.LeftHand,15,-1);
            d.RightArm=Joint(d.Chest,d.RightHand,15,1);
            d.LeftKnee=Joint(d.Hip,d.LeftFoot,23,1);
            d.RightKnee=Joint(d.Hip,d.RightFoot,23,1);
            return d;
        }

        internal static Pose Sample(Pet p)
        {
            int m=p.Member;
            Act act=p.Action;
            if(act==Act.Hobby && m==1) act=Act.Dance;
            if(act==Act.Climb) return WallPose(p,false);
            double a=p.Age, t=p.Time+1.37*m, u=p.Progress;
            bool sleep=act==Act.Sleep, walk=act==Act.Walk, run=walk && p.Running;
            double breath=Sin(t*(sleep?1.9:breathRate[m]));
            double shift=1.55*Sin(1.4*t)+.48*Sin(2.5*t);
            double look=p.GazeX*p.Facing;
            double sit=Ease(p.Seated);
            double lead=p.Lean*p.Facing, push=p.Pressure*p.Facing;
            V hip=new V(shift,-46+.52*breath);
            V back=new V(1.2+.6*shift+1.7*look,-28+.72*breath);
            V neck=new V(2+look*3,(m==2?-14:-10.6)+p.GazeY*1.35);
            V lf=new V(-11,-2.75),rf=new V(11,-2.75);
            V lh=new V(-13-shift,25+.6*breath),rh=new V(13-shift,25-.6*breath);
            double relaxed=1, gesture=0;
            if (walk)
            {
                double q=p.Phase/Math.PI;
                double cycle=p.Phase*2;
                double stride=Math.Cos(cycle-(run?1.72:1.14));
                double motion=Ease(a/.26);
                double energy=run?1:Pet.Limit(p.Pace,.64,1.28);
                double hang=Sin(p.Phase-.34);
                double idleLook=run || p.Busy ? 0:Beat(a-m*.29,1.6,2.1,2.4,3.1);
                lf=StepFoot(p,q+1,1);
                rf=StepFoot(p,q,0);
                double lift=run?1:energy*(m==1?1.22:m==3?.76:1);
                lf.Y=-2.75+(lf.Y+2.75)*lift;
                rf.Y=-2.75+(rf.Y+2.75)*lift;
                double rock=Sin(cycle-.58)*1.12+.52*hang;
                hip=new V(rock,(run?-43:-43.7)+stride*(run?4.35:bounce[m]*energy)+Math.Abs(push)*1.7);
                double offset=Math.Max(Math.Abs(lf.X-hip.X),Math.Abs(rf.X-hip.X));
                hip.Y=Math.Max(hip.Y,-2.75-Math.Sqrt(Math.Max(120,46*46-offset*offset)));
                back=new V(tilt[m]*energy+lead*7+push*9-1.8*hang+1.2*breath-5*idleLook,
                    -27+.65*Sin(cycle+.45)+lead*2+.5*breath);
                neck.X=3+look+lead*3.5+push*2+1.2*Sin(cycle-.75)-idleLook*8;
                neck.Y+=.83*Sin(cycle-1.35)-1.3*idleLook;
                double armPhase=p.Phase+Math.PI/2-armDelay[m]-.17+.095*Sin(t*1.7);
                double amplitude=(m==1?1.11:m==3?.81:.97)*energy*(.6+.4*motion);
                lh=SwingHand(armPhase,run,amplitude,-.075-.13*push);
                rh=SwingHand(armPhase+Math.PI,run,amplitude*.94,.035-.13*push);
                if(!run && m==4) lh=Mix(lh,new V(-9,21),.47+.16*breath);
                if(p.Tiptoe)
                {
                    hip.Y+=8+2.2*Sin(cycle);
                    back.X+=9;
                    neck.X+=3;
                    lh=Mix(lh,new V(-18,13+4*hang),.72);
                    rh=Mix(rh,new V(22,3-4*hang),.84);
                }
                else if(!run && p.Pace<.79)
                {
                    double rest=Beat(a,.28,.84,2.21,2.99);
                    lh=Mix(lh,new V(-10,23),rest);
                    rh=Mix(rh,new V(-6,25),rest);
                    back.X-=4*rest;
                }
                relaxed=0;
            }
            else if(act==Act.Look)
            {
                double peer=Beat(a,0,.4,.94,1.4), glance=Beat(a,1.12,1.55,1.89,2.25);
                hip.X+=peer*4-glance*2;
                back.X+=peer*9-glance*10;
                back.Y+=peer*4;
                neck.X+=peer*4-glance*11;
                rh=Mix(rh,new V(15,-18),peer);
                lh=Mix(lh,new V(-6,19),peer+glance);
                gesture=peer;
            }
            else if(act==Act.BalancePose)
            {
                double spread=Beat(a,0,.48,1.65,2.25),lift=Beat(a,.25,.69,1.53,2.1);
                hip.X-=10*spread;
                rf=Mix(rf,hip+new V(12,19),lift);
                back.X+=spread*(-4+3*Sin(a*8));
                lh=Mix(lh,new V(-29,Sin(a*8)*6),spread);
                rh=Mix(rh,new V(29,-Sin(a*8)*6),spread);
            }
            else if(act==Act.Work && p.Site!=null && p.Site.Plan.Count>0)
            {
                double wind=Beat(u,0,.19,.26,.44),cast=Beat(u,.21,.43,.6,.98);
                double height=Pet.Limit((p.WorkY/p.Scale+67)/2,-18,20);
                hip.X+=cast*4-wind*3;
                hip.Y+=cast*(height>0?9:2);
                back.X+=cast*9-wind*7;
                neck.Y+=cast*height*.15;
                lh=Mix(lh,new V(-24,13),cast);
                rh=Mix(rh,new V(9,-25),wind);
                rh=Mix(rh,new V(24,height),cast);
                gesture=wind+cast;
            }
            else if(act==Act.Stretch)
            {
                double lift=Beat(a,.16,.91,1.5,2.28), dip=Beat(a,0,.24,.26,.68);
                hip.Y+=dip*5-lift;
                back.X+=lift*(-6+4*Sin(a*3.8));
                neck.X-=lift*5;
                lh=Mix(lh,new V(-24,-20),lift);
                rh=Mix(rh,new V(24,-20),Beat(a,.3,1,1.67,2.37));
                gesture=lift;
            }
            else if(act==Act.Wave || act==Act.Reach || act==Act.HighFive)
            {
                bool wave=act==Act.Wave, clap=act==Act.HighFive;
                double lift=wave?Beat(a,0,.32,1.33,1.8):Beat(a,.04,.40,.57,1.04);
                double wind=Beat(a,0,.13,.16,.35);
                hip.X+=lift*2-wind*2;
                hip.Y+=wind*3+2*Beat(a,.41,.50,.53,.73);
                back.X+=lift*(wave?-2:4)-wind*4;
                neck.X+=lift*(wave?0:2);
                if(clap) neck.X+=(-1-neck.X)*lift;
                lh.X-=lift*5;
                V goal=wave ? new V(22+5*Sin(14*a),-15+3*Sin(14*a+.6))
                            : new V(26,p.GazeY*17-3);
                if(clap) goal=new V(p.HandX,p.HandY)-hip-back;
                else goal=goal*Math.Min(1,30/goal.Length);
                rh=Mix(rh,goal,lift)+new V(6*Sin(lift*Math.PI),-wind*5);
                gesture=lift;
            }
            else if(act==Act.Snack)
            {
                double bite=Beat(a,.37,.73,.89,1.15)+Beat(a,1.18,1.5,1.85,2.17);
                double hold=Beat(a,0,.32,1.91,2.5);
                back.X+=3*bite;
                neck.X+=4*bite;
                neck.Y+=2.8*bite+1.3*Sin(a*16)*hold;
                rh=Mix(rh,new V(22-5*bite,14-13*bite),hold);
                lh=Mix(lh,new V(7,17),hold);
                relaxed=1-hold;
            }
            else if(act==Act.Yawn)
            {
                // Arm rises to the mouth while the chest lifts for a deep breath.
                double lift=Beat(a,.06,.62,1.52,2.28), shake=Sin(a*26);
                hip.Y+=1.4*lift;
                back.X-=3*lift; back.Y-=1.3*lift;
                neck.X+=(2.6+.5*shake)*lift;
                neck.Y-=2*lift;
                rh=Mix(rh,new V(4+.7*shake,-3),lift);
                lh=Mix(lh,new V(-18,15),lift);
                relaxed=1-lift*.6;
                gesture=lift;
            }
            else if(act==Act.LookUp)
            {
                // Shade the eyes with one hand, tilt the head back and take in the window overhead.
                double lift=Beat(a,.06,.42,2.25,2.72), sway=Sin(a*1.9), tilt=Sin(a*2.4);
                if(p.Member==2)
                {
                    hip.X+=1.6*lift;
                    back.X-=3.4*lift; back.Y-=1.6*lift;
                    neck.X+=(-4.2-1.2*sway)*lift;
                    neck.Y-=5.2*lift;
                    lh=Mix(lh,new V(-13,20),lift);
                    rh=Mix(rh,new V(12.5+.9*tilt,-21.5+.7*tilt),lift);
                }
                else
                {
                    // Solid heads have no ring to borrow height from: keep the neck compact and
                    // put the shading hand on the brow, relative to the head it belongs to.
                    hip.X+=1.2*lift;
                    back.X-=2.2*lift; back.Y-=1.5*lift;
                    neck.X+=(-2.2-1.0*sway)*lift;
                    neck.Y-=4.6*lift;
                    lh=Mix(lh,new V(-13,20),lift);
                    rh=Mix(rh,neck+new V(8.4+.5*tilt,-9.0+.4*tilt),lift);
                }
                relaxed=1-lift;
                gesture=lift;
            }
            else if(act==Act.Dance)
            {
                double groove=Beat(a,.05,.32,3.15,3.6);
                double sway=Sin(2*Math.PI*a/1.2), pulse=Math.Abs(Sin(Math.PI*a/.6));
                double rightSide=Math.Max(0,sway), leftSide=Math.Max(0,-sway);
                hip.X+=3.4*sway*groove;
                hip.Y-=1.5*pulse*groove;
                back.X-=2.2*sway*groove;
                back.Y+=.6*pulse*groove;
                neck.X+=1.8*sway*groove;
                neck.Y+=.6*pulse*groove;
                lf.X-=3*groove; rf.X+=3*groove;
                lf.Y-=2.8*rightSide*groove;
                rf.Y-=2.8*leftSide*groove;
                lh=Mix(lh,new V(-19,15-37*leftSide+2*Sin(Math.PI*a/.6)),groove);
                rh=Mix(rh,new V(19,15-37*rightSide+2*Sin(Math.PI*a/.6+Math.PI)),groove);
                relaxed=1-groove;
                gesture=.4*groove;
            }
            else if(act==Act.Clap)
            {
                double raise=Beat(a,.04,.3,1.8,2.08);
                double hit=Beat(a,.26,.4,.53,.68)+Beat(a,.86,1.0,1.13,1.28);
                double open=8*(1-Pet.Limit(hit,0,1));
                lh=Mix(lh,new V(-2-open,6),raise);
                rh=Mix(rh,new V(2+open,6),raise);
                hip.Y-=1.1*hit;
                neck.Y+=.9*hit;
                relaxed=1-raise;
                gesture=.4*raise;
            }
            else if(act==Act.Bow)
            {
                double bow=Beat(a,.08,.55,1.35,1.95);
                hip.X-=4*bow;
                hip.Y+=1.2*bow;
                back.X+=14*bow;
                back.Y+=2.5*bow;
                neck.X+=7*bow;
                neck.Y+=6*bow;
                lf.X+=5*bow;
                rf.X-=5*bow;
                lh=Mix(lh,new V(-16,20),bow);
                rh=Mix(rh,new V(2,4),bow);
                relaxed=1-bow*.5;
                gesture=.5*bow;
            }
            else if(act==Act.Salute)
            {
                double lift=Beat(a,.05,.3,1.55,1.9);
                hip.Y-=1.2*lift;
                back.X+=1*lift;
                neck.X+=(-1-neck.X)*.5*lift;
                rh=Mix(rh,new V(13,-13),lift);
                relaxed=1-.6*lift;
                gesture=.7*lift;
            }
            else if(act==Act.Scratch)
            {
                double s=Beat(a,.1,.5,2.2,2.65);
                neck.X+=3*s;
                neck.Y+=1.5*s;
                back.X-=2*s;
                rh=Mix(rh,new V(-1+1.6*Sin(a*18),-22+.6*Sin(a*23.4)),s);
                lh=Mix(lh,new V(-19,10),s);
                relaxed=1-.5*s;
                gesture=.5*s;
            }
            else if(act==Act.Cheer)
            {
                double rise=Beat(a,.05,.35,2.0,2.35);
                double bounce=Math.Abs(Sin(Math.PI*a/.5))*rise;
                hip.Y-=1.6*bounce-.8*rise;
                back.X+=1.2*Sin(a*6)*rise;
                neck.Y-=1.5*rise;
                lh=Mix(lh,new V(-19+2.5*Sin(a*11),-23+2*Sin(a*11+.7)),rise);
                rh=Mix(rh,new V(19+2.5*Sin(a*11+.9),-23+2*Sin(a*11+1.6)),rise);
                relaxed=1-rise;
                gesture=rise;
            }
            else if(act==Act.Point)
            {
                double mark=Beat(a,.05,.35,1.75,2.1);
                hip.X+=3*mark;
                back.X+=5*mark;
                neck.X+=2*mark;
                rh=Mix(rh,new V(29,-4),mark);
                lh=Mix(lh,new V(-18,12),mark);
                relaxed=1-mark;
                gesture=mark;
            }
            else if(act==Act.ShadowBox)
            {
                double guard=Beat(a,.05,.3,2.4,2.72);
                double beat=2*Math.PI*a/.58;
                double jabR=Math.Max(0,Sin(beat)), jabL=Math.Max(0,Math.Abs(Sin(beat+Math.PI)));
                hip.Y+=2*guard+1.1*Sin(beat*2)*guard;
                lf.X-=2*guard;
                rf.X+=4*guard;
                back.X+=(3.2*jabR-1.6*jabL)*guard;
                neck.X+=(-1.5*jabR-.6*jabL)*guard;
                lh=Mix(lh,new V(-6,-4),guard);
                rh=Mix(rh,new V(7,-4),guard);
                lh=Mix(lh,new V(27,-2),jabL*guard);
                rh=Mix(rh,new V(27,-2),jabR*guard);
                relaxed=1-guard;
            }
            else if(act==Act.Kick)
            {
                double wind=Beat(a,0,.2,.26,.5), kick=Beat(a,.22,.5,1.2,1.75);
                hip.X-=2*wind+6*kick;
                hip.Y+=1.2*kick;
                back.X-=3*wind+12*kick;
                neck.X-=2*kick;
                rf=Mix(rf,new V(6,-10),wind);
                rf=Mix(rf,new V(34,-40),kick);
                lh=Mix(lh,new V(22,-2),kick);
                rh=Mix(rh,new V(-24,6),kick);
                relaxed=1-kick*.6;
                gesture=kick*.6;
            }
            else if(act==Act.March)
            {
                double guard=Beat(a,.05,.3,2.95,3.3);
                double cycle=2*Math.PI*a/.6;
                double upR=Math.Max(0,Sin(cycle)), upL=Math.Max(0,-Sin(cycle));
                hip.Y-=1.2*Math.Abs(Sin(cycle))*guard;
                lf=Mix(lf,new V(-3,-24),upL*guard);
                rf=Mix(rf,new V(3,-24),upR*guard);
                lh=Mix(lh,new V(-16+31*upR,16-10*upR),guard);
                rh=Mix(rh,new V(-16+31*upL,16-10*upL),guard);
                back.X-=1.5*guard;
                neck.X+=.6*guard;
                relaxed=1-guard;
                gesture=guard*.4;
            }
            else if(act==Act.Cartwheel)
            {
                double open=Beat(u,0,.16,.82,1);
                hip=new V(0,-46);
                back=new V(0,-29);
                neck=new V(0,-11);
                lh=Mix(lh,new V(-21,-21),open);
                rh=Mix(rh,new V(21,-21),open);
                lf=Mix(lf,new V(-15,-3),open);
                rf=Mix(rf,new V(15,-3),open);
                relaxed=1-open;
                gesture=.6*open;
            }
            else if(act==Act.Held)
            {
                double swing=Pet.Limit(p.Swing*p.Facing,-1,1);
                hip=new V(swing*15,-46);
                back=new V(-hip.X,-27+Math.Abs(swing)*4);
                lf=hip+new V(16*swing-10,39+4*Sin(7*t));
                rf=hip+new V(16*swing+10,39-4*Sin(7*t));
                lh=new V(-18+swing*8,17+7*Sin(9*t));
                rh=new V(18+swing*8,17-7*Sin(9*t));
            }
            else if(act==Act.Windup || act==Act.Land || p.Air)
            {
                double crouch=0, launch=0, spread=0, tuck=0, reach=0;
                if(act==Act.Windup)
                {
                    crouch=Beat(u,0,.56,.64,1);
                    launch=Ease((u-.61)/.39);
                }
                else if(act==Act.Land)
                {
                    crouch=p.Impact*(Beat(u,0,.21,.24,.88)-.085*Beat(u,.6,.8,.83,1));
                    reach=1-Ease(u/.55);
                }
                else
                {
                    double remaining=p.VY>0 ? p.GroundDistance/(p.VY/p.Scale) : 5;
                    reach=1-Ease(remaining/.125);
                    double travel=act==Act.Fall?Ease(a/.1):Ease(u/.22);
                    spread=travel*(1-reach);
                    launch=act==Act.Fall ? 0 : 1-travel;
                    if(act==Act.Flip) tuck=Beat(u,.08,.34,.57,.86);
                }
                hip=new V(-6*crouch,-46+18*crouch+4*tuck);
                back=new V(1+16*crouch+9*tuck+4*spread,-28+8*crouch+7*tuck);
                neck.X+=5*crouch+5*tuck;
                neck.Y+=3*tuck;
                lf.X-=4*reach; rf.X+=3*reach;
                // The trailing foot lands a few frames after the leading foot.
                lf.Y-=6*reach*(act==Act.Land ? 1-Ease(a/.085) : 1);
                lf=Mix(lf,hip+new V(-24,19),spread);
                rf=Mix(rf,hip+new V(15,24),spread);
                lf=Mix(lf,hip+new V(-9,12),tuck);
                rf=Mix(rf,hip+new V(9,11),tuck);
                lh=Mix(lh,new V(-27,6),Math.Min(1,crouch+reach*.5));
                rh=Mix(rh,act==Act.Land ? new V(26,11) : new V(-14,24),crouch);
                lh=Mix(lh,new V(-22,-17),launch);
                rh=Mix(rh,new V(21,-18),launch);
                lh=Mix(lh,new V(-25,4+7*Sin(a*7)),spread);
                rh=Mix(rh,new V(22,-13+18*Ease(u)),spread);
                lh=Mix(lh,new V(-14,20),tuck);
                rh=Mix(rh,new V(14,21),tuck);
                gesture=launch+spread*(1-tuck);
            }

            if(sit>0)
            {
                hip=Mix(hip,new V(-7,-5.7),sit);
                back=Mix(back,new V(sleep?10:-6,-24+breath),sit);
                neck.X+=sit*(sleep?7:1);
                neck.Y+=sit*(sleep?4:0);
                lf=Mix(lf,new V(36,-2.75),sit);
                rf=Mix(rf,new V(17,-2.75),sit);
                lh=Mix(lh,sleep?new V(9,7):new V(-12,26),sit);
                rh=Mix(rh,sleep?new V(14,9):new V(23,9),sit);
                relaxed=1-sit;
            }

            if(act==Act.Perch)
            {
                double hang=Beat(a,.04,.58,5.46,5.96);
                hip=Mix(hip,new V(-3,-3.2),hang);
                back=Mix(back,new V(-5,-25+breath),hang);
                double sway=Sin(t*4.8);
                lf=Mix(lf,new V(4-10*sway,32+3*sway),hang);
                rf=Mix(rf,new V(20+11*sway,34-4*sway),hang);
                lh=Mix(lh,new V(-12,25),hang);
                rh=Mix(rh,new V(20,22),hang);
            }
            if(p.OnShelf)
            {
                double balance=p.Balance*p.Facing;
                back.X+=balance*8;
                neck.X+=balance*4;
                lh=Mix(lh,new V(-27,5-9*balance),Math.Abs(balance));
                rh=Mix(rh,new V(27,5+9*balance),Math.Abs(balance));
            }
            V chest=hip+back;
            V elbow1=Joint(new V(),lh,15,-1);
            V elbow2=Joint(new V(),rh,15,-1);
            elbow1=Mix(elbow1,lh*.5+new V(-3,-1),relaxed);
            elbow2=Mix(elbow2,rh*.5+new V(3,-1),relaxed);
            elbow2=Mix(elbow2,rh*.5+new V(4,6),gesture);
            Pose result=new Pose {
                Head=chest+neck,Chest=chest,Hip=hip,
                LeftArm=chest+elbow1,RightArm=chest+elbow2,LeftHand=chest+lh,RightHand=chest+rh,
                LeftFoot=lf,RightFoot=rf,LeftKnee=Joint(hip,lf,23,1),RightKnee=Joint(hip,rf,23,1)
            };
            if(p.ReachingWall) result=BlendPose(result,WallPose(p,true),Ease((u-.56)/.44));
            if(act==Act.Roll) result=ForwardRoll(p);
            if(act==Act.Spar || act==Act.Combo) result=SparPose(p);
            LifePose(p,ref result);
            if(act==Act.Handstand)
            {
                // Plant both hands and swing the legs up, balancing on the arms.
                double invert=Beat(a,.1,.5,2.2,2.7), wobble=Sin(a*3.2);
                Pose stand=new Pose();
                stand.Head=new V(.6*wobble,-17);
                stand.Chest=new V(.4*wobble,-31);
                stand.Hip=new V(1.4*wobble,-59);
                stand.LeftHand=new V(-9,-3);
                stand.RightHand=new V(9,-3);
                stand.LeftFoot=new V(-10+3*wobble,-102);
                stand.RightFoot=new V(12+3*wobble,-98);
                stand.LeftArm=Joint(stand.Chest,stand.LeftHand,15,-1);
                stand.RightArm=Joint(stand.Chest,stand.RightHand,15,1);
                stand.LeftKnee=Joint(stand.Hip,stand.LeftFoot,23,1);
                stand.RightKnee=Joint(stand.Hip,stand.RightFoot,23,1);
                result=BlendPose(result,stand,invert);
            }
            if(act==Act.Think && p.Member==2)
            {
                // Traced from the reference screenshot: one elbow drops to the belly,
                // its forearm crosses level to the other elbow, and that arm folds up
                // to rest the hand at the chin. The junction of hand and elbow is the
                // dark fold in the middle of the arm triangle.
                double ponder=Beat(a,.08,.5,2.05,2.55);
                Pose folded=new Pose();
                folded.Hip=new V(1.4,-46.6);
                folded.Chest=new V(3.1,-71.6);
                folded.Head=new V(6.5,-91.8);
                folded.LeftArm=new V(1.7,-59.3);
                folded.LeftHand=new V(14.0,-59.6);
                folded.RightArm=new V(16.7,-61.0);
                folded.RightHand=folded.Head+new V(.644,.765)*16.07;
                folded.LeftFoot=new V(-12.2,-4.2);
                folded.RightFoot=new V(14.6,-2.8);
                folded.LeftKnee=new V(-6.0,-20.2);
                folded.RightKnee=new V(10.2,-28.65);
                result=BlendPose(result,folded,ponder);
            }
            if(act==Act.Think && p.Member!=2)
            {
                // Same folded-arm structure as the screenshot, compressed to fit under a solid
                // head: head stays close to the shoulders, the belly forearm meets the other
                // elbow and the hand comes to rest on the chin instead of hiding behind the head.
                double ponder=Beat(a,.08,.5,2.05,2.55);
                Pose folded=new Pose();
                folded.Hip=new V(1.4,-46.6);
                folded.Chest=new V(2.8,-71.4);
                folded.Head=new V(6.4,-83.0);
                folded.LeftArm=folded.Chest+new V(-1.2,11.6);
                folded.LeftHand=folded.Chest+new V(10.4,11.8);
                folded.RightArm=folded.Chest+new V(12.6,10.2);
                folded.RightHand=folded.Head+new V(.644,.765)*11.0;
                folded.LeftFoot=new V(-12.2,-4.2);
                folded.RightFoot=new V(14.6,-2.8);
                folded.LeftKnee=new V(-6.0,-20.2);
                folded.RightKnee=new V(10.2,-28.65);
                result=BlendPose(result,folded,ponder);
            }
            if(act==Act.Lounge) result=BlendPose(result,LoungePose(p,t),Ease(a/.51));
            if(act==Act.PressButton)
            {
                double crouch=Beat(a,0,.15,.2,.36);
                double lift=Ease((a-.2)/.22), reach=Ease((u-.62)/.32);
                V pelvis=new V(-4*crouch,-46+13*crouch);
                V shoulder=pelvis+new V(3+9*crouch+6*lift,-27+5*crouch);
                V hand=Mix(shoulder+new V(18,-18),new V(Pet.TapReach,-Pet.TapHeight),reach);
                V trailing=shoulder+new V(-18-7*lift,19-6*lift);
                V left=new V(-12-9*lift,-3-9*lift),right=new V(11+3*lift,-3-21*lift);
                result=new Pose {
                    Hip=pelvis,Chest=shoulder,Head=shoulder+new V(3+3*crouch,m==2?-14:-11),
                    LeftHand=trailing,RightHand=hand,LeftArm=Joint(shoulder,trailing,15,-1),
                    RightArm=Joint(shoulder,hand,15,-1),LeftFoot=left,RightFoot=right,
                    LeftKnee=Joint(pelvis,left,23,1),RightKnee=Joint(pelvis,right,23,1)
                };
            }
            if(p.Duck>.001)
            {
                Pose duck=DuckPose(p);
                if(act==Act.Walk)
                {
                    // Keep the walking feet so a ducked walk does not turn into a slide.
                    duck.LeftFoot=result.LeftFoot;
                    duck.RightFoot=result.RightFoot;
                    duck.LeftKnee=Joint(duck.Hip,duck.LeftFoot,23,1);
                    duck.RightKnee=Joint(duck.Hip,duck.RightFoot,23,1);
                }
                result=BlendPose(result,duck,p.Duck);
            }
            if(act==Act.Idle && p.RestFacing==p.Facing && p.Time<p.StopUntil)
            {
                double settle=Ease((p.Time-p.StopAt)/.245);
                Pose last=p.StopPose;
                if(last.LeftFoot.X>last.RightFoot.X)
                {
                    V tmp=last.LeftFoot; last.LeftFoot=last.RightFoot; last.RightFoot=tmp;
                }
                result=BlendPose(last,result,settle);
                double tuck=Sin(settle*Math.PI);
                result.Hip.Y+=2*tuck;
                result.Chest.Y+=3*tuck;
                result.Head.Y+=3.6*tuck;
                // Finish the loose foot first. The supporting leg only adjusts
                // after weight is back over the other foot.
                bool plantLeft=last.LeftFoot.Y>=last.RightFoot.Y;
                double first=Ease(settle/.64),second=Ease((settle-.58)/.42);
                double l=plantLeft?second:first,r=plantLeft?first:second;
                result.LeftFoot=Mix(last.LeftFoot,new V(-11,-2.75),l);
                result.RightFoot=Mix(last.RightFoot,new V(11,-2.75),r);
                result.LeftFoot.Y-=(plantLeft?2:5)*Sin(l*Math.PI);
                result.RightFoot.Y-=(plantLeft?5:2)*Sin(r*Math.PI);
                result.LeftKnee=Joint(result.Hip,result.LeftFoot,23,1);
                result.RightKnee=Joint(result.Hip,result.RightFoot,23,1);
                return result;
            }
            if(act==Act.Lineup) result=BlendPose(Lineup(m,t),result,Ease((a-1.6-m*.17)/.65));
            if(p.BlendTime>0 && p.Time-p.BlendStart<p.BlendTime)
                result=BlendPose(p.Previous,result,Ease((p.Time-p.BlendStart)/p.BlendTime));
            if(p.StairPosition.HasValue) StairPose(ref result,p.StairPosition.Value,p.Facing);
            return result;
        }
    }
}
