using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Collections.Generic;

namespace LittleCoal
{
    static class CreativeChecks
    {
        static readonly Point far=new Point(8000,5000);
        static void Require(bool ok,string label)
        {
            if(!ok) { Console.Error.WriteLine("FAIL "+label); throw new Exception(label); }
            Console.WriteLine("OK  "+label);
        }
        static void Advance(Pet p,int n)
        {
            for(int i=0;i<n;i++)
            {
                if(p.Room!=null) p.Room.Time+=.01;
                p.Step(.01,far);
            }
        }
        static Pet Actor(Rectangle bounds,double x,int member,double scale)
        {
            var p=new Pet(bounds,scale,19,member);
            p.Explore=false; p.Command(Act.Idle); p.BlendTime=0; p.X=x; p.Facing=1;
            return p;
        }
        static void CheckPlans()
        {
            var rng=new Random(55);
            var plot=new Plot();
            for(int seed=0;seed<16;seed++)
                for(int i=0;i<Plot.StyleCount;i++)
                {
                    plot.Design(rng,i);
                    int layer=-1,row=-1,mask=0;
                    var used=new HashSet<int>();
                    while(plot.Plan.Count>0)
                    {
                        var part=plot.Plan.Peek();
                        if(part.Tile==Block.Air)
                        {
                            var last=plot.Built[plot.Built.Count-1];
                            if(last.Layer!=part.Layer || last.Col!=part.Col || last.Row!=part.Row)
                                throw new Exception("dismantle order");
                        }
                        else
                        {
                            if(part.Layer<layer || (part.Layer==layer && part.Row<row))
                                throw new Exception("construction order "+i);
                            if(part.Row<0 || part.Row>(i==Plot.MillStyle?23:9) || part.Col<0 || part.Col>(i==Plot.MillStyle?19:8) ||
                               !used.Add((part.Layer+1)*1000+part.Row*20+part.Col))
                                throw new Exception("duplicate or out of bounds "+i);
                            mask|=1<<(part.Layer+1);
                            layer=part.Layer; row=part.Row;
                        }
                        plot.Commit();
                    }
                    if(mask!=7) throw new Exception("missing layer "+i);
                }
            Require(Plot.StyleCount==14,"14 structures, 16 seeds, back-to-front courses and reverse dismantling");
        }
        static void CheckDoors()
        {
            var rng=new Random(73);
            var plot=new Plot();
            for(int seed=0;seed<16;seed++)
                for(int i=0;i<Plot.StyleCount;i++)
                {
                    plot.Design(rng,i);
                    while(plot.Plan.Count>0) plot.Commit();
                    var door=new HashSet<int>();
                    foreach(var part in plot.Built)
                        if(part.Layer==Plot.Front && (part.Tile==Block.Door || part.Tile==Block.DoorTop))
                            door.Add(part.Col*1000+part.Row);
                    int bottoms=0;
                    foreach(var part in plot.Built)
                    {
                        if(part.Layer!=Plot.Front) continue;
                        if(part.Tile==Block.DoorTop && !door.Contains(part.Col*1000+part.Row-1))
                            throw new Exception("orphan door top "+i);
                        if(part.Tile==Block.Door)
                        {
                            bottoms++;
                            if(!door.Contains(part.Col*1000+part.Row+1))
                                throw new Exception("door without top "+i);
                        }
                    }
                    bool expected=i==0 || i==4 || i==5;
                    if(expected!=(bottoms==1)) throw new Exception("unexpected door count "+i+" "+bottoms);
                }
            Require(true,"doors are exactly two blocks tall and never stack extra door tops");
        }
        static void CheckRoll()
        {
            var rect=new Rectangle(0,0,900,500);
            var p=Actor(rect,140,2,1);
            p.Command(Act.Roll);
            bool shoulder=false;
            double drift=0, worst=0;
            for(int i=0;i<138;i++)
            {
                Advance(p,1);
                var pose=Drawing.Sample(p);
                if(p.Progress>=.245 && p.Progress<=.39)
                    drift=Math.Max(drift,Math.Abs(p.X+pose.LeftHand.X-171));
                if(pose.Chest.Y>-7 && pose.Hip.Y<-25) shoulder=true;
                worst=Math.Max(worst,pose.Head.Y+17);
            }
            Require(Math.Abs(p.X-250)<.1 && drift<.01 && shoulder && worst<.01,"ground roll travels, plants palms, clears head and transfers to shoulders");
            p.X=p.Right-2; p.Facing=1;
            p.Command(Act.Roll); Advance(p,141);
            Require(p.Facing==-1 && p.X<p.Right-100,"turn to roll away from screen edge");
        }
        static void CheckSofaFall()
        {
            var screen=new Rectangle(0,0,1600,980);
            var room=new Studio(screen,1,34);
            var low=new WindowFrame(new IntPtr(1),new Rectangle(300,705,750,120),true);
            var high=new WindowFrame(new IntPtr(2),new Rectangle(400,390,510,150),true);
            var edges=WindowMap.Visible(new[]{low,high},screen,1);
            room.MoveSofa(450,200);
            room.StepSofa(.1,edges);
            Require(room.CouchY>200 && room.CouchY<260,"sofa accelerates from release without snapping");
            room.StepSofa(.8,edges);
            Require(room.CouchY==390,"sofa stops on nearest ledge even across a long frame");
            high.Bounds.Offset(60,-40);
            room.StepSofa(.02,WindowMap.Visible(new[]{low,high},screen,1));
            Require(room.Couch==510 && room.CouchY==350,"sofa follows a moving window");
            var cover=new WindowFrame(new IntPtr(3),new Rectangle(570,160,150,260),true);
            room.StepSofa(.7,WindowMap.Visible(new[]{cover,high,low},screen,1));
            Require(room.CouchY==705,"covered support releases sofa onto next visible ledge");
            room.StepSofa(.6,new Ledge[0]);
            Require(room.CouchY==screen.Bottom,"closing last support drops sofa to work area bottom");
            room.MoveSofa(450,400);
            room.StepSofa(.9,edges);
            Require(room.CouchY==705,"release below window top never pulls sofa upwards");
            room.MoveSofa(850,240);
            room.StepSofa(1,WindowMap.Visible(new[]{high},screen,1));
            Require(room.CouchY==screen.Bottom,"a small corner cannot hold up the sofa");
            room.MoveSofa(450,200);
            room.StepSofa(.2,edges);
            room.MoveSofa(500,200);
            room.StepSofa(.02,edges);
            Require(room.CouchY==200,"re-grabbing resets fall velocity");
            var large=new Studio(new Rectangle(-160,30,1800,1200),1.5,14);
            large.MoveSofa(245,245);
            large.StepSofa(.7,WindowMap.Visible(new[]{high,low},large.Area,large.Scale));
            Require(large.CouchY==705,"scaled sofa needs scaled support on an offset screen");
        }

