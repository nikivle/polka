
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Runtime.InteropServices;
using System.IO;
using System.Threading;
using System.Windows.Threading;

static class FrameOptions {
 static readonly string[] colors={"A4C2FF","88D4FF","6EEAD6","8DC7FF","FFADD4","94E6B6","C3A6FF","D5B1FA","FFCA82","83E9F2","98D1FF","FDD6A2","95C3FA","BBC5FF","CECEF5","FCA7B1"};
 public static string BaseColor(string name){return colors[Math.Min(colors.Length-1,Smart.Priority(name))];}
 internal static System.Windows.Controls.Image Picture(System.Drawing.Rectangle r,string group,FrameStyle s,bool badge,string text,float size){
  var img=new Image{Width=r.Width,Height=r.Height,Stretch=Stretch.Fill,Uid=badge?"Caption":"Outline",Tag="G"+group,Cursor=System.Windows.Input.Cursors.SizeAll};
  using(var bmp=DesktopFrames.Frame(r,group,s,badge,text,size)){
   var data=bmp.LockBits(new System.Drawing.Rectangle(0,0,r.Width,r.Height),System.Drawing.Imaging.ImageLockMode.ReadOnly,System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
   try{
    var src=System.Windows.Media.Imaging.BitmapSource.Create(r.Width,r.Height,96,96,PixelFormats.Pbgra32,null,data.Scan0,data.Stride*r.Height,data.Stride);
    src.Freeze();img.Source=src;
   }finally{bmp.UnlockBits(data);}
  }
  System.Windows.Automation.AutomationProperties.SetName(img,text);
  return img;
 }
 public static bool Show(Window w,FramePrefs prefs,IEnumerable<string> groups,string initial){
  var editor=new FrameEditor(w,prefs,groups,initial);
  return editor.Edit(prefs);
 }
}

sealed class FrameEditor {
 readonly Window win;
 readonly FramePrefs draft;
 readonly List<string> names;
 readonly ComboBox scope,channel,pattern,place;
 readonly CheckBox enabled,locked,visible,caption;
 readonly TextBox alias;
 readonly Canvas sample;
 readonly List<Button> chips=new List<Button>();
 bool loading;
 static readonly FrameStyle[] presets={
  new FrameStyle(),
  new FrameStyle{Fill=0,Stroke=100,Radius=5,LabelFill=55},
  new FrameStyle{Fill=5,Stroke=92,Radius=10,Pattern=1,LabelFill=80},
  new FrameStyle{Fill=30,Stroke=45,Thickness=1,Radius=24,LabelFill=95}
 };
 readonly string[] palette={"A4C2FF","8DC7FF","6EEAD6","A6E782","FFD678","FF9D81","FFADD4","C3A6FF","FFFFFF","171E32"};
 static Brush Ink(string hex){return (Brush)new BrushConverter().ConvertFromString(hex);}
 T Get<T>(string n) where T:FrameworkElement{return (T)win.FindName(n);}
 string Key{get{return names[Math.Max(0,scope.SelectedIndex)];}}
 string Group{get{return Key==""?"Браузеры":Key;}}
 static int Limit(int n,int hi){return Math.Max(0,Math.Min(hi,n));}
 public FrameEditor(Window parent,FramePrefs settings,IEnumerable<string> groups,string initial){
  using(var xml=typeof(FrameEditor).Assembly.GetManifestResourceStream("Appearance.xaml"))win=(Window)System.Windows.Markup.XamlReader.Load(xml);
  Theme.Dialog(win,parent,"Root");
  if(settings.Separate)win.Title+=settings.EditingDark?" · Тёмная тема":" · Светлая тема";
  win.Owner=parent;
  var area=SystemParameters.WorkArea;
  win.MinHeight=Math.Min(area.Height,win.MinHeight);win.Height=Math.Min(area.Height,win.Height);
  win.MinWidth=Math.Min(area.Width,win.MinWidth);win.Width=Math.Min(area.Width,win.Width);
  draft=settings.Draft();
  names=new[]{""}.Concat(groups.Concat(draft.Styles.Select(s=>s.Group)).Where(t=>!String.IsNullOrWhiteSpace(t)).Distinct().OrderBy(Smart.Priority).ThenBy(t=>t)).ToList();
  scope=Get<ComboBox>("Scope");channel=Get<ComboBox>("Channel");pattern=Get<ComboBox>("Pattern");place=Get<ComboBox>("Placement");
  enabled=Get<CheckBox>("Enabled");locked=Get<CheckBox>("Locked");visible=Get<CheckBox>("VisibleFrame");caption=Get<CheckBox>("ShowLabel");
  alias=Get<TextBox>("Alias");sample=Get<Canvas>("Sample");
  enabled.IsChecked=draft.Enabled;locked.IsChecked=draft.Locked;
  scope.ToolTip="Выберите все группы или одну для индивидуальной настройки";
  scope.ItemsSource=names.Select(n=>n==""?"Все группы":n).ToList();scope.SelectedIndex=Math.Max(0,names.IndexOf(initial));
  channel.ItemsSource=new[]{"Заливка","Граница","Текст","Фон подписи"};channel.SelectedIndex=0;
  pattern.ItemsSource=new[]{"Сплошная линия","Штриховая линия","Точки"};
  place.ItemsSource=new[]{"Снизу","Сверху","Справа","Слева"};
  scope.SelectionChanged+=delegate{Load();};
  channel.SelectionChanged+=delegate{if(!loading)Render();};
  pattern.SelectionChanged+=delegate{if(pattern.SelectedIndex>=0)Change(s=>s.Pattern=pattern.SelectedIndex);};
  place.SelectionChanged+=delegate{if(place.SelectedIndex>=0)Change(s=>s.Position=place.SelectedIndex);};
  enabled.Click+=delegate{Render();};locked.Click+=delegate{Render();};
  visible.Click+=delegate{if(Key!="")Change(s=>s.Hidden=visible.IsChecked!=true);};
  caption.Click+=delegate{Change(s=>s.NoCaption=caption.IsChecked!=true);};
  var symbols=Get<ComboBox>("Symbol");
  symbols.ItemsSource=new[]{"Без значка","★","♫","◆","☀","☁","✦","✓","⚙","♥","☕","✎","▶"};
  symbols.SelectionChanged+=delegate{if(!loading&&symbols.SelectedIndex>=0)Change(s=>s.Symbol=symbols.SelectedIndex==0?null:symbols.SelectedItem.ToString());};
  foreach(string option in new[]{"Pinned","Folded","Hover","Shadow","Animate","AcceptDrop"}){
   var field=typeof(FrameStyle).GetField(option);var toggle=Get<CheckBox>(option);
   toggle.Click+=delegate{Change(s=>field.SetValue(s,toggle.IsChecked==true));};
  }
  alias.TextChanged+=delegate{if(Key!="")Change(s=>s.Alias=alias.Text.Trim());};
  Bind("Fill",(s,n)=>s.Fill=100-n);
  Bind("Stroke",(s,n)=>s.Stroke=100-n);
  Bind("Weight",(s,n)=>s.Thickness=n);
  Bind("Radius",(s,n)=>s.Radius=n);
  Bind("Font",(s,n)=>s.FontPixels=n==9?0:n);
  Bind("Back",(s,n)=>s.LabelFill=100-n);
  foreach(string hex in palette){
   string c=hex;
   var sw=new Button{Height=29,Padding=new Thickness(0),Margin=new Thickness(2,0,2,0),Background=Ink("#"+c),ToolTip="#"+c};
   System.Windows.Automation.AutomationProperties.SetName(sw,"Цвет #"+c);
   sw.Click+=delegate{SetColor(c);};chips.Add(sw);Get<System.Windows.Controls.Primitives.UniformGrid>("Palette").Children.Add(sw);
  }
  Get<Button>("Auto").Click+=delegate{SetColor(null);};
  Get<Button>("Custom").Click+=delegate{
   using(var dialog=new System.Windows.Forms.ColorDialog{FullOpen=true,Color=System.Drawing.ColorTranslator.FromHtml("#"+CurrentColor())}){
    if(dialog.ShowDialog()==System.Windows.Forms.DialogResult.OK)SetColor((dialog.Color.ToArgb()&0xffffff).ToString("X6"));
   }
  };
  for(int i=0;i<4;i++){
   int index=i;
   Get<Button>("Preset"+i).Click+=delegate{
    Change(s=>{
     var t=presets[index];s.Fill=t.Fill;s.Stroke=t.Stroke;s.Thickness=t.Thickness;
     s.Radius=t.Radius;s.Pattern=t.Pattern;s.LabelFill=t.LabelFill;
    });Load();
   };
  }
  Get<Button>("Reset").Click+=delegate{draft.Styles.RemoveAll(t=>Key==""||t.Group==Key);Load();};
  Get<Button>("Save").Click+=delegate{win.DialogResult=true;};
  Load();
 }
 public bool Edit(FramePrefs target){
  if(win.ShowDialog()!=true)return false;
  target.Enabled=enabled.IsChecked==true;target.Locked=locked.IsChecked==true;target.Styles=draft.Styles;
  return true;
 }
 void Bind(string id,Action<FrameStyle,int> write){
  var slider=Get<Slider>(id);
  slider.ValueChanged+=delegate{Change(s=>write(s,(int)slider.Value));};
 }
 void Change(Action<FrameStyle> apply){
  if(loading)return;
  var style=draft.Styles.Find(t=>t.Group==Key);
  if(style==null){style=draft.Get(Key).Copy();style.Group=Key;draft.Styles.Add(style);}
  if(Key==""){foreach(var row in draft.Styles)apply(row);}else apply(style);
  Render();
 }
 void Load(){
  loading=true;
  try{
   var s=draft.Get(Key);
   pattern.SelectedIndex=Limit(s.Pattern,2);place.SelectedIndex=Limit(s.Position,3);
   Get<Slider>("Fill").Value=100-s.Fill;Get<Slider>("Stroke").Value=100-s.Stroke;
   Get<Slider>("Weight").Value=s.Thickness;Get<Slider>("Radius").Value=s.Radius;
   Get<Slider>("Font").Value=s.FontPixels==0?9:s.FontPixels;Get<Slider>("Back").Value=100-s.LabelFill;
   foreach(string option in new[]{"Pinned","Folded","Hover","Shadow","Animate","AcceptDrop"})
    Get<CheckBox>(option).IsChecked=(bool)typeof(FrameStyle).GetField(option).GetValue(s);
   Get<ComboBox>("Symbol").SelectedIndex=Math.Max(0,Get<ComboBox>("Symbol").Items.IndexOf(s.Symbol));
   visible.IsChecked=!s.Hidden;caption.IsChecked=!s.NoCaption;alias.Text=s.Alias??"";
   alias.IsEnabled=visible.IsEnabled=Key!="";
   visible.Content=Key==""?"Для всех групп":"Показывать рамку этой группы";
   if(Key==""){visible.Visibility=Visibility.Collapsed;alias.Visibility=Visibility.Collapsed;}else visible.Visibility=alias.Visibility=Visibility.Visible;
   Get<TextBlock>("AliasTitle").Text=Key==""?"Для отдельной рамки выберите группу в списке выше.":"Своя подпись (необязательно)";
   Get<TextBlock>("AliasTitle").TextWrapping=TextWrapping.Wrap;
   alias.ToolTip="Оставьте поле пустым, чтобы вернуть название «"+Key+"».";
  }finally{loading=false;}
  Render();
 }
 string CurrentColor(){
  var st=draft.Get(Key);
  switch(channel.SelectedIndex){
   case 1:return st.LineColor??st.Tint(Group);
   case 2:return st.TextColor??st.Tint(Group);
   case 3:return st.LabelColor??"101628";
   default:return st.Tint(Group);
  }
 }
 void SetColor(string value){
  Change(s=>{switch(channel.SelectedIndex){
   case 1:s.LineColor=value;break;
   case 2:s.TextColor=value;break;
   case 3:s.LabelColor=value;break;
   default:s.Color=value;break;
  }});
 }
 void Value(string key,string unit){Get<TextBlock>(key+"Value").Text=((int)Get<Slider>(key).Value)+unit;}
 void Render(){
  var s=draft.Get(Key);string selected=CurrentColor();
  for(int i=0;i<chips.Count;i++){
   bool active=String.Equals(palette[i],selected,StringComparison.OrdinalIgnoreCase);
   chips[i].BorderThickness=new Thickness(active?3:1);
   chips[i].SetResourceReference(Control.BorderBrushProperty,active?"Link":"Edge");
  }
  Value("Fill"," %");Value("Stroke"," %");Value("Weight"," px");Value("Radius"," px");Value("Font"," px");Value("Back"," %");
  if(s.FontPixels==0)Get<TextBlock>("FontValue").Text="Авто";
  place.IsEnabled=Get<Slider>("Font").IsEnabled=Get<Slider>("Back").IsEnabled=!s.NoCaption;
  for(int i=0;i<4;i++){
   var btn=Get<Button>("Preset"+i);
   var t=presets[i];
   bool match=s.Fill==t.Fill&&s.Stroke==t.Stroke&&s.Thickness==t.Thickness&&s.Radius==t.Radius
     &&s.Pattern==t.Pattern&&s.LabelFill==t.LabelFill;
   btn.SetResourceReference(Control.ForegroundProperty,match?"Link":"Body");
   btn.SetResourceReference(Control.BackgroundProperty,match?"Tint":"Surface");
   btn.SetResourceReference(Control.BorderBrushProperty,match?"Link":"Edge");
  }
  string info=enabled.IsChecked!=true?"Рамки выключены. Оформление сохранится.":s.Hidden?"Эта рамка скрыта. Значки останутся на своих местах.":s.NoCaption?"Без подписи группу можно двигать в предпросмотре с Alt.":locked.IsChecked==true?"Перенос за подпись заблокирован.":Key==""?"Изменённые параметры применятся ко всем группам.":"Изменения коснутся только этой группы.";
  Get<TextBlock>("Note").Text=info;
  DrawSample(s);
 }
 void DrawSample(FrameStyle s){
  sample.Children.Clear();
  bool on=enabled.IsChecked==true&&!s.Hidden;
  bool side=s.Position>=2&&!s.NoCaption;
  var box=side?new System.Drawing.Rectangle(s.Position==2?12:208,12,100,174):new System.Drawing.Rectangle(28,s.Position==1&&!s.NoCaption?68:(s.NoCaption?44:22),264,110);
  float fs=s.Font(new XY{X=93,Y=122});
  string title=s.Title(Group,locked.IsChecked==true);
  if(on){
   var frame=FrameOptions.Picture(box,Group,s,false,title,fs);
   Canvas.SetLeft(frame,box.Left);Canvas.SetTop(frame,box.Top);sample.Children.Add(frame);
   if(!s.NoCaption){
    var badge=DesktopFrames.Caption(box,new System.Drawing.Rectangle(0,0,320,198),new List<System.Drawing.Rectangle>{box},title,fs,s.Position);
    if(badge.IsEmpty){
     int h=(int)(fs*1.8);
     badge=new System.Drawing.Rectangle(s.Position==2?118:8,99-h/2,194,h);
    }
    var label=FrameOptions.Picture(badge,Group,s,true,title,fs);
    Canvas.SetLeft(label,badge.Left);Canvas.SetTop(label,badge.Top);sample.Children.Add(label);
   }
  }
  var glyphs=new[]{"\uE774","\uE838","\uE8A5"};
  var colors=new[]{"#6961E6","#F19B43","#208FA4"};
  for(int i=0;i<(side?2:3);i++){
   var icon=new Border{Width=44,Height=44,CornerRadius=new CornerRadius(12),Background=Ink(colors[i]),
    Child=new TextBlock{Foreground=Brushes.White,FontFamily=new FontFamily("Segoe MDL2 Assets"),FontSize=23,Text=glyphs[i],
     VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center}};
   double x=side?box.Left+28:box.Left+22+i*88,y=side?box.Top+13+i*82:box.Top+21;
   Canvas.SetLeft(icon,x);Canvas.SetTop(icon,y);sample.Children.Add(icon);
   var name=new TextBlock{Text=new[]{"Браузер","Папка","Файл"}[i],FontSize=13,Width=84,TextAlignment=TextAlignment.Center,Foreground=Brushes.White};
   Canvas.SetLeft(name,x-20);Canvas.SetTop(name,y+49);sample.Children.Add(name);
  }
 }
}

partial class App {
 DesktopFrames frames;
 string[] liveGroups=new string[0];
 List<FileSystemWatcher> frameWatches=new List<FileSystemWatcher>();
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int RegisterWindowMessage(string name);
 int shellStarted;
 void InitFrames(){
  K("FrameSwitch").IsChecked=s.Frames.Enabled;
  K("FrameSwitch").Click+=delegate{
   var next=s.Frames.Draft();next.Enabled=K("FrameSwitch").IsChecked==true;ApplyFrames(next);
  };
  B("FrameButton").Click+=delegate{Appearance("");};
  if(testing)return;
  frames=new DesktopFrames();
  frames.Refresh=()=>RefreshFrames(false);
  frames.Drop=MoveOnDesktop;
  frames.Customize=group=>Appearance(group);
  shellStarted=RegisterWindowMessage("TaskbarCreated");
  var source=(HwndSource)PresentationSource.FromVisual(w);
  source.AddHook(DisplayEvent);
  WatchDesktop();
  w.Closed+=delegate{source.RemoveHook(DisplayEvent);foreach(var watch in frameWatches)watch.Dispose();frames.Dispose();};
 }
 IntPtr DisplayEvent(IntPtr hwnd,int message,IntPtr wp,IntPtr lp,ref bool handled){
  // Window destruction can pump more display messages. Never tear down
  // desktop layers inside a native window procedure. Re-read the view later.
  if(message==0x1A||message==0x31A||message==0x320||message==0x15)ScheduleTheme();
  if(message==0x312&&wp.ToInt64()>=4700&&wp.ToInt64()<4709){
   int index=wp.ToInt32()-4700;
   w.Dispatcher.BeginInvoke(new Action(()=>OpenProfile(index)));handled=true;
  }
  if(message==0x7E||message==0x2E0){displayDelay.Stop();displayDelay.Start();}
  if(message==0x7E||(shellStarted!=0&&message==shellStarted))frames.Schedule();
  return IntPtr.Zero;
 }
 void WatchDesktop(){
  if(testing)return;
  foreach(var watch in frameWatches)watch.Dispose();frameWatches.Clear();
  if(!s.Frames.Enabled)return;
  foreach(string path in new[]{Data.Desktop,Data.Shared}){
   if(!Directory.Exists(path))continue;
   try{
    var watch=new FileSystemWatcher(path){NotifyFilter=NotifyFilters.FileName|NotifyFilters.DirectoryName};
    FileSystemEventHandler queue=delegate{w.Dispatcher.BeginInvoke(new Action(()=>{if(w.IsLoaded)frames.Schedule();}));};
    watch.Created+=queue;watch.Deleted+=queue;watch.Renamed+=(o,e)=>queue(o,e);
    watch.EnableRaisingEvents=true;frameWatches.Add(watch);
   }catch(IOException){}catch(UnauthorizedAccessException){}
  }
 }
 void Appearance(string group){
  if(!w.IsEnabled||busy)return;
  if(w.WindowState==WindowState.Minimized)w.WindowState=WindowState.Normal;
  w.Activate();
  bool night=s.Frames.Separate&&dark;
  var draft=s.Frames.Profile(dark);
  draft.Separate=s.Frames.Separate;draft.EditingDark=night;
  var groups=liveGroups.Concat(s.GroupNames);
  if(!s.Frames.Enabled||liveGroups.Length==0){
   try{
    using(var view=new DesktopView()){
     var inventory=new List<Entry>();Smart.Inventory(inventory,view,s);Smart.Classify(inventory,s,true);
     groups=inventory.Select(row=>row.Category).Concat(s.GroupNames).Distinct().ToArray();
    }
   }catch(Exception ex){LogError(ex);}
  }
  if(FrameOptions.Show(w,draft,groups,group)){
   var next=s.Frames.Draft();next.Enabled=draft.Enabled;next.Locked=draft.Locked;
   if(night)next.DarkStyles=draft.Styles;else next.Styles=draft.Styles;
   ApplyFrames(next);
  }
 }
 void ApplyFrames(FramePrefs next){
  var old=s.Frames;
  s.Frames=next;
  try{Persist();}
  catch(Exception ex){s.Frames=old;K("FrameSwitch").IsChecked=old.Enabled;Alert("Не удалось сохранить оформление. "+ex.Message);return;}
  K("FrameSwitch").IsChecked=next.Enabled;
  WatchDesktop();RefreshFrames(true);
 }
 Board previousDesktop;
 bool refreshing,repaintPending;
 void RefreshFrames(bool force){
  if(testing||frames==null||!w.IsLoaded)return;
  if(force)repaintPending=true;
  if(refreshing){frames.Schedule();return;}
  refreshing=true;
  try{RefreshFramesCore(force);}finally{refreshing=false;}
 }
 void RefreshFramesCore(bool force){
  if(!s.Frames.Enabled){previousDesktop=null;frames.Clear();B("FrameButton").Content="Рамки · выкл.";B("FrameButton").ToolTip="Оформление рамок";return;}
  if(!w.IsEnabled||frames.Dragging||busy){frames.Schedule();return;}
  try{
   using(var view=new DesktopView()){
    var gridNow=new GridLayout(view);
    if(!force&&!repaintPending&&frames.Host==view.ListHandle&&frames.Healthy&&frames.Signature==DesktopFrames.Fingerprint(gridNow))return;
    var live=new List<Entry>();Smart.Inventory(live,view,s);Smart.Classify(live,s,true);
    liveGroups=live.Select(t=>t.Category).Distinct().ToArray();
    var movable=new HashSet<string>(live.Where(t=>!t.Excluded&&t.Located&&!s.PinnedIcons.Contains(t.PathName,Data.CI)).Select(t=>t.PathName),Data.CI);
    var board=new Board(gridNow,live,movable,s.Variant,s.Space,false);
    var prefs=s.Frames.Profile(dark);
    if(!force&&!repaintPending&&!view.Auto&&previousDesktop!=null&&frames.Host==view.ListHandle){
     var dropped=board.DroppedInto(previousDesktop,prefs);
     if(dropped!=null){
      var before=s.Assigned.FirstOrDefault(a=>Data.CI.Equals(a.Path,dropped.Path));
      var edit=Actions.Plan(new List<Entry>(),"edit","Перенос в группу · "+dropped.Group);
      edit.Edits.Add(new EditRecord{Path=dropped.Path,OldGroup=before==null?null:before.Group,OldMatch=before==null?null:before.Match,NewGroup=dropped.Group,NewMatch=dropped.Match});
      Actions.Run(edit,false);Board.Commit(s,edit,false);Persist();
      Smart.Classify(live,s,true);board=new Board(gridNow,live,movable,s.Variant,s.Space,false);
      L("WatchStatus").Text="Новая группа · "+dropped.Group;B("Undo").IsEnabled=true;
      if(page==0)w.Dispatcher.BeginInvoke(new Action(()=>{if(!busy&&page==0&&w.IsLoaded)Scan();}));
     }
    }
    previousDesktop=board;
    frames.Paint(view.ListHandle,board,prefs);
    repaintPending=false;
    B("FrameButton").Content="Рамки · "+frames.Count+(frames.MissingCaptions>0?"  *":"");
    B("FrameButton").ToolTip=frames.MissingCaptions==0?"Цвет, прозрачность и управление группами на рабочем столе":"Не все подписи поместились. Увеличьте интервал или переместите группу в предпросмотре.";
   }
  }catch(Exception ex){
   LogError(ex);
   frames.Clear();B("FrameButton").Content="Рамки · ошибка";B("FrameButton").ToolTip=ex.Message;
  }
 }
 void MoveOnDesktop(Board board,string group,int dx,int dy){
  if(!w.IsEnabled||busy||s.Frames.Locked||!s.Frames.Enabled){RefreshFrames(true);return;}
  var updated=board.Copy();
  if(s.Frames.Profile(dark).Get(group).Pinned)return;
  string reason=frames.ResizeMode?updated.Resize(group,dx):frames.SnapMode?updated.Snap(group,dx,dy):updated.Move(group,dx,dy);
  if(reason!=null){L("WatchStatus").Text=reason;return;}
  try{
   using(var view=new DesktopView()){
    if(DesktopFrames.Fingerprint(new GridLayout(view))!=frames.Signature){frames.Schedule();return;}
   }
   var b=Actions.Plan(new List<Entry>(),"position","Перенос · "+group);
   updated.Prepare(b,s);
   if(b.Items.Count==0)return;
   Actions.Run(b,false);Board.Commit(s,b,false);Persist();
   L("WatchStatus").Text="Перенесено · "+group;
  }catch(Exception ex){L("WatchStatus").Text=ex.Message;}
  RefreshFrames(true);
  if(page==0)Scan();else if(page==4)Navigate(4);
 }
}
partial class App {
 [DllImport("user32.dll")]static extern bool RegisterHotKey(IntPtr hwnd,int id,uint modifiers,uint key);
 [DllImport("user32.dll")]static extern bool UnregisterHotKey(IntPtr hwnd,int id);
 readonly List<int> keys=new List<int>();
 System.Windows.Forms.NotifyIcon tray;
 System.Drawing.Icon trayIcon;
 readonly List<System.Windows.Forms.Form> screens=new List<System.Windows.Forms.Form>();
 static string DisplayKey(){
  return String.Join("|",System.Windows.Forms.Screen.AllScreens.OrderBy(x=>x.DeviceName).Select(x=>x.DeviceName+x.WorkingArea));
 }
 void ReleaseProfiles(){
  var hwnd=new WindowInteropHelper(w).Handle;
  foreach(int id in keys)UnregisterHotKey(hwnd,id);keys.Clear();
  if(tray!=null){tray.Visible=false;tray.ContextMenuStrip.Dispose();tray.Dispose();tray=null;}
  if(trayIcon!=null){trayIcon.Dispose();trayIcon=null;}
 }
 void SetupProfiles(){
  if(testing)return;
  ReleaseProfiles();
  if(s.Shortcuts){
   for(int i=0;i<Math.Min(9,s.Workspaces.Count);i++)
    if(RegisterHotKey(new WindowInteropHelper(w).Handle,4700+i,0x4003,(uint)(49+i)))keys.Add(4700+i);
   if(keys.Count<Math.Min(9,s.Workspaces.Count))L("WatchStatus").Text="Часть сочетаний уже занята.";
  }
  if(!s.Tray)return;
  trayIcon=System.Drawing.Icon.ExtractAssociatedIcon(System.Reflection.Assembly.GetExecutingAssembly().Location);
  var menu=new System.Windows.Forms.ContextMenuStrip();
  menu.Items.Add("Открыть Полку",null,delegate{RestoreWindow();});
  for(int i=0;i<s.Workspaces.Count;i++){int index=i;menu.Items.Add(s.Workspaces[i].Name,null,delegate{OpenProfile(index);});}
  menu.Items.Add("Избранное",null,delegate{if(!busy&&w.IsEnabled){RestoreWindow();FavouritePanel();}});
  menu.Items.Add("Презентация · вкл / выкл",null,delegate{Present();});
  menu.Items.Add("Выход",null,delegate{if(!busy&&w.IsEnabled)w.Close();});
  tray=new System.Windows.Forms.NotifyIcon{Text="Полка",Icon=trayIcon,ContextMenuStrip=menu,Visible=true};
  tray.DoubleClick+=delegate{RestoreWindow();};
 }
 void RestoreWindow(){
  if(!w.IsLoaded)return;
  CloseScreens();w.Show();w.WindowState=WindowState.Normal;w.Activate();
 }
 void CloseScreens(){
  foreach(var form in screens.ToArray()){form.Close();form.Dispose();}screens.Clear();
 }
 void Present(){
  if(!w.IsEnabled||busy)return;
  if(screens.Count>0){CloseScreens();RestoreWindow();return;}
  w.WindowState=WindowState.Minimized;
  foreach(var screen in System.Windows.Forms.Screen.AllScreens){
   var f=new System.Windows.Forms.Form{Text="Презентация · Esc для выхода",BackColor=System.Drawing.Color.FromArgb(22,31,49),FormBorderStyle=System.Windows.Forms.FormBorderStyle.None,StartPosition=System.Windows.Forms.FormStartPosition.Manual,Bounds=screen.WorkingArea,KeyPreview=true};
   f.KeyDown+=(o,e)=>{if(e.KeyCode==System.Windows.Forms.Keys.Escape)RestoreWindow();};
   f.DoubleClick+=delegate{RestoreWindow();};
   f.FormClosed+=delegate{screens.Remove(f);};
   screens.Add(f);f.Show();
  }
 }
 readonly DispatcherTimer displayDelay=new DispatcherTimer{Interval=TimeSpan.FromSeconds(2)};
 string activeScreen;
 void DisplayChanged(){
  displayDelay.Stop();
  if(!w.IsLoaded)return;
  if(busy||!w.IsEnabled||frames.Dragging){displayDelay.Start();return;}
  string key=DisplayKey();bool changed=key!=activeScreen;activeScreen=key;
  Show("Displays",page==0&&System.Windows.Forms.Screen.AllScreens.Length>1);
  previousDesktop=null;
  var profile=s.Workspaces.FirstOrDefault(p=>p.Screen==key&&s.RestoreProfiles.Contains(p.Name));
  if(changed&&profile!=null&&screens.Count==0){
   try{
    using(var desk=new DesktopView()){
     if(!desk.Auto){
      var batch=profile.Restore(desk.Points,ProfileRows(desk),s);
      batch.Edits.Clear();
      if(batch.Items.Count>0){
       var layout=new GridLayout(desk);
       var affected=new HashSet<string>(batch.Items.Select(c=>c.From),Data.CI);
       var free=desk.Points.Where(p=>!affected.Contains(p.Key)).Select(p=>p.Value).ToList();
       if(batch.Items.All(c=>layout.ContainsCell(c.After)&&!free.Any(p=>Math.Abs(c.After.X-p.X)<layout.Step.X&&Math.Abs(c.After.Y-p.Y)<layout.Step.Y)))Actions.Run(batch,false);
      }
     }
    }
   }catch(Exception ex){L("WatchStatus").Text="Проверьте профиль экранов";LogError(ex);}
  }
  RefreshFrames(true);if(page==0)Scan();
 }
 void ChooseDisplay(){
  if(grid==null||grid.Screens.Length<2)return;
  var box=new Window{Owner=w,Width=510,SizeToContent=SizeToContent.Height,WindowStartupLocation=WindowStartupLocation.CenterOwner,Title="Расположение на экранах",FontFamily=w.FontFamily,FontSize=14};
  Theme.Dialog(box,w,"Surface");
  var root=new StackPanel{Margin=new Thickness(22)};box.Content=root;
  var groups=new[]{""}.Concat(rows.Select(x=>x.Category).Where(x=>!String.IsNullOrEmpty(x)).Distinct().OrderBy(x=>x)).ToArray();
  var group=new ComboBox{ItemsSource=groups.Select(g=>g==""?"По умолчанию для всех групп":g).ToList(),Height=36};
  var display=new ComboBox{Height=36,Margin=new Thickness(0,10,0,10)};
  root.Children.Add(group);root.Children.Add(display);
  root.Children.Add(new TextBlock{Text="В умной раскладке настройка отдельной группы важнее общей. Автовыбор оставляет группу там, где больше её значков. Проверьте результат в предпросмотре.",TextWrapping=TextWrapping.Wrap});
  group.SelectionChanged+=delegate{
   var rule=s.Displays.FirstOrDefault(t=>t.Group==groups[group.SelectedIndex]);
   var device=group.SelectedIndex==0?s.TargetDisplay:rule==null?null:rule.Device;
   display.ItemsSource=new[]{group.SelectedIndex==0?"Автовыбор":"Как для всех групп"}.Concat(grid.Screens.Select((r,i)=>"Экран "+(i+1)+"   ·   "+r.Width+" × "+r.Height+(i==0?"   ·   основной":""))).ToList();
   display.SelectedIndex=Array.IndexOf(grid.Devices,device)+1;
  };group.SelectedIndex=0;
  var apply=new Button{Content="Сохранить выбор",HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,16,0,0),Style=(Style)w.Resources["Primary"]};
  root.Children.Add(apply);apply.Click+=delegate{box.DialogResult=true;};
  if(box.ShowDialog()!=true)return;
  string name=groups[group.SelectedIndex],target=display.SelectedIndex<=0?null:grid.Devices[display.SelectedIndex-1];
  if(name=="")s.TargetDisplay=target;
  else{s.Displays.RemoveAll(x=>x.Group==name);if(target!=null)s.Displays.Add(new DisplayRule{Group=name,Device=target});}
  Persist();Replan();
 }
 void InitProfiles(){
  B("Profiles").Click+=delegate{if(!busy)Profiles();};
  if(testing)return;
  activeScreen=DisplayKey();displayDelay.Tick+=delegate{DisplayChanged();};
  SetupProfiles();
  w.StateChanged+=delegate{if(w.WindowState==WindowState.Minimized&&tray!=null)w.Hide();};
  w.Closed+=delegate{displayDelay.Stop();CloseScreens();ReleaseProfiles();};
 }
 List<Entry> ProfileRows(DesktopView desktop){
  var live=new List<Entry>();Smart.Inventory(live,desktop,s);Smart.Classify(live,s,true);return live;
 }
 void OpenProfile(int index){
  if(index<0||index>=s.Workspaces.Count||!w.IsEnabled||busy||!w.IsLoaded)return;
  RestoreWindow();
  try{
   var profile=s.Workspaces[index];
   if(profile.Screen!=DisplayKey()){Alert("Профиль сохранён для другой конфигурации экранов.");return;}
   Batch batch;
   using(var desk=new DesktopView())batch=profile.Restore(desk.Points,ProfileRows(desk),s);
   if(batch.Items.Count+batch.Edits.Count>0){
    var question="Применить профиль «"+profile.Name+"»?\nПеремещений: "+batch.Items.Count+"   ·   Смен групп: "+batch.Edits.Count+"\nНовые и отсутствующие значки будут пропущены.";
    if(MessageBox.Show(w,question,"Профили",MessageBoxButton.OKCancel,MessageBoxImage.Question)!=MessageBoxResult.OK)return;
    Execute(batch,false,true);
   }else L("WatchStatus").Text="Профиль уже применён";
  }catch(Exception ex){Alert(ex.Message);}
 }
 void Profiles(){
  var box=new Window{Owner=w,Width=540,SizeToContent=SizeToContent.Height,WindowStartupLocation=WindowStartupLocation.CenterOwner,Title="Мои профили",FontFamily=w.FontFamily,FontSize=14};
  Theme.Dialog(box,w,"Surface");
  var root=new StackPanel{Margin=new Thickness(22)};box.Content=root;
  root.Children.Add(new TextBlock{Text="Сохранённые рабочие столы",FontSize=20,FontWeight=FontWeights.SemiBold});
  root.Children.Add(new TextBlock{Text="Сохраните текущее расположение значков и групп. Применённый профиль можно отменить в истории.",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,8,0,14)});
  var list=new ComboBox{Height=35};root.Children.Add(list);
  var automatic=new CheckBox{Content="Вернуть позиции при повторном подключении экранов",Margin=new Thickness(0,10,0,4)};
  root.Children.Add(automatic);
  list.SelectionChanged+=delegate{
   var current=list.SelectedIndex<0?null:s.Workspaces[list.SelectedIndex];
   automatic.IsEnabled=current!=null;automatic.IsChecked=current!=null&&s.RestoreProfiles.Contains(current.Name);
  };
  automatic.Click+=delegate{
   if(list.SelectedIndex<0)return;
   var current=s.Workspaces[list.SelectedIndex];
   foreach(var p in s.Workspaces.Where(x=>x.Screen==current.Screen))s.RestoreProfiles.Remove(p.Name);
   if(automatic.IsChecked==true)s.RestoreProfiles.Add(current.Name);
   Persist();
  };
  var name=new TextBox{Height=34,MaxLength=38,Margin=new Thickness(0,8,0,10),ToolTip="Название нового профиля",Text="Работа"};
  root.Children.Add(name);
  Action reload=delegate{
   list.ItemsSource=s.Workspaces.Select((p,i)=>(i+1)+"   "+p.Name+"   ·   "+p.Layout.Count+" значков").ToArray();
   list.SelectedIndex=s.Workspaces.Count-1;
  };reload();
  var bar=new WrapPanel();root.Children.Add(bar);
  Func<string,Button> add=label=>{var b=new Button{Content=label,Style=(Style)w.Resources[typeof(Button)],Margin=new Thickness(0,0,6,6),Padding=new Thickness(10,4,10,4)};bar.Children.Add(b);return b;};
  int selectedProfile=-1;bool presentation=false;
  add("Сохранить текущий").Click+=delegate{
   string label=name.Text.Trim();if(label==""){name.Focus();return;}
   int i=s.Workspaces.FindIndex(p=>Data.CI.Equals(p.Name,label));
   if(i>=0&&MessageBox.Show(box,"Заменить профиль «"+label+"»?","Профили",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
   try{
    using(var desk=new DesktopView()){
     var profile=Workspace.Capture(label,s,ProfileRows(desk),DisplayKey());
     if(profile.Layout.Count==0)throw new InvalidOperationException("Нет видимых значков.");
     if(i<0)s.Workspaces.Add(profile);else{s.RestoreProfiles.Remove(s.Workspaces[i].Name);s.Workspaces[i]=profile;}
    }
    Persist();reload();if(i>=0)list.SelectedIndex=i;SetupProfiles();
   }catch(Exception ex){MessageBox.Show(box,ex.Message);}
  };
  add("Применить").Click+=delegate{if(list.SelectedIndex>=0){selectedProfile=list.SelectedIndex;box.DialogResult=true;}};
  add("Удалить").Click+=delegate{int i=list.SelectedIndex;if(i>=0&&MessageBox.Show(box,"Удалить профиль «"+s.Workspaces[i].Name+"»?","Профили",MessageBoxButton.YesNo)==MessageBoxResult.Yes){s.RestoreProfiles.Remove(s.Workspaces[i].Name);s.Workspaces.RemoveAt(i);Persist();reload();SetupProfiles();}};
  add("Создать группу").Click+=delegate{
   string label=name.Text.Trim();
   if(label.Length==0||s.GroupNames.Contains(label,Data.CI)){name.Focus();return;}
   s.GroupNames.Add(label);Persist();MessageBox.Show(box,"Группа «"+label+"» доступна в предпросмотре и при выборе группы значка.");
  };
  add("Презентация").Click+=delegate{presentation=true;box.DialogResult=true;};
  var icon=new CheckBox{Content="Сворачивать в область уведомлений",IsChecked=s.Tray,Margin=new Thickness(0,10,0,8)};
  var hot=new CheckBox{Content="Ctrl + Alt + 1…9 для первых девяти профилей",IsChecked=s.Shortcuts};
  root.Children.Add(icon);root.Children.Add(hot);
  RoutedEventHandler toggle=delegate{s.Tray=icon.IsChecked==true;s.Shortcuts=hot.IsChecked==true;Persist();SetupProfiles();};
  icon.Click+=toggle;hot.Click+=toggle;
  var close=new Button{Content="Готово",Style=(Style)w.Resources["Primary"],HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,16,0,0)};
  close.Click+=delegate{box.Close();};root.Children.Add(close);
  box.ShowDialog();
  if(presentation)Present();else if(selectedProfile>=0)OpenProfile(selectedProfile);
 }
}
