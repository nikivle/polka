using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

partial class App {
 bool shareMenu;
 void InitMenu(){
  B("MenuEdit").Click+=delegate{MenuEdit();};
  B("MenuSettings").Click+=delegate{MenuSettings();};
  B("MenuSelect").Click+=delegate{
   bulk=true;
   foreach(var row in shown)row.Check=row.Allowed&&!row.Review;
   bulk=false;Replan();
  };
  B("MenuCatalog").Click+=delegate{MenuPreview(true);};
 }
 void ChangeMenu(){
  var p=s.Menu;
  p.Scheme=C("Mode").SelectedIndex;p.Scope=C("Sort").SelectedIndex;
  if(p.Scheme<0||p.Scope<0)return;
  Persist();Defaults();
 }
 void MenuDefaults(){
  StartMenu.Classify(rows,s.Menu,shareMenu);
  foreach(var e in rows)e.Check=e.Allowed&&!e.Review;
 }
 bool MenuMatch(Entry e,int f){
  switch(f){
   case 1:return e.Allowed;
   case 2:return e.Review;
   case 3:return e.Helper;
   case 4:return e.Duplicate;
   case 5:return e.Broken;
   case 6:return !e.Common;
   case 7:return e.Common;
   case 8:return !e.Allowed;
   case 9:return e.MenuSource=="В корне";
   default:return true;
  }
 }
 void MenuRender(string query,int filter){
  var matched=rows.Where(e=>MenuMatch(e,filter)&&(query==""||(e.Name+" "+e.MenuSource+" "+e.MenuFolder+" "+e.Publisher+" "+e.Target+" "+e.Product).IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0));
  shown=matched.OrderBy(e=>!e.Allowed).ThenBy(e=>e.MenuFolder,Data.CI).ThenBy(e=>e.Name,Data.CI).ToList();
  if(s.Menu.Reverse)shown.Reverse();
  table.ItemsSource=shown;
  if(shown.Count>0)table.ScrollIntoView(shown[0]);
  B("MenuEdit").IsEnabled=table.SelectedItem!=null;
  captions[0].Text="Всего ярлыков";captions[1].Text="Для переноса";captions[2].Text="На проверку";
  digits[0].Text=rows.Count.ToString();digits[1].Text=rows.Count(x=>x.Allowed).ToString();digits[2].Text=rows.Count(x=>x.Review).ToString();
  Show("Empty",shown.Count==0);
  L("Empty").Text=scanInfo!=""?scanInfo:rows.Count==0?"Ярлыков не найдено.":"Нет совпадений. Измените фильтр.";
  L("Status").Text="Показано "+shown.Count+" из "+rows.Count+"   ·   Общих "+rows.Count(e=>e.Common)+(skipped>0?"   ·   Пропущено "+skipped:"");
  B("Reverse").SetResourceReference(Control.BackgroundProperty,s.Menu.Reverse?"Tint":"Surface");
  B("Reverse").Content="\uE8CB";B("Reverse").ToolTip="Обратный порядок списка";
  L("MenuHint").Text=StartMenu.Hints[s.Menu.Scheme];
  MenuHeaders();
  Replan();
 }
 void MenuHeaders(){
  table.Columns[2].Header="Тема";table.Columns[3].Header="Сейчас";table.Columns[5].Header="Новая папка";
 }
 void MenuReplan(){
  MenuHeaders();
  foreach(var e in shown)e.Plan=e.Allowed?(e.Check?e.MenuFolder:"—"):e.Status=="На месте"?"На месте":"Без изменений";
  StartMenu.Plan(selected);
  int count=selected.Select(e=>e.MenuFolder).Distinct(Data.CI).Count();
  int invalid=selected.Count(e=>e.Destination==null);
  L("Count").Text="Перенести "+selected.Count+"   ·   Папок "+count;
  L("Notice").Text=invalid>0?"Проверьте недоступные пути: "+invalid:limited?"Достигнут лимит списка. Список неполный.":shareMenu?"Включены общие ярлыки. Изменения затронут всех пользователей.":"Только отмеченные строки текущего списка. Общие ярлыки остаются на месте.";
  B("Apply").IsEnabled=selected.Count>0&&invalid==0;
  B("Apply").Content="Открыть план   →";
  B("MenuCatalog").IsEnabled=shown.Count>0;
  B("MenuSelect").IsEnabled=shown.Any(e=>e.Allowed);
 }
 Window MenuWindow(string title,double width,double height){
  var box=new Window{Owner=w,Title=title,WindowStartupLocation=WindowStartupLocation.CenterOwner,
   Width=Math.Min(width,SystemParameters.WorkArea.Width),Height=Math.Min(height,SystemParameters.WorkArea.Height),
   FontFamily=w.FontFamily,FontSize=14,MinWidth=460,MinHeight=340};
  Theme.Dialog(box,w,"Surface");return box;
 }
 Button MenuButton(string label,bool primary){
  return new Button{Content=label,Style=(Style)w.Resources[primary?(object)"Primary":typeof(Button)],Margin=new Thickness(6,0,0,0)};
 }
 TextBlock MenuText(string text,bool heading){
  var label=new TextBlock{Text=text,TextWrapping=TextWrapping.Wrap,FontSize=heading?19:13,FontWeight=heading?FontWeights.SemiBold:FontWeights.Normal,Margin=new Thickness(0,4,0,9)};
  label.SetResourceReference(TextBlock.ForegroundProperty,heading?"Ink":"Body");return label;
 }
 StackPanel MenuFooter(DockPanel root,Window box,Button accept){
  var bar=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,12,0,0)};
  DockPanel.SetDock(bar,Dock.Bottom);root.Children.Add(bar);
  var cancel=MenuButton("Назад",false);cancel.IsCancel=true;
  bar.Children.Add(cancel);bar.Children.Add(accept);return bar;
 }
 void MenuSettings(){
  if(page!=1||busy)return;
  var p=s.Menu;var box=MenuWindow("Настройки «Пуска»",585,590);
  var root=new DockPanel{Margin=new Thickness(22)};box.Content=root;
  var apply=MenuButton("Сохранить",true);MenuFooter(root,box,apply);
  var body=new StackPanel();root.Children.Add(new ScrollViewer{Content=body,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
  body.Children.Add(MenuText("Как собирать папки",true));
  body.Children.Add(MenuText("Названия папок",false));
  var prefix=new ComboBox{ItemsSource=new[]{"Полка · Музыка","Музыка  —  без префикса","03 · Музыка  —  по разделам"},SelectedIndex=p.Names,Height=36};
  body.Children.Add(prefix);
  body.Children.Add(MenuText("Справка, удаление программ и обслуживание",false));
  var helpers=new ComboBox{ItemsSource=new[]{"Отдельная папка","С основной программой","Оставить на месте"},SelectedIndex=p.Helpers,Height=36};
  body.Children.Add(helpers);
  var merge=new CheckBox{Content="В схеме «По задачам» объединять одиночные темы",IsChecked=p.MergeSingles,Margin=new Thickness(0,14,0,0)};
  body.Children.Add(merge);
  body.Children.Add(MenuText("Если личный ярлык в теме только один, он попадёт в крупный раздел. Ручные назначения сохранятся.",false));
  var shared=new CheckBox{Content="Разрешить перенос общих ярлыков в этом сеансе",IsChecked=shareMenu,IsEnabled=StartMenu.Elevated()&&s.IncludeCommon,Margin=new Thickness(0,18,0,4)};
  body.Children.Add(shared);
  body.Children.Add(MenuText("Общие папки доступны для изменения только с правами администратора и при включённом показе общих ярлыков. Перенос затронет всех пользователей.",false));
  body.Children.Add(MenuText("Автопорядок новых личных ярлыков включается отдельно в настройках. Он использует выбранную схему и пропускает спорные варианты. Автозагрузка и системные папки защищены.",false));
  var reset=new CheckBox{Content="Сбросить назначения и защиту папок «Пуска»",Margin=new Thickness(0,5,0,0)};
  body.Children.Add(reset);
  apply.Click+=delegate{box.DialogResult=true;};
  if(box.ShowDialog()!=true)return;
  p.MergeSingles=merge.IsChecked==true;shareMenu=shared.IsChecked==true;p.Names=prefix.SelectedIndex;p.Helpers=helpers.SelectedIndex;
  if(reset.IsChecked==true){p.Choices.Clear();p.Keep.Clear();}
  Persist();Defaults();
 }
 void MenuEdit(){
  var item=table.SelectedItem as Entry;if(item==null||page!=1||busy)return;
  var box=MenuWindow("Назначение папки",560,485);
  var root=new DockPanel{Margin=new Thickness(22)};box.Content=root;
  var save=MenuButton("Запомнить",true);var footer=MenuFooter(root,box,save);
  var reset=MenuButton("Автовыбор",false);footer.Children.Insert(0,reset);
  var body=new StackPanel();root.Children.Add(new ScrollViewer{Content=body,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
  body.Children.Add(MenuText(item.Name,true));
  body.Children.Add(MenuText("Сейчас  ·  "+item.MenuSource+"\n"+item.Reason,false));
  var names=rows.Select(e=>e.Category).Concat(Smart.Groups).Concat(s.Menu.Choices.Select(x=>x.Group)).Distinct(Data.CI).OrderBy(x=>x).ToArray();
  var group=new ComboBox{IsEditable=true,Text=item.Category,ItemsSource=names,Height=36,IsEnabled=item.MenuBlock==null};
  body.Children.Add(group);
  var many=new CheckBox{Content="Для всех отмеченных в списке ("+selected.Count+")",IsEnabled=selected.Count>0&&item.MenuBlock==null,Margin=new Thickness(0,14,0,8)};
  var inherited=item.LockedFolder&&!s.Menu.Keep.Contains(Path.GetDirectoryName(item.PathName),Data.CI);
  var keep=new CheckBox{Content=inherited?"Защита включена у родительской папки":"Не трогать эту папку и вложенные папки",IsChecked=item.LockedFolder,IsEnabled=!inherited&&item.MenuSource!="В корне"&&item.MenuBlock==null};
  body.Children.Add(many);body.Children.Add(keep);
  body.Children.Add(MenuText("Введите тему без префикса. Назначение запоминается по цели и параметрам запуска. «Автовыбор» снимает ручное назначение. Перенос выполняется отдельно после просмотра плана.",false));
  bool clear=false;
  save.Click+=delegate{
   if(!StartMenu.Valid(group.Text.Trim())||group.Text.Trim().Length>45){MessageBox.Show(box,"Укажите безопасное название папки длиной от 1 до 45 символов.");return;}
   box.DialogResult=true;
  };
  reset.Click+=delegate{clear=true;box.DialogResult=true;};
  if(box.ShowDialog()!=true)return;
  var targets=many.IsChecked==true?selected.ToList():new List<Entry>{item};
  var ids=new HashSet<string>(targets.Where(e=>e.MenuBlock==null).Select(StartMenu.Id));
  bool edit=clear||many.IsChecked==true||group.Text.Trim()!=item.Category||item.LockedFolder==(keep.IsChecked==true);
  if(edit){
   s.Menu.Choices.RemoveAll(x=>ids.Contains(x.Path));
   if(!clear)foreach(var id in ids)s.Menu.Choices.Add(new Assignment{Path=id,Group=group.Text.Trim()});
  }
  var parent=Path.GetDirectoryName(item.PathName);
  if(keep.IsEnabled){
   s.Menu.Keep.RemoveAll(x=>Data.CI.Equals(x,parent));
   if(keep.IsChecked==true)s.Menu.Keep.Add(parent);
  }
  Persist();
  bulk=true;
  try{
   StartMenu.Classify(rows,s.Menu,shareMenu);
   foreach(var row in rows)row.Check=row.Allowed&&(row.Check||edit&&targets.Contains(row)&&!clear);
  }finally{bulk=false;}
  Render();
  if(shown.Contains(item)){table.SelectedItem=item;table.ScrollIntoView(item);}
 }
 void MenuPreview(bool catalog=false){
  var choices=catalog?shown.ToList():selected.Where(e=>e.Destination!=null).ToList();
  if(choices.Count==0)return;
  var box=MenuWindow(catalog?"Пуск · каталог":"Пуск · план перемещений",880,615);
  var root=new DockPanel{Margin=new Thickness(22)};box.Content=root;
  var apply=MenuButton("Перенести",true);MenuFooter(root,box,apply);
  var header=new StackPanel();DockPanel.SetDock(header,Dock.Top);root.Children.Add(header);
  var title=MenuText("",true);header.Children.Add(title);
  header.Children.Add(MenuText(catalog?"Выберите тему и нажмите на ярлык, чтобы найти его в списке. Здесь видны и защищённые ярлыки. Файлы остаются на месте.":"Выберите папку слева. Снимите флажок, чтобы оставить ярлык на месте. Перенос может повлиять на закрепления. Отмена доступна в истории.",false));
  var grid=new Grid();grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(2,GridUnitType.Star)});grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(3,GridUnitType.Star)});root.Children.Add(grid);
  var folders=new ListBox{Margin=new Thickness(0,0,14,0),HorizontalContentAlignment=HorizontalAlignment.Stretch};
  ScrollViewer.SetHorizontalScrollBarVisibility(folders,ScrollBarVisibility.Disabled);grid.Children.Add(folders);
  var list=new StackPanel();var scroll=new ScrollViewer{Content=list,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};Grid.SetColumn(scroll,1);grid.Children.Add(scroll);
  Entry focus=null;
  var included=new HashSet<Entry>(choices);
  var buckets=choices.GroupBy(e=>e.MenuFolder,Data.CI).OrderBy(g=>g.Key).ToArray();
  var captions=new List<TextBlock>();
  Action update=delegate{
   if(catalog){
    title.Text=StartMenu.Schemes[s.Menu.Scheme]+"    ·    Тем  "+buckets.Length+"    ·    Ярлыков  "+choices.Count;
    apply.Visibility=Visibility.Collapsed;
    for(int i=0;i<buckets.Length;i++)captions[i].Text=buckets[i].First().Category+"   ·   "+buckets[i].Count();
    return;
   }
   int affected=included.Count(e=>e.Common);
   title.Text="Папок  "+included.Select(e=>e.MenuFolder).Distinct(Data.CI).Count()+"    ·    Ярлыков  "+included.Count+"    ·    Общих  "+affected;
   apply.IsEnabled=included.Count>0;
   apply.Content=affected==0?"Перенести":"Перенести для всех";
   for(int i=0;i<buckets.Length;i++)captions[i].Text=buckets[i].Key+"   ·   "+buckets[i].Count(e=>included.Contains(e))+" / "+buckets[i].Count();
  };
  foreach(var bucket in buckets){
   var caption=MenuText("",false);caption.Margin=new Thickness(8,9,8,9);caption.FontWeight=FontWeights.SemiBold;
   captions.Add(caption);folders.Items.Add(caption);
  }
  Action show=delegate{
   if(folders.SelectedIndex<0)return;
   list.Children.Clear();scroll.ScrollToHome();
   var items=buckets[folders.SelectedIndex];
   var head=MenuText(catalog?items.First().Category:items.Key,true);list.Children.Add(head);
   var toggle=MenuButton(items.All(included.Contains)?"Снять всю папку":"Отметить всю папку",false);
   toggle.HorizontalAlignment=HorizontalAlignment.Left;if(!catalog)list.Children.Add(toggle);
   foreach(var row in items){
    var item=row;var details=new StackPanel();
    if(catalog){
     var locate=MenuButton(item.Name,false);
     locate.ToolTip=item.PathName+"\n"+item.Target;
     locate.HorizontalContentAlignment=HorizontalAlignment.Left;
     locate.Margin=new Thickness(0,6,6,0);
     locate.Click+=delegate{focus=item;box.DialogResult=true;};
     list.Children.Add(locate);
     list.Children.Add(MenuText((item.Common?"Общий":"Личный")+"   ·   "+item.MenuSource+(item.Status=="Общий"||item.Status=="Личный"?"":"   ·   "+item.Status),false));
     continue;
    }
    var label=MenuText(Path.GetFileName(item.Destination),false);label.FontWeight=FontWeights.SemiBold;label.Margin=new Thickness(0);
    details.Children.Add(label);
    var origin=MenuText((item.Common?"Для всех":"Личный")+"   ·   "+item.MenuSource+(Path.GetFileName(item.PathName)==Path.GetFileName(item.Destination)?"":"   ·   было "+Path.GetFileName(item.PathName)),false);
    origin.SetResourceReference(TextBlock.ForegroundProperty,"Muted");details.Children.Add(origin);
    var check=new CheckBox{Content=details,IsChecked=included.Contains(item),ToolTip=item.PathName+"\n→ "+item.Destination,Margin=new Thickness(4,13,12,0)};
    check.Click+=delegate{if(check.IsChecked==true)included.Add(item);else included.Remove(item);update();toggle.Content=items.All(included.Contains)?"Снять всю папку":"Отметить всю папку";};
    list.Children.Add(check);
   }
   toggle.Click+=delegate{
    bool add=!items.All(included.Contains);
    foreach(var e in items){if(add)included.Add(e);else included.Remove(e);}
    foreach(var c in list.Children.OfType<CheckBox>())c.IsChecked=add;
    toggle.Content=add?"Снять всю папку":"Отметить всю папку";update();
   };
  };
  folders.SelectionChanged+=delegate{show();};
  apply.Click+=delegate{box.DialogResult=true;};
  update();folders.SelectedIndex=Array.IndexOf(buckets,buckets.OrderByDescending(g=>g.Count()).First());
  if(box.ShowDialog()!=true)return;
  if(catalog){
   if(focus!=null){table.SelectedItem=focus;table.ScrollIntoView(focus);table.Focus();}
   return;
  }
  try{Execute(StartMenu.BatchFor(choices.Where(included.Contains).ToList()),false,true);}
  catch(Exception ex){Alert(ex.Message);}
 }
}
