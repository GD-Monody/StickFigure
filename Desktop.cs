using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Imaging;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace LittleCoal
{
    // Layered windows use WS_EX_NOACTIVATE. A screen-position-only popup
    // otherwise has no active owner to notify when another app gets the click.
    sealed class PetMenu : ContextMenuStrip
    {
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr hwnd);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern short GetAsyncKeyState(int button);
        readonly Timer monitor=new Timer {Interval=16};
        IntPtr foreground;
        static PetMenu current;

        internal PetMenu()
        {
            AutoClose=true;
            monitor.Tick+=delegate {
                IntPtr active=GetForegroundWindow();
                bool click=GetAsyncKeyState(1)<0 || GetAsyncKeyState(2)<0 || GetAsyncKeyState(4)<0;
                CheckOutside(Cursor.Position,click,active!=IntPtr.Zero && active!=foreground);
            };
        }
        internal void Popup(Control owner,Point point)
        {
            if(current!=null && current.Visible) current.Close();
            SetForegroundWindow(owner.Handle);
            Show(owner,owner.PointToClient(point));
            if(!Visible) return;
            current=this;
            foreground=GetForegroundWindow();
            monitor.Start();
        }
        static bool ContainsPoint(ToolStripDropDown strip,Point p)
        {
            if(strip.Bounds.Contains(p)) return true;
            foreach(ToolStripItem item in strip.Items)
            {
                var sub=item as ToolStripDropDownItem;
                if(sub!=null && sub.HasDropDownItems && sub.DropDown.Visible && ContainsPoint(sub.DropDown,p)) return true;
            }
            return false;
        }
        internal void CheckOutside(Point point,bool pressed,bool lostFocus)
        {
            if(Visible && (lostFocus || pressed && !ContainsPoint(this,point)))
                Close(lostFocus?ToolStripDropDownCloseReason.AppFocusChange:ToolStripDropDownCloseReason.AppClicked);
        }
        protected override void OnClosed(ToolStripDropDownClosedEventArgs e)
        {
            monitor.Stop();
            if(current==this) current=null;
            base.OnClosed(e);
        }
        protected override void Dispose(bool disposing)
        {
            if(current==this) current=null;
            if(disposing) monitor.Dispose();
            base.Dispose(disposing);
        }
    }

    // A top-down premultiplied-alpha bitmap shared by GDI+ and the layered window.
    sealed class Layer : IDisposable
    {
        [StructLayout(LayoutKind.Sequential)]
        struct Header
        {
            public uint Size;
            public int Width, Height;
            public ushort Planes, Bits;
            public uint Compression, Bytes, Xp, Yp, Colors, Important;
        }
        [StructLayout(LayoutKind.Sequential, Pack=1)]
        struct Blend { public byte Operation, Flags, Opacity, Alpha; }

        [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll")] static extern IntPtr CreateDIBSection(IntPtr dc,ref Header header,uint mode,out IntPtr data,IntPtr section,uint offset);
        [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc,IntPtr obj);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr obj);
        [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
        [DllImport("user32.dll",SetLastError=true)] static extern bool UpdateLayeredWindow(IntPtr handle,IntPtr dest,ref Point pos,ref Size size,IntPtr src,ref Point origin,uint key,ref Blend blend,uint flags);

        IntPtr dc, dib, original;
        Bitmap bitmap;
        Graphics graphics;
        int side,height;
        public Layer(double scale):this((int)Math.Ceiling(302*scale),(int)Math.Ceiling(202*scale)) {}
        public Layer(int width,int rows)
        {
            side=width;
            height=rows;
            Header header = new Header { Size=40, Width=side, Height=-height, Planes=1, Bits=32 };
            dc=CreateCompatibleDC(IntPtr.Zero);
            IntPtr data;
            dib=CreateDIBSection(dc,ref header,0,out data,IntPtr.Zero,0);
            if (dib==IntPtr.Zero || dc==IntPtr.Zero) throw new Win32Exception();
            original=SelectObject(dc,dib);
            bitmap=new Bitmap(side,height,side*4,PixelFormat.Format32bppPArgb,data);
            graphics=Graphics.FromImage(bitmap);
        }

        public void Paint(IntPtr hwnd, Pet pet)
        {
            Point pos=new Point((int)Math.Round(pet.X)-side/2,(int)Math.Round(pet.Y+pet.HangOffset)-(int)Math.Round(154*pet.Scale));
            graphics.Clear(Color.Transparent);
            var saved=graphics.Save();
            pet.ClipToWindow(graphics,pos);
            pet.ClipBehindWindows(graphics,pos);
            pet.ClipLife(graphics,pos);
            Drawing.Draw(graphics,pet,side/2,(float)Math.Round(154*pet.Scale),(float)pet.Scale);
            graphics.Restore(saved);
            Present(hwnd,pos);
        }
        public void PaintSeat(IntPtr hwnd,Studio room)
        {
            graphics.Clear(Color.Transparent);
            graphics.TranslateTransform(0,height);
            graphics.ScaleTransform((float)room.Scale,(float)room.Scale);
            Drawing.Couch(graphics);
            graphics.ResetTransform();
            Present(hwnd,room.SofaRect.Location);
        }
        public void PaintScene(IntPtr hwnd,Studio room)
        {
            Point pos=new Point(room.Area.Left,room.Area.Bottom-height);
            graphics.Clear(Color.Transparent);
            graphics.TranslateTransform(-pos.X,-pos.Y);
            Decor.Draw(graphics,room,false);
            graphics.ResetTransform();
            Present(hwnd,pos);
        }
        void Present(IntPtr hwnd,Point pos)
        {
            Point origin=Point.Empty;
            Size size=new Size(side,height);
            Blend blend=new Blend { Opacity=255, Alpha=1 };
            graphics.Flush();
            if (!UpdateLayeredWindow(hwnd,IntPtr.Zero,ref pos,ref size,dc,ref origin,0,ref blend,2))
                throw new Win32Exception(Marshal.GetLastWin32Error());
        }

        public void Dispose()
        {
            graphics.Dispose();
            bitmap.Dispose();
            SelectObject(dc,original);
            DeleteObject(dib);
            DeleteDC(dc);
        }
    }

    sealed class Desktop : Form
    {
        [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr icon);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr hwnd,IntPtr after,int x,int y,int width,int height,uint flags);

        readonly Timer timer = new Timer();
        readonly Stopwatch clock = Stopwatch.StartNew();
        readonly NotifyIcon tray = new NotifyIcon();
        readonly PetMenu menu = new PetMenu();
        internal readonly Pet pet;
        readonly Desktop[] friends;
        readonly bool leader;
        readonly bool group;
        readonly string nickname;
        ContextMenuStrip groupMenu;
        readonly double dpi;
        Layer layer;
        static readonly Icon teamIcon = new Icon(typeof(Desktop), "FiveColors.ico");
        Icon badge;
        Point press, previous;
        bool down, dragging, hidden;
        bool loweredLayer;
        double last, lastShelf, lastMove, grabX, grabY;
        int sizeIndex = 1;
        readonly double[] sizes = { .75, 1, 1.45 };

        public Desktop(int member=-1, Desktop[] team=null,Studio room=null)
        {
            group=team!=null;
            if (group) Icon=teamIcon;
            leader=!group || member==2;
            friends=team;
            nickname=group?Pet.Names[member]:"小炭";
            FormBorderStyle=FormBorderStyle.None;
            ShowInTaskbar=false;
            TopMost=true;
            StartPosition=FormStartPosition.Manual;
            AutoScaleMode=AutoScaleMode.None;
            using (Graphics screen=Graphics.FromHwnd(IntPtr.Zero)) dpi=screen.DpiX/96.0;
            pet = new Pet(Screen.FromPoint(Cursor.Position).WorkingArea,dpi,Environment.TickCount+member*1583,member);
            pet.Room=room;
            layer=new Layer(pet.Scale);
            Text=nickname+" · 桌面火柴人";
            SetupMenu();
            timer.Tick += Tick;
            timer.Interval=16;
            Shown += delegate {
                layer.Paint(Handle,pet);
                tray.Visible=leader;
                last = clock.Elapsed.TotalSeconds;
                ApplyLayerOrder(true);
                timer.Start();
            };
        }

        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= 0x80000 | 0x08000000 | 0x80; // layered, no activate, tool window
                return cp;
            }
        }

        internal static Icon MakeIcon(bool five)
        {
            if (five) return new Icon(teamIcon, SystemInformation.SmallIconSize);
            using (Bitmap b = new Bitmap(48,48))
            {
                using (Graphics g = Graphics.FromImage(b))
                {
                    g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                    g.FillEllipse(Brushes.White,3,0,42,42);
                    g.FillEllipse(Brushes.Black,5,2,38,38);
                    g.FillEllipse(Brushes.White,19,15,5,9);
                    g.FillEllipse(Brushes.White,30,15,5,9);
                    using (Pen scarf = new Pen(Color.FromArgb(255,189,32),7))
                        g.DrawLines(scarf,new Point[] {new Point(3,45),new Point(15,37),new Point(35,40)});
                }
                IntPtr token=b.GetHicon();
                try { using (Icon icon=Icon.FromHandle(token)) return (Icon)icon.Clone(); }
                finally { DestroyIcon(token); }
            }
        }

        ToolStripMenuItem Item(string label,Action action)
        {
            ToolStripMenuItem item = new ToolStripMenuItem(label);
            item.Click += delegate { action(); };
            menu.Items.Add(item);
            return item;
        }

        void ShowPet()
        {
            if(group && pet.Room.House!=null) pet.Room.House.ReturnMember(pet.Member);
            if (!hidden) return;
            hidden=false;
            if(group) {pet.Room.Visible=true;pet.Room.Revision++;}
            Show();
            layer.Paint(Handle,pet);
            ApplyLayerOrder(true);
            last=clock.Elapsed.TotalSeconds;
            timer.Start();
        }

        void HidePet()
        {
            if(group && pet.Room.House!=null) pet.Room.House.ReturnMember(pet.Member);
            hidden=true;
            pet.StopActivity();
            if(group && Array.TrueForAll(friends,d=>d.hidden)) {pet.Room.Visible=false;pet.Room.Revision++;}
            timer.Stop();
            Hide();
        }

        internal bool Available {get{return Visible && !down && !hidden && !menu.Visible && pet.FreeToPlay;}}
        internal void InHouse(bool inside)
        {
            pet.StairPosition=null;
            pet.Grab();
            if(inside) {timer.Stop(); Hide(); return;}
            pet.Release(0,0);
            if(hidden) return;
            last=clock.Elapsed.TotalSeconds;
            RefreshLedges(true);
            Show();
            layer.Paint(Handle,pet);
            ApplyLayerOrder(true);
            timer.Start();
        }

        void Gather()
        {
            foreach (Desktop d in friends) d.Recall();
        }

        void ToggleTeam()
        {
            bool show=Array.Exists(friends,d=>d.hidden);
            foreach (Desktop d in friends)
                if (show) d.ShowPet(); else d.HidePet();
        }

        void SetupTeamMenu()
        {
            groupMenu=new ContextMenuStrip();
            groupMenu.Items.Add("五色集合",null,delegate { Gather(); });
            groupMenu.Items.Add("一起翻跟头",null,delegate {
                foreach (Desktop d in friends) { d.ShowPet(); d.pet.Command(Act.Flip); }
            });
            groupMenu.Items.Add("一起跳舞",null,delegate {
                foreach (Desktop d in friends) { d.ShowPet(); d.pet.Command(Act.Dance); }
            });
            var show=groupMenu.Items.Add("全部隐藏",null,delegate { ToggleTeam(); });
            groupMenu.Items.Add(new ToolStripSeparator());
            for (int i=0;i<5;i++)
            {
                int index=i;
                groupMenu.Items.Add(Pet.Names[i],null,delegate {
                    if (friends[index].hidden) friends[index].ShowPet(); else friends[index].HidePet();
                });
            }
            groupMenu.Opening+=delegate {
                show.Text=Array.Exists(friends,d=>d.hidden)?"全部显示":"全部隐藏";
                for(int i=0;i<5;i++)
                    ((ToolStripMenuItem)groupMenu.Items[5+i]).Checked=!friends[i].hidden;
            };
            groupMenu.Items.Add(new ToolStripSeparator());
            var travel=groupMenu.Items.Add("全员窗口漫游",null,delegate {
                bool enable=Array.Exists(friends,d=>!d.pet.Explore);
                foreach(Desktop d in friends) d.pet.Explore=enable;
            }) as ToolStripMenuItem;
            groupMenu.Opening+=delegate { travel.Checked=Array.TrueForAll(friends,d=>d.pet.Explore); };
            var play=(ToolStripMenuItem)groupMenu.Items.Add("计算器小互动（历史或菜单）",null,delegate {
                CalculatorPlay.Enabled=!CalculatorPlay.Enabled;
            });
            var scan=(ToolStripMenuItem)groupMenu.Items.Add("探测窗口内部控件",null,delegate {
                UiMap.Enabled=!UiMap.Enabled;
            });
            groupMenu.Opening+=delegate {
                scan.Checked=UiMap.Enabled;
                play.Enabled=UiMap.Enabled;
                play.Checked=UiMap.Enabled && CalculatorPlay.Enabled;
            };
            Studio room=pet.Room;
            groupMenu.Items.Add("五色小屋…",null,delegate { room.House.Open(); });
            var daily=(ToolStripMenuItem)groupMenu.Items.Add("日常活动与自主进屋",null,delegate {room.Daily=!room.Daily;});
            groupMenu.Opening+=delegate {daily.Checked=room.Daily;};
            var spar=(ToolStripMenuItem)groupMenu.Items.Add("相遇时偶尔切磋",null,delegate {
                room.AutoSpar=!room.AutoSpar;
            });
            groupMenu.Opening+=delegate { spar.Checked=room.AutoSpar; };
            var sofa=(ToolStripMenuItem)groupMenu.Items.Add("显示沙发",null,delegate {
                room.Sofa=!room.Sofa;
                room.Revision++;
                if(!room.Sofa) foreach(Desktop d in friends) if(d.pet.HeadingHome) d.pet.StopActivity();
            });
            groupMenu.Items.Add("沙发放回左下角",null,delegate {room.ResetSofa();});
            groupMenu.Items.Add("全员回沙发",null,delegate {
                room.Sofa=true;
                room.Revision++;
                foreach(Desktop d in friends)
                {
                    d.ShowPet();
                    if(d.pet.Area!=room.Area) { d.pet.Area=room.Area; d.pet.Home(); }
                    d.pet.VisitStudio(true,true);
                }
            });
            var auto=(ToolStripMenuItem)groupMenu.Items.Add("自主建造",null,delegate {
                room.Auto=!room.Auto;
                if(!room.Auto) foreach(Desktop d in friends) if(d.pet.Site!=null) d.pet.StopActivity();
            });
            var behind=(ToolStripMenuItem)groupMenu.Items.Add("窗口遮挡桌面建筑",null,delegate {
                room.DesktopBehind=!room.DesktopBehind;
                room.Revision++;
            });
            groupMenu.Opening+=delegate {
                sofa.Checked=room.Sofa;
                auto.Checked=room.Auto;
                behind.Checked=room.DesktopBehind;
            };
            groupMenu.Items.Add("清空桌面和窗口方块",null,delegate {room.Clear();});
            groupMenu.Items.Add(new ToolStripSeparator());
            groupMenu.Items.Add("退出五色",null,delegate { friends[2].Close(); });
            tray.ContextMenuStrip=groupMenu;
            tray.Text="五色 · 双击集合，右键管理成员";
            tray.DoubleClick+=delegate { Gather(); };
        }

        void SetupMenu()
        {
            if (leader)
            {
                badge = MakeIcon(group);
                tray.Icon=badge;
                if(group) SetupTeamMenu();
                else
                {
                    tray.Text="小炭 · 双击叫回来，右键打开菜单";
                    tray.DoubleClick += delegate { Recall(); };
                    tray.ContextMenuStrip=menu;
                }
            }
            if (group)
            {
                var label=Item(nickname,delegate {});
                label.Enabled=false;
                menu.Items.Add(new ToolStripSeparator());
            }
            Item("喂曲奇",delegate { ShowPet(); pet.Command(Act.Snack); });
            if (group)
            {
                var leisure=Item("去沙发休息",delegate { pet.Room.Sofa=true; pet.Room.Revision++;pet.VisitStudio(true,true); });
                Item("进五色小屋",delegate {pet.Room.House.Open();pet.Room.House.Admit(pet.Member);});
                var activities=new ToolStripMenuItem("日常互动");
                menu.Items.Add(activities);
                activities.DropDownItems.Add(pet.HobbyName,null,delegate {pet.Pastime();});
                activities.DropDownItems.Add("搭鼠标便车",null,delegate {pet.RideMouse();});
                var hang=activities.DropDownItems.Add("在窗沿荡秋千",null,delegate {pet.Hang();});
                var visit=activities.DropDownItems.Add("进自己盖的房子",null,delegate {pet.VisitDoor();});
                var hide=activities.DropDownItems.Add("躲到桌面图标后面",null,delegate {DesktopIcons.Find(this);});
                activities.DropDownOpening+=delegate {
                    hang.Enabled=pet.CanHang;
                    visit.Enabled=pet.NearestDoor()!=null;
                    hide.Enabled=UiMap.Enabled && pet.FreeToPlay;
                    activities.DropDownItems[0].Enabled=!pet.Air && pet.Action!=Act.Climb;
                };
                var build=Item("去建造",delegate { pet.VisitStudio(false,true); });
                var mill=Item("建造风车",delegate {
                    RefreshLedges(true);
                    pet.VisitStudio(false,true,pet.InWindow && !pet.OnControl,true);
                });
                var indoor=Item("在窗口里建造",delegate {
                    RefreshLedges(true);
                    pet.VisitStudio(false,true,true);
                });
                menu.Opening+=delegate {
                    indoor.Enabled=pet.CanBuildInside;
                    mill.Enabled=pet.CanBuildMill;
                    mill.Text=pet.InWindow && !pet.OnControl?"在这个窗口里建造风车":"建造风车";
                    indoor.Text=indoor.Enabled?"在这个窗口里建造":!pet.InWindow || pet.OnControl?
                        "窗口建造（先站到窗口底边）":"窗口建造（空间不足或已有工人）";
                    leisure.Enabled=pet.Area==pet.Room.Area;
                    build.Enabled=leisure.Enabled && pet.Room.Free(true)!=null;
                    build.Text=!MinecraftArt.Ready?"未找到本机 MC 材质":build.Enabled?"去建造":pet.Room.LowWindowOverDesk()?"窗口离底部太近，猫不下腰，暂不建造":"暂无空闲建筑位置";
                };
                var challenge=new ToolStripMenuItem("找伙伴切磋");
                for(int i=0;i<friends.Length;i++)
                {
                    int index=i;
                    if(index==pet.Member) continue;
                    var match=(ToolStripMenuItem)challenge.DropDownItems.Add(Pet.Names[index],null,delegate {
                        var friend=friends[index];
                        if(friend.Visible && !friend.hidden && !friend.down) pet.StartSpar(friend.pet);
                    });
                    challenge.DropDownOpening+=delegate {
                        var friend=friends[index];
                        match.Enabled=friend!=null && friend.Visible && !friend.hidden && !friend.down && pet.CanSpar(friend.pet);
                    };
                }
                menu.Items.Add(challenge);
                var finish=Item("结束切磋",pet.EndSpar);
                menu.Opening+=delegate {
                    challenge.Visible=pet.Partner==null;
                    finish.Visible=pet.Partner!=null;
                };
                var actions=new ToolStripMenuItem("更多动作");
                actions.DropDownItems.Add("悠闲散步",null,delegate {pet.Stroll(.69);});
                actions.DropDownItems.Add("快步走",null,delegate {pet.Stroll(1.34);});
                actions.DropDownItems.Add("蹑手蹑脚",null,delegate {pet.Stroll(.61,true);});
                actions.DropDownItems.Add("四处张望",null,delegate {pet.Command(Act.Look);});
                actions.DropDownItems.Add("抬头看窗口",null,delegate {pet.Command(Act.LookUp);});
                actions.DropDownItems.Add("单脚平衡",null,delegate {pet.Command(Act.BalancePose);});
                actions.DropDownItems.Add("托腮思考",null,delegate {pet.Command(Act.Think);});
                actions.DropDownItems.Add("打哈欠",null,delegate {pet.Command(Act.Yawn);});
                actions.DropDownItems.Add("摇摆舞",null,delegate {pet.Command(Act.Dance);});
                actions.DropDownItems.Add("拍拍手",null,delegate {pet.Command(Act.Clap);});
                actions.DropDownItems.Add("鞠个躬",null,delegate {pet.Command(Act.Bow);});
                actions.DropDownItems.Add("敬个礼",null,delegate {pet.Command(Act.Salute);});
                actions.DropDownItems.Add("挠挠头",null,delegate {pet.Command(Act.Scratch);});
                actions.DropDownItems.Add("欢呼",null,delegate {pet.Command(Act.Cheer);});
                actions.DropDownItems.Add("指一指",null,delegate {pet.Command(Act.Point);});
                actions.DropDownItems.Add("打一套拳",null,delegate {pet.Command(Act.ShadowBox);});
                actions.DropDownItems.Add("踢一脚",null,delegate {pet.Command(Act.Kick);});
                actions.DropDownItems.Add("拳腿连招",null,delegate {pet.Command(Act.Combo);});
                actions.DropDownItems.Add("原地踏步",null,delegate {pet.Command(Act.March);});
                actions.DropDownItems.Add("侧手翻",null,delegate {pet.Command(Act.Cartwheel);});
                actions.DropDownItems.Add("前滚翻",null,delegate {pet.Command(Act.Roll);});
                actions.DropDownItems.Add("倒立",null,delegate {pet.Command(Act.Handstand);});
                menu.Items.Add(actions);
                Item("伸个懒腰",delegate { ShowPet(); pet.Command(Act.Stretch); });
                Item("跳一下",delegate { ShowPet(); pet.Command(Act.Jump); });
            }
            Item("翻个跟头",delegate { ShowPet(); pet.Command(Act.Flip); });
            menu.Items.Add(new ToolStripSeparator());
            var roam = Item("自己玩",delegate { Mode(false,false); });
            var follow = Item("跟着鼠标",delegate { Mode(true,false); });
            var stay = Item("留在原地",delegate { Mode(false,true); });
            var sleep = Item("打个盹",delegate { ShowPet(); pet.Command(pet.Rest?Act.Wave:Act.Sleep); });
            menu.Items.Add(new ToolStripSeparator());
            if(group)
            {
                var explore=Item("自动逛窗口和界面",delegate { pet.Explore=!pet.Explore; });
                var climb=Item("爬上界面",delegate { RefreshLedges(true); pet.ClimbUi(); });
                var enter=Item("进入窗口",delegate { RefreshLedges(true); pet.EnterWindow(); });
                var visit=Item("去下个窗口",delegate { pet.VisitWindow(); });
                var perch=Item("坐在窗沿",delegate { pet.Perch(); });
                var back=Item("回到任务栏",delegate { pet.BackToFloor(); });
                menu.Opening+=delegate {
                    RefreshLedges(true);
                    explore.Checked=pet.Explore;
                    climb.Enabled=pet.CanClimb;
                    climb.Text=pet.CanClimb?"爬上界面":(pet.Air || pet.Action==Act.Held?"落地后再爬":"没有可站的界面控件");
                    enter.Enabled=pet.CanEnter;
                    enter.Text=pet.InWindow?"进入另一个窗口":"进入窗口";
                    visit.Enabled=pet.CanVisit;
                    visit.Text=pet.Air ? "落地后再出发" : pet.CanVisit ?
                        (pet.OnShelf ? "去下个窗口" : "跳上窗口") :
                        (pet.OnShelf ? "没有其他可见窗沿" : "请先露出窗口上沿");
                    perch.Enabled=pet.OnShelf;
                    back.Enabled=pet.OnShelf || pet.InWindow || pet.Travelling || pet.Air;
                };
                menu.Items.Add(new ToolStripSeparator());
            }
            var size = new ToolStripMenuItem("大小");
            menu.Items.Add(size);
            foreach (string name in new string[]{"小号","标准","大号"})
            {
                int index = size.DropDownItems.Count;
                size.DropDownItems.Add(name,null,delegate {
                    sizeIndex=index;
                    pet.Scale=dpi*sizes[index];
                    layer.Dispose();
                    layer=new Layer(pet.Scale);
                    RefreshLedges(true);
                    ShowPet();
                });
            }
            Item("叫回来",Recall);
            var visibility = Item("暂时隐藏",delegate {
                if (hidden) ShowPet();
                else HidePet();
            });
            menu.Items.Add(new ToolStripSeparator());
            if (group)
            {
                Item("五色集合",Gather);
                Item("退出五色",delegate { friends[2].Close(); });
            }
            else Item("退出小炭",Close);
            menu.Opening += delegate {
                roam.Checked=!pet.Follow && !pet.Stay && !pet.Rest;
                follow.Checked=pet.Follow && !pet.Rest;
                stay.Checked=pet.Stay && !pet.Rest;
                sleep.Text=pet.Rest?"睡醒啦":"打个盹";
                visibility.Text=hidden?"显示小炭":"暂时隐藏";
                for(int i=0;i<sizes.Length;i++) ((ToolStripMenuItem)size.DropDownItems[i]).Checked=i==sizeIndex;
            };
        }

        void Recall()
        {
            ShowPet();
            pet.Area=Screen.FromPoint(Cursor.Position).WorkingArea;
            pet.Home();
        }

        void Mode(bool follow,bool stay)
        {
            ShowPet();
            pet.Follow=follow;
            pet.Stay=stay;
            pet.Command(Act.Idle);
        }

        void RefreshLedges(bool force)
        {
            Point anchor=new Point((int)pet.X,pet.Area.Top+pet.Area.Height/2);
            pet.Area=Screen.FromPoint(anchor).WorkingArea;
            var ledges=WindowMap.Capture(pet.Area,pet.Scale,force,pet.UiTrackKey);
            pet.SetLedges(ledges,group?WindowMap.Snapshot:null);
        }

        internal void SyncSeat()
        {
            if(pet.Action!=Act.Lounge || !pet.HeadingHome) return;
            pet.AlignSeat();
            layer.Paint(Handle,pet);
        }

        // The sofa window is the frontmost layer. Pets normally stand above it;
        // a desktop builder (and the pet still waving behind a window) drops below
        // it, and so does anyone on the window layer itself: on a window ledge,
        // inside a window, climbing its edge or flying towards it. ClipBehindWindows
        // still cuts ordinary windows out of the bitmap for desktop builders.
        internal bool BackLayer { get { return pet.NeedsBackLayer; } }
        internal void ApplyLayerOrder(bool force=false)
        {
            bool behind=BackLayer;
            if(!force && behind==loweredLayer) return;
            if(behind)
            {
                IntPtr sofa=SofaWindow.HandleForPets;
                if(sofa==IntPtr.Zero) return;
                SetWindowPos(Handle,sofa,0,0,0,0,0x0001|0x0002|0x0010); // keep size/place, do not activate
            }
            else BringToFront();
            loweredLayer=behind;
        }

        void Tick(object sender,EventArgs args)
        {
            double now=clock.Elapsed.TotalSeconds;
            double dt=Math.Min(.07,now-last);
            last=now;
            if(group && leader && pet.Room.House!=null) {
                pet.Room.House.Schedule();
                if(pet.Room.Daily && pet.Room.House.ShouldHide() && pet.FreeToPlay) DesktopIcons.Find(this);
            }
            if (menu.Visible || (down && !dragging)) return;
            Point mouse=Cursor.Position;
            if (!dragging && now-lastShelf>(pet.OnShelf || pet.InWindow || pet.Air || pet.Travelling ? .04 : .16))
            {
                lastShelf=now;
                RefreshLedges(false);
                if(group) CalculatorPlay.TryPlay(pet);
            }
            if (dragging && now-lastMove>.08) pet.VX=pet.VY=0;
            while (dt>0)
            {
                double step = Math.Min(dt,.01);
                pet.Step(step,mouse);
                if(!Visible) return;
                dt-=step;
            }
            if (group && !dragging)
                foreach (Desktop d in friends)
                    if (d!=this && d.Visible && !d.hidden && !d.down && !d.menu.Visible) pet.Meet(d.pet);
            ApplyLayerOrder();
            layer.Paint(Handle,pet);
            int interval=pet.Age<.5 || pet.Time<pet.BlendStart+pet.BlendTime ? 15 :
                pet.Action==Act.Sleep?70:pet.Action==Act.Idle||pet.Action==Act.Sit?40:15;
            if (timer.Interval!=interval) timer.Interval=interval;
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button!=MouseButtons.Left) return;
            press=previous=Cursor.Position;
            lastMove=clock.Elapsed.TotalSeconds;
            grabX=pet.X-press.X;
            grabY=pet.Y-press.Y;
            down=true;
            Capture=true;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (!down) return;
            Point p=Cursor.Position;
            if (!dragging)
            {
                if (Math.Abs(p.X-press.X)+Math.Abs(p.Y-press.Y)<5*dpi) return;
                dragging=true;
                pet.Grab();
            }
            double now=clock.Elapsed.TotalSeconds;
            double seconds=Math.Max(.008,now-lastMove);
            if(p==previous) return;
            pet.VX=.5*pet.VX+.5*(p.X-previous.X)/seconds;
            pet.VY=.5*pet.VY+.5*(p.Y-previous.Y)/seconds;
            pet.Area=Screen.FromPoint(p).WorkingArea;
            pet.X=Pet.Limit(p.X+grabX,pet.Left,pet.Right);
            pet.Y=Pet.Limit(p.Y+grabY,pet.Area.Top+94*pet.Scale,pet.Area.Bottom);
            lastMove=now;
            previous=p;
        }

        void ReleaseDrag()
        {
            down=dragging=false;
            RefreshLedges(true);
            bool toss=clock.Elapsed.TotalSeconds-lastMove<.08;
            if(group && (!toss || Math.Abs(pet.VX)+Math.Abs(pet.VY)<420*pet.Scale) &&
                pet.ReleaseInside(Cursor.Position)) return;
            pet.Release(toss?pet.VX:0,toss?pet.VY:0);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (e.Button==MouseButtons.Left && down)
            {
                if (dragging) ReleaseDrag();
                else { down=false; pet.Pat(); }
                Capture=false;
            }
            else if (e.Button==MouseButtons.Right && !down)
                menu.Popup(this,Cursor.Position);
        }

        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            base.OnMouseCaptureChanged(e);
            if (!Capture && down)
            {
                if (dragging) ReleaseDrag();
                down=false;
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                timer.Dispose();
                tray.Visible=false;
                tray.Dispose();
                if (badge!=null) badge.Dispose();
                if (groupMenu!=null) groupMenu.Dispose();
                menu.Dispose();
                layer.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
