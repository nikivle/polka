using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Windows.Markup;
using System.Reflection;
public struct XY{public int X,Y;public override string ToString(){return X+" × "+Y;}}
class DesktopView:IDisposable{
 public static Dictionary<string,XY> store=new Dictionary<string,XY>(Data.CI);
 public static bool auto,partial;
 public static int writes;
 public Dictionary<string,XY> Points=new Dictionary<string,XY>(store,Data.CI);
 public Dictionary<string,IntPtr> Items=new Dictionary<string,IntPtr>();
 public bool Auto=auto;
 public XY Step=new XY{X=93,Y=122};public IntPtr ListHandle=IntPtr.Zero;
 public void Place(Dictionary<string,XY> m){writes++;foreach(var kv in m){store[kv.Key]=kv.Value;if(partial)break;}}
 public string NameOf(string p){return p;}
 public void Dispose(){}
}
class Sim{
 static int ok,fail;
 static void C(bool b,string label){Console.WriteLine((b?"OK ":"FAIL ")+label);if(b)ok++;else fail++;}
 static XY P(int col,int row=0){return new XY{X=16+93*col,Y=2+122*row};}
 static List<Entry> rows;
 static Batch Plan(){return Actions.Plan(rows,"position","QA");}
 static bool Refused(Batch b){int old=DesktopView.writes;try{Actions.Run(b,false);}catch{return old==DesktopView.writes;}return false;}
 static void FrameGestures(){
  var rows=Enumerable.Range(0,4).Select(i=>new Entry{PathName="g"+i,Category=i==3?"Other":"G",Point=new XY{X=16+93*(i==3?6:i),Y=2}}).ToList();
  var grid=new GridLayout(new System.Drawing.Rectangle(0,0,750,500),new XY{X=93,Y=122},rows.ToDictionary(e=>e.PathName,e=>e.Point));
  var board=new Board(grid,rows,new HashSet<string>(grid.Points.Keys),0,1,false);
  var edit=board.Copy();var picked=new HashSet<string>{"g0","g1","g2"};
  C(edit.Transform(picked,0,0,2,null)==null&&edit.Items[2].At.Y==246,"align selection by column");
  C(edit.Transform(picked,-2,0,0,null)!=null&&edit.Items[0].At.X==16,"reject and roll back invalid multi-drag");
  C(edit.Transform(picked,0,0,1,"Study")==null&&edit.Items[1].Group=="Study","selection to new group");
  var batch=new Batch{Kind="position"};edit.Prepare(batch,new Settings());
  C(batch.Kind=="edit"&&batch.Edits.Count>0,"group-only preview uses undoable edit");
  C(board.Resize("G",-1)==null&&board.Items[2].At.Y==124,"reflow group to two columns");
  var next=board.Copy();next.Items[3].At=new XY{X=109,Y=124};
  var prefs=new FramePrefs();var style=new FrameStyle{Group="G",AcceptDrop=true,Symbol="★"};prefs.Styles.Add(style);
  C(next.DroppedInto(board,prefs).Group=="G","detect one icon dropped into free cell");
  style.Pinned=true;
  C(next.DroppedInto(board,prefs)==null&&style.Title("G",false).Contains("★"),"group lock and symbol");
  style.Pinned=false;next.Items[2].At.Y+=122;
  C(next.DroppedInto(board,prefs)==null,"no learning from multi-icon changes");
  C(board.Snap("G",-1,1)==null&&board.Items[0].At.Y==124,"snap to nearby free column");
 }
 static void Monitors(){
  var left=new System.Drawing.Rectangle(0,240,1280,720);
  var right=new System.Drawing.Rectangle(1280,0,1920,1040);
  var row=new Entry{Name="Test",Category="Work",PathName="First",Point=new XY{X=18,Y=245}};
  var second=new Entry{Name="Test2",Category="Play",PathName="Second",Point=new XY{X=1298,Y=12}};
  var items=new List<Entry>{row,second};
  var g=new GridLayout(System.Drawing.Rectangle.Union(left,right),new XY{X=94,Y=120},items.ToDictionary(e=>e.PathName,e=>e.Point));
  g.Screens=new[]{right,left};g.Devices=new[]{"A","B"};
  var s=new Settings();
  C(!g.ContainsCell(new XY{X=100,Y=10})&&!g.ContainsCell(new XY{X=1250,Y=270}),"monitor gap and boundary");
  C(Board.Plan(g,items,s,0)&&row.NewPoint.X<1280&&second.NewPoint.X>=1280,"keep groups on separate screens");
  s.TargetDisplay="A";s.Displays.Add(new DisplayRule{Group="Play",Device="B"});
  C(Board.Plan(g,items,s,0)&&row.NewPoint.X>=1280&&second.NewPoint.X<1280,"switch groups between monitors");
  s.TargetDisplay="detached";s.Displays.Clear();
  C(g.Arrange(items,s)&&row.NewPoint.X<1280&&second.NewPoint.X>=1280,"compact layout after disconnect");
 }
 static void Positions(){
 Monitors();FrameGestures();
 var m=DesktopView.store;
 rows=Enumerable.Range(0,3).Select(i=>new Entry{PathName="demo"+i,Point=P(i),NewPoint=P(i,1),Category="Test"}).ToList();
 foreach(var e in rows)m[e.PathName]=e.Point;
 var first=rows[0];var second=rows[1];
 DesktopView.auto=true;C(Refused(Plan()),"auto arrangement blocks placement");DesktopView.auto=false;
 m.Remove(first.PathName);C(Refused(Plan()),"missing icon blocks placement");m[first.PathName]=P(9);
 C(Refused(Plan()),"stale preview blocks placement");m[first.PathName]=P(0);
 m["fixed"]=P(1,1);C(Refused(Plan()),"unselected icon protected");m["fixed"]=P(4);
 var dup=Plan();dup.Items[1].After=dup.Items[0].After;C(Refused(dup),"duplicate destinations rejected");
 var snapCount=Actions.Snapshot(rows);var snap=Actions.History().Single();
 C(snapCount==3&&snap.Items.Count==3&&Actions.History(false).Count()==0,"snapshot logged");
 Actions.Run(Plan(),false);C(rows.All(e=>m[e.PathName].Equals(e.NewPoint))&&m["fixed"].Equals(P(4)),"position applied");
 Actions.Run(Actions.History(false).Single(),true);C(rows.All(e=>m[e.PathName].Equals(e.Point))&&!Actions.History(false).Any(),"position undone");
 m[first.PathName]=P(7);Actions.Run(snap,true);m[second.PathName]=P(8);Actions.Run(snap,true);
 C(rows.All(e=>m[e.PathName].Equals(e.Point))&&Actions.History().Count()==1,"multiple snapshot restores");
 bool reported=false;DesktopView.partial=true;try{Actions.Run(Plan(),false);}catch{reported=true;}DesktopView.partial=false;
 C(reported&&Actions.History(false).Any(),"partial write detected and restorable");
 Actions.Run(Actions.History(false).First(),true);C(rows.All(e=>m[e.PathName].Equals(e.Point)),"partial write restored");
 var two=rows.Take(2).ToList();two[0].Category="A";two[1].Category="B";
 var pts=two.ToDictionary(e=>e.PathName,e=>e.Point);
 var grid=new GridLayout(new System.Drawing.Rectangle(0,0,200,122),new XY{X=93,Y=122},pts);
 var board=new Board(grid,two,new HashSet<string>(pts.Keys),0,1,false);var settings=new Settings();
 var error=board.Drop(second.PathName,new Point(74,120),"A");var log=Plan();board.Prepare(log,settings);
 Console.WriteLine("membership only: accepted="+(error==null)+" changes="+log.Items.Count+" edits="+log.Edits.Count);
 C(error==null&&log.Items.Count==0&&log.Edits.Count==2,"group only change");
 Actions.Run(log,false);Board.Commit(settings,log,false);
 var saved=Actions.History(false).Single();C(saved.Kind=="edit"&&settings.Assigned.Single().Group=="A","group only history");
 Actions.Run(saved,true);Board.Commit(settings,saved,true);
 C(settings.Assigned.Count==0&&settings.Frames.Cells.Count==0&&!Actions.History(false).Any(),"group only undo");
 var direct=Actions.Plan(new List<Entry>(),"edit","Test");
 direct.Edits.Add(new EditRecord{Path=first.PathName,OldGroup=null,NewGroup="C"});
 Actions.Run(direct,false);Board.Commit(settings,direct,false);
 var record=Actions.History(false).Single();C(settings.Assigned.Single().Group=="C"&&record.Edits.Single().NewCell==null,"table assignment saved");
 Actions.Run(record,true);Board.Commit(settings,record,true);C(settings.Assigned.Count==0&&!Actions.History(false).Any(),"table assignment undo");
 foreach(var e in rows)e.Category="Test";
 var large=new GridLayout(new System.Drawing.Rectangle(0,0,750,500),new XY{X=93,Y=122},rows.ToDictionary(e=>e.PathName,e=>e.Point));
 settings.Frames.Cells.Add(new SavedCell{Path=first.PathName,Profile=Board.Key(large,0,1),Group="Test",Position=P(5,2)});
 C(Board.Plan(large,rows,settings,0)&&first.NewPoint.Equals(P(5,2))&&second.NewPoint.Equals(P(6,2))&&rows[2].NewPoint.Equals(P(7,2))&&rows.Select(e=>e.NewPoint).Distinct().Count()==3,"new arrivals stay by saved group");
 Console.WriteLine("saved group coords: "+String.Join(", ",rows.Select(e=>e.NewPoint.ToString())));
 large.Points.Add("obstacle",P(5,2));
 C(Board.Plan(large,rows,settings,0)&&!rows.Any(e=>e.NewPoint.Equals(P(5,2))),"saved cell yields to fixed icon");
 int writes=DesktopView.writes;
 C(Actions.Snapshot(null)==m.Count&&DesktopView.writes==writes,"pre-update snapshot includes unselected icons without moving any");
 var beforeUpdate=Actions.History().Single(b=>b.Items.Count==m.Count);
 C(beforeUpdate.Items.All(t=>t.Before.Equals(m[t.From]))&&!Actions.History(false).Any(),"pre-update snapshot has exact coordinates and leaves undo intact");
 }
 static IEnumerable<T> Tree<T>(DependencyObject node) where T:DependencyObject{
 if(node is T)yield return (T)node;
 foreach(var child in LogicalTreeHelper.GetChildren(node).OfType<DependencyObject>())foreach(var sub in Tree<T>(child))yield return sub;
 }
 static void Click(Button b){b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));}
 static Window owner;
 static void Dialog(Action<Window> act){
 owner.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,new Action(delegate{
 var w=owner.OwnedWindows.Cast<Window>().First();
 try{act(w);}catch(Exception e){Console.WriteLine(e.Message);fail++;}finally{if(w.IsVisible)w.DialogResult=false;}
 }));
 }
 // Reproduce synchronous WM_DISPLAYCHANGE while DestroyWindow removes a child
 // belonging to this test form. Never send real display messages to Explorer.
 sealed class DuringDestroy:System.Windows.Forms.NativeWindow{
  public Action Trigger;
  protected override void WndProc(ref System.Windows.Forms.Message msg){
   if(msg.Msg==2&&Trigger!=null){var once=Trigger;Trigger=null;once();}
   base.WndProc(ref msg);
  }
 }
 static void RepeatDisplay(DesktopFrames ov,IntPtr host,Board b,FramePrefs p){
  var app=new App();
  var flags=BindingFlags.NonPublic|BindingFlags.Instance;
  typeof(App).GetField("frames",flags).SetValue(app,ov);
  var notify=typeof(App).GetMethod("DisplayEvent",flags);
  Action<int> emit=code=>notify.Invoke(app,new object[]{host,code,IntPtr.Zero,IntPtr.Zero,false});
  var layers=(List<DesktopLayer>)typeof(DesktopFrames).GetField("layers",flags).GetValue(ov);
  var hook=new DuringDestroy();int calls=0;
  hook.Trigger=()=>{calls++;emit(0x7e);};
  hook.AssignHandle(layers.Last().Handle);
  try{ov.Clear();C(calls==1&&layers.Count==0,"display change during synchronous layer destruction");}
  catch(InvalidOperationException ex){C(false,"nested frame cleanup "+ex.Message);}
  finally{if(hook.Handle!=IntPtr.Zero)hook.ReleaseHandle();}
  ov.Paint(host,b,p);
  emit(0);
  C(ov.Count==1,"WM_NULL leaves overlays alone");
  for(int i=0;i<500;i++)emit(0x7e);
  C(ov.Count==1&&ov.Healthy,"display notifications never clear layers inline");
  var pump=new DispatcherFrame();int refresh=0;
  ov.Refresh=()=>{refresh++;ov.Paint(host,b,p);};
  var finish=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(1300)};
  finish.Tick+=delegate{finish.Stop();pump.Continue=false;};finish.Start();
  Dispatcher.PushFrame(pump);
  C(refresh==1&&ov.Count==1&&ov.CaptionCount==1&&ov.Healthy,"500 notifications coalesced into one redraw");
  ov.Refresh=null;
  var nested=new DuringDestroy();int entered=0;
  nested.Trigger=()=>{entered++;ov.Clear();ov.Paint(host,b,p);};
  nested.AssignHandle(layers.Last().Handle);
  try{ov.Paint(host,b,p);}finally{if(nested.Handle!=IntPtr.Zero)nested.ReleaseHandle();}
  C(entered==1&&ov.Count==1&&layers.Count==2&&ov.Healthy,"nested cleanup and repaint leave a single healthy generation");
 }
 static void CheckButton(Window w,string name,bool value){
  var box=(CheckBox)w.FindName(name);
  box.IsChecked=value;box.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
 }
 static void AppearanceTest(){
  var prefs=new FramePrefs();var groups=new[]{"A","B"};
  prefs.Cells.Add(new SavedCell{Path="demo",Group="A",Position=P(1,2)});
  Dialog(w=>{
   var channel=(ComboBox)w.FindName("Channel");
   var chips=Tree<Button>(w).Where(t=>t.ToolTip is string&&((string)t.ToolTip).StartsWith("#")).ToArray();
   for(int j=0;j<4;j++){channel.SelectedIndex=j;Click(chips[j]);}
   Click((Button)w.FindName("Preset2"));
   ((Slider)w.FindName("Weight")).Value=5;((Slider)w.FindName("Radius")).Value=0;
   ((Slider)w.FindName("Font")).Value=23;((Slider)w.FindName("Back")).Value=58;
   ((ComboBox)w.FindName("Placement")).SelectedIndex=3;
   ((TextBox)w.FindName("Alias")).Text="Моя группа";
   CheckButton(w,"VisibleFrame",false);
   Click((Button)w.FindName("Save"));
  });
  C(FrameOptions.Show(owner,prefs,groups,"A"),"custom frame editor saves");
  var config=new Settings{Frames=prefs};
  Data.Save(config,Data.Config);prefs=Data.Read<Settings>(Data.Config).Frames;
  var s=prefs.Get("A");
  C(s.Hidden&&!prefs.Get("B").Hidden&&prefs.Enabled,"individual switch persisted");
  C(s.Color=="A4C2FF"&&s.LineColor=="8DC7FF"&&s.TextColor=="6EEAD6"&&s.LabelColor=="A6E782","independent palette channels");
  C(s.Alias=="Моя группа"&&s.Position==3&&s.FontPixels==23&&s.LabelFill==42&&s.Title("A",true)=="Моя группа","caption settings persisted");
  C(s.Pattern==1&&s.Thickness==5&&s.Radius==0&&s.Fill==5&&s.Stroke==92,"pattern and geometry persisted");
  C(prefs.Cells.Single().Position.Equals(P(1,2)),"editing style retains saved positions");
  Dialog(w=>{CheckButton(w,"VisibleFrame",true);CheckButton(w,"ShowLabel",false);Click((Button)w.FindName("Save"));});
  C(FrameOptions.Show(owner,prefs,groups,"A")&&!prefs.Get("A").Hidden&&prefs.Get("A").NoCaption,"separate frame and caption visibility");
  Dialog(w=>{Click((Button)w.FindName("Preset3"));CheckButton(w,"Enabled",false);w.DialogResult=false;});
  C(!FrameOptions.Show(owner,prefs,groups,"A")&&prefs.Enabled&&prefs.Get("A").Pattern==1,"cancel preset and global switch");
 }
 static void Styles(){
 AppearanceTest();
 var p=new FramePrefs();var groups=new[]{"A","B"};
 Dialog(w=>{
 var sel=(ComboBox)w.FindName("Scope");var buttons=Tree<Button>(w).ToList();
 ((CheckBox)w.FindName("Enabled")).IsChecked=false;((CheckBox)w.FindName("Locked")).IsChecked=true;
 var fill=(Slider)w.FindName("Fill");fill.Value=75;((Slider)w.FindName("Stroke")).Value=30;sel.SelectedIndex=1;
 Click(buttons.First(t=>(string)t.ToolTip=="#FFD678"));fill.Value=60;
 Click(buttons.First(t=>(string)t.Content=="Сохранить"));
 });
 C(FrameOptions.Show(owner,p,groups,"")&&!p.Enabled&&p.Locked,"frame toggles");
 C(p.Get("A").Color=="FFD678"&&p.Get("A").Fill==40&&p.Get("B").Fill==25&&p.Get("B").Stroke==70,"frame color and opacity");
 Dialog(w=>{Click(Tree<Button>(w).First(t=>(string)t.Content=="Вернуть стандартный вид"));w.DialogResult=false;});
 C(!FrameOptions.Show(owner,p,groups,"A")&&p.Get("A").Fill==40,"frame cancel");
 Dialog(w=>{Click(Tree<Button>(w).First(t=>(string)t.Content=="Вернуть стандартный вид"));w.DialogResult=true;});
 C(FrameOptions.Show(owner,p,groups,"A")&&p.Get("A").Fill==25&&p.Get("A").Color==null,"reset single group");
 Dialog(w=>{Click(Tree<Button>(w).First(t=>(string)t.Content=="Вернуть стандартный вид"));w.DialogResult=true;});
 C(FrameOptions.Show(owner,p,groups,"")&&p.Styles.Count==0,"reset all groups");
 var g=new GridLayout(new System.Drawing.Rectangle(0,0,750,500),new XY{X=93,Y=122},rows.ToDictionary(e=>e.PathName,e=>e.Point));
 var b=new Board(g,rows,new HashSet<string>(g.Points.Keys),0,1,false);
 var host=new System.Windows.Interop.WindowInteropHelper(owner).Handle;
 using(var ov=new DesktopFrames()){
 ov.Paint(host,b,p);C(ov.Count==0,"disabled overlay");
 p.Enabled=true;ov.Paint(host,b,p);C(ov.Count==1&&ov.Healthy,"locked overlay");
 p.Locked=false;for(int i=0;i<50;i++)ov.Paint(host,b,p);
 C(ov.Count==1&&ov.Healthy,"50 overlay redraws");
 RepeatDisplay(ov,host,b,p);
 var custom=new FrameStyle{Group="Test",Radius=0,Pattern=2,Thickness=6,NoCaption=true,Fill=0};
 p.Styles.Add(custom);ov.Paint(host,b,p);
 C(ov.Count==1&&ov.CaptionCount==0&&ov.MissingCaptions==0,"hidden caption not counted as missing");
 custom.Hidden=true;ov.Paint(host,b,p);C(ov.Count==0&&ov.CaptionCount==0,"individual hidden frame releases layers");
 custom.Hidden=false;custom.NoCaption=false;
 for(int i=0;i<4;i++){
  custom.Position=i;var box=new System.Drawing.Rectangle(250,200,150,100);
  var label=DesktopFrames.Caption(box,g.Area,new List<System.Drawing.Rectangle>{box},"Test",15,i);
  C(!label.IsEmpty&&(i==0?label.Top>box.Bottom:i==1?label.Bottom<box.Top:i==2?label.Left>box.Right:label.Right<box.Left),"preferred caption side "+i);
 }
 custom.FontPixels=30;custom.LabelFill=0;ov.Paint(host,b,p);C(ov.Count==1&&ov.CaptionCount==1,"redraw customized frame");
 p.Enabled=false;ov.Paint(host,b,p);C(ov.Count==0&&ov.Host==IntPtr.Zero,"switch off frees all layers");
 p.Enabled=true;ov.Paint(host,b,p);C(ov.Healthy&&ov.Count==1&&p.Get("Test").Thickness==6,"switch on restores style");
 p.Styles.Clear();
 g.Area=new System.Drawing.Rectangle(0,0,280,122);ov.Paint(host,b,p);
 var layers=(System.Collections.ICollection)typeof(DesktopFrames).GetField("layers",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(ov);
 Console.WriteLine("tight grid: layers="+layers.Count+" reported groups="+ov.Count);
 C(ov.Count==1,"frame count without space for label");
 ov.Clear();C(ov.Count==0&&ov.Host==IntPtr.Zero,"overlay cleared");
 ov.Dispose();ov.Schedule();ov.Paint(host,b,p);
 C(ov.Count==0&&ov.Host==IntPtr.Zero,"late notifications cannot revive disposed frames");
 }
 }
 [STAThread]static int Main(){
 Console.OutputEncoding=System.Text.Encoding.UTF8;
 Data.Home=Directory.CreateDirectory(Path.Combine("test-data",Guid.NewGuid().ToString())).FullName;
 Positions();
 var app=new Application();
 using(var st=Assembly.GetExecutingAssembly().GetManifestResourceStream("Main.xaml"))owner=(Window)XamlReader.Load(st);
 Theme.Paint(owner,true,Theme.Hex("594BDB"));
 owner.WindowStartupLocation=WindowStartupLocation.Manual;owner.Left=-9000;owner.Top=-9000;owner.ShowInTaskbar=false;
 owner.Loaded+=delegate{owner.Dispatcher.BeginInvoke(DispatcherPriority.Background,new Action(delegate{try{Styles();}finally{owner.Close();}}));};
 app.Run(owner);Console.WriteLine("OK="+ok+" FAIL="+fail);return fail>0?1:0;
 }
}
