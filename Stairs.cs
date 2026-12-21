using System;

namespace LittleCoal
{
    // Step 0 is the lower floor, step 12 the upper landing. Use the same
    // geometry for the ink lines, the walking origin and both contact points.
    static class Stairs
    {
        internal const int Run=22, Rise=21, Count=12;
        internal static double X(double q) {return 133+Run*q;}
        internal static double Y(double q) {return 496-Rise*q;}
    }

    static partial class Drawing
    {
        internal static void StairPose(ref Pose pose,double q,int facing)
        {
            int n=(int)Math.Floor(q+.5);
            double phase=q-n+.5;
            bool first=n==0, last=n==Stairs.Count;
            double u=first?2*q:last?2*phase:phase;
            // Read the same footprints backwards on descent. Raise the moving
            // foot before advancing it past either vertical edge.
            double forward=Ease((u-.14)/.78);
            double lift=Ease(u/.8);
            double startX=first?Stairs.X(0)-15:Stairs.X(n-1);
            double endX=last?Stairs.X(n)+15:Stairs.X(n+1);
            double startY=Stairs.Y(first?0:n-1);
            double endY=Stairs.Y(last?n:n+1);
            double x=startX+(endX-startX)*forward;
            double y=startY+(endY-startY)*lift-13*Math.Sin(Math.PI*u);
            // The line cap has a 2.75 unit radius. The sole, not the joint
            // center, touches the tread. Pin after pose blending, in world space.
            V planted=new V((Stairs.X(n)-Stairs.X(q))*facing,Stairs.Y(n)-Stairs.Y(q)-2.75);
            V moving=new V((x-Stairs.X(q))*facing,y-Stairs.Y(q)-2.75);
            pose.LeftFoot=n%2==0?planted:moving;
            pose.RightFoot=n%2==0?moving:planted;
            double h=35+7*Math.Sin(Math.PI*phase);
            h=Math.Min(h,Math.Min(ReachHeight(planted),ReachHeight(moving)));
            V hip=new V(0,-h);
            V shift=hip-pose.Hip;
            pose.Hip=hip;
            pose.Chest+=shift;
            pose.Head+=shift;
            pose.LeftArm+=shift;
            pose.RightArm+=shift;
            pose.LeftHand+=shift;
            pose.RightHand+=shift;
            pose.LeftKnee=Joint(hip,pose.LeftFoot,23,1);
            pose.RightKnee=Joint(hip,pose.RightFoot,23,1);
        }

        static double ReachHeight(V foot)
        {
            return Math.Sqrt(Math.Max(0,45.8*45.8-foot.X*foot.X))-foot.Y;
        }
    }
}