        static void CheckWindmill()
        {
            var screen=new Rectangle(0,0,2560,1528);
            var room=new Studio(screen,1.5,28);
            room.Auto=false;
            var p=Actor(screen,480,2,1.5);
            p.Room=room;
            Require(p.CanBuildMill && p.VisitStudio(false,true,false,true),"assign full-size desktop mill");
            var mill=p.Site;
            Require(mill.Size==room.Unit && mill.Footprint.Size==new Size(960,1152) &&
                screen.Contains(mill.Footprint) && !room.SofaRect.IntersectsWith(mill.Footprint),
                "mill uses 48px blocks at 150 percent DPI and clears sofa");
            int used=2;
            foreach(var lot in room.Plots)
            {
                if(lot==mill) continue;
                if(used==room.Plots.Count)
                {
                    Require(!room.Place(lot,true),"mill consumes two desktop lots");
                    break;
                }
                if(!room.Place(lot) || lot.Footprint.IntersectsWith(mill.Footprint))
                    throw new Exception("mill overlap");
                lot.Design(room.Rng,0);
                used++;
            }
            Require(used==room.Plots.Count,"adjacent builders can use remaining lots");
            for(int i=0;i<720 && p.Site!=null;i++) Advance(p,100);
            Require(mill.Completed==1 && !p.Busy && mill.Size==room.Unit,"worker finishes full-size desktop mill");
            int top=screen.Bottom-room.Height;
            using(var image=new Bitmap(screen.Width,room.Height))
            using(var g=Graphics.FromImage(image))
            {
                g.TranslateTransform(0,-top);
                Decor.Draw(g,room,false);
                int y=mill.Footprint.Top-top+room.Unit/2;
                Require(y>=0 && image.GetPixel(mill.Start+9*room.Unit+room.Unit/2,y).A>0,
                    "desktop backdrop includes topmost mill block");
            }
            room.Layout(new Rectangle(0,0,2560,1450));
            Require(room.Area.Contains(mill.Footprint) && room.Plots.TrueForAll(q=>q==mill ||
                !q.Occupied || !q.Hidden && !q.Footprint.IntersectsWith(mill.Footprint)),
                "work area change preserves full mill clearance");

            screen=new Rectangle(0,0,1010,900);
            room=new Studio(screen,1,17);
            var old=room.Plots[0];
            old.Design(room.Rng,1);
            while(old.Plan.Count>0) old.Commit();
            int original=old.Start;
            p=Actor(screen,150,2,1);
            p.Room=room;
            Require(p.VisitStudio(false,true,false,true) && p.Site==old && old.PendingMillX.HasValue &&
                old.Start==original && old.Footprint.Width==9*room.Unit && room.Free(true)==null,
                "demolition keeps old building still and reserves both lots");
            int reserved=old.PendingMillX.Value;
            p.StopActivity();
            Require(p.VisitStudio(false,true) && p.Site==old && old.PendingMillX==reserved,
                "resuming interrupted demolition retains mill reservation");
            while(old.Dismantle) old.Commit();
            Require(old.Start==reserved && old.Footprint.Width==20*room.Unit && !old.PendingMillX.HasValue,
                "old foundation cleared before mill moves to reserved footprint");
            while(old.Plan.Count>0) old.Commit();
            old.Design(room.Rng,1);
            Require(!room.Place(room.Plots[1],true),"dismantling mill still holds second lot");
            while(old.Dismantle) old.Commit();
            Require(room.Place(room.Plots[1],true),"last removed mill block releases second lot");
            room.Clear();
            Require(room.Plots.TrueForAll(q=>!q.Occupied && !q.NeedsTwoLots) && room.Height==11*room.Unit,
                "clear releases mill reservations and restores backdrop height");
            room.Layout(new Rectangle(0,0,1010,740));
            Require(room.Free(true,true)==null && room.Free(true)!=null,"short work area rejects clipped mill only");
        }

