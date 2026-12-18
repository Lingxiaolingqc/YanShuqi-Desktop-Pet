// Read-only/offscreen regression suite. No OS input injection or live settings.
using System;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Drawing;
using System.Collections.Generic;
using System.IO;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Colors=System.Windows.Media.PixelFormats;
using Shuqi;
internal static class Tests {
    private static int checks;
    private static readonly Rectangle desk=new Rectangle(0,0,1920,1080);
    private static readonly Point home=new Point(621,330);
    private static readonly Point grip=new Point(720,396);
    private static Art art;
    private static void Check(bool ok,string item) {
        ++checks;
        if(!ok) throw new InvalidDataException("Check failed: "+item);
    }
    private static string Hash(Stream s) {
        using(s) using(var algo=SHA256.Create()) return BitConverter.ToString(algo.ComputeHash(s)).Replace("-","").ToLowerInvariant();
    }
    private static string HashFile(string p) { return Hash(File.OpenRead(p)); }
    private static void MathTests() {
        int heldAt=0;
        for(int i=0;i<Motion.PickupTimes.Length;i++) {
            int delay=Motion.PickupTimes[i];
            Check(Motion.Carried(heldAt).Equals(new Pose(11,i)),"pickup pose "+i);
            Check(Motion.Carried(heldAt+delay-1).Equals(new Pose(11,i)),"pickup hold duration "+i);
            heldAt+=delay;
        }
        Check(Motion.Carried(heldAt).Equals(new Pose(11,0)) && heldAt==2140,"pickup wraps");
        Check(Motion.GroundFraction(0,false)==1 && Motion.GroundFraction(Motion.LiftMs,false)==0,"lift curve");
        Check(Motion.GroundFraction(0,true)==0 && Motion.GroundFraction(Motion.SettleMs,true)==1,"landing curve");
        for(int ms=1;ms<=Motion.SettleMs;ms++) {
            Check(Motion.GroundFraction(ms,true)>=Motion.GroundFraction(ms-1,true),"lowering in gravity");
            Check(Motion.GroundFraction(ms,false)<=Motion.GroundFraction(ms-1,false),"lift easing");
        }
        int n=0;
        for(int row=0;row<9;row++) {
            int elapsed=0;
            foreach(int delay in Motion.Times[row]) {
                int slot=Motion.Column(row,elapsed);
                Check(slot==Motion.Column(row,elapsed+delay-1),"hold through last millisecond");
                Check(slot!=Motion.Column(row,elapsed+delay),"advance once");
                elapsed+=delay;
                ++n;
            }
            Check(Motion.Column(row,elapsed)==0,"wrap with no extra cell");
        }
        Check(n==57 && Motion.Duration(5)==1220,"standard animation timings");
        for(int i=0;i<16;i++) {
            for(int t=-10;t<=10;t++) {
                double a=(i*22.5+t)*Math.PI/180;
                Check(Motion.Sector(Math.Sin(a),-Math.Cos(a))==i,"angle "+i);
            }
        }
        var m=new Motion(new Random(8));
        var desk=new Rectangle(-1920,-32,1920,1040);
        var size=new Size(192,208);
        Point place=new Point(-1020,699);
        Point nose=new Point(place.X+99,place.Y+72);
        for(int i=0;i<16;i++) {
            m.Place(place,desk,size,0);
            Check(m.Update(0,nose).Equals(new Pose(0,0)),"first idle");
            double a=i*Math.PI/8;
            Point pointer=new Point(nose.X+(int)Math.Round(220*Math.Sin(a)),nose.Y-(int)Math.Round(220*Math.Cos(a)));
            Check(m.Update(50,pointer).Equals(Pose.Look(i)),"gaze target "+i);
            Check(m.Update(1500,pointer).Row==0,"resume blinking");
        }
        m.Place(place,desk,size,0); m.Update(0,nose);
        Check(m.Update(60,new Point(nose.X,nose.Y-240)).Equals(Pose.Look(0)),"north");
        for(int j=1;j<=4;j++) Check(m.Update(60+40*j,new Point(nose.X+200,nose.Y)).Equals(Pose.Look(j)),"shortest turn");
        Check(m.Update(280,nose).Equals(Pose.Look(-1)),"neutral in dead zone");
        m.Follow=false;
        Check(m.Update(310,new Point(-90,0)).Row==0,"disabled tracking");
        m.Perform=false;
        for(int j=0;j<500;j++) Check(m.Update(6000*j+500,nose).Row==0,"no events in quiet mode");
        for(int action=1;action<=8;action++) {
            m.Place(place,desk,size,0);
            m.Play(action,0);
            int repeat=action==1||action==2?2:action==7?3:1;
            int oldX=place.X,end=Motion.Duration(action)*repeat;
            for(int t=0;t<end;t+=11) {
                var f=m.Update(t,nose);
                Check(f.Equals(new Pose(action,Motion.Column(action,t))),"frame "+action);
                Check(m.Position.Y==place.Y,"baseline fixed on screen");
                if(action==1) Check(m.Position.X>=oldX,"rightward");
                else if(action==2) Check(m.Position.X<=oldX,"leftward");
                else Check(m.Position.X==oldX,"no lateral drift");
                oldX=m.Position.X;
            }
            Check(m.Update(end,nose).Row==0,"return to idle");
            Check(m.Position.X==place.X+(action==1?164:action==2?-164:0),"run end");
        }
        m.Perform=true; m.Wander=true; int runs=0,events=0;
        m.Place(place,desk,size,0);
        for(int t=0;t<3600000;t+=37) {
            int prev=m.State;
            m.Update(t,nose);
            if(prev==0 && m.State!=0) {
                Check(m.State!=5 && m.State<Motion.HugRow,"ambient excludes failure and click-only gestures");
                ++events; if(m.Walking) ++runs;
            }
            Check(desk.Contains(new Rectangle(m.Position,size)),"one-hour time simulation inside monitor");
        }
        Check(events>=70 && runs>=10,"ambient movement");
        m.Wander=false; m.Place(place,desk,size,0);
        for(int t=0;t<360000;t+=113) {
            m.Update(t,nose);
            Check(m.Position==place && !m.Walking,"disabled wandering");
        }
        foreach(int zoom in Options.Available) foreach(double dpi in new double[]{1,1.25,1.5,1.75,2,2.5,3}) {
            Size r=Companion.Dimensions(desk,zoom,dpi);
            Check(r.Width<=desk.Width && r.Height<=desk.Height,"dpi dimensions");
            foreach(Point p in new Point[]{new Point(-2300,20),new Point(700,1600),new Point(-1200,-990),new Point(-1503,0)}) {
                Check(desk.Contains(new Rectangle(Motion.Inside(p,desk,r),r)),"clamp to negative-coordinate monitor");
            }
        }
        Console.WriteLine("Simulated one hour: {0} ambient events, {1} runs",events,runs);
    }
    private static void SettingsTests() {
        string file=Path.GetFullPath("options-test.ini");
        File.WriteAllText(file,"place=0,2147483647\nsize=-10\nrelaxed=junk\nother=0");
        var clean=Options.Read(file);
        Check(clean.Zoom==100 && clean.Top && clean.Suit==Costume.Red && !clean.Location.HasValue,"defensive parse");
        clean.Location=new Point(-70,940);clean.Zoom=125;clean.Follow=false;
        clean.Wander=false;clean.Top=false;clean.Suit=Costume.Relaxed;clean.Gentle=true;
        clean.Write(file);
        var saved=Options.Read(file);
        Check(saved.Zoom==125 && saved.Location==clean.Location && saved.Suit==Costume.Relaxed && !saved.Top && !saved.Wander && !saved.Follow && saved.Perform && saved.Gentle,"settings roundtrip");
        Check(new Options().Suit==Costume.Red,"clean install uses red");
        File.WriteAllText(file,"size=150\nrelaxed=1\nplace=-75,431\nfollow=0\ngentle=1");
        var legacy=Options.Read(file);
        Check(legacy.Suit==Costume.Relaxed && legacy.Zoom==150 && legacy.Location==new Point(-75,431)
              && !legacy.Follow && legacy.Gentle,"1.5 white upgrade");
        legacy.Write(file);
        Check(Options.Read(file).Suit==Costume.Relaxed,"keep white after upgrade");
        File.WriteAllText(file,"relaxed=0\n");
        Check(Options.Read(file).Suit==Costume.Red,"1.5 red upgrade");
        File.WriteAllText(file,"outfit=shihu\nrelaxed=0\n");
        Check(Options.Read(file).Suit==Costume.Shihu,"modern key first");
        File.WriteAllText(file,"relaxed=1\noutfit=red\n");
        Check(Options.Read(file).Suit==Costume.Red,"modern key last");
        File.WriteAllText(file,"relaxed=1\noutfit=other\n");
        Check(Options.Read(file).Suit==Costume.Relaxed,"unknown key fallback");
        File.WriteAllText(file,"outfit=other\n");
        Check(Options.Read(file).Suit==Costume.Red,"unknown key default");
        foreach(var suit in Costume.All) {
            legacy.Suit=suit;
            legacy.Write(file);
            Check(Options.Read(file).Suit==suit && File.ReadAllText(file).Contains("outfit="+suit.Key),"suit persistence");
        }
        File.WriteAllText(file,"outfit=shihu\n"+new string('x',4100));
        Check(Options.Read(file).Suit==Costume.Red,"oversized settings");
        Console.WriteLine("Settings: defaults, 1.5 upgrade, ordering, invalid keys and all suits passed");
    }

