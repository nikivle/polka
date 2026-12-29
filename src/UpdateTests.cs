using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

class UpdateTests {
 static int tested;
 static void Check(bool pass,string label){
  if(!pass)throw new Exception("FAIL "+label);
  tested++;Console.WriteLine("OK "+label);
 }
 static void Reject(Action a,string label){
  try{a();}catch(InvalidDataException){Check(true,label);return;}
  throw new Exception("FAIL "+label);
 }
 static string Fake(string tag,byte[] bytes){
  var root=PolkaRelease.Root+tag+"/";
  var data=new PolkaRelease.Metadata{
   tag_name=tag,prerelease=false,draft=false,assets=new[]{
   new PolkaRelease.Asset{name="Polka.exe",size=bytes.Length,browser_download_url=root+"Polka.exe",digest="sha256:"+PolkaRelease.Digest(bytes)},
   new PolkaRelease.Asset{name="SHA256SUMS.txt",size=89,browser_download_url=root+"SHA256SUMS.txt"}}};
  return new JavaScriptSerializer().Serialize(data);
 }
 static void Run(){
  Data.Home=Directory.CreateDirectory(Path.Combine("test-data",Guid.NewGuid().ToString("N"))).FullName;
  var old=new Version(1,7,0,2);
  var bytes=Encoding.ASCII.GetBytes("demo release");
  var json=Fake("v1.7.0+build.3",bytes);
  var r=PolkaRelease.Parse(json,old);
  Check(PolkaRelease.Parse(Fake("v2.0.0",bytes),new Version(1,9,9,99)).Version.Major==2,"accept major upgrade");
  Check(PolkaRelease.Parse(Fake("v1.9.9",bytes),new Version(2,0,0,0))==null,"block major downgrade");
  Check(r.Version.Revision==3,"incremental release");
  Check(PolkaRelease.Parse(json,r.Version)==null,"ignore same build");
  Check(PolkaRelease.Parse(Fake("v1.7.0",bytes),old)==null,"ignore base build");
  Check(PolkaRelease.Parse(Fake("v1.6.9+build.999",bytes),old)==null,"prevent downgrade");
  Check(PolkaRelease.Parse(Fake("v1.10.0",bytes),old)!=null,"numeric version sorting");
  Reject(()=>PolkaRelease.ParseVersion("v1.7.1-rc1"),"reject preview tag");
  Reject(()=>PolkaRelease.ParseVersion("v1.7.1/../other"),"reject malformed tag");
  Reject(()=>PolkaRelease.Parse(json.Replace("false","true"),old),"reject draft or prerelease");
  Reject(()=>PolkaRelease.Parse(json.Replace("/nikivle/","/other/"),old),"reject foreign repo");
  Reject(()=>PolkaRelease.Parse(json.Replace("sha256:","sha1:"),old),"require asset digest");
  Reject(()=>PolkaRelease.Parse(json.Replace("SHA256SUMS.txt","x"),old),"require checksum asset");
  Check(!PolkaRelease.Trusted(new Uri("http://github.com"))&&!PolkaRelease.Trusted(new Uri("https://github.com.example.com"))&&!PolkaRelease.Trusted(new Uri("https://other@github.com")),"restrict redirects");
  var manifest=r.Hash+"  Polka.exe\r\n";
  r.Verify(manifest,bytes);Check(true,"verify digest, file length and checksums");
  Reject(()=>r.Verify(manifest+manifest,bytes),"ambiguous checksums");
  Reject(()=>r.Verify(manifest.Replace(r.Hash,new string('0',64)),bytes),"disagreeing checksums");
  Reject(()=>r.Verify(manifest,bytes.Skip(1).ToArray()),"truncated file");
  var bad=(byte[])bytes.Clone();bad[1]++;
  Reject(()=>r.Verify(manifest,bad),"corrupt file");
  var target=Path.Combine(Data.Home,"Portable copy.exe");
  var source=Path.Combine(Data.Home,"new.tmp");
  var backup=Path.Combine(Data.Home,"previous.exe.bak");
  File.WriteAllText(target,"before");File.WriteAllBytes(source,bytes);
  var s=new Settings{AutomaticUpdates=true,Variant=5,Look=new ThemePrefs{Mode=2},Frames=new FramePrefs{Separate=true}};
  s.Frames.Cells.Add(new SavedCell{Path="test",Profile="A",Group="Music",Position=new XY{X=31,Y=71}});
  s.Frames.DarkStyles.Add(new FrameStyle{Group="Music",Fill=51});
  s.Assigned.Add(new Assignment{Path="test",Group="Music"});
  s.Workspaces.Add(new Workspace{Name="Saved",Screen="A",Layout=s.Frames.Cells});
  s.PinnedIcons.Add("test");s.GroupNames.Add("Work");s.Favourites.Add(new Favourite{Path="test"});
  s.Displays.Add(new DisplayRule{Group="Work",Device="Monitor"});
  Data.Save(s,Data.Config);
  var settings=File.ReadAllBytes(Data.Config);
  try{PolkaInstall.Replace(target,source,r.Hash,backup,p=>false);}catch(InvalidOperationException){}
  Check(File.ReadAllText(target)=="before","restore after failed probe");
  Reject(()=>PolkaInstall.Replace(target,source,"bad",backup,p=>true),"verify again before replacement");
  Check(File.ReadAllText(target)=="before","preserve target on verification failure");
  PolkaInstall.Replace(target,source,r.Hash,backup,p=>File.ReadAllBytes(p).SequenceEqual(bytes));
  Check(File.ReadAllText(backup)=="before"&&File.ReadAllBytes(target).SequenceEqual(bytes),"atomic swap with backup");
  PolkaInstall.CheckSettings();var after=Data.Read<Settings>(Data.Config);
  Check(after.Workspaces.Single().Layout.Single().Position.Y==71&&after.PinnedIcons.Single()=="test"&&after.GroupNames.Single()=="Work"&&after.Favourites.Count==1&&after.Displays.Count==1,"preserve saved desktops and preferences");
  Check(settings.SequenceEqual(File.ReadAllBytes(Data.Config))&&after.AutomaticUpdates&&after.Assigned.Count==1&&after.Variant==5&&after.Look.Mode==2&&after.Frames.DarkStyles[0].Fill==51&&after.Frames.Cells[0].Position.Y==71,"settings, profiles and saved positions preserved");
  File.WriteAllText(Data.Config,"<Settings><Variant>4</Variant></Settings>");
  Check(!Data.Read<Settings>(Data.Config).AutomaticUpdates,"manual mode for existing installations");
  Check(PolkaInstall.Apply(new[]{"--apply-update","42","bogus"})!=0,"ignore invalid installer command");
 }
 [STAThread] static int Main(string[] args){
  try{
   Run();
   if(args.Length==1&&args[0]=="--live"){
    var found=PolkaRelease.Latest(CancellationToken.None,new Version(0,0,0,0));
    var file=found.Download(CancellationToken.None);
    var path=Path.Combine(Data.Home,"Polka.exe");File.WriteAllBytes(path,file);PolkaInstall.Validate(path,found.Version);
    Check(true,"live GitHub release "+found.Tag+" "+found.Hash);
   }
   Console.WriteLine("OK="+tested+" FAIL=0");return 0;
  }catch(Exception e){Console.WriteLine(e);return 1;}
 }
}
