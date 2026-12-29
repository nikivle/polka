
using System;
using System.Text;
using System.Linq;
using System.Collections.Generic;
using System.Runtime.InteropServices;

[ComImport,Guid("85CB6900-4D95-11CF-960C-0080C7F4EE85"),InterfaceType(ComInterfaceType.InterfaceIsDual)]
interface ShellWindows {
 void get_Count(); void Item(); void Enum(); void Register(); void RegisterPending(); void Revoke(); void OnNavigate(); void OnActivated();
 [return: MarshalAs(UnmanagedType.IDispatch)] object FindWindowSW([In] ref object location, [In] ref object root, int type, out int hwnd, int flags);
}
[ComImport,Guid("6D5140C1-7436-11CE-8034-00AA006009FA"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface Provider {
 [return: MarshalAs(UnmanagedType.Interface)] Browser QueryService(ref Guid service,ref Guid iid);
}
[ComImport,Guid("000214E2-0000-0000-C000-000000000046"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface Browser {
 void GetWindow(); void Help(); void InsertMenus(); void SetMenu(); void RemoveMenus(); void Status(); void Enable(); void Translate(); void Browse(); void GetStream(); void Control(); void Send();
 [return: MarshalAs(UnmanagedType.Interface)] View QueryActiveShellView();
}
[ComImport,Guid("000214E3-0000-0000-C000-000000000046"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface View {IntPtr GetWindow();}
[ComImport,Guid("CDE725B0-CCC9-4519-917E-325D72FAB4CE"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface FolderView {
 void Mode(); void SetMode(); void Folder(); IntPtr Item(int i); int ItemCount(uint flags); void Items(); void Mark(); void Focused();
 void GetItemPosition(IntPtr p,out XY pt); void Spacing(out XY pt); void DefaultSpacing();
 [PreserveSig] int GetAutoArrange();
 void SelectItem();
 void SelectAndPositionItems(int count, [In,MarshalAs(UnmanagedType.LPArray,SizeParamIndex=0)] IntPtr[] p, [In,MarshalAs(UnmanagedType.LPArray,SizeParamIndex=0)] XY[] pt, uint flags);
}
[StructLayout(LayoutKind.Sequential)]
public struct XY {public int X,Y; public override string ToString(){return X+" × "+Y;}}

class DesktopView:IDisposable {
 [DllImport("shell32.dll",CharSet=CharSet.Unicode)] static extern bool SHGetPathFromIDList(IntPtr pidl,StringBuilder path);
 [DllImport("shell32.dll")] static extern int SHGetNameFromIDList(IntPtr pidl,uint type,out IntPtr name);
 static string ShellName(IntPtr pidl,uint type){
  IntPtr name;
  if(SHGetNameFromIDList(pidl,type,out name)<0||name==IntPtr.Zero)return "";
  try{return Marshal.PtrToStringUni(name);}finally{Marshal.FreeCoTaskMem(name);}
 }
 public string NameOf(string path){return ShellName(ids[path],0);}
 FolderView v;
 Dictionary<string,IntPtr> ids=new Dictionary<string,IntPtr>(StringComparer.OrdinalIgnoreCase);
 public Dictionary<string,XY> Points=new Dictionary<string,XY>(StringComparer.OrdinalIgnoreCase);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr parent,IntPtr after,string type,string title);
 [DllImport("user32.dll")]static extern IntPtr GetShellWindow();
 [DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr handle,out uint process);
 static IntPtr DesktopList(View view){
  IntPtr window=IntPtr.Zero;
  try{window=view.GetWindow();}
  catch(COMException error){if(error.ErrorCode!=unchecked((int)0x800706B5))throw;}
  if(window!=IntPtr.Zero){
   var direct=FindWindowEx(window,IntPtr.Zero,"SysListView32",null);
   if(direct!=IntPtr.Zero)return direct;
  }
  // Some Explorer sessions expose the folder view but cannot marshal IShellView.GetWindow.
  var shell=GetShellWindow();uint owner;
  if(shell==IntPtr.Zero||GetWindowThreadProcessId(shell,out owner)==0)return IntPtr.Zero;
  IntPtr worker=IntPtr.Zero;
  for(int n=0;n<128;n++){
   IntPtr parent=n==0?shell:(worker=FindWindowEx(IntPtr.Zero,worker,"WorkerW",null));
   if(parent==IntPtr.Zero)break;
   var folder=FindWindowEx(parent,IntPtr.Zero,"SHELLDLL_DefView",null);
   if(folder==IntPtr.Zero)continue;
   var list=FindWindowEx(folder,IntPtr.Zero,"SysListView32",null);
   uint pid;
   if(list!=IntPtr.Zero&&GetWindowThreadProcessId(list,out pid)!=0&&pid==owner)return list;
  }
  return IntPtr.Zero;
 }
 public IntPtr ListHandle;
 public bool Auto;
 public XY Step;
 public Dictionary<string,IntPtr> Items {get{return ids;}}
 public DesktopView(){
  try{
   var windows=(ShellWindows)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("9BA05972-F6A8-11CF-A442-00A0C90A8F39")));
   object loc=0,root=null; int h;
   var provider=(Provider)windows.FindWindowSW(ref loc,ref root,8,out h,1);
   var sid=new Guid("4C96BE40-915C-11CF-99D3-00AA004AE837"); var iid=typeof(Browser).GUID;
   var browser=provider.QueryService(ref sid,ref iid);
   var active=browser.QueryActiveShellView();v=(FolderView)active;
   ListHandle=DesktopList(active);
   int hr=v.GetAutoArrange(); Marshal.ThrowExceptionForHR(hr); Auto=hr==0;
   v.Spacing(out Step);int n=v.ItemCount(2);
   for(int i=0;i<n;i++){
    IntPtr pidl=v.Item(i); if(pidl==IntPtr.Zero)continue;
    try{
     StringBuilder path=new StringBuilder(520);
     if(!SHGetPathFromIDList(pidl,path)||path.Length==0||ids.ContainsKey(path.ToString())){
      string key=ShellName(pidl,0x80028000);
      if(String.IsNullOrEmpty(key))key=ShellName(pidl,0);
      if(String.IsNullOrEmpty(key)||ids.ContainsKey("::Shell:"+key))throw new Exception("Не удалось определить системный значок.");
      path.Clear();path.Append("::Shell:"+key);
     }
     XY pt; v.GetItemPosition(pidl,out pt);
     Points.Add(path.ToString(),pt); ids.Add(path.ToString(),pidl); pidl=IntPtr.Zero;
    }finally{Marshal.FreeCoTaskMem(pidl);}
   }
  }catch{Dispose();throw;}
 }
 public void Place(Dictionary<string,XY> targets){
  if(Auto)throw new Exception("Отключите «Вид → Упорядочить значки автоматически» в контекстном меню рабочего стола.");
  var paths=targets.Keys.ToList();
  if(paths.Any(p=>!ids.ContainsKey(p)))throw new Exception("Состав рабочего стола изменился. Обновите список.");
  if(paths.Count>0)v.SelectAndPositionItems(paths.Count,paths.Select(p=>ids[p]).ToArray(),paths.Select(p=>targets[p]).ToArray(),0x80);
 }
 public void Dispose(){foreach(var ptr in ids.Values)Marshal.FreeCoTaskMem(ptr);ids.Clear();}
}