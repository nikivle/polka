using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Net;
using System.Reflection;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Threading;
using System.Web.Script.Serialization;

// Only installation artifacts from this repository are accepted. No URLs from
// release notes or settings are opened by the downloader.
sealed class PolkaRelease {
 internal const string Api="https://api.github.com/repos/nikivle/polka/releases/latest";
 internal const string Root="https://github.com/nikivle/polka/releases/download/";
 internal const int MaxSize=16*1024*1024;
 // GitHub Actions stamps release builds before compilation.
 internal const int BuildNumber=0;
 internal string Tag,Hash,Exe,Checksums;
 internal Version Version;
 internal int Size;
 public sealed class Asset {
  public string name {get;set;}
  public string browser_download_url {get;set;}
  public string digest {get;set;}
  public int size {get;set;}
 }
 public sealed class Metadata {
  public string tag_name {get;set;}
  public bool? draft {get;set;}
  public bool? prerelease {get;set;}
  public Asset[] assets {get;set;}
 }
 internal static Version Current {
  get{var v=typeof(PolkaRelease).Assembly.GetName().Version;return new Version(v.Major,v.Minor,v.Build,BuildNumber);}
 }
 internal static string Display(Version v){
  return v.ToString(3)+(v.Revision>0?" · сборка "+v.Revision:"");
 }
 internal static Version ParseVersion(string tag){
  var m=Regex.Match(tag??"",@"\Av(0|[1-9][0-9]{0,4})\.(0|[1-9][0-9]{0,4})\.(0|[1-9][0-9]{0,4})(?:\+build\.([1-9][0-9]{0,8}))?\z");
  if(!m.Success)throw new InvalidDataException("Неизвестный формат версии на GitHub.");
  return new Version(int.Parse(m.Groups[1].Value),int.Parse(m.Groups[2].Value),int.Parse(m.Groups[3].Value),m.Groups[4].Success?int.Parse(m.Groups[4].Value):0);
 }
 static Asset Find(Metadata info,string file,int limit){
  var list=(info.assets??new Asset[0]).Where(a=>a!=null&&a.name==file).ToArray();
  if(list.Length!=1||list[0].size<1||list[0].size>limit)
   throw new InvalidDataException("В релизе нет подходящего файла "+file+".");
  var url=Root+info.tag_name+"/"+file;
  if(list[0].browser_download_url!=url&&list[0].browser_download_url!=url.Replace("+","%2B"))
   throw new InvalidDataException("Неожиданный адрес файла релиза.");
  return list[0];
 }
 internal static PolkaRelease Parse(string json,Version installed){
  var info=new JavaScriptSerializer{MaxJsonLength=1024*1024}.Deserialize<Metadata>(json);
  if(info==null||info.draft!=false||info.prerelease!=false)throw new InvalidDataException("Нет стабильного релиза.");
  var version=ParseVersion(info.tag_name);
  if(version<=installed)return null;
  var exe=Find(info,"Polka.exe",MaxSize);
  var sums=Find(info,"SHA256SUMS.txt",65536);
  if(!Regex.IsMatch(exe.digest??"",@"\Asha256:[a-fA-F0-9]{64}\z"))
   throw new InvalidDataException("GitHub не предоставил SHA-256 для программы.");
  return new PolkaRelease{Tag=info.tag_name,Version=version,Exe=exe.browser_download_url,Size=exe.size,Hash=exe.digest.Substring(7).ToLowerInvariant(),Checksums=sums.browser_download_url};
 }
 internal static bool Trusted(Uri u){
  return u.IsAbsoluteUri&&u.Scheme=="https"&&u.IsDefaultPort&&u.UserInfo==""&&
   (u.Host=="github.com"||u.Host=="api.github.com"||u.Host=="release-assets.githubusercontent.com"||u.Host=="objects.githubusercontent.com");
 }
 static byte[] Fetch(string address,int limit,CancellationToken stop){
  var u=new Uri(address);
  // .NET Framework applications compiled with the legacy csc can default to TLS 1.0.
  ServicePointManager.SecurityProtocol=(SecurityProtocolType)3072;
  for(int hop=0;hop<5&&Trusted(u);hop++){
   stop.ThrowIfCancellationRequested();
   var request=(HttpWebRequest)WebRequest.Create(u);
   request.UserAgent="Polka-Windows/"+Current.ToString(3);
   request.AllowAutoRedirect=false;request.Timeout=15000;request.ReadWriteTimeout=15000;
   request.KeepAlive=false;
   using(stop.Register(request.Abort))
   using(var response=(HttpWebResponse)request.GetResponse()){
    if((int)response.StatusCode>=300&&(int)response.StatusCode<400){
     u=new Uri(u,response.Headers["Location"]);continue;
    }
    if(response.StatusCode!=HttpStatusCode.OK||response.ContentLength>limit)throw new InvalidDataException("Некорректный ответ GitHub.");
    using(var source=response.GetResponseStream())using(var output=new MemoryStream()){
     var buf=new byte[32768];int n;
     while((n=source.Read(buf,0,buf.Length))!=0){
      stop.ThrowIfCancellationRequested();
      if(output.Length+n>limit)throw new InvalidDataException("Файл обновления слишком большой.");
      output.Write(buf,0,n);
     }
     return output.ToArray();
    }
   }
  }
  throw new InvalidDataException("Загрузка остановлена из-за перенаправления.");
 }
 internal static PolkaRelease Latest(CancellationToken stop,Version installed=null){
  return Parse(Encoding.UTF8.GetString(Fetch(Api,1024*1024,stop)),installed??Current);
 }
 internal static string Digest(byte[] bytes){
  using(var hash=SHA256.Create())return BitConverter.ToString(hash.ComputeHash(bytes)).Replace("-","").ToLowerInvariant();
 }
 internal void Verify(string text,byte[] bytes){
  var rows=text.Split('\n').Select(row=>row.TrimEnd('\r')).Where(row=>Regex.IsMatch(row,@"[ \t]\*?Polka\.exe\z",RegexOptions.IgnoreCase)).ToArray();
  if(rows.Length!=1||!Regex.IsMatch(rows[0],@"\A"+Hash+@"[ \t]+\*?Polka\.exe\z",RegexOptions.IgnoreCase)||bytes.Length!=Size||Digest(bytes)!=Hash)
   throw new InvalidDataException("Контрольная сумма или размер Polka.exe не совпадают. Установка отменена.");
 }
 internal byte[] Download(CancellationToken stop){
  var sums=Encoding.UTF8.GetString(Fetch(Checksums,65536,stop));
  var bytes=Fetch(Exe,Size,stop);
  Verify(sums,bytes);
  return bytes;
 }
}

