using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Xml.Linq;
using System.Collections.Generic;
using System.Web.Script.Serialization;
class Extra{
 static string root;
 static string D(string name){return Directory.CreateDirectory(Path.Combine(root,name)).FullName;}
 static string F(string dir,string name,string text=""){string p=Path.Combine(dir,name);File.WriteAllText(p,text);return p;}
 static string U(string dir,string name,string suffix){return F(dir,name+".url","[InternetShortcut]\r\nURL=https://example.org/"+suffix+"\r\n");}
 static int ok,fail;
 static void C(bool b,string test){if(b)ok++;else fail++;Console.WriteLine((b?"OK ":"FAIL ")+test);}
 static List<Entry> E(params Entry[] es){return es.ToList();}
 static bool Cancelled(Action run,CancellationToken token){
  try{run();return false;}
  catch(OperationCanceledException e){return token.IsCancellationRequested&&e.CancellationToken==token;}
 }
 static void CheckCancellation(Settings s){
  var dir=D("cancel");
  F(dir,"one.txt");F(dir,"two.txt");
  using(var cts=new CancellationTokenSource())using(var scan=new Scanner(s,cts.Token)){
   cts.Cancel();
   C(Cancelled(()=>scan.Scan(2,"@pc","",false),cts.Token),"cancel PC scan before start");
  }
  // Pause the real file iterator at a known point, independent of disk speed.
  foreach(int count in new[]{1,2}){
   using(var cts=new CancellationTokenSource())using(var scan=new Scanner(s,cts.Token))
   using(var files=scan.Files(dir,true,true).GetEnumerator()){
    bool ready=files.MoveNext()&&(count==1||files.MoveNext());
    cts.Cancel();
    C(ready&&Cancelled(()=>files.MoveNext(),cts.Token),"cancel PC scan after file "+count);
   }
  }
  using(var scan=new Scanner(s,CancellationToken.None))
   C(scan.Scan(2,dir,"",false).Count==2,"fresh search after cancellation");
 }
 static void Intelligence(){
  var s=new Settings();
  Func<string,string,Entry> app=(file,args)=>new Entry{Name=file,PathName=file+".lnk",Target=@"C:\Test\engine.exe",Shortcut=true,Args=args,Category="Программы",Metadata=""};
  var source=app("one","-p a");var copy=app("two","-p a");var profile=app("three","-p b");
  var batch=new Batch();batch.Edits.Add(new EditRecord{Path=source.PathName,NewGroup="Студия",NewMatch=source.Match});
  Board.Commit(s,batch,false);
  Smart.Classify(E(source,copy,profile),s,true);
  C(source.Category=="Студия"&&copy.Category=="Студия"&&profile.Category!="Студия","learn exact launch identity only");
  C(!source.Match.Contains("engine")&&source.Match==copy.Match,"no raw launch arguments in match key");
  s.Assigned.Add(new Assignment{Path="four.lnk",Match=source.Match,Group="Игры"});
  Smart.Classify(E(source,copy),s,true);
  C(source.Category=="Студия"&&copy.Review&&copy.Suggestions.Contains("Игры")&&copy.Suggestions.Contains("Студия"),"conflicting choices require review");
  s.Assigned.RemoveAt(1);Board.Commit(s,batch,true);
  Smart.Classify(E(copy),s,true);
  C(copy.Category=="Разобрать"&&copy.Review,"undo forgets suggestion");
  var gold=U(Data.Desktop,"A1","Same");var other=U(Data.Desktop,"A2","Same");
  using(var sc=new Scanner(s,CancellationToken.None)){
   var original=sc.Load(gold);var duplicate=sc.Load(other);
   var common=sc.Load(U(Data.Shared,"A3","Bad"));common.Broken=true;
   var empty=new Entry{PathName=D("empty")};
   var issues=Actions.Diagnose(E(duplicate,original,common,empty));
   C(issues.Count==3&&issues.ContainsKey(duplicate)&&!issues.ContainsKey(original),"keep first duplicate and list empty folder");
   var archive=Actions.Archive(issues.Keys);
   C(archive.Items.Count==1&&!Actions.Run(archive,false).Any()&&!File.Exists(other)&&File.Exists(gold),"archive personal links only");
   C(!Actions.Run(archive,true).Any()&&File.Exists(other),"undo link archive");
   var stale=Actions.Archive(E(duplicate));File.AppendAllText(other,"changed");
   C(Actions.Run(stale,false).Count==1&&File.Exists(other),"protect changed link before moving");
   var search=D("phrases");F(search,"a.txt");F(search,"b.pdf");F(search,"c.zip");
   C(sc.Scan(2,search,".txt; .PDF",false).Count==2,"multiple search extensions");
  }
  var icon=new Entry{PathName="First",Category="Work",Located=true,Point=new XY{X=15,Y=10}};
  var workspace=Workspace.Capture("Office",s,E(icon,new Entry{PathName="Skipped",Excluded=true,Located=true}),"A");
  C(workspace.Layout.Count==1,"workspace ignores excluded icons");
  s.Workspaces.Add(workspace);
  var settingsFile=Path.Combine(root,"profiles.xml");Data.Save(s,settingsFile);
  var saved=Data.Read<Settings>(settingsFile).Workspaces.Single();
  var positions=new Dictionary<string,XY>{{"First",new XY{X=80,Y=10}},{"Second",new XY{X=160,Y=10}}};
  icon.Category="Other";
  var restoration=saved.Restore(positions,E(icon),s);
  C(restoration.Items.Count==1&&restoration.Items[0].After.X==15&&restoration.Edits.Count==1,"restore workspace layout and group");
  positions.Remove("First");
  C(saved.Restore(positions,E(icon),s).Items.Count==0,"missing workspace items skipped");
  var star=new Favourite{Path=source.PathName};
  C(!star.Stale,"no usage inferred from shortcut timestamp");
  star.Used=DateTime.Today.AddDays(-91);s.Favourites.Add(star);
  Smart.Classify(E(source),s,true);
  C(star.Stale&&source.Starred&&source.DisplayName.StartsWith("★"),"local favourites and usage filter");
  var initial=source.Match;source.Args="changed";
  C(initial!=source.Match,"updated shortcut invalidates identity");
  s.PinnedIcons.Add(icon.PathName);positions["First"]=new XY{X=120,Y=80};
  C(workspace.Restore(positions,E(icon),s).Items.Count==0,"pinned icon protected when restoring");
  var plugin=app("effect","");plugin.Metadata="Waves Audio";
  var game=app("Steam","steam://run/123");game.Target=@"C:\Steam\steam.exe";
  var disks=app("CrystalDiskInfo","");var tool=app("Utility","");tool.Target=@"C:\Programs\JetBrains\idea.exe";
  Smart.Classify(E(plugin,game,disks,tool),s,true);
  C(plugin.Category=="Музыка"&&plugin.Family=="Плагины"&&plugin.Review,"publisher and subgroup");
  C(disks.Family=="Диски"&&tool.Category=="Работа","disk and installation folder");
  C(game.Category=="Игры"&&game.Suggestions.Contains("Лаунчеры"),"game arguments override launcher");
  Smart.Classify(E(plugin),s,false);
  C(!plugin.Review&&plugin.Category=="Программы"&&plugin.Reason==null,"ordinary mode unaffected");
 }
 static void StartChecks(){
  using(var r=new StreamReader(typeof(Extra).Assembly.GetManifestResourceStream("LICENSE"))){
   string notice=r.ReadToEnd().Replace("\r\n","\n");
   using(var sha=System.Security.Cryptography.SHA256.Create())
    C(Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(notice)))=="shSjK1oGzT4tsFNtRaHcFoAo1X9LrizNJ8K8Lq+qlHs=","complete embedded MIT license");
   if(File.Exists("Polka.exe")){
    var binary=System.Reflection.Assembly.Load(File.ReadAllBytes("Polka.exe"));
    using(var embedded=new StreamReader(binary.GetManifestResourceStream("LICENSE")))
     C(embedded.ReadToEnd().Replace("\r\n","\n")==notice,"application ships the same license");
   }
  }
  string user=Data.Start,common=Data.AllStart;
  try{
   Data.Start=D("Programs");Data.AllStart=D("PublicPrograms");
   var cfg=new Settings{AutoStart=true};
   var p=cfg.Menu;
   string suite=D(@"Programs\Audio Suite"),plugins=D(@"Programs\Audio Suite\Plugins");
   var native=Path.Combine(Data.Start,"Text editor.lnk");
   var editor=Path.Combine(Environment.SystemDirectory,"notepad.exe");
   var linkBatch=Actions.Plan(E(new Entry{PathName=editor,Destination=native}),"create","Native shortcut");
   C(!Actions.Run(linkBatch,false).Any()&&File.Exists(native),"Start create native shortcut");
   var studio=U(suite,"FL Studio","studio");var help=U(suite,"Help","guide");
   var waves=U(plugins,"Waves Central","waves");
   var game=U(Data.Start,"Minecraft","play");
   var disk=U(Data.Start,"OCCT","test");
   var copy=U(Data.AllStart,"Stress","test");
   var other=U(D(@"Programs\Second"),"Minecraft","other");
   var startup=U(D(@"Programs\Startup"),"Steam","boot");
   var system=U(D(@"PublicPrograms\Administrative Tools"),"Diagnostics","tools");
   var del=U(Data.Start,"Uninstall","remove");
   var missing=F(Data.Start,"No target.url");
   var hidden=U(Data.Start,"Hidden","hidden");
   File.SetAttributes(hidden,FileAttributes.Hidden);
   List<Entry> list;
   using(var scan=new Scanner(cfg,CancellationToken.None))list=scan.Scan(1,"","",true);
   StartMenu.Inventory(list,cfg,CancellationToken.None);
   Func<string,Entry> row=path=>list.Single(e=>e.PathName==path);
   Action classify=()=>StartMenu.Classify(list,p,false);
   classify();
   var a=row(studio);var b=row(game);var c=row(other);
   var executable=row(native);
   C(!String.IsNullOrWhiteSpace(executable.Publisher)&&!String.IsNullOrWhiteSpace(executable.Product),"Start local executable metadata");
   p.Scheme=3;classify();
   StartMenu.Plan(E(executable));
   var nativeMove=StartMenu.BatchFor(E(executable));
   C(executable.Category==executable.Publisher&&!Actions.Run(nativeMove,false).Any()&&File.Exists(executable.Destination),"Start move native shortcut by publisher");
   C(!Actions.Run(Actions.History().First(),true).Any()&&File.Exists(native)&&Actions.Digest(native)==executable.MenuHash,"Start native undo retains original shortcut");
   p.Scheme=0;classify();
   p.MergeSingles=true;classify();
   C(row(disk).Category=="Система и уход за ПК"&&a.Category=="Музыка","Start combine small themes, preserve larger families");
   p.MergeSingles=false;classify();
   C(a.Category=="Музыка"&&row(waves).Category==a.Category,"Start audio family across nested folders");
   C(!row(startup).Allowed&&!row(system).Allowed&&!row(copy).Allowed&&!row(missing).Allowed&&!list.Any(e=>e.PathName==hidden&&e.Allowed),"Start protects system, startup, shared and missing targets");
   C(row(disk).ExtraCopy&&row(disk).Review,"Start duplicate across roots");
   C(row(help).Helper&&row(del).Review&&row(help).Category==row(del).Category,"Start service links separate");
   p.Helpers=1;classify();C(row(help).Category==a.Category,"Start associate help with parent product");
   p.Helpers=2;classify();C(!row(del).Allowed,"Start ignore support shortcuts");
   p.Helpers=0;StartMenu.Classify(list,p,true);
   C(row(copy).Allowed&&!row(system).Allowed&&!row(startup).Allowed,"Start shared opt-in does not unlock system folders");
   p.Keep.Add(suite);classify();C(!a.Allowed&&!row(waves).Allowed,"Start manual subtree protection");p.Keep.Clear();
   p.Scope=1;classify();C(!a.Allowed&&b.Allowed,"Start root scope");
   p.Scope=2;classify();C(!a.Allowed&&b.Allowed,"Start managed scope");p.Scope=0;
   a.Publisher="Audio Company";a.Product="Audio Suite";
   var expected=new[]{"Музыка","Медиа и творчество","Музыка · ","Audio Company","Audio Suite",a.Ordinary,"F",a.When.ToString("yyyy"),a.When.ToString("yyyy-MM"),"Сайты"};
   for(int i=0;i<expected.Length;i++){
    p.Scheme=i;classify();
    C(i==2?a.Category.StartsWith(expected[i]):a.Category==expected[i],"Start scheme "+i+" "+a.Category);
   }
   p.Scheme=0;p.Names=2;classify();C(a.MenuFolder=="03 · Музыка","Start section numbers");
   p.Names=1;classify();C(a.MenuFolder=="Музыка","Start plain folder names");
   p.Names=0;p.Choices.Add(new Assignment{Path=StartMenu.Id(a),Group="Studio"});classify();
   C(a.MenuFolder=="Полка · Studio"&&!a.Review&&b.Category==c.Category,"Start remember target override");
   C(!StartMenu.Valid("..")&&!StartMenu.Valid("NUL")&&!StartMenu.Valid("Startup")&&!StartMenu.Valid(@"item\name")&&!StartMenu.Valid("com1.txt"),"Start reject unsafe folder names");
   U(Directory.CreateDirectory(Path.Combine(Data.AllStart,b.MenuFolder)).FullName,"Minecraft","existing");
   var selected=E(a,b,c);
   StartMenu.Plan(selected);
   C(b.Destination!=c.Destination&&new[]{b,c}.All(e=>e.Destination.Contains(" (")),"Start avoids personal and shared collisions");
   var batch=StartMenu.BatchFor(selected);
   C(!Actions.Run(batch,false).Any()&&selected.All(e=>File.Exists(e.Destination)&&!File.Exists(e.PathName)),"Start apply multiple folders");
   using(var scan=new Scanner(cfg,CancellationToken.None)){
    var current=scan.Scan(1,"","",true);
    StartMenu.Inventory(current,cfg,CancellationToken.None);StartMenu.Classify(current,p,false);
    C(current.Single(e=>e.PathName==a.Destination).Status=="На месте","Start assignment stable after moving");
   }
   var original=File.ReadAllBytes(a.Destination);
   File.AppendAllText(a.Destination,"changed");
   C(Actions.Run(Actions.History().First(),true).Count==1&&File.Exists(a.Destination)&&File.Exists(game)&&File.Exists(other),"Start partial undo protects edits");
   File.WriteAllBytes(a.Destination,original);
   C(!Actions.Run(Actions.History().First(),true).Any()&&File.Exists(studio),"Start retry undo");
   File.AppendAllText(studio,"changed");
   bool stale=false;try{StartMenu.BatchFor(selected);}catch(IOException){stale=true;}
   C(stale&&File.Exists(studio),"Start stale plan rejected");
   p.Scheme=7;var watch=Watcher.Plan(new[]{game,startup,del,copy},cfg);
   C(watch.Count==1&&watch[0].Destination.Contains(b.When.ToString("yyyy")),"Start watcher follows scheme and excludes support, startup and shared");
  }finally{Data.Start=user;Data.AllStart=common;}
 }
 static void Checks(){
 root=Droot();Data.Desktop=D("desk");Data.Shared=D("shared");Data.Start=D("menu");Data.AllStart=D("common");Data.Home=D("storage");
 var s=new Settings();using(var sc=new Scanner(s,CancellationToken.None)){
 var top=U(Data.Desktop,"Верх","App");var nested=U(D("desk/sub"),"Копия","nested");var common=U(Data.Shared,"Общий","public");
 U(Data.Start,"Адрес","app");U(D("menu/sub"),"Дубль","nested");U(Data.AllStart,"Общий","public");
 C(sc.Scan(0,"","",true).Count==2,"desktop excludes nested");
 var menu=sc.Scan(2,"@start","",true);
 C(menu.Count==3&&!menu.Single(x=>x.Name=="Дубль").Missing,"recursive Start and nested desktop detection");
 C(menu.Single(x=>x.Name=="Адрес").Missing,"different case-sensitive URL path should be missing");
 U(Data.Desktop,"Низ","app");
 C(!sc.Scan(0,"","",true).Any(e=>e.Duplicate),"case-sensitive URL paths should be distinct");
 U(Data.Desktop,"Повтор","App");
 C(sc.Scan(0,"","",true).Count(e=>e.Target.EndsWith("/App")&&e.Duplicate)==2,"identical URL duplicates");
 s.IncludeCommon=false;C(!sc.Scan(0,"","",true).Any(e=>e.Common)&&sc.Scan(1,"","",true).Count==2,"exclude common");s.IncludeCommon=true;
 C(sc.Load(F(root,"Empty.url")).Broken,"empty URL rejected");
 C(sc.Load(F(root,"Bad.lnk","invalid")).Broken,"invalid LNK rejected");
 C(sc.Load(F(root,"Bad.url","[InternetShortcut]\r\nURL=not a URL")).Broken,"malformed URL rejected");
 var auto=new Settings{AutoDesk=true,AutoStart=true,Exclude="Верх"};
 C(Watcher.Plan(new[]{top,nested,common},auto).Count==0,"watch safeguards");
 var f=D("folder");var exe=F(f,"App.EXE");F(f,"Setup.exe");F(f,"Файл.txt");F(D("folder/sub"),"Game.exe");
 C(sc.Scan(2,f,"",true).Count==2,"hide installers");s.HideTools=false;
 C(sc.Scan(2,f,"",true).Count==3,"show installers");s.Subfolders=false;
 C(sc.Scan(2,f,"",false).Count==3,"search without subfolders");s.Subfolders=true;
 C(sc.Scan(2,f,"фАЙЛ",false).Count==1,"Cyrillic search");
 C(sc.Scan(2,f,"gaME",true).Count==1,"nested program search");
 C(sc.Scan(2,Path.Combine(root,"absent"),"",false).Count==0&&sc.Skip>0,"missing directory");
 var e1=sc.Load(exe);e1.Destination=Path.Combine(Data.Desktop,"App.lnk");var e2=sc.Load(top);e2.Destination=common;
 var b=Actions.Plan(E(e1,e2),"create","QA");
 C(Actions.Run(b,false).Count==1&&b.Items.Count(x=>x.Done)==1&&Scanner.Url(common).EndsWith("/public"),"partial success preserves occupied file");
 C(Data.CI.Equals(sc.Load(e1.Destination).Target,exe)&&!sc.Scan(2,f,"app",true).Single().Missing,"LNK target and presence");
 C(Actions.Run(Actions.History().First(),true).Count==0&&File.Exists(exe)&&!File.Exists(e1.Destination)&&!Actions.History().Any(),"undo partial operation");
 var e3=sc.Load(top);e3.Destination=Path.Combine(D("safe"),"moved.url");var bm=Actions.Plan(E(e3),"move","QA");
 C(Actions.Run(bm,false).Count==0,"move url");U(Data.Desktop,"Верх","new");
 C(Actions.Run(Actions.History().First(),true).Count==1&&Scanner.Url(top).EndsWith("/new")&&File.Exists(e3.Destination),"undo refuses occupied original");
 File.Move(top,Path.Combine(root,"temp.url"));
 C(Actions.Run(Actions.History().First(),true).Count==0&&Scanner.Url(top).EndsWith("/App"),"retry undo");
 C(Actions.Run(Actions.Plan(E(e1),"move","QA"),false).Count==1&&File.Exists(exe),"move refuses original exe");
 var planned=new HashSet<string>(Data.CI);C(Data.Unique(top,planned).EndsWith("(2).url")&&Data.Unique(top,planned).EndsWith("(3).url"),"reserved and existing names");
 File.SetLastWriteTime(top,new DateTime(2020,3,14));s.Date=1;var dt=sc.Load(top);dt.Broken=true;
 C(dt.When==dt.Modified&&dt.DateText=="14.03.2020","modified date");s.Date=0;C(sc.Load(top).When==sc.Load(top).Created,"created date");
 var modes=new[]{dt.Category,"В","2020-03","2020","URL","Недоступные"};
 for(int i=0;i<6;i++){s.Sort=i;var sample=E(dt,e1,e2,sc.Load(nested));s.Reverse=false;var list=Data.Order(sample,s);s.Reverse=true;
 C(Data.Group(dt,i)==modes[i]&&list.AsEnumerable().Reverse().SequenceEqual(Data.Order(sample,s)),"group & reverse "+i);}
 foreach(string bad in new[]{"nonsense","=word","CON=a","../unsafe=x","valid=, "}){bool thrown=false;try{using(var x=new Scanner(new Settings{Rules=bad},CancellationToken.None)){}}catch{thrown=true;}C(thrown,"bad rule "+bad);}
 using(var custom=new Scanner(new Settings{Rules="Свои = верх,экспорт\r\nГруппа = верх"},CancellationToken.None))C(custom.Load(top).Category=="Свои","rule priority");
 string[] names={"1С Предприятие.exe","1Cestart.exe","Тест.bat","Запуск.cmd","Тест.ps1","Termius.exe","TLauncher.exe","RadminVPN.exe","FL Studio 2026.exe","COSMOS.exe","Waves Applications v15","Chrome.exe","Firefox.exe","CrystalDiskInfo.exe","MSI Afterburner.exe","Cyberpunk.exe","OperationReport.txt","Waves Application v15"};
 string[] groups={"1С","1С","Команды","Команды","Команды","Работа","Minecraft","Minecraft","Музыка","Музыка","Музыка","Браузеры","Браузеры","Диагностика ПК","Диагностика ПК","Игры","Документы","Музыка"};
 for(int i=0;i<names.Length;i++){var x=sc.Load(names[i].StartsWith("Waves")?D(names[i]):F(root,names[i]));Smart.Classify(E(x),s,true);C(x.Category==groups[i],names[i]+" -> "+x.Category);}
 var urlA=sc.Load(F(root,"one.url","[InternetShortcut]\r\nURL=https://EXAMPLE.ORG:443/App?a=Yes#Hello"));
 var urlB=sc.Load(F(root,"two.url","[InternetShortcut]\r\nURL=https://example.org/App?a=Yes#Hello"));
 C(!urlA.Broken&&urlA.Key==urlB.Key,"host and default port");
 C(urlA.Key!=sc.Load(U(root,"lower","App?a=yes#Hello")).Key,"URL query case");
 C(urlA.Key!=sc.Load(U(root,"fragment","App?a=Yes#hello")).Key,"URL fragment case");
 C(!sc.Load(F(root,"game.url","[InternetShortcut]\r\nURL=steam://rungameid/105600")).Broken,"valid game scheme");
 C(sc.Load(F(root,"invalid.url","[InternetShortcut]\r\nURL=https://")).Broken,"missing web host");
 C(!sc.Load(F(root,"Opera.exe")).Category.Equals("Программы")&&sc.Load(F(root,"Opera GX.exe")).Category=="Браузеры","Opera GX");
 C(sc.Load(F(root,"Unicode.exe")).Category!="Разработка","Unicode is not Code");
 Func<string,string,string> task=(n,t)=>{var x=new Entry{Name=n,PathName="demo.lnk",Shortcut=true,Target=t,Category="Программы"};Smart.Classify(E(x),new Settings(),true);return x.Category;};
 C(task("Satisfactory",@"D:\Library\FactoryGameSteam.exe")=="Игры","game executable ending Steam.exe");
 C(task("Игровой клиент",@"C:\Games\Steam.exe")=="Лаунчеры","actual Steam client");
 C(task("Резервная копия Chrome",@"D:\Data\Chrome.xlsx")=="Документы","document beats app name");
 C(task("Партия",@"D:\Записи\трек.flp")=="Музыка","project via shortcut");
 C(task("Рабочая станция",@"D:\Tools\MobaXterm.exe")=="Работа","remote client");
 C(task("Чистка",@"D:\Tools\WizTree.exe")=="Диагностика ПК","disk analysis");
 C(task("Отчёт Minecraft",@"D:\Документы\Minecraft.pdf")=="Документы","document beats game");
 C(task("Браузер",@"D:\Tools\LibreWolf.exe")=="Браузеры","additional browser");
 var tools=Path.Combine(Data.Home,"work-tools.txt");
 File.WriteAllText(tools,"  \nExampleDesk\n");
 C(task("ExampleDesk",@"D:\Tools\ExampleDesk.exe")=="Работа","local work tools");
 C(task("ExampleDesk",@"D:\Docs\ExampleDesk.pdf")=="Документы","local tools respect document type");
 File.WriteAllText(tools,"");
 C(task("ExampleDesk",@"D:\Tools\ExampleDesk.exe")!="Работа","empty local list matches nothing");
 C(task("FL Studio backup",@"D:\Scripts\backup.cmd")=="Команды","script beats app");
 var many=D("many");for(int i=0;i<5002;i++)F(many,i+".txt");
 C(sc.Scan(2,many,"",false).Count==5000&&sc.Limited,"5000 result limit");
 }
 CheckCancellation(s);
 Intelligence();
 var paths=Enumerable.Range(0,37).Select(i=>new Entry{PathName=Path.Combine(Environment.GetEnvironmentVariable("APPDATA"),"A & Я "+i+".lnk")}).ToList();
 var expected=Enumerable.Range(0,37).Select(i=>@"%APPDATA%\A & Я "+i+".lnk");
 foreach(int mode in new[]{0,2}){
 var x=XDocument.Parse(Actions.Export(paths,mode));C(x.Descendants().Attributes("DesktopApplicationLinkPath").Select(a=>a.Value).SequenceEqual(expected)&&(mode==0||x.Descendants().Count(e=>e.Name.LocalName=="Group")==3),"XML order portable and escapes "+mode);}
 var pins=new JavaScriptSerializer().Deserialize<Dictionary<string,List<Dictionary<string,string>>>>(Actions.Export(paths,1));
 C(pins["pinnedList"].Select(x=>x["desktopAppLink"]).SequenceEqual(expected),"JSON order portable and escapes");
 StartChecks();
 }
 static string Droot(){return Directory.CreateDirectory(Path.Combine("test-data",Guid.NewGuid().ToString("N"))).FullName;}
 [STAThread] static int Main(){Console.OutputEncoding=Encoding.UTF8;Checks();Console.WriteLine("OK="+ok+" FAIL="+fail);return fail>0?1:0;}
}
