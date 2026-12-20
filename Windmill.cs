using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace LittleCoal
{
    sealed partial class Plot
    {
        public const int MillStyle=7, MillColumns=20, MillRows=24;
        // Keep the existing building in place while its replacement is reserved.
        public int? PendingMillX;
        public bool IsMill { get { return Built.Count==0 ? Style==MillStyle : Built[0].Detail!='\0'; } }
        public bool NeedsTwoLots { get { return IsMill || PendingMillX.HasValue; } }

        // The supplied mill reference at full block size. Each row shows the
        // distant masonry, timber frame and foreground sails, from left to right.
        static readonly string[] mill={
            @"....xxxxxc.......... .................... ....................",
            @"....xxx..c..+....... .............r...... ....................",
            @"....x.../c\.|....... .............yyy.... ....................",
            @"....x...ccc.|....... .........O....rry... ....................",
            @"....x...ccc.|....... .........t.......... ....................",
            @"...bbb./cccc.../s=]. ...bbb...t..|....... ....................",
            @"....bbccciic..sssss. ...bbb..iti.|....... ......w.............",
            @"....bttiiittppps..!. ....b..tFtFtp..s.... .....www............",
            @"....bttiiittccpp..|. ....b..titit...s.... ......ww............",
            @".....bttiiittccts.|. .....btththt...s.... .......w............",
            @"/cc.llttiiiittts..!. ....l.tttittt...._p_ .......ww.....w.....",
            @"|.ccccttiiitttwt.... ...l..tttithtt...FLF ........w....www....",
            @"|.clclllliiitcll.... ...l..tttthhh...v^p^ ........w..wwww.....",
            @"..clcccccccccccc.... D..lcictttthccccv.^. .....wwwLwww........",
            @"....tiiiiiiiiiiit... ^...tiittiitiitiv... ..wwwww.w...........",
            @"....tiiiiiiiiiiit... ....tiittiitiiti.... .www....w...........",
            @"....tiiiiiiiiiiit... ....tiittiitiiti.... ..w.....ww..........",
            @"....hhhhhhhhhhhhh... ..v.hhhOhhhOhhhhh... .........w..........",
            @"......tiiiiit..[.... ..v.v.ttiiitt...v... .........ww.........",
            @"......tiiiiit.[..... ....v.ttiittt...v... .........www........",
            @"......ttttttt[...... ....v.hOhhhOh...v... ..........w.........",
            @".......sssss........ .........z.......... ....................",
            @"....../sssss\....... .........z.......... ....................",
            @"...../sssssss\...... .........z.......... ....................",
        };
        static Block Material(char code)
        {
            switch(code)
            {
                case 't': case 'h': return Block.Timber;
                case 'O': return Block.TimberTop;
                case 'x': return Block.Web;
                case 'b': return Block.Brick;
                case 'c': case '!': return Block.Stone;
                case 's': case 'z': case '/': case '\\': case '=': case ']': return Block.StoneBricks;
                case 'w': return Block.WhiteWool;
                case 'y': return Block.YellowWool;
                case 'r': return Block.RedWool;
                case 'l': return Block.OakLeaves;
                case 'v': return Block.Vines;
                case 'D': return Block.Shutter;
                case 'L': return Block.LitLamp;
                case 'i': return Block.Iron;
                case '^': case '_': return Block.Jungle;
                case 'p': case 'F': case '+': case '|': case '[': return Block.Plank;
                default: throw new ArgumentOutOfRangeException("code");
            }
        }
        void DesignMill()
        {
            Pending=Front;
            for(int layer=Back;layer<=Front;layer++)
                for(int y=0;y<MillRows;y++)
                    for(int x=0;x<MillColumns;x++)
                    {
                        char code=mill[MillRows-1-y][(layer+1)*(MillColumns+1)+x];
                        if(code=='.') continue;
                        Plan.Enqueue(new Piece(x,y,layer,Material(code)){Detail=code});
                    }
        }
    }

    static class MillArt
    {
        // Clip the original textures on the 16-pixel block grid for stairs,
        // half slabs, fence rails and hanging lamp supports.
        public static void Draw(Graphics g,Piece b,int x,int y,int size,double light)
        {
            char c=b.Detail;
            var state=g.Save();
            g.TranslateTransform(x,y);
            if(c=='h') { g.TranslateTransform(size,0); g.RotateTransform(90); }
            int half=size/2, side=Math.Max(1,size/4);
            switch(c)
            {
                case '/': case '\\': case '[':
                    using(var region=new Region(new Rectangle(0,half,size,size-half)))
                    {
                        region.Union(new Rectangle(c=='\\'?0:half,0,c=='\\'?half:size-half,half));
                        g.SetClip(region,CombineMode.Intersect);
                    }
                    break;
                case 'F': case '+':
                    using(var region=new Region(new Rectangle(half-side/2,0,side,size)))
                    {
                        region.Union(new Rectangle(0,side/2,size,Math.Max(1,side/2)));
                        region.Union(new Rectangle(0,half,size,Math.Max(1,side/2)));
                        g.SetClip(region,CombineMode.Intersect);
                    }
                    break;
                case '|': case '!':
                    g.SetClip(new Rectangle(half-side/2,0,side,size),CombineMode.Intersect); break;
                case '=': case '^':
                    g.SetClip(new Rectangle(0,0,size,half),CombineMode.Intersect); break;
                case ']': case '_':
                    g.SetClip(new Rectangle(0,half,size,size-half),CombineMode.Intersect); break;
            }
            if(c=='v' || c=='l' || c=='x')
            {
                var matrix=new ColorMatrix();
                if(c!='x') { matrix.Matrix00=.34f; matrix.Matrix11=.88f; matrix.Matrix22=.18f; }
                using(var attrs=new ImageAttributes())
                {
                    attrs.SetColorMatrix(matrix);
                    Bitmap tex=MinecraftArt.Get(b.Tile);
                    g.InterpolationMode=InterpolationMode.NearestNeighbor;
                    g.PixelOffsetMode=PixelOffsetMode.Half;
                    g.DrawImage(tex,new Rectangle(0,0,size,size),0,0,tex.Width,tex.Height,GraphicsUnit.Pixel,attrs);
                }
            }
            else
            {
                if(c=='z') light=.34;
                else if(c=='L' || c=='D') light=1;
                else light=Math.Max(.82,light);
                Decor.Lit(g,b.Tile,0,0,size,light);
            }
            g.Restore(state);
        }
    }
}
