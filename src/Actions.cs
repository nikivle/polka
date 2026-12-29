
using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Xml.Linq;
using System.Web.Script.Serialization;

static class Actions {
 internal static bool Personal(Entry e){
  return !e.Excluded&&!e.Common&&e.Shortcut&&Data.Link(e.PathName)&&Data.CI.Equals(Path.GetDirectoryName(e.PathName),Data.Desktop);
 }
 internal static Dictionary<Entry,string> Diagnose(IEnumerable<Entry> items){
  var issues=new Dictionary<Entry,string>();
  var known=new HashSet<string>(StringComparer.Ordinal);
  foreach(var e in items.Where(t=>!t.Excluded).OrderBy(t=>Personal(t)).ThenBy(t=>t.PathName,Data.CI)){
   if(e.Shortcut){
    if(e.Broken)issues[e]="Недоступная цель";
    else if(!String.IsNullOrEmpty(e.Target)&&!known.Add(e.Key))issues[e]="Повтор";
   }else if(!e.PathName.StartsWith("::Shell:")&&Directory.Exists(e.PathName)){
    try{
     if((File.GetAttributes(e.PathName)&FileAttributes.ReparsePoint)==0&&!Directory.EnumerateFileSystemEntries(e.PathName).Any())issues[e]="Пустая папка";
    }catch(IOException){}catch(UnauthorizedAccessException){}
   }
  }
  return issues;
 }
 internal static Batch Archive(IEnumerable<Entry> selected){
  var dir=Path.Combine(Data.Home,"Archive",Guid.NewGuid().ToString("N"));
  var items=selected.Where(Personal).Select(e=>new Entry{PathName=e.PathName,Destination=Path.Combine(dir,Path.GetFileName(e.PathName))}).ToList();
  var b=Plan(items,"move","Архив ярлыков");
  foreach(var change in b.Items)change.Hash=Digest(change.From);
  return b;
 }
 public static string LogDir {get{return Path.Combine(Data.Home,"History");}}
 public static IEnumerable<Batch> History(bool snapshots=true){
  if(!Directory.Exists(LogDir))yield break;
  foreach(string file in Directory.GetFiles(LogDir,"*.xml").OrderByDescending(p=>p)){
   Batch batch;
   try{batch=Data.Read<Batch>(file);batch.FileName=file;
    if(File.Exists(file+".changes")){
     foreach(var line in File.ReadLines(file+".changes")){
      var parts=line.Split('|');int n;
      if(parts.Length==2&&Int32.TryParse(parts[0],out n)&&n>=0&&n<batch.Items.Count){
       var c=batch.Items[n];c.Done=parts[1]!="-";if(c.Done)c.Hash=parts[1];
      }
     }
    }}catch{continue;}
   if((snapshots||batch.Title!="Снимок значков")&&(batch.Kind=="edit"?batch.EditsApplied:batch.Items.Any(x=>x.Done)))yield return batch;
  }
 }
 internal static string Digest(string path){using(var sha=SHA256.Create())using(var f=File.OpenRead(path))return Convert.ToBase64String(sha.ComputeHash(f));}
 static void Save(Batch b){Data.Save(b,b.FileName);}
 static void Folder(string path,Batch b){
  if(!Directory.Exists(path)){
   Folder(Path.GetDirectoryName(path),b);Directory.CreateDirectory(path);b.Folders.Add(path);
  }
  if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw new Exception("Папка назначения является ссылкой.");
 }
 static void MakeLink(string path,string target){
  object shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
  try{
   object link=Links.Open(shell,path);
   try{Links.Set(link,"TargetPath",target);Links.Set(link,"WorkingDirectory",Path.GetDirectoryName(target));link.GetType().InvokeMember("Save",System.Reflection.BindingFlags.InvokeMethod,null,link,null);}
   finally{Marshal.FinalReleaseComObject(link);}
  }finally{Marshal.FinalReleaseComObject(shell);}
 }
 public static Batch Plan(List<Entry> rows,string kind,string title){
  var b=new Batch{Kind=kind,Title=title,FileName=Path.Combine(LogDir,DateTime.Now.ToString("yyyyMMdd-HHmmss-fffffff")+".xml")};
  foreach(var e in rows){
   var c=new Change{From=e.PathName,To=e.Destination};
   if(kind=="position"){
    c.Before=e.Point;c.After=e.NewPoint;
    if(c.Before.Equals(c.After))continue;
   }else if(Data.CI.Equals(c.From,c.To))continue;
   b.Items.Add(c);
  }return b;
 }
 public static int Snapshot(IEnumerable<Entry> entries){
  // A null selection is used only for the complete pre-update snapshot.
  var b=new Batch{Kind="position",Title="Снимок значков",FileName=Path.Combine(LogDir,DateTime.Now.ToString("yyyyMMdd-HHmmss-fffffff")+".xml")};
  using(var view=new DesktopView()){
   foreach(var e in entries??view.Points.Keys.Select(key=>new Entry{PathName=key})){
    XY p;if(!e.Excluded&&view.Points.TryGetValue(e.PathName,out p))
     b.Items.Add(new Change{From=e.PathName,Before=p,After=p,Done=true});
   }
  }
  if(b.Items.Count>0)Save(b);return b.Items.Count;
 }
 static void Place(Batch batch,bool undo){
  var changes=batch.Items.Where(c=>!undo||c.Done).ToList();
  var targets=changes.ToDictionary(c=>c.From,c=>undo?c.Before:c.After,Data.CI);
  using(var desk=new DesktopView()){
   if(desk.Auto)throw new Exception("На рабочем столе откройте меню «Вид» и снимите «Упорядочить значки автоматически».");
   if(changes.Any(c=>!desk.Points.ContainsKey(c.From)||(!undo&&!desk.Points[c.From].Equals(c.Before))))
    throw new Exception("Значки изменились. Обновите список или верните отсутствующие ярлыки.");
   if(targets.Values.Distinct().Count()!=targets.Count||desk.Points.Any(p=>!targets.ContainsKey(p.Key)&&targets.ContainsValue(p.Value)))throw new Exception("Позиция уже занята другим файлом. Обновите список.");
   if(!undo){foreach(var c in changes)c.Done=true;Save(batch);}
   desk.Place(targets);
  }
  System.Threading.Thread.Sleep(260);
  using(var desk=new DesktopView()){
   if(targets.Any(t=>!desk.Points.ContainsKey(t.Key)||!t.Value.Equals(desk.Points[t.Key])))
    throw new Exception("Проводник не подтвердил все позиции. Проверьте выравнивание по сетке. Исходные позиции сохранены в истории.");
  }
  if(undo&&batch.Title!="Снимок значков"){foreach(var c in changes)c.Done=false;Save(batch);}
 }
 public static List<string> Run(Batch b,bool undo){
  var errors=new List<string>();
  if(b.Kind=="position"&&b.Items.Count==0&&b.Edits.Count>0){b.Kind="edit";b.Title="Изменение групп";}
  if(b.Kind=="edit"){b.EditsApplied=!undo;Save(b);return errors;}
  if(b.Kind=="position"){Place(b,undo);return errors;}
  if(!undo)Save(b);
  string journal=b.FileName+".changes";
  using(var log=new StreamWriter(journal,true,Encoding.UTF8)){
  log.AutoFlush=true;
  for(int i=0;i<b.Items.Count;i++){
   int index=undo?b.Items.Count-1-i:i;
   var c=b.Items[index];
   if(undo&&!c.Done)continue;
   try{
    if(c.StartMove)StartMenu.ValidateMove(c,undo);
    if(!Data.Link(c.To))throw new Exception("Неизвестный тип ярлыка.");
    if(undo){
     if(!File.Exists(c.To)||Digest(c.To)!=c.Hash)throw new Exception("Ярлык изменён или отсутствует.");
     if(b.Kind=="move"){
      if(!Data.Link(c.From))throw new Exception("Неизвестный исходный формат.");
      Directory.CreateDirectory(Path.GetDirectoryName(c.From));File.Move(c.To,c.From);
     }else if(b.Kind=="create") File.Delete(c.To);
     c.Done=false;
    }else{
     if(!File.Exists(c.From))throw new Exception("Файл больше не существует.");
     Folder(Path.GetDirectoryName(c.To),b);
     if(b.Kind=="move"){
      if(!Data.Link(c.From))throw new Exception("Можно перемещать только ярлыки.");
      string hash=Digest(c.From);
      if(!String.IsNullOrEmpty(c.Hash)&&c.Hash!=hash)throw new Exception("Ярлык изменён после проверки.");
      c.Hash=hash;File.Move(c.From,c.To);
     }else if(Data.Link(c.From)){
      c.Hash=Digest(c.From);File.Copy(c.From,c.To,false);
     }else{
      string tmp=Path.Combine(Path.GetDirectoryName(c.To),Guid.NewGuid()+".lnk");
      try{MakeLink(tmp,c.From);c.Hash=Digest(tmp);File.Move(tmp,c.To);}
      finally{if(File.Exists(tmp))File.Delete(tmp);}
     }
     c.Done=true;
    }
   }catch(Exception ex){errors.Add(Path.GetFileName(c.From)+" — "+ex.Message);continue;}
   log.WriteLine(index+"|"+(c.Done?c.Hash:"-"));
  }
  }
  Save(b); File.Delete(journal);
  foreach(var path in b.Folders.AsEnumerable().Reverse()){
   try{if(Directory.Exists(path)&&(File.GetAttributes(path)&FileAttributes.ReparsePoint)==0&&!Directory.EnumerateFileSystemEntries(path).Any())Directory.Delete(path,false);}catch{}
  }
  return errors;
 }
 static string Portable(string p){
  foreach(var name in new[]{"APPDATA","ALLUSERSPROFILE"}){
   string prefix=Environment.GetEnvironmentVariable(name);
   if(Data.Under(p,prefix))return "%"+name+"%"+p.Substring(prefix.Length);
  }return p;
 }
 public static string Export(List<Entry> rows,int mode){
  var paths=rows.Select(e=>Portable(e.PathName)).ToArray();
  if(mode==1)return new JavaScriptSerializer().Serialize(new{pinnedList=paths.Select(p=>new{desktopAppLink=p}).ToArray()});
  XNamespace layout="http://schemas.microsoft.com/Start/2014/LayoutModification",full="http://schemas.microsoft.com/Start/2014/FullDefaultLayout",tb="http://schemas.microsoft.com/Start/2014/TaskbarLayout",st="http://schemas.microsoft.com/Start/2014/StartLayout";
  var root=new XElement(layout+"LayoutModificationTemplate",new XAttribute("Version","1"),new XAttribute(XNamespace.Xmlns+"defaultlayout",full));
  if(mode==0){
   root.Add(new XAttribute(XNamespace.Xmlns+"taskbar",tb));
   root.Add(new XElement(layout+"CustomTaskbarLayoutCollection",new XElement(full+"TaskbarLayout",new XElement(tb+"TaskbarPinList",paths.Select(p=>new XElement(tb+"DesktopApp",new XAttribute("DesktopApplicationLinkPath",p)))))));
  }else{
   root.Add(new XAttribute(XNamespace.Xmlns+"start",st));
   root.Add(new XElement(layout+"LayoutOptions",new XAttribute("StartTileGroupCellWidth",6)));
   var start=new XElement(full+"StartLayout",new XAttribute("GroupCellWidth",6));
   for(int i=0;i<paths.Length;i+=18){
    var group=new XElement(st+"Group",new XAttribute("Name","Полка "+(i/18+1)));
    for(int j=0;j<18&&i+j<paths.Length;j++)group.Add(new XElement(st+"DesktopApplicationTile",new XAttribute("Size","2x2"),new XAttribute("Column",j%3*2),new XAttribute("Row",j/3*2),new XAttribute("DesktopApplicationLinkPath",paths[i+j])));
    start.Add(group);
   }
   root.Add(new XElement(layout+"DefaultLayoutOverride",new XAttribute("LayoutCustomizationRestrictionType","OnlySpecifiedGroups"),new XElement(layout+"StartLayoutCollection",start)));
  }
  return root.ToString();
 }
}
