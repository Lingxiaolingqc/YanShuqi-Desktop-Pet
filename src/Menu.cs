using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
namespace Shuqi {
    internal sealed partial class PetWindow {
        private readonly MenuItem[] actions=new MenuItem[Motion.LastRow+1];
        private readonly MenuItem[] sizes=new MenuItem[Options.Available.Length];
        private readonly int[] previews={0,0,4,2,2,4,3,4,4,0,0,0,0,3,5,4};
        private static MenuItem Add(ItemCollection items,string id,string header,Action action) {
            var item=new MenuItem {Name=id,Header=header,Padding=new Thickness(7,4,8,4)};
            if(action!=null) item.Click+=delegate {action();};
            items.Add(item);return item;
        }
        private Image Thumb(int row,int col,Costume suit) {
            var image=new Image {Source=Pet.Sprites.Frame(new Pose(row,col),suit),Width=27,Height=29};
            RenderOptions.SetBitmapScalingMode(image,BitmapScalingMode.HighQuality);
            return image;
        }
        private void UpdateIcons() {
            for(int i=0;i<actions.Length;i++)
                if(actions[i]!=null) actions[i].Icon=Thumb(i,previews[i],Pet.Config.Suit);
        }
        private void Outfit(Costume alternate) {
            Pet.Config.Suit=alternate;
            UpdateIcons();
            Icon=Pet.Sprites.Frame(new Pose(0,0),alternate);
            Pet.Paint(CanvasPet,dpi);
        }
        private void Trigger(int row) {
            Pet.Play(row,Now);RefreshPet();Schedule();
        }
        private void BuildMenu() {
            ContextMenu=new ContextMenu {FontFamily=new FontFamily("Microsoft YaHei UI"),FontSize=13,
                Background=new SolidColorBrush(Color.FromRgb(255,252,247)),
                Foreground=new SolidColorBrush(Color.FromRgb(56,40,34))};
            var roots=ContextMenu.Items;
            var title=new TextBlock {FontWeight=FontWeights.Bold,Foreground=new SolidColorBrush(Color.FromRgb(151,31,50)),
                Margin=new Thickness(17,9,12,2)};
            roots.Add(title);
            roots.Add(new TextBlock {Text="点头招手，点上身等抱抱，点下身害羞\n双击跳跃，按住拎起，拖动换位置",
                FontSize=12,LineHeight=19,Margin=new Thickness(17,0,16,6)});
            roots.Add(new Separator());
            Options o=Pet.Config;
            var suits=Add(roots,"outfits","切换造型",null);
            var choices=new MenuItem[Costume.All.Length];
            foreach(var entry in Costume.All) {
                Costume suit=entry;
                var option=Add(suits.Items,suit.Key,suit.Title,delegate { Outfit(suit); });
                option.Icon=Thumb(0,0,suit);
                choices[suit.Index]=option;
            }
            var play=Add(roots,"actions","来个动作",null);
            string[] titles={"张开双臂等你抱","脸红 · 伸爪挡一下","脸红 · 偏头收脚"};
            for(int i=0;i<titles.Length;i++) {
                int row=Motion.HugRow+i;
                actions[row]=Add(play.Items,"action"+row,titles[i],delegate { Trigger(row); });
            }
            play.Items.Add(new Separator());
            for(int i=0;i<9;i++) {
                int row=i;
                actions[i]=Add(play.Items,"action"+row,Motion.Actions[row],delegate { Trigger(row); });
            }
            UpdateIcons();
            var style=Add(roots,"blockStyle","伸爪方式",null);
            var shake=Add(style.Items,"shake","转腕摇爪",delegate { o.Gentle=false; Trigger(Motion.StopRow); });
            var gentle=Add(style.Items,"gentle","轻挡一下",delegate { o.Gentle=true; Trigger(Motion.StopRow); });
            var zoom=Add(roots,"zoom","大小",null);
            for(int i=0;i<sizes.Length;i++) {
                int z=Options.Available[i];
                sizes[i]=Add(zoom.Items,"zoom"+z,z+" %"+(z==100?"   默认":""),delegate {
                    o.Zoom=z; Place(Pet.Animator.Position,true);
                });
            }
            roots.Add(new Separator());
            var look=Add(roots,"follow","视线跟随鼠标",delegate {
                o.Follow=!o.Follow;Pet.ApplyOptions();Pet.Animator.CancelLook();RefreshPet();
            });
            var perform=Add(roots,"perform","偶尔做动作",delegate {
                o.Perform=!o.Perform;Pet.ApplyOptions();Pet.Animator.Play(0,Now);RefreshPet();
            });
            var wander=Add(roots,"wander","允许自己走动",delegate {
                o.Wander=!o.Wander;Pet.ApplyOptions();
                if(!o.Wander && Pet.Animator.Walking) Pet.Animator.Play(0,Now);
                RefreshPet();
            });
            var pin=Add(roots,"pin","总在最前",delegate { o.Top=!o.Top;Topmost=o.Top; });
            roots.Add(new Separator());
            var pause=Add(roots,"pause","暂停动画",delegate { Pet.Paused=!Pet.Paused;Schedule(); });
            Add(roots,"reset","回到主屏右下角",delegate { Place(null,false); });
            Add(roots,"rest","暂时隐藏",HidePet);
            roots.Add(new Separator());
            var exit=Add(roots,"exit","退出桌宠",Close);
            exit.Foreground=title.Foreground;
            ContextMenu.Opened+=delegate {
                menu=true;Schedule();
                title.Text="颜书齐  ·  "+o.Suit.Title;
                for(int i=0;i<sizes.Length;i++) sizes[i].IsChecked=Options.Available[i]==o.Zoom;
                foreach(var suit in Costume.All) choices[suit.Index].IsChecked=(o.Suit==suit);
                shake.IsChecked=!o.Gentle;gentle.IsChecked=o.Gentle;
                look.IsChecked=o.Follow;perform.IsChecked=o.Perform;wander.IsChecked=o.Wander;
                wander.IsEnabled=o.Perform;pin.IsChecked=o.Top;
                pause.Header=Pet.Paused?"继续动画":"暂停动画";
            };
            ContextMenu.Closed+=delegate {menu=false;Schedule();};
        }
    }
}
