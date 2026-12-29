using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;

public class ThemePrefs {
 public int Mode; // 0 follows Windows, 1 light, 2 dark
 public string Accent="594BDB";
 public bool WindowsAccent;
 public ThemePrefs Copy(){return (ThemePrefs)MemberwiseClone();}
 public bool IsDark(bool systemDark){return Mode==0?systemDark:Mode==2;}
}
static class Theme {
 const string BaseKey=@"HKEY_CURRENT_USER\Software\Microsoft\Windows\";
 public static int Read(string key,string name,int fallback){
  try{return (int)Registry.GetValue(BaseKey+key,name,fallback);}catch{return fallback;}
 }
 public static bool SystemDark(){return Read(@"CurrentVersion\Themes\Personalize","AppsUseLightTheme",1)==0;}
 public static Color SystemAccent(){
  int n=Read("DWM","AccentColor",-1);
  if(n!=-1)return Color.FromRgb((byte)n,(byte)(n>>8),(byte)(n>>16));
  n=Read("DWM","ColorizationColor",0x594BDB);
  return Color.FromRgb((byte)(n>>16),(byte)(n>>8),(byte)n);
 }
 public static Color Hex(string value){
  int n;
  if(value==null||value.Length!=6||!int.TryParse(value,System.Globalization.NumberStyles.HexNumber,null,out n))n=0x594BDB;
  return Color.FromRgb((byte)(n>>16),(byte)(n>>8),(byte)n);
 }
 public static SolidColorBrush Brush(Color c){var b=new SolidColorBrush(c);b.Freeze();return b;}
 static Color Mix(Color a,Color b,double t){
  return Color.FromRgb((byte)(a.R*(1-t)+b.R*t),(byte)(a.G*(1-t)+b.G*t),(byte)(a.B*(1-t)+b.B*t));
 }
 static double Linear(byte c){double x=c/255.0;return x<=.04045?x/12.92:Math.Pow((x+.055)/1.055,2.4);}
 public static double Light(Color c){return .2126*Linear(c.R)+.7152*Linear(c.G)+.0722*Linear(c.B);}
 // Keep white text legible even for a yellow or white user accent.
 static Color Primary(Color c){
  while(Light(c)>.18)c=Mix(c,Colors.Black,.04);
  return c;
 }
 public static void Paint(Window window,bool dark,Color raw){
  var res=window.Resources;
  Color surface=Hex(dark?"1E222F":"FFFFFF"),accent=Primary(raw);
  Color link=accent;
  if(dark){while(Light(link)<.46)link=Mix(link,Colors.White,.11);}
  else while(Light(link)>.125)link=Mix(link,Colors.Black,.06);
  res["DarkMode"]=dark;
  res["Clear"]=Brushes.Transparent;
  res["Root"]=Brush(Hex(dark?"141722":"F5F6FB"));
  res["Surface"]=Brush(surface);
  res["Ink"]=Brush(Hex(dark?"F2F4FC":"20273E"));
  res["Body"]=Brush(Hex(dark?"DDE2F1":"36415C"));
  res["Muted"]=Brush(Hex(dark?"B1BAD0":"616D86"));
  res["Faint"]=Brush(Hex(dark?"99A4C0":"707D98"));
  res["Edge"]=Brush(Hex(dark?"3B4257":"DFE3EE"));
  res["Hover"]=Brush(Hex(dark?"292F40":"F5F6FC"));
  res["Link"]=Brush(link);res["Accent"]=Brush(accent);
  res["Tint"]=Brush(Mix(surface,link,dark?.17:.10));
  res["StartColor"]=Mix(accent,Colors.Black,.17);
  res["EndColor"]=Primary(Mix(accent,Colors.White,.11));
  res["Mid"]=Brush(Mix(accent,Colors.White,.43));
  res["Pale"]=Brush(Mix(accent,Colors.White,.8));
  Title(window,dark);
  foreach(var dialog in window.OwnedWindows.Cast<Window>().ToArray())Title(dialog,dark);
 }
 [DllImport("dwmapi.dll")]static extern int DwmSetWindowAttribute(IntPtr hwnd,int attribute,ref int value,int size);
 static void Title(Window window,bool dark){
  var hwnd=new WindowInteropHelper(window).Handle;if(hwnd==IntPtr.Zero)return;
  int v=dark?1:0;
  if(DwmSetWindowAttribute(hwnd,20,ref v,4)!=0)DwmSetWindowAttribute(hwnd,19,ref v,4);
 }
 public static void Caption(Window window){
  window.SourceInitialized+=delegate{Title(window,true.Equals(window.TryFindResource("DarkMode")));};
 }
 public static void Dialog(Window win,Window parent,string background){
  win.Resources.MergedDictionaries.Add(parent.Resources);
  win.SetResourceReference(Control.BackgroundProperty,background);
  win.SetResourceReference(Control.ForegroundProperty,"Ink");
  Caption(win);
 }
}
partial class App {
 bool dark,painted;
 Color accent;
 DispatcherTimer themeDelay;
 internal event Action<bool> ProfileChanged;
 void InitTheme(){
  if(s.Look==null)s.Look=new ThemePrefs();
  if(s.Look.Mode<0||s.Look.Mode>2)s.Look.Mode=0;
  Theme.Caption(w);
  Options("ThemeMode","Как в Windows|Светлая|Тёмная",s.Look.Mode);
  C("ThemeMode").SelectionChanged+=delegate{
   int mode=C("ThemeMode").SelectedIndex;
   if(!quiet&&mode>=0&&mode!=s.Look.Mode)UpdateLook(p=>p.Mode=mode);
  };
  var labels=new[]{"Фиолетовый","Синий","Бирюзовый","Зелёный","Оранжевый","Розовый"};
  int i=0;
  foreach(string color in new[]{"594BDB","1775D5","008884","328352","C0581E","C63776"}){
   string hex=color;
   var chip=new Button{Tag=hex,Width=31,Height=32,Margin=new Thickness(1,0,1,0),Padding=new Thickness(0),ToolTip=labels[i++]+"  #"+hex};
   chip.Content=new System.Windows.Shapes.Ellipse{Width=21,Height=21,Fill=Theme.Brush(Theme.Hex(hex))};
   System.Windows.Automation.AutomationProperties.SetName(chip,(string)chip.ToolTip);
   chip.Click+=delegate{Pick(hex);};
   Get<StackPanel>("Swatches").Children.Add(chip);
  }
  B("WinAccent").Click+=delegate{UpdateLook(p=>p.WindowsAccent=!p.WindowsAccent);};
  B("PickAccent").Click+=delegate{
   using(var dlg=new System.Windows.Forms.ColorDialog{FullOpen=true,Color=System.Drawing.Color.FromArgb(accent.R,accent.G,accent.B)}){
    if(dlg.ShowDialog()==System.Windows.Forms.DialogResult.OK)Pick((dlg.Color.ToArgb()&0xffffff).ToString("X6"));
   }
  };
  K("SplitFrames").IsChecked=s.Frames.Separate;
  K("SplitFrames").Click+=delegate{
   var next=s.Frames.Draft();next.Split(K("SplitFrames").IsChecked==true);
   ApplyFrames(next);K("SplitFrames").IsChecked=s.Frames.Separate;ThemeLabels();
  };
  B("EditProfile").Click+=delegate{Appearance("");};
  themeDelay=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(180)};
  themeDelay.Tick+=delegate{themeDelay.Stop();if(w.IsLoaded)ApplyTheme();};
  w.Closed+=delegate{themeDelay.Stop();};
  ApplyTheme();
 }
 void ScheduleTheme(){
  if(themeDelay==null||s.Look.Mode!=0&&!s.Look.WindowsAccent)return;
  themeDelay.Stop();themeDelay.Start();
 }
 void Pick(string value){UpdateLook(p=>{p.Accent=value;p.WindowsAccent=false;});}
 void UpdateLook(Action<ThemePrefs> change){
  var old=s.Look;
  s.Look=old.Copy();change(s.Look);
  try{Persist();}
  catch(Exception ex){
   s.Look=old;C("ThemeMode").SelectedIndex=old.Mode;
   Alert("Не удалось сохранить оформление. "+ex.Message);return;
  }
  ApplyTheme();
 }
 void ApplyTheme(){
  ApplyPalette(s.Look.IsDark(s.Look.Mode==0&&Theme.SystemDark()),s.Look.WindowsAccent?Theme.SystemAccent():Theme.Hex(s.Look.Accent));
 }
 internal void ApplyPalette(bool next,Color color){
  bool switchProfile=painted&&dark!=next&&s.Frames.Separate;
  if(!painted||dark!=next||accent!=color){
   dark=next;accent=color;painted=true;
   Theme.Paint(w,dark,accent);
  }
  ThemeLabels();
  if(switchProfile){
   if(ProfileChanged!=null)ProfileChanged(dark);
   RefreshFrames(true);
  }
 }
 void ThemeLabels(){
  bool custom=!s.Look.WindowsAccent;
  var buttons=Get<StackPanel>("Swatches").Children.Cast<Button>().ToArray();
  foreach(var b in buttons){
   bool selected=custom&&(string)b.Tag==s.Look.Accent;
   b.BorderThickness=new Thickness(selected?2:0);
   b.SetResourceReference(Control.BorderBrushProperty,"Link");
  }
  B("WinAccent").SetResourceReference(Control.BackgroundProperty,custom?"Surface":"Tint");
  B("WinAccent").SetResourceReference(Control.BorderBrushProperty,custom?"Edge":"Link");
  B("WinAccent").ToolTip=custom?"Следовать за цветом Windows":"Вернуть свой акцентный цвет";
  B("PickAccent").SetResourceReference(Control.BorderBrushProperty,custom&&!buttons.Any(b=>(string)b.Tag==s.Look.Accent)?"Link":"Edge");
  Get<System.Windows.Shapes.Ellipse>("CurrentAccent").Fill=Theme.Brush(accent);
  L("ThemeStatus").Text=(dark?"Тёмная тема":"Светлая тема")+"   ·   #"+accent.ToString().Substring(3)+"   ·   "+(s.Frames.Separate?(dark?"Ночные рамки":"Дневные рамки"):"Общие рамки");
 }
}
