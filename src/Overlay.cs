
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using System.Windows.Threading;
using System.Runtime.InteropServices;
using System.ComponentModel;
using System.Text;

sealed class DesktopLayer:NativeWindow,IDisposable {
 [DllImport("user32.dll",SetLastError=true)] static extern bool UpdateLayeredWindow(IntPtr wnd,IntPtr dst,IntPtr dest,ref Size size,IntPtr dc,ref Point src,int color,ref int blend,int flags);
 [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
 [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
 [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr item);
 [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc,IntPtr item);
 [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr wnd,IntPtr z,int x,int y,int w,int h,int flags);
 [DllImport("user32.dll")] static extern IntPtr SetCapture(IntPtr wnd);
 [DllImport("user32.dll")] static extern bool ReleaseCapture();
 [DllImport("user32.dll")] static extern bool GetCursorPos(out Point p);
 [DllImport("user32.dll")] static extern IntPtr SetCursor(IntPtr cursor);
 [DllImport("user32.dll")] static extern bool IsWindow(IntPtr wnd);
 [DllImport("user32.dll")] static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
 [DllImport("user32.dll")] static extern IntPtr GetWindowDpiAwarenessContext(IntPtr wnd);
 public bool Alive{get{return Handle!=IntPtr.Zero&&IsWindow(Handle);}}
 [StructLayout(LayoutKind.Sequential)]struct Tracking{public int size,flags;public IntPtr window;public int time;}
 [DllImport("user32.dll")]static extern bool TrackMouseEvent(ref Tracking tracking);
 [DllImport("user32.dll")]static extern bool ShowWindow(IntPtr wnd,int cmd);
 [DllImport("user32.dll")]static extern int SetWindowRgn(IntPtr wnd,IntPtr region,bool repaint);
 [DllImport("gdi32.dll")]static extern IntPtr CreateRectRgn(int x,int y,int right,int bottom);
 public Action<bool> Hover;
 bool inside;
 DispatcherTimer reveal;
 public void Reveal(bool show,bool animate){
  if(!Alive)return;
  if(reveal!=null){reveal.Stop();reveal=null;}
  if(!show){ShowWindow(Handle,0);return;}
  if(!animate||!System.Windows.SystemParameters.ClientAreaAnimation){SetWindowRgn(Handle,IntPtr.Zero,true);ShowWindow(Handle,8);return;}
  int step=0;
  reveal=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(20)};
  reveal.Tick+=delegate{
   if(!Alive||++step>=7){if(reveal!=null)reveal.Stop();if(Alive)SetWindowRgn(Handle,IntPtr.Zero,true);return;}
   var region=CreateRectRgn(0,0,box.Width,box.Height*step/7);
   if(region!=IntPtr.Zero&&SetWindowRgn(Handle,region,true)==0)DeleteObject(region);
  };
  var initial=CreateRectRgn(0,0,box.Width,1);
  if(initial!=IntPtr.Zero&&SetWindowRgn(Handle,initial,true)==0)DeleteObject(initial);
  reveal.Start();ShowWindow(Handle,8);
 }
 bool dragging,interactive;
 Point start;
 Rectangle box;
 public Action<int,int,bool> Drag;
 public Action Customize;
 public DesktopLayer(IntPtr parent,Rectangle area,Bitmap image,bool handle){
  box=area;interactive=handle;
  var cp=new CreateParams{Parent=parent,Caption="Polka.Frame",X=area.X,Y=area.Y,Width=area.Width,Height=area.Height,
   Style=0x40000000|0x04000000,ExStyle=0x08000000|0x80000|0x80|(handle?0:0x20)};
  IntPtr old=IntPtr.Zero;
  try{
   try{old=SetThreadDpiAwarenessContext(GetWindowDpiAwarenessContext(parent));}catch(EntryPointNotFoundException){}
   CreateHandle(cp);
   var dc=CreateCompatibleDC(IntPtr.Zero);
   var bm=image.GetHbitmap(Color.FromArgb(0));
   IntPtr prior=SelectObject(dc,bm);
   try{
    var src=new Point();var size=area.Size;int blend=0x01FF0000;
    if(!UpdateLayeredWindow(Handle,IntPtr.Zero,IntPtr.Zero,ref size,dc,ref src,0,ref blend,2))throw new Win32Exception(Marshal.GetLastWin32Error());
    SetWindowPos(Handle,IntPtr.Zero,box.Left,box.Top,0,0,0x51);
   }finally{SelectObject(dc,prior);DeleteObject(bm);DeleteDC(dc);}
  }catch{Dispose();throw;}
  finally{if(old!=IntPtr.Zero)SetThreadDpiAwarenessContext(old);}
 }
 public void Offset(int dx,int dy){if(Alive)SetWindowPos(Handle,IntPtr.Zero,box.X+dx,box.Y+dy,0,0,0x15);}
 protected override void WndProc(ref Message m){
  switch(m.Msg){
   case 0x21:m.Result=(IntPtr)3;return;
   case 0x84:m.Result=(IntPtr)(interactive?1:-1);return;
   case 0x20:if(interactive){SetCursor(Cursors.SizeAll.Handle);m.Result=(IntPtr)1;return;}break;
   case 0x204:if(interactive&&Customize!=null){Customize();return;}break;
   case 0x201:if(interactive){GetCursorPos(out start);dragging=true;SetCapture(Handle);return;}break;
   case 0x2A3:inside=false;if(Hover!=null)Hover(false);break;
   case 0x200:case 0x202:
    if(m.Msg==0x200&&!inside&&Hover!=null){
     var track=new Tracking{size=Marshal.SizeOf(typeof(Tracking)),flags=2,window=Handle};
     inside=TrackMouseEvent(ref track);if(inside)Hover(true);
    }
    if(dragging){
     Point p;GetCursorPos(out p);bool finish=m.Msg==0x202;
     if(finish){dragging=false;ReleaseCapture();}
     if(Drag!=null)Drag(p.X-start.X,p.Y-start.Y,finish);
     return;
    }break;
   case 0x215:case 0x1F:
    if(dragging){dragging=false;if(Drag!=null)Drag(0,0,true);}break;
  }
  base.WndProc(ref m);
 }
 public void Dispose(){if(reveal!=null)reveal.Stop();Hover=null;dragging=false;if(Alive)DestroyHandle();}
}

sealed class DesktopFrames:IDisposable {
 readonly Dispatcher dispatcher=Dispatcher.CurrentDispatcher;
 readonly List<DesktopLayer> layers=new List<DesktopLayer>();
 public Action<Board,string,int,int> Drop;
 public Action<string> Customize;
 public Action Refresh;
 public bool Dragging,ResizeMode,SnapMode;
 public int Count {get;private set;}
 public int CaptionCount {get;private set;}
 public int MissingCaptions {get;private set;}
 public bool Healthy{get{return layers.All(l=>l.Alive);}}
 public IntPtr Host{get;private set;}
 public string Signature;
 delegate void EventHandlerProc(IntPtr hook,uint type,IntPtr hwnd,int obj,int child,uint thread,uint time);
 [DllImport("user32.dll")] static extern IntPtr SetWinEventHook(uint min,uint max,IntPtr module,EventHandlerProc handler,uint pid,uint tid,uint flags);
 [DllImport("user32.dll")] static extern bool UnhookWinEvent(IntPtr hook);
 [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd,out uint process);
 IntPtr eventHandle;EventHandlerProc events;
 readonly DispatcherTimer debounce=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(600)};
 bool disposed,updating;
 public DesktopFrames(){
  debounce.Tick+=delegate{
   debounce.Stop();
   if(disposed)return;
   if(Dragging||updating){Schedule();return;}
   if(Refresh!=null)Refresh();
  };
 }
 public void Schedule(){
  if(!disposed&&!debounce.IsEnabled)debounce.Start();
 }
 static GraphicsPath Rounded(int width,int height,int radius,int thickness){
  float pad=thickness*.5f+0.6f,w=width-2*pad,h=height-2*pad;
  var p=new GraphicsPath();float d=Math.Min(radius*2,Math.Min(w,h));
  if(d<1){p.AddRectangle(new RectangleF(pad,pad,w,h));return p;}
  p.AddArc(pad,pad,d,d,180,90);p.AddArc(pad+w-d,pad,d,d,270,90);
  p.AddArc(pad+w-d,pad+h-d,d,d,0,90);p.AddArc(pad,pad+h-d,d,d,90,90);p.CloseFigure();return p;
 }
 static Color Tone(string hex,Color fallback){
  int n;
  return hex!=null&&hex.Length==6&&Int32.TryParse(hex,System.Globalization.NumberStyles.HexNumber,null,out n)
    ?Color.FromArgb(255,(n>>16)&255,(n>>8)&255,n&255):fallback;
 }
 static int Alpha(int pc){return Math.Max(0,Math.Min(100,pc))*255/100;}
 internal static Bitmap Frame(Rectangle r,string group,FrameStyle style,bool caption,string text,float fontSize){
  var color=Tone(style.Tint(group),Color.LightBlue);
  var bitmap=new Bitmap(r.Width,r.Height,PixelFormat.Format32bppPArgb);
  using(var g=Graphics.FromImage(bitmap)){
   g.SmoothingMode=SmoothingMode.AntiAlias;
   int thickness=caption?(style.Thickness>0?1:0):Math.Max(0,Math.Min(6,style.Thickness));
   int radius=Math.Max(0,Math.Min(40,style.Radius));
   using(var path=Rounded(r.Width,r.Height,caption?Math.Min(10,radius):radius,thickness))
   using(var brush=new SolidBrush(caption?Color.FromArgb(Alpha(style.LabelFill),Tone(style.LabelColor,Color.FromArgb(16,22,40))):Color.FromArgb(Alpha(style.Fill),color))){
    if(style.Shadow&&!caption)using(var shadow=new Pen(Color.FromArgb(48,0,0,0),thickness+5))g.DrawPath(shadow,path);
    g.FillPath(brush,path);
    if(thickness>0&&style.Stroke>0)using(var pen=new Pen(Color.FromArgb(Alpha(style.Stroke),Tone(style.LineColor,color)),thickness)){
     if(!caption&&style.Pattern==1)pen.DashStyle=DashStyle.Dash;
     if(!caption&&style.Pattern==2){pen.DashStyle=DashStyle.Dot;pen.DashCap=DashCap.Round;}
     g.DrawPath(pen,path);
    }
   }
   if(caption){
    g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
    using(var font=new Font("Segoe UI",fontSize,FontStyle.Bold,GraphicsUnit.Pixel))
    using(var ink=new SolidBrush(Tone(style.TextColor,color)))
    using(var format=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center,Trimming=StringTrimming.EllipsisCharacter,FormatFlags=StringFormatFlags.NoWrap}){
     g.DrawString(text,font,ink,new RectangleF(4,0,r.Width-8,r.Height-1),format);
    }
   }
  }
  return bitmap;
 }
 static bool Valid(Rectangle r,Rectangle area,List<Rectangle> occupied){return area.Contains(r)&&!occupied.Any(o=>r.IntersectsWith(o));}
 internal static Rectangle Cell(XY p,XY step){
  return new Rectangle(p.X-(int)(step.X*.16),p.Y,(int)(step.X*.98),(int)(step.Y*.92));
 }
 internal static float CaptionSize(XY step){return Math.Max(12,Math.Min(20,step.Y*.15f));}
 internal static Rectangle Caption(Rectangle box,Rectangle area,List<Rectangle> occupied,string title,float fs,int preferred=0){
  int w;
  using(var font=new Font("Segoe UI",fs,FontStyle.Bold,GraphicsUnit.Pixel))
   w=Math.Min(325,TextRenderer.MeasureText(title,font).Width+12);
  int h=(int)(fs*1.8);
  w=Math.Min(w,area.Width);
  if(w<10||h>area.Height)return Rectangle.Empty;
  int x=Math.Max(area.Left,Math.Min(area.Right-w,box.Left+(box.Width-w)/2));
  int y=Math.Max(area.Top,Math.Min(area.Bottom-h,box.Top+(box.Height-h)/2));
  var options=new[]{new Rectangle(x,box.Bottom+3,w,h),new Rectangle(x,box.Top-h-3,w,h),new Rectangle(box.Right+4,y,w,h),new Rectangle(box.Left-w-4,y,w,h)};
  if(preferred>0&&preferred<4&&Valid(options[preferred],area,occupied))return options[preferred];
  foreach(var r in options)if(Valid(r,area,occupied))return r;
  // The nearest empty rectangle touches a screen edge, an obstacle or the desired axis.
  // Search those coordinates only. Never place an interactive badge over an icon.
  var xs=new HashSet<int>{x,area.Left,area.Right-w};
  var ys=new HashSet<int>{y,area.Top,area.Bottom-h};
  foreach(var r in occupied){
   xs.Add(r.Left-w);xs.Add(r.Right);ys.Add(r.Top-h);ys.Add(r.Bottom);
  }
  Rectangle best=Rectangle.Empty;double distance=Double.MaxValue;
  foreach(int top in ys)foreach(int left in xs){
   if(left<area.Left||left+w>area.Right||top<area.Top||top+h>area.Bottom)continue;
   int dx=Math.Max(0,Math.Max(left-box.Right,box.Left-left-w));
   int dy=Math.Max(0,Math.Max(top-box.Bottom,box.Top-top-h));
   double cost=dx*dx+dy*dy+0.15*((left-x)*(left-x)+(top-y)*(top-y));
   if(cost>=distance)continue;
   var test=new Rectangle(left,top,w,h);
   if(test.IntersectsWith(box)||!Valid(test,area,occupied))continue;
   best=test;distance=cost;
  }
  return best;
 }
 void Hook(IntPtr host){
  Host=host;
  uint pid;var thread=GetWindowThreadProcessId(host,out pid);
  events=delegate(IntPtr hook,uint type,IntPtr hwnd,int obj,int child,uint tid,uint time){
   if(hwnd!=Host||Dragging||obj!=-4)return;
   if(type==0x800B||type==0x8004||type==0x8000||type==0x8001||type==0x800C)Schedule();
  };
  if(pid!=0)eventHandle=SetWinEventHook(0x8000,0x800C,IntPtr.Zero,events,pid,thread,2);
 }
 public void Clear(){
  if(updating)return;
  updating=true;
  try{ReleaseLayers();}finally{updating=false;}
 }
 void ReleaseLayers(){
  debounce.Stop();
  // Detach the entire generation before any native call can reenter WPF.
  var old=layers.ToArray();layers.Clear();
  var oldHook=eventHandle;eventHandle=IntPtr.Zero;
  Host=IntPtr.Zero;Dragging=false;Signature=null;Count=0;CaptionCount=0;MissingCaptions=0;
  if(oldHook!=IntPtr.Zero)UnhookWinEvent(oldHook);
  foreach(var part in old)part.Dispose();
 }
 public static string Fingerprint(GridLayout grid){
  return grid.Area+" "+grid.Step+" "+String.Join("\n",grid.Points.OrderBy(k=>k.Key).Select(k=>k.Key+" "+k.Value));
 }
 public void Paint(IntPtr host,Board board,FramePrefs prefs){
  if(disposed)return;
  if(updating){Schedule();return;}
  updating=true;
  try{ReleaseLayers();if(!disposed)Build(host,board,prefs);}
  finally{updating=false;if(disposed)Clear();}
 }
 void Build(IntPtr host,Board board,FramePrefs prefs){
  if(!prefs.Enabled)return;
  if(host==IntPtr.Zero)throw new Exception("Не удалось найти окно рабочего стола Проводника.");
  var area=board.Grid.Area;var step=board.Grid.Step;
  var visible=board.Items.Where(t=>area.Contains(t.At.X,t.At.Y)).ToList();
  Func<Board.Item,Rectangle> cell=t=>Cell(t.At,step);
  var occupied=visible.Select(cell).ToList();
  // Labels use individual sizes and a shared collision map.
  try{
   foreach(var g in visible.Where(t=>t.CanMove&&t.Group!="").GroupBy(t=>t.Group)){
    string group=g.Key;var style=prefs.Get(group);if(style.Hidden)continue;
    float fs=style.Font(step);
    var home=board.Grid.Screens[board.Grid.ScreenAt(g.First().At)];
    if(g.Any(t=>!home.Contains(t.At.X,t.At.Y)))continue;
    var box=g.Select(cell).Aggregate(Rectangle.Union);box.Intersect(home);
    if(box.Width<8||box.Height<8||visible.Any(t=>t.Group!=group&&box.IntersectsWith(cell(t))))continue;
    string title=style.Title(group,prefs.Locked);
    var badge=style.NoCaption?Rectangle.Empty:Caption(box,home,occupied,title,fs,style.Position);
    DesktopLayer frame;
    using(var bmp=Frame(box,group,style,false,null,fs))frame=new DesktopLayer(host,box,bmp,false);
    layers.Add(frame);Count++;
    if(badge.IsEmpty){if(!style.NoCaption)MissingCaptions++;continue;}
    occupied.Add(badge);
    DesktopLayer handle;
    using(var bmp=Frame(badge,group,style,true,title,fs))handle=new DesktopLayer(host,badge,bmp,!prefs.Locked);
    layers.Add(handle);CaptionCount++;
    if(style.Folded&&!prefs.Locked){
     frame.Reveal(false,false);
     if(style.Hover)handle.Hover=show=>frame.Reveal(show,style.Animate);
    }
    handle.Customize=()=>dispatcher.BeginInvoke(new Action(()=>{if(Customize!=null)Customize(group);}));
    int lastX=0,lastY=0;
    handle.Drag=(dx,dy,done)=>{
     if(style.Pinned)return;
     Dragging=!done;
     int x=(int)Math.Round((double)dx/step.X),y=(int)Math.Round((double)dy/step.Y);
     if(lastX!=x||lastY!=y){frame.Offset(x*step.X,y*step.Y);handle.Offset(x*step.X,y*step.Y);lastX=x;lastY=y;}
     if(done&&(x!=0||y!=0))dispatcher.BeginInvoke(new Action(()=>{
      if(!handle.Alive)return;
      frame.Offset(0,0);handle.Offset(0,0);lastX=lastY=0;
      ResizeMode=(Control.ModifierKeys&Keys.Shift)!=0;SnapMode=(Control.ModifierKeys&Keys.Control)!=0;
      try{if(Drop!=null)Drop(board,group,x,y);}finally{ResizeMode=SnapMode=false;}
     }));
    };
   }
   Signature=Fingerprint(board.Grid);Hook(host);
  }catch{ReleaseLayers();throw;}
 }
 public void Dispose(){
  if(disposed)return;
  disposed=true;debounce.Stop();Refresh=null;Drop=null;Customize=null;Clear();
 }
}