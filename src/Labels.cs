using System;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using System.Windows.Forms;
using System.Drawing;
class Labels{
 [System.Runtime.InteropServices.DllImport("user32.dll")]static extern bool SetProcessDPIAware();
 [STAThread]static void Main(){
 SetProcessDPIAware();Console.OutputEncoding=System.Text.Encoding.UTF8;
 using(var d=new DesktopView())using(var w=new Form{ShowInTaskbar=false,StartPosition=FormStartPosition.Manual,Location=new Point(-10000,-10000),ClientSize=new Size(2560,1380)})using(var ov=new DesktopFrames()){
 var rows=new List<Entry>();Smart.Inventory(rows,d,new Settings());Smart.Classify(rows,new Settings(),true);
 rows=rows.OrderBy(e=>Smart.Priority(e.Category)).ThenBy(e=>e.Category).ThenBy(Smart.Rank).ThenBy(e=>e.Name).ToList();
 var g=new GridLayout(d);var keys=new HashSet<string>(d.Points.Keys,Data.CI);
 int expected=rows.Select(e=>e.Category).Distinct().Count();
 var preview=new DesktopPreview(rows){ShowGroups=true};
 int renders=0;
 var field=typeof(DesktopFrames).GetField("layers",BindingFlags.NonPublic|BindingFlags.Instance);
 foreach(int size in new[]{0,1}){
 var grid=size==0?g:new GridLayout(new Rectangle(0,0,1366,720),g.Step,g.Points);
 for(int k=0;k<3;k++){
 int missing=0,some=0,failed=0,accepted=0;
 for(int v=0;v<12;v++){
 var s=new Settings{Space=k};
 if(!Board.Plan(grid,rows,s,v)){failed++;continue;}
 accepted++;
 var b=new Board(grid,rows,keys,v,k,true);
 if(size==0){
  var scene=preview.Draw(b.Map());
  var labels=scene.Children.OfType<System.Windows.Controls.Image>().Where(t=>t.Uid=="Caption"&&t.Tag is string&&((string)t.Tag).StartsWith("G")).ToList();
  if(labels.Count!=expected)throw new Exception("Preview labels missing");
  var badges=labels.Select(t=>new Rectangle((int)System.Windows.Controls.Canvas.GetLeft(t),(int)System.Windows.Controls.Canvas.GetTop(t),(int)t.Width,(int)t.Height)).ToList();
  foreach(var r in badges)if(badges.Count(other=>other.IntersectsWith(r))!=1||b.Items.Any(t=>r.IntersectsWith(DesktopFrames.Cell(new XY{X=t.At.X-grid.Area.X,Y=t.At.Y-grid.Area.Y},grid.Step))))throw new Exception("Caption overlap");
  renders++;
 }
 ov.Paint(w.Handle,b,s.Frames);if(!ov.Healthy)throw new Exception();
 var layers=(System.Collections.ICollection)field.GetValue(ov);
 var absent=2*expected-layers.Count;
 if(absent>0||ov.Count!=expected||ov.CaptionCount!=expected){Environment.ExitCode=1;missing+=absent;some++;if(size==0)Console.WriteLine(Smart.Presets[v]+" gap="+k+" absent="+absent+" reported="+ov.Count);}
 if(size==0&&k==1&&v==0)Console.WriteLine("default: groups="+expected+" layers="+layers.Count+" reported="+ov.Count);
 }
 Console.WriteLine("width="+grid.Area.Width+" gap="+k+" ok plans="+accepted+" rejected="+failed+" incomplete="+some+" absent layers="+missing);
 }
 }
 Console.WriteLine("preview label checks="+renders);
 }}
}
