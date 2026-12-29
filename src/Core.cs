
using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Xml.Serialization;
using System.Xml.Linq;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Threading;

public class Assignment { public string Path,Group,Match; }
public class Favourite{
 public string Path,Match;
 public DateTime Used;
 public bool Stale{get{return Used!=DateTime.MinValue&&Used.Date<DateTime.Today.AddDays(-90);}}
}
public class DisplayRule{public string Group,Device;}
public class Workspace {
 public string Name,Screen;
 public int Variant,Space;
 public List<SavedCell> Layout=new List<SavedCell>();
 internal static Workspace Capture(string name,Settings s,IEnumerable<Entry> items,string screen){
  return new Workspace{Name=name,Variant=s.Variant,Space=s.Space,Screen=screen,
   Layout=items.Where(t=>t.Located&&!t.Excluded).Select(t=>new SavedCell{Path=t.PathName,Position=t.Point,Group=t.Category}).ToList()};
 }
 internal Batch Restore(Dictionary<string,XY> points,IEnumerable<Entry> rows,Settings s){
  var b=Actions.Plan(new List<Entry>(),"position","Профиль · "+Name);
  var lookup=rows.Where(t=>!t.Excluded&&!s.PinnedIcons.Contains(t.PathName,Data.CI)).ToDictionary(t=>t.PathName,Data.CI);
  foreach(var cell in Layout){
   XY current;Entry e;
   if(!points.TryGetValue(cell.Path,out current)||!lookup.TryGetValue(cell.Path,out e))continue;
   if(!current.Equals(cell.Position))b.Items.Add(new Change{From=cell.Path,To=cell.Position.ToString(),Before=current,After=cell.Position});
   if(!String.IsNullOrEmpty(cell.Group)&&cell.Group!=e.Category){
    var old=s.Assigned.FirstOrDefault(t=>Data.CI.Equals(t.Path,cell.Path));
    b.Edits.Add(new EditRecord{Path=cell.Path,OldGroup=old==null?null:old.Group,OldMatch=old==null?null:old.Match,NewGroup=cell.Group});
   }
  }
  if(b.Items.Count==0)b.Kind="edit";
  return b;
 }
}
public class Settings {
 public MenuPrefs Menu=new MenuPrefs();
 public List<Favourite> Favourites=new List<Favourite>();
 public List<string> GroupNames=new List<string>(),PinnedIcons=new List<string>();
 public string TargetDisplay;
 public List<DisplayRule> Displays=new List<DisplayRule>();
 public List<string> RestoreProfiles=new List<string>();
 public List<Workspace> Workspaces=new List<Workspace>();
 public bool Shortcuts,Tray;
 public bool AutomaticUpdates;
 public ThemePrefs Look=new ThemePrefs();
 public FramePrefs Frames=new FramePrefs();
 public int Sort,Mode=4,Date,Corner,Direction,Gap=1,Variant,Space=1;
 public List<Assignment> Assigned=new List<Assignment>();
 public bool AutoDesk,AutoStart,Blocks=true,Eco=true;
 public bool Reverse,IncludeCommon=true,HideTools=true,Subfolders=true;
 public string Rules="Игровые клиенты = epicgameslauncher.exe, epic games launcher, rockstar games launcher, launcherpatcher.exe, lesta game center, tlauncher, battle.net.exe, gog galaxy, riotclientservices.exe, ubisoftconnect.exe, playnite, eadesktop.exe, galaxyclient.exe"+
 "\r\nИгры = prince of persia, princeofpersia, splitfiction, split fiction, crash bandicoot, counter-strike, stardew valley, мир танков, world of tanks, spider-man, factorygame, the witcher, elden ring, baldurs gate, cyberpunk, skyrim, gta5, gta v, steamapps, epic games, gog games, riot games, ubisoft game, battlenet, battle.net, xboxgames, steam://, com.epicgames.launcher:, roblox, minecraft, genshin, valorant, warcraft, fortnite, terraria, wargaming, rockstar games, ea games, games\\"+
 "\r\nИгровые клиенты = steam.exe, steam.lnk, ubisoft connect"+
 "\r\nБраузеры = firefox, chrome, msedge, vivaldi, opera, brave, yandexbrowser, browser.exe"+
 "\r\nОбщение = teamspeak, telegram, discord, whatsapp, skype, viber, teams.exe, zoom.exe, slack.exe, signal.exe"+
 "\r\nРабота = 1cestart, 1с предприятие, 1c предприятие, excel, winword, powerpnt, outlook, office, onenote, libreoffice, notion, obsidian, acrobat, sumatrapdf"+
 "\r\nТворчество = photoshop, illustrator, davinci, blender, figma, inkscape, krita, gimp, audacity, obs64, premiere, fl studio"+
 "\r\nМультимедиа = spotify, vlc, aimp, foobar, potplayer, music, mpc-hc, plex, mpv.exe"+
 "\r\nРазработка = termius, virtualbox, code.exe, visual studio, python, jetbrains, github, git bash, docker, android studio, sublime, notepad++, powershell, unity, unreal engine"+
 "\r\nУтилиты = aida64, crystaldiskinfo, diskgenius, afterburner, logitech g hub, amneziavpn, radmin vpn, 7-zip, winrar, totalcmd, nvidia, cpu-z, gpu-z, hwinfo, rufus, powertoys, anydesk, teamviewer, windirstat, everything, putty";
 public string Exclude="";
}
public partial class Entry:INotifyPropertyChanged {
 public string PathName{get;set;} public string Name{get;set;} public string Target{get;set;} public string Args{get;set;}
 public string Family,Confidence,Metadata;
 public string[] Suggestions=new string[0];
 public bool Review,Starred;
 public string DisplayName{get{return (Starred?"★  ":"")+Name;}}
 public string ContextLabel{get{return !String.IsNullOrEmpty(Family)?Family:Confidence;}}
 public string GroupLabel{get{return (Review?"?  ":"")+Category;}}
 string cachedKey,cachedMatch;
 public string Match{get{
  if(!Shortcut||Broken||String.IsNullOrWhiteSpace(Target))return null;
  string key=Key;
  if(cachedKey!=key){
   using(var sha=SHA256.Create())cachedMatch=Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(key)));
   cachedKey=key;
  }
  return cachedMatch;
 }}
 public string Ordinary,Reason;public string Category{get;set;} public string Note{get;set;} public string Status{get;set;}
 public string Glyph{get;set;} public string Ink{get;set;} public string Tint{get;set;}
 public bool Common,Missing,Duplicate,Broken,Excluded,Located,Shortcut;
 public XY Point,NewPoint;
 public DateTime Created,Modified,When;
 public string DateText {get{return When.Year<1700?"—":When.ToString("dd.MM.yyyy");}}
 public string Detail {get{return (String.IsNullOrEmpty(Reason)?"":Reason+"\n")+(PathName.StartsWith("::Shell:")?Name:PathName)+(Shortcut?"\n→ "+(String.IsNullOrEmpty(Target)?"Объект Windows":Target)+" "+Args:"");}}
 public string Key {get{
  if(String.IsNullOrWhiteSpace(Target))return "?"+(Name??"").ToUpperInvariant();
  string target=Target.Trim();
  if(Data.CI.Equals(Path.GetExtension(PathName),".url")){
   Uri u;
   if(Scanner.Address(target,out u)){
    // Only scheme and host are case-insensitive. Preserve escaped paths, query and fragment.
    int colon=target.IndexOf(':');
    if(target.IndexOf("://",StringComparison.Ordinal)==colon){
     int start=colon+3,end=target.IndexOfAny(new[]{'/','?','#'},start);
     if(end<0)end=target.Length;
     string suffix=target.Substring(end);
     if((u.Scheme=="http"||u.Scheme=="https")&&!suffix.StartsWith("/"))suffix="/"+suffix;
     return "url|"+u.Scheme+"|"+u.UserInfo+"|"+u.Host.ToLowerInvariant()+"|"+u.Port+"|"+suffix;
    }
    return "url|"+u.Scheme+target.Substring(colon);
   }
  }
  return target.TrimEnd('\\').ToUpperInvariant()+"|"+(Args??"").Trim();
 }}
 public string Destination;
 string plan;
 public string Plan {get{return plan;}set{plan=value;Notify("Plan");}}
 bool check,allowed;
 public bool Check{get{return check;}set{if(check!=value){check=value;Notify("Check");}}}
 public bool Allowed{get{return allowed;}set{allowed=value;Notify("Allowed");}}
 public event PropertyChangedEventHandler PropertyChanged;
 void Notify(string n){if(PropertyChanged!=null)PropertyChanged(this,new PropertyChangedEventArgs(n));}
}
public class Change { public bool StartMove; public string From,To,Hash; public XY Before,After; public bool Done; }
public class Batch { public bool EditsApplied; public List<EditRecord> Edits=new List<EditRecord>(); public string Title; public DateTime Time=DateTime.Now; public List<Change> Items=new List<Change>(); public List<string> Folders=new List<string>(); public string Kind;
 [XmlIgnore] public string FileName;
 public string Label {get{return Time.ToString("dd.MM.yyyy   HH:mm:ss")+"     •     "+Title+"     ("+(Kind=="edit"?Edits.Count(e=>e.OldGroup!=e.NewGroup):Items.Count(x=>x.Done))+")";}}
}
static class Data {
 public static string Home=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"PolkaDesk");
 public static string Desktop=Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), Shared=Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory), Start=Environment.GetFolderPath(Environment.SpecialFolder.Programs), AllStart=Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms);
 public static string Config {get{return Path.Combine(Home,"settings.xml");}}
 public static StringComparer CI=StringComparer.OrdinalIgnoreCase;
 static class Xml<T>{internal static readonly XmlSerializer Serializer=new XmlSerializer(typeof(T));}
 public static void Save<T>(T item,string file){
  Directory.CreateDirectory(Path.GetDirectoryName(file));
  string tmp=file+".tmp";
  using(var stream=File.Create(tmp))Xml<T>.Serializer.Serialize(stream,item);
  if(File.Exists(file))File.Replace(tmp,file,null);else File.Move(tmp,file);
 }
 public static T Read<T>(string file){
  using(var stream=File.OpenRead(file))return (T)Xml<T>.Serializer.Deserialize(stream);
 }
 public static bool Link(string p){return CI.Equals(Path.GetExtension(p),".lnk")||CI.Equals(Path.GetExtension(p),".url");}
 public static bool Under(string p,string dir){return !String.IsNullOrWhiteSpace(dir)&&p.StartsWith(dir.TrimEnd('\\')+"\\",StringComparison.OrdinalIgnoreCase);}
 public static bool Clean(string n){return n.Length>0&&n.Length<65&&n.IndexOfAny(Path.GetInvalidFileNameChars())<0&&!n.EndsWith(".")&&!Regex.IsMatch(n,@"^(con|nul|aux|prn|com[0-9]|lpt[0-9])(\.|$)",RegexOptions.IgnoreCase);}
 public static IEnumerable<string> Parts(string str){return str.Split(',').Select(t=>t.Trim()).Where(t=>t!="");}
 public static bool Has(string text,IEnumerable<string> parts){return parts.Any(p=>text.IndexOf(p,StringComparison.OrdinalIgnoreCase)>=0);}
 public static string Group(Entry e,int mode){
  switch(mode){
   case 1: string c=e.Name.Length>0?e.Name.Substring(0,1).ToUpper():"";return c.Length>0&&Char.IsLetter(c[0])?c:"0–9 и символы";
   case 2:return e.When.ToString("yyyy-MM");
   case 3:return e.When.ToString("yyyy");
   case 4:return Path.GetExtension(e.PathName).TrimStart('.').ToUpperInvariant()!=""?Path.GetExtension(e.PathName).TrimStart('.').ToUpperInvariant():"Без расширения";
   case 5:return e.Broken?"Недоступные":e.Duplicate?"Повторы":"Остальные";
   default:return e.Category;
  }
 }
 public static List<Entry> Order(IEnumerable<Entry> rows,Settings s){
  var ordered=s.Sort==2||s.Sort==3?rows.OrderByDescending(x=>x.When):rows.OrderBy(x=>s.Sort==1?x.Name:Group(x,s.Sort),StringComparer.CurrentCultureIgnoreCase);
  var result=ordered.ThenBy(x=>x.Name,StringComparer.CurrentCultureIgnoreCase).ThenBy(x=>x.PathName).ToList();
  if(s.Reverse)result.Reverse(); return result;
 }
 public static void Positions(List<Entry> rows,int layout){
  var points=(layout==0?rows.OrderBy(x=>x.Point.X).ThenBy(x=>x.Point.Y):rows.OrderBy(x=>x.Point.Y).ThenBy(x=>x.Point.X)).Select(x=>x.Point).ToList();
  for(int i=0;i<rows.Count;i++){rows[i].NewPoint=points[i];rows[i].Destination=points[i].ToString();rows[i].Plan=(i+1).ToString("00")+"    ·    "+rows[i].Destination;}
 }
 public static string FolderTarget(Entry e,bool desk,int sort){
  var group=Group(e,sort);if(!Clean(group))group="Прочее";
  return Path.Combine(desk?Path.Combine(Desktop,"Полка",group):Path.Combine(Start,"Полка · "+group),Path.GetFileName(e.PathName));
 }
 public static string Unique(string path,HashSet<string> planned){
  string dest=path; int n=2;
  while(File.Exists(dest)||Directory.Exists(dest)||!planned.Add(dest))
   dest=Path.Combine(Path.GetDirectoryName(path),Path.GetFileNameWithoutExtension(path)+" ("+(n++)+")"+Path.GetExtension(path));
  return dest;
 }
}
static class Links {
 public static object Open(object shell,string path){
  return shell.GetType().InvokeMember("CreateShortcut",System.Reflection.BindingFlags.InvokeMethod,null,shell,new object[]{path});
 }
 public static string Get(object link,string property){
  return link.GetType().InvokeMember(property,System.Reflection.BindingFlags.GetProperty,null,link,null) as string??"";
 }
 public static void Set(object link,string property,string value){
  link.GetType().InvokeMember(property,System.Reflection.BindingFlags.SetProperty,null,link,new object[]{value});
 }
}
class Scanner:IDisposable {
 Settings settings;
 object shell;
 public int Skip;
 public bool Limited;
 public CancellationToken Token;
 List<KeyValuePair<string,string[]>> rules=new List<KeyValuePair<string,string[]>>();
 public Scanner(Settings s,CancellationToken token){
  settings=s;Token=token;
  foreach(string raw in s.Rules.Split('\n')){
   var line=raw.Trim();if(line=="")continue;
   var pair=line.Split(new[]{'='},2);
   if(pair.Length!=2||!Data.Clean(pair[0].Trim())||!Data.Parts(pair[1]).Any())throw new Exception("Проверьте правило «"+line+"». Формат — Папка = слово, слово");
   rules.Add(new KeyValuePair<string,string[]>(pair[0].Trim(),Data.Parts(pair[1]).ToArray()));
  }
 }
 public static string Url(string path){
  using(var r=new StreamReader(path,Encoding.Default,true)){
   for(int i=0;i<80;i++){var line=r.ReadLine();if(line==null)break;if(line.StartsWith("URL=",StringComparison.OrdinalIgnoreCase))return line.Substring(4).Trim();}
  }return "";
 }
 internal static bool Address(string address,out Uri uri){
  uri=null;
  if(String.IsNullOrWhiteSpace(address)||address.Any(Char.IsControl)||
     !Uri.TryCreate(address,UriKind.Absolute,out uri)||!uri.IsWellFormedOriginalString())return false;
  if(uri.Scheme=="http"||uri.Scheme=="https"||uri.Scheme=="ftp")return uri.Host.Length>0;
  return address.IndexOf(':')<address.Length-1;
 }
 // WScript.Shell can silently open arbitrary bytes as an empty shortcut.
 // Check the Shell Link header before COM, but allow a virtual target with an ID list.
 static readonly byte[] signature={76,0,0,0,1,20,2,0,0,0,0,0,192,0,0,0,0,0,0,70};
 static bool Header(string path,out bool virtualTarget){
  virtualTarget=false;
  using(var stream=File.OpenRead(path))using(var bin=new BinaryReader(stream)){
   if(stream.Length<80||!bin.ReadBytes(20).SequenceEqual(signature))return false;
   uint flags=bin.ReadUInt32();
   if((flags&1)!=0){
    stream.Position=76;int len=bin.ReadUInt16();
    if(len<2||stream.Position+len>stream.Length)return false;
    int end=78+len;
    while(stream.Position+2<=end){
     int size=bin.ReadUInt16();
     if(size==0)return stream.Position==end;
     if(size<2||stream.Position+size-2>end)return false;
     virtualTarget=true;stream.Position+=size-2;
    }
    return false;
   }
   return true;
  }
 }
 static bool Matches(string text,string word){
  // Match the executable's full base name for short, ambiguous stock rules.
  if(!Data.CI.Equals(word,"opera")&&!Data.CI.Equals(word,"code.exe")&&!Data.CI.Equals(word,"brave"))return text.IndexOf(word,StringComparison.OrdinalIgnoreCase)>=0;
  int i=0;
  while((i=text.IndexOf(word,i,StringComparison.OrdinalIgnoreCase))>=0){
   int end=i+word.Length;
   if((i==0||!Char.IsLetterOrDigit(text[i-1]))&&(end==text.Length||!Char.IsLetterOrDigit(text[end])))return true;
   i=end;
  }
  return false;
 }
 public Entry Load(string path){
  var f=new FileInfo(path);var e=new Entry{PathName=path,Name=f.Name,Target=path,Created=f.CreationTime,Modified=f.LastWriteTime,Shortcut=Data.Link(path)};
  if(Directory.Exists(path)){var di=new DirectoryInfo(path);e.Created=di.CreationTime;e.Modified=di.LastWriteTime;e.Shortcut=false;}
  e.When=settings.Date==0?e.Created:e.Modified;
  e.Common=Data.Under(path,Data.Shared)||Data.Under(path,Data.AllStart);
  bool url=Data.CI.Equals(f.Extension,".url");
  if(e.Shortcut){
   e.Name=Path.GetFileNameWithoutExtension(path);e.Target="";
   try{
    bool virtualTarget=false;Uri address;
    if(url)e.Target=Url(path);
    else if(!Header(path,out virtualTarget))e.Broken=true;
    else{
     if(shell==null)shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
     object link=Links.Open(shell,path);
     try{e.Target=Environment.ExpandEnvironmentVariables(Links.Get(link,"TargetPath"));e.Args=Links.Get(link,"Arguments");}
     finally{Marshal.FinalReleaseComObject(link);}
    }
    if(!e.Broken)e.Broken=url?!Address(e.Target,out address):String.IsNullOrWhiteSpace(e.Target)?!virtualTarget:e.Target.Length>2&&e.Target[1]==':'&&!File.Exists(e.Target)&&!Directory.Exists(e.Target);
   }catch{e.Broken=true;}
  }
  var test=e.Name+" "+e.Target+" "+e.Args;
  e.Excluded=Data.Has(test,Data.Parts(settings.Exclude));
  string category=null;
  foreach(var rule in rules){
   foreach(string word in rule.Value)if(Matches(test,word)){category=rule.Key;break;}
   if(category!=null)break;
  }
  e.Category=category??(url?"Сайты":e.Target.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)?"Программы":e.Target.Length==0?"Системные":e.Target.StartsWith(@"\\")?"Сетевые":Directory.Exists(e.Target)?"Папки":"Файлы");
  e.Status=e.Excluded?"Исключение":e.Broken?"Нет доступа":e.Common?"Общий":"Личный";
  e.Glyph="\uECAA";e.Ink="#5A53C8";e.Tint="#EFEEFF";
  switch(e.Category){
   case "Игры":case "Игровые клиенты":e.Glyph="\uE7FC";e.Ink="#A04FC1";e.Tint="#F8ECFC";break;
   case "Общение":e.Glyph="\uE8BD";e.Ink="#078770";e.Tint="#E1F7F1";break;
   case "Сайты":case "Браузеры":e.Glyph="\uE774";e.Ink="#1D71C9";e.Tint="#E7F2FF";break;
   case "Папки":e.Glyph="\uE8B7";e.Ink="#AC6B08";e.Tint="#FFF4D9";break;
   case "Файлы":case "Работа":e.Glyph="\uE8A5";e.Ink="#2474B8";e.Tint="#E8F5FF";break;
   case "Творчество":case "Мультимедиа":e.Glyph="\uE768";e.Ink="#C64B6E";e.Tint="#FFEAF1";break;
   case "Разработка":e.Glyph="\uE943";break;
   case "Утилиты":case "Системные":e.Glyph="\uE713";break;
  }
  return e;
 }
 static readonly string[] Noise={"unins","uninstall","удалени","удалить","setup","install.exe","updater","crashpad","crashreport","helper.exe","vcredist","redist","repair.exe"};
 public IEnumerable<string> Files(string root,bool deep,bool pc){
  Token.ThrowIfCancellationRequested();
  if(String.IsNullOrEmpty(root)||!Directory.Exists(root)){Skip++;yield break;}
  var stack=new Stack<string>(); stack.Push(root);
  while(stack.Count>0){
   Token.ThrowIfCancellationRequested();
   string dir=stack.Pop();string[] files;
   try{files=Directory.GetFiles(dir);}catch{Skip++;continue;}
   foreach(var p in files){Token.ThrowIfCancellationRequested();yield return p;}
   Token.ThrowIfCancellationRequested();
   if(!deep)continue;
   string[] children;
   try{children=Directory.GetDirectories(dir);}catch{Skip++;continue;}
   foreach(string child in children){
    Token.ThrowIfCancellationRequested();
    if(pc&&(Data.CI.Equals(child,Environment.GetFolderPath(Environment.SpecialFolder.Windows))||Data.CI.Equals(Path.GetFileName(child),"$Recycle.Bin")||Data.CI.Equals(child,Data.Home)))continue;
    try{if((File.GetAttributes(child)&(FileAttributes.ReparsePoint|FileAttributes.System))==0)stack.Push(child);}catch{Skip++;}
   }
  }
  Token.ThrowIfCancellationRequested();
 }
 internal static bool Matches(string name,string[] phrases){
  return phrases.Length==0||phrases.Any(q=>name.IndexOf(q,StringComparison.OrdinalIgnoreCase)>=0);
 }
 public List<Entry> Scan(int page,string folder,string query,bool programs){
  Token.ThrowIfCancellationRequested();
  var phrases=(query??"").Split(';').Select(q=>q.Trim()).Where(q=>q.Length>0).ToArray();
  var desk=new List<Entry>();var rows=new List<Entry>();
  var seen=new HashSet<string>(Data.CI);var known=new HashSet<string>(StringComparer.Ordinal);
  if(page==0||page==2)foreach(string dir in new[]{Data.Desktop,Data.Shared}){
   foreach(var path in Files(dir,page!=0,false).Where(Data.Link)){
    try{var e=Load(path);if(page==2&&!e.Broken)known.Add(e.Key);if(page==0&&(!e.Common||settings.IncludeCommon))desk.Add(e);}
    catch{Skip++;}
   }
  }
  if(page==0)rows=desk;
  else{
   bool menu=page!=2||folder=="@start";
   var roots=menu?new[]{Data.Start,Data.AllStart}:folder=="@pc"?DriveInfo.GetDrives().Where(d=>d.DriveType==DriveType.Fixed&&d.IsReady).Select(d=>d.RootDirectory.FullName).ToArray():new[]{folder};
   foreach(var dir in roots){
    if(menu&&Data.CI.Equals(dir,Data.AllStart)&&!settings.IncludeCommon)continue;
    foreach(var p in Files(dir,menu||settings.Subfolders,!menu)){
     var name=Path.GetFileName(p);
     if(menu&&!Data.Link(p)||!menu&&programs&&!p.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)||!menu&&!Matches(name,phrases))continue;
     if(page==3&&!p.EndsWith(".lnk",StringComparison.OrdinalIgnoreCase))continue;
     if(page==2&&programs&&settings.HideTools&&Data.Has(name,Noise))continue;
     if(!seen.Add(p))continue;
     try{
      var e=Load(p);
      e.Missing=!(known.Contains(e.Key)||Data.CI.Equals(Path.GetDirectoryName(p),Data.Desktop)||Data.CI.Equals(Path.GetDirectoryName(p),Data.Shared));
      if(page==2)e.Status=e.Excluded?"Исключение":e.Broken?"Нет доступа":e.Missing?"Нет ярлыка":"Уже есть";
      rows.Add(e);
      if(rows.Count>=5000){Limited=true;break;}
     }catch{Skip++;}
    }
    if(Limited)break;
   }
  }
  foreach(var group in rows.Where(x=>x.Target!=""&&!x.Broken).GroupBy(x=>x.Key,StringComparer.Ordinal).Where(g=>g.Count()>1))
   foreach(var e in group){e.Duplicate=true;if(page!=2&&!e.Excluded)e.Status=e.Common?"Повтор · общий":"Повтор";}
  Token.ThrowIfCancellationRequested();
  return rows;
 }
 public void Dispose(){if(shell!=null)Marshal.FinalReleaseComObject(shell);}
}
