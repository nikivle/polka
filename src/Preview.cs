
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Interop;
using Microsoft.Win32;

partial class DesktopPreview {
 [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
 struct FileInfoIcon{
  public IntPtr icon; public int index;public uint attributes;
  [MarshalAs(UnmanagedType.ByValTStr,SizeConst=260)] public string name;
  [MarshalAs(UnmanagedType.ByValTStr,SizeConst=80)] public string type;
 }
 [DllImport("shell32.dll",CharSet=CharSet.Unicode)] static extern IntPtr SHGetFileInfo(IntPtr path,uint attr,out FileInfoIcon info,uint size,uint flags);
 [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr icon);
 class Tile{public string Name,Path,Category;public XY Pt;public ImageSource Icon;}
 readonly List<Tile> tiles=new List<Tile>();
 readonly GridLayout layout;
 static Brush Ink(string color){
  var brush=(Brush)new BrushConverter().ConvertFromString(color);brush.Freeze();return brush;
 }
 public int Loaded {get{return tiles.Count(t=>t.Icon!=null);}}
 public DesktopPreview(IEnumerable<Entry> entries){
  var labels=entries.GroupBy(e=>e.PathName,Data.CI).ToDictionary(g=>g.Key,g=>g.First(),Data.CI);
  using(var view=new DesktopView()){
   layout=new GridLayout(view);
   foreach(var kv in view.Items){
    Entry entry;labels.TryGetValue(kv.Key,out entry);
    var t=new Tile{Path=kv.Key,Pt=view.Points[kv.Key],Name=entry!=null?entry.Name:kv.Key.StartsWith("::")?"Windows":Path.GetFileName(kv.Key),Category=entry==null?"":entry.Category};
    FileInfoIcon info;
    if(SHGetFileInfo(kv.Value,0,out info,(uint)Marshal.SizeOf(typeof(FileInfoIcon)),0x100|0x200|8)!=IntPtr.Zero){
     if(!String.IsNullOrEmpty(info.name)&&(entry==null||!entry.Shortcut))t.Name=info.name;
     if(info.icon!=IntPtr.Zero){
      try{var img=Imaging.CreateBitmapSourceFromHIcon(info.icon,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());img.Freeze();t.Icon=img;}catch{}
      finally{DestroyIcon(info.icon);}
     }
    }
    tiles.Add(t);
   }
  }
 }
 public bool ShowGroups;
 void DrawGroups(Canvas surface,Dictionary<string,XY> changes){
  var a=layout.Area;var step=layout.Step;
  var reserved=new List<System.Drawing.Rectangle>();
  var groups=tiles.Where(t=>!String.IsNullOrEmpty(t.Category)).GroupBy(t=>t.Category).ToList();
  Func<Tile,XY> at=t=>changes.ContainsKey(t.Path)?changes[t.Path]:t.Pt;
  Func<XY,System.Drawing.Rectangle> cell=p=>DesktopFrames.Cell(p,step);
  foreach(var t in tiles)if(a.Contains(at(t).X,at(t).Y))reserved.Add(cell(at(t)));
  foreach(var group in groups){
   var rects=group.Select(at).Where(p=>a.Contains(p.X,p.Y)).Select(cell).ToList();
   if(rects.Count==0)continue;
   var bounds=rects.Aggregate(System.Drawing.Rectangle.Union);
   bounds.Intersect(a);
   if(tiles.Any(t=>t.Category!=group.Key&&bounds.IntersectsWith(cell(at(t)))))continue;
   var box=new Rect(bounds.X-a.Left,bounds.Y-a.Top,bounds.Width,bounds.Height);
   var style=Prefs.Get(group.Key);
   if(style.Hidden)continue;
   var title=style.Title(group.Key,Prefs.Locked);var fs=style.Font(step);
   var block=FrameOptions.Picture(bounds,group.Key,style,false,title,fs);
   Canvas.SetLeft(block,box.X);Canvas.SetTop(block,box.Y);surface.Children.Add(block);
   if(style.NoCaption)continue;
   var badge=DesktopFrames.Caption(bounds,a,reserved,title,fs,style.Position);
   if(badge.IsEmpty)continue;
   reserved.Add(badge);
   var label=FrameOptions.Picture(badge,group.Key,style,true,title,fs);label.ToolTip=group.Key;
   Canvas.SetLeft(label,badge.X-a.Left);Canvas.SetTop(label,badge.Y-a.Top);surface.Children.Add(label);
  }
 }
 public Canvas Draw(Dictionary<string,XY> changes){
  var a=layout.Area;var step=layout.Step;
  var gradient=new LinearGradientBrush(Color.FromRgb(34,47,83),Color.FromRgb(19,26,54),43);
  gradient.GradientStops.Insert(1,new GradientStop(Color.FromRgb(46,58,105),.48));
  var scene=new Canvas{Width=a.Width,Height=a.Height,ClipToBounds=true,Background=gradient};
  if(layout.Screens.Length>1)foreach(var screen in layout.Screens){
   var edge=new Border{BorderBrush=Ink("#80B9D9FF"),BorderThickness=new Thickness(3),Width=screen.Width,Height=screen.Height,IsHitTestVisible=false};
   Canvas.SetLeft(edge,screen.X-a.X);Canvas.SetTop(edge,screen.Y-a.Y);scene.Children.Add(edge);
  }
  if(ShowGroups&&changes!=null)DrawGroups(scene,changes);
  foreach(var t in tiles){
   XY p=t.Pt;if(changes!=null&&changes.ContainsKey(t.Path))p=changes[t.Path];
   if(!a.Contains(p.X,p.Y))continue;
   double width=step.X-2,size=Math.Min(step.X*.61,step.Y*.48);
   var stack=new StackPanel{Tag="I"+t.Path,Background=Brushes.Transparent,Width=width,ToolTip=t.Name+(t.Category==""?"":"   ·   "+t.Category)+"\n"+p};
   if(t.Icon!=null)stack.Children.Add(new Image{Source=t.Icon,Height=size,Width=size,Stretch=Stretch.Uniform,Margin=new Thickness(0,2,0,4)});
   else stack.Children.Add(new TextBlock{Text="\uE8A5",Height=size+6,FontFamily=new FontFamily("Segoe MDL2 Assets"),FontSize=size*.72,Foreground=Brushes.White,HorizontalAlignment=HorizontalAlignment.Center});
   double fs=Math.Min(step.Y*.145,step.X*.17);
   var label=new TextBlock{Text=t.Name,TextAlignment=TextAlignment.Center,Foreground=Brushes.White,TextWrapping=TextWrapping.Wrap,TextTrimming=TextTrimming.CharacterEllipsis,FontSize=fs,MaxHeight=fs*2.65,LineHeight=fs*1.27,LineStackingStrategy=LineStackingStrategy.BlockLineHeight};
   stack.Children.Add(label);Canvas.SetLeft(stack,Math.Max(0,Math.Min(a.Width-width,p.X-a.Left-(width-size)/2)));Canvas.SetTop(stack,p.Y-a.Top);scene.Children.Add(stack);
  }
  return scene;
 }
 public void Export(string file,Dictionary<string,XY> changes){
  var c=Draw(changes);var size=new Size(c.Width,c.Height);c.Measure(size);c.Arrange(new Rect(size));c.UpdateLayout();
  var bmp=new RenderTargetBitmap((int)c.Width,(int)c.Height,96,96,PixelFormats.Pbgra32);bmp.Render(c);
  var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bmp));
  using(var stream=File.Create(file))encoder.Save(stream);
 }
 public int Variant;
 public Func<int,Board> Rearrange;
 public Action<bool> SwitchTheme;
 public FramePrefs Prefs=new FramePrefs();
 public bool Confirm(Window parent,Batch batch,bool undo){
  var bounds=SystemParameters.WorkArea;
  var map=batch.Items.Where(c=>!undo||c.Done).ToDictionary(c=>c.From,c=>undo?c.Before:c.After,Data.CI);
  var win=new Window{Title="Предпросмотр рабочего стола",Owner=parent,Width=Math.Min(1350,bounds.Width),Height=Math.Min(885,bounds.Height),MinWidth=720,MinHeight=480,WindowStartupLocation=WindowStartupLocation.CenterOwner,FontFamily=parent.FontFamily,FontSize=14};
  Theme.Dialog(win,parent,"Root");
  var panel=new DockPanel{Margin=new Thickness(22)};win.Content=panel;
  var top=new DockPanel{Margin=new Thickness(0,0,0,15)};DockPanel.SetDock(top,Dock.Top);panel.Children.Add(top);
  var before=new Button{Content="Сейчас",Style=(Style)parent.Resources[typeof(Button)]};
  var after=new Button{Content="После",Style=(Style)parent.Resources[typeof(Button)],Margin=new Thickness(6,0,0,0)};
  var tabs=new StackPanel{Orientation=Orientation.Horizontal};tabs.Children.Add(before);tabs.Children.Add(after);
  DockPanel.SetDock(tabs,Dock.Right);top.Children.Add(tabs);
  var header=new StackPanel();
  var title=new TextBlock{FontSize=23,FontWeight=FontWeights.SemiBold};header.Children.Add(title);
  header.Children.Add(new TextBlock{Text="Экраны · "+layout.Screens.Length+"   ·   "+layout.Area.Width+" × "+layout.Area.Height+"   ·   Наведите на значок, чтобы увидеть название и позицию.",FontSize=13,Margin=new Thickness(0,4,0,0),TextWrapping=TextWrapping.Wrap});
  top.Children.Add(header);
  var bottom=new DockPanel{Margin=new Thickness(0,16,0,0)};DockPanel.SetDock(bottom,Dock.Bottom);panel.Children.Add(bottom);
  var action=new Button{Content=undo?"Восстановить":"Применить",Style=(Style)parent.Resources["Primary"],Margin=new Thickness(10,0,0,0)};
  action.Click+=delegate{if(draft!=null)draft.Prepare(batch,Options);win.DialogResult=true;};
  DockPanel.SetDock(action,Dock.Right);bottom.Children.Add(action);
  var back=new Button{Content="Назад",IsCancel=true,Style=(Style)parent.Resources[typeof(Button)]};
  DockPanel.SetDock(back,Dock.Right);bottom.Children.Add(back);
  bool future=true;
  var save=new Button{Content="Сохранить PNG",Style=(Style)parent.Resources[typeof(Button)],Margin=new Thickness(0,0,18,0)};
  save.Click+=delegate{
   var d=new SaveFileDialog{Filter="Изображение PNG|*.png",FileName=future?"Полка — после.png":"Полка — сейчас.png"};
   if(d.ShowDialog(win)==true)try{Export(d.FileName,future?map:null);}catch(Exception ex){MessageBox.Show(win,ex.Message);}
  };DockPanel.SetDock(save,Dock.Left);bottom.Children.Add(save);
  bottom.Children.Add(new TextBlock{Text=Rearrange!=null?"Выделите рамкой или Ctrl + щелчок. Тяните группу за название или с Alt.":"Фон и размер значков условные.",VerticalAlignment=VerticalAlignment.Center,TextWrapping=TextWrapping.Wrap,FontSize=13});
  var highlight=new CheckBox{Content="Группы",VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(16,0,6,0),IsChecked=ShowGroups};
  var chooser=new ComboBox{Width=235,Height=36,Style=(Style)parent.Resources[typeof(ComboBox)],ItemsSource=Smart.Presets,SelectedIndex=Variant};
  var description=new TextBlock{VerticalAlignment=VerticalAlignment.Center,TextWrapping=TextWrapping.Wrap,FontSize=13,Margin=new Thickness(15,0,0,0)};
  var prev=new Button{Content="←",Style=(Style)parent.Resources[typeof(Button)],Margin=new Thickness(0,0,7,0)};
  var nextButton=new Button{Content="→",Style=(Style)parent.Resources[typeof(Button)],Margin=new Thickness(7,0,0,0)};
  if(Rearrange!=null){
   var variants=new DockPanel{Margin=new Thickness(0,0,0,14)};
   variants.Children.Add(prev);variants.Children.Add(chooser);variants.Children.Add(nextButton);variants.Children.Add(highlight);variants.Children.Add(description);
   DockPanel.SetDock(variants,Dock.Top);panel.Children.Add(variants);description.Text=Smart.Hints[Variant];
  }
  var undoButton=new Button{Content="Шаг назад",Style=(Style)parent.Resources[typeof(Button)],Margin=new Thickness(6,0,0,0),ToolTip="Отменить правку (Ctrl+Z)"};
  if(Rearrange!=null){
   tabs.Children.Add(undoButton);
   draft=Rearrange(Variant);if(draft==null)return false;
  }
  var viewbox=new Viewbox{Stretch=Stretch.Uniform};
  var viewport=new ScrollViewer{VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,Content=viewbox};
  double zoom=1;
  Action resize=delegate{
   if(viewport.ActualWidth<30||viewport.ActualHeight<30)return;
   viewbox.Width=Math.Max(1,viewport.ActualWidth-22)*zoom;viewbox.Height=Math.Max(1,viewport.ActualHeight-22)*zoom;
  };
  viewport.SizeChanged+=delegate{resize();};
  var tools=new WrapPanel{Margin=new Thickness(0,0,0,8)};
  DockPanel.SetDock(tools,Dock.Top);panel.Children.Add(tools);
  Func<string,string,Button> tool=(text,tip)=>{
   var btn=new Button{Content=text,ToolTip=tip,Style=(Style)parent.Resources[typeof(Button)],Margin=new Thickness(0,0,6,4),Height=30,Padding=new Thickness(9,0,9,0)};
   tools.Children.Add(btn);return btn;
  };
  var minus=tool("−","Отдалить");var normal=tool("100%","Вписать");var plus=tool("+","Увеличить");
  Action<double> scale=value=>{zoom=Math.Min(4,Math.Max(1,value));normal.Content=(int)(zoom*100)+"%";resize();};
  minus.Click+=delegate{scale(zoom-.25);};plus.Click+=delegate{scale(zoom+.25);};normal.Click+=delegate{scale(1);};
  panel.Children.Add(viewport);
  Button repeat=null;
  if(Rearrange!=null){
   repeat=tool("Повторить","Ctrl+Y");
   var across=tool("В ряд","Выровнять выделенные значки по горизонтали");
   var down=tool("В столбец","Выровнять выделенные значки по вертикали");
   var name=new ComboBox{IsEditable=true,Width=153,Height=30,Margin=new Thickness(4,0,4,4),ItemsSource=Options.GroupNames.Concat(draft.Items.Select(x=>x.Group)).Where(x=>x!="").Distinct().ToList(),ToolTip="Введите название или выберите существующую группу"};
   tools.Children.Add(name);
   var group=tool("В группу","Назначить группу выделенным значкам");
   Action<int,string> transform=(line,label)=>{
    if(!future)return;
    var change=draft.Copy();var problem=change.Transform(selection,0,0,line,label);
    if(problem!=null){description.Text=problem;return;}
    CommitDraft(change);description.Text="Изменения в черновике";
   };
   across.Click+=delegate{transform(1,null);};down.Click+=delegate{transform(2,null);};
   group.Click+=delegate{
    string text=name.Text.Trim();
    if(text.Length==0||text.Length>42){description.Text="Введите название до 42 символов.";return;}
    transform(0,text);
   };
   var compare=tool("Сравнить","Три соседних варианта рядом");
   compare.Click+=delegate{
    var modal=new Window{Owner=win,Width=win.ActualWidth*.94,Height=win.ActualHeight*.70,WindowStartupLocation=WindowStartupLocation.CenterOwner,Title="Выберите раскладку"};
    Theme.Dialog(modal,parent,"Surface");
    var cards=new System.Windows.Controls.Primitives.UniformGrid{Columns=3,Rows=1,Margin=new Thickness(10)};
    modal.Content=cards;
    var original=tiles.Select(t=>t.Category).ToArray();
    int choice=-1;
    try{
     for(int i=0;i<3;i++){
      int index=(Variant+i)%Smart.Presets.Length;
      var plan=index==Variant?draft:drafts.ContainsKey(index)?drafts[index]:Rearrange(index);
      var card=new DockPanel{Margin=new Thickness(6)};
      var accept=new Button{Content=Smart.Presets[index],Style=(Style)parent.Resources[typeof(Button)],IsEnabled=plan!=null,Margin=new Thickness(0,0,0,8)};
      accept.Click+=delegate{choice=index;modal.DialogResult=true;};
      DockPanel.SetDock(accept,Dock.Top);card.Children.Add(accept);cards.Children.Add(card);
      if(plan==null){card.Children.Add(new TextBlock{Text="Недостаточно места"});continue;}
      var byPath=plan.Items.ToDictionary(t=>t.Path,Data.CI);
      foreach(var tile in tiles){Board.Item entry;if(byPath.TryGetValue(tile.Path,out entry))tile.Category=entry.Group;}
      card.Children.Add(new Viewbox{Child=Draw(plan.Map())});
     }
     modal.ShowDialog();
    }finally{for(int i=0;i<tiles.Count;i++)tiles[i].Category=original[i];cards.Children.Clear();}
    if(choice>=0)chooser.SelectedIndex=choice;
   };
  }
  Action<bool> render=next=>{
   future=next;before.SetResourceReference(Control.BackgroundProperty,next?"Surface":"Tint");after.SetResourceReference(Control.BackgroundProperty,next?"Tint":"Surface");
   int count=map.Count;
   if(draft!=null){
    map=draft.Map();count=draft.Items.Count(t=>!t.Current.Equals(t.At));
    var edits=draft.Items.ToDictionary(k=>k.Path,Data.CI);
    foreach(var t in tiles){Board.Item edit;if(edits.TryGetValue(t.Path,out edit))t.Category=next?edit.Group:edit.InitialGroup;}
    repeat.IsEnabled=next&&redo.Count>0;
   }
   title.Text=next?(undo?"Восстановление":"Новая раскладка")+"    ·    "+count:"Текущее расположение";
   var scene=Draw(next?map:null);viewbox.Child=scene;
   if(next&&draft!=null)BindDrag(scene,description);
   undoButton.IsEnabled=next&&steps.Count!=0;action.IsEnabled=next&&(count>0||(draft!=null&&draft.Changed));
  };
  if(Rearrange!=null){
   update=()=>render(true);
   undoButton.Click+=delegate{if(steps.Count>0){redo.Push(draft);draft=steps.Pop();render(true);description.Text="Предыдущий шаг восстановлен."; }};
   repeat.Click+=delegate{if(redo.Count>0){steps.Push(draft);draft=redo.Pop();render(true);description.Text="Действие повторено.";}};
   win.PreviewKeyDown+=(o,e)=>{if(e.Key==System.Windows.Input.Key.Y&&System.Windows.Input.Keyboard.Modifiers==System.Windows.Input.ModifierKeys.Control&&repeat.IsEnabled){repeat.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));e.Handled=true;}};
   win.PreviewKeyDown+=(o,e)=>{if(e.Key==System.Windows.Input.Key.Z&&System.Windows.Input.Keyboard.Modifiers==System.Windows.Input.ModifierKeys.Control&&undoButton.IsEnabled){undoButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));e.Handled=true;}};
   highlight.Click+=delegate{ShowGroups=highlight.IsChecked==true;render(true);};
   prev.Click+=delegate{chooser.SelectedIndex=(Variant+Smart.Presets.Length-1)%Smart.Presets.Length;};
   nextButton.Click+=delegate{chooser.SelectedIndex=(Variant+1)%Smart.Presets.Length;};
   chooser.SelectionChanged+=delegate{
    int index=chooser.SelectedIndex;if(index==Variant||index<0)return;
    var proposal=Rearrange(index);if(proposal==null){chooser.SelectedIndex=Variant;MessageBox.Show(win,"Недостаточно места для этой схемы.");return;}
    drafts[Variant]=draft;draft=drafts.ContainsKey(index)?drafts[index]:proposal;steps.Clear();redo.Clear();selection.Clear();
    Variant=index;description.Text=Smart.Hints[Variant];
    map=batch.Items.ToDictionary(c=>c.From,c=>c.After,Data.CI);
    render(true);
   };
  }
  before.Click+=delegate{render(false);};after.Click+=delegate{render(true);};render(true);
  SwitchTheme=night=>{if(Options!=null){Prefs=Options.Frames.Profile(night);render(future);}};
  try{return win.ShowDialog()==true;}
  finally{
   SwitchTheme=null;viewbox.Child=null;win.Content=null;drafts.Clear();steps.Clear();redo.Clear();selection.Clear();draft=null;update=null;
   tiles.Clear();Rearrange=null;
  }
 }
}