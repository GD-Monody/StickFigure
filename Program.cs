using System;
using System.Threading;
using System.Windows.Forms;

namespace LittleCoal
{
    static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            bool solo=Array.IndexOf(args,"--solo")>=0;
            using (Mutex mutex = new Mutex(false, solo ? @"Local\LittleCoal.StickFigure.1" : @"Local\StickFigure.Five.1"))
            {
                if (!mutex.WaitOne(0))
                {
                    MessageBox.Show(solo?"小炭已经在桌面上了。":"五色已经在桌面上了。双击任务栏托盘里的橙色圆环就能集合。","桌面火柴人");
                    return;
                }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                if(solo)
                {
                    using (var desktop = new Desktop()) Application.Run(desktop);
                }
                else
                {
                    Desktop[] team=new Desktop[5];
                    double dpi;
                    using(var screen=System.Drawing.Graphics.FromHwnd(IntPtr.Zero)) dpi=screen.DpiX/96.0;
                    var room=new Studio(Screen.PrimaryScreen.WorkingArea,dpi,Environment.TickCount);
                    using(var scene=new Backdrop(room))
                    using(var sofa=new SofaWindow(room,team))
                    {
                        scene.Show();
                        sofa.Show();
                        for(int i=0;i<team.Length;i++) team[i]=new Desktop(i,team,room);
                        using(var house=new HouseWindow(team,room))
                        try
                        {
                            for(int i=0;i<team.Length;i++) if(i!=2) team[i].Show();
                            if(Array.IndexOf(args,"--home")>=0) team[2].Shown+=delegate {house.Open();};
                            Application.Run(team[2]);
                        }
                        finally
                        {
                            foreach(Desktop d in team) if(!d.IsDisposed) d.Dispose();
                        }
                    }
                }
                mutex.ReleaseMutex();
            }
        }
    }
}
