using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Shuqi {
    // Every drawing is an intact alpha sprite. No native drawing handles or screen reads.
    internal sealed class Art {
        internal const int W=192,H=208;
        internal const int ClickColumns=10;
        private readonly BitmapSource[,,] frames=new BitmapSource[Costume.All.Length,Motion.LastRow+1,ClickColumns];
        private readonly int[,,] tops=new int[Costume.All.Length,Motion.LastRow+1,ClickColumns];
        private readonly int[,] footGaps=new int[Costume.All.Length,6];
        internal static int Count(int row) {
            if(row==Motion.WristRow) return 4;
            if(row>=Motion.HugRow) return Motion.Timing(row).Length;
            if(row==Motion.TransferRow) return 1;
            if(row==Motion.PickupRow) return Motion.PickupTimes.Length;
            return row>=9?8:row==0?7:Motion.Times[row].Length;
        }
        // Chin and waistband, measured in the 192 x 208 artwork, before DPI scaling.
        // In flight, in profile and when looking down these lines move with him.
        private static readonly int[] JumpChin={116,104,84,96,114};
        private static readonly int[] JumpWaist={163,149,125,142,162};
        private static readonly int[] RunWaist={139,147,145,137,138,148,146,137};
        private static readonly int[] LookChin={110,110,110,110,109,110,113,117,112,115,114,113,111,110,109,108};
        internal static TapZone Zone(Pose pose,int y,int height) {
            int chin=108,waist=157;
            int r=pose.Row,c=pose.Col;
            if(r==1 || r==2) { chin=RunWaist[c]-45;waist=RunWaist[c]; }
            else if(r==4) { chin=JumpChin[c];waist=JumpWaist[c]; }
            else if(r==9 || r==10) { chin=LookChin[(r-9)*8+c]; }
            else if(r==3 || r==6 || r==8) { chin=103;waist=154; }
            else if(r==Motion.PickupRow) { chin=95;waist=145; }
            long row=(long)y*H;
            return row<(long)chin*height?TapZone.Head:row<(long)waist*height?TapZone.Chest:TapZone.Lower;
        }
        private static BitmapSource Sheet(string name,int w,int h) {
            using(Stream data=typeof(Art).Assembly.GetManifestResourceStream(name)) {
                if(data==null) throw new InvalidDataException("缺少内置画面 "+name);
                var png=new PngBitmapDecoder(data,BitmapCreateOptions.PreservePixelFormat |
                    BitmapCreateOptions.IgnoreColorProfile,BitmapCacheOption.OnLoad);
                BitmapSource source=png.Frames[0];
                if(source.PixelWidth!=w || source.PixelHeight!=h) throw new InvalidDataException(name);
                if(source.Format!=PixelFormats.Bgra32)
                    source=new FormatConvertedBitmap(source,PixelFormats.Bgra32,null,0);
                source.Freeze();
                return source;
            }
        }
        internal Art() {
            var mid=Sheet("transfer.png",Costume.All.Length*W,H);
            var clicks=Sheet("clicks.png",ClickColumns*W,Costume.All.Length*Motion.ReactionTimes.Length*H);
            byte[] bytes=new byte[4*W*H];
            foreach(var suit in Costume.All) {
                int v=suit.Index;
                string kind=suit.Key;
                var main=Sheet(kind+".png",8*W,11*H);
                var held=Sheet("pickup-"+kind+".png",6*W,H);
                for(int row=0;row<=Motion.LastRow;row++) for(int col=0;col<Count(row);col++) {
                    bool transfer=row==Motion.TransferRow, hanging=row==Motion.PickupRow;
                    bool reaction=row>=Motion.HugRow;
                    BitmapSource owner=reaction?clicks:transfer?mid:hanging?held:main;
                    int sourceRow=reaction?v*Motion.ReactionTimes.Length+row-Motion.HugRow:row>10?0:row;
                    Int32Rect rect=new Int32Rect((transfer?v:col)*W,sourceRow*H,W,H);
                    var cut=new CroppedBitmap(owner,rect);
                    cut.CopyPixels(bytes,4*W,0);
                    int first=0,last=W*H-1;
                    while(first<=last && bytes[4*first+3]<=64) first++;
                    while(last>=first && bytes[4*last+3]<=64) last--;
                    if(first>last || first/W<2 || last/W>H-3) throw new InvalidDataException("画格边距不足。");
                    tops[v,row,col]=first/W;
                    if(hanging) {
                        footGaps[v,col]=201-(last/W+1);
                        if(footGaps[v,col]<1 || footGaps[v,col]>16) throw new InvalidDataException("悬空位置异常。");
                    }
                    if(transfer && last/W+1!=201) throw new InvalidDataException("抬脚落点异常。");
                    if(reaction && last/W+1!=201) throw new InvalidDataException("点击动作落点异常。");
                    // The source cell is sampled once, independently of the rest of the atlas.
                    var frame=BitmapSource.Create(W,H,96,96,PixelFormats.Bgra32,null,bytes,W*4);
                    frame.Freeze();
                    frames[v,row,col]=frame;
                }
            }
        }
        internal BitmapSource Frame(Pose pose,Costume suit) { return frames[suit.Index,pose.Row,pose.Col]; }
        internal Pose Transition(Pose pose,Pose origin,Costume suit,double ground,int height,out int offset) {
            offset=0;
            if(pose.Row!=Motion.PickupRow || ground<=0) return pose;
            int v=suit.Index;
            if(origin.Row!=0 && origin.Row!=9 && origin.Row!=10) {
                offset=(int)Math.Round(ground*footGaps[v,pose.Col]*height/H);
                return pose;
            }
            int from=tops[v,origin.Row,origin.Col], to=tops[v,pose.Row,pose.Col], mid=tops[v,Motion.TransferRow,0];
            double top=to+(from-to)*ground;
            Pose next;
            double shift;
            if(ground>.74) {
                next=origin;
                int lift=Math.Max(1,from-mid-3);
                shift=-Math.Min(lift,(1-ground)*Math.Max(from-to,lift/.26));
            } else if(ground>.29) {
                next=new Pose(Motion.TransferRow,0);
                shift=Math.Min(top-mid,0);
            } else {
                next=pose;
                shift=Math.Min(top-to,footGaps[v,pose.Col]);
            }
            offset=(int)Math.Round(shift*height/H);
            return next;
        }
    }

    // Used unchanged in the transparent desktop window and the offscreen renderer.
    internal sealed class PetImage : System.Windows.Controls.Grid {
        private readonly System.Windows.Controls.Image sprite=new System.Windows.Controls.Image();
        private readonly TranslateTransform raise=new TranslateTransform();
        internal PetImage() {
            ClipToBounds=true;
            UseLayoutRounding=true; SnapsToDevicePixels=true;
            Background=Brushes.Transparent;
            sprite.Stretch=Stretch.Fill;
            sprite.SnapsToDevicePixels=true;
            sprite.RenderTransform=raise;
            RenderOptions.SetBitmapScalingMode(sprite,BitmapScalingMode.HighQuality);
            Children.Add(sprite);
        }
        internal void Display(BitmapSource frame,double offset) {
            if(!Object.ReferenceEquals(sprite.Source,frame)) sprite.Source=frame;
            if(raise.Y!=offset) raise.Y=offset;
        }
        internal RenderTargetBitmap Snapshot(int w,int h) {
            Width=w; Height=h;
            var sz=new System.Windows.Size(w,h);
            Measure(sz);Arrange(new Rect(sz));UpdateLayout();
            var bmp=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);
            bmp.Render(this);
            return bmp;
        }
    }
}
