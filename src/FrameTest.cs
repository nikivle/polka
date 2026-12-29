
using System;
using System.Windows.Forms;
using System.Drawing;
using System.Linq;
using System.Collections.Generic;
class FrameTest{
 [STAThread]static void Main(){
  var form=new Form{Text="Тест рамок",StartPosition=FormStartPosition.CenterScreen,ClientSize=new Size(750,500),BackColor=Color.FromArgb(29,43,77)};
  var s=new Settings();
  var items=Enumerable.Range(0,3).Select(i=>new Entry{Category="Пример",PathName="demo"+i,Point=new XY{X=16+93*i,Y=2}}).ToList();
  var grid=new GridLayout(new Rectangle(0,0,750,500),new XY{X=93,Y=122},items.ToDictionary(t=>t.PathName,t=>t.Point));
  var draft=new Board(grid,items,new HashSet<string>(grid.Points.Keys),0,1,false);
  int n=0;
  var overlay=new DesktopFrames();
  form.Paint+=(o,e)=>{foreach(var t in draft.Items)e.Graphics.FillEllipse(Brushes.Gold,t.At.X,t.At.Y+13,56,56);};
  form.MouseClick+=delegate{form.Text="Клик дошёл · "+(++n);};
  form.Shown+=delegate{overlay.Paint(form.Handle,draft,s.Frames);};
  overlay.Drop=(b,g,x,y)=>{
   if(draft.Move(g,x,y)==null){form.Text="Перенос "+x+" × "+y;form.Invalidate();overlay.Paint(form.Handle,draft,s.Frames);}
  };
  overlay.Customize=g=>form.Text="Меню "+g;
  form.FormClosing+=delegate{overlay.Dispose();};
  Application.Run(form);
 }
}