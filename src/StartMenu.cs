using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Security.Principal;
using System.Threading;

public class MenuPrefs {
 public int Scheme,Scope,Names,Helpers;
 public bool Reverse,MergeSingles;
 public List<Assignment> Choices=new List<Assignment>();
 public List<string> Keep=new List<string>();
}

public partial class Entry {
 public string MenuSource,MenuFolder,MenuBlock,MenuHash,Publisher,Product,MenuSmart,MenuHint,MenuFamily;
 public bool MenuReview;
 public bool Helper,LockedFolder,ExtraCopy;
 public string CurrentFolder{get{return MenuSource??DateText;}}
}

static class StartMenu {
 public static readonly string[] Schemes={"По задачам","Крупные разделы","Подробно","По издателю","По пакетам","По правилам","А — Я","По годам","По месяцам","По типу цели"};
 public static readonly string[] Hints={
  "Объединяет программы, игры и инструменты для одной задачи.",
  "Собирает смежные темы в несколько крупных разделов.",
  "Отделяет студии от плагинов, диски от мониторинга, редакторы от средств связи.",
  "Читает сведения об издателе локальной программы. Если их нет, использует тему.",
  "Собирает компоненты одного продукта. Учитывает папку установщика и сведения о продукте.",
  "Использует ваши категории из раздела «Настройки» в заданном порядке.",
  "Группирует по первой букве, цифры и символы собирает отдельно.",
  "Создаёт разделы по годам. Вид даты выбирается в настройках.",
  "Группирует по году и месяцу даты ярлыка.",
  "Отделяет приложения, команды, сайты, игровые ссылки, файлы и папки."};
 static readonly string[] systemFolders={"Startup","Автозагрузка","Administrative Tools","Windows Administrative Tools","Windows Tools","System Tools","Accessories","Accessibility","Windows PowerShell","Windows System","Windows Accessories","Служебные — Windows","Специальные возможности","Средства Windows","Администрирование","Стандартные — Windows"};
 public static bool Elevated(){
  using(var id=WindowsIdentity.GetCurrent())return new WindowsPrincipal(id).IsInRole(WindowsBuiltInRole.Administrator);
 }
 public static bool Valid(string name){
  return !String.IsNullOrWhiteSpace(name)&&name.Trim()==name&&name.Length<=55&&Data.Clean(name)
   &&!systemFolders.Contains(name,Data.CI)&&!name.StartsWith(".")&&!Regex.IsMatch(name,@"^(conin\$|conout\$|com[¹²³]|lpt[¹²³])(\.|$)",RegexOptions.IgnoreCase);
 }
 static string Clean(string value,string fallback){
  string v=Regex.Replace(value??"",@"[\x00-\x1f<>:""/\\|?*]+"," ").Trim();
  if(v.Length>45)v=v.Substring(0,Char.IsHighSurrogate(v[44])?44:45).Trim();
  return Valid(v)?v:fallback;
 }
 static string Root(Entry e){return e.Common?Data.AllStart:Data.Start;}
 static string Relative(string path,string root){
  string parent=Path.GetDirectoryName(path);
  return Data.CI.Equals(parent,root)?"":parent.Substring(root.TrimEnd('\\').Length+1);
 }
 static bool IsStartup(string path,string folder){
  return !String.IsNullOrWhiteSpace(folder)&&(Data.CI.Equals(path,folder)||Data.Under(path,folder));
 }
 // Recheck the whole path before any move, including undo. Never follow a redirected subfolder.
 internal static bool Safe(string path,string root,bool source){
  try{
   if(String.IsNullOrWhiteSpace(root)||!Path.IsPathRooted(path)||!Data.Link(path)||!Data.CI.Equals(Path.GetFullPath(path),path)||!Data.Under(path,root))return false;
   if(IsStartup(path,Environment.GetFolderPath(Environment.SpecialFolder.Startup))||IsStartup(path,Environment.GetFolderPath(Environment.SpecialFolder.CommonStartup)))return false;
   var parts=Relative(path,root).Split(new[]{'\\'},StringSplitOptions.RemoveEmptyEntries);
   string current=root;
   if(!Directory.Exists(root)||(File.GetAttributes(root)&FileAttributes.ReparsePoint)!=0)return false;
   foreach(string part in parts){
    if(systemFolders.Contains(part,Data.CI)||!Data.Clean(part)||part!=part.Trim())return false;
    current=Path.Combine(current,part);
    if(File.Exists(current))return false;
    if(Directory.Exists(current)&&(File.GetAttributes(current)&(FileAttributes.System|FileAttributes.Hidden|FileAttributes.ReparsePoint))!=0)return false;
   }
   return !source||File.Exists(path)&&(File.GetAttributes(path)&(FileAttributes.Hidden|FileAttributes.System|FileAttributes.ReparsePoint|FileAttributes.ReadOnly))==0;
  }catch(Exception){return false;}
 }
 public static void ValidateMove(Change c,bool undo){
  var root=Data.Under(c.From,Data.Start)?Data.Start:Data.AllStart;
  if(!Safe(c.From,root,!undo)||!Safe(c.To,root,undo)||String.IsNullOrEmpty(c.Hash))throw new InvalidOperationException("Перенос недоступен или папка изменилась.");
 }
 static bool Auxiliary(Entry e){
  return Regex.IsMatch(e.Name+" "+Path.GetFileName(e.PathName),@"(?i)(\buninst|удал(ить|ение)|деинстал|read\s?me|\bhelp\b|справк|документац|руководств|changelog|release notes|обновить|repair\b|сайт разработчика|website\b)")||
   Regex.IsMatch(e.Target??"", @"(?i)\\(unins[^\\]*|remove|uninstall|updater|maintenance)\.exe$|\.chm$")||
   Regex.IsMatch(e.Args??"", @"(?i)(^|\s)(/uninstall|--uninstall|/x\{)");
 }
 static string Area(string name){
  switch(name){
   case "Офис":case "1С":case "Работа":case "Команды":case "Документы":case "Папки":case "Разработка":return "Работа и офис";
   case "Игры":case "Minecraft":case "Лаунчеры":return "Игры и клиенты";
   case "Видео и запись":case "Графика":case "Музыка":case "Мультимедиа":case "Творчество":case "Изображения":return "Медиа и творчество";
   case "Браузеры":case "Общение":case "Сайты":case "Сеть":case "Сетевые":return "Интернет и связь";
   case "Доступность":case "Командная строка":case "Архиваторы":case "Диагностика ПК":case "Система":case "Инструменты":case "Утилиты":return "Система и уход за ПК";
   default:return name;
  }
 }
 static string Kind(Entry e){
  if(e.MenuSmart=="Игры"||e.MenuSmart=="Minecraft")return "Игры";
  if(e.MenuSmart=="Команды")return "Команды";
  if(e.PathName.EndsWith(".url",StringComparison.OrdinalIgnoreCase))return "Сайты";
  if((e.Target??"").EndsWith(".exe",StringComparison.OrdinalIgnoreCase))return "Приложения";
  return e.Ordinary=="Папки"?"Папки":"Файлы";
 }
 static string Number(string group){
  switch(Area(group)){
   case "Работа и офис":return "01";
   case "Интернет и связь":return "02";
   case "Медиа и творчество":return "03";
   case "Игры и клиенты":return "04";
   case "Система и уход за ПК":return "05";
   case "Справка и обслуживание":return "90";
   case "Разобрать":return "99";
   default:return "06";
  }
 }
 static string Original(Entry e){
  if(e.MenuSource=="В корне"||e.MenuSource.StartsWith("Полка · ",StringComparison.OrdinalIgnoreCase))return e.MenuSource=="В корне"?null:e.MenuSource.Substring("Полка · ".Length);
  return e.MenuSource.Split('\\')[0];
 }
 static string Suggest(Entry e,MenuPrefs p){
  string group=e.MenuSmart;
  var text=e.Name+" "+e.Target+" "+e.Metadata;
  if(e.Ordinary=="Разработка"&&group=="Работа"&&e.MenuFamily!="Подключения")group="Разработка";
  if(group=="Работа"&&Data.Has(text,new[]{"excel","winword","outlook","powerpnt","onenote","libreoffice","onlyoffice","microsoft office"}))group="Офис";
  if(group=="Творчество"&&Data.Has(text,new[]{"photoshop","gimp","illustrator","figma","inkscape","affinity","krita"}))group="Графика";
  if(Data.Has(text,new[]{"davinci resolve","obs64.exe","premiere pro","kdenlive","handbrake"}))group="Видео и запись";
  if(group=="Инструменты"&&Data.Has(text,new[]{"7-zip","winrar","peazip","bandizip"}))group="Архиваторы";
  if(e.MenuBlock=="Защищено"){
   if(Data.Has(text,new[]{"powershell","cmd.exe","terminal","консоль"}))group="Командная строка";
   else if(Data.Has(text,new[]{"magnify","narrator","osk.exe","экранная клавиатура","лупа","диктор"}))group="Доступность";
   else if(Data.Has(text,new[]{"remote desktop","mstsc","подключение к удал","network","сеть"}))group="Сеть";
   else if(Data.Has(text,new[]{"eventvwr","perfmon","resmon","mdsched","msinfo32","cleanmgr","dfrgui","taskmgr","монитор","просмотр событий"}))group="Диагностика ПК";
   else if(Data.Has(text,new[]{"notepad","wordpad","paint","snippingtool","charmap","блокнот","ножницы"}))group="Редакторы";
   else if(e.MenuReview||group=="Разобрать")group="Система";
  }
  switch(p.Scheme){
   case 1:return Area(group);
   case 2:return String.IsNullOrEmpty(e.MenuFamily)?group:group+" · "+e.MenuFamily;
   case 3:return Clean(e.Publisher,group);
   case 4:return Clean(e.Product,Clean(Original(e),group));
   case 5:return e.Ordinary;
   case 6:return Data.Group(e,1);
   case 7:return Data.Group(e,3);
   case 8:return Data.Group(e,2);
   case 9:return Kind(e);
   default:return group;
  }
 }
 internal static string Id(Entry e){
  return (e.Common?"shared|":"user|")+(e.Match??e.PathName);
 }
 public static void Inventory(List<Entry> entries,Settings settings,CancellationToken token){
  Smart.Classify(entries,settings,true);
  var seen=new HashSet<string>(StringComparer.Ordinal);
  foreach(var e in entries.OrderByDescending(x=>x.Common).ThenBy(x=>x.PathName,Data.CI)){
   token.ThrowIfCancellationRequested();
   var root=Root(e);
   e.MenuSmart=e.Category;e.MenuHint=e.Reason;e.MenuFamily=e.Family;e.MenuReview=e.Review;
   string dir=Relative(e.PathName,root);
   e.MenuSource=dir==""?"В корне":dir;
   e.Helper=Auxiliary(e);
   e.ExtraCopy=e.Duplicate&&!seen.Add(e.Key);
   if(e.Excluded)e.MenuBlock="Исключение";
   else if(!Safe(e.PathName,root,true))e.MenuBlock="Защищено";
   else if(e.Broken||String.IsNullOrWhiteSpace(e.Target))e.MenuBlock="Нет цели";
   else{
    try{e.MenuHash=Actions.Digest(e.PathName);}
    catch(IOException){e.MenuBlock="Нет доступа";}
    catch(UnauthorizedAccessException){e.MenuBlock="Нет доступа";}
   }
  }
 }
 public static void Classify(List<Entry> entries,MenuPrefs p,bool shared){
  if(p.Scheme<0||p.Scheme>=Schemes.Length)p.Scheme=0;
  var choices=p.Choices.Where(x=>x!=null&&!String.IsNullOrEmpty(x.Path)).GroupBy(x=>x.Path).ToDictionary(g=>g.Key,g=>g.Last().Group);
  var keep=new HashSet<string>(p.Keep,Data.CI);
  var topics=entries.ToDictionary(e=>e,e=>{
   string manual;
   return choices.TryGetValue(Id(e),out manual)&&Valid(manual)?manual:Suggest(e,p);
  });
  if(p.MergeSingles&&p.Scheme==0){
   var counts=entries.Where(e=>!e.Helper&&!e.Broken&&!e.Excluded&&!e.Common)
    .GroupBy(e=>topics[e],Data.CI).ToDictionary(g=>g.Key,g=>g.Count(),Data.CI);
   foreach(var e in entries){
    int count;
    if(!choices.ContainsKey(Id(e))&&counts.TryGetValue(topics[e],out count)&&count==1)topics[e]=Area(topics[e]);
   }
  }
  // A unique primary topic in the same installation folder can also identify its help links.
  var peers=entries.Where(e=>!e.Helper&&e.MenuSource!="В корне"&&!e.Broken&&!e.Excluded)
   .GroupBy(e=>Path.GetDirectoryName(e.PathName),Data.CI)
   .ToDictionary(g=>g.Key,g=>g.Select(e=>topics[e]).Distinct(Data.CI).ToArray(),Data.CI);
  foreach(var e in entries){
   string custom;choices.TryGetValue(Id(e),out custom);
   string group=topics[e];
   string parent=Path.GetDirectoryName(e.PathName);
   string[] family;
   if(e.Helper&&p.Helpers==1&&peers.TryGetValue(parent,out family)&&family.Length==1)group=family[0];
   if(e.Helper&&p.Helpers==0)group="Справка и обслуживание";
   if(Valid(custom))group=custom;
   group=Clean(group,"Разобрать");
   e.Category=group;
   e.MenuFolder=(p.Names==1?"":p.Names==2?Number(group)+" · ":"Полка · ")+group;
   e.LockedFolder=keep.Contains(parent)||keep.Any(k=>Data.Under(parent,k));
   string reason=e.MenuBlock??(e.Common&&!shared?"Общий":e.LockedFolder?"Закреплено":
    p.Scope==1&&e.MenuSource!="В корне"?"В папке":
    p.Scope==2&&e.MenuSource!="В корне"&&!e.MenuSource.StartsWith("Полка · ",StringComparison.OrdinalIgnoreCase)?"В папке":
    e.Helper&&p.Helpers==2?"Служебный":null);
   if(reason==null&&(e.MenuSource==e.MenuFolder||Data.CI.Equals(e.MenuSource,e.MenuFolder)))reason="На месте";
   e.Allowed=reason==null;
   e.Status=reason??(e.ExtraCopy?"Повтор":e.Helper?"Служебный":e.Common?"Для всех":"Личный");
   e.Reason=(Valid(custom)?"Ваше назначение":e.Helper&&p.Helpers==0?"Вспомогательный ярлык":Hints[p.Scheme])+"\n"+e.MenuHint;
   e.Family=Valid(custom)?"Вручную":e.Helper?"Служебный":null;
   e.Confidence=null;
   e.Review=!Valid(custom)&&(group=="Разобрать"||e.ExtraCopy||e.Helper||(p.Scheme<=2&&e.MenuReview&&group==e.MenuSmart));
  }
 }
 public static void Plan(IEnumerable<Entry> selected){
  var used=new HashSet<string>(Data.CI);
  var nextNumber=new Dictionary<string,int>(Data.CI);
  var folders=new Dictionary<string,bool>(Data.CI);
  foreach(var e in selected.OrderBy(t=>t.PathName,Data.CI)){
   var root=Root(e);var other=e.Common?Data.Start:Data.AllStart;
   string name=Path.GetFileName(e.PathName);
   e.Destination=null;
   if(!e.Allowed||!Valid(e.MenuFolder)||String.IsNullOrEmpty(e.MenuHash))continue;
   var folder=Path.Combine(root,e.MenuFolder);
   int first;string key=Path.Combine(e.MenuFolder,name);
   if(!nextNumber.TryGetValue(key,out first))first=1;
   for(int n=first;n<=5001;n++){
    string next=n==1?name:Path.GetFileNameWithoutExtension(name)+" ("+n+")"+Path.GetExtension(name);
    string dest=Path.Combine(folder,next);
    bool safe;
    if(!folders.TryGetValue(folder,out safe))folders[folder]=safe=Safe(dest,root,false);
    if(dest.Length>=260||!safe)break;
    string rel=Path.Combine(e.MenuFolder,next);
    if(used.Contains(rel)||File.Exists(dest)||Directory.Exists(dest)||File.Exists(Path.Combine(other,rel)))continue;
    used.Add(rel);nextNumber[key]=n+1;e.Destination=dest;break;
   }
   e.Plan=e.Destination==null?"Проверьте путь":e.MenuFolder;
  }
 }
 public static Batch BatchFor(List<Entry> entries){
  if(entries.Count==0||entries.Any(e=>!e.Allowed||String.IsNullOrEmpty(e.Destination)||String.IsNullOrEmpty(e.MenuHash)))throw new InvalidOperationException("Проверьте выбранные ярлыки и пути.");
  var batch=Actions.Plan(entries,"move","Пуск · сортировка по папкам");
  for(int i=0;i<batch.Items.Count;i++){
   var c=batch.Items[i];c.Hash=entries[i].MenuHash;c.StartMove=true;
   ValidateMove(c,false);
   var other=entries[i].Common?Data.Start:Data.AllStart;
   string alternate=Path.Combine(other,entries[i].MenuFolder,Path.GetFileName(c.To));
   if(File.Exists(c.To)||Directory.Exists(c.To)||File.Exists(alternate)||c.Hash!=Actions.Digest(c.From))throw new IOException("Список изменился. Нажмите «Обновить».");
  }
  return batch;
 }
}
