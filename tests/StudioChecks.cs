using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.IO.Compression;
namespace LittleCoal
{
    static class StudioChecks
    {
        static void Verify(bool pass,string label)
        {
            if(!pass) { Console.Error.WriteLine("FAIL "+label); throw new Exception(label); }
            Console.WriteLine("OK  "+label);
        }

        static Pet[] Create(Studio room)
        {
            var team=new Pet[5];
            for(int i=0;i<5;i++)
            {
                var p=team[i]=new Pet(room.Area,room.Scale,210+i,i);
                p.Room=room;
                p.Explore=false;
            }
            return team;
        }
        static void Step(Studio room,Pet[] team,int ticks)
        {
            for(int i=0;i<ticks;i++)
            {
                room.Time+=1.0/120;
                foreach(Pet p in team)
                {
                    p.Step(1.0/120,new Point(2000,500));
                    foreach(Pet other in team) if(p!=other) p.Meet(other);
                    if(double.IsNaN(p.X) || p.X<p.Left-.01 || p.X>p.Right+.01) throw new Exception("bad x");
                }
            }
        }
        static void Render(Graphics g,Studio room,Pet[] team)
        {
            g.Clear(Color.FromArgb(6,34,65));
            Decor.Draw(g,room);
            g.FillRectangle(Brushes.Black,0,room.Area.Bottom,room.Area.Width,16);
            foreach(Pet p in team) Drawing.Draw(g,p,(float)p.X,(float)p.Y,(float)p.Scale);
        }
        public static void Run()
        {
            Verify(MinecraftArt.Ready,"local Minecraft Java Edition "+MinecraftArt.Source);
            int samples=0;
            using(var source=File.OpenRead(MinecraftArt.Source))
            using(var jar=new ZipArchive(source,ZipArchiveMode.Read))
                foreach(var pair in MinecraftArt.Paths)
                {
                    using(var png=jar.GetEntry("assets/minecraft/textures/"+pair.Value+".png").Open())
                    using(var original=new Bitmap(png))
                    {
                        Bitmap loaded=MinecraftArt.Get(pair.Key);
                        for(int x=0;x<original.Width;x++)
                            for(int y=0;y<original.Height;y++)
                            {
                                if(original.GetPixel(x,y)!=loaded.GetPixel(x,y)) throw new Exception(pair.Value);
                                samples++;
                            }
                    }
                }
            Verify(samples>0,"source pixels matched: "+samples);
            Studio room=new Studio(new Rectangle(0,0,1650,460),1,50);
            Pet[] team=Create(room);
            Verify(room.Plots.Count>=3 && room.Plots.TrueForAll(s=>s.Plan.Count==0 && s.Built.Count==0),"empty desktop with extra lots");
            Step(room,team,12*120);
            Verify(room.Plots.FindAll(s=>s.Built.Count>0).Count>=2,"two autonomous builders started");
            Verify(team[2].Action==Act.Lounge && team[4].Action==Act.Lounge && team[1].Action==Act.Lounge,"walk to assigned sofa seats");
            for(int sec=0;sec<210 && room.Plots.Exists(s=>s.Completed==0);sec++) Step(room,team,120);
            Verify(room.Plots.TrueForAll(s=>s.Completed>=1),"build completion");
            for(int i=0;i<5;i++) team[i].VisitStudio(true,true);
            Step(room,team,12*120);
            Verify(Array.TrueForAll(team,p=>p.Action==Act.Lounge && Math.Abs(p.X-p.SeatX)<1),"five distinct seats");
            using(var sample=new Bitmap(1050,410))
            using(var g=Graphics.FromImage(sample))
            {
                g.ScaleTransform(3,3);
                g.TranslateTransform(0,-340);
                Render(g,room,team);
                sample.Save("tests/sofa.png",ImageFormat.Png);
            }
            room.MoveSofa(580,145);
            var empty=new Ledge[0];
            for(int i=0;i<80;i++)
            {
                room.StepSofa(1.0/120,empty);
                Step(room,team,1);
                if(!Array.TrueForAll(team,p=>p.Action==Act.Lounge && p.X==p.SeatX && p.Y==room.CouchY))
                    throw new Exception("seat drift during fall");
            }
            Verify(room.CouchY==room.Area.Bottom,"all five riders stay in their seats throughout a fall");
            room.ResetSofa();
            Step(room,team,1);
            Verify(team[3].VisitStudio(false,true),"start another project");
            Step(room,team,160);
            team[3].Grab();
            Verify(team[3].Site==null && room.Plots.TrueForAll(s=>s.Worker==null),"drag cancels active project");
            team[3].Release(0,0);
            room.Clear();
            Verify(room.Plots.TrueForAll(s=>s.Built.Count==0 && s.Plan.Count==0),"clear scene");
            for(int i=0;i<Plot.StyleCount;i++)
            {
                Plot site=room.Plots[0];
                site.Design(room.Rng,i);
                while(site.Plan.Count>0) site.Commit();
                Verify(site.Built.Count>0,"rebuild "+i);
                int layers=0,grounded=0;
                foreach(Piece b in site.Built)
                {
                    layers|=1<<(b.Layer+1);
                    if(b.Row==0) grounded++;
                }
                Verify(layers==7 && grounded>0,"three depth layers "+i);
            }
        }