        static void CheckRoom()
        {
            Rectangle screen=new Rectangle(0,0,1650,980);
            var positions=new HashSet<double>();
            for(int i=0;i<24;i++)
            {
                var studio=new Studio(screen,1,i);
                foreach(var site in studio.Plots)
                {
                    int style=i%Plot.StyleCount;
                    if(style==Plot.MillStyle && site!=studio.Plots[0]) style=0;
                    if(!studio.Place(site,false,style==Plot.MillStyle))
                    {
                        if(i%Plot.StyleCount==Plot.MillStyle && site==studio.Plots[studio.Plots.Count-1]) break;
                        throw new Exception("missing plot "+i);
                    }
                    site.Design(studio.Rng,style);
                    if(studio.SofaRect.IntersectsWith(site.Footprint) || !screen.Contains(site.Footprint) ||
                        studio.Plots.Exists(s=>s!=site && s.Occupied && s.Footprint.IntersectsWith(site.Footprint)))
                        throw new Exception("plot placement "+i);
                }
                positions.Add(studio.Plots[0].Start);
            }
            Require(positions.Count>12,"varied non-overlapping desktop plots");
            var room=new Studio(screen,1,90);
            room.Auto=false;
            var p=Actor(screen,240,2,1);
            p.Room=room;
            p.VisitStudio(true,true); Advance(p,450);
            room.MoveSofa(607,425); Advance(p,2);
            Require(p.Action==Act.Lounge && p.X==651 && p.Y==425,"seated occupant follows dragged couch");
            room.Sofa=false; Advance(p,2);
            Require(p.Air && !p.HeadingHome,"removing couch releases occupant");
            Advance(p,105);
            Require(p.Y==screen.Bottom,"occupant returns to floor");
            room.MoveSofa(-50,-70);
            Require(screen.Contains(room.SofaRect),"drag clamps furniture on screen");
            room.ResetSofa();
            Require(room.Sofa && room.Couch==12 && room.CouchY==980,"restore sofa location");
            var host=new WindowFrame(new IntPtr(99),new Rectangle(270,225,610,395),true);
            var scene=new[]{host};
            room.SyncWindows(scene);
            p.Grab(); p.X=480; p.Y=500;
            p.SetLedges(WindowMap.Visible(scene,screen,1),scene);
            p.ReleaseInside(new Point(480,476)); p.Stay=true;
            Advance(p,110);
            Require(p.CanBuildInside && p.CanBuildMill && p.VisitStudio(false,true,true,true),"assign indoor windmill");
            var siteA=p.Site;
            Require(siteA.IsMill && siteA.Size==15 && siteA.Client.Contains(siteA.Footprint),"indoor windmill fits the host client");
            Advance(p,900);
            Require(siteA.Built.Count>0 && p.InWindow && p.Site==siteA,"build on host floor");
            double before=siteA.Start;
            host.Bounds.Offset(130,-65); host.Client=host.Bounds;
            scene=new[]{host};
            room.SyncWindows(scene); p.SetLedges(WindowMap.Visible(scene,screen,1),scene);
            Require(siteA.Start==before+130 && p.Y==siteA.Floor && siteA.Client.Contains(siteA.Footprint),"construction moves with host");
            for(int i=0;i<360 && p.Site!=null;i++) Advance(p,100);
            Require(siteA.Completed==1 && !p.Busy,"complete window building");
            host.Client=host.Bounds=new Rectangle(330,196,390,193);
            room.SyncWindows(new[]{host});
            Require(siteA.Size<26 && siteA.Client.Contains(siteA.Footprint),"rescale building on window resize");
            using(var image=new Bitmap(screen.Width,screen.Height))
            using(var g=Graphics.FromImage(image))
            {
                var cell=siteA.Built.Find(piece=>piece.Layer==Plot.Front && piece.Tile==Block.LitLamp);
                int x=siteA.Start+cell.Col*siteA.Size+siteA.Size/2;
                int y=siteA.Floor-cell.Row*siteA.Size-siteA.Size/2;
                Decor.Draw(g,room);
                Require(image.GetPixel(x,y).A>0,"window block visible");
                var cover=new WindowFrame(new IntPtr(33),new Rectangle(x-8,y-8,64,70),true);
                room.SyncWindows(new[]{cover,host});
                g.Clear(Color.Transparent);
                Decor.Draw(g,room);
                Require(image.GetPixel(x,y).A==0,"foreground covers window construction");
            }
            room.SyncWindows(new WindowFrame[0]);
            Require(room.Windows.Count==0,"discard closed window plot");
        }

