using System;
using System.Drawing;
using System.IO;
using System.Text;

namespace Shuqi {
    internal sealed class Options {
        internal static readonly int[] Available={60,75,100,125,150,200};
        internal bool Relaxed=false, Top=true, Follow=true, Perform=true, Wander=true, Gentle=false;
        internal int Zoom=100;
        internal Point? Location;
        internal static string FileName {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"YanShuqiPet","settings.ini"); }
        }
        internal static Options Read(string path) {
            Options o=new Options();
            try {
                if(!File.Exists(path) || new FileInfo(path).Length>4096) return o;
                foreach (string line in File.ReadAllLines(path,Encoding.UTF8)) {
                    string[] p=line.Split('=');
                    if(p.Length!=2) continue;
                    if(p[0]=="place") {
                        int x,y; string[] loc=p[1].Split(',');
                        if(loc.Length==2 && int.TryParse(loc[0],out x) && int.TryParse(loc[1],out y) &&
                            x>=-100000 && x<=100000 && y>=-100000 && y<=100000) o.Location=new Point(x,y);
                    } else if (p[0]=="size") {
                        int value;
                        if(int.TryParse(p[1],out value) && Array.IndexOf(Available,value)>=0) o.Zoom=value;
                    } else if(p[1]=="0" || p[1]=="1") {
                        bool b=p[1]=="1";
                        switch(p[0]) {
                            case "relaxed": o.Relaxed=b; break;
                            case "top": o.Top=b; break;
                            case "follow": o.Follow=b; break;
                            case "perform": o.Perform=b; break;
                            case "wander": o.Wander=b; break;
                            case "gentle": o.Gentle=b; break;
                        }
                    }
                }
            } catch(IOException) { } catch(UnauthorizedAccessException) { } catch(System.Security.SecurityException) { }
            return o;
        }
        internal void Write(string path) {
            try {
                string[] data={
                    "size="+Zoom, "relaxed="+(Relaxed?1:0), "top="+(Top?1:0),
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
