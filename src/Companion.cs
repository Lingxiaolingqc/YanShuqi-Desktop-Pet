using System;
using System.Drawing;
namespace Shuqi {
    // All inputs are normal window-local pointer events or the optional gaze target.
    // No dependency on the clock, the desktop or the filesystem, so every transition
    // can also be tested with exact timestamps and synthetic monitor boundaries.
    internal sealed class Companion {
        internal readonly Options Config;
        internal readonly Motion Animator;
        internal readonly Art Sprites;
        internal Pose Current { get; private set; }
        internal Pose Displayed { get; private set; }
        internal int OffsetY { get; private set; }
        internal bool Dragging, Lowering, Pressed, Paused;
        internal long LiftStart;
        private Point down,initial;
        private TapZone zone;
        private bool doubleTap, regrab;
        private long pressedAt,loweredAt,carriedTime,resumeTime;
        private double releaseHeight,displayedGround,startGround;
        private Pose released,origin;
        internal Companion(Art images,Options settings) : this(images,settings,new Random()) {}
        internal Companion(Art images,Options settings,Random random) {
            Sprites=images; Config=settings;
            Animator=new Motion(random);
            ApplyOptions();
        }
        internal void ApplyOptions() {
            Animator.Follow=Config.Follow; Animator.Perform=Config.Perform; Animator.Wander=Config.Wander;
        }
        internal static Size Dimensions(Rectangle area,int percent,double dpi) {
            double factor=Math.Min(dpi*percent/100.0,Math.Min(area.Width/192.0,area.Height/208.0));
            return new Size(Math.Max(1,(int)Math.Round(192*factor)),Math.Max(1,(int)Math.Round(208*factor)));
        }
        internal void Place(Point? location,Rectangle area,double dpi,long now,bool alignFeet) {
            var sz=Dimensions(area,Config.Zoom,dpi);
            Point p=location??new Point(area.Right-sz.Width-16,area.Bottom-sz.Height-4);
            if(alignFeet && location.HasValue)
                p.Offset((Animator.Size.Width-sz.Width)/2,Animator.Size.Height-sz.Height);
            Animator.Place(p,area,sz,now);
        }
        internal void Play(int state,long now) {
            Lowering=false; Paused=false;
            Animator.Play(state==Motion.StopRow && !Config.Gentle ? Motion.WristRow : state,now);
        }
        internal void Press(Point screen,int count,long now) {
            regrab=Lowering && Current.Row==Motion.PickupRow;
            Pressed=true; Dragging=false; Lowering=false;
            pressedAt=now; down=screen; initial=Animator.Position;
            // Capture the pose and band on mouse down. Small mouse jitter or an
            // animation advancing before release must not change the answer.
            zone=Art.Zone(Displayed,down.Y-initial.Y-OffsetY,Animator.Size.Height);
            doubleTap=count>1;
        }
        private void BeginPickup(long now) {
            if(!regrab) origin=Displayed;
            startGround=regrab?displayedGround:1;
            resumeTime=regrab?carriedTime:0;
            regrab=false; Dragging=true; LiftStart=now;
            Animator.Play(0,now);
        }
        internal void Move(Point mouse,Rectangle area,long now) {
            if(!Pressed) return;
            int dx=mouse.X-down.X,dy=mouse.Y-down.Y;
            if(!Dragging && Math.Abs(dx)<4 && Math.Abs(dy)<4) return;
            if(!Dragging) BeginPickup(now);
            Animator.CarryTo(new Point(initial.X+dx,initial.Y+dy),area);
            Update(now,mouse);
        }
        internal void Release(long now,bool cancelled) {
            if(!Pressed) return;
            Pressed=false;
            if(Dragging) {
                Dragging=false;
                loweredAt=now;
                released=Current;
                if(releaseHeight>=1) origin=new Pose(0,0);
                Lowering=!Paused && releaseHeight>0;
                Animator.Play(0,now);
            } else if(!Paused && !cancelled && now-pressedAt<Motion.HoldDelay) {
                Play(doubleTap?4:Animator.TapAction(zone),now);
            }
        }
        internal void Update(long now,Point pointer) {
            double ground=0;
            if(Pressed && !Dragging) {
                if(!Paused && now-pressedAt>=Motion.HoldDelay) BeginPickup(now);
                else return;
            }
            if(Dragging) {
                carriedTime=resumeTime+now-LiftStart;
                Current=Motion.Carried(carriedTime);
                if(!Paused) ground=startGround*Motion.GroundFraction(now-LiftStart,false);
                releaseHeight=1-ground;
            } else if(Lowering && now-loweredAt<Motion.SettleMs) {
                Current=released;
                ground=1-releaseHeight*(1-Motion.GroundFraction(now-loweredAt,true));
            } else {
                Lowering=false;
                Current=Animator.Update(now,pointer);
            }
            displayedGround=ground;
            int offset;
            Displayed=Sprites.Transition(Current,origin,Config.Relaxed,ground,Animator.Size.Height,out offset);
            OffsetY=offset;
        }
        internal void Paint(PetImage canvas,double dpi) {
            canvas.Display(Sprites.Frame(Displayed,Config.Relaxed),OffsetY/dpi);
        }
    }
}
