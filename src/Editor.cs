
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using System.Linq;
using System.Collections.Generic;

partial class DesktopPreview {
 public Settings Options;
 Board draft;
 readonly Dictionary<int,Board> drafts=new Dictionary<int,Board>();
 Stack<Board> steps=new Stack<Board>();
 Action update;
 static FrameworkElement Hit(Canvas scene,Point pt){
  DependencyObject current=scene.InputHitTest(pt) as DependencyObject;
  while(current!=null&&current!=scene){
   var el=current as FrameworkElement;
   if(el!=null&&el.Tag is string)return el;
   current=VisualTreeHelper.GetParent(current);
  }
  return null;
 }
 void BindDrag(Canvas scene,TextBlock status){
  Point from=new Point();string key=null;bool whole=false;
  Border ghost=null;double ox=0,oy=0;
  scene.MouseLeftButtonDown+=(o,e)=>{
   from=e.GetPosition(scene);var el=Hit(scene,from);if(el==null)return;
   var tag=(string)el.Tag;whole=tag[0]=='G';key=tag.Substring(1);
   if(!whole){
    var item=draft.Items.First(t=>Data.CI.Equals(t.Path,key));
    if(!item.CanMove){status.Text="Этот значок не выбран.";key=null;return;}
    if((Keyboard.Modifiers&ModifierKeys.Alt)!=0){key=item.Group;whole=true;}
   }
   if(whole&&draft.Items.Any(t=>t.Group==key&&!t.CanMove)){key=null;status.Text="Выберите группу целиком.";return;}
   scene.CaptureMouse();e.Handled=true;
  };
  scene.MouseMove+=(o,e)=>{
   if(key==null||!scene.IsMouseCaptured)return;
   Point p=e.GetPosition(scene);var dv=p-from;
   if(ghost==null&&dv.Length>7){
    var r=draft.Box(draft.Items.Where(t=>whole?t.Group==key:Data.CI.Equals(t.Path,key)));
    ox=r.X-layout.Area.Left;oy=r.Y-layout.Area.Top;
    ghost=new Border{Width=r.Width,Height=r.Height,CornerRadius=new CornerRadius(12),BorderThickness=new Thickness(3),BorderBrush=Brushes.White,Background=Ink("#555F84FF"),IsHitTestVisible=false};
    ghost.Child=new TextBlock{Text=whole?key:"↗",FontSize=whole?24:40,VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center,Foreground=Brushes.White,TextTrimming=TextTrimming.CharacterEllipsis};
    scene.Children.Add(ghost);
   }
   if(ghost==null)return;
   Canvas.SetLeft(ghost,ox+dv.X);Canvas.SetTop(ghost,oy+dv.Y);
   var target=Hit(scene,p);
   if(!whole&&target!=null){
    string tag=(string)target.Tag;var dest=tag[0]=='G'?tag.Substring(1):draft.Items.First(t=>Data.CI.Equals(t.Path,tag.Substring(1))).Group;
    status.Text=draft.Items.First(t=>Data.CI.Equals(t.Path,key)).Group==dest?"Изменить порядок в группе «"+dest+"»":"Перенести в группу «"+dest+"»";
   }else status.Text=whole?"Перемещение группы «"+key+"»":"Перенесите на значок другой группы или в соседнюю ячейку.";
  };
  scene.LostMouseCapture+=delegate{if(ghost!=null)scene.Children.Remove(ghost);ghost=null;key=null;};
  scene.MouseLeftButtonUp+=(o,e)=>{
   if(key==null)return;
   var p=e.GetPosition(scene);string moving=key;bool active=ghost!=null;
   scene.ReleaseMouseCapture();if(!active)return;
   if(p.X<0||p.Y<0||p.X>=scene.Width||p.Y>=scene.Height){status.Text="Перенос отменён.";return;}
   var changed=draft.Copy();string error;
   if(whole)error=changed.Move(moving,(int)Math.Round((p.X-from.X)/layout.Step.X),(int)Math.Round((p.Y-from.Y)/layout.Step.Y));
   else{
    var target=Hit(scene,p);string tag=target==null?null:(string)target.Tag;
    var abs=new Point(p.X+layout.Area.Left,p.Y+layout.Area.Top);string group=null;
    if(tag!=null&&tag[0]=='G')group=tag.Substring(1);
    if(tag!=null&&tag[0]=='I'){
     var tile=draft.Items.First(t=>Data.CI.Equals(t.Path,tag.Substring(1)));
     abs=new Point(tile.At.X+1,tile.At.Y+1);
    }
    error=changed.Drop(moving,abs,group);
   }
   if(error!=null){status.Text=error;return;}
   steps.Push(draft);draft=changed;update();status.Text="Изменения в черновике. «Применить» сохранит новый порядок и группы.";
  };
 }
}