        static void CheckDesktopMask()
        {
            var screen=new Rectangle(-1240,80,1200,840);
            var room=new Studio(screen,1,55);
            var plot=room.Plots[0];
            plot.Start=screen.Left+420;
            plot.Built.Add(new Piece(0,0,Block.Stone));
            int top=screen.Bottom-room.Height;
            int y=room.Height-12;
            var cover=new WindowFrame(new IntPtr(77),
                new Rectangle((int)plot.Start+16,screen.Top,360,screen.Height),true);
            using(var image=new Bitmap(screen.Width,room.Height))
            using(var g=Graphics.FromImage(image))
            {
                g.TranslateTransform(-screen.Left,-top);
                Action paint=delegate { g.Clear(Color.Transparent); Decor.Draw(g,room,false); };
                room.SyncWindows(new[]{cover});
                paint();
                Require(image.GetPixel(425,y).A>0 && image.GetPixel(441,y).A==0,
                    "partial desktop occlusion in translated backdrop");
                int revision=room.Revision;
                cover.Bounds.Offset(110,0);
                room.SyncWindows(new[]{cover});
                paint();
                Require(room.Revision>revision && image.GetPixel(441,y).A>0,"moving a window reveals completed construction");
                room.SyncWindows(new[]{new WindowFrame(cover.Id,screen,false)});
                paint();
                Require(image.GetPixel(425,y).A==0,"maximized window hides desktop blocks");
                room.DesktopBehind=false;
                paint();
                Require(image.GetPixel(425,y).A>0,"tray option restores foreground placement");
                room.DesktopBehind=true;
                room.SyncWindows(new WindowFrame[0]);
                paint();
                Require(image.GetPixel(425,y).A>0 && plot.Built.Count==1,"uncovering preserves the original block");
            }
        }

