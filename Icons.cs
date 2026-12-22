using System;
using System.Collections.Generic;
using System.Drawing;
using Microsoft.Win32;

namespace LittleCoal
{
    // 桌面图标的位置不由 UIA 暴露：桌面的 ListView 在本机不返回任何图标项。
    // 资源管理器把每个图标的网格行列写在 HKCU\...\Explorer\Bags\1\Desktop 的
    // IconLayouts 值里：结尾是 图标数 条 10 字节记录，每条含 列号/行号 两种编码。
    // 编码通过 STORED_SEQUENCE 还原为 0 基行列；像素坐标按当前屏幕 DPI 换算。
    static class DesktopIconsMap
    {
        public static readonly IntPtr IconLayerId=new IntPtr(0x1C01);
        const string KeyPath=@"Software\Microsoft\Windows\Shell\Bags\1\Desktop";

        static readonly double[] BaseCols = new double[0];

        static Dictionary<int,int> TokenMap()
        {
            var map=new Dictionary<int,int>();
            map[0]=1; map[16256]=2;
            int token=16256;
            for(int i=3;i<5000;i++)
            {
                int shift=7-Convert.ToString(i-2,2).Length+1;
                if(shift<0) break;
                token+=1<<shift;
                if(token>65535) break;
                map[token]=i;
            }
            return map;
        }

        static byte[] Blob()
        {
            try
            {
                using(RegistryKey key=Registry.CurrentUser.OpenSubKey(KeyPath))
                {
                    if(key==null) return null;
                    return key.GetValue("IconLayouts") as byte[];
                }
            }
            catch { return null; }
        }

        public static Ledge[] FromBlob(byte[] blob,Rectangle area,double scale)
        {
            var list=new List<Ledge>();
            if(blob==null || blob.Length<32) return list.ToArray();
            int count=BitConverter.ToInt32(blob,0x18);
            if(count<=0 || count>500 || blob.Length<count*10) return list.ToArray();
            Dictionary<int,int> map=TokenMap();
            int start=blob.Length-count*10;
            for(int k=0;k<count;k++)
            {
                int off=start+k*10;
                int colTok=BitConverter.ToUInt16(blob,off+2);
                int rowTok=BitConverter.ToUInt16(blob,off+6);
                int col,row;
                if(!map.TryGetValue(colTok,out col)) continue;
                if(!map.TryGetValue(rowTok,out row)) continue;
                col--; row--;
                // 2560x1600 @150% 的实测：首列中心 x=57、列距 115.5；首行中心 y=41、
                // 行距 147.2；图标上沿比中心高 26 物理像素。换算回 96 DPI 基值。
                double cx=(38.0+col*77.0)*scale;
                double cy=(27.33+row*98.13)*scale;
                double top=(10.0+row*98.13)*scale;
                if(cx<area.Left || cx>area.Right || cy<area.Top || cy>area.Bottom) continue;
                // 与窗口控件同样的头部空间要求：贴屏幕顶端的首行图标会把人画出屏幕，不能站。
                if(top<area.Top+108*scale || top>area.Bottom-20*scale) continue;
                int l=(int)Math.Round(cx-30*scale), r=(int)Math.Round(cx+30*scale), t=(int)Math.Round(top);
                // Wall 高度只有 1：图标不作为可攀爬的竖墙，只能从上方落脚。
                list.Add(new Ledge(IconLayerId,area,l,r,t,"icon:"+col+":"+row,new Rectangle(l,t,r-l,1)));
            }
            return list.ToArray();
        }

        public static Ledge[] Ledges(Rectangle area,double scale)
        {
            return FromBlob(Blob(),area,scale);
        }
    }
}
