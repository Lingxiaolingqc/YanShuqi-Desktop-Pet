using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Windows;
[assembly:AssemblyTitle("颜书齐桌宠")]
[assembly:AssemblyProduct("颜书齐桌宠")]
[assembly:AssemblyDescription("石虎学长 · 非官方同人桌宠 · 本地 WPF 版")]
[assembly:AssemblyVersion("1.6.0.0")]
[assembly:AssemblyFileVersion("1.6.0.0")]
[assembly:InternalsVisibleTo("YanShuqi.WpfTests")]
namespace Shuqi {
    internal static class Program {
        [STAThread]
        public static int Main(string[] args) {
            bool check=args.Length==1 && args[0]=="--check";
            try {
                if(check) return CheckDrawings(new Art());
                bool first;
                using(var single=new Mutex(false,@"Local\YanShuqiPet_8534_D39D",out first)) {
                    if(!first) {
                        MessageBox.Show("桌宠已经在运行。可单击系统托盘里的头像找回。更新时请先右键退出旧版，再运行新版。","颜书齐桌宠");
                        return 0;
                    }
                    var app=new Application { ShutdownMode=ShutdownMode.OnMainWindowClose };
                    var settings=Options.Read(Options.FileName);
                    int status=app.Run(new PetWindow(new Art(),settings));
                    settings.Write(Options.FileName);
                    return status;
                }
            } catch(Exception e) {
                if(!check) MessageBox.Show("启动桌宠时遇到问题。\n"+e.Message,"颜书齐桌宠",MessageBoxButton.OK,MessageBoxImage.Warning);
                return 2;
            }
        }
        internal static int CheckDrawings(Art art) {
            var view=new PetImage();
            int total=0;
            var data=new byte[Art.W*Art.H*4];
            foreach(var suit in Costume.All) for(int row=0;row<=Motion.LastRow;row++) {
                for(int col=0;col<Art.Count(row);col++) {
                    view.Display(art.Frame(new Pose(row,col),suit),0);
                    var image=view.Snapshot(Art.W,Art.H);
                    image.CopyPixels(data,4*Art.W,0);
                    int used=0;
                    for(int i=3;i<data.Length;i+=4) if(data[i]>64) used++;
                    if(used<1000 || data[3]!=0 || data[data.Length-1]!=0) return 3;
                    total++;
                }
            }
            return total==Costume.All.Length*110?0:4;
        }
    }
}
