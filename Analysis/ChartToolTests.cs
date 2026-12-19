using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Windows.Forms;

partial class Scope {
 internal void VerifyReadings(int rows,int columns){
  Refresh();
  if(readArea.IsEmpty||rowCount<rows||colCount<columns||box.Height<25||readArea.Bottom>=box.Top)
   throw new Exception("图上读数布局 "+Size+" / "+rowCount+" × "+colCount+" / "+box);
  foreach(var pin in Clock.Pins){
   if(ReadTime(pin)!=Data.Num(D.T[pin.Index]))throw new Exception("游标时间 "+pin.Name);
   foreach(string key in Chart.Columns){
    double v=D.Get(key)[pin.Index];string expected=Data.Ok(v)?v.ToString("G7"):"—";
    if(ReadValue(pin,key)!=expected)throw new Exception("游标曲线值 "+key);
   }
  }
 }
 internal void TestReadingScroll(){
  Refresh();
  int old=readLeft;
  var prev=readArrows.First(pair=>pair.Value.X<0).Key;
  OnMouseDown(new MouseEventArgs(MouseButtons.Left,1,prev.Left+4,prev.Top+5,0));
  Refresh();
  if(readLeft>=old)throw new Exception("横向翻页失败");
  var next=readArrows.First(pair=>pair.Value.Y>0).Key;
  OnMouseDown(new MouseEventArgs(MouseButtons.Left,1,next.Left+5,next.Top+3,0));
  Refresh();
  if(readTop==0)throw new Exception("纵向翻页失败");
  OnMouseWheel(new MouseEventArgs(MouseButtons.None,0,readArea.Left+2,readArea.Top+3,120));
  Refresh();
  if(readTop!=0&&rowCount==1)throw new Exception("读数滚轮失败");
 }
}
partial class MainForm {
 void ScreenImage(string folder,string file){
  Application.DoEvents();
  using(var image=new Bitmap(Width,Height)){
   DrawToBitmap(image,new Rectangle(0,0,Width,Height));
   image.Save(Path.Combine(folder,file+".png"),ImageFormat.Png);
  }
 }
 internal void TestChartTools(string dir){
  Action<bool,string> check=(ok,what)=>{if(!ok)throw new Exception("图表工具测试失败 "+what);};
  Demo();Application.DoEvents();
  var card=cards[Current()];var plot=card.Plot;
  card.readingsButton.PerformClick();plot.Refresh();
  check(card.Spec.ShowReadings&&cards.Values.Count(x=>x.Spec.ShowReadings)==1,"独立开关");
  plot.PinGesture(52,52,true);plot.PinGesture(182,182,true);plot.PinGesture(364,364,true);
  plot.PinGesture(182,186);
  check(clock.Pins.Count==3&&clock.Pins[1].Index==186,"打开读数后拖动");
  card.AllReadings(true);
  check(cards.Values.All(t=>t.Spec.ShowReadings),"同步读数开关");
  SelectView(card.Spec,true);clock.Track(364);clock.SelectPin(clock.Pins[2]);
  foreach(var tile in cards.Values)tile.Plot.VerifyReadings(tile.Spec.Columns.Length,3);
  ScreenImage(dir,"readings");
  var normal=Size;Size=MinimumSize;Application.DoEvents();
  foreach(var tile in cards.Values){
   tile.Plot.VerifyReadings(tile.Spec.Columns.Length,3);
   check(tile.readingsButton.Left>30&&tile.deleteButton.Right<=tile.Width,"按钮边界");
  }
  ScreenImage(dir,"readings-small");
  Size=normal;Application.DoEvents();
  double span=clock.Right-clock.Left;
  card.zoomInButton.PerformClick();check(clock.Right-clock.Left<span,"放大");
  card.zoomOutButton.PerformClick();check(Math.Abs(clock.Right-clock.Left-span)<1e-6,"缩小");
  card.zoomInButton.PerformClick();card.resetButton.PerformClick();
  check(clock.Right-clock.Left==span&&clock.Pins.Count==3,"复位");
  card.sizeButton.PerformClick();check(enlarged==card.Spec&&card.Size==view.Size,"放大视图");
  card.sizeButton.PerformClick();check(enlarged==null&&card.Width<=view.Width,"还原视图");
  card.readingsButton.PerformClick();check(!card.Spec.ShowReadings&&clock.Pins.Count==3,"关闭读数保留标记");
  card.readingsButton.PerformClick();
  var original=card.Spec;var firstPeer=plan.Charts[1];
  card.deleteButton.PerformClick();
  check(cards.Count==2&&restoreChart.Visible&&!plan.Charts.Contains(original)&&data.Y.ContainsKey("速度"),"删除图表");
  cards[firstPeer].deleteButton.PerformClick();restoreChart.PerformClick();
  check(Current()==firstPeer&&cards.Count==2,"恢复上一张图");
  OnKeyDown(new KeyEventArgs(Keys.Control|Keys.Z));
  check(Current()==original&&cards.Count==3&&!restoreChart.Visible&&clock.Pins.Count==3&&original.ShowReadings,"恢复原图");
  plan.Cursors=PinSnapshot();
  string template=Path.Combine(dir,"readings.json");Plot.Write(template,plan);
  Apply(Plot.Read(template));Application.DoEvents();
  check(cards.Values.All(t=>t.Spec.ShowReadings)&&clock.Pins.Count==3,"模板保存");
  card=cards[Current()];plot=card.Plot;
  card.Spec.X="加速度X";card.Spec.Dots=true;Preview();Application.DoEvents();plot.VerifyReadings(4,3);
  double start=clock.Left,end=clock.Right;card.zoomInButton.PerformClick();
  check(clock.Left==start&&clock.Right==end,"XY 横轴独立");
  card.resetButton.PerformClick();
  card.Spec.X=null;card.Spec.Dots=false;
  AddTo(card.Spec,Signals());ArrangeAll("vertical");Application.DoEvents();
  for(int n=0;n<24;n++)clock.AddPin(100+n*5);
  plot.VerifyReadings(1,1);plot.TestReadingScroll();
  clock.ClearPins();plot.Refresh();check(plot.TagCount()==0,"清空读数");
  AddBlank();card=cards[Current()];
  check(!card.readingsButton.Visible&&!card.zoomInButton.Visible&&card.deleteButton.Visible,"空白视图");
  card.deleteButton.PerformClick();Demo();check(!restoreChart.Visible,"切换文件清空恢复列表");
 }
}
