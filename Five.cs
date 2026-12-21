using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace LittleCoal
{
    static partial class Drawing
    {
        // Joint coordinates from the supplied 1044 x 531 lineup, relative to each foot anchor.
        // Head, shoulders, pelvis, two elbow/hand pairs, two knee/foot pairs.
        static readonly int[,] poses = {
            {116,130,138,106,181,105,285, 68,226,50,272, 126,237,158,277, 90,365,66,463, 153,364,157,464},
            {305,276,140,290,184,298,284, 270,241,218,253, 328,212,354,258, 267,368,261,462, 338,364,354,460},
            {522,586,201,541,244,509,329, 487,241,435,280, 600,263,643,298, 510,406,452,462, 589,391,574,465},
            {735,786,222,747,249,718,325, 707,260,673,295, 790,266,814,303, 743,402,665,462, 792,377,759,462},
            {917,904,190,912,230,920,320, 867,254,849,294, 963,258,985,292, 857,390,875,464, 977,389,953,465}
        };

        static V Reference(int member,int joint)
        {
            return new V((poses[member,1+joint*2]-poses[member,0])*.26,
                         (poses[member,2+joint*2]-475)*.26);
        }

        // Trace the two edges independently in the 396 x 569 reference. Keeping the
        // same contour in rig space preserves the hand-drawn shape between frames.
        static readonly GraphicsPath orangeHead = MakeOrangeHead(false);
        static readonly GraphicsPath opening = MakeOrangeHead(true);

        internal static GraphicsPath MakeOrangeHead(bool openingOnly)
        {
            var path=new GraphicsPath(FillMode.Alternate);
            path.AddBezier(265,50, 327,47, 378,83, 384,147);
            path.AddBezier(384,147, 387,171, 379,185, 362,205);
            path.AddBezier(362,205, 344,226, 317,246, 285,246);
            path.AddBezier(285,246, 271,246, 265,247, 253,241);
            path.AddBezier(253,241, 212,225, 191,190, 191,148);
            path.AddBezier(191,148, 191,94, 216,55, 265,50);
            path.CloseFigure();
            if (openingOnly) path.Reset();

            path.AddBezier(264,81, 302,77, 351,93, 354,137);
            path.AddBezier(354,137, 356,171, 338,201, 301,213);
            path.AddBezier(301,213, 285,218, 269,217, 256,210);
            path.AddBezier(256,210, 234,197, 222,174, 222,148);
            path.AddBezier(222,148, 222,110, 234,85, 264,81);
            path.CloseFigure();
            // Overlap the band slightly to prevent an antialiasing seam.
            float unit=33.5f/194*(openingOnly?1.10f:1f);
            using (var matrix=new Matrix(unit,0,0,unit,-288*unit,-148*unit))
                path.Transform(matrix);
            return path;
        }

        static void DrawOrangeHead(Graphics g,V center,Color color,float outline)
        {
            GraphicsState state=g.Save();
            g.TranslateTransform((float)center.X,(float)center.Y);
            if (outline>0)
            {
                using (var pen=new Pen(color,outline)) g.DrawPath(pen,orangeHead);
            }
            else
            {
                using (var brush=new SolidBrush(color)) g.FillPath(brush,orangeHead);
            }
            g.Restore(state);
        }

        static V Joint(V a,V b,double bone,int bend)
        {
            V d=b-a;
            double n=Math.Max(.01,d.Length);
            return (a+b)*.5 + new V(d.Y,-d.X)*(bend*Math.Sqrt(Math.Max(0,bone*bone-n*n*.25))/n);
        }

        static void Curve(Graphics g, Pen p,V a,V mid,V end,double rounding)
        {
            // Keep the elbow or knee as a real joint, rounding just the bend.
            V first=Mix(mid,a,rounding),last=Mix(mid,end,rounding);
            using (var path=new GraphicsPath())
            {
                path.AddLine(a,first);
                path.AddBezier(first,Mix(first,mid,.67),Mix(last,mid,.67),last);
                path.AddLine(last,end);
                g.DrawPath(p,path);
            }
        }

        static void FoldedArm(Graphics g,Pen pen,V from,V to,double a1,double b1,double a2,double b2)
        {
            V d=to-from,side=new V(-d.Y,d.X);
            using(GraphicsPath path=new GraphicsPath())
            {
                path.AddBezier(from,from+d*a1+side*b1,from+d*a2+side*b2,to);
                g.DrawPath(pen,path);
            }
        }

        static V DrawMember(Graphics g,Pet p,ref V snack)
        {
            Pose pose=Sample(p);
            int m=p.Member;
            bool orange=m==2;
            Color color=Pet.Colors[m];
            V head=pose.Head,shoulder=pose.Chest,hip=pose.Hip;
            V hand1=pose.LeftHand,hand2=pose.RightHand,elbow1=pose.LeftArm,elbow2=pose.RightArm;
            V foot1=pose.LeftFoot,foot2=pose.RightFoot,knee1=pose.LeftKnee,knee2=pose.RightKnee;
            bool clap=p.Action==Act.HighFive && p.Age>=.39 && p.Age<.50 ||
                p.Action==Act.Clap && (p.Age>=.32 && p.Age<.44 || p.Age>=.92 && p.Age<1.04);
            snack=hand2+new V(2,-5);
            V spine=(shoulder+hip)*.5+new V(-1.5-(shoulder.X-hip.X)*.13,0);
            // End the neck at the ring so the desktop is visible inside it.
            V direction=shoulder-head;
            V neck=orange ? head+direction*(13.9/Math.Max(.01,direction.Length)) : head;
            GraphicsState bodyState=null;
            if (orange)
            {
                DrawOrangeHead(g,head,Color.FromArgb(58,24,25,33),1.35f);
                bodyState=g.Save();
                g.TranslateTransform((float)head.X,(float)head.Y);
                g.SetClip(opening,CombineMode.Exclude);
                g.TranslateTransform(-(float)head.X,-(float)head.Y);
            }
            for(int pass=0;pass<2;pass++)
            {
                Color tone=pass==0 ? Color.FromArgb(58,24,25,33) : color;
                float pad=pass==0 ? 1.35f : 0;
                using(Pen pen=new Pen(tone,5.5f+pad))
                {
                    pen.StartCap=pen.EndCap=LineCap.Round;
                    pen.LineJoin=LineJoin.Round;
                    Curve(g,pen,hip,knee1,foot1,.28);
                    Curve(g,pen,hip,knee2,foot2,.28);
                    Curve(g,pen,hip,spine,shoulder,.9);
                    g.DrawLine(pen,shoulder,neck);
                    if (p.Action==Act.Think)
                    {
                        FoldedArm(g,pen,shoulder,elbow1,.2368,.36,.719,.28);
                        FoldedArm(g,pen,elbow1,hand1,.3351,-.0296,.6898,.112);
                        FoldedArm(g,pen,shoulder,elbow2,.3045,-.1942,.8039,.2614);
                        FoldedArm(g,pen,elbow2,hand2,.2927,.1665,.7026,.1174);
                    }
                    else
                    {
                        Curve(g,pen,shoulder,elbow1,hand1,.76);
                        Curve(g,pen,shoulder,elbow2,hand2,.76);
                    }
                    if (!orange) Oval(g,tone,head,11+pad/2,11+pad/2);
                }
            }
            if (orange)
            {
                g.Restore(bodyState);
                DrawOrangeHead(g,head,color,0);
            }
            if (clap)
            {
                for(int i=-1;i<=1;i++)
                    Line(g,Yellow,2.1,hand2+new V(i*5,-5),hand2+new V(i*9,-11));
            }
            if(p.Action==Act.Spar || p.Action==Act.Combo) SparEffects(g,p,pose);
            Accessories(g,p,pose);
            LifeProps(g,p,pose);
            Decor.Tool(g,p,hand2);
            return head;
        }
    }
}
