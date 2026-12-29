
using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;

public class FrameStyle{
 public string Group,Color;
 public int Fill=10,Stroke=82;
 public int Thickness=2,Radius=15,Pattern,Position,FontPixels,LabelFill=85;
 public string LineColor,TextColor,LabelColor,Alias;
 public bool Hidden,NoCaption,Pinned,Folded,Hover,Shadow,Animate,AcceptDrop;
 public string Symbol;
 public string Title(string group,bool locked){
  return (locked||Pinned?"":"⠿  ")+(String.IsNullOrWhiteSpace(Symbol)?"":Symbol+"  ")+(String.IsNullOrWhiteSpace(Alias)?group:Alias.Trim());
 }
 public float Font(XY step){return FontPixels==0?DesktopFrames.CaptionSize(step):Math.Min(30,Math.Max(10,FontPixels));}
 public string Tint(string group){return Color??FrameOptions.BaseColor(group);}
 public FrameStyle Copy(){return (FrameStyle)MemberwiseClone();}
}
public class SavedCell{
 public string Path,Profile,Group;
 public XY Position;
}
public class FramePrefs{
 public bool Enabled=true,Locked=false;
 public List<FrameStyle> Styles=new List<FrameStyle>();
 public List<SavedCell> Cells=new List<SavedCell>();
 public List<FrameStyle> DarkStyles=new List<FrameStyle>();
 public bool Separate,DarkInitialized;
 internal bool EditingDark;
 public void Split(bool separate){
  if(separate&&!DarkInitialized){
   DarkStyles=Styles.Select(t=>t.Copy()).ToList();
   DarkInitialized=true;
  }
  Separate=separate;
 }
 public FramePrefs Profile(bool dark){
  return new FramePrefs{Enabled=Enabled,Locked=Locked,Cells=Cells,Styles=Separate&&dark?DarkStyles:Styles};
 }
 public FramePrefs Draft(){
  return new FramePrefs{Enabled=Enabled,Locked=Locked,Separate=Separate,DarkInitialized=DarkInitialized,DarkStyles=DarkStyles.Select(t=>t.Copy()).ToList(),Styles=Styles.Select(t=>t.Copy()).ToList(),Cells=Cells};
 }
 public FrameStyle Get(string group){
  return Styles.FirstOrDefault(t=>t.Group==group)??Styles.FirstOrDefault(t=>t.Group=="")??new FrameStyle();
 }
}
public class EditRecord{
 public string Path,OldGroup,NewGroup,OldMatch,NewMatch;
 public SavedCell OldCell,NewCell;
}
class Board {
 public class Item{
  public string Path,Group,InitialGroup,Match;
  public XY At,Initial,Current;
  public bool CanMove;
  public Item Copy(){return (Item)MemberwiseClone();}
 }
 public List<Item> Items=new List<Item>();
 public GridLayout Grid;
 public string Profile;
 public static string Key(GridLayout g,int variant,int space){
  return variant+"-"+space+"-"+g.Area+"-"+g.Step+(g.Screens.Length>1?"-"+String.Join("|",g.Screens.Select(x=>x.ToString())):"");
 }
 public Board(GridLayout g,IEnumerable<Entry> entries,HashSet<string> movable,int variant,int space,bool proposed){
  Grid=g;Profile=Key(g,variant,space);
  var byPath=entries.ToDictionary(e=>e.PathName,Data.CI);
  foreach(var kv in g.Points){
   Entry e;bool known=byPath.TryGetValue(kv.Key,out e);
   bool can=known&&!e.Excluded&&movable.Contains(kv.Key);
   var p=proposed&&can?e.NewPoint:kv.Value;
   string group=known?e.Category:"";
   Items.Add(new Item{Path=kv.Key,Match=known?e.Match:null,Group=group,InitialGroup=group,At=p,Initial=p,Current=kv.Value,CanMove=can});
  }
 }
 public Board Copy(){
  var b=(Board)MemberwiseClone();b.Items=Items.Select(t=>t.Copy()).ToList();return b;
 }
 public bool Changed{get{return Items.Any(t=>t.At.X!=t.Initial.X||t.At.Y!=t.Initial.Y||t.Group!=t.InitialGroup);}}
 public static XY Shift(XY p,int dx,int dy){return new XY{X=p.X+dx,Y=p.Y+dy};}
 public bool Inside(XY p){
  return Grid.ContainsCell(p);
 }
 public bool Near(XY a,XY b){return Math.Abs(a.X-b.X)<Grid.Step.X&&Math.Abs(a.Y-b.Y)<Grid.Step.Y;}
 public Rect Box(IEnumerable<Item> members){
  var s=Grid.Step;Rect r=Rect.Empty;
  foreach(var m in members)r.Union(new Rect(m.At.X-s.X*.16,m.At.Y,s.X*.98,s.Y*.92));
  return r;
 }
 public string Transform(HashSet<string> selection,int dx,int dy,int line,string name){
  var changing=Items.Where(t=>selection.Contains(t.Path)).OrderBy(t=>t.At.Y).ThenBy(t=>t.At.X).ToList();
  if(changing.Count==0||changing.Any(t=>!t.CanMove))return "Выберите доступные значки рамкой.";
  int x=changing.Min(t=>t.At.X),y=changing.Min(t=>t.At.Y);
  var copy=changing.Select(t=>t.Copy()).ToList();
  for(int i=0;i<changing.Count;i++){
   var t=changing[i];
   if(name!=null)t.Group=name;
   t.At=line==0?Shift(t.At,dx*Grid.Step.X,dy*Grid.Step.Y):new XY{X=x+(line==1?i*Grid.Step.X:0),Y=y+(line==2?i*Grid.Step.Y:0)};
  }
  if(changing.Any(t=>!Inside(t.At)||Items.Any(o=>o!=t&&Near(o.At,t.At))||Overlaps(t.Group))){
   for(int i=0;i<changing.Count;i++){changing[i].At=copy[i].At;changing[i].Group=copy[i].Group;}
   return "Недостаточно места или пересечение с другой группой.";
  }
  return null;
 }
 public string Resize(string group,int delta){
  var members=Items.Where(t=>t.Group==group).OrderBy(t=>t.At.Y).ThenBy(t=>t.At.X).ToList();
  if(members.Count<2||members.Any(t=>!t.CanMove))return "Выберите всю группу из двух или более значков.";
  var first=new XY{X=members.Min(t=>t.At.X),Y=members.Min(t=>t.At.Y)};
  int columns=Math.Max(1,Math.Min(members.Count,members.Select(t=>t.At.X).Distinct().Count()+delta));
  var before=members.Select(t=>t.At).ToArray();
  for(int i=0;i<members.Count;i++)members[i].At=Shift(first,Grid.Step.X*(i%columns),Grid.Step.Y*(i/columns));
  if(members.Any(m=>!Inside(m.At)||Items.Any(t=>t.Group!=group&&Near(m.At,t.At)))||Overlaps(group)){
   for(int i=0;i<members.Count;i++)members[i].At=before[i];
   return "Недостаточно места для изменения ширины.";
  }
  return null;
 }
 public string Snap(string group,int dx,int dy){
  string error=Move(group,dx,dy);
  if(error==null)return null;
  foreach(var pair in new[]{new[]{1,0},new[]{-1,0},new[]{0,1},new[]{0,-1}})
   if(Move(group,dx+pair[0],dy+pair[1])==null)return null;
  return error;
 }
 internal Item DroppedInto(Board previous,FramePrefs prefs){
  if(previous==null||Grid.Area!=previous.Grid.Area||!Grid.Step.Equals(previous.Grid.Step)||Items.Count!=previous.Items.Count||prefs.Locked)return null;
  var old=previous.Items.ToDictionary(t=>t.Path,Data.CI);
  if(Items.Any(t=>!old.ContainsKey(t.Path)))return null;
  var moved=Items.Where(t=>!t.At.Equals(old[t.Path].At)).Take(2).ToArray();
  if(moved.Length!=1||!moved[0].CanMove||prefs.Get(moved[0].Group).Pinned)return null;
  var item=moved[0];
  var dest=previous.Items.Where(t=>t.CanMove&&t.Group!=item.Group&&t.Group!="").GroupBy(t=>t.Group)
   .Where(g=>prefs.Get(g.Key).AcceptDrop&&!prefs.Get(g.Key).Hidden&&!prefs.Get(g.Key).Pinned&&Box(g).Contains(new Point(item.At.X,item.At.Y))&&!g.Any(t=>Near(t.At,item.At))).ToList();
  if(dest.Count!=1)return null;
  var changed=item.Copy();changed.Group=dest[0].Key;return changed;
 }
 public string Move(string group,int x,int y){
  var step=Grid.Step;
  var moving=Items.Where(t=>t.Group==group).ToList();
  if(moving.Count==0||moving.Any(t=>!t.CanMove))return "Для переноса группы выберите все её элементы.";
  var others=Items.Where(t=>t.Group!=group).ToList();
  var target=Box(moving);target.Offset(x*step.X,y*step.Y);
  foreach(var o in others.GroupBy(t=>t.Group)){
   if(o.Key!=""&&target.IntersectsWith(Box(o)))return "На этом месте уже есть группа.";
  }
  foreach(var m in moving){
   var at=Shift(m.At,x*step.X,y*step.Y);
   if(!Inside(at))return "Группа должна помещаться на основном экране.";
   if(others.Any(t=>Near(t.At,at)))return "Это место занято.";
  }
  foreach(var m in moving)m.At=Shift(m.At,x*step.X,y*step.Y);
  return null;
 }
 public string Drop(string path,Point p,string namedGroup){
  var item=Items.FirstOrDefault(t=>Data.CI.Equals(t.Path,path));
  if(item==null||!item.CanMove)return "Сначала отметьте значок в списке.";
  var step=Grid.Step;
  var target=Items.FirstOrDefault(t=>Box(new[]{t}).Contains(p));
  if(target!=null&&!target.CanMove)return "Этот значок не выбран.";
  string group=namedGroup??(target!=null?target.Group:null);
  if(group==null)group=Items.GroupBy(t=>t.Group).Where(g=>g.Key!=""&&Box(g).Contains(p)).Select(g=>g.Key).FirstOrDefault();
  if(group==item.Group&&target!=null){
   var old=target.At;target.At=item.At;item.At=old;return null;
  }
  if(group==null||group==item.Group){
   var at=Shift(item.At,(int)Math.Round((p.X-item.At.X-step.X*.32)/step.X)*step.X,(int)Math.Round((p.Y-item.At.Y-step.Y*.42)/step.Y)*step.Y);
   var peers=Items.Where(t=>t.Group==item.Group&&t!=item).ToList();
   if(!Inside(at)||Items.Any(t=>t!=item&&Near(t.At,at)))return "Выберите свободную ячейку на экране.";
   if(peers.Any()&&!peers.Any(t=>Math.Abs(at.X-t.At.X)<=step.X&&Math.Abs(at.Y-t.At.Y)<=step.Y))return "Перенесите значок в соседнюю ячейку или на другую группу.";
   var prev=item.At;item.At=at;
   if(Overlaps(item.Group)){item.At=prev;return "Пересечение с другой группой.";}
   return null;
  }
  var dest=Items.Where(t=>t.Group==group).OrderBy(t=>t.At.Y).ThenBy(t=>t.At.X).ToList();
  if(dest.Count==0||dest.Any(t=>!t.CanMove))return "Выберите всю принимающую группу.";
  var source=Items.Where(t=>t.Group==item.Group&&t!=item).OrderBy(t=>t.At.Y).ThenBy(t=>t.At.X).ToList();
  var oldList=Items.Select(t=>t.Copy()).ToList();
  string oldName=item.Group;
  var original=Items.Where(t=>t.Group==oldName).OrderBy(t=>t.At.Y).ThenBy(t=>t.At.X).Select(t=>t.At).ToArray();
  if(source.All(t=>t.CanMove))for(int k=0;k<source.Count;k++)source[k].At=original[k];
  item.Group=group;
  int index=target==null?dest.Count:dest.IndexOf(target);if(index<0)index=dest.Count;
  var occupied=Items.Where(t=>t.Group!=group).ToList();
  var bounds=Box(dest);
  var candidates=new List<XY>();
  foreach(var d in dest)for(int dx=-1;dx<=1;dx++)for(int dy=-1;dy<=1;dy++){
   var q=Shift(d.At,dx*step.X,dy*step.Y);
   if(!Inside(q)||dest.Any(t=>Near(t.At,q))||occupied.Any(t=>Near(t.At,q)))continue;
   candidates.Add(q);
  }
  var places=dest.Select(t=>t.At).ToList();
  dest.Insert(index,item);
  double best=Double.MaxValue;XY? chosen=null;
  foreach(var c in candidates.Distinct()){
   item.At=c;
   if(Overlaps(group))continue;
   var r=Box(dest);
   double cost=r.Width*r.Height/(step.X*step.Y)*20+Math.Abs(r.Width/step.X-r.Height/step.Y)*2+(c.X<bounds.Left||c.Y<bounds.Top?4:0)+Math.Abs(c.X-p.X)/step.X*.05+Math.Abs(c.Y-p.Y)/step.Y*.05;
   if(cost<best){best=cost;chosen=c;}
  }
  if(chosen==null){Items=oldList;return "Рядом нет места. Сначала передвиньте группу.";}
  places.Add(chosen.Value);places=places.OrderBy(t=>t.Y).ThenBy(t=>t.X).ToList();
  for(int i=0;i<dest.Count;i++)dest[i].At=places[i];
  return null;
 }
 bool Overlaps(string group){
  var r=Box(Items.Where(t=>t.Group==group));
  return Items.Where(t=>t.Group!=group).GroupBy(t=>t.Group).Any(g=>g.Key==""?g.Any(t=>r.IntersectsWith(Box(new[]{t}))):r.IntersectsWith(Box(g)));
 }
 public Dictionary<string,XY> Map(){return Items.Where(t=>t.CanMove).ToDictionary(t=>t.Path,t=>t.At,Data.CI);}
 public void Prepare(Batch b,Settings s){
  b.Items.Clear();b.Edits.Clear();
  // A change of membership can change the packing order of every block.
  // Keep the complete selected layout for this profile, not just the two resized blocks.
  bool regroup=Items.Any(t=>t.InitialGroup!=t.Group);
  var touched=new HashSet<string>(Items.Where(t=>!t.Initial.Equals(t.At)).Select(t=>t.Group));
  foreach(var t in Items.Where(t=>t.CanMove)){
   if(!t.Current.Equals(t.At))b.Items.Add(new Change{From=t.Path,Before=t.Current,After=t.At,To=t.At.ToString()});
   if(!regroup&&!touched.Contains(t.Group))continue;
   var assigned=s.Assigned.FirstOrDefault(a=>Data.CI.Equals(a.Path,t.Path));
   var old=s.Frames.Cells.FirstOrDefault(c=>Data.CI.Equals(c.Path,t.Path)&&c.Profile==Profile);
   if(old!=null&&old.Position.Equals(t.At)&&old.Group==t.Group&&t.InitialGroup==t.Group)continue;
   b.Edits.Add(new EditRecord{Path=t.Path,OldMatch=assigned==null?null:assigned.Match,NewMatch=t.Match,OldCell=old,NewCell=new SavedCell{Path=t.Path,Profile=Profile,Group=t.Group,Position=t.At},OldGroup=assigned==null?null:assigned.Group,NewGroup=t.Group!=t.InitialGroup?t.Group:(assigned==null?null:assigned.Group)});
  }
  if(b.Items.Count==0&&b.Edits.Count>0)b.Kind="edit";
 }
 public static void Commit(Settings s,Batch b,bool undo){
  foreach(var edit in b.Edits){
   if(edit.OldGroup!=edit.NewGroup){
    s.Assigned.RemoveAll(a=>Data.CI.Equals(a.Path,edit.Path));
    var group=undo?edit.OldGroup:edit.NewGroup;
    if(group!=null)s.Assigned.Add(new Assignment{Path=edit.Path,Group=group,Match=undo?edit.OldMatch:edit.NewMatch});
   }
   if(edit.NewCell==null)continue; // A direct assignment leaves all per-profile cells intact.
   s.Frames.Cells.RemoveAll(c=>c.Profile==edit.NewCell.Profile&&Data.CI.Equals(c.Path,edit.Path));
   var saved=undo?edit.OldCell:edit.NewCell;
   if(saved!=null)s.Frames.Cells.Add(saved);
  }
 }
 // Extend a saved group into a neighboring free cell without reordering existing members.
 static bool Extend(Board check,Dictionary<Entry,XY> slots,List<XY> fixedPlaces,Entry add){
  var step=check.Grid.Step;
  var group=slots.Where(p=>p.Key.Category==add.Category).Select(p=>p.Value).ToList();
  if(group.Count==0)return false;
  var others=slots.Where(p=>p.Key.Category!=add.Category).Select(p=>p.Value).Concat(fixedPlaces).ToList();
  int x0=group.Min(p=>p.X),x1=group.Max(p=>p.X),y0=group.Min(p=>p.Y),y1=group.Max(p=>p.Y);
  int best=Int32.MaxValue;XY spot=new XY();
  foreach(var p in group)for(int dy=-1;dy<=1;dy++)for(int dx=-1;dx<=1;dx++){
   var q=Shift(p,dx*step.X,dy*step.Y);
   if(!check.Inside(q)||group.Any(t=>check.Near(t,q)))continue;
   int left=Math.Min(x0,q.X),right=Math.Max(x1,q.X),top=Math.Min(y0,q.Y),bottom=Math.Max(y1,q.Y);
   if(others.Any(t=>t.X>left-step.X&&t.X<right+step.X&&t.Y>top-step.Y&&t.Y<bottom+step.Y))continue;
   int width=1+(right-left)/step.X,height=1+(bottom-top)/step.Y;
   int score=width*height*20+Math.Abs(width-height)*2+(left<x0||top<y0?5:0)+(q.Y>y1?1:0);
   if(score<best){spot=q;best=score;}
  }
  if(best==Int32.MaxValue)return false;
  slots.Add(add,spot);return true;
 }
 public static bool Plan(GridLayout grid,List<Entry> rows,Settings s,int variant){
  if(rows.Count==0)return true;
  if(grid.Screens.Length>1){
   var moving=new HashSet<string>(rows.Select(e=>e.PathName),Data.CI);
   var grouped=rows.GroupBy(e=>e.Category).GroupBy(group=>grid.Destination(s,group.Key,group));
   foreach(var set in grouped){
    var local=grid.Part(set.Key,moving);var portion=set.SelectMany(g=>g).ToList();
    foreach(var e in portion)if(!local.Points.ContainsKey(e.PathName))local.Points[e.PathName]=e.Point;
    if(!PlanSingle(local,portion,s,variant,Key(grid,variant,s.Space)))return false;
    foreach(var e in portion)e.Plan="Э"+(set.Key+1)+" · "+e.Plan;
   }
   return true;
  }
  return PlanSingle(grid,rows,s,variant,Key(grid,variant,s.Space));
 }
 static bool PlanSingle(GridLayout grid,List<Entry> rows,Settings s,int variant,string fullKey){
  var profile=fullKey;
  var stored=s.Frames.Cells.Where(c=>c.Profile==profile).ToDictionary(c=>c.Path,Data.CI);
  if(stored.Count==0)return grid.Tasks(rows,variant,s.Space);
  var byPath=rows.ToDictionary(e=>e.PathName,Data.CI);
  var fixedPlaces=grid.Points.Where(k=>!byPath.ContainsKey(k.Key)).Select(k=>k.Value).ToList();
  var slots=new Dictionary<Entry,XY>();
  foreach(var e in rows){
   SavedCell c;if(stored.TryGetValue(e.PathName,out c)&&c.Group==e.Category)slots[e]=c.Position;
  }
  var check=new Board(grid,rows,new HashSet<string>(byPath.Keys,Data.CI),variant,s.Space,true);
  var chosen=slots.Values.ToList();
  if(chosen.Any(p=>!check.Inside(p)||fixedPlaces.Any(q=>check.Near(p,q))||chosen.Count(q=>check.Near(p,q))>1))return grid.Tasks(rows,variant,s.Space);
  var rest=rows.Where(e=>!slots.ContainsKey(e)).ToList();
  foreach(var e in rest.ToArray()){
   if(!slots.Keys.Any(other=>other.Category==e.Category))continue;
   if(!Extend(check,slots,fixedPlaces,e))return grid.Tasks(rows,variant,s.Space);
   rest.Remove(e);
  }
  if(rest.Count>0){
   var reserved=grid.Points.ToDictionary(k=>k.Key,k=>k.Value,Data.CI);
   foreach(var kv in slots)reserved[kv.Key.PathName]=kv.Value;
   var other=new GridLayout(grid.Area,grid.Step,reserved);
   if(!other.Tasks(rest,variant,s.Space))return grid.Tasks(rows,variant,s.Space);
  }
  foreach(var pair in slots){
   var e=pair.Key;e.NewPoint=pair.Value;e.Destination=pair.Value.ToString();e.Plan="Своя · "+e.Destination;
  }
  return true;
 }
}
