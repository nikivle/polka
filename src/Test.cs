
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Xml.Linq;
class Test{
 static string tmp;
 static void Ensure(bool check,string msg){if(!check)throw new Exception("FAIL "+msg);Console.WriteLine("OK "+msg);}
 static void WriteUrl(string p,string v){File.WriteAllText(p,"[InternetShortcut]\r\nURL="+v+"\r\n");}
 static void Engine(){
  var s=new Settings();
  using(var sc=new Scanner(s,CancellationToken.None)){
   var real=sc.Scan(0,"","",true);
   using(var desk=new DesktopView())Console.WriteLine("Desktop count "+real.Count+" coords "+real.Count(x=>desk.Points.ContainsKey(x.PathName)));
   Console.WriteLine("Start count "+sc.Scan(1,"","",true).Count);
  }
  tmp=Path.GetFullPath(Path.Combine("test-data","Sample-"+Guid.NewGuid()));
  Data.Home=tmp;Data.Desktop=tmp+"\\Desk";Data.Start=tmp+"\\Start";Data.AllStart=tmp+"\\Other";Data.Shared=tmp+"\\Common";
  foreach(var dir in new[]{Data.Desktop,Data.Start,Data.AllStart,Data.Shared})Directory.CreateDirectory(dir);
  Data.Save(s,Data.Config);Data.Save(s,Data.Config);
  Ensure(Data.Read<Settings>(Data.Config).Rules.Replace("\r","")==s.Rules.Replace("\r",""),"config");
  var f=tmp+"\\Тест документ.txt";File.WriteAllText(f,"sample");
  var url=Path.Combine(Data.Desktop,"Terraria.url");WriteUrl(url,"steam://run/105600");
  var e=new Entry{PathName=f,Destination=Path.Combine(Data.Start,"Блокнот.lnk")};
  var b=Actions.Plan(new List<Entry>{e},"create","Test");
  Ensure(Actions.Run(b,false).Count==0&&File.Exists(e.Destination),"create");
  using(var sc=new Scanner(s,CancellationToken.None)){
   var links=sc.Scan(2,"@start","",true);
   Ensure(links.Count==1&&links[0].Missing&&links[0].Target==f,"missing");
   links[0].Destination=Data.Desktop+"\\Блокнот.lnk";
   var copy=Actions.Plan(links,"create","copy");
   Ensure(!Actions.Run(copy,false).Any()&&!sc.Scan(2,"@start","",true)[0].Missing,"copy exact original");
   Ensure(!Actions.Run(Actions.History().First(),true).Any()&&File.Exists(f),"undo copy");
   var search=sc.Scan(2,tmp,"документ",false);
   Ensure(search.Count==1&&search[0].Missing,"search by name");
   var games=sc.Scan(0,"","",true);
   Ensure(games.Single().Category=="Игры","game");
   games[0].Destination=Data.Desktop+"\\Полка\\Игры\\Terraria.url";
   var move=Actions.Plan(games,"move","move");
   Ensure(!Actions.Run(move,false).Any()&&!File.Exists(url),"move");
   WriteUrl(url,"https://example.org");
   Ensure(Actions.Run(move,true).Count==1&&File.Exists(games[0].Destination),"collision");
   File.Delete(url);
   Ensure(!Actions.Run(move,true).Any()&&File.Exists(url)&&!Directory.Exists(Data.Desktop+"\\Полка"),"undo move");
   XDocument.Parse(Actions.Export(links,0));XDocument.Parse(Actions.Export(links,2));
   Ensure(Actions.Export(links,1).Contains("desktopAppLink"),"templates");
   File.AppendAllText(e.Destination,"123");
   Ensure(Actions.Run(b,true).Count==1&&File.Exists(e.Destination),"changed file protected");
  }
  foreach(string name in new[]{"Firefox","Telegram","Visual Studio","Steam","Photoshop","Discord","Excel","Minecraft","Blender","Vivaldi","Spotify","Figma"})WriteUrl(Path.Combine(Data.Desktop,name+".url"),"https://example.org/"+name);
  WriteUrl(Path.Combine(Data.Shared,"Minecraft 2.url"),"https://example.org/Minecraft");
 }
 static void WatchTest(){
  var cfg=new Settings{AutoDesk=true,AutoStart=true,Exclude="SkipThis"};
  string f1=Path.Combine(Data.Desktop,"AutoGame.url"),f2=Path.Combine(Data.Start,"AutoSite.url"),f3=Path.Combine(Data.Desktop,"SkipThis.url");
  var frame=new DispatcherFrame();int changed=0;
  var limit=new DispatcherTimer{Interval=TimeSpan.FromSeconds(13)};limit.Tick+=delegate{frame.Continue=false;};limit.Start();
  using(var monitor=new Watcher(cfg,()=>true,(d,n)=>{changed+=d;if(changed==2)frame.Continue=false;})){
   WriteUrl(f1,"steam://run/109");WriteUrl(f2,"https://example.org");WriteUrl(f3,"https://example.org/skip");
   Dispatcher.PushFrame(frame);
  }
  limit.Stop();
  Ensure(changed==2&&File.Exists(f3)&&!File.Exists(f1)&&!File.Exists(f2),"auto-sort personal desktop and start with exclusions");
  foreach(var batch in Actions.History().Where(x=>x.Title=="Автопорядок").ToList())Ensure(Actions.Run(batch,true).Count==0,"undo auto-sort");
  Ensure(File.Exists(f1)&&File.Exists(f2),"watcher restore");
  File.Delete(f1);File.Delete(f2);File.Delete(f3);
  var points=new List<Entry>{new Entry{PathName="B",Name="B",Point=new XY{X=20,Y=30}},new Entry{PathName="A",Name="A",Point=new XY{X=90,Y=10}}};
  var sorted=Data.Order(points,new Settings{Sort=1});Data.Positions(sorted,0);
  Ensure(sorted[0].NewPoint.X==20&&Actions.Plan(sorted,"position","test").Items.Count==2,"column slots");
  Data.Positions(sorted,1);Ensure(sorted[0].NewPoint.Y==10&&Actions.Plan(sorted,"position","test").Items.Count==0,"row slots");
 }
 static T Find<T>(DependencyObject parent) where T:DependencyObject{
   if(parent is T)return (T)parent;
   for(int i=0;i<VisualTreeHelper.GetChildrenCount(parent);i++){var result=Find<T>(VisualTreeHelper.GetChild(parent,i));if(result!=null)return result;}
   return null;
 }
 static Button NamedButton(DependencyObject parent,string name){
  var button=parent as Button;
  if(button!=null&&Object.Equals(button.Content,name))return button;
  for(int n=0;n<VisualTreeHelper.GetChildrenCount(parent);n++){
   var found=NamedButton(VisualTreeHelper.GetChild(parent,n),name);if(found!=null)return found;
  }
  return null;
 }
 static void PreviewCheck(App app){
  var entries=new List<Entry>();var options=new Settings();GridLayout g;
  using(var desk=new DesktopView()){
   g=new GridLayout(desk);Smart.Inventory(entries,desk,options);Smart.Classify(entries,options,true);
  }
  var preview=new DesktopPreview(entries){Options=options,ShowGroups=true};
  preview.Rearrange=index=>{
   foreach(var e in entries)e.NewPoint=e.Point;
   return new Board(g,entries,new HashSet<string>(g.Points.Keys,Data.CI),index,1,true);
  };
  bool zoom=false,compared=false,shown=false;
  app.w.Dispatcher.BeginInvoke(DispatcherPriority.Background,new Action(delegate{
   foreach(Window dialog in app.w.OwnedWindows){
    try{
     var plus=NamedButton(dialog,"+");
     if(plus!=null){plus.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));zoom=NamedButton(dialog,"125%")!=null;}
     var compare=NamedButton(dialog,"Сравнить");
     if(compare!=null){
      dialog.Dispatcher.BeginInvoke(DispatcherPriority.Background,new Action(delegate{
       foreach(Window cards in dialog.OwnedWindows){compared=NamedButton(cards,Smart.Presets[2])!=null;cards.DialogResult=false;break;}
      }));
      compare.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
     }
     shown=NamedButton(dialog,"В группу")!=null;
    }finally{dialog.DialogResult=false;}
    break;
   }
  }));
  var batch=Actions.Plan(entries,"position","Preview");
  Ensure(!preview.Confirm(app.w,batch,false)&&shown,"cancel smart layout editor");
  Ensure(zoom&&compared,"preview zoom and three variants");
 }
 static void BoardTest(){
  var settings=new Settings();
  var groupNames=new[]{"Музыка","Музыка","Музыка","Сеть","Сеть","Работа","Работа","Работа","Работа","1С","1С","1С"};
  var entries=groupNames.Select((g,i)=>new Entry{PathName="id"+i,Name="id"+i,Category=g,Ordinary=g,Target="sample",Allowed=true,Point=new XY{X=16+93*i,Y=2}}).ToList();
  var grid=new GridLayout(new System.Drawing.Rectangle(0,0,2560,1380),new XY{X=93,Y=122},entries.ToDictionary(e=>e.PathName,e=>e.Point,Data.CI));
  Ensure(Board.Plan(grid,entries,settings,0),"board seed");
  foreach(var e in entries){e.Point=e.NewPoint;grid.Points[e.PathName]=e.Point;}
  var keys=new HashSet<string>(grid.Points.Keys,Data.CI);
  var board=new Board(grid,entries,keys,0,1,true);
  var draft=board.Copy();
  Ensure(draft.Move("Музыка",10,-4)==null&&draft.Move("Музыка",200,0)!=null,"drag group, protect screen bounds");
  var dst=draft.Items[2].At;Ensure(draft.Drop("id0",new Point(dst.X,dst.Y),null)==null&&draft.Items[0].At.Equals(dst),"swap two icons");
  var into=draft.Items[5].At;
  Ensure(draft.Drop("id3",new Point(into.X,into.Y),null)==null&&draft.Items[3].Group=="Работа"&&draft.Items.Select(e=>e.At).Distinct().Count()==entries.Count,"cross-group drop");
  Ensure(!board.Changed&&draft.Changed,"cancel isolation");
  var b=new Batch{Kind="position"};draft.Prepare(b,settings);
  Data.Save(b,Path.Combine(tmp,"drag.xml"));b=Data.Read<Batch>(Path.Combine(tmp,"drag.xml"));
  Board.Commit(settings,b,false);
  settings.Frames.Styles.Add(new FrameStyle{Group="Работа",Color="AAFFEE",Fill=18,Stroke=74});
  string conf=Path.Combine(tmp,"frames.xml");Data.Save(settings,conf);var restored=Data.Read<Settings>(conf);
  Ensure(restored.Frames.Get("Работа").Color=="AAFFEE"&&restored.Frames.Get("Работа").Fill==18&&restored.Assigned.Single().Group=="Работа","colors and group override after reload");
  Smart.Classify(entries,restored,true);
  foreach(var t in draft.Items){var e=entries.Single(v=>v.PathName==t.Path);e.Point=t.At;grid.Points[t.Path]=t.At;}
  Ensure(Board.Plan(grid,entries,restored,0)&&entries.All(e=>draft.Map()[e.PathName].Equals(e.NewPoint)),"positions after reload");
  Board.Commit(restored,b,true);Ensure(restored.Assigned.Count==0&&restored.Frames.Cells.Count==0,"undo group edit and positions");
  var noEdit=new Board(grid,entries,new HashSet<string>(new[]{"id0"}),0,1,false);
  Ensure(noEdit.Move("Музыка",1,0)!=null,"unselected items protected");
 }
 static void LayoutTest(){
  var pts=new Dictionary<string,XY>(Data.CI){{"fixed",new XY{X=16,Y=2}}};
  var rows=Enumerable.Range(0,51).Select(i=>new Entry{PathName="entry"+i,Category="category"+i/9}).ToList();
  var model=new GridLayout(new System.Drawing.Rectangle(0,0,2560,1380),new XY{X=93,Y=122},pts);
  for(int i=0;i<64;i++){
   var s=new Settings{Direction=i%2,Corner=(i/2)%4,Gap=(i/8)%4,Blocks=i>=32};
   if(!model.Arrange(rows,s)||rows.Any(t=>t.NewPoint.Equals(pts["fixed"])||!model.Area.Contains(t.NewPoint.X,t.NewPoint.Y))||rows.Select(t=>t.NewPoint).Distinct().Count()!=rows.Count)throw new Exception("Bad grid "+i);
  }
  Ensure(true,"64 layouts, no collisions");
  var namesSmart=new[]{"COSMOS","FL Studio 2026","Waves Applications V15","1C Предприятие","1С Предприятие","1С Учебная","TLauncher","Radmin VPN","Termius","AIDA64","OCCT","DiskGenius","MSI Afterburner","a.cmd","b.cmd","f.bat","j.bat"};
  var demo=namesSmart.Select(n=>new Entry{Name=n,PathName=n,Target=n,Category="Программы"}).ToList();
  var settings=new Settings();
  Smart.Classify(demo,settings,true);
  Ensure(demo.Count(e=>e.Category=="Музыка")==3&&demo.Count(e=>e.Category=="1С")==3&&demo.Count(e=>e.Category=="Minecraft")==2&&demo.Count(e=>e.Category=="Диагностика ПК")==4,"task groups");
  foreach(int preset in Enumerable.Range(0,Smart.Presets.Length))foreach(int gap in Enumerable.Range(0,3)){
   if(!model.Tasks(demo,preset,gap)||demo.Any(e=>e.NewPoint.Equals(pts["fixed"])||!model.Area.Contains(e.NewPoint.X,e.NewPoint.Y))||demo.Select(e=>e.NewPoint).Distinct().Count()!=demo.Count)throw new Exception("Smart preset "+preset);
   var commands=demo.Where(e=>e.Category=="Команды");
   if(commands.Select(e=>e.NewPoint.X).Distinct().Count()!=2||commands.Select(e=>e.NewPoint.Y).Distinct().Count()!=2)throw new Exception("Script square");
  }
  Ensure(true,"12 smart presets with three gaps, 2x2 script squares");
  settings.Assigned.Add(new Assignment{Path="COSMOS",Group="Sampler"});Smart.Classify(demo,settings,true);
  Ensure(demo[0].Category=="Sampler","manual assignment");
  model.Area=new System.Drawing.Rectangle(0,0,186,244);
  Ensure(!model.Arrange(rows,new Settings()),"refuse overflow");
  using(var sc=new Scanner(new Settings(),CancellationToken.None)){
   var names=new[]{"Prince of Persia","SplitFiction","Epic Games Launcher"};
   foreach(var name in names){
    var file=Path.Combine(tmp,name+".url");WriteUrl(file,"https://example.com");
    Ensure(sc.Load(file).Category==(name==names[2]?"Игровые клиенты":"Игры"),name);
   }
  }
 }
 static void Render(App a,string name){RenderWindow(a.w,name);}
 static void RenderWindow(Window window,string name){
  window.UpdateLayout();var b=new RenderTargetBitmap((int)window.ActualWidth,(int)window.ActualHeight,96,96,PixelFormats.Pbgra32);
  b.Render(window);var p=new PngBitmapEncoder();p.Frames.Add(BitmapFrame.Create(b));
  using(var f=File.Create(Path.Combine(tmp,name+".png")))p.Save(f);
 }
 static bool FolderPalette(Window dialog,bool dark){
  dialog.UpdateLayout();
  var folders=Find<ListBox>(dialog);
  if(folders==null||folders.Items.Count<2||folders.SelectedIndex<0)return false;
  var surface=folders.Background as SolidColorBrush;
  var label=(TextBlock)folders.Items[folders.SelectedIndex==0?1:0];
  var text=label.Foreground as SolidColorBrush;
  if(surface==null||text==null||surface.Color!=((SolidColorBrush)dialog.Background).Color||
   folders.BorderBrush!=dialog.FindResource("Edge")||text.Color!=((SolidColorBrush)dialog.FindResource("Body")).Color)return false;
  double ink=Theme.Light(text.Color);
  if(dark!=(ink>Theme.Light(surface.Color)))return false;
  foreach(var brush in new[]{surface,(SolidColorBrush)dialog.FindResource("Tint"),(SolidColorBrush)dialog.FindResource("Hover")}){
   double fill=Theme.Light(brush.Color);
   if((Math.Max(ink,fill)+.05)/(Math.Min(ink,fill)+.05)<4.5)return false;
  }
  return true;
 }
 static void MenuTest(App a){
  var table=(DataGrid)a.w.FindName("Table");
  var mode=(ComboBox)a.w.FindName("Mode");
  var scope=(ComboBox)a.w.FindName("Sort");
  var filter=(ComboBox)a.w.FindName("Filter");
  Ensure(mode.Items.Count==10&&scope.Items.Count==3,"Start schemes and scope");
  mode.SelectedIndex=7;scope.SelectedIndex=1;
  Ensure(table.Items.Cast<Entry>().Any(e=>e.Allowed)&&table.Items.Cast<Entry>().All(e=>!e.Allowed||e.MenuSource=="В корне"),"Start root selection");
  mode.SelectedIndex=0;scope.SelectedIndex=0;filter.SelectedIndex=7;
  Ensure(table.Items.Count>0&&table.Items.Cast<Entry>().All(e=>e.Common&&!e.Allowed),"Start shared filter");
  filter.SelectedIndex=0;
  var appearance=(ComboBox)a.w.FindName("ThemeMode");
  int original=appearance.SelectedIndex;
  foreach(bool dark in new[]{false,true}){
   appearance.SelectedIndex=dark?2:1;
   a.w.UpdateLayout();
   foreach(var name in new[]{"MenuSettings","MenuEdit","MenuCatalog","Apply"}){
    bool palette=false;
    table.SelectedItem=table.Items[0];
    bool opened=false,toggled=false;
    a.w.Dispatcher.BeginInvoke(DispatcherPriority.Background,new Action(delegate{
     foreach(Window box in a.w.OwnedWindows){
      try{
       opened=box.IsVisible;
       if(name=="Apply"||name=="MenuCatalog"){
        RenderWindow(box,(name=="Apply"?"menu-plan":"menu-catalog")+(dark?"-dark":""));
        palette=FolderPalette(box,dark);
       }
       if(name=="Apply"){
        var button=NamedButton(box,"Снять всю папку");
        if(button!=null){button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));toggled=NamedButton(box,"Отметить всю папку")!=null;}
       }
      }finally{box.DialogResult=false;}
      break;
     }
    }));
    ((Button)a.w.FindName(name)).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    Ensure(opened&&(name!="Apply"||toggled),"Start dialog and cancel "+name+" dark="+dark);
    if(name=="Apply"||name=="MenuCatalog")Ensure(palette,"Start folder list contrast "+name+" dark="+dark);
   }
  }
  appearance.SelectedIndex=original;
  table.SelectedItem=null;
 }
 static void ThemeTest(App app){
  var old=Path.Combine(tmp,"old.xml");
  File.WriteAllText(old,"<Settings><Frames><Styles><FrameStyle><Group>Game</Group><Fill>44</Fill></FrameStyle></Styles></Frames></Settings>");
  var legacy=Data.Read<Settings>(old);
  var frames=legacy.Frames;
  Ensure(legacy.Look.Mode==0&&legacy.Look.IsDark(true)&&!legacy.Look.IsDark(false),"system appearance default for existing settings");
  Ensure(!frames.Separate&&frames.Profile(true).Get("Game").Fill==44,"preserve shared legacy frame");
  frames.Split(true);frames.Profile(true).Get("Game").Fill=82;
  Ensure(frames.Profile(false).Get("Game").Fill==44&&frames.Profile(true).Get("Game").Fill==82,"independent light and dark frame edits");
  var draft=frames.Draft();draft.DarkStyles.Clear();
  Ensure(frames.DarkStyles.Count==1&&draft.Cells==frames.Cells,"isolated style draft with shared placement");
  frames.Split(false);Ensure(frames.Profile(true).Get("Game").Fill==44,"common profile");
  frames.Split(true);Ensure(frames.Profile(true).Get("Game").Fill==82,"recover dark styles");
  legacy.Look.Accent="009999";legacy.Look.WindowsAccent=true;legacy.Look.Mode=2;
  Data.Save(legacy,old);var saved=Data.Read<Settings>(old);
  Ensure(saved.Look.Accent=="009999"&&saved.Look.WindowsAccent&&saved.Look.IsDark(false)&&saved.Frames.Profile(true).Get("Game").Fill==82,"theme and frames XML round trip");
  var w=app.w;var mode=(ComboBox)w.FindName("ThemeMode");
  var txt=(TextBox)w.FindName("Exclude");txt.Text="pending";
  var option=(CheckBox)w.FindName("AutomaticUpdates");
  Ensure(option.IsChecked==false&&((Button)w.FindName("CheckUpdates")).IsEnabled,"update check initially manual");
  option.IsChecked=true;option.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  Ensure(((TextBlock)w.FindName("UpdateStatus")).Text.Contains("раз в сутки")&&txt.Text=="pending","automatic update toggle retains edits");
  option.IsChecked=false;option.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  Ensure(((Button)w.FindName("GetUpdate")).Visibility==Visibility.Collapsed,"disabling automatic updates cancels pending install");
  mode.SelectedIndex=1;w.UpdateLayout();
  var day=w.Background;
  Ensure(!((bool)w.Resources["DarkMode"])&&Theme.Light(((SolidColorBrush)day).Color)>.8,"force light");
  mode.SelectedIndex=2;w.UpdateLayout();
  Ensure((bool)w.Resources["DarkMode"]&&Theme.Light(((SolidColorBrush)w.Background).Color)<.1&&txt.Text=="pending","force dark without losing form data");
  var picker=(Panel)w.FindName("Swatches");
  foreach(Button chip in picker.Children){
   chip.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   Ensure(((TextBlock)w.FindName("ThemeStatus")).Text.Contains((string)chip.Tag),"accent "+chip.Tag);
  }
  var sys=(Button)w.FindName("WinAccent");sys.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  Ensure(((TextBlock)w.FindName("ThemeStatus")).Text.Contains(Theme.SystemAccent().ToString().Substring(3)),"system color");
  sys.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  Ensure(((TextBlock)w.FindName("ThemeStatus")).Text.Contains("C63776"),"restore custom accent");
  var split=(CheckBox)w.FindName("SplitFrames");split.IsChecked=true;split.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  int changes=0;app.ProfileChanged+=night=>changes++;
  app.ApplyPalette(true,Colors.White);w.UpdateLayout();
  Ensure(changes==0&&Theme.Light(((SolidColorBrush)((Button)w.FindName("Save")).Background).Color)<=.18,"bright accent contrast, skip frame repaint");
  app.ApplyPalette(false,Colors.Black);app.ApplyPalette(true,Colors.Black);
  Ensure(changes==2&&Theme.Light(((SolidColorBrush)w.Resources["Link"]).Color)>=.46,"switch frame profile and maintain dark contrast");
  mode.SelectedIndex=0;
  Ensure((bool)w.Resources["DarkMode"]==Theme.SystemDark(),"follow current Windows theme");
 }
 [STAThread] public static int Main(){
  try{
   Engine();WatchTest();LayoutTest();BoardTest();
   var studio=Directory.CreateDirectory(Path.Combine(Data.Start,"Audio Suite")).FullName;
   foreach(var title in new[]{"FL Studio","Waves Central","Help","AIDA64","WizTree","Minecraft","Termius","Zoom","Blender","Steam","Firefox","Discord","OCCT","Spotify","Photoshop","Excel"})
    WriteUrl(Path.Combine(new[]{"FL Studio","Waves Central","Help"}.Contains(title)?studio:Data.Start,title+".url"),"https://example.org/"+Uri.EscapeDataString(title));
   WriteUrl(Path.Combine(Data.AllStart,"Vivaldi.url"),"https://example.org/browser");
   var app=new Application();var a=new App{testing=true};a.Init();
   a.w.Left=-9000;a.w.Top=-9000;a.w.WindowStartupLocation=WindowStartupLocation.Manual;a.w.ShowInTaskbar=false;
   int id=0;
   a.Ready=delegate{
    a.w.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,new Action(delegate{
     if(id==0){
      foreach(string name in new[]{"Profiles","Health","Favourites","License"}){
       bool displayed=false;
       a.w.Dispatcher.BeginInvoke(DispatcherPriority.Background,new Action(delegate{
        foreach(Window dialog in a.w.OwnedWindows){displayed=dialog.IsVisible;dialog.DialogResult=false;break;}
       }));
       ((Button)a.w.FindName(name)).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
       Ensure(displayed,"open and cancel "+name);
      }
      PreviewCheck(a);
      var master=(CheckBox)a.w.FindName("FrameSwitch");
      Ensure(master.IsChecked==true,"sidebar master on by default");
      master.IsChecked=false;master.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
      Ensure(master.IsChecked==false&&((Button)a.w.FindName("FrameButton")).IsEnabled,"sidebar master off keeps editor available");
      master.IsChecked=true;master.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
      ((ComboBox)a.w.FindName("Mode")).SelectedIndex=2;
      var table=(DataGrid)a.w.FindName("Table");
      var cb=(CheckBox)table.Columns[0].Header;
      Ensure(cb.IsChecked==true,"select enabled rows");
      cb.IsChecked=false;cb.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
      Ensure(!((Button)a.w.FindName("Apply")).IsEnabled,"uncheck all");
      cb.IsChecked=true;cb.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
      Ensure(((Button)a.w.FindName("Apply")).IsEnabled,"recheck all");
      a.w.UpdateLayout();
      var row=(DataGridRow)table.ItemContainerGenerator.ContainerFromIndex(0);
      var cell=Find<CheckBox>(row);
      cell.SetCurrentValue(CheckBox.IsCheckedProperty,false);
      Ensure(!((Entry)table.Items[0]).Check,"individual row check binding");
      cell.SetCurrentValue(CheckBox.IsCheckedProperty,true);
      var combo=(ComboBox)a.w.FindName("Sort");combo.IsDropDownOpen=true;a.w.UpdateLayout();combo.IsDropDownOpen=false;
      bool opened=false;
      a.w.Dispatcher.BeginInvoke(DispatcherPriority.Background,new Action(delegate{
       foreach(Window dialog in a.w.OwnedWindows){opened=true;dialog.DialogResult=false;break;}
      }));
      ((Button)a.w.FindName("Apply")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
      Ensure(opened,"preview, cancel");

     }
     a.w.UpdateLayout();
     if(id==1)MenuTest(a);
     Render(a,"page"+id);
     if(++id<4){a.w.Width=990;a.w.Height=660;a.Navigate(id);}else{a.Navigate(5);ThemeTest(a);Render(a,"settings");a.w.Close();}
    }));
   };
   app.Run(a.w);return 0;
  }catch(Exception e){Console.WriteLine(e);return 1;}
 }
}
