// The state machine has no window, I/O or real-time dependencies.
// Screen coordinates start at the top left. Negative X/Y are valid on secondary displays.
using System;
using System.Drawing;

namespace Shuqi {
    internal enum TapZone { Head, Chest, Lower }
    internal struct Pose : IEquatable<Pose> {
        internal readonly int Row, Col;
        internal Pose(int row, int col) { Row = row; Col = col; }
        public bool Equals(Pose other) { return Row == other.Row && Col == other.Col; }
        internal static Pose Look(int step) {
            return step < 0 ? new Pose(0, 6) : new Pose(9 + step / 8, step % 8);
        }
    }

    internal sealed class Motion {
        internal static readonly int[][] Times = {
            new int[] {280,110,110,140,140,320},
            new int[] {120,120,120,120,120,120,120,220},
            new int[] {120,120,120,120,120,120,120,220},
            new int[] {140,140,140,280},
            new int[] {140,140,140,140,280},
            new int[] {140,140,140,140,140,140,140,240},
            new int[] {150,150,150,150,150,260},
            new int[] {120,120,120,120,120,220},
            new int[] {150,150,150,150,150,280}
        };
        internal static readonly string[] Actions = {
            "待机","向右跑","向左跑","眨眼招手","跳一跳","预览 Dot 失误 · 挠脸","等你回应","手机打字","点头检查"
        };
        // The native app has an extra, independent set of single-shot reactions.
        // Keep the nine Dot rows and their timings exactly as exported.
        internal const int HugRow=13, StopRow=14, AvertRow=15, WristRow=16, LastRow=WristRow;
        // Keep the original ten drawings available. The wrist variant replaces
        // the still peak with one continuous gesture from its four paired poses.
        internal static readonly int[] WristSequence={0,1,2,3,4,10,11,12,13,12,11,10,13,12,6,7,8,9};
        internal static readonly int[][] ReactionTimes = {
            new int[] {80,120,180,540,180,140},
            new int[] {70,160,120,90,110,220,120,100,180,130},
            new int[] {80,140,140,140,320,220,140,140,160},
            new int[] {40,80,60,60,60,60,80,60,100,60,80,60,100,80,80,80,160,100}
        };
        private static readonly int[] Ambient={3,4,6,7,8};
        internal static int[] Timing(int row) {
            if(row>=0 && row<Times.Length) return Times[row];
            if(row>=HugRow && row<=LastRow) return ReactionTimes[row-HugRow];
            throw new ArgumentOutOfRangeException("row");
        }
        internal static int Duration(int row) {
            int total = 0;
            foreach (int t in Timing(row)) total += t;
            return total;
        }
        internal static int Column(int row, long elapsed) {
            var times=Timing(row);
            int t = (int)(elapsed % Duration(row));
            for (int i=0; i<times.Length; ++i) {
                t -= times[i];
                if (t < 0) return i;
            }
            return 0;
        }
        internal static Pose Drawing(int row,int index) {
            if(row!=WristRow) return new Pose(row,index);
            int which=WristSequence[index];
            return which<10?new Pose(StopRow,which):new Pose(WristRow,which-10);
        }
        internal static int Sector(double x, double y) {
            return ((int)Math.Floor(Math.Atan2(x,-y) * 8.0 / Math.PI + 0.5) + 16) & 15;
        }
        internal static int Clamp(int n, int a, int b) { return Math.Max(a,Math.Min(n,b)); }
        internal static Point Inside(Point p, Rectangle area, Size size) {
            return new Point(Clamp(p.X, area.Left,area.Right-size.Width),Clamp(p.Y,area.Top,area.Bottom-size.Height));
        }
        // The carried poses live outside the two unchanged Dot atlases.
        internal const int PickupRow=11, TransferRow=12, HoldDelay=280, LiftMs=150, SettleMs=150;
        internal static readonly int[] PickupTimes={460,420,100,110,490,560};
        internal static Pose Carried(long elapsed) {
            int duration=0;
            foreach(int t in PickupTimes) duration+=t;
            int time=(int)(Math.Max(0,elapsed)%duration);
            for(int c=0;c<PickupTimes.Length;c++) {
                time-=PickupTimes[c];
                if(time<0) return new Pose(PickupRow,c);
            }
            return new Pose(PickupRow,0);
        }
        // Ease both ends of the lift so neither a full hold nor an early drop snaps.
        internal static double GroundFraction(long age,bool lowering) {
            double t=Math.Min(1,Math.Max(0,age/(double)(lowering?SettleMs:LiftMs)));
            double progress=t*t*(3-2*t);
            return lowering ? progress : 1-progress;
        }
        private readonly Random rng;
        private long start, cycleEnd, nextAuto, followUntil, nextTurn;
        private int look = -1, target = -1, previousAction;
        private int startX, endX;
        private bool firstPointer = true;
        private Point lastPointer;
        internal Point Position { get; private set; }
        internal Rectangle Area { get; private set; }
        internal Size Size { get; private set; }
        internal int State { get; private set; }
        internal bool Walking { get { return State == 1 || State == 2; } }
        internal bool Follow = true, Perform = true, Wander = true;
        internal double Scale { get { return Size.Width/192.0; } }
        internal Motion(Random random) { rng=random; }
        internal void Place(Point p,Rectangle area,Size size,long now) {
            Area=area; Size=size; Position=Inside(p,area,size);
            Play(0,now);
        }
        internal void CarryTo(Point p,Rectangle area) {
            Area=area;
            Position=Inside(p,area,Size);
        }
        private void Soon(long now) { nextAuto=now+rng.Next(20000,42001); }
        internal void CancelLook() { firstPointer=true; target=look=-1; followUntil=nextTurn=0; }
        // Sample the lower-body choice only once, on a completed tap.
        internal int TapAction(TapZone zone) {
            if(zone==TapZone.Head) return 3;
            if(zone==TapZone.Chest) return HugRow;
            return rng.Next(2)==0 ? StopRow : AvertRow;
        }
        internal void Play(int state,long now) {
            int duration=Duration(state);
            start=now; State=state;
            CancelLook();
            startX=endX=Position.X;
            int repeats=1;
            if(Walking) {
                int direction=State==1?1:-1;
                int distance=Math.Min((int)Math.Round(164*Scale),Area.Width/5);
                endX=Clamp(startX+direction*distance,Area.Left,Area.Right-Size.Width);
                repeats=Math.Abs(endX-startX)>85*Scale?2:1;
            }
            if (State==7) repeats=3;
            cycleEnd=now+duration*repeats;
            Soon(cycleEnd);
        }
        private void Auto(long now) {
            // Prefer a short run towards the middle of the current work area near edges.
            int choice;
            if(Wander && rng.Next(100)<30 && Area.Width>Size.Width+100*Scale) {
                int direction=rng.Next(2);
                if (Position.X-Area.Left<112*Scale) direction=0;
                if (Area.Right-Position.X-Size.Width<112*Scale) direction=1;
                choice=direction+1;
            } else {
                do { choice=Ambient[rng.Next(Ambient.Length)]; } while(choice==previousAction);
            }
            previousAction=choice; Play(choice,now);
        }
        private void Watch(long now,Point mouse) {
            if (firstPointer) { lastPointer=mouse; firstPointer=false; return; }
            double dx=mouse.X-lastPointer.X, dy=mouse.Y-lastPointer.Y;
            if(dx*dx+dy*dy<4) return;
            lastPointer=mouse;
            double x=mouse.X-Position.X-99*Scale;
            double y=mouse.Y-Position.Y-72*Scale;
            if(x*x+y*y<14*14*Scale*Scale) target=-1;
            else {
                int newTarget=Sector(x,y);
                // Hysteresis suppresses jitter on the boundary between two eye directions.
                if(target>=0 && Math.Cos(Math.Atan2(x,-y)-target*Math.PI/8)>0.969) newTarget=target;
                target=newTarget;
            }
            followUntil=now+1050;
        }
        internal Pose Update(long now, Point pointer) {
            if(State!=0) {
                if(Walking) {
                    double progress=Math.Min(1,Math.Max(0,(now-start)/(double)(cycleEnd-start)));
                    double t=progress<.1?progress*progress*5:(progress>.9?.9-(1-progress)*(1-progress)*5:progress-.05);
                    Position=new Point((int)Math.Round(startX+(endX-startX)*(t/.9)),Position.Y);
                }
                if(now<cycleEnd) return Drawing(State,Column(State,now-start));
                Play(0,now);
            }
            if(Follow) {
                Watch(now,pointer);
                if(now<followUntil) {
                    if (target<0 || look<0) look=target;
                    else if(now>=nextTurn && look!=target) {
                        int clockwise=(target-look+16)&15;
                        look=(look+(clockwise<=8?1:15))&15;
                        nextTurn=now+34;
                    }
                    return Pose.Look(look);
                }
                look=target=-1;
            }
            if(Perform && now>=nextAuto) { Auto(now); return new Pose(State,0); }
            return new Pose(0,Column(0,now-start));
        }
    }
}
