
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading;
using System.Text.RegularExpressions;

static class Smart {
 public static readonly string[] Presets={"По задачам","Игры слева","Работа снизу","Диагональ","Свободный центр","По краям","Музыкальная студия","Игровой стол","Рабочая панель","Библиотека","Всё слева","Всё справа"};
 public static string[] Hints={
  "Работа слева, игры справа, музыка внизу. Диагностика в правом нижнем углу.",
  "Игровые блоки слева. Работа и браузеры справа.",
  "Рабочие инструменты у панели задач. Игры вверху ближе к центру.",
  "Работа сверху справа, игры и Minecraft снизу слева.",
  "Группы занимают четыре угла. Центральная часть остаётся свободной.",
  "Работа и браузеры сверху. Игры и музыка в нижней полосе.",
  "Музыка вверху по центру, рабочие инструменты и игры по краям.",
  "Игры и лаунчеры сверху по центру, рабочие задачи слева.",
  "Рабочие команды и 1С вверху по центру. Игры справа.",
  "Группы по всему экрану с равными интервалами.",
  "Компактные группы вдоль левого края.",
  "Компактные группы вдоль правого края."};
 public static readonly string[] Groups={"1С","Команды","Работа","Браузеры","Музыка","Minecraft","Игры","Лаунчеры","Диагностика ПК","Общение","Сеть","Инструменты","Документы","Папки","Система","Разобрать"};
 public static void Inventory(List<Entry> rows,DesktopView view,Settings s){
  var paths=new HashSet<string>(rows.Select(e=>e.PathName),Data.CI);
  rows.RemoveAll(e=>!view.Points.ContainsKey(e.PathName));
  using(var sc=new Scanner(s,CancellationToken.None)){
   foreach(string path in view.Points.Keys){
    if(paths.Contains(path)||(!s.IncludeCommon&&Data.Under(path,Data.Shared)))continue;
    Entry e=null;
    if(!path.StartsWith("::Shell:"))try{e=sc.Load(path);}catch{}
    if(e==null){
     string name=view.NameOf(path);
     e=new Entry{PathName=path,Name=name,Target=path,Status="Windows",Glyph="\uE770",Ink="#506486",Tint="#E7EAF5",Category=path.StartsWith("::Shell:")?"Система":"Файлы"};
     e.Excluded=Data.Has(name,Data.Parts(s.Exclude));if(e.Excluded)e.Status="Исключение";
    }
    rows.Add(e);
   }
  }
  foreach(var e in rows){e.Located=view.Points.TryGetValue(e.PathName,out e.Point);e.Ordinary=e.Category;}
 }
 static bool Has(string hay,string terms){return Data.Has(hay,terms.Split('|'));}
 static readonly HashSet<string> ProjectTypes=new HashSet<string>(new[]{".flp",".als",".rpp",".mid",".midi",".vst3",".wav",".cpr",".aif",".aiff",".flac",".mp3",".ogg",".m4a",".fst",".fxp",".aup3",".band",".logicx",".ptx"},Data.CI);
 static readonly HashSet<string> DocTypes=new HashSet<string>(new[]{".txt",".xls",".xlsx",".xlsm",".ods",".doc",".docx",".csv",".pdf",".md",".rtf",".ppt",".pptx",".odt",".epub"},Data.CI);
 static readonly HashSet<string> ImageTypes=new HashSet<string>(new[]{".png",".jpg",".jpeg",".gif",".webp",".heic",".svg",".bmp",".tif",".tiff",".psd"},Data.CI);
 static string Group(Entry e,Assignment user,string[] tools){
  string name=(e.Name??"").ToLowerInvariant();
  string target=e.Target??"";
  string exe=target.Substring(Math.Max(target.LastIndexOf('\\'),target.LastIndexOf('/'))+1);
  string text=name+" "+exe;
  if(user!=null&&!String.IsNullOrWhiteSpace(user.Group)){e.Reason="Ваша группа для этого объекта";return user.Group;}
  e.Reason="Системный значок Проводника";
  if(e.PathName.StartsWith("::Shell:"))return "Система";
  // File type is stronger than a coincidental word in a document's title.
  string ext=Path.GetExtension(exe);
  bool url=Data.CI.Equals(Path.GetExtension(e.PathName),".url");
  if(!url&&ext.Length>0&&e.Ordinary!="Папки"&&!Directory.Exists(target)){
   e.Reason="Тип файла или цель ярлыка: "+ext;
   if(ProjectTypes.Contains(ext))return "Музыка";
   if(DocTypes.Contains(ext))return "Документы";
   if(ImageTypes.Contains(ext))return "Изображения";
   if(Data.CI.Equals(ext,".bat")||Data.CI.Equals(ext,".cmd")||Data.CI.Equals(ext,".ps1"))return "Команды";
  }
  e.Reason="Совместное использование в игре";
  if(Has(text,"tlauncher|radmin vpn|radminvpn|rvpvngui|rvvpngui|minecraft|prism launcher|multimc"))return "Minecraft";
  e.Reason="Музыкальные приложения, плагины и проекты";
  if(Has(text,"fl studio|fl64.exe|flengine|waves application|waves central|waveshell|waves audio|waves plugins|ableton|reaper.exe|cubase|kontakt|logic pro|studio one|audacity|bitwig|maschine|vstplugins|guitar rig|izotope|cakewalk|pro tools|studioone.exe|sound forge")||Regex.IsMatch(text,@"\bcosmos(?:\.exe)?\b",RegexOptions.IgnoreCase))return "Музыка";
  e.Reason="Семейство 1С, включая варианты написания 1C";
  if(Regex.IsMatch(text,@"(^|\s)1[сc](\b|e(start|nterprise)|v8|start)",RegexOptions.IgnoreCase))return "1С";
  e.Reason=e.Shortcut?"Ярлык запускает командный файл":"Командный файл для работы";
  if(Regex.IsMatch(target,@"\.(cmd|bat|ps1)$",RegexOptions.IgnoreCase)||Regex.IsMatch(name,@"\.(cmd|bat|ps1)$")||
   (Has(exe,"cmd.exe|powershell.exe|pwsh.exe")&&Regex.IsMatch(e.Args??"",@"\.(cmd|bat|ps1)(\s|""|$)",RegexOptions.IgnoreCase)))return "Команды";
  e.Reason="Браузер или профиль браузера";
  if(Regex.IsMatch(text,@"\b(firefox|chrome|msedge|opera|brave|vivaldi|librewolf|waterfox|yandexbrowser|chromium|thorium|floorp|zen browser|microsoft edge)\b",RegexOptions.IgnoreCase)
     &&e.Ordinary!="Игры"&&e.Ordinary!="Игровые клиенты"&&!url)return "Браузеры";
  e.Reason="Тесты, состояние дисков, разгон и оборудование";
  if(Has(text,"диагностик|зависани|occt|crystaldisk|diskinfo|diskgenius|afterburner|aida64|hwinfo|hwmonitor|cpu-z|gpu-z|cpuz|gpuz|furmark|3dmark|cinebench|geekbench|memtest|freezescope|victoria hdd|throttlestop|ryzen master|hdtune|speccy|core temp|hddscan|hd sentinel|nvidia app|diskmark|speedfan|smartctl|fancontrol|undervolt|overclock|hard disk sentinel|hdsentinel|smartmontools|hdd regenerator|oc scanner|gpu tweak|msiafterburner|cpuid|prime95|memtest86|process lasso|latencymon|ocbase|samsung magician|windirstat|wiztree|ccleaner|bleachbit"))return "Диагностика ПК";
  e.Reason="По названию папки производителя. Можно изменить группу.";
  if(name=="intel"||name=="amd"||name=="nvidia")return "Диагностика ПК";
  e.Reason="Удалённое подключение и рабочие инструменты";
  if(Data.Has(text,tools)||Has(text,"termius|putty|winscp|virtualbox|anydesk|filezilla|docker|mobaxterm|remmina|rustdesk|teamviewer|mstsc.exe|winscp.exe|windows terminal|dbeaver|heidisql"))return "Работа";
  e.Reason="Клиент игровой библиотеки";
  if(new[]{"steam.exe","battle.net.exe","epicgameslauncher.exe","ubisoftconnect.exe","galaxyclient.exe","playnite.desktopapp.exe","eadesktop.exe","riotclientservices.exe"}.Contains(exe,Data.CI))return "Лаунчеры";
  e.Reason="Адрес запуска игры или каталог игровой библиотеки";
  if(Has(exe,"factorygamesteam.exe|factorygame-win64-shipping.exe")||Has(target,@"steam://run|steam://rungameid|com.epicgames.launcher://apps/|\steamapps\common\|\gog games\|\xboxgames\|\epic games\")
      &&e.Ordinary!="Игровые клиенты")return "Игры";
  e.Reason="Сетевые приложения";
  if(Has(text,"vpn|happ.exe|wireguard|v2ray|zerotier|tailscale"))return "Сеть";
  e.Reason="Инструменты и периферия";
  if(Has(text,"таймер выключения|logitech|multitool|powertoys|lghub|планировщик"))return "Инструменты";
  e.Reason="Группа по типу программы или файла";
  switch(e.Ordinary){
   case "Игровые клиенты":return "Лаунчеры";
   case "Игры":case "Браузеры":case "Общение":case "Папки":case "Работа":return e.Ordinary;
   case "Утилиты":return "Инструменты";
   case "Разработка":return "Работа";
   case "Системные":return "Система";
   case "Творчество":case "Мультимедиа":case "Сайты":case "Сетевые":return e.Ordinary;
   case "Программы":case "Файлы":break;
   default:if(!String.IsNullOrEmpty(e.Ordinary))return e.Ordinary;break;
  }
  if(Regex.IsMatch(name,@"\.(txt|xlsx?|docx?|csv|pdf|md|rtf|pptx?|odt)$"))return "Документы";
  if(Regex.IsMatch(name,@"\.(png|jpe?g|gif|webp|heic|svg|bmp)$"))return "Изображения";
  e.Reason="Нет уверенного совпадения. Выберите группу вручную.";return "Разобрать";
 }
 static string[] LocalTools(){
  var file=Path.Combine(Data.Home,"work-tools.txt");
  try{
   if(File.Exists(file)&&new FileInfo(file).Length<=65536)
    return File.ReadLines(file).Select(line=>line.Trim()).Where(line=>line.Length>0).Take(256).ToArray();
  }catch(IOException){}catch(UnauthorizedAccessException){}
  return new string[0];
 }
 // Read only local, fixed-drive version resources. Cache per scan, never start the file.
 static readonly Dictionary<string,string[]> cache=new Dictionary<string,string[]>(Data.CI);
 internal static string Metadata(Entry e){
  if(e.Metadata!=null)return e.Metadata;
  e.Metadata="";
  string path=e.Target;
  if(e.Broken||String.IsNullOrEmpty(path)||!Regex.IsMatch(path,@"^[A-Za-z]:\\.+\.exe$",RegexOptions.IgnoreCase))return "";
  try{
   if(new DriveInfo(path.Substring(0,1)).DriveType!=DriveType.Fixed||!File.Exists(path))return "";
   string key=path+"|"+File.GetLastWriteTimeUtc(path).Ticks;
   string[] value;lock(cache)if(cache.TryGetValue(key,out value)){
    e.Publisher=value[1];e.Product=value[2];return e.Metadata=value[0];
   }
   var v=System.Diagnostics.FileVersionInfo.GetVersionInfo(path);
   e.Metadata=String.Join(" ",new[]{v.CompanyName,v.ProductName,v.FileDescription,v.OriginalFilename}).Trim();
   e.Publisher=v.CompanyName;e.Product=v.ProductName;
   lock(cache){if(cache.Count>=512)cache.Clear();cache[key]=new[]{e.Metadata,e.Publisher,e.Product};}
  }catch(IOException){}catch(UnauthorizedAccessException){}catch(ArgumentException){}catch(System.ComponentModel.Win32Exception){}
  return e.Metadata;
 }
 static string Family(Entry e,string text){
  switch(e.Category){
   case "Музыка":
    if(Has(text,"waves|kontakt|izotope|vst|komplete|guitar rig|fabfilter"))return "Плагины";
    if(Has(text,"cosmos|splice|samples|loopcloud"))return "Библиотеки звуков";
    if(ProjectTypes.Contains(Path.GetExtension(e.Name??""))||ProjectTypes.Any(x=>(e.Target??"").EndsWith(x,StringComparison.OrdinalIgnoreCase)))return "Проекты и аудио";
    return "Студии и редакторы";
   case "Диагностика ПК":
    if(Has(text,"disk|ssd|hdd|drive|smartctl|wiztree|magician|victoria"))return "Диски";
    if(Has(text,"afterburner|throttlestop|ryzen master|fancontrol|overclock"))return "Частоты и охлаждение";
    return "Тесты и мониторинг";
   case "Работа":
    if(Has(text,"putty|termius|winscp|mstsc|mobaxterm|anydesk|rustdesk|teamviewer|remmina"))return "Подключения";
    if(Has(text,"visual studio|code.exe|jetbrains|git bash|docker|python"))return "Разработка";
    break;
  }
  return "";
 }
 static string Evidence(string value){
  if(Has(value,"image-line|steinberg|waves audio|ableton|cockos|native instruments|fabfilter|bitwig|presonus|cakewalk|izotope|\\vstplugins\\|\\vst3\\"))return "Музыка";
  if(Has(value,"crystal dew world|finalwire|cpuid|ocbase|hwinfo|realix|techpowerup|hard disk sentinel"))return "Диагностика ПК";
  if(Has(value,"jetbrains|mobatek|teamviewer|anydesk|termius|visual studio code"))return "Работа";
  if(Has(value,"mozilla firefox|google chrome|microsoft edge|brave browser|vivaldi"))return "Браузеры";
  if(Has(value,"steam://rungameid/|steam://run/|com.epicgames.launcher://apps/|--launch-game"))return "Игры";
  if(Has(value,"minecraft|multimc|prism launcher"))return "Minecraft";
  return null;
 }
 static void Explain(Entry e,bool manual,Dictionary<string,string[]> learned){
  string basic=e.Category,meta=null,place=null,args=null;
  var alternatives=new List<string>();
  string[] past=null;
  if(learned.Count>0){string key=e.Match;if(key!=null)learned.TryGetValue(key,out past);}
  bool app=!e.Broken&&(e.Target??"").EndsWith(".exe",StringComparison.OrdinalIgnoreCase);
  if(app){
   args=Evidence(e.Args??"");
   meta=Evidence(Metadata(e));
   place=Evidence(e.Target);
  }
  bool weak=basic=="Разобрать"||basic=="Программы"||basic=="Инструменты"||basic=="Файлы";
  string hint=args??meta??place;
  string confidence=manual?"Ваш выбор":weak?"Низкая":"Высокая";
  if(!manual&&past!=null&&past.Length==1){
   e.Category=past[0];confidence="По вашему выбору";e.Reason="Совпадают цель и параметры запуска ранее назначенного ярлыка.";
  }else if(!manual&&hint!=null&&(weak||(args=="Игры"&&basic=="Лаунчеры"))){
   e.Category=hint;confidence=args!=null?"Высокая":"Средняя";
   e.Reason=args!=null?"Параметры запуска":meta!=null?"Издатель и описание программы":"Каталог установки";
  }
  if(past!=null)alternatives.AddRange(past);
  alternatives.AddRange(new[]{basic,args,meta,place});
  if(basic=="Minecraft")alternatives.AddRange(new[]{"Игры","Сеть"});
  if(basic=="Команды"||basic=="1С")alternatives.Add("Работа");
  if(basic=="Музыка")alternatives.Add("Мультимедиа");
  if(basic=="Лаунчеры")alternatives.Add("Игры");
  if(weak)alternatives.AddRange(new[]{"Работа","Инструменты","Документы"});
  e.Review=!manual&&(past==null||past.Length!=1)&&(weak||past!=null||new[]{args,meta,place}.Any(g=>g!=null&&g!=e.Category));
  if(e.Review&&confidence=="Высокая")confidence="Средняя";
  e.Suggestions=alternatives.Where(g=>!String.IsNullOrEmpty(g)&&g!=e.Category&&g!="Разобрать").Distinct().Take(3).ToArray();
  e.Family=Family(e,e.Name+" "+e.Target+" "+e.Metadata);
  e.Confidence=confidence;
  e.Reason=confidence+(e.Family.Length>0?"  ·  "+e.Family:"")+"\n"+e.Reason;
 }
 public static void Classify(IEnumerable<Entry> rows,Settings s,bool smart){
  var tools=smart?LocalTools():null;
  var personal=s.Assigned.Where(a=>!String.IsNullOrEmpty(a.Path)&&!String.IsNullOrWhiteSpace(a.Group)).GroupBy(a=>a.Path,Data.CI).ToDictionary(g=>g.Key,g=>g.First(),Data.CI);
  var learned=smart?s.Assigned.Where(a=>!String.IsNullOrEmpty(a.Match)&&!String.IsNullOrWhiteSpace(a.Group)).GroupBy(a=>a.Match).ToDictionary(g=>g.Key,g=>g.Select(a=>a.Group).Distinct().ToArray()):null;
  var favourites=new HashSet<string>(s.Favourites.Select(f=>f.Path),Data.CI);
  foreach(var e in rows){
   e.Starred=favourites.Contains(e.PathName);
   if(e.Ordinary==null)e.Ordinary=e.Category;
   e.Review=false;e.Reason=e.Confidence=e.Family=null;Assignment user;personal.TryGetValue(e.PathName??"",out user);
   e.Category=smart?Group(e,user,tools):e.Ordinary;
   if(smart)Explain(e,user!=null,learned);
  }
 }
 public static int Cluster(Entry e){
  switch(e.Family){
   case "Студии и редакторы":case "Подключения":case "Тесты и мониторинг":return 0;
   case "Плагины":case "Диски":case "Разработка":return 1;
   case "Библиотеки звуков":case "Частоты и охлаждение":return 2;
   default:return 3;
  }
 }
 public static int Rank(Entry e){
  if(e.Category=="Музыка")return Has(e.Name,"fl studio")?0:Has(e.Name,"waves")?1:2;
  if(e.Category=="Команды")return !e.Shortcut?1:Has(e.Name,"админка")?2:3;
  if(e.Category=="Работа"&&Has(e.Name,"termius"))return -2;
  if(e.Category=="Minecraft"&&Has(e.Name,"tlauncher"))return -1;
  if(e.Category=="Диагностика ПК"){
   if(Has(e.Name,"aida64|occt|afterburner"))return 0;
   if(Has(e.Name,"disk|диагност"))return 1;
   return 2;
  }
  return 0;
 }
 public static int Priority(string group){
  int n=Array.IndexOf(Groups,group);return n<0?Groups.Length:n;
 }
}

// Normalized anchors describe the preferred area of each group, not pixel coordinates.
// A bounded rectangle search keeps related items together and avoids occupied cells.
partial class GridLayout {
 class Block {
  public string Name;public List<Entry> Items;public int Priority;
  public int Size {get{return Items.Count;}}
 }
 static double[] Anchor(string group,int variant,int index,int count){
  // 1C, commands, work, web, music, Minecraft, games, launchers, PC, chat, network, tools, docs, folders, system, unsorted
  int[,] anchors={
   {0,0},{0,23},{17,22},{0,65},{0,100},{84,35},{100,0},{84,0},{100,100},{13,65},{28,22},{79,100},{17,0},{28,0},{100,51},{50,100}};
  int ix=Smart.Priority(group);
  double x=ix<anchors.GetLength(0)?anchors[ix,0]/100.0:.45, y=ix<anchors.GetLength(0)?anchors[ix,1]/100.0:.5;
  bool work=ix<=2||ix==10||ix==12||ix==13;
  bool play=ix>=5&&ix<=7;
  switch(variant){
   case 1:x=1-x;break;
   case 2:if(!play)y=1-y;else x=.60+(x-.84);break;
   case 3:x=1-x;y=1-y;break;
   case 4:
    if(work){x*=.85;y*=1.2;}
    if(ix==3||ix==9){y=1;}
    if(ix==4){x=.26;y=1;}
    if(ix==14){x=1;y=1;}break;
   case 5:
    if(work){x=.22+x;y=0;}
    if(ix==3||ix==9)y=0;
    if(play){x=.63+(x-.84);y=1;}
    if(ix==8){x=1;y=1;}
    if(ix==11){x=.23;y=1;}break;
   case 6:
    if(ix==4){x=.5;y=0;}
    if(ix==3||ix==9)y=.85;
    if(ix==11){x=.5;y=1;}break;
   case 7:
    if(play)x-=.38;
    if(ix==9){x=.76;y=0;}
    if(ix==8)y=0;
    if(ix==14)y=1;break;
   case 8:
    if(work)x+=.33;
    if(ix==3||ix==9)y=0;
    if(ix==4){x=.5;y=1;}break;
   case 9:
    int columns=(int)Math.Ceiling(Math.Sqrt(count*2.0));
    x=(index%columns)/(double)Math.Max(1,columns-1);y=(index/columns)/(double)Math.Max(1,(count-1)/columns);break;
   case 10:x=0;y=0;break;
   case 11:x=1;y=0;break;
  }
  return new[]{x,y};
 }
 static int Width(Block b){
  if(b.Size<=3)return b.Size;
  if(b.Size==4)return 2;
  if(b.Name=="Команды"&&b.Size==8)return 4;
  if(b.Name=="Команды"&&b.Size==5)return 2;
  return (int)Math.Ceiling(Math.Sqrt(b.Size));
 }
 public bool Tasks(List<Entry> rows,int variant,int gap){
  if(rows.Count==0)return true;
  if(Step.X<16||Step.Y<16)return false;
  int x0=Origin(true),y0=Origin(false);
  int nx=(Area.Right-x0+Step.X/5)/Step.X,ny=(Area.Bottom-y0+Step.Y/8)/Step.Y;
  if(nx<1||ny<1||nx*ny<rows.Count)return false;
  var moving=new HashSet<string>(rows.Select(e=>e.PathName),Data.CI);
  var occupied=Points.Where(p=>!moving.Contains(p.Key)).Select(p=>p.Value).ToArray();
  var fixedCells=new bool[nx,ny];
  for(int i=0;i<nx;i++)for(int j=0;j<ny;j++){
   int px=x0+i*Step.X,py=y0+j*Step.Y;
   fixedCells[i,j]=occupied.Any(p=>Math.Abs(p.X-px)<Step.X&&Math.Abs(p.Y-py)<Step.Y);
  }
  var groups=rows.GroupBy(e=>e.Category).Select(g=>new Block{Name=g.Key,Items=g.OrderBy(Smart.Cluster).ThenBy(Smart.Rank).ThenBy(e=>e.Name).ToList(),Priority=Smart.Priority(g.Key)}).OrderBy(b=>b.Priority).ThenBy(b=>b.Name).ToList();
  var order=variant>=9?groups:groups.OrderByDescending(b=>b.Size).ThenBy(b=>b.Priority).ToList();
  for(int clearance=Math.Min(2,Math.Max(0,gap));clearance>=0;clearance--){
   var busy=(bool[,])fixedCells.Clone();var result=new Dictionary<Entry,XY>();
   foreach(var b in order){
    int w=Width(b),h=(b.Size+w-1)/w;
    var anchor=Anchor(b.Name,variant,groups.IndexOf(b),groups.Count);
    int bestX=-1,bestY=-1,bestW=w,bestH=h;double score=Double.MaxValue;
    for(int shape=0;shape<2;shape++){
     if(shape==1&&w==h)continue;
     int cw=shape==0?w:h,ch=shape==0?h:w;
     for(int x=0;x<=nx-cw;x++)for(int y=0;y<=ny-ch;y++){
      double dx=x-(nx-cw)*anchor[0],dy=y-(ny-ch)*anchor[1];
      double value=variant>=10?Math.Abs(dx)*ny+Math.Abs(dy)+shape*2:dx*dx+dy*dy*1.55+shape*10;
      if(value>=score)continue;
      bool free=true;for(int u=0;u<cw&&free;u++)for(int v=0;v<ch;v++)if(busy[x+u,y+v]){free=false;break;}
      if(!free)continue;
      score=value;bestX=x;bestY=y;bestW=cw;bestH=ch;
     }
    }
    if(bestX<0)break;
    for(int k=0;k<b.Size;k++){
     int slot=(bestW==4&&b.Name=="Команды"&&b.Size==8)?(k/4)*2+(k%4)/2*4+k%2:k;
     result[b.Items[k]]=new XY{X=x0+(bestX+slot%bestW)*Step.X,Y=y0+(bestY+slot/bestW)*Step.Y};
    }
    for(int x=Math.Max(0,bestX-clearance);x<Math.Min(nx,bestX+bestW+clearance);x++)
     for(int y=Math.Max(0,bestY-clearance);y<Math.Min(ny,bestY+bestH+clearance);y++)busy[x,y]=true;
   }
   if(result.Count!=rows.Count)continue;
   foreach(var kv in result){
    var e=kv.Key;e.NewPoint=kv.Value;e.Destination=kv.Value.ToString();
    e.Plan="("+((kv.Value.X-x0)/Step.X+1)+", "+((kv.Value.Y-y0)/Step.Y+1)+")";
   }
   return true;
  }
  return false;
 }
}
