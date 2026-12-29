
using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Windows.Threading;

// Watch only personal top-level folders. No polling of the filesystem.
sealed class Watcher:IDisposable {
 readonly List<FileSystemWatcher> watchers=new List<FileSystemWatcher>();
 readonly Dictionary<string,DateTime> pending=new Dictionary<string,DateTime>(Data.CI);
 readonly DispatcherTimer timer=new DispatcherTimer();
 readonly Settings settings;
 readonly Func<bool> ready;
 readonly Action<int,int> report;
 readonly Dispatcher ui=Dispatcher.CurrentDispatcher;
 bool stopped;
 public Watcher(Settings s,Func<bool> canRun,Action<int,int> changed){
  ready=canRun;report=changed;settings=s;
  timer.Interval=TimeSpan.FromSeconds(2);timer.Tick+=Tick;
  try{
   if(s.AutoDesk)Watch(Data.Desktop);
   if(s.AutoStart)Watch(Data.Start);
  }catch{Dispose();throw;}
 }
 void Watch(string path){
  var w=new FileSystemWatcher(path);watchers.Add(w);
  w.NotifyFilter=NotifyFilters.FileName;
  w.Created+=Queue;w.Renamed+=(sender,e)=>{if(!Data.Link(e.OldFullPath))Queue(sender,e);};
  w.Error+=delegate{ui.BeginInvoke(new Action(delegate{if(!stopped)report(0,1);}));};
  w.EnableRaisingEvents=true;
 }
 void Queue(object sender,FileSystemEventArgs e){
  if(!Data.Link(e.FullPath))return;
  ui.BeginInvoke(new Action(delegate{
   if(!stopped){pending[e.FullPath]=DateTime.UtcNow;timer.Start();}
  }));
 }
 public void Ignore(Batch b){foreach(var c in b.Items){pending.Remove(c.From);if(c.To!=null)pending.Remove(c.To);}}
 public void Pause(bool pause){foreach(var w in watchers)w.EnableRaisingEvents=!pause;}
 public static List<Entry> Plan(IEnumerable<string> files,Settings settings){
  var menu=new List<Entry>();var rows=new List<Entry>();var planned=new HashSet<string>(Data.CI);
  using(var scan=new Scanner(settings,CancellationToken.None)){
   foreach(string file in files){
    var dir=Path.GetDirectoryName(file);
    bool desk=Data.CI.Equals(dir,Data.Desktop);
    if(!(desk&&settings.AutoDesk||Data.CI.Equals(dir,Data.Start)&&settings.AutoStart))continue;
    if(!Data.Link(file)||!File.Exists(file)||(File.GetAttributes(file)&(FileAttributes.Hidden|FileAttributes.System|FileAttributes.ReparsePoint))!=0)continue;
    var e=scan.Load(file);
    if(e.Excluded||e.Broken||e.Common||String.IsNullOrWhiteSpace(e.Target))continue;
    if(!desk){menu.Add(e);continue;}
    e.Destination=Data.Unique(Data.FolderTarget(e,true,0),planned);rows.Add(e);
   }
  }
  if(menu.Count>0){
   var context=menu;
   if(settings.Menu.MergeSingles&&settings.Menu.Scheme==0){
    using(var scanner=new Scanner(settings,CancellationToken.None)){
     context=scanner.Scan(1,"","",true);
     if(scanner.Limited)return rows;
    }
    var pendingNames=new HashSet<string>(menu.Select(e=>e.PathName),Data.CI);
    menu=context.Where(e=>pendingNames.Contains(e.PathName)).ToList();
   }
   StartMenu.Inventory(context,settings,CancellationToken.None);
   StartMenu.Classify(context,settings.Menu,false);
   var safe=menu.Where(e=>e.Allowed&&!e.Review).ToList();
   StartMenu.Plan(safe);
   rows.AddRange(safe.Where(e=>e.Destination!=null));
  }
  return rows;
 }
 void Tick(object sender,EventArgs evt){
  if(!ready())return;
  var paths=pending.Where(x=>(DateTime.UtcNow-x.Value).TotalSeconds>=5).Select(x=>x.Key).Take(40).ToArray();
  foreach(var p in paths)pending.Remove(p);
  if(pending.Count==0)timer.Stop();
  if(paths.Length==0)return;
  try{
   var rows=Plan(paths,settings);if(rows.Count==0)return;
   var b=Actions.Plan(rows,"move","Автопорядок");
   for(int i=0;i<rows.Count;i++)if(rows[i].MenuHash!=null){b.Items[i].StartMove=true;b.Items[i].Hash=rows[i].MenuHash;}
   var errors=Actions.Run(b,false);
   report(b.Items.Count(x=>x.Done),errors.Count);
  }catch{report(0,1);}
 }
 public void Dispose(){
  stopped=true;timer.Stop();foreach(var w in watchers)w.Dispose();watchers.Clear();
 }
}