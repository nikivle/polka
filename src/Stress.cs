using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
class Stress{
 [System.Runtime.InteropServices.DllImport("user32.dll")]static extern bool SetProcessDPIAware();
 static List<Entry> Order(List<Entry> rows){return rows.OrderBy(e=>Smart.Priority(e.Category)).ThenBy(e=>e.Category).ThenBy(Smart.Rank).ThenBy(e=>e.Name).ToList();} [STAThread]static void Main(){
 SetProcessDPIAware();Console.OutputEncoding=System.Text.Encoding.UTF8;
 var tmp=Directory.CreateDirectory(Path.Combine("test-data",Guid.NewGuid().ToString())).FullName;
 Data.Home=tmp;
 using(var d=new DesktopView()){
 var rows=new List<Entry>();Smart.Inventory(rows,d,new Settings());Smart.Classify(rows,new Settings(),true);
 rows=Order(rows);var grid=new GridLayout(d);var names=rows.Select(e=>e.Category).Distinct().ToArray();
 var movable=new HashSet<string>(grid.Points.Keys,Data.CI);
 int accepted=0,rejected=0,failed=0,diff=0,moved=0,wrong=0,collision=0,undo=0,loss=0;
 if(!Board.Plan(grid,rows,new Settings(),0))throw new Exception("seed");
 var seed=new Board(grid,rows,movable,0,1,true);
 Console.WriteLine("Snapshot count="+Actions.Snapshot(rows)+" read="+Actions.History().First().Items.Count+" undo excludes snapshots="+!Actions.History(false).Any());
 string pic=Path.Combine(tmp,"preview.png");
 new DesktopPreview(rows){ShowGroups=true}.Export(pic,seed.Map());
 using(var img=System.Drawing.Image.FromFile(pic)) Console.WriteLine("PNG preview="+img.Width+"x"+img.Height);
 File.Delete(pic);
 foreach(string a in names)foreach(string z in names){
  if(a==z)continue;
  var s=new Settings();var b=seed.Copy();
  var from=b.Items.First(t=>t.Group==a);var to=b.Items.First(t=>t.Group==z);
  var err=b.Drop(from.Path,new System.Windows.Point(to.At.X+1,to.At.Y+1),null);
  if(err!=null){rejected++;if(b.Changed)failed++;continue;}
  accepted++;
  var batch=new Batch{Kind="position"};b.Prepare(batch,s);Board.Commit(s,batch,false);
  if(accepted%15==1){Data.Save(s,Data.Config);s=Data.Read<Settings>(Data.Config);}
  Smart.Classify(rows,s,true);
  if(rows.First(e=>e.PathName==from.Path).Category!=z)wrong++;
  var map=b.Map();var g2=new GridLayout(grid.Area,grid.Step,map);
  rows=Order(rows);if(!Board.Plan(g2,rows,s,0)){failed++;continue;}
  var changed=rows.Where(e=>!map[e.PathName].Equals(e.NewPoint)).ToList();
  if(changed.Any()){
   if(diff==0)Console.WriteLine("First diff "+a+" -> "+z+" affected="+changed.Count+" groups="+String.Join(", ",changed.Select(e=>e.Category).Distinct()));
   diff++;moved+=changed.Count;if(changed.Any(e=>e.Category==a||e.Category==z))loss++;
  }
  if(rows.Select(e=>e.NewPoint).Distinct().Count()!=rows.Count)collision++;
  Board.Commit(s,batch,true);if(s.Assigned.Count>0||s.Frames.Cells.Count>0)undo++;
 }
 Console.WriteLine("accepted="+accepted+" rejected="+rejected+" failed="+failed+" incorrect membership="+wrong+" changed plan="+diff+" changed touched="+loss+" icon changes="+moved+" collisions="+collision+" undo errors="+undo);
 if(failed+diff+loss+collision+wrong+undo!=0||accepted==0)Environment.ExitCode=1;
 }}
}
