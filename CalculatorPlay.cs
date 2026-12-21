using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Automation;

namespace LittleCoal
{
    // Only geometry and identities cross threads. No arbitrary target or input API.
    internal sealed class CalcButton
    {
        internal IntPtr Host;
        internal int Pid,Generation,Seen;
        internal uint Input;
        internal Rectangle Bounds;
        internal string Id,Key;
        internal Point Center { get { return new Point(Bounds.Left+Bounds.Width/2,Bounds.Top+Bounds.Height/2); } }

        internal bool Clear(WindowFrame[] frames)
        {
            if(frames==null) return false;
            foreach(var frame in frames)
            {
                if(frame.Id==Host) return frame.Ready && frame.Bounds.Contains(Bounds);
                if(frame.Bounds.IntersectsWith(Bounds)) return false;
            }
            return false;
        }

        internal bool Matches(CalcButton other)
        {
            return other!=null && Host==other.Host && Pid==other.Pid && Id==other.Id &&
                Key==other.Key && Bounds==other.Bounds && Input==other.Input && Generation==other.Generation;
        }
    }

    sealed partial class Pet
    {
        CalcButton button;
        double launchX,launchY,tapX,tapY;
        internal const double TapReach=34, TapHeight=62;

        internal bool JumpToButton(CalcButton b)
        {
            if(Member<0 || !Explore || Stay || Rest || Follow || Travelling || BehindWindow ||
                (Action!=Act.Idle && Action!=Act.Walk) || (support.Valid && support.Id!=b.Host) ||
                !Area.Contains(b.Bounds) || (Room!=null && Room.Sofa && Room.SofaRect.IntersectsWith(b.Bounds))) return false;
            var point=b.Center;
            int dir=point.X<Area.Left+Area.Width/2 ? -1:1;
            double x=point.X-dir*TapReach*Scale, y=point.Y+TapHeight*Scale;
            if(x<Left || x>Right || y<Area.Top+101*Scale || y>Y-32*Scale) return false;
            button=b;
            launchX=X; launchY=Y; tapX=x; tapY=y;
            Leave();
            Face(dir);
            VX=VY=0;
            Change(Act.PressButton,.26+Math.Max(Math.Sqrt(2*(Y-y)/(1480*Scale)),Math.Abs(X-x)/(930*Scale)));
            return true;
        }

        void StepButton()
        {
            if(!Explore || !CalculatorPlay.Current(button) || !Area.Contains(button.Bounds) ||
                (Room!=null && Room.Sofa && Room.SofaRect.IntersectsWith(button.Bounds)))
            {
                Drop();
                return;
            }
            PositionButtonJump();
            if(Age<duration) return;
            CalculatorPlay.Press(button);
            Drop();
        }

        internal void PositionButtonJump()
        {
            double u=Limit((Age-.22)/(duration-.26),0,1);
            X=launchX+(tapX-launchX)*u*u*(3-2*u);
            Y=launchY+(tapY-launchY)*u*(2-u);
        }
    }