    private static MenuItem Find(ItemCollection items,string id) {
        foreach(object obj in items) {
            MenuItem item=obj as MenuItem;
            if(item==null) continue;
            if(item.Name==id) return item;
            var nested=Find(item.Items,id);
            if(nested!=null) return nested;
        }
        return null;
    }
    private static void Invoke(PetWindow w,string id) {
        MenuItem item=Find(w.ContextMenu.Items,id);
        Check(item!=null,"command "+id);
        item.RaiseEvent(new System.Windows.RoutedEventArgs(MenuItem.ClickEvent,item));
    }
    private static void MenuTests() {
        var w=new PetWindow(art,new Options{Follow=false});
        Check(!w.IsVisible && w.AllowsTransparency && w.WindowStyle==System.Windows.WindowStyle.None,"transparent WPF host");
        w.Pet.Place(home,desk,1,0,false);
        w.Pet.Update(0,grip);
        Check(w.Pet.Config.Suit==Costume.Red,"default red host");
        var menu=Find(w.ContextMenu.Items,"outfits");
        using(var tray=w.TrayOutfits()) {
            Check(Costume.All.Length==3 && menu.Items.Count==3 && tray.DropDownItems.Count==3,"three choices");
            foreach(var suit in Costume.All) {
                var item=Find(menu.Items,suit.Key);
                Check((string)item.Header==suit.Title && item.Icon!=null,"outfit title and thumbnail");
                Check(tray.DropDownItems[suit.Index].Text==suit.Title,"matching tray entry");
            }
        }
        foreach(int row in new int[]{0,1,2,3,4,5,6,7,8,Motion.HugRow,Motion.StopRow,Motion.AvertRow}) {
            Invoke(w,"action"+row);
            Check(w.Pet.Current.Equals(new Pose(row,0)),"action from red menu");
            var image=((System.Windows.Controls.Image)Find(w.ContextMenu.Items,"action"+row).Icon).Source;
            foreach(var suit in new Costume[]{Costume.Relaxed,Costume.Shihu,Costume.Red}) {
                var previous=w.Pet.Displayed;
                var original=w.Pet.Animator.Position;
                Invoke(w,suit.Key);
                Check(w.Pet.Config.Suit==suit && w.Pet.Current.Equals(new Pose(row,0)) &&
                    w.Pet.Displayed.Equals(previous) && original==w.Pet.Animator.Position,"same pose and location "+suit.Key);
                var thumb=((System.Windows.Controls.Image)Find(w.ContextMenu.Items,"action"+row).Icon).Source;
                Check(image!=thumb,"thumbnail changed");
                image=thumb;
                if(suit!=Costume.Red) {
                    Invoke(w,"action"+row);
                    Check(w.Pet.Current.Equals(new Pose(row,0)) && w.Pet.Config.Suit==suit,"action from "+suit.Key+" menu");
                }
            }
        }
        foreach(int z in Options.Available) {
            Invoke(w,"zoom"+z);
            Check(w.Pet.Config.Zoom==z && w.Pet.Animator.Size.Width==(int)Math.Round(192*z/100.0),"zoom menu");
        }
        Check(!w.Pet.Config.Gentle,"wrist variant by default");
        Invoke(w,"gentle");
        Check(w.Pet.Config.Gentle && w.Pet.Animator.State==Motion.StopRow,"preview and keep gentle");
        Invoke(w,"shake");
        Check(!w.Pet.Config.Gentle && w.Pet.Animator.State==Motion.WristRow,"preview and keep wrist");
        Invoke(w,"reset");Check(w.Pet.Animator.Area.Contains(w.Pet.Animator.Position),"home");
        foreach(string item in new string[]{"pause","pin","perform","wander","follow"}) {
            Invoke(w,item);Invoke(w,item);
        }
        Check(!w.Pet.Paused && w.Topmost && w.Pet.Animator.Perform && w.Pet.Animator.Wander && !w.Pet.Animator.Follow,"menu pairs");
        Check(Find(w.ContextMenu.Items,"rest")!=null,"rest available");
        Invoke(w,"exit");
        Console.WriteLine("WPF menu: three outfits, 36 action commands, thumbnails, six sizes, controls and exit passed");
    }
    private static void HostTests(Costume suit) {
        // Exercise the real WPF host and its transparent window with no Show,
        // no tray activation, no saved settings and no changes to OS input.
        var host=new PetWindow(art,new Options{Suit=suit,Location=home,Follow=false,Perform=false});
        var handle=new System.Windows.Interop.WindowInteropHelper(host).EnsureHandle();
        Check(handle!=IntPtr.Zero && !host.IsVisible,"nonvisible WPF host");
        var pet=host.Pet;
        Check(pet.Displayed.Row==3 && pet.Config.Suit==suit,"initial greeting");
        Check(host.Width>0 && host.Height>0 && pet.Animator.Area.Contains(new Rectangle(pet.Animator.Position,pet.Animator.Size)),"in bounds");
        var elapsed=Stopwatch.StartNew();
        var timer=new DispatcherTimer {Interval=TimeSpan.FromMilliseconds(19)};
        var stage=new DispatcherFrame();
        var hello=new HashSet<int>(); var blush=new HashSet<int>();
        int phase=0;long t=0;
        timer.Tick+=delegate {
            long now=elapsed.ElapsedMilliseconds;
            Check(!host.IsVisible && now<6000,"host stays offscreen");
            if(phase==0) {
                if(pet.Current.Row==3) hello.Add(pet.Current.Col);
                if(pet.Current.Row==0) {
                    Check(hello.Count==4,"live greeting");
                    Invoke(host,"action5");blush.Add(0);phase=1;
                }
            } else if(phase==1) {
                if(pet.Current.Row==5) blush.Add(pet.Current.Col);
                if(pet.Current.Row==0) {
                    Check(blush.Count==8,"live blush");
                    Invoke(host,"pause");
                    Check(pet.Paused,"pause");
                    phase=2;t=now;
                }
            } else if(phase==2 && now-t>=160) {
                Invoke(host,"pause"); Check(!pet.Paused,"resume");
                Invoke(host,Costume.All[(suit.Index+1)%Costume.All.Length].Key);
                Check(pet.Config.Suit!=suit,"outfit on native host");
                Invoke(host,"zoom125"); Check(pet.Config.Zoom==125 && host.Width>230,"host resize");
                Invoke(host,"reset");
                Check(pet.Animator.Area.Contains(new Rectangle(pet.Animator.Position,pet.Animator.Size)),"native restore");
                timer.Stop();stage.Continue=false;
            }
        };
        timer.Start(); Dispatcher.PushFrame(stage);
        host.Close();
        Console.WriteLine("Host {0}: {1} wave, {2} blush, controls, {3} ms",suit.Key,hello.Count,blush.Count,elapsed.ElapsedMilliseconds);
    }
    private static Companion Prepare(Costume suit,int zoom) {
        var pet=new Companion(art,new Options{Suit=suit,Zoom=zoom,Follow=false,Perform=false});
        pet.Place(home,desk,1,0,false);pet.Update(0,grip);
        return pet;
    }
    private static void Placed(Companion pet,int x,int y,long now) {
        var current=new Point(grip.X+x,grip.Y+y);
        pet.Move(current,desk,now);
        Check(pet.Animator.Position==new Point(home.X+x,home.Y+y),"follow pointer");
    }
    private static void Interaction(Costume suit,int zoom) {
        var pet=Prepare(suit,zoom);
        var dim=pet.Animator.Size;
        pet.Press(grip,1,0);
        pet.Move(new Point(grip.X+2,grip.Y+1),desk,8);
        Check(!pet.Dragging,"ignore jitter");
        pet.Update(279,grip);Check(!pet.Dragging,"hold delay");
        pet.Update(280,grip);Check(pet.Dragging && pet.Displayed.Row==0,"hold begins on idle");
        for(int t=0;t<350;t+=10) {
            Placed(pet,t%80,-t%50,t+280);
            Check(pet.Animator.Size==dim && pet.Config.Zoom==zoom,"size unchanged");
            Check(pet.Config.Suit==suit,"unchanged outfit");
        }
        pet.Release(635,false);pet.Update(785,grip);
        Check(!pet.Dragging && !pet.Lowering && pet.Displayed.Row==0,"drop");
        for(int t=0;t<150;t+=3) {
            var q=Prepare(suit,zoom);
            q.Press(grip,1,0);
            Placed(q,-19,-11,1);
            Placed(q,-21,-17,t+1);
            var pose=q.Displayed; int y=q.OffsetY;
            q.Release(t+1,false);q.Update(t+1,grip);
            Check(q.Displayed.Equals(pose) && q.OffsetY==y,"no snap for short drag");
            q.Update(t+151,grip);Check(q.Displayed.Row==0 && q.OffsetY==0,"short drop lands");
        }
        foreach(int time in new int[]{322,500,920,1040,1140,1890}) {
            for(int dt=0;dt<Motion.SettleMs;dt+=7) {
                var q=Prepare(suit,zoom);
                q.Press(grip,1,0);Placed(q,18,21,0);q.Update(time,grip);
                q.Release(time,false);q.Update(time+dt,grip);
                Pose pose=q.Displayed; int y=q.OffsetY;
                q.Press(grip,1,time+dt);
                q.Move(new Point(grip.X-8,grip.Y),desk,time+dt);
                Check(q.Dragging && pose.Equals(q.Displayed) && y==q.OffsetY,"regrab preserves phase and y");
                q.Release(time+dt,true);
                q.Update(time+dt+151,grip);
                Check(q.Displayed.Row==0 && q.OffsetY==0,"lost capture landing");
            }
        }
        var back=Prepare(suit,zoom);
        var head=new Point(home.X+dim.Width/2,home.Y+dim.Height/4);
        var chest=new Point(home.X+dim.Width/2,home.Y+dim.Height*2/3);
        back.Press(head,1,0); back.Release(2,false); back.Update(2,grip);Check(back.Current.Row==3,"wave");
        back.Press(chest,1,5);back.Release(8,false); back.Update(8,grip);Check(back.Current.Row==Motion.HugRow,"hug");
        back.Press(head,2,10);back.Release(12,false);back.Update(12,grip);Check(back.Current.Row==4,"jump");
        back.Paused=true;back.Press(head,1,13);back.Move(chest,desk,13);
        Check(back.Displayed.Row==Motion.PickupRow && back.Paused,"paused drag");
        back.Release(13,false);back.Update(13,grip);Check(back.Paused && back.Displayed.Row==0,"paused release");
        for(int row=0;row<=Motion.LastRow;row++) for(int col=0;col<Art.Count(row);col++) {
            var from=new Pose(row,col); int y;
            var now=art.Transition(new Pose(11,0),from,suit,1,dim.Height,out y);
            if(row==0 || row==9 ||row==10) Check(now.Equals(from) && y==0,"initial registration idle or gaze");
            for(int t=0;t<=150;t++) {
                now=art.Transition(new Pose(11,0),from,suit,Motion.GroundFraction(t,false),dim.Height,out y);
                Check(Math.Abs(y)<dim.Height/8,"keep margins");
                if(t==150) Check(now.Row==11 && y==0,"reach dangling pose");
            }
        }
    }
    private static void Put(WriteableBitmap board,BitmapSource frame,int c,int r) {
        int w=frame.PixelWidth,h=frame.PixelHeight;
        var data=new byte[w*h*4];frame.CopyPixels(data,w*4,0);
        board.WritePixels(new System.Windows.Int32Rect(c*w,r*h,w,h),data,4*w,0);
    }
    private static WriteableBitmap Board(int w,int h) {return new WriteableBitmap(w,h,96,96,Colors.Pbgra32,null);}
    private static void Save(BitmapSource b,string path) {
        var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(b));
        using(var s=File.Create(path)) png.Save(s);
    }
    private static void ClickTests(Costume suit) {
        string tag=suit.Key;
        var capture=Board(Art.ClickColumns*Art.W,4*Art.H);
        var canvas=new PetImage();
        int stop=0,away=0,dimensions=0;
        var recorded=new HashSet<int>();
        Check(Motion.WristSequence.Length==Motion.Timing(Motion.WristRow).Length,"gesture timeline length");
        int[] sequence={0,1,2,3,4,10,11,12,13,12,11,10,13,12,6,7,8,9};
        foreach(int zoom in Options.Available) foreach(double dpi in new double[]{1,1.25,1.5,1.75,2,2.5,3}) {
            ++dimensions;
            var opts=new Options{Suit=suit,Zoom=zoom,Follow=false,Perform=true};
            var pet=new Companion(art,opts,new Random(7060+dimensions+suit.Index*500));
            var screen=new Rectangle(-2496,-1200,2496,1440);
            pet.Place(new Point(-2200,-1060),screen,dpi,0,false);
            Point initial=pet.Animator.Position;
            var z=pet.Animator.Size;
            long now=0;
            // Two y coordinates per band, close to edges as well as the center.
            // Check exact last millisecond and first idle step for every drawing.
            for(int k=0;k<104;k++) {
                opts.Gentle=(k%3==0);
                int y=k<4?new int[]{40,104,114,151}[k]:k%2==0?166:192;
                var tap=new Point(initial.X+(int)(z.Width*.55),initial.Y+(int)Math.Round(z.Height*y/208.0));
                pet.Update(now,tap);
                Check(pet.Current.Row==0,"ready for tap");
                pet.Press(tap,1,now);
                pet.Move(new Point(tap.X+2,tap.Y-1),screen,now+18);
                now+=40;
                pet.Release(now,false); pet.Update(now,tap);
                int row=pet.Animator.State;
                bool snap=zoom==100 && dpi==1 && row>=Motion.HugRow && recorded.Add(row);
                if(k<2) Check(row==3,"tap head");
                else if(k<4) Check(row==Motion.HugRow,"tap chest");
                else {
                    Check(row==(opts.Gentle?Motion.StopRow:Motion.WristRow) || row==Motion.AvertRow,"tap shorts and paws");
                    if(row!=Motion.AvertRow) stop++; else away++;
                }
                int c=0;
                foreach(int hold in Motion.Timing(row)) {
                    pet.Update(now,tap);
                    int refIndex=row==Motion.WristRow ? sequence[c] : c;
                    int refRow=row==Motion.WristRow ? (refIndex>=10?Motion.WristRow:Motion.StopRow) : row;
                    var expected=new Pose(refRow,refIndex%10);
                    Check(pet.Displayed.Equals(expected) && !pet.Lowering,"single gesture in order");
                    if(snap) {
                        pet.Paint(canvas,1);
                        Put(capture,canvas.Snapshot(Art.W,Art.H),expected.Col,expected.Row-Motion.HugRow);
                        pet.Config.Suit=Costume.All[(suit.Index+1)%Costume.All.Length];
                        pet.Paint(canvas,1);
                        Check(pet.Displayed.Equals(expected),"same frame on live outfit switch");
                        pet.Config.Suit=suit;
                    }
                    now+=hold;
                    pet.Update(now-1,tap);
                    Check(pet.Displayed.Equals(expected) && pet.Animator.Position==initial && pet.OffsetY==0,"no reroll, no movement or repeats");
                    c++;
                }
                Check(c==(row==Motion.WristRow?18:Art.Count(row)),"all frames displayed");
                pet.Update(now,tap);Check(pet.Displayed.Row==0,"exactly one pass");
                now+=1500;
                pet.Release(now,false);pet.Update(now,tap);
                Check(pet.Displayed.Row==0,"no duplicate release or auto replay");
            }
            var p=new Point(initial.X+z.Width/2,initial.Y+z.Height*7/8);
            pet.Press(p,1,now);pet.Release(now+10,true);pet.Update(now+10,p);
            Check(pet.Current.Row==0,"lost capture is not a tap");
            pet.Press(p,1,now+30);pet.Release(now+320,false);pet.Update(now+320,p);
            Check(pet.Current.Row==0,"late release cannot trigger reaction");
            pet.Press(p,2,now+400);pet.Release(now+420,false);pet.Update(now+420,p);
            Check(pet.Displayed.Row==4,"double tap wins on lower band");
            pet.Press(p,1,now+500);pet.Move(new Point(p.X+9,p.Y),screen,now+520);
            pet.Update(now+710,p);
            Check(pet.Displayed.Row==11,"drag wins over region");
            pet.Release(now+720,false);pet.Update(now+880,p);
            Check(pet.Displayed.Row==0 && !pet.Dragging,"drag ends without action");
            opts.Gentle=true;
            pet.Play(Motion.StopRow,now+900);pet.Update(now+1500,p);
            Check(pet.Displayed.Equals(new Pose(Motion.StopRow,5)),"peak palms");
            pet.Press(p,1,now+1500);pet.Update(now+1780,p);pet.Update(now+1970,p);
            Check(pet.Dragging && pet.Displayed.Row==Motion.PickupRow,"pickup interrupts stop");
            pet.Release(now+2020,false);pet.Update(now+2200,p);
            Check(pet.Displayed.Row==0,"no interrupted gesture replay");
        }
        Check(recorded.Count==4 && stop+away==4200 && Math.Abs(stop-away)<280,"both equiprobable reactions");
        Check(Art.Zone(new Pose(0,0),107,208)==TapZone.Head && Art.Zone(new Pose(0,0),108,208)==TapZone.Chest,"chin");
        Check(Art.Zone(new Pose(0,0),156,208)==TapZone.Chest && Art.Zone(new Pose(0,0),157,208)==TapZone.Lower,"waist");
        Check(Art.Zone(new Pose(4,2),130,208)==TapZone.Lower && Art.Zone(Pose.Look(7),115,208)==TapZone.Head,"air and gaze alignment");
        Save(capture,tag+"-clicks-native.png");
        Console.WriteLine("Clicks {0}: {1} scales, {2} stop, {3} avert, single pass, exact boundaries",tag,dimensions,stop,away);
    }
    private static void ReadBack(Costume suit) {
        string tag=suit.Key;
        var view=new PetImage();
        var sheet=Board(8*192,11*208);
        var held=Board(6*192,208);
        view.Display(art.Frame(new Pose(Motion.TransferRow,0),suit),0);
        Save(view.Snapshot(192,208),tag+"-transfer-native.png");
        for(int row=0;row<=11;row++)for(int i=0;i<Art.Count(row);i++) {
            view.Display(art.Frame(new Pose(row,i),suit),0);
            var actual=view.Snapshot(192,208);
            if(row==11) Put(held,actual,i,0);
            else Put(sheet,actual,i,row);
        }
        Save(sheet,tag+"-native.png");Save(held,tag+"-pickup-native.png");
        var pet=Prepare(suit,100);
        pet.Press(grip,1,0); Placed(pet,-18,0,0);
        var motion=Board(192*11,208*2);
        for(int way=0;way<2;way++) {
            if(way==1) pet.Release(150,false);
            for(int i=0;i<11;i++) {
                pet.Update(way*150+i*15,grip);
                pet.Paint(view,1);
                Put(motion,view.Snapshot(192,208),i,way);
            }
        }
        Save(motion,tag+"-transition.png");
        foreach(int z in Options.Available) {
            Interaction(suit,z);
            Size sz=Companion.Dimensions(desk,z,1);
            var scaled=Board(sz.Width*8,sz.Height);
            for(int i=0;i<8;i++) {
                Pose pose=i==0?new Pose(0,0):i==1?new Pose(12,0):new Pose(11,i-2);
                view.Display(art.Frame(pose,suit),0);
                Put(scaled,view.Snapshot(sz.Width,sz.Height),i,0);
            }
            Save(scaled,tag+"-zoom"+z+".png");
        }
        Console.WriteLine("Quick pickup {0}: early drop, two regrabs and landing passed",tag);
    }
    private static void Live(Costume suit) {
        string tag=suit.Key;
        var pet=Prepare(suit,100);
        var timer=new DispatcherTimer {Interval=TimeSpan.FromMilliseconds(16)};
        var view=new PetImage();
        var elapsed=Stopwatch.StartNew();
        var frame=new DispatcherFrame();
        pet.Press(grip,1,0);
        if(suit!=Costume.Relaxed) Placed(pet,-10,0,0);
        var seen=new HashSet<int>();
        int moves=0,low=0,bridges=0;
        long release=-1;
        timer.Tick+=delegate {
            long t=elapsed.ElapsedMilliseconds;
            Check(t<6500,"live timeout");
            if(release<0) {
                if(suit!=Costume.Relaxed || t>650) {
                    Placed(pet,-80+(int)(70*Math.Cos(.008*t)),-30+(int)(15*Math.Sin(.009*t)),t);
                    moves++;
                } else pet.Update(t,grip);
                if(pet.Displayed.Row==Motion.TransferRow) bridges++;
                if(pet.Displayed.Row==Motion.PickupRow) seen.Add(pet.Displayed.Col);
                if(pet.Dragging && t-pet.LiftStart>=2240) {
                    Check(seen.Count==6 && pet.Displayed.Col==0 && moves>12,"full live loop");
                    release=t;pet.Release(t,false);pet.Update(t,grip);
                }
            } else {
                pet.Update(t,grip);
                if(pet.Lowering) {
                    low++; if(pet.Displayed.Row==Motion.TransferRow) bridges++;
                } else {
                    Check(pet.Displayed.Row==0 && pet.OffsetY==0 && t-release>=150,"live landing");
                    Check(bridges>=1,"live transfer");
                    timer.Stop();frame.Continue=false;
                }
            }
            pet.Paint(view,1);
            view.Snapshot(192,208);
        };
        timer.Start(); Dispatcher.PushFrame(frame);
        Console.WriteLine("Pickup {0}: {1} poses, {2} moves, {3} lowering ticks, {4} ms",tag,seen.Count,moves,low,elapsed.ElapsedMilliseconds);
    }
    [STAThread]
    public static int Main() {
        try {
            Console.OutputEncoding=new UTF8Encoding(false);
            var assembly=typeof(Art).Assembly;
            Check(assembly.GetName().Version.ToString()=="1.6.0.0","release version");
            var app=new System.Windows.Application { ShutdownMode=System.Windows.ShutdownMode.OnExplicitShutdown };
            art=new Art();
            int poses=0;
            for(int row=0;row<=Motion.LastRow;row++) for(int i=0;i<Art.Count(row);i++) {
                var pose=new Pose(row,i);
                var fingerprints=new HashSet<string>();
                foreach(var suit in Costume.All) {
                    var bytes=new byte[Art.W*Art.H*4];
                    art.Frame(pose,suit).CopyPixels(bytes,4*Art.W,0);
                    Check(fingerprints.Add(Hash(new MemoryStream(bytes))),"distinct costume sprite "+row+"/"+i);
                    poses++;
                }
            }
            Check(poses==330,"all three sets");
            Console.WriteLine("Artwork: {0} rendered cells, no cross-costume substitutions",poses);
            MathTests(); SettingsTests(); MenuTests();
            Check(Program.CheckDrawings(art)==0,"all WPF drawings");
            foreach(var v in Costume.All) {HostTests(v);ReadBack(v);ClickTests(v);Live(v);}
            foreach(string name in new string[]{"red","relaxed","shihu","pickup-red","pickup-relaxed","pickup-shihu","transfer","clicks"})
                Console.WriteLine("Embedded {0}: {1}",name.Replace("pickup-","pickup "),Hash(assembly.GetManifestResourceStream(name+".png")));
            Console.WriteLine("WPF checks: {0} passed; SHA256 {1}",checks,HashFile(assembly.Location));
            app.Shutdown();return 0;
        } catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
    }
}
