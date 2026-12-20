using System;

namespace LittleCoal
{
    static partial class Drawing
    {
        // Positions measured along the floor, height positive upwards. Root travel
        // and joint sampling share a clock so a planted hand stays in one place.
        // time, root, hip, chest, head, left elbow/palm, right elbow/palm, knees/feet
        static readonly double[,] rollKeys={
            {0,   0,   0,46,  1,74,  3,86,  -9,62,-13,49, 12,62,16,49,  -6,24,-11,3,  8,24,11,3},
            {.14, 0,  -6,28, 11,48, 19,58,  18,35,23,21, 25,40,35,29,  11,15,-11,3, 20,19,11,3},
            {.24, 6,   1,26, 25,31, 36,33,  27,17,31,3,  37,19,45,3,  10,10,-11,3, 23,20,11,3},
            {.32,17,  14,38, 36,23, 45,17,  24,14,31,3,  46,15,45,3,   1,23, -9,3, 28,20,11,3},
            {.40,32,  32,36, 47,13, 37,17,  32,15,31,3,  55,10,45,3,  13,41,  0,23,25,22, 5,13},
            {.47,47,  51,31, 51, 5, 37,17,  36, 6,31,3,  64,10,60,23, 32,46, 12,37,37,29,17,21},
            {.54,61,  69,20, 48, 5, 38,18,  46,19,54,32, 60,13,59,28, 64,44, 42,48,52,36,30,35},
            {.61,75,  81, 6, 57,11, 50,24,  61,26,75,32, 71,17,80,28, 84,29, 68,44,76,29,55,38},
            {.68,87,  86, 4, 68,23, 66,37,  82,31,96,29, 82,19,96,22,104,21, 99,43,96,25,83,43},
            {.75,97,  90,10, 88,37, 97,47, 100,43,114,39,100,31,115,32,109,25,119, 5,99,30,99, 8},
            {.82,105, 99,21,115,42,125,50, 128,39,142,43,129,46,140,55,120,19,119, 3,115,18,99,3},
            {.92,110,111,41,119,67,124,78, 111,54,102,43,131,57,138,44,109,21,119, 3,105,21,99,3},
            {1,110,110,46,111,74,113,86, 101,62,97,49,122,62,126,49,116,24,119,3,104,24,99,3}
        };

        // Shape-preserving tangents keep planted points still and prevent
        // interpolation from driving a knee or the head through the ground.
        static double Tangent(int i,int col)
        {
            if(i==0 || i==rollKeys.GetLength(0)-1) return 0;
            double a=(rollKeys[i,col]-rollKeys[i-1,col])/(rollKeys[i,0]-rollKeys[i-1,0]);
            double b=(rollKeys[i+1,col]-rollKeys[i,col])/(rollKeys[i+1,0]-rollKeys[i,0]);
            return a*b<=0?0:2*a*b/(a+b);
        }
        static double RollValue(double u,int c)
        {
            int i=0;
            while(i<rollKeys.GetLength(0)-2 && u>rollKeys[i+1,0]) i++;
            double h=rollKeys[i+1,0]-rollKeys[i,0],t=Pet.Limit((u-rollKeys[i,0])/h,0,1);
            return rollKeys[i,c]+(rollKeys[i+1,c]-rollKeys[i,c])*Ease(t)
                +h*t*(1-t)*((1-t)*Tangent(i,c)-t*Tangent(i+1,c));
        }
        internal static double RollTravel(double u) { return RollValue(u,1); }
        static Pose ForwardRoll(Pet p)
        {
            double u=p.Progress,x=RollTravel(u);
            Func<int,V> point=c=>new V(RollValue(u,c)-x,-RollValue(u,c+1));
            Pose pose=new Pose {
                Hip=point(2),Chest=point(4),Head=point(6),
                LeftArm=point(8),LeftHand=point(10),RightArm=point(12),RightHand=point(14),
                LeftKnee=point(16),LeftFoot=point(18),RightKnee=point(20),RightFoot=point(22)
            };
            if(p.Member==2) pose.Head.Y=Math.Min(-17.5,pose.Head.Y-2);
            return pose;
        }
    }
}
