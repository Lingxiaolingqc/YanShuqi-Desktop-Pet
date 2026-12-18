using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Forms=System.Windows.Forms;
using D=System.Drawing;
namespace Shuqi {
    internal sealed partial class PetWindow : Window {
        internal readonly Companion Pet;
        internal readonly PetImage CanvasPet=new PetImage();
        private readonly Stopwatch clock=new Stopwatch();
        private readonly DispatcherTimer ticker=new DispatcherTimer(DispatcherPriority.Normal);
        private Forms.NotifyIcon tray;
        private D.Icon trayImage;
        private bool menu,rest,started;
        private double dpi=1;
        private long Now { get { return clock.ElapsedMilliseconds; } }
        internal PetWindow(Art art,Options options) {
            Pet=new Companion(art,options);
            Title="颜书齐桌宠";
            Icon=art.Frame(new Pose(0,0),options.Suit);
            WindowStyle=WindowStyle.None;
            AllowsTransparency=true;
            Background=Brushes.Transparent;
            ResizeMode=ResizeMode.NoResize;
            ShowActivated=false;
            ShowInTaskbar=false;
            WindowStartupLocation=WindowStartupLocation.Manual;
            Width=Art.W; Height=Art.H;
            UseLayoutRounding=true;
            Topmost=options.Top;
            Content=CanvasPet;
            Cursor=Cursors.Hand;
            BuildMenu();
            SourceInitialized+=delegate {
                var source=PresentationSource.FromVisual(this);
                if(source!=null && source.CompositionTarget!=null)
                    dpi=source.CompositionTarget.TransformToDevice.M11;
                Place(Pet.Config.Location,false);
                Pet.Play(3,0);
                started=true;
                SystemParameters.StaticPropertyChanged+=NewDesktop;
                RefreshPet(); Schedule();
            };
            Loaded+=delegate { if(tray==null) SetupTray(); };
            Closed+=delegate {
                ticker.Stop(); clock.Stop();
                if(started) {
                    SystemParameters.StaticPropertyChanged-=NewDesktop;
                    Pet.Config.Location=Pet.Animator.Position;
                }
                if(tray!=null) {
                    tray.Visible=false;
                    if(tray.ContextMenuStrip!=null) tray.ContextMenuStrip.Dispose();
                    tray.Dispose();
                }
                if(trayImage!=null) trayImage.Dispose();
            };
            ticker.Tick+=delegate { RefreshPet(); Schedule(); };
        }
        private void NewDesktop(object sender,System.ComponentModel.PropertyChangedEventArgs e) {
            if(e.PropertyName=="WorkArea" && !Pet.Pressed && started)
                Place(Pet.Animator.Position,false);
        }
        private void Place(D.Point? point,bool align) {
            Forms.Screen screen=point.HasValue?Forms.Screen.FromPoint(point.Value):Forms.Screen.PrimaryScreen;
            Pet.Place(point,screen.WorkingArea,dpi,Now,align);
            Width=Pet.Animator.Size.Width/dpi;
            Height=Pet.Animator.Size.Height/dpi;
            RefreshPet();
        }
        private void RefreshPet() {
            if(Pet.Animator.Size.Width==0) return;
            Pet.Update(Now,Pet.Config.Follow?Forms.Cursor.Position:D.Point.Empty);
            double x=Pet.Animator.Position.X/dpi,y=Pet.Animator.Position.Y/dpi;
            if(Left!=x) Left=x;
            if(Top!=y) Top=y;
            Pet.Paint(CanvasPet,dpi);
        }
        private void Schedule() {
            if(!started) return;
            if(rest || menu || Pet.Paused) { ticker.Stop();clock.Stop();return; }
            if(!clock.IsRunning) clock.Start();
            bool ease=Pet.Lowering || (Pet.Dragging && Now-Pet.LiftStart<Motion.LiftMs);
            bool gesture=Pet.Animator.State>=Motion.HugRow || Pet.Animator.State==3;
            int ms=ease||Pet.Animator.Walking||gesture?16:Pet.Pressed?27:Pet.Animator.Follow?34:50;
            if(ticker.Interval.TotalMilliseconds!=ms) ticker.Interval=TimeSpan.FromMilliseconds(ms);
            if(!ticker.IsEnabled) ticker.Start();
        }
        private D.Point OnScreen(MouseEventArgs e) {
            Point p=PointToScreen(e.GetPosition(this));
            return new D.Point((int)Math.Round(p.X),(int)Math.Round(p.Y));
        }
        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e) {
            base.OnMouseLeftButtonDown(e);
            if(!CaptureMouse()) return;
            Pet.Press(OnScreen(e),e.ClickCount,Now);
            Schedule(); e.Handled=true;
        }
        protected override void OnMouseMove(MouseEventArgs e) {
            base.OnMouseMove(e);
            if(!Pet.Pressed) return;
            var p=OnScreen(e);
            Pet.Move(p,Forms.Screen.FromPoint(p).WorkingArea,Now);
            RefreshPet(); Schedule();
        }
        private void EndPress(bool cancelled) {
            if(!Pet.Pressed) return;
            Pet.Release(Now,cancelled);
            if(IsMouseCaptured) ReleaseMouseCapture();
            RefreshPet(); Schedule();
        }
        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e) {
            base.OnMouseLeftButtonUp(e); EndPress(false); e.Handled=true;
        }
        protected override void OnLostMouseCapture(MouseEventArgs e) {
            base.OnLostMouseCapture(e); EndPress(true);
        }
        internal Forms.ToolStripMenuItem TrayOutfits() {
            var suits=new Forms.ToolStripMenuItem("切换造型");
            foreach(var entry in Costume.All) {
                Costume suit=entry;
                var option=new Forms.ToolStripMenuItem(suit.Title);
                option.Click+=delegate { Outfit(suit);ShowPet(); };
                suits.DropDownItems.Add(option);
            }
            suits.DropDownOpening+=delegate {
                foreach(var suit in Costume.All)
                    ((Forms.ToolStripMenuItem)suits.DropDownItems[suit.Index]).Checked=(Pet.Config.Suit==suit);
            };
            return suits;
        }
        private void SetupTray() {
            trayImage=D.Icon.ExtractAssociatedIcon(typeof(PetWindow).Assembly.Location);
            if(trayImage==null) { ShowInTaskbar=true; return; }
            var items=new Forms.ContextMenuStrip();
            items.Items.Add("显示桌宠",null,delegate { ShowPet(); });
            items.Items.Add(TrayOutfits());
            items.Items.Add("回到主屏右下角",null,delegate { Place(null,false);ShowPet(); });
            items.Items.Add(new Forms.ToolStripSeparator());
            items.Items.Add("退出桌宠",null,delegate { Close(); });
            tray=new Forms.NotifyIcon { Text="颜书齐  ·  右键打开菜单",Icon=trayImage,ContextMenuStrip=items };
            tray.MouseClick+=delegate(object sender,Forms.MouseEventArgs e) {
                if(e.Button==Forms.MouseButtons.Left) ShowPet();
            };
            tray.Visible=true;
        }
        private void HidePet() {
            if(tray==null) { WindowState=WindowState.Minimized;return; }
            rest=true; Hide();
            tray.Text="颜书齐  ·  单击回来"; Schedule();
        }
        private void ShowPet() {
            rest=false;
            if(!IsVisible) Show();
            if(tray!=null) tray.Text="颜书齐  ·  右键打开菜单";
            RefreshPet(); Schedule();
        }
    }
}
