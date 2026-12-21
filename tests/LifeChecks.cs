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
        public static void AnimalPreview(string encoder)
        {
            var red=new Pet(new Rectangle(0,0,1400,780),1,13,0);
            red.Grab();
            const int w=640,h=480;
            using(var sheet=new Bitmap(1200,600))
            using(var panel=Graphics.FromImage(sheet))
            {
                MotionChecks.Encode(encoder,"tests/_feeding3d.gif",w,h,192,delegate(Graphics g,int i){
                    red.IndoorPose(Act.Hobby,1.0/30,i/30.0,1,0);
                    g.Clear(Color.FromArgb(26,36,55));
                    Drawing.Draw(g,red,96,440,3.5f);
                    if(i%16==0) {
                        int x=i/16%3*400,y=i/48*150;
                        var save=panel.Save();
                        panel.SetClip(new Rectangle(x,y,400,150));
                        panel.FillRectangle(Brushes.WhiteSmoke,x,y,400,150);
                        Drawing.Draw(panel,red,x,y+142,2.5f);
                        panel.Restore(save);
                    }
                });
                sheet.Save("tests/_animal-poses.png",ImageFormat.Png);
            }
        }
        public static void Preview()
        {
            var area=new Rectangle(0,0,1400,780);
            using(var art=new Bitmap(1100,304))
            using(var g=Graphics.FromImage(art))
            {
                g.Clear(Color.White);
                var p=new Pet(area,1,15,2);
                p.Grab();
                for(int j=0;j<2;j++) for(int i=0;i<10;i++)
                {
                    double q=j==0?4+i*.2:6-i*.2;
                    int side=j==0?1:-1;
                    p.IndoorPose(Act.Walk,.2,1+i*.08,side,32*Math.Abs(q-5));
                    p.StairPosition=q;
                    var save=g.Save();
                    g.SetClip(new Rectangle(i*110,j*152,109,151));
                    g.TranslateTransform((float)(i*110+55-Stairs.X(q)),(float)(j*152+114-Stairs.Y(q)));
                    for(int k=1;k<=12;k++) {
                        float x=(float)Stairs.X(k)-11, y=(float)Stairs.Y(k);
                        g.DrawLine(Pens.Black,x,y,x+22,y);
                        g.DrawLine(Pens.Black,x,y,x,y+21);
                    }
                    Drawing.Draw(g,p,(float)Stairs.X(q),(float)Stairs.Y(q),1);
                    g.Restore(save);
                }
                art.Save("tests/_stairs.png",ImageFormat.Png);
            }
            var residents=new Resident[5];
            foreach(int i in new[]{0,2,4})
            {
                var pet=new Pet(area,1,52+i,i);
                pet.Grab();
                residents[i]=new Resident(pet,new Random(i==0?7:i==4?26:12));
                for(int j=0;j<2000;j++) {
                    residents[i].Advance(.01);
                    if(i==2 && residents[i].Y<382 && residents[i].Y>300 ||
                       i!=2 && pet.Action==Act.Hobby && pet.Age>1) break;
                }
            }
            using(var art=new Bitmap(820,506))
            using(var g=Graphics.FromImage(art))
            {
                HouseWindow.Render(g,residents);
                art.Save("home.png",ImageFormat.Png);
            }
            using(var art=new Bitmap(900,405))
            using(var g=Graphics.FromImage(art))
            {
                g.Clear(Color.FromArgb(26,36,55));
                var pet=new Pet(area,1,13,0);
                pet.Grab();
                for(int i=0;i<2;i++) {
                    pet.IndoorPose(Act.Hobby,1,1.15+i*3.2,1,0);
                    Drawing.Draw(g,pet,90+i*450,370,3.5f);
                }
                art.Save("tests/_feeding.png",ImageFormat.Png);
            }
        }
        static void CheckAnimals()
        {
            var mesh=new AnimalRenderer(3);
            using(var atlas=new Bitmap(4,2))
            {
                atlas.SetPixel(1,1,Color.Red);
                atlas.SetPixel(2,1,Color.Lime);
                var skin=new AnimalRenderer.Skin(atlas);
                var near=new Rig3(20,-20,10);
                var far=near.At(.5,0,2);
                mesh.Box(skin,near,0,0,0,1,1,1,0,0);
                mesh.Box(skin,far.Yaw(Math.PI*.5),0,0,0,1,1,1,0,0);
                int front=mesh.Pixel(27,-15), edge=mesh.Pixel(32,-15);
                Check(Color.FromArgb(front).R>180 && Color.FromArgb(edge).G>150,
                    "front face occludes a rotated, differently textured side");
                mesh.Clear();
                mesh.Box(skin,far.Yaw(Math.PI*.5),0,0,0,1,1,1,0,0);
                mesh.Box(skin,near,0,0,0,1,1,1,0,0);
                Check(mesh.Pixel(27,-15)==front && mesh.Pixel(32,-15)==edge,"depth independent of submission order");
            }
            foreach(bool cat in new[]{false,true})
            {
                bool aligned=true,inside=true;
                double low=-999,high=999;
                for(int i=0;i<192;i++)
                {
                    mesh.Clear();
                    var m=Drawing.ModelAnimal(mesh,i/30.0,cat);
                    low=Math.Max(low,m.Y); high=Math.Min(high,m.Y);
                    int x=(int)Math.Round(m.X),y=(int)Math.Round(m.Y);
                    bool found=false;
                    for(int a=x-2;a<=x+2;a++) for(int b=y-2;b<=y+2;b++) found|=mesh.Pixel(a,b)!=0;
                    aligned&=found;
                    int right=AnimalRenderer.Left+AnimalRenderer.Width-1, bottom=AnimalRenderer.Top+AnimalRenderer.Height-1;
                    for(int j=AnimalRenderer.Top;j<=bottom;j++) inside&=mesh.Pixel(AnimalRenderer.Left,j)==0 && mesh.Pixel(right,j)==0;
                    for(int j=AnimalRenderer.Left;j<=right;j++) inside&=mesh.Pixel(j,AnimalRenderer.Top)==0 && mesh.Pixel(j,bottom)==0;
                    if(!inside) {
                        for(int j=AnimalRenderer.Top;j<=bottom;j++) if(mesh.Pixel(right,j)!=0) Console.Error.WriteLine("right boundary at frame "+i+" y "+j);
                        for(int j=AnimalRenderer.Left;j<=right;j++) if(mesh.Pixel(j,AnimalRenderer.Top)!=0 || mesh.Pixel(j,bottom)!=0) Console.Error.WriteLine("vertical boundary at frame "+i+" x "+j);
                        break;
                    }
                }
                string species=cat?"cat":"pig";
                Check(inside,species+" stays inside transparent layer for the full feeding cycle");
                Check(aligned && low-high>3,species+" moving mouth follows the head mesh");
            }
        }
        static void CheckStairs()
        {
            for(int side=-1;side<=1;side+=2)
            {
                bool planted=true, clearance=true, bones=true;
                for(int i=0;i<=1200;i++)
                {
                    double q=side==1?i*.01:12-i*.01;
                    Pose pose=new Pose();
                    Drawing.StairPose(ref pose,q,side);
                    int n=(int)Math.Floor(q+.5);
                    V still=n%2==0?pose.LeftFoot:pose.RightFoot;
                    V free=n%2==0?pose.RightFoot:pose.LeftFoot;
                    planted&=Math.Abs(Stairs.X(q)+side*still.X-Stairs.X(n))<.001 &&
                        Math.Abs(Stairs.Y(q)+still.Y+2.75-Stairs.Y(n))<.001;
                    double x=Stairs.X(q)+side*free.X, y=Stairs.Y(q)+free.Y;
                    int tread=(int)Pet.Limit(Math.Floor((x+2.75-133)/22+.5),0,12);
                    clearance&=y+2.75<=Stairs.Y(tread)+.001;
                    bones&=Math.Abs((pose.LeftKnee-pose.Hip).Length-23)<.01 &&
                        Math.Abs((pose.LeftKnee-pose.LeftFoot).Length-23)<.01 &&
                        Math.Abs((pose.RightKnee-pose.Hip).Length-23)<.01 &&
                        Math.Abs((pose.RightKnee-pose.RightFoot).Length-23)<.01;
                }
                Check(planted,"stance foot locked to tread center "+side);
                Check(clearance,"swing clears all stair edges "+side);
                Check(bones,"stair leg lengths "+side);
            }
        }
        public static void Run()
        {
            CheckStairs();
            CheckAnimals();
            var area=new Rectangle(0,0,1400,780);
            using(var image=new Bitmap(200,160))
            using(var g=Graphics.FromImage(image))
            {
                for(int member=-1;member<5;member++)
                {
                    g.Clear(Color.Transparent);
                    var standing=new Pet(area,1,3,member);
                    standing.Command(Act.Idle);
                    standing.BlendTime=0;
                    Drawing.Draw(g,standing,100,145,1);
                    Check(image.GetPixel(100,143).A==0,"no floor shadow between feet "+member);
                }
            }
            Check(MinecraftArt.Minecart!=null && MinecraftArt.Minecart.Size==new Size(64,32) &&
                MinecraftArt.Rail!=null,"local minecart entity atlas and rail loaded");
            using(var cart=new Bitmap(100,50))
            using(var gfx=Graphics.FromImage(cart))
            {
                Decor.Minecart(gfx,50,50);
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
            Check(MinecraftArt.Pig!=null && MinecraftArt.Cat!=null && MinecraftArt.Carrot!=null &&
                MinecraftArt.Fish!=null && MinecraftArt.Heart!=null,"animal skins, feed and particles from local game");
            Check(MinecraftArt.Note!=null && MinecraftArt.Bubble!=null && MinecraftArt.Lever!=null &&
                MinecraftArt.Potion!=null && MinecraftArt.Brush!=null && MinecraftArt.Dust!=null &&
                MinecraftArt.BrewingStand!=null,"local Minecraft item textures");
            var residents=new Resident[5];
            bool stairs=false,upstairs=false;
            for(int i=0;i<5;i++)
            {
                var actor=new Pet(area,1,11+i,i);
                actor.Grab();
                residents[i]=new Resident(actor,new Random(i+1));
            }
            using(var art=new Bitmap(820,506))
            using(var g=Graphics.FromImage(art))
            {
                HouseWindow.Render(g,new Resident[5]);
                Check(art.GetPixel(10,505).ToArgb()==Color.Black.ToArgb() &&
                    art.GetPixel(252,444).ToArgb()==Color.White.ToArgb(),"empty house uses full window without presets");
                for(int tick=0;tick<2000;tick++)
                {
                    for(int i=0;i<5;i++)
                    {
                        var r=residents[i];
                        if(r==null) continue;
                        if(tick==220 && i==1) r.Exit();
                        if(!r.Advance(.05)) { residents[i]=null;continue; }
                        if(r.Y<496 && r.Y>244) stairs=true;
                        if(r.Y==244) upstairs=true;
                        if(r.Y<244 || r.Y>496 || r.X<30 || r.X>795) throw new Exception("indoor bounds");
                    }
                    if(tick%20==0) HouseWindow.Render(g,residents);
                    if(tick==620) Check(residents[1]==null && Array.Exists(residents,r=>r!=null),"individual early exit");
                }
                Check(stairs && upstairs,"independent stair and floor movement");
                Check(Array.TrueForAll(residents,r=>r==null),"residents find the door and leave independently");
            }
        }
    }
}
