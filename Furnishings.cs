using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace LittleCoal
{
    static partial class Drawing
    {
        static void Stripes(Graphics g,GraphicsPath shape,Rectangle bounds,Color top,Color bottom,int lean)
        {
            using(var grad=new LinearGradientBrush(bounds,top,bottom,90))
                g.FillPath(grad,shape);
            var saved=g.Save();
            g.SetClip(shape,CombineMode.Intersect);
            using(var light=new SolidBrush(Color.FromArgb(33,255,247,213)))
            using(var shadow=new Pen(Color.FromArgb(40,77,60,41),.7f))
            {
                for(int i=-20;i<350;i+=14)
                {
                    g.FillPolygon(light,new Point[]{new Point(i,bounds.Top),new Point(i+7,bounds.Top),
                        new Point(i+lean+7,bounds.Bottom),new Point(i+lean,bounds.Bottom)});
                    g.DrawLine(shadow,i,bounds.Top,i+lean,bounds.Bottom);
                }
            }
            g.Restore(saved);
            using(var edge=new Pen(Color.FromArgb(128,78,64,44),.9f)) g.DrawPath(edge,shape);
        }

        public static void Couch(Graphics g)
        {
            var save=g.Save();
            g.SmoothingMode=SmoothingMode.AntiAlias;
            foreach(int x in new[]{9,38,274,304})
            {
                g.FillRectangle(Brushes.SaddleBrown,x,-9,6,9);
                g.FillRectangle(Brushes.Tan,x,-9,3,8);
            }
            using(var path=new GraphicsPath())
            {
                path.AddBezier(1,-45,1,-89,-4,-92,54,-94);
                path.AddBezier(54,-94,102,-97,258,-97,289,-92);
                path.AddBezier(289,-92,315,-89,317,-84,317,-48);
                path.AddLine(317,-48,308,-18);
                path.AddLine(308,-18,10,-18);
                path.CloseFigure();
                Stripes(g,path,new Rectangle(0,-98,320,83),Color.FromArgb(188,178,154),Color.FromArgb(125,114,92),6);
            }
            for(int i=0;i<3;i++)
            {
                int x=24+90*i;
                using(var cushion=new GraphicsPath())
                {
                    cushion.AddBezier(x,-33,x+2,-42,x+8,-45,x+14,-45);
                    cushion.AddLine(x+14,-45,x+80,-45);
                    cushion.AddLine(x+80,-45,x+90,-34);
                    cushion.AddLine(x+90,-34,x+90,-5);
                    cushion.AddLine(x+90,-5,x,-5);
                    cushion.CloseFigure();
                    Stripes(g,cushion,new Rectangle(0,-46,320,45),Color.FromArgb(205,195,170),Color.FromArgb(137,125,101),0);
                    using(var pen=new Pen(Color.FromArgb(92,89,71,42),1.1f))
                        g.DrawLine(pen,x,-33,x+90,-33);
                }
            }
            for(int i=0;i<2;i++)
            {
                var side=g.Save();
                if(i==1){g.TranslateTransform(319,0);g.ScaleTransform(-1,1);}
                using(var arm=new GraphicsPath())
                {
                    arm.AddBezier(5,-4,-1,-53,-2,-65,9,-66);
                    arm.AddBezier(9,-66,31,-68,30,-62,28,-4);
                    arm.CloseFigure();
                    Stripes(g,arm,new Rectangle(0,-68,32,68),Color.FromArgb(200,190,165),Color.FromArgb(149,136,113),4);
                }
                g.Restore(side);
            }
            g.Restore(save);
        }

        static Pose LoungePose(Pet pet,double t)
        {
            int m=pet.Member;
            double sip=Beat(t%5,1,1.6,2.2,2.9);
            V h=new V(0,-35);
            V c=h+new V(m==1?-13:m==2?-9:2,-25+Sin(t*2.4));
            V head=c+new V(m==2?3+4*sip:3,(m==2?-14:-10.6)+1.2*Sin(t*(m==1?7:2)));
            V foot1=new V(4,-3),foot2=new V(20,-3);
            V knee1=new V(2,-26),knee2=new V(19,-27);
            V left=c+new V(-9,22),right=c+new V(17,16);
            if(m==1)
            {
                knee1=new V(25,-51);foot1=new V(40,-33);
                knee2=new V(13,-28);foot2=new V(20,-4);
                left=c+new V(-17,12); right=c+new V(15,16);
            }
            if(m==2)
            {
                right=Mix(c+new V(24,13),c+new V(21,1),sip);
                knee2=new V(12,-41);foot2=new V(27,-29);
                knee1=new V(7,-24);foot1=new V(11,-3);
            }
            if(m==4) {right=new V(14,-35+1.2*Sin(t*17));left=new V(4,-35-1.2*Sin(t*16));}
            if(m==0)
            {
                double cyc=pet.Time%5.2;
                double follow=cyc>3.55 && cyc<4.45 ? Sin(Math.PI*(cyc-3.55)/.9) : 0;
                head=head+new V(-1.1*follow,.9*follow);
                right=c+new V(21.5,16.5); left=c+new V(-25.5,16.5);
            }
            if(m==3) right=Mix(right,c+new V(13,1),sip);
            V leftArm=(c+left)*.5+new V(-6,2), rightArm=(c+right)*.5+new V(2,6);
            if(m==0)
            {
                // Elbows peek out at both sides; the hands grip the cover edges from behind.
                leftArm=c+new V(-27.5,7); rightArm=c+new V(23.5,7);
            }
            return new Pose{Hip=h,Chest=c,Head=head,LeftFoot=foot1,RightFoot=foot2,LeftKnee=knee1,RightKnee=knee2,
                LeftHand=left,RightHand=right,LeftArm=leftArm,RightArm=rightArm};
        }

        static void Accessories(Graphics g,Pet p,Pose pose)
        {
            if(p.Action!=Act.Lounge || p.Age<.35) return;
            V hand=pose.RightHand;
            if(p.Member==2)
            {
                V cup=hand+new V(2,-4);
                Line(g,Color.FromArgb(185,222,241,249),12,cup+new V(0,-4),cup+new V(0,5));
                Line(g,Color.DarkOrange,8,cup,cup+new V(0,5));
                Line(g,Color.White,2.5,cup,cup+new V(0,-13),cup+new V(-6,-16));
                for(int i=0;i<3;i++) Line(g,Color.Crimson,2,cup+new V(0,-3-i*4),cup+new V(0,-4-i*4));
                Oval(g,Color.ForestGreen,cup+new V(5,-9),5,5);
                Oval(g,Color.Tomato,cup+new V(5,-9),3.8,3.8);
            }
            if(p.Member==4)
            {
                Line(g,Color.Gray,2.6,new V(-3,-33),new V(33,-33));
                PointF[] lid={new PointF(5,-34),new PointF(11,-55),new PointF(40,-55),new PointF(34,-34)};
                g.FillPolygon(Brushes.Silver,lid);
                g.DrawPolygon(Pens.Gray,lid);
                Oval(g,Color.White,new V(22,-44),3,3);
                Oval(g,Color.Silver,new V(24,-46),2,2);
            }
            if(p.Member==1)
            {
                using(var band=new Pen(Color.FromArgb(52,54,64),3))
                    g.DrawArc(band,(float)pose.Head.X-12,(float)pose.Head.Y-12,24,24,163,120);
                V e=pose.Head+new V(-10,1);
                Oval(g,Color.DimGray,e,5,7);
                Oval(g,Ink,e,3.6,5);
                double u=(p.Time*.63)%1;
                V n=e+new V(-5-7*u,-9-16*u);
                Color tone=Color.FromArgb((int)(255*Sin(Math.PI*u)),126,227,97);
                Oval(g,tone,n,2.6,1.8);
                Line(g,tone,1.6,n+new V(-2,0),n+new V(-2,-7),n+new V(-6,-5));
            }
            if(p.Member==3)
            {
                if(MinecraftArt.Ready) Decor.Tile(g,Block.NetherWart,(int)hand.X-10,(int)hand.Y-13,17);
                else NetherWart(g,hand+new V(2,-3),(p.Time%4)*.34);
            }
            if(p.Member==0) OpenBook(g,p,pose);
        }

        static double BookTurn(Pet pet)
        {
            double cycle=pet.Time%5.2;
            return cycle>3.55 && cycle<4.45 ? (cycle-3.55)/.9 : -1;
        }

        static void OpenBook(Graphics g,Pet p,Pose pose)
        {
            // She reads facing her; from the desktop we see the outside of the
            // open book, so only the page block and a turning leaf show.
            V center=pose.Chest+new V(-2,15.5);
            double turn=BookTurn(p);
            Color cover=Color.FromArgb(152,98,52), edge=Color.FromArgb(92,56,27);
            Color paper=Color.FromArgb(250,240,214), paperShade=Color.FromArgb(226,205,163);
            var save=g.Save();
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.TranslateTransform((float)center.X,(float)center.Y);

            using(var shape=new GraphicsPath())
            {
                shape.AddBezier(0,-13.2f, -7.5f,-15.2f, -15f,-15.1f, -21.6f,-14.4f);
                shape.AddBezier(-21.6f,-14.4f, -22.8f,-14.2f, -23.2f,-13.8f, -23.2f,-12.8f);
                shape.AddLine(-23.2f,-12.8f, -23.2f,10.2f);
                shape.AddBezier(-23.2f,10.2f, -15f,10.4f, -7.5f,11.4f, 0,12.8f);
                shape.AddBezier(0,12.8f, 7.5f,11.4f, 15f,10.4f, 23.2f,10.2f);
                shape.AddLine(23.2f,10.2f, 23.2f,-12.8f);
                shape.AddBezier(23.2f,-12.8f, 23.2f,-13.8f, 22.8f,-14.2f, 21.6f,-14.4f);
                shape.AddBezier(21.6f,-14.4f, 15f,-15.1f, 7.5f,-15.2f, 0,-13.2f);
                shape.CloseFigure();

                // Page block peeking over the top edge; pages face her, not us.
                using(var pages=new GraphicsPath())
                {
                    pages.AddPath(shape,false);
                    using(var lift=new Matrix()) { lift.Translate(0,-1.7f); pages.Transform(lift); }
                    using(var brush=new SolidBrush(paper)) g.FillPath(brush,pages);
                    using(var pen=new Pen(Color.FromArgb(150,199,172,126),.7f)) g.DrawPath(pen,pages);
                }
                // Ribbon bookmark hanging out from the spine.
                using(var ribbon=new SolidBrush(Color.FromArgb(176,58,61)))
                    g.FillPolygon(ribbon,new PointF[]{new PointF(.8f,8f),new PointF(3.6f,8f),
                        new PointF(3.6f,18.2f),new PointF(2.2f,16.3f),new PointF(.8f,18.2f)});

                // A leaf she is turning rises above the cover.
                if(turn>=0 && turn<=1)
                {
                    double angle=Math.PI*turn;
                    float farX=(float)(20.4*Math.Cos(angle)+4.5*Math.Sin(angle));
                    float height=(float)(10.5*Math.Sin(angle));
                    using(var leaf=new GraphicsPath())
                    {
                        leaf.AddBezier(0f,-12.6f, farX*.35f,-14.2f-height*.4f, farX*.72f,-14.6f-height*.85f, farX,-13.9f-height);
                        leaf.AddLine(farX,-13.9f-height, farX, 8.9f-height*.55f);
                        leaf.AddBezier(farX,8.9f-height*.55f, farX*.72f,8.4f-height*.35f, farX*.35f,9.4f-height*.1f, 0f,11.2f);
                        leaf.CloseFigure();
                        using(var fill=new LinearGradientBrush(new RectangleF(-22,-26,44,38),paper,paperShade,90f))
                            g.FillPath(fill,leaf);
                        using(var pen=new Pen(edge,.9f)) g.DrawPath(pen,leaf);
                    }
                }

                // Outside covers: front and back hinged at the spine.
                using(var fill=new LinearGradientBrush(new RectangleF(-24,-16,48,30),Color.FromArgb(162,107,58),Color.FromArgb(132,84,44),90f))
                    g.FillPath(fill,shape);
                using(var pen=new Pen(edge,1.05f)) { pen.LineJoin=LineJoin.Round; g.DrawPath(pen,shape); }
                using(var hinge=new Pen(Color.FromArgb(86,64,40,22),1f)) g.DrawLine(hinge,0f,-12.2f,0f,11.6f);
                using(var trim=new Pen(Color.FromArgb(104,232,196,144),.8f))
                {
                    trim.LineJoin=LineJoin.Round;
                    g.DrawLine(trim,-19.2f,-8.4f,-2.4f,-9.6f); g.DrawLine(trim,-19.2f,-8.4f,-19.2f,6.6f); g.DrawLine(trim,-19.2f,6.6f,-2.4f,7.6f);
                    g.DrawLine(trim,19.2f,-8.4f,2.4f,-9.6f); g.DrawLine(trim,19.2f,-8.4f,19.2f,6.6f); g.DrawLine(trim,19.2f,6.6f,2.4f,7.6f);
                }
                using(var title=new Pen(Color.FromArgb(96,236,202,150),1.4f))
                {
                    title.StartCap=title.EndCap=LineCap.Round;
                    g.DrawLine(title,-15.8f,-2.6f,-7.2f,-2.8f);
                    g.DrawLine(title,-15.8f,.4f,-10.4f,.3f);
                }
                using(var mark=new SolidBrush(Color.FromArgb(120,234,200,148)))
                    g.FillPolygon(mark,new PointF[]{new PointF(10.6f,-5f),new PointF(11.8f,-1.6f),
                        new PointF(10.6f,1.8f),new PointF(9.4f,-1.6f)});
            }
            g.Restore(save);
        }
    }
}
