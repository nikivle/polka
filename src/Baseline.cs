using System;
using System.Linq;
using System.IO;
using System.Text;
using System.Security.Cryptography;
using System.Threading;
using System.Collections.Generic;
using System.Diagnostics;
class Baseline{
 [System.Runtime.InteropServices.DllImport("user32.dll")]static extern bool SetProcessDPIAware();
 static string H(string text){using(var sha=SHA256.Create())return Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(text)));}
 [STAThread]static void Main(string[] args){
 SetProcessDPIAware();Console.OutputEncoding=Encoding.UTF8;
 var s=new Settings();using(var d=new DesktopView()){
 if(d.ListHandle==IntPtr.Zero)throw new InvalidOperationException("Desktop icon window unavailable");
 Console.WriteLine("Desktop icon window found");
 var items=new List<Entry>();Smart.Inventory(items,d,s);Smart.Classify(items,s,true);
 Console.WriteLine("visible "+d.Points.Count+" scanned "+items.Count+" shortcuts "+items.Count(e=>e.Shortcut)+" groups "+items.GroupBy(e=>e.Category).Count()+" auto "+d.Auto);
 var sig=H(DesktopFrames.Fingerprint(new GridLayout(d)));
 var names=H(String.Join("\n",d.Points.Keys.OrderBy(k=>k)));
 var storage=H(Directory.Exists(Data.Home)?String.Join("\n",Directory.GetFiles(Data.Home,"*",SearchOption.AllDirectories).OrderBy(k=>k).Select(k=>k+new FileInfo(k).LastWriteTimeUtc.Ticks+new FileInfo(k).Length)):"");
 var f="control.txt";if(args.Length==0)File.WriteAllLines(f,new[]{sig,names,storage});else{var a=File.ReadAllLines(f); Console.WriteLine("positions="+(a[0]==sig)+" paths="+(a[1]==names)+" settings+history="+(a[2]==storage));
 if(a[0]!=sig||a[1]!=names||a[2]!=storage)Environment.ExitCode=1;}
 if(args.Length>0)return;
 var g=new GridLayout(d);Console.WriteLine("area "+g.Area+" step "+g.Step);
 var sets=new HashSet<string>();int success=0;
 for(int preset=0;preset<12;preset++)for(int space=0;space<=2;space++){
  if(!Board.Plan(g,items,new Settings{Space=space},preset))continue;
  if(items.Select(e=>e.NewPoint).Distinct().Count()!=items.Count||items.Any(e=>!g.Area.Contains(e.NewPoint.X,e.NewPoint.Y)))throw new Exception("collision");
  success++;sets.Add(H(String.Join("|",items.Select(e=>e.NewPoint.ToString()))));
 }
 Console.WriteLine("valid smart profiles="+success+"/36; distinct="+sets.Count);
 foreach(var size in new[]{new[]{1366,720},new[]{1920,1032},new[]{2560,1380},new[]{3840,2090}}){
 int ok=0,invalid=0;
 var m=new GridLayout(new System.Drawing.Rectangle(0,0,size[0],size[1]),g.Step,g.Points);
 for(int i=0;i<12;i++)for(int k=0;k<3;k++)if(m.Tasks(items,i,k)){
  ok++; if(items.Select(e=>e.NewPoint).Distinct().Count()!=items.Count||items.Any(e=>!m.Area.Contains(e.NewPoint.X,e.NewPoint.Y)))invalid++;
 }
 Console.WriteLine("size "+size[0]+"x"+size[1]+" accepted="+ok+"/36 invalid="+invalid);
 }
 int good=0;
 for(int i=0;i<64;i++)if(g.Arrange(items,new Settings{Corner=i%4,Direction=i/4%2,Gap=i/8%4,Blocks=i>=32})&&items.Select(e=>e.NewPoint).Distinct().Count()==items.Count&&items.All(e=>g.Area.Contains(e.NewPoint.X,e.NewPoint.Y)))good++;
 Console.WriteLine("compact="+good+"/64");
 using(var sc=new Scanner(s,CancellationToken.None)){
 var menu=sc.Scan(1,"","",true);var scan=sc.Scan(2,"@start","",true);var pins=sc.Scan(3,"","",true);
 Console.WriteLine("start="+menu.Count+" check="+scan.Count+" missing="+scan.Count(x=>x.Missing)+" pin candidates="+pins.Count);
 }
 Console.WriteLine("current history="+Actions.History().Count()+" user config="+File.Exists(Data.Config));
 }}
}