        public static void Run()
        {
            CheckRoll(); CheckPlans(); CheckDoors(); CheckSofaFall(); CheckWindmill(); CheckRoom(); CheckDesktopMask();
            CheckWindowDuck(); CheckWindowIdle(); CheckWindowStart(); CheckWindowFinish(); CheckWindowLow();
        }

        static void CheckWindowDuck()
        {
            var screen=new Rectangle(0,0,1200,800);
            var room=new Studio(screen,1,42);
            room.Auto=false;
            var p=Actor(screen,140,2,1);
            p.Room=room;
            Require(p.VisitStudio(false,true),"desktop builder assigned for window duck");
            Require(p.DesktopBuilder,"desktop builder is recognized as a worker");
            Pose standing=Drawing.Sample(p);
            double standingTop=p.Y+standing.Head.Y-11*p.Scale;
            int spot=(int)Math.Round(p.WorkX-46*p.Scale);
            var cover=new WindowFrame(new IntPtr(91),
                new Rectangle(spot-110,screen.Top,380,screen.Bottom-78-screen.Top),true);
            room.SyncWindows(new[]{cover});
            double maxDuck=0,peakTop=0,lastDuckFoot=double.NaN;
            bool stepping=false;
            for(int i=0;i<4000 && p.Action!=Act.Work;i++)
            {
                Advance(p,1);
                if(p.Duck>maxDuck)
                {
                    maxDuck=p.Duck;
                    peakTop=p.Y+Drawing.Sample(p).Head.Y-11*p.Scale;
                }
                if(p.Duck>.45)
                {
                    double footX=Drawing.Sample(p).LeftFoot.X;
                    if(!double.IsNaN(lastDuckFoot) && Math.Abs(footX-lastDuckFoot)>.03) stepping=true;
                    lastDuckFoot=footX;
                }
            }
            Require(maxDuck>.45,"builder ducks while crossing the window edge");
            Require(p.Action==Act.Work,"builder reaches the desk site under the window");
            Require(peakTop>=cover.Bounds.Bottom-2*p.Scale,"ducked head clears the window's lower edge");
            Require(peakTop>standingTop+12*p.Scale,"duck lowers the head by the needed amount");
            Require(stepping,"ducked walk keeps stepping instead of sliding");

            Advance(p,120);
            Require(p.DuckTarget==0 && p.Duck<.05,"builder stands up again under the window");
            Pose atWork=Drawing.Sample(p);
            Require(p.Y+atWork.Head.Y-11*p.Scale<cover.Bounds.Bottom-2*p.Scale,"standing builder's head reaches up behind the window");

            double saved=p.Duck;
            p.Duck=0;
            int clipped=0,loose=0,kept=0;
            using(var bmp=new Bitmap(300,300))
            using(var g=Graphics.FromImage(bmp))
            {
                g.Clear(Color.Transparent);
                Point origin=new Point((int)Math.Round(p.X)-150,(int)Math.Round(p.Y)-154);
                p.ClipToWindow(g,origin);
                p.ClipBehindWindows(g,origin);
                Drawing.Draw(g,p,150,154,(float)p.Scale);
                for(int y=0;y<300;y++) for(int x=0;x<300;x++)
                    if(bmp.GetPixel(x,y).A>0)
                    {
                        if(cover.Bounds.Contains(origin.X+x,origin.Y+y)) clipped++; else kept++;
                    }
            }
            Require(clipped==0 && kept>0,"standing builder's overlay is cut where the window overlaps");
            using(var bmp=new Bitmap(300,300))
            using(var g=Graphics.FromImage(bmp))
            {
                g.Clear(Color.Transparent);
                Point origin=new Point((int)Math.Round(p.X)-150,(int)Math.Round(p.Y)-154);
                p.ClipToWindow(g,origin);
                Drawing.Draw(g,p,150,154,(float)p.Scale);
                for(int y=0;y<300;y++) for(int x=0;x<300;x++)
                    if(bmp.GetPixel(x,y).A>0 && cover.Bounds.Contains(origin.X+x,origin.Y+y)) loose++;
            }
            Require(loose>0,"without the window clip the standing builder would paint over the window");
            p.Duck=saved;
            cover.Bounds.Offset(4000,0);
            room.SyncWindows(new[]{cover});
            Advance(p,120);
            Require(p.DuckTarget==0 && p.Duck<.1,"builder stays standing after clearing the window");
        }

