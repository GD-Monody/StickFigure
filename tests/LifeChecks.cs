using System;
using System.Drawing;
using System.Drawing.Imaging;

namespace LittleCoal
{
    static class LifeChecks
    {
        static void Check(bool pass,string name)
        {
            if(!pass) {Console.Error.WriteLine("FAIL "+name); throw new Exception(name);}
            Console.WriteLine("OK  life: "+name);
        }
        public static void Preview()
        {
            var episodes=new Episodes();
            using(var art=new Bitmap(820,562))
            using(var g=Graphics.FromImage(art))
            using(var sheet=new Bitmap(1230,562))
            using(var mini=Graphics.FromImage(sheet))
            {
                double[] moments={2.1,3.14,7.82,4.1,4.5,2};
                for(int i=0;i<6;i++)
                {
                    HouseWindow.Render(g,episodes,i,moments[i],-1);
                    if(i==0) art.Save("home.png",ImageFormat.Png);
                    if(i==4) art.Save("tests/_minecart.png",ImageFormat.Png);
                    mini.DrawImage(art,new Rectangle(i%3*410,i/3*281,410,281));
                }
                sheet.Save("tests/_episodes.png",ImageFormat.Png);
            }
        }
        public static void Run()
        {
            var area=new Rectangle(0,0,1400,780);
            Check(MinecraftArt.Minecart!=null && MinecraftArt.Minecart.Size==new Size(64,32) &&
                MinecraftArt.Rail!=null,"local minecart entity atlas and rail loaded");
            using(var cart=new Bitmap(100,50))
            using(var gfx=Graphics.FromImage(cart))
            {
                Episodes.Minecart(gfx,50,50);
                bool matches=true;
                for(int j=0;j<8;j++) for(int i=0;i<16;i++)
                    matches&=cart.GetPixel(12+5*i,2+5*j).ToArgb()==MinecraftArt.Minecart.GetPixel(20+i,2+j).ToArgb();
                Check(matches && cart.GetPixel(52,37).ToArgb()!=MinecraftArt.Minecart.GetPixel(10,9).ToArgb(),
                    "exterior iron panel matches all 128 outer texels and differs from the dark interior");
                for(int j=0;j<2;j++) for(int i=0;i<20;i++)
                    matches&=cart.GetPixel(5*i+2,42+5*j).ToArgb()==MinecraftArt.Minecart.GetPixel(i+2,j+10).ToArgb();
                Check(matches,"undercarriage sampled independently from wall");
            }
            var room=new Studio(area,1,8){Auto=false,Sofa=false};
            var p=new Pet(area,1,12,2){Room=room,Explore=false};
            Point far=new Point(-500,-500);
            p.RideMouse(); p.Step(.01,new Point(528,284));
            Check(p.Action==Act.Ride && p.X==509 && p.Y==384,"ride anchored to cursor");
            p.Step(.01,far);
            Check(p.Action==Act.Fall,"ride releases at monitor boundary");
            p.Home(); p.Pastime();
            Check(p.Action==Act.Hobby && p.LifeBusy,"personal hobby");
            p.Grab(); Check(!p.LifeBusy && p.Action==Act.Held,"drag interrupts hobby");
            p.X=432; p.Y=130;
            var host=new WindowFrame(new IntPtr(14),new Rectangle(285,243,330,380),true);
            p.SetLedges(WindowMap.Visible(new[]{host},area,1));
            p.Release(0,0);
            for(int i=0;i<90;i++) p.Step(.01,far);
            p.Hang();
            p.Step(.01,far);
            Check(p.Action==Act.Hang && p.Y+p.HangOffset+Drawing.Sample(p).RightHand.Y==243,"hands attached to window edge");
            host.Bounds.Offset(30,12);
            p.SetLedges(WindowMap.Visible(new[]{host},area,1));
            Check(p.X==462 && p.Y+p.HangOffset+Drawing.Sample(p).LeftHand.Y==255,"swing tracks a moving window");
            p.SetLedges(new Ledge[0]);
            Check(p.Action==Act.Fall && p.Y==359,"release from body location when window disappears");
            p.Home(); p.Command(Act.Idle);
            p.X=500;
            var frame=new WindowFrame(new IntPtr(8),new Rectangle(270,475,220,300),true);
            p.SetLedges(new Ledge[0],new[]{frame});
            frame.Bounds.Offset(42,0);
            p.SetLedges(new Ledge[0],new[]{frame});
            Check(p.Action==Act.BalancePose && p.X>532,"moving edge pushes idle actor");
            var plot=room.Plots[0];
            plot.Start=447; plot.Size=32;
            plot.Built.Add(new Piece(2,0,Plot.Front,Block.Door));
            plot.Built.Add(new Piece(2,1,Plot.Front,Block.DoorTop));
            p.VisitDoor();
            for(int i=0;i<150;i++) p.Step(.01,far);
            Check(p.Action==Act.Visit && p.DoorOpen>.9 && plot.Guest==p,"open a completed door");
            for(int i=0;i<400;i++) p.Step(.01,far);
            Check(!p.LifeBusy && plot.Guest==null,"exit and release the plot");
            plot.Design(room.Rng,Plot.MillStyle);
            Check(!plot.Turning,"unfinished mill stopped");
            while(plot.Plan.Count>0) plot.Commit();
            Check(plot.Turning,"finished mill turns");
            Check(HouseWindow.Slot(3)==4 && HouseWindow.Slot(9)==1 && HouseWindow.Slot(12)==2 &&
                HouseWindow.Slot(15)==0 && HouseWindow.Slot(20)==3,"local daily schedule");
            using(var art=new Bitmap(410,281))
            using(var g=Graphics.FromImage(art))
            {
                var episodes=new Episodes();
                g.ScaleTransform(.5f,.5f);
                for(int id=0;id<6;id++)
                {
                    for(double t=0;t<=Episodes.Length(id);t+=.17)
                        HouseWindow.Render(g,episodes,id,t,-1);
                    Check(art.GetPixel(2,5).ToArgb()==Color.Black.ToArgb(),"render full house scene "+id);
                }
            }
        }
    }
}
