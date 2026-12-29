
using System;
using System.Linq;
using System.IO;
using System.Text;
using System.Collections.Generic;
using System.Threading;
using System.Diagnostics;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Threading;
using System.Windows.Media.Imaging;
using System.ComponentModel;
using System.Xml;
using Forms=System.Windows.Forms;
using Microsoft.Win32;
[assembly:AssemblyTitle("Полка")]
[assembly:AssemblyDescription("Порядок на рабочем столе")]
[assembly:AssemblyVersion("2.1.1.0")]

partial class App {
 public Window w; Settings s;
 T Get<T>(string n) where T:FrameworkElement{return (T)w.FindName(n);}
 Button B(string n){return Get<Button>(n);}
 TextBlock L(string n){return Get<TextBlock>(n);}
 TextBox TBox(string n){return Get<TextBox>(n);}
 ComboBox C(string n){return Get<ComboBox>(n);}
 CheckBox K(string n){return Get<CheckBox>(n);}
 void Show(string n,bool yes){Get<FrameworkElement>(n).Visibility=yes?Visibility.Visible:Visibility.Collapsed;}
 static Brush BrushOf(string hex){return (Brush)new BrushConverter().ConvertFromString(hex);}
 void Options(string key,string values,int which){
  var box=C(key); box.ItemsSource=values.Split('|');box.SelectedIndex=Math.Max(0,Math.Min(which,box.Items.Count-1));
 }
 string[] names={"Рабочий стол","Меню «Пуск»","Поиск на ПК","Закрепления","История","Настройки"};
 string[] labels={"Объедините программы, файлы и папки по задачам.","Соберите ярлыки «Все приложения» по задачам и пакетам.","Найдите программы и файлы, для которых ещё нет ярлыков.","Соберите макет из ярлыков «Пуска». Применение через политики Windows.","Верните прежнее расположение или отмените создание ярлыков.","Выберите оформление, настройте поиск и правила сортировки."};
 string[] icons={"\uE7F4","\uE80A","\uE721","\uE718","\uE81C","\uE713"};
 Button[] nav=new Button[6];
 TextBlock[] digits=new TextBlock[3],captions=new TextBlock[3];
 DataGrid table; CheckBox all;
 int page=0,skipped;
 string info="",chosen="",scanInfo="",viewError="";
 bool quiet,busy,bulk,limited,auto,scanned;
 CancellationTokenSource cts;
 List<Entry> rows=new List<Entry>(),shown=new List<Entry>(),selected=new List<Entry>();
 GridLayout grid;
 bool Intelligent{get{return page==0&&C("Mode").SelectedIndex==4;}}
 bool Compact{get{return page==0&&C("Mode").SelectedIndex==3;}}
 Watcher monitor;
 public bool testing=false;
 public Action Ready=null;
 void Alert(string msg){MessageBox.Show(w,msg,"Полка",MessageBoxButton.OK,MessageBoxImage.Information);}
 static DateTime lastFault;
 static void LogError(Exception error){
  try{
   var now=DateTime.UtcNow;
   if((now-lastFault).TotalSeconds<10)return;
   lastFault=now;
   Directory.CreateDirectory(Data.Home);
   File.WriteAllText(Path.Combine(Data.Home,"last-error.log"),now.ToString("u")+" 2.1.1 "+error.GetType().FullName+Environment.NewLine+error.StackTrace);
  }catch(IOException){}catch(UnauthorizedAccessException){}
 }
 bool reporting;
 void ReportError(Exception error){
  if(reporting)return;
  reporting=true;
  try{
   LogError(error);
   var status=w.FindName("WatchStatus") as TextBlock;
   if(status!=null){
    status.Text="Ошибка. Обновите список (F5).";
    status.ToolTip=error.Message;
   }
  }finally{reporting=false;}
 }
 [STAThread] static void Main(string[] args){
  if(args.Length>0&&args[0]=="--apply-update"){Environment.ExitCode=PolkaInstall.Apply(args);return;}
  if(args.Length==1&&args[0]=="--verify-update"){Environment.ExitCode=PolkaInstall.Probe();return;}
  bool first;
  using(var mutex=new Mutex(true,@"Local\PolkaDesktop_105",out first)){
   if(!first){MessageBox.Show("Программа уже открыта.","Полка");return;}
   try{
    System.Windows.Media.RenderOptions.ProcessRenderMode=System.Windows.Interop.RenderMode.SoftwareOnly;
    var app=new Application();
    var ui=new App();ui.Init();
    // A modal dialog pumps messages itself, recursively opening more dialogs on failure.
    app.DispatcherUnhandledException+=(o,e)=>{e.Handled=true;ui.ReportError(e.Exception);};
    app.Run(ui.w);
    ui.FinishUpdates();
   }catch(Exception e){MessageBox.Show(e.GetBaseException().Message,"Полка");}
  }
 }
 // One delayed cleanup per minimize, no periodic polling or trimming while visible.
 [System.Runtime.InteropServices.DllImport("psapi.dll")]
 static extern bool EmptyWorkingSet(IntPtr process);
 readonly DispatcherTimer idle=new DispatcherTimer(DispatcherPriority.ApplicationIdle){Interval=TimeSpan.FromSeconds(5)};
 void InitIdle(){
  w.StateChanged+=delegate{
   idle.Stop();
   if(w.WindowState==WindowState.Minimized&&s.Eco)idle.Start();
  };
  w.Closed+=delegate{idle.Stop();};
  idle.Tick+=delegate{
   idle.Stop();
   if(!s.Eco||busy||!w.IsEnabled||w.WindowState!=WindowState.Minimized||(frames!=null&&frames.Dragging))return;
   // Reclaim discarded WPF scenes, then let Windows shed cold pages. Keep selection and edits intact.
   GC.Collect();
   using(var process=Process.GetCurrentProcess())EmptyWorkingSet(process.Handle);
  };
 }
 void ReleaseRows(){
  foreach(var row in rows)row.PropertyChanged-=Changed;
  table.ItemsSource=null;rows=new List<Entry>();shown=new List<Entry>();selected=new List<Entry>();grid=null;
 }
 public void Init(){
  using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("Main.xaml"))w=(Window)XamlReader.Load(stream);
  try{s=Data.Read<Settings>(Data.Config);using(new Scanner(s,CancellationToken.None)){} }catch{s=new Settings();}
  quiet=true;
  InitTheme();InitUpdates();
  table=Get<DataGrid>("Table");all=(CheckBox)table.Columns[0].Header;
  for(int i=0;i<6;i++){
   int id=i;
   var line=new StackPanel{Orientation=Orientation.Horizontal};
   line.Children.Add(new TextBlock{Text=icons[i],FontFamily=new FontFamily("Segoe MDL2 Assets"),FontSize=17,Width=31,VerticalAlignment=VerticalAlignment.Center});
   line.Children.Add(new TextBlock{Text=names[i],VerticalAlignment=VerticalAlignment.Center});
   var btn=new Button{Style=(Style)w.Resources["Nav"],Content=line};
   nav[i]=btn;btn.Click+=delegate{if(page!=id)Navigate(id);};
   Get<StackPanel>(i<4?"Menu":"More").Children.Add(btn);
  }
  for(int i=0;i<3;i++){
   int id=i;
   var line=new StackPanel();
   digits[i]=new TextBlock{FontSize=29,FontWeight=FontWeights.SemiBold,Foreground=Brushes.White};
   captions[i]=new TextBlock{Foreground=BrushOf("#F2F5FF"),FontSize=13,TextTrimming=TextTrimming.CharacterEllipsis};
   line.Children.Add(digits[i]);line.Children.Add(captions[i]);
   var b=new Button{Content=line,Background=Brushes.Transparent,BorderBrush=BrushOf("#3DFFFFFF"),BorderThickness=new Thickness(i==0?0:1,0,0,0),Padding=new Thickness(20,0,0,0),Height=61,HorizontalContentAlignment=HorizontalAlignment.Left,FontWeight=FontWeights.Normal};
   b.Click+=delegate{C("Filter").SelectedIndex=page==1?id:page==2?id:id==0?0:id==1?(Intelligent?7:2):1;};
   Get<System.Windows.Controls.Primitives.UniformGrid>("Stats").Children.Add(b);
  }
  K("Blocks").IsChecked=s.Blocks;K("Blocks").Click+=delegate{s.Blocks=K("Blocks").IsChecked==true;Persist();Replan();};
  Options("Preset",String.Join("|",Smart.Presets),s.Variant);
  Options("Space","Без отступов|1 ячейка|2 ячейки",s.Space);
  C("Preset").SelectionChanged+=delegate{if(!quiet){s.Variant=C("Preset").SelectedIndex;Persist();Replan();}};
  C("Space").SelectionChanged+=delegate{if(!quiet){s.Space=C("Space").SelectedIndex;Persist();Replan();}};
  B("Assign").Click+=delegate{EditGroup();};
  Options("Corner","Сверху слева|Сверху справа|Снизу слева|Снизу справа",s.Corner);
  Options("Direction","Столбцами|Строками",s.Direction);
  Options("Gap","Без отступа|Отступ в 1 ячейку|Отступ в 2 ячейки|Отступ в 3 ячейки",s.Gap);
  foreach(var key in new[]{"Corner","Direction","Gap"})C(key).SelectionChanged+=delegate{
   if(quiet)return;
   s.Corner=C("Corner").SelectedIndex;s.Direction=C("Direction").SelectedIndex;s.Gap=C("Gap").SelectedIndex;Persist();Replan();
  };
  Options("Date","Создания|Изменения",s.Date);
  Options("Sort","По категориям|По алфавиту|По дате|По годам|По расширению|По состоянию",s.Sort);
  Options("Where","Меню «Пуск»|Все диски ПК|Выбрать папку…",0);
  Options("What","Программы|Любые файлы",0);
  C("Where").SelectionChanged+=delegate{if(!quiet){if(C("Where").SelectedIndex==2&&chosen=="")Browse();SearchHint();ResetSearch();}};
  C("What").SelectionChanged+=delegate{if(!quiet)ResetSearch();};
  TBox("Query").TextChanged+=delegate{Show("QueryHint",TBox("Query").Text==""&&C("Where").SelectedIndex!=0);if(!quiet)ResetSearch();};
  TBox("Query").KeyDown+=(o,e)=>{if(e.Key==Key.Enter&&!busy)Scan();};
  B("Browse").Click+=delegate{Browse();SearchHint();ResetSearch();};
  B("Find").Click+=delegate{Scan();};
  B("License").Click+=delegate{
   using(var reader=new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("LICENSE"))){
    var box=new Window{Owner=w,Title="Лицензия MIT",WindowStartupLocation=WindowStartupLocation.CenterOwner,Width=620,Height=Math.Min(SystemParameters.WorkArea.Height,590),FontFamily=w.FontFamily};
    Theme.Dialog(box,w,"Surface");
    var text=new TextBox{IsReadOnly=true,Text=reader.ReadToEnd(),TextWrapping=TextWrapping.Wrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Margin=new Thickness(16),FontSize=14};
    box.Content=text;box.ShowDialog();
   }
  };
  InitMenu();
  B("Displays").Click+=delegate{if(!busy&&page==0)ChooseDisplay();};
  B("Favourites").Click+=delegate{if(!busy)FavouritePanel();};
  B("Health").Click+=delegate{if(!busy&&page==0)Diagnose();};
  B("Snap").Click+=delegate{int n=Actions.Snapshot(rows);Alert(n>0?"Сохранено позиций: "+n+". Восстановление доступно в истории.":"Нет доступных позиций.");};
  B("Refresh").Click+=delegate{if(busy)cts.Cancel();else Scan();};
  B("Undo").Click+=delegate{Undo(Actions.History(false).FirstOrDefault());};
  B("Restore").Click+=delegate{Undo(Get<ListBox>("Logs").SelectedItem as Batch);};
  B("Save").Click+=delegate{SaveSettings();};
  B("Defaults").Click+=delegate{TBox("Rules").Text=new Settings().Rules;};
  Get<ListBox>("Logs").SelectionChanged+=delegate{
   var b=Get<ListBox>("Logs").SelectedItem as Batch;
   B("Restore").IsEnabled=b!=null;
   B("Restore").Content=b!=null&&b.Title=="Снимок значков"?"Восстановить снимок":"Отменить операцию";
   TBox("Details").Text=b==null?"Здесь появятся изменения после первой операции.":Describe(b,true);
  };
  C("Mode").SelectionChanged+=delegate{if(!quiet){
    if(page==1){ChangeMenu();return;}
    if(page==0){s.Mode=C("Mode").SelectedIndex;C("Filter").SelectedIndex=0;}
    if(page==0||page==1)Defaults();else Replan();
    Persist();
  }};
  C("Sort").SelectionChanged+=delegate{if(!quiet){if(page==1){ChangeMenu();return;}s.Sort=C("Sort").SelectedIndex;Persist();Render();}};
  C("Filter").SelectionChanged+=delegate{if(!quiet)Render();};
  TBox("Search").TextChanged+=delegate{if(!quiet)Render();};
  B("Reverse").Click+=delegate{if(page==1){s.Menu.Reverse=!s.Menu.Reverse;Persist();Render();return;}if(Intelligent){C("Preset").SelectedIndex=(s.Variant+1)%Smart.Presets.Length;return;}s.Reverse=!s.Reverse;Persist();Render();};
  all.Click+=delegate{bulk=true;foreach(var row in shown)row.Check=row.Allowed&&all.IsChecked==true;bulk=false;Replan();};
  B("Apply").Click+=delegate{Apply();};
  B("Reveal").Click+=delegate{Reveal();};
  table.SelectionChanged+=delegate{var item=table.SelectedItem as Entry;B("MenuEdit").IsEnabled=item!=null;B("Assign").IsEnabled=item!=null;B("Reveal").IsEnabled=item!=null&&!item.PathName.StartsWith("::Shell:");};
  table.MouseDoubleClick+=(o,e)=>{if(ItemsControl.ContainerFromElement(table,e.OriginalSource as DependencyObject) is DataGridRow){if(page==1)MenuEdit();else Reveal();}};
  w.PreviewKeyDown+=(o,e)=>{if(e.Key==Key.F5&&!busy&&page<4)Scan();if(e.Key==Key.Escape&&busy)cts.Cancel();};
  w.Closed+=delegate{if(cts!=null)cts.Cancel();if(monitor!=null)monitor.Dispose();};
  if(!testing){
   InitIdle();
   var area=SystemParameters.WorkArea;
   w.MinWidth=Math.Min(w.MinWidth,area.Width);w.MinHeight=Math.Min(w.MinHeight,area.Height);
   w.Width=Math.Min(w.Width,area.Width);w.Height=Math.Min(w.Height,area.Height);
  }
  w.Loaded+=delegate{InitFrames();InitProfiles();Monitor();Navigate(0);};quiet=false;
 }
 void FavouritePanel(){
  var box=new Window{Owner=w,Width=510,Height=440,WindowStartupLocation=WindowStartupLocation.CenterOwner,Title="Избранное",FontFamily=w.FontFamily,FontSize=14};
  Theme.Dialog(box,w,"Surface");
  var root=new DockPanel{Margin=new Thickness(20)};box.Content=root;
  var title=new TextBlock{Text="Избранное   ·   "+s.Favourites.Count,FontSize=22,FontWeight=FontWeights.SemiBold};
  DockPanel.SetDock(title,Dock.Top);root.Children.Add(title);
  var note=new TextBlock{Text="Добавляйте ярлыки через «Изменить группу». Дата показывает последний запуск из этого окна. Данные хранятся на этом компьютере.",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,8,0,16)};
  DockPanel.SetDock(note,Dock.Top);root.Children.Add(note);
  var list=new StackPanel();root.Children.Add(new ScrollViewer{Content=list,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
  foreach(var saved in s.Favourites.OrderByDescending(f=>f.Used).ThenBy(f=>f.Path)){
   var fav=saved;
   var bar=new DockPanel{Margin=new Thickness(0,0,0,8)};
   var remove=new Button{Content="×",Width=36,ToolTip="Убрать из избранного",Style=(Style)w.Resources[typeof(Button)],Padding=new Thickness(0)};
   DockPanel.SetDock(remove,Dock.Right);bar.Children.Add(remove);
   var launch=new Button{Content="★   "+Path.GetFileNameWithoutExtension(fav.Path)+(fav.Used.Year>1?"    ·    "+fav.Used.ToString("dd.MM.yyyy"):""),ToolTip=fav.Path,Style=(Style)w.Resources[typeof(Button)],Margin=new Thickness(0,0,8,0),HorizontalContentAlignment=HorizontalAlignment.Left};
   bar.Children.Add(launch);list.Children.Add(bar);
   remove.Click+=delegate{
    s.Favourites.Remove(fav);Persist();list.Children.Remove(bar);title.Text="Избранное   ·   "+s.Favourites.Count;
    if(page==0){Smart.Classify(rows,s,Intelligent);Render();}
   };
   launch.Click+=delegate{
    try{
     if(!Data.Link(fav.Path)||!File.Exists(fav.Path)||(!Data.Under(fav.Path,Data.Desktop)&&!Data.Under(fav.Path,Data.Shared)))throw new InvalidOperationException("Ярлык недоступен.");
     using(var scan=new Scanner(s,CancellationToken.None)){
      var item=scan.Load(fav.Path);
      if(fav.Match==null||fav.Match!=item.Match||item.Excluded||item.Broken)throw new InvalidOperationException("Цель недоступна или изменилась. Добавьте ярлык заново.");
     }
     Process.Start(new ProcessStartInfo(fav.Path){UseShellExecute=true});fav.Used=DateTime.Now;Persist();box.Close();
    }catch(Exception ex){MessageBox.Show(box,ex.Message);}
   };
  }
  box.ShowDialog();
 }
 void Diagnose(){
  var issues=Actions.Diagnose(rows);
  var stale=s.Favourites.Where(f=>f.Stale&&rows.Any(e=>!e.Excluded&&Data.CI.Equals(e.PathName,f.Path)&&e.Match==f.Match)).ToList();
  var dialog=new Window{Owner=w,Title="Диагностика рабочего стола",Width=660,Height=480,WindowStartupLocation=WindowStartupLocation.CenterOwner,FontFamily=w.FontFamily,FontSize=14};
  Theme.Dialog(dialog,w,"Surface");
  var root=new DockPanel{Margin=new Thickness(22)};dialog.Content=root;
  var title=new TextBlock{Text="Проверено объектов   "+rows.Count+"      ·      На проверку   "+(issues.Count+stale.Count),FontSize=19,FontWeight=FontWeights.SemiBold};
  DockPanel.SetDock(title,Dock.Top);root.Children.Add(title);
  var sub=new TextBlock{Text="Повторы сравниваются по цели и параметрам. Недоступная цель может быть на отключённом диске. Общие ярлыки и пустые папки показаны для справки.",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,10,0,14)};
  DockPanel.SetDock(sub,Dock.Top);root.Children.Add(sub);
  var bar=new DockPanel{Margin=new Thickness(0,16,0,0)};DockPanel.SetDock(bar,Dock.Bottom);root.Children.Add(bar);
  var missing=new Button{Content="Найти недостающие ярлыки",Style=(Style)w.Resources[typeof(Button)]};
  var review=new Button{Content="В архив · 0",IsEnabled=false,Style=(Style)w.Resources["Primary"],HorizontalAlignment=HorizontalAlignment.Right};
  bar.Children.Add(missing);bar.Children.Add(review);
  var chosen=new HashSet<Entry>();
  var list=new StackPanel();root.Children.Add(new ScrollViewer{Content=list,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
  foreach(var star in stale)list.Children.Add(new TextBlock{Text="Более 90 дней без запуска через «Полку» · "+Path.GetFileName(star.Path),TextWrapping=TextWrapping.Wrap,Margin=new Thickness(4,8,0,8)});
  if(issues.Count==0&&stale.Count==0)list.Children.Add(new TextBlock{Text="Недоступных целей, повторов и пустых папок не найдено.",Margin=new Thickness(0,22,0,0)});
  foreach(var pair in issues.OrderBy(p=>p.Value).ThenBy(p=>p.Key.Name)){
   var entry=pair.Key;
   var check=new CheckBox{Content=pair.Value+"   ·   "+entry.Name,IsEnabled=Actions.Personal(entry),ToolTip=entry.Detail,Margin=new Thickness(4,8,0,8)};
   check.SetResourceReference(Control.ForegroundProperty,"Ink");
   check.Click+=delegate{if(check.IsChecked==true)chosen.Add(entry);else chosen.Remove(entry);review.IsEnabled=chosen.Count>0;review.Content="В архив · "+chosen.Count;};
   list.Children.Add(check);
  }
  bool find=false;
  missing.Click+=delegate{find=true;dialog.DialogResult=true;};
  review.Click+=delegate{dialog.DialogResult=true;};
  if(dialog.ShowDialog()!=true)return;
  if(find){Navigate(2);C("Where").SelectedIndex=0;C("Filter").SelectedIndex=1;if(!busy)Scan();return;}
  try{var batch=Actions.Archive(chosen);if(batch.Items.Count>0)Execute(batch,false);}
  catch(Exception ex){Alert(ex.Message);}
 }
 void EditGroup(){
  var item=table.SelectedItem as Entry;if(item==null||!Intelligent)return;
  var box=new Window{Title="Группа объекта",Width=540,SizeToContent=SizeToContent.Height,WindowStartupLocation=WindowStartupLocation.CenterOwner,Owner=w,ResizeMode=ResizeMode.NoResize,FontFamily=w.FontFamily,FontSize=14};Theme.Dialog(box,w,"Surface");
  var panel=new StackPanel{Margin=new Thickness(23)};box.Content=panel;
  panel.Children.Add(new TextBlock{Text=item.Name,FontSize=19,FontWeight=FontWeights.SemiBold,TextTrimming=TextTrimming.CharacterEllipsis,ToolTip=item.PathName});
  panel.Children.Add(new TextBlock{Text=item.Reason,Margin=new Thickness(0,8,0,16),TextWrapping=TextWrapping.Wrap});
  panel.Children.Add(new TextBlock{Text="Выберите группу или введите своё название",Margin=new Thickness(0,0,0,6)});
  var combo=new ComboBox{IsEditable=true,ItemsSource=Smart.Groups.Concat(s.GroupNames).Concat(rows.Select(e=>e.Category)).Concat(s.Assigned.Select(a=>a.Group)).Distinct().ToList(),Text=item.Category,Height=34,VerticalContentAlignment=VerticalAlignment.Center};
  panel.Children.Add(combo);
  bool wasStarred=item.Starred;
  var fav=new CheckBox{Content="★   Показывать в избранном",IsChecked=item.Starred,Margin=new Thickness(0,12,0,0),IsEnabled=item.Shortcut&&!item.Broken&&!item.Excluded};
  panel.Children.Add(fav);
  var pin=new CheckBox{Content="Оставлять значок на месте при сортировке",IsChecked=s.PinnedIcons.Contains(item.PathName,Data.CI),Margin=new Thickness(0,10,0,0)};
  panel.Children.Add(pin);
  if(item.Suggestions.Length>0){
   var suggestions=new WrapPanel{Margin=new Thickness(0,10,0,0)};
   foreach(var label in item.Suggestions){
    string choice=label;
    var chip=new Button{Content=choice,Style=(Style)w.Resources[typeof(Button)],Margin=new Thickness(0,4,6,0),Padding=new Thickness(10,4,10,4)};
    chip.Click+=delegate{combo.Text=choice;};
    suggestions.Children.Add(chip);
   }
   panel.Children.Add(suggestions);
  }
  if(item.Match!=null)panel.Children.Add(new TextBlock{Text="Такой же выбор будет применён для ярлыков с той же целью и параметрами запуска. При разных назначениях решаете вы.",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,12,0,0)});
  var buttons=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,22,0,0),HorizontalAlignment=HorizontalAlignment.Right};
  var reset=new Button{Content="Автоматически",Style=(Style)w.Resources[typeof(Button)]};
  var cancel=new Button{Content="Назад",IsCancel=true,Style=(Style)w.Resources[typeof(Button)],Margin=new Thickness(8,0,8,0)};
  var save=new Button{Content="Запомнить",Style=(Style)w.Resources["Primary"],IsDefault=true};
  buttons.Children.Add(reset);buttons.Children.Add(cancel);buttons.Children.Add(save);panel.Children.Add(buttons);
  bool clear=false;
  reset.Click+=delegate{clear=true;box.DialogResult=true;};
  save.Click+=delegate{if(!String.IsNullOrWhiteSpace(combo.Text)&&combo.Text.Trim().Length<=42)box.DialogResult=true;else MessageBox.Show(box,"Введите от 1 до 42 символов.");};
  if(box.ShowDialog()!=true)return;
  var prior=s.Assigned.FirstOrDefault(a=>Data.CI.Equals(a.Path,item.PathName));
  var change=new EditRecord{Path=item.PathName,OldMatch=prior==null?null:prior.Match,NewMatch=clear?null:item.Match,OldGroup=prior==null?null:prior.Group,NewGroup=clear?null:combo.Text.Trim()};
  if(fav.IsEnabled&&item.Starred!=(fav.IsChecked==true)){
   s.Favourites.RemoveAll(f=>Data.CI.Equals(f.Path,item.PathName));
   if(fav.IsChecked==true)s.Favourites.Add(new Favourite{Path=item.PathName,Match=item.Match});
   Persist();Smart.Classify(rows,s,true);Render();
  }
  bool pinned=pin.IsChecked==true&&!clear;
  bool pinChanged=pinned!=s.PinnedIcons.Contains(item.PathName,Data.CI);
  if(pinChanged){
   s.PinnedIcons.RemoveAll(path=>Data.CI.Equals(path,item.PathName));if(pinned)s.PinnedIcons.Add(item.PathName);
   Persist();Defaults();RefreshFrames(true);
  }
  if(change.OldGroup==change.NewGroup||(!clear&&prior==null&&combo.Text.Trim()==item.Category&&(pinChanged||wasStarred!=item.Starred)))return;
  var batch=Actions.Plan(new List<Entry>(),"edit","Изменение группы");batch.Edits.Add(change);
  Actions.Run(batch,false);Board.Commit(s,batch,false);Persist();B("Undo").IsEnabled=true;
  Smart.Classify(rows,s,true);Render();RefreshFrames(true);
  if(shown.Contains(item)){table.SelectedItem=item;table.ScrollIntoView(item);}
 }
 void Reveal(){
  var e=table.SelectedItem as Entry;if(e!=null&&(File.Exists(e.PathName)||Directory.Exists(e.PathName)))Process.Start("explorer.exe","/select,\""+e.PathName+"\"");
 }
 void Browse(){
  using(var d=new Forms.FolderBrowserDialog{Description="Выберите папку для поиска",ShowNewFolderButton=false,SelectedPath=chosen}){
   if(d.ShowDialog()==Forms.DialogResult.OK)chosen=d.SelectedPath;
   quiet=true;C("Where").SelectedIndex=chosen==""?0:2;quiet=false;
  }
 }
 void SearchHint(){
  int i=C("Where").SelectedIndex;
  Show("QueryHint",i!=0&&TBox("Query").Text=="");C("What").IsEnabled=i!=0;TBox("Query").IsEnabled=i!=0;
  L("Place").Text=i==0?"Сравнение ярлыков «Пуска» и рабочего стола. Для поиска файлов выберите диск или папку.":(i==1?"Локальные диски":chosen)+"   •   Имя или варианты через ; например .pdf; .docx";
 }
 void ResetSearch(){if(page==2){ReleaseRows();scanned=false;scanInfo="";skipped=0;limited=false;Render();}}
 void Monitor(){
  if(monitor!=null)monitor.Dispose();monitor=null;
  var status=L("WatchStatus");status.Text="";
  if(testing||(!s.AutoDesk&&!s.AutoStart))return;
  try{
   monitor=new Watcher(s,()=>!busy&&w.IsEnabled,(done,errors)=>{
    status.Text=errors>0?"Автопорядок • ошибки: "+errors:"Автопорядок • готово: "+done;
    B("Undo").IsEnabled=Actions.History(false).Any();
    if(page==4)Navigate(4);else if(page<4)L("Status").Text="Автопорядок изменил список. Нажмите F5 для обновления.";
   });
   status.Text="●  Автопорядок включён";
  }catch(Exception ex){status.Text="Автопорядок недоступен";Alert(ex.Message);}
 }
 void Persist(){if(!testing)Data.Save(s,Data.Config);}
 void SaveSettings(){
  var t=new Settings{Menu=s.Menu,Favourites=s.Favourites,GroupNames=s.GroupNames,PinnedIcons=s.PinnedIcons,TargetDisplay=s.TargetDisplay,Displays=s.Displays,RestoreProfiles=s.RestoreProfiles,Workspaces=s.Workspaces,Tray=s.Tray,Shortcuts=s.Shortcuts,AutomaticUpdates=s.AutomaticUpdates,Look=s.Look,Eco=K("Eco").IsChecked==true,Frames=s.Frames,Assigned=s.Assigned,Variant=s.Variant,Space=s.Space,Blocks=s.Blocks,Gap=s.Gap,Corner=s.Corner,Direction=s.Direction,AutoDesk=K("AutoDesk").IsChecked==true,AutoStart=K("AutoStart").IsChecked==true,Mode=s.Mode,Sort=s.Sort,Reverse=s.Reverse,Date=C("Date").SelectedIndex,IncludeCommon=K("Common").IsChecked==true,Subfolders=K("Deep").IsChecked==true,HideTools=K("HideTools").IsChecked==true,Rules=TBox("Rules").Text,Exclude=TBox("Exclude").Text};
  try{using(new Scanner(t,CancellationToken.None)){}Data.Save(t,Data.Config);s=t;Monitor();RefreshFrames(true);Alert("Настройки сохранены.");}catch(Exception ex){Alert(ex.Message);}
 }
 public void Navigate(int id){
  quiet=true;
  if(id!=4)Get<ListBox>("Logs").ItemsSource=null;
  if(id>=4)ReleaseRows();
  page=id;
  if(id!=1)shareMenu=false;
  table.RowHeight=id==1?40:51;
  Get<Border>("Banner").Height=id==1?82:104;
  Show("MenuBar",id==1);
  for(int i=0;i<6;i++){
   nav[i].SetResourceReference(Control.BackgroundProperty,i==page?"Tint":"Clear");nav[i].SetResourceReference(Control.ForegroundProperty,i==page?"Link":"Body");
   nav[i].FontWeight=i==page?FontWeights.SemiBold:FontWeights.Normal;
  }
  L("Heading").Text=names[id];L("Subhead").Text=labels[id];
  Show("Displays",id==0&&Forms.Screen.AllScreens.Length>1);Show("Health",id==0);Show("Snap",id==0);Show("Main",id<4);Show("Prefs",id==5);Show("History",id==4);Show("Refresh",id<4);Show("Undo",id<4);
  Show("ScanBox",id==2);Show("Banner",id!=2);
  B("Undo").IsEnabled=Actions.History(false).Any();
  if(id==5){
   K("Eco").IsChecked=s.Eco;K("AutoDesk").IsChecked=s.AutoDesk;K("AutoStart").IsChecked=s.AutoStart;K("Common").IsChecked=s.IncludeCommon;K("Deep").IsChecked=s.Subfolders;K("HideTools").IsChecked=s.HideTools;
   TBox("Rules").Text=s.Rules;TBox("Exclude").Text=s.Exclude;C("Date").SelectedIndex=s.Date;
  }else if(id==4){
   var list=Get<ListBox>("Logs");list.ItemsSource=Actions.History().ToList();list.SelectedIndex=0;
   B("Restore").IsEnabled=list.SelectedItem!=null;
   if(list.SelectedItem==null)TBox("Details").Text="После первой операции здесь можно будет вернуть изменения.";
  }else{
   Options("Mode",new[]{"Значки · столбцы|Значки · строки|По папкам|Компактно|Умная раскладка",String.Join("|",StartMenu.Schemes),"На рабочий стол","Панель задач|Пуск · Windows 11|Пуск · Windows 10"}[id],id==0?s.Mode:id==1?s.Menu.Scheme:0);
   Options("Sort",id==1?"Все папки|Только корень|Корень и Полка":"По категориям|По алфавиту|По дате|По годам|По расширению|По состоянию",id==1?s.Menu.Scope:s.Sort);
   C("Mode").ToolTip=id==1?"Схема группировки меню":"Режим";
   C("Sort").ToolTip=id==1?"Какие папки разрешено разбирать":"Сортировка";
   C("Mode").IsEnabled=id==0||id==1||id==3;
   Options("Filter",id==1?"Все ярлыки|Для переноса|На проверку|Служебные|Повторы|Недоступные|Личные|Общие|Без изменений|В корне":id==2?"Все файлы|Нет ярлыка|Уже есть|Недоступные":id==0?"Все объекты|Повторы|Игры|Недоступные|Личные|Общие|Разобрать|Проверить группы|Избранное":"Все ярлыки|Повторы|Игры|Недоступные|Личные|Общие",id==2?1:0);
   TBox("Search").Text="";
   table.Columns[3].Header=s.Date==0?"Создан":"Изменён";
   Show("CompactBar",Compact);Show("SmartBar",Intelligent);Show("Sort",!Intelligent);Show("Preset",Intelligent);if(id==2)SearchHint();
  }
  quiet=false;
  if(id<4)Scan();
 }
 void Lock(bool on){
  busy=on;foreach(var b in nav)b.IsEnabled=!on;
  foreach(string key in new[]{"ScanBox","Table","Mode","Sort","Filter","Reverse","Search","Apply","Stats","MenuBar","SmartBar","Preset","CompactBar","Snap","Undo","Reveal","FrameSwitch","FrameButton"})Get<FrameworkElement>(key).IsEnabled=!on;
  L("RefreshText").Text=on?"Остановить":"Обновить";
  if(!on){C("Mode").IsEnabled=page==0||page==1||page==3;B("Undo").IsEnabled=Actions.History(false).Any();B("Reveal").IsEnabled=false;}
 }
 void Scan(){
  if(busy||page>=4)return;
  string dir=C("Where").SelectedIndex==0?"@start":C("Where").SelectedIndex==1?"@pc":chosen;
  bool programs=dir=="@start"||C("What").SelectedIndex==0;
  string query=TBox("Query").Text.Trim();
  if(page==2&&!programs&&query==""&&dir=="@pc"){Alert("Введите часть имени файла или расширение для поиска по всем дискам.");return;}
  if(page==2&&dir==""){Alert("Выберите папку.");return;}
  Lock(true);
  ReleaseRows();skipped=0;limited=false;
  if(cts!=null)cts.Dispose();cts=new CancellationTokenSource();var token=cts.Token;
  L("Empty").Text="Поиск…";Show("Empty",true);L("Status").Text="Esc — остановить поиск";L("Count").Text="Читаем список файлов…";L("Notice").Text="";
  foreach(var t in digits)t.Text="…";
  int id=page;
  var thread=new Thread(new ThreadStart(delegate{
   List<Entry> result=new List<Entry>();string problem="";
   try{using(var scan=new Scanner(s,token)){result=scan.Scan(id,dir,query,programs);if(id==1)StartMenu.Inventory(result,s,token);if(id==0)foreach(var row in result){token.ThrowIfCancellationRequested();Smart.Metadata(row);}skipped=scan.Skip;limited=scan.Limited;}}
   catch(OperationCanceledException){problem="Поиск остановлен.";}catch(Exception ex){problem=ex.Message;}
   w.Dispatcher.BeginInvoke(new Action(delegate{
    if(id==1&&problem!="")result.Clear();
    Lock(false);rows=result;scanned=true;scanInfo=problem;viewError="";auto=false;
    if(page==0){
     try{using(var view=new DesktopView()){
      grid=new GridLayout(view);auto=view.Auto;if(!testing)Smart.Inventory(rows,view,s);
     }}catch{viewError="Координаты недоступны. Выберите режим «По папкам».";}
    }
    foreach(var e in rows)e.PropertyChanged+=Changed;
    Defaults();
    if(page==0)RefreshFrames(false);
    if(Ready!=null)Ready();
   }));
  }));
  thread.IsBackground=true;thread.SetApartmentState(ApartmentState.STA);thread.Start();
 }
 bool Position{get{return page==0&&C("Mode").SelectedIndex!=2;}}
 void Changed(object o,PropertyChangedEventArgs e){if(e.PropertyName=="Check"&&!bulk)Replan();}
 void Defaults(){
  if(page==1){bulk=true;try{MenuDefaults();}finally{bulk=false;}Render();return;}
  if(page==0)Smart.Classify(rows,s,Intelligent);
  bulk=true;
  foreach(var e in rows){
   e.Allowed=!e.Excluded&&(Position?e.Located&&!auto&&!s.PinnedIcons.Contains(e.PathName,Data.CI):page==2?e.Missing&&!e.Broken:page==3?!e.Broken:e.Shortcut&&!e.Common);
   e.Check=e.Allowed&&page<2;
  }
  bulk=false;Render();
 }
 void Render(){
  if(page>3||busy)return;
  string q=TBox("Search").Text.Trim();Show("Hint",q=="");int f=C("Filter").SelectedIndex;
  Show("SmartBar",Intelligent);Show("Preset",Intelligent);Show("Sort",!Intelligent);
  if(page==1){MenuRender(q,f);return;}
  B("Reverse").Content=Intelligent?"\uE72A":"\uE8CB";
  B("Reverse").SetResourceReference(Control.BackgroundProperty,!Intelligent&&s.Reverse?"Tint":"Surface");
  B("Reverse").ToolTip=Intelligent?"Следующий вариант":s.Reverse?"Вернуть обычный порядок":"Обратный порядок";
  var filtered=rows.Where(e=>(page!=0||Position||e.Shortcut)&&(q==""||(e.Detail+" "+e.Category+" "+e.Name).IndexOf(q,StringComparison.OrdinalIgnoreCase)>=0)
   &&(f<=0||(page==2?(f==1?e.Missing:f==2?!e.Missing:e.Broken):(f==1?e.Duplicate:f==2?e.Category=="Игры":f==3?e.Broken:f==4?!e.Common:f==5?e.Common:f==8?e.Starred:f==7?e.Review:e.Category=="Разобрать"))));
  shown=Intelligent?filtered.OrderBy(e=>Smart.Priority(e.Category)).ThenBy(e=>e.Category).ThenBy(Smart.Cluster).ThenBy(Smart.Rank).ThenBy(e=>e.Name).ToList():Data.Order(filtered,s);table.ItemsSource=shown;
  B("Assign").IsEnabled=table.SelectedItem!=null;
  if(shown.Count>0)table.ScrollIntoView(shown[0]);
  var population=rows.Where(e=>page!=0||Position||e.Shortcut).ToList();
  captions[0].Text=Position?"Всего объектов":"Всего ярлыков";captions[1].Text=Intelligent?"Проверить группы":"Игры";captions[2].Text="С повторами";
  digits[0].Text=population.Count.ToString();digits[1].Text=population.Count(e=>Intelligent?e.Review:e.Category=="Игры").ToString();digits[2].Text=population.Count(e=>e.Duplicate).ToString();
  Show("Empty",shown.Count==0);L("Empty").Text=scanInfo!=""?scanInfo:!scanned?"Нажмите «Найти», чтобы начать поиск.":rows.Count==0?"Ничего не найдено.":"Нет совпадений. Измените фильтр.";
  L("Status").Text="Показано "+shown.Count+" из "+population.Count+(limited?"   ·   Лимит 5 000. Уточните поиск.":"")+(skipped>0?"   ·   Пропущено: "+skipped:"");
  Replan();
 }
 void Replan(){
  selected=shown.Where(e=>e.Allowed&&e.Check).ToList();
  all.IsChecked=selected.Count>0&&selected.Count==shown.Count(x=>x.Allowed);all.IsEnabled=shown.Any(x=>x.Allowed);
  if(page==1){MenuReplan();return;}
  table.Columns[2].Header=Intelligent?"Группа":"Категория";
  table.Columns[5].Header=Intelligent?"Столбец, ряд":Position?"Порядок · X × Y":page==3?"Порядок":page==2?"Новый ярлык":"Папка";
  var planned=new HashSet<string>(Data.CI);int i=0;
  foreach(var e in shown){
   e.Plan=e.Allowed?"—":e.Excluded?"Исключение":Position?(s.PinnedIcons.Contains(e.PathName,Data.CI)?"Закреплено":auto?"Авторасстановка":"Нет позиции"):page<2?"Общий ярлык":"—";
   if(!e.Allowed||!e.Check)continue;
   if(page==3){e.Plan=(++i).ToString("00");continue;}
   if(Position)continue;
   string group=Data.Group(e,s.Sort);if(!Data.Clean(group))group="Прочее";
   string to=page==2?Path.Combine(Data.Desktop,e.Shortcut?Path.GetFileName(e.PathName):e.Name+".lnk"):Data.FolderTarget(e,page==0,s.Sort);
   e.Destination=Data.CI.Equals(to,e.PathName)?to:Data.Unique(to,planned);e.Plan=page==2?Path.GetFileName(e.Destination):group;
  }
  Show("CompactBar",Compact);C("Gap").IsEnabled=K("Blocks").IsEnabled=s.Sort==0;
  bool fits=true;
  if(Intelligent){
   int review=rows.Count(e=>e.Review);
   L("PresetHint").Text=review>0?"Проверить группы · "+review+"   ·   Выберите фильтр или строку с ?":Smart.Hints[s.Variant];
   L("PresetHint").ToolTip=Smart.Hints[s.Variant];
   fits=grid!=null&&Board.Plan(grid,selected,s,s.Variant);
  }else if(Compact)fits=grid!=null&&grid.Arrange(selected,s);
  else if(Position)Data.Positions(selected,C("Mode").SelectedIndex);
  L("Count").Text="Выбрано: "+selected.Count+" из "+shown.Count;
  info=Position?(auto?"Отключите «Вид → Упорядочить значки автоматически» на рабочем столе.":viewError!=""?viewError:"Изменятся только места выбранных значков. Файлы останутся на месте."):
    page==0?"Личные ярлыки попадут в папку «Полка». Общие останутся на месте.":page==2?"Выберите файлы. На рабочем столе появятся ярлыки, оригиналы останутся на месте.":"Порядок в файле совпадёт со списком. Настройки Windows не изменятся.";
  if(Compact&&!auto&&viewError==""){
   info=!fits?"Недостаточно мест на экране. Уменьшите отступ или выберите меньше ярлыков.":s.Sort==0?"Сетка выбранного экрана. Остальные объекты остаются на месте.":"Отступы доступны при сортировке по категориям.";
  }
  if(Intelligent&&!auto&&viewError==""){
   int uncertain=selected.Count(e=>e.Category=="Разобрать");
   info=!fits?"Недостаточно места для групп. Сократите выбор или используйте компактный режим.":selected.Select(e=>e.Category).Distinct().Count()+" групп. Выберите строку, чтобы изменить её группу."+(uncertain>0?" Разобрать: "+uncertain:"");
  }
  L("Notice").Text=info;
  B("Apply").IsEnabled=selected.Count>0&&fits;
  B("Apply").Content=page==3?"Экспорт макета…":"Предпросмотр   →";
 }

 string Describe(Batch b,bool undo){
  if(b.Kind=="edit")return String.Join("\r\n",b.Edits.Where(e=>e.NewGroup!=e.OldGroup).Select(e=>Path.GetFileName(e.Path)+"    →    "+(e.OldGroup??"Автоматически")));
  if(b.Title=="Снимок значков")return String.Join("\r\n",b.Items.Select(c=>(c.From.StartsWith("::Shell:")?"Системный значок":Path.GetFileName(c.From))+"    →    "+c.Before));
  var lines=b.Items.Where(x=>!undo||x.Done).Select(x=>b.Kind=="position"?Path.GetFileName(x.From)+"     "+(undo?x.After:x.Before)+"   →   "+(undo?x.Before:x.After):undo?(b.Kind=="create"?"Удалить созданный ярлык: "+x.To:x.To+"\r\n   →   "+x.From):x.From+"\r\n   →   "+x.To);
  return String.Join("\r\n\r\n",lines);
 }
 bool Confirm(Batch b,bool undo){
  if(b.Kind=="position"){
   var preview=new DesktopPreview(page==0?rows:new List<Entry>());
   if(Intelligent&&!undo){
    preview.Variant=s.Variant;preview.ShowGroups=s.Frames.Enabled;preview.Prefs=s.Frames.Profile(dark);preview.Options=s;
    preview.Rearrange=index=>{
     if(!Board.Plan(grid,selected,s,index))return null;
     return new Board(grid,rows,new HashSet<string>(selected.Select(t=>t.PathName),Data.CI),index,s.Space,true);
    };
   }
   Action<bool> refresh=night=>{if(preview.SwitchTheme!=null)preview.SwitchTheme(night);};
   ProfileChanged+=refresh;bool approved;
   try{approved=preview.Confirm(w,b,undo);}finally{ProfileChanged-=refresh;}
   if(Intelligent&&!undo){if(approved)C("Preset").SelectedIndex=preview.Variant;Replan();}
   return approved;
  }
  var box=new Window{Title=undo?"Подтверждение отмены":"Предпросмотр",Owner=w,Width=735,Height=535,MinHeight=360,MinWidth=480,WindowStartupLocation=WindowStartupLocation.CenterOwner,FontFamily=w.FontFamily,FontSize=14};Theme.Dialog(box,w,"Surface");
  var panel=new DockPanel{Margin=new Thickness(23)};box.Content=panel;
  var head=new TextBlock{Text=(b.Title=="Снимок значков"?"Восстановить снимок":undo?"Отменить операцию":"Проверьте изменения")+"   ·   "+(b.Kind=="edit"?b.Edits.Count(e=>e.OldGroup!=e.NewGroup):b.Items.Count(c=>!undo||c.Done)),FontSize=21,FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,0,0,9)};
  DockPanel.SetDock(head,Dock.Top);panel.Children.Add(head);
  var sub=new TextBlock{Text=b.Kind=="position"?"Проверьте координаты значков на рабочем столе.":b.Kind=="edit"?"Вернуть прежнее распределение по группам без перемещения значков?":undo?"Изменённые и отсутствующие ярлыки будут пропущены.":b.Title=="Архив ярлыков"?"Личные ярлыки будут перенесены в локальный архив. Исходные программы и документы останутся на месте.":info+(page==1?" Перенос ярлыков может повлиять на существующие закрепления.":""),TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,15)};
  DockPanel.SetDock(sub,Dock.Top);panel.Children.Add(sub);
  var actions=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,16,0,0)};
  var ok=new Button{Content=undo&&b.Title!="Снимок значков"?"Да, отменить":"Применить",Style=(Style)w.Resources["Primary"]};
  ok.Click+=delegate{box.DialogResult=true;};
  actions.Children.Add(new Button{Content="Назад",Style=(Style)w.Resources[typeof(Button)],IsCancel=true,Margin=new Thickness(0,0,12,0)});actions.Children.Add(ok);
  DockPanel.SetDock(actions,Dock.Bottom);panel.Children.Add(actions);
  panel.Children.Add(new TextBox{Text=Describe(b,undo),IsReadOnly=true,TextWrapping=TextWrapping.Wrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,BorderThickness=new Thickness(0),Padding=new Thickness(14)});
  return box.ShowDialog()==true;
 }
 void Apply(){
  if(page==1){MenuPreview();return;}
  if(page==3){
   int mode=C("Mode").SelectedIndex;bool json=mode==1;
   var file=new SaveFileDialog{FileName=new[]{"Taskbar.xml","Start11.json","Start10.xml"}[mode],Filter=json?"Макет Windows 11|*.json":"Макет Windows|*.xml"};
   if(file.ShowDialog(w)==true){File.WriteAllText(file.FileName,Actions.Export(selected,mode),new UTF8Encoding(false));Alert("Макет сохранён. Для его применения требуется настройка политик Windows.");}
   return;
  }
  var b=Actions.Plan(selected,Position?"position":page==2?"create":"move",Position?"Расстановка значков":page==2?"Создание ярлыков":names[page]+" • папки");
  if(b.Items.Count==0&&Position){Execute(b,false);return;}
  if(b.Items.Count==0){Alert("Все выбранные ярлыки уже на своих местах.");return;} Execute(b,false);
 }
 void Undo(Batch b){if(b!=null)Execute(b,true);}
 void Execute(Batch b,bool undo,bool approved=false){
  if(!approved&&!Confirm(b,undo))return;
  if(b.Items.Count==0&&b.Edits.Count==0)return;
  try{
   Mouse.OverrideCursor=Cursors.Wait;
   List<string> errors;
   if(monitor!=null){monitor.Ignore(b);monitor.Pause(true);}
   try{if(Intelligent&&!undo&&b.Kind=="position"&&b.Items.Count>0)Actions.Snapshot(rows);errors=Actions.Run(b,undo);}finally{if(monitor!=null)monitor.Pause(false);}
   Mouse.OverrideCursor=null;
   if(b.Edits.Count>0){Board.Commit(s,b,undo);Persist();}
   if(b.Kind=="position"||b.Kind=="edit")RefreshFrames(true);
   if(errors.Count>0)Alert("Не удалось выполнить: "+errors.Count+"\n\n"+String.Join("\n",errors.Take(6)));
   else Alert(b.Title=="Снимок значков"?"Снимок восстановлен.":undo?"Изменения отменены.":"Готово. Отменить изменения можно в разделе «История».");
  }catch(Exception ex){Mouse.OverrideCursor=null;Alert(ex.Message);}
  if(page==4)Navigate(4);else Scan();
 }
}
