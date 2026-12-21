using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace LittleCoal
{
    struct V
    {
        public double X, Y;
        public V(double x, double y) { X = x; Y = y; }
        public static V operator +(V a, V b) { return new V(a.X+b.X, a.Y+b.Y); }
        public static V operator -(V a, V b) { return new V(a.X-b.X, a.Y-b.Y); }
        public static V operator *(V v, double m) { return new V(v.X*m, v.Y*m); }
        public static implicit operator PointF(V v) { return new PointF((float)v.X,(float)v.Y); }
        public double Length { get { return Math.Sqrt(X*X + Y*Y); } }
    }

    static partial class Drawing
    {
        static readonly Color Ink = Color.FromArgb(28,30,39), Far = Color.FromArgb(54,58,70),
            Edge = Color.FromArgb(248,249,246), Yellow = Color.FromArgb(255,192,36),
            Amber = Color.FromArgb(226,124,13), Cream = Color.FromArgb(255,251,223);
        static double Sin(double angle) { return Math.Sin(angle); }
        static double Ease(double f) { f = Pet.Limit(f,0,1); return f*f*(3-2*f); }
        static V Mix(V a, V b, double f) { return a + (b-a)*f; }
        static void Oval(Graphics g, Color c, V p, double rx, double ry)
        {
            using (Brush brush = new SolidBrush(c))
                g.FillEllipse(brush,(float)(p.X-rx),(float)(p.Y-ry),(float)(rx*2),(float)(ry*2));
        }

        static void Line(Graphics g, Color c, double width, params PointF[] path)
        {
            using (Pen pen = new Pen(c,(float)width))
            {
                pen.StartCap = pen.EndCap = LineCap.Round;
                pen.LineJoin = LineJoin.Round;
                g.DrawLines(pen,path);
            }
        }

        // Two equal-length bones. Bend knees and elbows in opposite directions.
        static PointF[] Limb(V start, V end, double bone, int bend)
        {
            V d = end - start;
            double l = Math.Max(.01,d.Length);
            double h = Math.Sqrt(Math.Max(0,bone*bone-l*l*.25));
            V mid = start + d*.5 + new V(d.Y,-d.X)*(h*bend/l);
            return new PointF[] { start,mid,end };
        }

        static void Heart(Graphics g, V p, double size)
        {
            // GDI+ can reject a closed path whose control points round to one pixel.
            if (size<.35) return;
            using (GraphicsPath path = new GraphicsPath())
            {
                path.AddBezier(p,p+new V(-.85,-.84)*size,p+new V(-1.9,.22)*size,p+new V(0,1.35)*size);
                path.AddBezier(p+new V(0,1.35)*size,p+new V(1.9,.22)*size,p+new V(.85,-.84)*size,p);
                using (Pen pen = new Pen(Edge,2.7f)) g.DrawPath(pen,path);
                using (Brush b = new SolidBrush(Color.FromArgb(245,72,88))) g.FillPath(b,path);
            }
        }

        static void NetherWart(Graphics g,V p,double age)
        {
            double r = age < .82 ? 9 : age < 1.5 ? 6.6 : 4;
            if (age < 1.85)
            {
                Oval(g,Ink,p,r+1.4,r+1.4);
                Oval(g,Color.FromArgb(132,22,36),p,r,r);
                foreach (V d in new V[]{new V(.42,-.42),new V(-.48,-.2),new V(-.08,.46),new V(.56,.24),new V(-.5,.42),new V(.1,-.6)})
                    Oval(g,Color.FromArgb(206,48,62),p+d*r,r*.2,r*.2);
            }
            if (age > .8 && age < 2.1)
            {
                double t = (age-.8) % .67;
                for (int i=0;i<4;i++)
                    Oval(g,Color.FromArgb(198,52,64),p+new V((i-1)*13*t,5+80*t*t+i*2),1.4,1.4);
            }
        }

        static void Cookie(Graphics g,V p,double age)
        {
            double r = age < .82 ? 9 : age < 1.5 ? 6.6 : 4;
            if (age < 1.85)
            {
                Oval(g,Ink,p,r+1.4,r+1.4);
                Oval(g,Color.FromArgb(245,166,73),p,r,r);
                foreach (V d in new V[]{new V(.42,-.42),new V(-.48,-.2),new V(-.08,.46),new V(.56,.24),new V(-.5,.42),new V(.1,-.6)})
                    Oval(g,Color.FromArgb(92,52,22),p+d*r,r*.2,r*.2);
            }
            if (age > .8 && age < 2.1)
            {
                double t = (age-.8) % .67;
                for (int i=0;i<4;i++)
                    Oval(g,Color.FromArgb(214,158,92),p+new V((i-1)*13*t,5+80*t*t+i*2),1.4,1.4);
            }
        }

        public static void Draw(Graphics g, Pet pet, float cx, float cy, float scale)
        {
            GraphicsState root = g.Save();
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TranslateTransform(cx,cy);
            g.ScaleTransform(scale*pet.Facing,scale);
            double t = pet.Time, a = pet.Age, phase = pet.Phase;
            Act act = pet.Action;
            bool walking = act == Act.Walk, asleep = act == Act.Sleep;
            double run = walking && pet.Follow ? 1 : 0;
            double sit = Ease(pet.Seated);
            V head, snack=new V();
            if (pet.Member>=0)
            {
                if(act==Act.Flip)
                {
                    // Rotate about the tucked center of mass, opening before touchdown.
                    g.TranslateTransform(0,-51);
                    g.RotateTransform((float)(360*Ease((pet.Progress-.045)/.88)));
                    g.TranslateTransform(0,51);
                }
                else if(act==Act.Cartwheel)
                {
                    double u=pet.Progress;
                    double lift=15*Math.Sin(Math.PI*Ease((u-.08)/.84));
                    g.TranslateTransform(0,(float)-lift-52);
                    g.RotateTransform((float)(360*Ease((u-.06)/.86)));
                    g.TranslateTransform(0,52);
                }
                else if (!pet.Air && act!=Act.Held && act!=Act.Climb && act!=Act.Ride && act!=Act.Hang)
                    Oval(g,Color.FromArgb(43,15,20,35),new V(0,-1.7),25+sit*5,2.8);
                head=DrawMember(g,pet,ref snack);
            }
            else
            {
                double crouch = act == Act.Land ? pet.Impact * 14 * Sin(Math.PI*Pet.Limit(a/.26,0,1)) : 0;
                double pulse = Sin(t*(asleep ? 2 : 3.4));
                double stride = walking ? Math.Cos(phase) : 0;
                double bob = walking ? (2.6+run)*Math.Cos(phase*2) : 0;
                V hip = new V(-sit*6,(walking?-35:-38)*(1-sit)-6*sit+crouch+bob);
                V shoulder = hip + new V(1+run*8+sit*(asleep?8:-5)+crouch*.55,-25+pulse*1.1+sit*4+crouch*.34);
                V foot1 = new V(-10,-3.6), foot2 = new V(11,-3.6);
                V hand1 = shoulder + new V(-11,25), hand2 = shoulder + new V(11,24);
                if (walking)
                {
                    // The planted foot travels backwards at the body's forward speed.
                    double length = 15.5+run*4;
                    double plant = Math.Asin(stride)*2/Math.PI;
                    double lift = 9+run*8;
                    foot1 = new V(-length*(Sin(phase)>0?stride:plant)-run*4,-3.6-lift*Math.Max(0,Sin(phase)));
                    foot2 = new V(length*(Sin(phase)<0?stride:plant)-run*4,-3.6-lift*Math.Max(0,-Sin(phase)));
                    hand1 = shoulder + new V(19*stride,21-9*run);
                    hand2 = shoulder + new V(-19*stride,21-9*run);
                }
                if (sit>0)
                {
                    foot1 = Mix(foot1,hip+new V(35,2),sit);
                    foot2 = Mix(foot2,hip+new V(22,2),sit);
                    hand1 = Mix(hand1,asleep ? hip+new V(13,-11) : hip+new V(-17,2),sit);
                    hand2 = Mix(hand2,hip+new V(17,-10),sit);
                }
                if (act == Act.Wave || act == Act.Reach)
                {
                    double lift = Ease(a*6)*Ease(((act==Act.Wave?1.8:1.05)-a)*5);
                    V goal = act == Act.Wave ? new V(23+6*Sin(a*15),-14+3*Sin(a*15))
                        : new V(26,pet.GazeY*21-5);
                    hand2 = Mix(hand2,shoulder+goal* Math.Min(1,30/goal.Length),lift);
                }
                if (act==Act.Held)
                {
                    double swing = -pet.Sway*pet.Facing*15+Sin(t*5)*2;
                    hip.X += swing;
                    foot1 = hip+new V(-10+swing*.7,32+3*Sin(t*8));
                    foot2 = hip+new V(11+swing*.7,32-3*Sin(t*8));
                    hand1 = shoulder+new V(-22,13+7*Sin(t*10));
                    hand2 = shoulder+new V(22,13-7*Sin(t*10));
                }
                if (pet.Air)
                {
                    double tuck = act == Act.Flip ? Sin(Math.PI*Pet.Limit(a/pet.SpinDuration,0,1)) : 0;
                    foot1 = hip + new V(-22+17*tuck,15-6*tuck);
                    foot2 = hip + new V(19,23-16*tuck);
                    hand1 = shoulder + new V(-25+24*tuck,-11+34*tuck);
                    hand2 = shoulder + new V(25,-15+33*tuck);
                    if (act == Act.Flip)
                    {
                        g.TranslateTransform(0,-44);
                        g.RotateTransform((float)(360*Ease(a/pet.SpinDuration)));
                        g.TranslateTransform(0,44);
                    }
                }
                else if (act != Act.Held)
                {
                    Oval(g,Color.FromArgb(43,15,20,35),new V(0,-1.7),25+sit*5,2.8);
                }

                head = shoulder+new V(1.4+pet.GazeX*pet.Facing*2+sit*(asleep?8:0),-17.3+pet.GazeY*1.4+sit*(asleep?4:0));
                if (act == Act.Snack)
                {
                    double bite = a<1.85 ? .5+.5*Sin(a*9) : 0;
                    snack = shoulder+new V(23-8*bite,9-12*bite);
                    hand2 = Mix(shoulder+new V(12,24),snack+new V(-1,5),Ease((2.3-a)*3));
                    head.Y += bite*2;
                }
                PointF[] leg1 = Limb(hip,foot1,18,1),leg2 = Limb(hip,foot2,18,1);
                PointF[] arm1 = Limb(shoulder,hand1,15,-1),arm2 = Limb(shoulder,hand2,15,-1);
                double wind = Math.Min(1,Math.Abs(pet.VX/pet.Scale)/160);
                V tail = shoulder + new V(-31-wind*10+2*Sin(t*5),7-wind*10+4*Sin(t*6));
                PointF[] scarf = { shoulder, shoulder+new V(-13,-2),tail+new V(9,2*Sin(t*6+1)),tail };
                for (int i=0;i<2;i++)
                {
                    bool border = i==0;
                    double pad = border ? 3.3 : 0;
                    Color front = border?Edge:Ink, back = border?Edge:Far;
                    Line(g,border?Edge:Amber,5+pad,shoulder,tail+new V(6,8));
                    Line(g,border?Edge:Yellow,7+pad,scarf);
                    Line(g,back,7+pad,arm1);
                    Line(g,back,7.6+pad,leg1);
                    Line(g,front,7.6+pad,leg2);
                    Line(g,front,9+pad,hip,shoulder,head);
                    Oval(g,front,head,15.7+pad*.5,15.7+pad*.5);
                    Line(g,front,7+pad,arm2);
                }

                Line(g,Amber,7.2,shoulder+new V(-7,0),shoulder+new V(5,2));
                Line(g,Yellow,5.7,shoulder+new V(-7,-1),shoulder+new V(5,1));
                Oval(g,Yellow,shoulder+new V(-7,0),4.5,4.5);
                bool blink = asleep || (t%4.6>4.43) || act==Act.Land;
                for (int i=0;i<2;i++)
                {
                    V eye = head + new V(-2+i*9+pet.GazeX*pet.Facing*2.5,pet.GazeY*3+1);
                    if (blink) Line(g,Cream,1.9,eye+new V(-2,0),eye+new V(2,0));
                    else if (pet.Heart>.55) Line(g,Cream,2.1,eye+new V(-2,1),eye+new V(0,-1.3),eye+new V(2,1));
                    else Oval(g,Cream,eye,1.8,3.1);
                }
            }
            if (act==Act.Snack)
            {
                if(pet.Room!=null && MinecraftArt.Ready)
                {
                    int size=a<.82?18:a<1.5?13:8;
                    if(a<1.85) Decor.Tile(g,Block.Cookie,(int)snack.X-size/2,(int)snack.Y-size/2,size);
                }
                else Cookie(g,snack,a);
            }
            if (pet.Heart>0 && act!=Act.Flip && act!=Act.Cartwheel && act!=Act.Roll)
                Heart(g,head+new V(13,-46+pet.Heart*16),8*Ease(pet.Heart*3));
            if (asleep && sit>.8)
            {
                for (int i=0;i<2;i++)
                {
                    double u=(t*.55+i*.5)%1;
                    V p=head+new V(19+u*13,-13-u*21);
                    double s=(3+u*3)*Math.Sign(pet.Facing);
                    PointF[] z={p+new V(-s,-Math.Abs(s)),p+new V(s,-Math.Abs(s)),p+new V(-s,Math.Abs(s)),p+new V(s,Math.Abs(s))};
                    Line(g,Edge,4.6,z);
                    Line(g,Ink,2.1,z);
                }
            }
            if (pet.Dust>0 && act==Act.Land)
            {
                double u = pet.Dust/.33;
                for(int i=-1;i<=1;i+=2)
                    Line(g,Yellow,3*u,new V(i*(35-14*u),-10+5*u),new V(i*(36-8*u),-12+5*u));
            }
            g.Restore(root);
        }
    }
}