        static void CheckWindowIdle()
        {
            var screen=new Rectangle(0,0,1200,800);
            var room=new Studio(screen,1,42);
            room.Auto=false;
            var cover=new WindowFrame(new IntPtr(93),
                new Rectangle(330,screen.Top,380,screen.Bottom-78-screen.Top),true);
            room.SyncWindows(new[]{cover});
            var p=Actor(screen,520,0,1);
            p.Room=room;
            p.Command(Act.Idle);
            Advance(p,40);
            Require(!p.DesktopBuilder && !p.BehindWindow,"an idle pet under a window stays in front");
            int covered=0,open=0;
            using(var bmp=new Bitmap(300,300))
            using(var g=Graphics.FromImage(bmp))
            {
                g.Clear(Color.Transparent);
                Point origin=new Point((int)Math.Round(p.X)-150,(int)Math.Round(p.Y)-154);
                p.ClipToWindow(g,origin);
                p.ClipBehindWindows(g,origin);
                Drawing.Draw(g,p,150,154,(float)p.Scale);
                for(int y=0;y<300;y++) for(int x=0;x<300;x++)
                    if(bmp.GetPixel(x,y).A>0)
                    {
                        if(cover.Bounds.Contains(origin.X+x,origin.Y+y)) covered++; else open++;
                    }
            }
            Require(covered>10 && open>0,"idle pet paints over the window instead of hiding behind it");
        }

        static void CheckWindowStart()
        {
            var screen=new Rectangle(0,0,1200,800);
            var room=new Studio(screen,1,42);
            room.Auto=false;
            var p=Actor(screen,140,2,1);
            p.Room=room;
            Require(p.VisitStudio(false,true),"under-window builder assigned");
            int spot=(int)Math.Round(p.WorkX-46*p.Scale);
            var cover=new WindowFrame(new IntPtr(94),
                new Rectangle(spot-110,screen.Top,380,screen.Bottom-78-screen.Top),true);
            // The pet is already beneath the window when the job starts.
            p.X=spot+80; p.Facing=-1;
            room.SyncWindows(new[]{cover});
            Advance(p,1);
            Require(!p.BehindWindow,"a builder starting under a window stays in front at first");
            bool switched=false;
            double duckAtSwitch=1;
            for(int i=0;i<4000 && p.Action!=Act.Work;i++)
            {
                Advance(p,1);
                if(!switched && p.BehindWindow) { switched=true; duckAtSwitch=p.Duck; }
            }
            Require(switched,"builder ducks first before slipping behind the window");
            Require(duckAtSwitch>.3,"layer switches only after the head is low enough");
            Advance(p,60);
            Require(p.Duck<.08 && p.BehindWindow,"builder stands up right after slipping behind");
            Advance(p,1);
        }