    static class CalculatorPlay
    {
        const string Family="Microsoft.WindowsCalculator_8wekyb3d8bbwe";
        const string History="HistoryButton", Menu="TogglePaneButton";
        [StructLayout(LayoutKind.Sequential)] struct LastInput { public uint Size,Tick; }
        [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LastInput input);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll",CharSet=CharSet.Unicode)]
        static extern IntPtr FindWindowEx(IntPtr host,IntPtr after,string cls,string name);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out int pid);
        [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint access,bool inherit,int pid);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr process);
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
        static extern int GetPackageFamilyName(IntPtr process,ref int length,StringBuilder name);

        static volatile CalcButton offer;
        static volatile int generation;
        static volatile bool enabled=true;
        static int lastStart;
        static uint? lastInput;
        internal static bool Enabled {
            get { return enabled; }
            set { enabled=value; generation++; offer=null; }
        }
        internal static bool Allowed(string package,string id)
        {
            return package==Family && (id==History || id==Menu);
        }
        static string Package(int pid)
        {
            IntPtr process=OpenProcess(0x1000,false,pid);
            if(process==IntPtr.Zero) return null;
            try {
                int n=128;
                var name=new StringBuilder(n);
                return GetPackageFamilyName(process,ref n,name)==0?name.ToString():null;
            }
            finally { CloseHandle(process); }
        }
        internal static bool Idle(uint now,uint input)
        {
            uint idle=unchecked(now-input);
            return idle>=8000 && idle<60000;
        }
        static bool Quiet(IntPtr host,out uint tick)
        {
            var input=new LastInput{Size=8};
            bool ok=Enabled && GetForegroundWindow()==host && GetLastInputInfo(ref input);
            tick=input.Tick;
            return ok && Idle(unchecked((uint)Environment.TickCount),tick);
        }
        static AutomationElement Find(AutomationElement root,string id)
        {
            return root.FindFirst(TreeScope.Descendants,new PropertyCondition(AutomationElement.AutomationIdProperty,id));
        }
        static bool Showing(AutomationElement root,string id)
        {
            var el=Find(root,id);
            return el!=null && !el.Current.IsOffscreen;
        }
        // Runs on a background thread. The host can be ApplicationFrameHost,
        // so validate the package of the actual button's provider process.
        static CalcButton Identify(IntPtr host,AutomationElement root,out InvokePattern invoke)
        {
            invoke=null;
            IntPtr core=FindWindowEx(host,IntPtr.Zero,"Windows.UI.Core.CoreWindow",null);
            int pid;
            if(GetWindowThreadProcessId(core==IntPtr.Zero?host:core,out pid)==0) return null;
            string family=Package(pid);
            if(family!=Family) return null;
            var button=Find(root,History);
            if(button==null || button.Current.IsOffscreen) button=Find(root,Menu);
            if(button==null) return null;
            var c=button.Current;
            if(c.ProcessId!=pid || c.ControlType!=ControlType.Button || !c.IsEnabled || c.IsOffscreen ||
                !Allowed(family,c.AutomationId)) return null;
            if(Showing(root,"PaneRoot") || Showing(root,"HistoryFlyout") || Showing(root,"MenuItemsHost")) return null;
            var r=c.BoundingRectangle;
            if(r.IsEmpty || r.Width<12 || r.Height<12 || r.Width>240 || r.Height>180) return null;
            object pattern;
            if(!button.TryGetCurrentPattern(InvokePattern.Pattern,out pattern)) return null;
            invoke=(InvokePattern)pattern;
            return new CalcButton { Host=host, Pid=c.ProcessId, Id=c.AutomationId,
                Bounds=Rectangle.Round(new RectangleF((float)r.X,(float)r.Y,(float)r.Width,(float)r.Height)),
                Key=string.Join(".",button.GetRuntimeId()) };
        }
        static CalcButton Inspect(IntPtr host,AutomationElement root,out InvokePattern invoke)
        {
            invoke=null;
            uint input;
            if(!Quiet(host,out input)) return null;
            var b=Identify(host,root,out invoke);
            if(b==null) return null;
            b.Input=input;
            b.Generation=generation;
            b.Seen=Environment.TickCount;
            return b;
        }
        internal static void Observe(IntPtr host,AutomationElement root)
        {
            if(!Enabled || GetForegroundWindow()!=host) return;
            InvokePattern unused;
            offer=Inspect(host,root,out unused);
        }
        internal static bool Current(CalcButton b)
        {
            uint tick;
            return UiMap.Enabled && b!=null && b.Generation==generation && Quiet(b.Host,out tick) && b.Input==tick &&
                b.Clear(WindowMap.Snapshot);
        }
        // Called on the shared UI thread. One pet per idle period, team-wide cooldown.
        internal static void TryPlay(Pet pet)
        {
            var b=offer;
            int now=Environment.TickCount;
            if(b==null || unchecked(now-b.Seen)>1500 || lastInput==b.Input ||
                (lastInput.HasValue && unchecked((uint)(now-lastStart))<120000) || !Current(b)) return;
            if(!pet.JumpToButton(b)) return;
            lastStart=now;
            lastInput=b.Input;
            offer=null;
        }
        internal static void Press(CalcButton b)
        {
            int contact=Environment.TickCount;
            ThreadPool.QueueUserWorkItem(delegate {
                try
                {
                    if(!Current(b) || !WindowMap.Responding(b.Host,120)) return;
                    InvokePattern invoke;
                    var actual=Inspect(b.Host,AutomationElement.FromHandle(b.Host),out invoke);
                    if(!b.Matches(actual) || unchecked(Environment.TickCount-contact)>650 || !Current(b)) return;
                    invoke.Invoke();
                }
                catch(Exception) { } // Window disappeared, provider stalled or access denied. Never retry.
            });
        }
    }
}