// The verified new executable runs once from a private staging directory.
// It resolves the destination from the still-running parent, never a path argument.
static class PolkaInstall {
 internal static string Folder {get{return Path.Combine(Data.Home,"Updates");}}
 internal static string Self {get{return typeof(PolkaInstall).Assembly.Location;}}
 static string Name(string id){return @"Local\Polka.Update."+id;}
 internal static void Validate(string file,Version version){
  var assembly=AssemblyName.GetAssemblyName(file);
  if(assembly.Name!="Polka"||assembly.Version.ToString(3)!=version.ToString(3)||FileVersionInfo.GetVersionInfo(file).FileDescription!="Полка")
   throw new InvalidDataException("Не удалось подтвердить версию Polka.exe.");
 }
 static Process Start(string file,string args){
  return Process.Start(new ProcessStartInfo(file,args){UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(file)});
 }
 internal static void Report(string status){
  try{Directory.CreateDirectory(Folder);File.WriteAllText(Path.Combine(Folder,"status.txt"),status);}catch{}
 }
 internal static string ReadReport(){
  try{
   var file=Path.Combine(Folder,"status.txt");
   if(File.Exists(file)){var msg=File.ReadAllText(file);File.Delete(file);return msg;}
  }catch{}
  return null;
 }
 internal static void Clean(){
  try{
   if(!Directory.Exists(Folder))return;
   foreach(var path in Directory.GetDirectories(Folder)){
    Guid id;
    if(!Guid.TryParseExact(Path.GetFileName(path),"N",out id)||(File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)continue;
    var file=Path.Combine(path,"Polka.exe");
    if(File.Exists(file)&&File.GetLastWriteTimeUtc(file)>DateTime.UtcNow.AddMinutes(-5))continue;
    try{File.Delete(file);Directory.Delete(path);}catch(IOException){}catch(UnauthorizedAccessException){}
   }
  }catch(IOException){}catch(UnauthorizedAccessException){}
 }
 // Called after the WPF dispatcher and the frame overlay have stopped.
 internal static void HandOff(PolkaRelease release,byte[] content,bool restart){
  string id=Guid.NewGuid().ToString("N");
  var dir=Directory.CreateDirectory(Path.Combine(Folder,id)).FullName;
  var file=Path.Combine(dir,"Polka.exe");
  using(var output=new FileStream(file,FileMode.CreateNew,FileAccess.Write,FileShare.None))output.Write(content,0,content.Length);
  using(var guard=File.OpenRead(file)){
   if(PolkaRelease.Digest(File.ReadAllBytes(file))!=release.Hash)throw new InvalidDataException("Ошибка проверки загруженного файла.");
   Validate(file,release.Version);
   using(var ready=new EventWaitHandle(false,EventResetMode.ManualReset,Name(id)))
   using(var self=Process.GetCurrentProcess())
   using(var helper=Start(file,"--apply-update "+self.Id+" "+id+" "+(restart?"open":"close")+" "+release.Hash+" "+release.Tag)){
    for(int i=0;i<150;i++){
     if(ready.WaitOne(100))return;
     if(helper.HasExited)break;
    }
    throw new InvalidOperationException("Не удалось подготовить установку. Прежняя версия осталась на месте.");
   }
  }
 }
 internal static void CheckSettings(){
  if(!File.Exists(Data.Config))return;
  var settings=Data.Read<Settings>(Data.Config);
  using(new Scanner(settings,CancellationToken.None)){}
  if(settings.Frames==null||settings.Frames.Cells==null||settings.Assigned==null)throw new InvalidDataException("Не удалось прочитать сохранённую раскладку.");
 }
 internal static int Probe(){
  try{
   CheckSettings();
   var app=new System.Windows.Application();
   var ui=new App{testing=true};ui.Init();
   ui.w.Measure(new System.Windows.Size(1160,784));
   ui.w.Close();app.Shutdown();return 0;
  }catch{return 1;}
 }
 static bool TestStart(string target){
  using(var test=Start(target,"--verify-update")){
   if(!test.WaitForExit(25000)){if(!test.HasExited)test.Kill();test.WaitForExit(3000);return false;}
   return test.ExitCode==0;
  }
 }
 internal static void Replace(string target,string source,string expected,string backup,Func<string,bool> probe){
  // Both transient files are on the target volume, even for portable installs.
  var dest=Path.GetDirectoryName(backup);
  var parent=Data.CI.Equals(Path.GetPathRoot(dest),Path.GetPathRoot(target))?dest:Path.GetDirectoryName(target);
  string tmp=Path.Combine(parent,"Polka-"+Guid.NewGuid().ToString("N")+".tmp");
  string old=tmp+".bak";
  try{
   File.Copy(source,tmp);
   if(PolkaRelease.Digest(File.ReadAllBytes(tmp))!=expected)throw new InvalidDataException("Ошибка контрольной суммы.");
   File.Replace(tmp,target,old);
   try{
    if(PolkaRelease.Digest(File.ReadAllBytes(target))!=expected||!probe(target))
     throw new InvalidOperationException("Новая версия не прошла проверку запуска.");
    File.Copy(old,backup,true);
   }catch{
    File.Replace(old,target,null);
    throw;
   }
   try{File.Delete(old);}catch(IOException){}catch(UnauthorizedAccessException){}
  }finally{if(File.Exists(tmp))File.Delete(tmp);}
 }
 internal static int Apply(string[] args){
  bool accepted=false,restart=false;
  string target=null,original=null;
  try{
   Guid key;int pid;
   if(args.Length!=6||!int.TryParse(args[1],out pid)||!Guid.TryParseExact(args[2],"N",out key)
     ||!Data.CI.Equals(Self,Path.Combine(Folder,key.ToString("N"),"Polka.exe")))return 2;
   restart=args[3]=="open";
   var version=PolkaRelease.ParseVersion(args[5]);
   if(version.ToString(3)!=PolkaRelease.Current.ToString(3)||version>PolkaRelease.Current||PolkaRelease.Digest(File.ReadAllBytes(Self))!=args[4])return 2;
   using(var ready=EventWaitHandle.OpenExisting(Name(args[2])))
   using(var parent=Process.GetProcessById(pid)){
    target=parent.MainModule.FileName;
    if(!Data.CI.Equals(Path.GetExtension(target),".exe")||Data.CI.Equals(target,Self)
      ||(File.GetAttributes(target)&(FileAttributes.ReparsePoint|FileAttributes.ReadOnly))!=0)return 2;
    var v=AssemblyName.GetAssemblyName(target).Version;
    Validate(target,v);
    if(v>version)return 2;
    original=PolkaRelease.Digest(File.ReadAllBytes(target));
    CheckSettings();
    if(File.Exists(Data.Config))File.Copy(Data.Config,Path.Combine(Folder,"previous-settings.xml"),true);
    ready.Set();
    if(!parent.WaitForExit(30000))return 3;
   }
   bool exclusive;
   using(var installation=new Mutex(true,@"Local\PolkaDesktop_105",out exclusive)){
    if(!exclusive){Report("Обновление отложено. Программа была открыта повторно.");return 3;}
    accepted=true;
    if(PolkaRelease.Digest(File.ReadAllBytes(target))!=original)throw new IOException("Программа была заменена другим процессом.");
    Replace(target,Self,args[4],Path.Combine(Folder,"previous.exe.bak"),TestStart);
    Report("Установлена версия "+PolkaRelease.Display(PolkaRelease.Current)+".");
   }
   if(restart)Start(target,"").Dispose();
   return 0;
  }catch(Exception e){
   if(accepted){
    Report("Не удалось завершить обновление. "+e.Message);
    try{if(restart&&PolkaRelease.Digest(File.ReadAllBytes(target))==original)Start(target,"").Dispose();}catch{}
   }
   return 1;
  }
 }
}

partial class App {
 PolkaRelease offer;
 byte[] package;
 CancellationTokenSource checking;
 bool restartForUpdate,closed;
 System.Windows.Threading.DispatcherTimer updateTimer;
 void InitUpdates(){
  K("AutomaticUpdates").IsChecked=s.AutomaticUpdates;
  L("CurrentVersion").Text="Версия "+PolkaRelease.Display(PolkaRelease.Current);
  L("UpdateStatus").Text=testing?UpdateHint():PolkaInstall.ReadReport()??UpdateHint();
  B("CheckUpdates").Click+=delegate{CheckForUpdates(false);};
  B("GetUpdate").Click+=delegate{
   if(package==null){CheckForUpdates(true);return;}
   if(page==5&&SettingsEdited()){
    L("UpdateStatus").Text="Сохраните изменения настроек перед перезапуском.";return;
   }
   if(busy||testing||!w.IsEnabled)return;
   restartForUpdate=true;w.Close();
  };
  updateTimer=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromDays(1)};
  updateTimer.Tick+=delegate{CheckForUpdates(false);};
  K("AutomaticUpdates").Click+=delegate{
   bool was=s.AutomaticUpdates;
   s.AutomaticUpdates=K("AutomaticUpdates").IsChecked==true;
   try{Persist();}
   catch(Exception e){s.AutomaticUpdates=was;K("AutomaticUpdates").IsChecked=was;Alert(e.Message);return;}
   updateTimer.Stop();
   if(checking!=null){var previous=checking;checking=null;previous.Cancel();}
   package=null;offer=null;
   UpdateControls(UpdateHint());
   if(!testing&&s.AutomaticUpdates){updateTimer.Start();CheckForUpdates(false);}
  };
  w.Loaded+=delegate{
   if(testing)return;
   PolkaInstall.Clean();
   if(s.AutomaticUpdates){updateTimer.Start();CheckForUpdates(false);}
  };
  w.Closed+=delegate{
   closed=true;updateTimer.Stop();
   if(checking!=null)checking.Cancel();
  };
 }
 bool SettingsEdited(){
  return K("Eco").IsChecked!=s.Eco||K("AutoDesk").IsChecked!=s.AutoDesk||K("AutoStart").IsChecked!=s.AutoStart||
   K("Common").IsChecked!=s.IncludeCommon||K("Deep").IsChecked!=s.Subfolders||K("HideTools").IsChecked!=s.HideTools||
   C("Date").SelectedIndex!=s.Date||TBox("Rules").Text.Replace("\r","")!=s.Rules.Replace("\r","")||TBox("Exclude").Text!=s.Exclude;
 }
 string UpdateHint(){
  return s.AutomaticUpdates?"При запуске и раз в сутки. Установка при закрытии.":"Проверка вручную. Автообновление выключено.";
 }
 void UpdateControls(string status){
  L("UpdateStatus").Text=status;
  B("CheckUpdates").IsEnabled=checking==null;
  Show("GetUpdate",offer!=null);
  B("GetUpdate").IsEnabled=checking==null;
  B("GetUpdate").Content=package==null?"Скачать":"Обновить и перезапустить";
 }
 void CheckForUpdates(bool download){
  if(testing||closed||checking!=null)return;
  var cancel=checking=new CancellationTokenSource();
  var token=cancel.Token;
  var previous=offer;
  bool automatic=s.AutomaticUpdates;
  UpdateControls(download?"Загрузка и проверка программы…":"Проверяю стабильный релиз на GitHub…");
  var worker=new Thread(new ThreadStart(delegate{
   PolkaRelease found=null;byte[] data=null;string error=null;
   try{
    found=download?previous:PolkaRelease.Latest(token);
    if(found!=null&&(automatic||download))data=found.Download(token);
   }catch(WebException){error="GitHub недоступен. Проверьте подключение и повторите позже.";}
   catch(InvalidDataException ex){error=ex.Message;}
   catch(Exception){error="Не удалось проверить обновление. Повторите позже.";}
   // The UI owns the cancellation source until the completion callback.
   if(token.IsCancellationRequested||w.Dispatcher.HasShutdownStarted){cancel.Dispose();return;}
   w.Dispatcher.BeginInvoke(new Action(delegate{
    if(closed||checking!=cancel){cancel.Dispose();return;}
    checking=null;cancel.Dispose();
    if(error!=null){
     if(automatic){package=null;offer=null;}
     UpdateControls(error);return;
    }
    offer=found;package=data;
    UpdateControls(found==null?"Установлена последняя версия. Проверено в "+DateTime.Now.ToString("HH:mm")+"."
     :data==null?"Доступна версия "+PolkaRelease.Display(found.Version)+"."
     :"Версия "+PolkaRelease.Display(found.Version)+" проверена. "+(automatic?"Установится при закрытии.":"Можно перезапустить программу."));
   }));
  }));
  worker.IsBackground=true;worker.Start();
 }
 void FinishUpdates(){
  if(package==null||offer==null||(!restartForUpdate&&!s.AutomaticUpdates))return;
  try{
   // Capture all visible icons, including those outside the current selection.
   // Never force a saved layout onto Explorer during an update.
   Actions.Snapshot(null);
   PolkaInstall.HandOff(offer,package,restartForUpdate);
  }
  catch(Exception e){
   PolkaInstall.Report("Обновление не установлено. "+e.Message);
   if(restartForUpdate)System.Windows.MessageBox.Show("Обновление не установлено. "+e.Message,"Полка");
  }
 }
}