        static void CheckWindowFinish()
        {
            var screen=new Rectangle(0,0,1200,800);
            var room=new Studio(screen,1,42);
            room.Auto=false;
            var p=Actor(screen,140,2,1);
            p.Room=room;
            Require(p.VisitStudio(false,true),"finish wave builder is assigned");
            int spot=(int)Math.Round(p.WorkX-46*p.Scale);
            var cover=new WindowFrame(new IntPtr(92),
                new Rectangle(spot-110,screen.Top,380,screen.Bottom-78-screen.Top),true);
            room.SyncWindows(new[]{cover});
            int guard=0;
            while(p.Action!=Act.Work && guard++<4000) Advance(p,1);
            Require(p.Action==Act.Work,"finish wave builder reaches the window site");
            while(p.Action!=Act.Wave && guard++<40000) Advance(p,1);
            Require(p.Action==Act.Wave,"builder waves after finishing the building");
            Require(!p.DesktopBuilder && p.BehindWindow,"finish wave stays behind the window");
            int clipped=0,kept=0;
            using(var bmp=new Bitmap(300,300))
            using(var g=Graphics.FromImage(bmp))
            {
                g.Clear(Color.Transparent);
                Point origin=new Point((int)Math.Round(p.X)-150,(int)Math.Round(p.Y)-154);
                p.ClipToWindow(g,origin);
                p.ClipBehindWindows(g,origin);
                Drawing.Draw(g,p,150,154,(float)p.Scale);
                for(int y=0;y<300;y++) for(int x=0;x<300;x++)
                    if(bmp.GetPixel(x,y).A>0)
                    {
                        if(cover.Bounds.Contains(origin.X+x,origin.Y+y)) clipped++; else kept++;
                    }
            }
            Require(clipped==0 && kept>0,"waving worker is still clipped behind the window");
            double leaveDuck=0;
            bool ducked=false;
            for(int i=0;i<3000 && p.BehindWindow;i++)
            {
                Advance(p,1);
                if(p.BehindWindow)
                {
                    leaveDuck=Math.Max(leaveDuck,p.Duck);
                    if(p.Duck>.4) ducked=true;
                }
            }
            Require(ducked,"worker ducks once more to step out from behind the window");
            Require(!p.BehindWindow,"worker returns to the front layer after waving");
            Require(!p.BehindStay,"finished worker no longer claims the back layer");
            using(var bmp=new Bitmap(300,300))
            using(var g=Graphics.FromImage(bmp))
            {
                g.Clear(Color.Transparent);
                Point origin=new Point((int)Math.Round(p.X)-150,(int)Math.Round(p.Y)-154);
                p.ClipToWindow(g,origin);
                p.ClipBehindWindows(g,origin);
                Drawing.Draw(g,p,150,154,(float)p.Scale);
                int visible=0;
                for(int y=0;y<300;y++) for(int x=0;x<300;x++)
                    if(bmp.GetPixel(x,y).A>0 && cover.Bounds.Contains(origin.X+x,origin.Y+y)) visible++;
                Require(visible>0,"idle worker draws in front of the window again");
            }
            Advance(p,120);
            Require(p.Duck<.05,"duck releases after stepping back to the front");
        }

