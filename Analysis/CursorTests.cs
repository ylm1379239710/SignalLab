using System;
using System.IO;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.Text;
using System.Windows.Forms;

partial class Scope {
 internal void PinGesture(int start,int end,bool shift=false){
  Refresh();
  int y=box.Top+box.Height/2;
  int x=(int)Math.Round(PX(X[start])),dest=(int)Math.Round(PX(X[end]));
  var downEvent=new MouseEventArgs(MouseButtons.Left,1,x,y,0);
  if(shift)HandlePin(downEvent,true);else OnMouseDown(downEvent);
  if(end!=start)OnMouseMove(new MouseEventArgs(MouseButtons.Left,0,dest,y,0));
  OnMouseUp(new MouseEventArgs(MouseButtons.Left,1,dest,y,0));
  Refresh();
 }
 internal int TagCount(){Refresh();return tags.Count;}
}
partial class MainForm {
 internal void TestCursors(string dir){
  Action<bool,string> check=(ok,what)=>{if(!ok)throw new Exception("游标测试失败 "+what);};
  Demo();Application.DoEvents();
  var scope=cards[Current()].Plot;
  check(!measurements.Visible&&!clock.Placing&&pinTool.Visible&&drawTool.Visible,"默认工具栏");
  var menu=pinTool.Owner.Items.OfType<ToolStripDropDownButton>().First(group=>group.Text=="视图");
  for(int i=0;i<2;i++){
   menu.ShowDropDown();
   check(menu.DropDownItems.Count>=7&&menu.DropDown.Visible,"视图菜单 "+i+" / "+menu.DropDownItems.Count+" / "+menu.DropDown.Visible);
   menu.HideDropDown();Application.DoEvents();
  }
  pinTool.PerformButtonClick();
  check(clock.Placing,"放置开关");
  scope.PinGesture(52,52);
  scope.PinGesture(146,146);
  check(clock.Pins.Count==2&&clock.Reference.Name=="A"&&measurements.Visible,"连续放置");
  OnKeyDown(new KeyEventArgs(Keys.Escape));
  check(!clock.Placing,"Esc");
  scope.PinGesture(364,364,true);
  var a=clock.Pins[0];var b=clock.Pins[1];var c=clock.Pins[2];
  check(a.Index==52&&b.Index==146&&c.Index==364&&c.Name=="C","吸附采样点");
  scope.PinGesture(146,186);
  check(b.Index==186&&clock.ActivePin==b&&clock.Reference==a,"拖动 B");
  scope.PinGesture(52,52,true);
  check(clock.Pins.Count==3&&clock.ActivePin==a,"重复采样");
  clock.Track(364);OnKeyDown(new KeyEventArgs(Keys.M));
  check(clock.ActivePin==c&&clock.Pins.Count==3,"M");
  probeSignal.SelectedItem="速度";
  double[] y=data.Get("速度");
  check(pinList.Items.Count==3&&pinList.Items[1].SubItems[2].Text==ShortNumber(y[186]),"表格数值");
  check(Math.Abs(clock.Delta(data.T)-31.2)<1e-9&&clock.Delta(y)==y[364]-y[52]&&difference.Text.Contains("C − A"),"差值");
  check(cards.Values.All(card=>card.Plot.TagCount()==3),"多图同步");
  var original=Size;
  Size=MinimumSize;Application.DoEvents();
  check(measurements.Visible&&pinList.ClientSize.Height>=90&&columns.ClientSize.Height>140&&
    pinTool.Placement==ToolStripItemPlacement.Main&&drawTool.Placement==ToolStripItemPlacement.Main,"小窗口");
  using(var small=new Bitmap(Width,Height)){
   DrawToBitmap(small,new Rectangle(0,0,Width,Height));
   small.Save(Path.Combine(dir,"cursor-small.png"),ImageFormat.Png);
  }
  Size=original;Application.DoEvents();
  pinTool.ShowDropDown();Application.DoEvents();
  check(pinTool.DropDownItems.Count>6,"游标菜单");pinTool.HideDropDown();
  clock.Track(364);Application.DoEvents();
  using(var image=new Bitmap(Width,Height)){
   DrawToBitmap(image,new Rectangle(0,0,Width,Height));
   image.Save(Path.Combine(dir,"cursors.png"),ImageFormat.Png);
  }
  phase.SelectedIndex=1;Application.DoEvents();
  check(clock.Pins.Count==3&&scope.TagCount()==1&&pinList.Items[0].Text.Contains("*"),"阶段内外");
  LocatePin(c);
  check(phase.SelectedIndex==0&&clock.Index==364&&clock.Locked,"双击定位");
  clock.Range(10,20);check(scope.TagCount()==1,"缩放");
  clock.Reset();clock.SetReference(b);
  check(clock.ActivePin==c&&clock.Delta(y)==y[364]-y[186],"更换基准");
  probeSignal.SelectedItem="位移";
  check(pinList.Items[1].SubItems[2].Text==ShortNumber(data.Get("位移")[186]),"切换信号");
  var rows=PinRows().ToArray();
  File.WriteAllLines(Path.Combine(dir,"cursors.csv"),rows,Encoding.UTF8);
  check(rows.Length==4&&rows[3].StartsWith("C,B,36.4,")&&rows[3].Split(',')[5]==Data.Num(y[364]-y[186]),"CSV 导出");
  plan.Cursors=PinSnapshot();
  string file=Path.Combine(dir,"cursors.json");Plot.Write(file,plan);
  Apply(Plot.Read(file));Application.DoEvents();
  check(clock.Pins.Count==3&&clock.Reference.Name=="B"&&clock.ActivePin.Name=="C"&&clock.Pins[0].Index==52,"模板恢复");
  Current().X="目标速度";Current().Dots=true;Preview();Application.DoEvents();
  check(cards[Current()].Plot.TagCount()==3,"XY 图");
  OnKeyDown(new KeyEventArgs(Keys.Delete));
  check(clock.Pins.Count==2&&clock.Reference.Name=="B"&&clock.ActivePin.Name=="A","删除");
  Undo();check(clock.Pins.Count==2&&clock.Reference.Name=="B","撤销保留");
  clock.RemovePin(clock.Reference);check(clock.Pins.Count==1&&clock.Reference.Name=="A","基准递补");
  clock.ClearPins();check(clock.ActivePin==null&&!measurements.Visible,"清空");
  Check(false);columns.Items[0].Checked=true;columns.Items[1].Checked=true;
  check(drawTool.Text.Contains("(2)"),"多选出图计数");
  var count=cards.Count;drawTool.PerformButtonClick();
  check(cards.Count==count+1&&Current().Columns.Length==2,"一键出图");
  Check(false);drawTool.PerformButtonClick();
  check(cards.Count==count+2&&Current().Columns.Length==0,"空白视图");
  for(int j=0;j<27;j++)clock.AddPin(j);
  check(clock.ActivePin.Name=="AA"&&pinList.Items.Count==27,"超过 26 条");
  LoadFile(Path.Combine(Root,"demo.csv"));
  check(clock.Pins.Count==0&&!measurements.Visible,"更换数据");
  var timed=Path.Combine(dir,"timestamp.csv");
  File.WriteAllText(timed,"time,反馈\n1700000000,1\n1700000000.125,\n1700000000.25,3\n",Encoding.UTF8);
  LoadFile(timed);
  clock.AddPin(0);clock.AddPin(1);
  cards[Current()].readingsButton.PerformClick();
  cards[Current()].Plot.VerifyReadings(1,2);
  check(pinList.Items[1].SubItems[1].Text==ShortNumber(.125)&&pinList.Items[1].SubItems[2].Text=="—","长时间戳与空值");
  check(difference.Text.EndsWith("—")&&PinRows().Last().EndsWith(",,"),"缺失值导出");
  var saved=PinSnapshot();
  saved.Add(new CursorStamp{Id=3,Time=1700000000.1});
  clock.ClearPins();RestorePins(saved);
  check(clock.Pins.Count==2,"跳过未匹配的时间");
  OpenData(timed,Data.Load(timed,null,1,true),1,true);
  clock.AddPin(0);clock.AddPin(2);
  cards[Current()].readingsButton.PerformClick();
  cards[Current()].Plot.VerifyReadings(2,2);
  check(difference.Text.Contains("2 点")&&pinList.Columns[1].Text=="序号","样本序号");
  clock.ShowPinMenu(pinList,new Point(20,20),clock.ActivePin);
  pinMenu.Items.Cast<ToolStripItem>().Single(x=>x.Text=="将 B 设为基准").PerformClick();
  pinMenu.Close();
  check(clock.Reference.Name=="B"&&clock.ActivePin.Name=="A","右键操作");
  Application.DoEvents();
 }
}