        public static void Preview(string encoder)
        {
            Studio room=new Studio(new Rectangle(0,0,990,280),1,83);
            Pet[] team=Create(room);
            for(int i=0;i<5;i++)
            {
                team[i].Command(Act.Idle);
                team[i].Stay=true;
                team[i].X=new[]{510,415,126,913,284}[i];
                team[i].BlendTime=0;
                team[i].Facing=i==0?1:-1;
            }
            team[0].VisitStudio(false,true);
            team[1].VisitStudio(true,true);
            team[2].VisitStudio(true,true);
            team[4].VisitStudio(true,true);
            team[3].Stroll(.78);
            Step(room,team,20);
            MotionChecks.Encode(encoder,"studio.gif",990,296,266,delegate(Graphics g,int frame) {
                if(frame==30) team[3].Command(Act.Look);
                if(frame==106) team[3].WalkTo(926,3,1.25);
                if(frame==145) team[3].Command(Act.BalancePose);
                if(frame==225) team[3].Command(Act.Wave);
                Step(room,team,4);
                Render(g,room,team);
            });
            for(int j=0;j<6000 && team[0].Site!=null;j++) Step(room,team,1);
            foreach(int m in new[]{1,2,4}) team[m].VisitStudio(true,true);
            Step(room,team,7*120);
            using(var sample=new Bitmap(990,296))
            using(var g=Graphics.FromImage(sample))
            {
                Render(g,room,team);
                sample.Save("tests/house.png",ImageFormat.Png);
            }
            // Four random tree crowns side by side: shows the irregular Minecraft-style silhouette.
            using(var sheet=new Bitmap(4*420,470))
            using(var sg=Graphics.FromImage(sheet))
            {
                sg.Clear(Color.FromArgb(14,29,64));
                int[] tseeds={11,12,13,14};
                for(int i=0;i<tseeds.Length;i++)
                {
                    var grove=new Studio(new Rectangle(0,0,900,620),1.15,7);
                    grove.Sofa=false;
                    Plot tree=grove.Plots[0];
                    tree.Design(new Random(tseeds[i]),2);
                    while(tree.Plan.Count>0) tree.Commit();
                    using(var bmp=new Bitmap(900,620))
                    using(var g=Graphics.FromImage(bmp))
                    {
                        g.Clear(Color.FromArgb(14,29,64));
                        Decor.Draw(g,grove);
                        int unit=grove.Unit;
                        int x=(int)tree.Start, y=grove.Area.Bottom-9*unit;
                        int cx=Math.Max(0,x-4), cy=Math.Max(0,y-4);
                        int cw=Math.Min(unit*9+8,900-cx), ch=Math.Min(unit*10+8,620-cy);
                        using(var crop=bmp.Clone(new Rectangle(cx,cy,cw,ch),PixelFormat.Format32bppArgb))
                        {
                            sg.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.NearestNeighbor;
                            sg.PixelOffsetMode=System.Drawing.Drawing2D.PixelOffsetMode.Half;
                            float sc=Math.Min(420f/cw,470f/ch);
                            sg.DrawImage(crop,i*420,(470-ch*sc)/2,cw*sc,ch*sc);
                        }
                    }
                }
                sheet.Save("tests/trees.png",ImageFormat.Png);
            }
            var path=new Studio(new Rectangle(0,0,1080,186),1.33,1);
            path.Sofa=false;
            var walkers=Create(path);
            for(int i=0;i<5;i++)
            {
                var p=walkers[i];
                p.Room=null;
                p.Command(Act.Idle); p.BlendTime=0;
                p.X=64+i*190; p.GazeY=0;
                p.WalkTo(p.X+new double[]{178,190,171,129,179}[i],7,new double[]{.8,1.06,1,.77,1.24}[i],i==3);
            }
            MotionChecks.Encode(encoder,"walk.gif",1080,202,151,delegate(Graphics g,int frame){
                for(int i=0;i<5;i++)
                {
                    Pet p=walkers[i];
                    if(frame==102) p.WalkTo(64+i*190,4,.9);
                    for(int n=0;n<4;n++) p.Step(1.0/120,new Point(4096,200));
                }
                Render(g,path,walkers);
            });
        }
    }
}