        static void CheckWindowLow()
        {
            var screen=new Rectangle(0,0,1200,800);
            var room=new Studio(screen,1,42);
            room.Auto=false;
            var p=Actor(screen,140,2,1);
            p.Room=room;
            Require(p.VisitStudio(false,true),"builder is assigned before the low window appears");
            int spot=(int)Math.Round(p.WorkX-46*p.Scale);
            // Only 60px remain between the window's lower edge and the taskbar,
            // less than the 67-unit height of the crouched head. The pet cannot
            // duck under it, so it must drop the desk job instead of crouching.
            var low=new WindowFrame(new IntPtr(95),
                new Rectangle(spot-110,screen.Top,380,screen.Bottom-60-screen.Top),true);
            room.SyncWindows(new[]{low});
            double peakDuck=0;
            bool worked=false, reached=false;
            for(int i=0;i<900;i++)
            {
                Advance(p,1);
                peakDuck=Math.Max(peakDuck,p.Duck);
                if(p.Action==Act.Work) worked=true;
                if(p.BehindWindow) reached=true;
            }
            Require(!worked && !reached,"a window too low to duck under never lets the builder start working");
            Require(peakDuck<.05,"builder does not dip into a crouch that could never pass under the low window");
            Require(p.Site==null && !p.Busy,"low window cancels the desk job and forgets the site");
            Require(!p.BehindWindow && !p.BehindStay && !p.BehindExit,"builder stays on the front layer after the low window stops the job");
            Require(p.Action!=Act.Work,"builder stops working after the cancelled job");
            Require(!p.VisitStudio(false,true),"no new desk job is handed out while the low window blocks ducking");
            Require(!p.Busy,"failed attempt leaves no worker attached");
            var raised=new WindowFrame(new IntPtr(95),
                new Rectangle(spot-110,screen.Top,380,screen.Bottom-78-screen.Top),true);
            room.SyncWindows(new[]{raised});
            Require(p.VisitStudio(false,true),"desk building resumes once the window's lower edge leaves enough room to duck");
            int guard=0;
            while(p.Action!=Act.Work && guard++<4000) Advance(p,1);
            Require(p.Action==Act.Work && p.BehindWindow,"builder works behind the raised window");
            room.SyncWindows(new[]{low});
            Advance(p,120);
            Require(!p.Busy && p.Site==null,"lowering the window under a working builder abandons the job");
            Require(!p.BehindWindow && p.Duck<.05,"builder stands up in front when the working gap becomes too low");
            Advance(p,200);
            Require(!p.Busy && p.Action!=Act.Work,"cancelled work does not restart under the low window");
        }

        public static void Preview(string encoder)
        {
            var bounds=new Rectangle(0,0,624,242);
            var p=Actor(bounds,157,2,1.95);
            MotionChecks.Encode(encoder,"roll.gif",624,266,76,delegate(Graphics g,int frame){
                if(frame==8) p.Command(Act.Roll);
                for(int i=0;i<4;i++) p.Step(1.0/120,far);
                g.Clear(Color.FromArgb(20,31,53));
                using(var ground=new SolidBrush(Color.FromArgb(42,63,91)))
                    g.FillRectangle(ground,0,242,624,24);
                for(int i=0;i<624;i+=39) g.DrawLine(Pens.SlateGray,i,242,i,247);
                Drawing.Draw(g,p,(float)p.X,(float)p.Y,(float)p.Scale);
            });
            using(var sample=new Bitmap(500,600))
            using(var canvas=Graphics.FromImage(sample))
            {
                canvas.Clear(Color.FromArgb(15,65,123));
                var room=new Studio(new Rectangle(0,0,1150,620),1,42);
                room.Sofa=false;
                var site=room.Plots[0];
                site.Size=24; site.Start=10; site.Floor=588;
                site.Design(room.Rng,Plot.MillStyle);
                int total=site.Plan.Count;
                MotionChecks.Encode(encoder,"mill-build.gif",500,600,total+52,delegate(Graphics g,int frame) {
                    g.Clear(Color.FromArgb(15,65,123));
                    if(frame>=5 && site.Plan.Count>0) site.Commit();
                    Decor.Draw(g,room);
                });
                Decor.Draw(canvas,room);
                sample.Save("windmill.png",ImageFormat.Png);
            }
            StructureSheet();
        }

        public static void StructureSheet()
        {
            using(var sheet=new Bitmap(1480,466))
            using(var g=Graphics.FromImage(sheet))
            {
                g.Clear(Color.FromArgb(20,31,53));
                for(int i=0;i<14;i++)
                {
                    var room=new Studio(new Rectangle(0,0,850,410),.5,i);
                    room.Sofa=false;
                    var plot=room.Plots[0];
                    int index=i>Plot.MillStyle?i-1:i;
                    plot.Size=16;
                    plot.Start=i==Plot.MillStyle?10:350+(index%7)*160;
                    plot.Floor=i==Plot.MillStyle?439:index<7?207:439;
                    plot.Design(room.Rng,i);
                    while(plot.Plan.Count>0) plot.Commit();
                    Decor.Draw(g,room);
                }
                sheet.Save("structures.png",ImageFormat.Png);
            }
        }
    }
}
