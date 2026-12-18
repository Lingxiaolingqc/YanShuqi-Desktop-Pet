using System;
using System.Drawing;
using System.IO;
using System.Text;

namespace Shuqi {
    // Keys are durable settings and resource names. Index is only for the in-memory artwork.
    internal sealed class Costume {
        internal readonly string Key, Title;
        internal readonly int Index;
        private Costume(string key,string title,int index) {
            Key=key; Title=title; Index=index;
        }
        internal static readonly Costume Red=new Costume("red","红衣运动装",0);
        internal static readonly Costume Relaxed=new Costume("relaxed","放松装 · 白短裤",1);
        internal static readonly Costume Shihu=new Costume("shihu","石虎版",2);
        internal static readonly Costume[] All={Red,Relaxed,Shihu};
        internal static Costume Find(string key) {
            foreach(var item in All) if(item.Key==key) return item;
            return null;
        }
    }

    internal sealed class Options {
        internal static readonly int[] Available={60,75,100,125,150,200};
        internal Costume Suit=Costume.Red;
        internal bool Top=true, Follow=true, Perform=true, Wander=true, Gentle=false;
        internal int Zoom=100;
        internal Point? Location;
        internal static string FileName {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"YanShuqiPet","settings.ini"); }
        }
        internal static Options Read(string path) {
            Options o=new Options();
            Costume explicitChoice=null;
            try {
                if(!File.Exists(path) || new FileInfo(path).Length>4096) return o;
                foreach (string line in File.ReadAllLines(path,Encoding.UTF8)) {
                    string[] p=line.Split('=');
                    if(p.Length!=2) continue;
                    if(p[0]=="outfit") {
                        explicitChoice=Costume.Find(p[1]) ?? explicitChoice;
                    } else if(p[0]=="place") {
                        int x,y; string[] loc=p[1].Split(',');
                        if(loc.Length==2 && int.TryParse(loc[0],out x) && int.TryParse(loc[1],out y) &&
                            x>=-100000 && x<=100000 && y>=-100000 && y<=100000) o.Location=new Point(x,y);
                    } else if (p[0]=="size") {
                        int value;
                        if(int.TryParse(p[1],out value) && Array.IndexOf(Available,value)>=0) o.Zoom=value;
                    } else if(p[1]=="0" || p[1]=="1") {
                        bool b=p[1]=="1";
                        switch(p[0]) {
                            case "relaxed": o.Suit=b?Costume.Relaxed:Costume.Red; break;
                            case "top": o.Top=b; break;
                            case "follow": o.Follow=b; break;
                            case "perform": o.Perform=b; break;
                            case "wander": o.Wander=b; break;
                            case "gentle": o.Gentle=b; break;
                        }
                    }
                }
            } catch(IOException) { } catch(UnauthorizedAccessException) { } catch(System.Security.SecurityException) { }
            // The modern key wins regardless of order. Unknown keys leave the old preference intact.
            if(explicitChoice!=null) o.Suit=explicitChoice;
            return o;
        }
        internal void Write(string path) {
            try {
                string[] data={
                    "size="+Zoom, "outfit="+Suit.Key, "relaxed="+(Suit==Costume.Relaxed?1:0), "top="+(Top?1:0),
                    "follow="+(Follow?1:0), "perform="+(Perform?1:0), "wander="+(Wander?1:0),
                    "gentle="+(Gentle?1:0),
                    Location.HasValue?"place="+Location.Value.X+","+Location.Value.Y:""
                };
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllLines(path,data,new UTF8Encoding(false));
            } catch(IOException) { } catch(UnauthorizedAccessException) { } catch(System.Security.SecurityException) { }
        }
    }
}
