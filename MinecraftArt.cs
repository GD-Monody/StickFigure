using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.IO.Compression;

namespace LittleCoal
{
    // Read only PNG entries from a local Java Edition installation, never load
    // game code. Detach the bitmaps before closing the archive and its streams.
    static class MinecraftArt
    {
        internal static readonly Dictionary<Block,string> Paths=new Dictionary<Block,string> {
            {Block.Dirt,"block/dirt"}, {Block.Grass,"block/grass_block_side"},
            {Block.Stone,"block/cobblestone"}, {Block.Timber,"block/oak_log"},
            {Block.Plank,"block/oak_planks"}, {Block.Glass,"block/glass"},
            {Block.Roof,"block/spruce_planks"}, {Block.Brick,"block/bricks"},
            {Block.Leaf,"block/flowering_azalea_leaves"}, {Block.Lamp,"block/glowstone"},
            {Block.Door,"block/oak_door_bottom"}, {Block.DoorTop,"block/oak_door_top"},
            {Block.Gem,"block/diamond_ore"}, {Block.Pick,"item/diamond_pickaxe"},
            {Block.Book,"item/book"}, {Block.NetherWart,"item/nether_wart"},
            {Block.Cookie,"item/cookie"},
            {Block.Bench,"block/crafting_table_front"}, {Block.Furnace,"block/furnace_front"},
            {Block.Shelf,"block/bookshelf"}, {Block.Apple,"item/apple"},
            {Block.GrassTop,"block/grass_block_top"}, {Block.TimberTop,"block/oak_log_top"},
            {Block.WhiteWool,"block/white_wool"}, {Block.WhiteTerracotta,"block/white_terracotta"},
            {Block.StrippedOak,"block/stripped_oak_log"}, {Block.DarkOak,"block/dark_oak_planks"},
            {Block.DarkOakLog,"block/dark_oak_log"}, {Block.Birch,"block/birch_planks"},
            {Block.Iron,"block/iron_block"}, {Block.StoneBricks,"block/stone_bricks"},
            {Block.RedWool,"block/red_wool"}, {Block.YellowWool,"block/yellow_wool"},
            {Block.LitLamp,"block/redstone_lamp_on"}, {Block.Web,"block/cobweb"},
            {Block.Vines,"block/vine"}, {Block.OakLeaves,"block/oak_leaves"},
            {Block.Shutter,"block/oak_trapdoor"}, {Block.Jungle,"block/jungle_planks"}
        };
        static readonly Dictionary<Block,Bitmap> cache=new Dictionary<Block,Bitmap>();
        public static readonly string Source;
        public static bool Ready {get{return Source!=null;}}
        public static Bitmap Get(Block tile) { return cache[tile]; }
        // The entity atlas is rectangular. Keep it separate from the square
        // block cache so a missing optional sprite cannot disable construction.
        internal static Bitmap Minecart, Rail, CartItem, NoteBlock, LampOff;
        internal static Bitmap Pig, Cat, Carrot, Fish, Heart, Note, Bubble, Brush, BrewingStand, Potion, Lever, Dust;
        static Bitmap Sprite(ZipArchive jar,string path,int width=16,int height=16)
        {
            try
            {
                var entry=jar.GetEntry("assets/minecraft/textures/"+path+".png");
                if(entry==null || entry.Length>1024*1024) return null;
                using(var input=entry.Open())
                using(var raw=new Bitmap(input))
                    return raw.Width==width && raw.Height==height ? new Bitmap(raw) : null;
            }
            catch(ArgumentException) {return null;}
            catch(InvalidDataException) {return null;}
            catch(IOException) {return null;}
        }

        static MinecraftArt()
        {
            string root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),".minecraft","versions");
            try
            {
                if(!Directory.Exists(root)) return;
                var dirs=new List<string>{Path.Combine(root,"26.2")};
                foreach(string dir in Directory.GetDirectories(root))
                    if(!dirs.Contains(dir)) dirs.Add(dir);
                foreach(string dir in dirs)
                {
                    string file=Path.Combine(dir,Path.GetFileName(dir)+".jar");
                    if(File.Exists(file) && TryRead(file)) {Source=file;return;}
                }
            }
            catch(IOException) {}
            catch(UnauthorizedAccessException) {}
        }

        static bool TryRead(string file)
        {
            try
            {
                using(var stream=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.ReadWrite | FileShare.Delete))
                using(var jar=new ZipArchive(stream,ZipArchiveMode.Read))
                {
                    foreach(var pair in Paths)
                    {
                        var entry=jar.GetEntry("assets/minecraft/textures/"+pair.Value+".png");
                        if(entry==null || entry.Length>1024*1024) return false;
                        using(var input=entry.Open())
                        using(var data=new MemoryStream())
                        {
                            input.CopyTo(data);
                            data.Position=0;
                            using(var raw=new Bitmap(data))
                            {
                                if(raw.Width!=raw.Height || raw.Width>256) return false;
                                // A detached ARGB bitmap supports 1:1 rotations of
                                // indexed logs and preserves RGB even at zero alpha.
                                var copy=new Bitmap(raw.Width,raw.Height);
                                cache.Add(pair.Key,copy);
                                for(int y=0;y<raw.Height;y++)
                                    for(int x=0;x<raw.Width;x++) copy.SetPixel(x,y,raw.GetPixel(x,y));
                            }
                        }
                    }
                    Minecart=Sprite(jar,"entity/minecart/minecart",64,32) ?? Sprite(jar,"entity/minecart",64,32);
                    Rail=Sprite(jar,"block/rail");
                    CartItem=Sprite(jar,"item/minecart");
                    NoteBlock=Sprite(jar,"block/note_block");
                    LampOff=Sprite(jar,"block/redstone_lamp");
                    Pig=Sprite(jar,"entity/pig/pig_temperate",64,64) ?? Sprite(jar,"entity/pig/pig",64,32);
                    Cat=Sprite(jar,"entity/cat/cat_tabby",64,32) ?? Sprite(jar,"entity/cat/tabby",64,32);
                    Carrot=Sprite(jar,"item/carrot");
                    Fish=Sprite(jar,"item/cod");
                    Heart=Sprite(jar,"particle/heart",8,8);
                    Note=Sprite(jar,"particle/note",8,8);
                    Bubble=Sprite(jar,"particle/bubble",8,8);
                    Brush=Sprite(jar,"item/brush");
                    BrewingStand=Sprite(jar,"block/brewing_stand");
                    Potion=Sprite(jar,"item/potion");
                    Lever=Sprite(jar,"block/lever");
                    Dust=Sprite(jar,"block/redstone_dust_line0");
                }
                return true;
            }
            catch(IOException) {}
            catch(UnauthorizedAccessException) {}
            catch(InvalidDataException) {}
            catch(ArgumentException) {}
            finally
            {
                if(cache.Count!=Paths.Count)
                {
                    foreach(var img in cache.Values) img.Dispose();
                    cache.Clear();
                }
            }
            return false;
        }
    }
}
