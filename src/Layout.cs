
using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows.Forms;
using System.Drawing;

// All positions use desktop folder view pixels, including the offsets of secondary monitors.
partial class GridLayout {
 public Rectangle Area;
 public XY Step;
 public Dictionary<string,XY> Points;
 public GridLayout(DesktopView view){
  var r=Screen.PrimaryScreen.WorkingArea;
  var virtualBounds=SystemInformation.VirtualScreen;
  r.Offset(-virtualBounds.Left,-virtualBounds.Top);
  Area=r; Step=view.Step;Points=view.Points;
 }
 internal GridLayout(Rectangle area,XY step,Dictionary<string,XY> pts){
  Area=area;Step=step;Points=pts;
 }
 int Origin(bool horizontal){
  var start=horizontal?Area.Left:Area.Top;
  int step=horizontal?Step.X:Step.Y;
  var offsets=Points.Values.Where(p=>Area.Contains(p.X,p.Y))
   .GroupBy(p=>((horizontal?p.X:p.Y)-start)%step).OrderByDescending(g=>g.Count());
  return start+(offsets.Any()?offsets.First().Key:0);
 }
 public bool Arrange(List<Entry> rows,Settings s){
  if(rows.Count==0)return true;
  if(Step.X<16||Step.Y<16)return false;
  var moving=new HashSet<string>(rows.Select(e=>e.PathName),Data.CI);
  var fixedPoints=Points.Where(p=>!moving.Contains(p.Key)).Select(p=>p.Value).ToList();
  int x0=Origin(true),y0=Origin(false);
  int nx=(Area.Right-x0+Step.X/5)/Step.X,ny=(Area.Bottom-y0+Step.Y/8)/Step.Y;
  bool across=s.Direction==1;
  var slots=new List<XY>();
  int depth=across?nx:ny, lanes=across?ny:nx;
  if(depth<=0||lanes<=0)return false;
  var cells=new XY?[lanes,depth];
  for(int i=0;i<nx*ny;i++){
   int col=across?i%nx:i/ny,row=across?i/nx:i%ny;
   if((s.Corner&1)!=0)col=nx-1-col;
   if((s.Corner&2)!=0)row=ny-1-row;
   var p=new XY{X=x0+col*Step.X,Y=y0+row*Step.Y};
   if(!fixedPoints.Any(f=>Math.Abs(f.X-p.X)<Step.X&&Math.Abs(f.Y-p.Y)<Step.Y)){slots.Add(p);cells[i/depth,i%depth]=p;}
  }
  if(s.Sort==0&&s.Blocks&&Pack(rows,cells,lanes,depth,Math.Max(0,Math.Min(s.Gap,3))))return true;
  int cursor=0;string previous=null;var result=new List<XY>();
  foreach(var e in rows){
   string category=s.Sort==0?e.Category:"";
   if(previous!=null&&previous!=category)cursor+=Math.Max(0,Math.Min(3,s.Gap));
   if(cursor>=slots.Count)return false;
   result.Add(slots[cursor++]);previous=category;
  }
  for(int i=0;i<rows.Count;i++){
   var e=rows[i];e.NewPoint=result[i];e.Destination=result[i].ToString();
   e.Plan=(i+1).ToString("00")+"    ·    "+e.Destination;
  }
  return true;
 }

 // Each category starts at the next available run. Large groups use adjacent lanes.
 // Fixed icons are holes in the grid. Reserve spacing in the flow direction.
 static bool Pack(List<Entry> rows,XY?[,] cells,int lanes,int depth,int gap){
  int[] next=new int[lanes];int first=0;
  var result=new List<XY>();
  foreach(var group in rows.GroupBy(e=>e.Category)){
   int count=group.Count(),width=(count+depth-1)/depth;
   bool found=false;
   for(int col=first;col+width<=lanes;col++){
    int start=next[col],end=start;
    if(start>=depth)continue;
    var part=new List<XY>();
    while(end<depth&&part.Count<count){
     part.Clear();
     for(int x=col;x<col+width;x++)
      for(int y=Math.Max(start,next[x]);y<=end;y++)
       if(cells[x,y].HasValue)part.Add(cells[x,y].Value);
     end++;
    }
    if(part.Count<count)continue;
    result.AddRange(part.Take(count));
    for(int x=col;x<col+width;x++)next[x]=end+gap;
    first=col;found=true;break;
   }
   if(!found)return false;
  }
  for(int i=0;i<rows.Count;i++){
   var e=rows[i];e.NewPoint=result[i];e.Destination=result[i].ToString();
   e.Plan=(i+1).ToString("00")+"    ·    "+e.Destination;
  }
  return true;
 }
}
