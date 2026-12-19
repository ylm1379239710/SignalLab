using System.IO;
using System;
using System.Drawing;
using System.Linq;
using System.Collections.Generic;
using System.Windows.Forms;

// Positions use fractions of the visible workspace. Y may exceed one page.
partial class ViewCard : Panel {
 public readonly PanelSpec Spec;
 public Scope Plot;
 public Action FormatChart, SelectCard, ToggleSize, CloseCard, RemoveCard, Settings, CloneCard, Fill;
 public Action<string> DropKey;
 public Action<Rectangle> MoveCard;
 public Func<Rectangle> BoardBounds;
 public Action<string> LoadCsv;
 readonly Label caption,grip;
 readonly Panel bar;
 bool maximized;
 readonly ContextMenuStrip actions=new ContextMenuStrip();
 readonly ToolTip tips=new ToolTip();
 Label blank;
 Point origin;
 Rectangle initial;
 bool moving;
 public ViewCard(PanelSpec spec){
  Spec=spec;
  DoubleBuffered=true;Padding=new Padding(1);BackColor=Color.FromArgb(205,218,230);
  bar=new Panel{Dock=DockStyle.Top,Height=31};
  caption=new Label{Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true,Cursor=Cursors.SizeAll,UseMnemonic=false};
  tips.SetToolTip(caption,"拖动调整位置，双击放大或还原，右键设置曲线");
  bar.Controls.Add(caption);
  AddChartTools();
  var format=actions.Items.Add("坐标轴与出图样式…",null,(o,e)=>FormatChart());
  actions.Items.Add("曲线设置…",null,(o,e)=>Settings());
  actions.Items.Add("复制视图",null,(o,e)=>CloneCard());
  var resize=actions.Items.Add("放大视图",null,(o,e)=>ToggleSize());
  actions.Items.Add(new ToolStripSeparator());
  actions.Items.Add("收起视图",null,(o,e)=>CloseCard());
  actions.Opening+=(o,e)=>{SelectCard();format.Enabled=Plot!=null;resize.Text=maximized?"还原大小":"放大视图";};
  caption.ContextMenuStrip=actions;
  Controls.Add(bar);
  grip=new Label{Size=new Size(18,18),BackColor=Color.White,Cursor=Cursors.SizeNWSE};
  grip.Paint+=(o,e)=>{
   using(var edge=new Pen(Color.FromArgb(94,135,173),1.5f))
    for(int i=3;i<=13;i+=5)e.Graphics.DrawLine(edge,i,15,15,i);
  };
  tips.SetToolTip(grip,"拖动调整大小");
  Controls.Add(grip);grip.BringToFront();
  Wire(caption,false);Wire(grip,true);
  caption.DoubleClick+=(o,e)=>{caption.Capture=false;ToggleSize();};
  AcceptDrop(caption);AcceptDrop(this);
 }
 void PlaceGrip(Control host){
  grip.Parent=host;
  grip.Location=new Point(host.Width-grip.Width,host.Height-grip.Height);
  grip.Anchor=AnchorStyles.Right|AnchorStyles.Bottom;
  grip.BringToFront();
 }
 protected override void Dispose(bool disposing){if(disposing){if(titleFace!=null)titleFace.Dispose();tips.Dispose();actions.Dispose();}base.Dispose(disposing);}
 void AcceptDrop(Control target){
  target.AllowDrop=true;
  target.DragEnter+=(o,e)=>{if(e.Data.GetDataPresent(DataFormats.FileDrop)||e.Data.GetDataPresent(SignalLabInfo.SignalFormat))e.Effect=DragDropEffects.Copy;};
  target.DragDrop+=(o,e)=>{
   if(e.Data.GetDataPresent(DataFormats.FileDrop))LoadCsv(((string[])e.Data.GetData(DataFormats.FileDrop))[0]);
   else if(e.Data.GetDataPresent(SignalLabInfo.SignalFormat)&&!(target is Scope))DropKey((string)e.Data.GetData(SignalLabInfo.SignalFormat));
  };
 }
 public void UpdateCard(TimeView clock,bool active,bool full){
  UpdateTitleFont();caption.Text="   "+Spec.Title;
  Highlight(active,full);
  if(Spec.Columns.Length==0){
   if(Plot!=null){grip.Parent=this;Plot.Dispose();Plot=null;}
   if(blank==null){
    blank=new Label{BackColor=Color.White,ForeColor=Color.FromArgb(68,103,141),TextAlign=ContentAlignment.MiddleCenter,Dock=DockStyle.Fill,Cursor=Cursors.Hand};
    blank.Click+=(o,e)=>{SelectCard();Fill();};AcceptDrop(blank);Controls.Add(blank);blank.BringToFront();PlaceGrip(blank);
   }
   blank.Text=clock.Data==null?"拖入数据或工程，或点击打开":"＋  拖入信号或点击选择数据列";
  }else{
   if(blank!=null){grip.Parent=this;blank.Dispose();blank=null;}
   if(Plot==null){
    Plot=new Scope(clock,Spec){ActivateView=()=>SelectCard(),FormatAxis=()=>FormatChart(),LegendChanged=SyncChartTools,AddSignal=key=>DropKey(key)};
    AcceptDrop(Plot);Controls.Add(Plot);Plot.BringToFront();PlaceGrip(Plot);
   }else Plot.RefreshLayer();
  }
 }
 public void Highlight(bool active,bool full){
  BackColor=active?Color.FromArgb(193,211,232):Color.FromArgb(219,229,239);
  bar.BackColor=active?SignalLabStyle.Wash:Color.FromArgb(249,251,253);
  caption.ForeColor=active?Color.FromArgb(9,84,161):Color.FromArgb(44,69,95);
  maximized=full;grip.Visible=!full;
  SyncChartTools();
  caption.Cursor=full?Cursors.Hand:Cursors.SizeAll;
 }
 void Wire(Control handle,bool sizing){
  handle.MouseDown+=(o,e)=>{
   if(e.Button!=MouseButtons.Left)return;
   SelectCard();
   if(maximized||e.Clicks>1)return;
   origin=handle.PointToScreen(e.Location);initial=Bounds;moving=true;handle.Capture=true;
  };
  handle.MouseMove+=(o,e)=>{
   if(!moving||!handle.Capture)return;
   var point=handle.PointToScreen(e.Location);
   int dx=point.X-origin.X,dy=point.Y-origin.Y;
   if(Math.Abs(dx)+Math.Abs(dy)<4&&Bounds==initial)return;
   Shift(initial,dx,dy,sizing);
  };
  handle.MouseUp+=(o,e)=>{moving=false;handle.Capture=false;};
  handle.MouseCaptureChanged+=(o,e)=>{if(!handle.Capture)moving=false;};
 }
 internal void Shift(Rectangle start,int dx,int dy,bool sizing){
  var b=BoardBounds();
  if(sizing){
   start.Width=Math.Max(295,Math.Min(b.Right-start.X,start.Width+dx));
   start.Height=Math.Max(168,Math.Min(Parent.ClientSize.Height,start.Height+dy));
  }else{
   start.X=Math.Max(0,Math.Min(b.Width-start.Width,start.X+dx));
   start.Y=Math.Max(b.Top,Math.Min(b.Bottom-42,start.Y+dy));
  }
  MoveCard(start);
 }
 internal void SimulateDrag(bool sizing,int dx,int dy){
  var handle=sizing?grip:caption;
  if(!handle.Visible||!handle.Parent.ClientRectangle.Contains(handle.Bounds))
   throw new Exception("拖动区域不可见 "+handle.Bounds+" "+handle.Parent.ClientRectangle);
  foreach(string evt in new[]{"OnMouseDown","OnMouseMove","OnMouseUp"}){
   var at=evt=="OnMouseDown"?new Point(5,5):new Point(5+dx,5+dy);
   var method=typeof(Control).GetMethod(evt,System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
   method.Invoke(handle,new object[]{new MouseEventArgs(MouseButtons.Left,1,at.X,at.Y,0)});
  }
 }
}

partial class MainForm {
 readonly Panel view=new Panel{Dock=DockStyle.Fill,AllowDrop=true};
 readonly Panel boardHost=new Panel{Dock=DockStyle.Fill};
 readonly VScrollBar boardScroll=new VScrollBar{Dock=DockStyle.Right,Visible=false,SmallChange=55};
 readonly Dictionary<PanelSpec,ViewCard> cards=new Dictionary<PanelSpec,ViewCard>();
 readonly Label welcome=new Label{Dock=DockStyle.Fill,BackColor=Color.White,TextAlign=ContentAlignment.MiddleCenter,ForeColor=Color.SlateGray,AllowDrop=true};
 PanelSpec enlarged;
 bool layingOut;
 const int Gap=9;
 int PageWidth{get{return Math.Max(300,boardHost.ClientSize.Width);}}
 int PageHeight{get{return Math.Max(170,boardHost.ClientSize.Height);}}
 PanelSpec ActiveChart{get{return plan.Active>=0&&plan.Active<plan.Charts.Count?plan.Charts[plan.Active]:null;}}
 void InitBoard(){
  boardHost.Controls.Add(view);boardHost.Controls.Add(boardScroll);
  startPanel=new StartPanel(()=>Guard(()=>LoadFile(Open(Openable).FirstOrDefault())),()=>Guard(Demo),()=>Guard(FindAction));
  view.Controls.Add(welcome);view.Controls.Add(startPanel);
  boardHost.Resize+=(o,e)=>Arrange();
  boardScroll.ValueChanged+=(o,e)=>Arrange();
  foreach(var target in new Control[]{view,welcome,startPanel}){
   target.DragEnter+=(o,e)=>{if(e.Data.GetDataPresent(SignalLabInfo.SignalFormat)||e.Data.GetDataPresent(DataFormats.FileDrop))e.Effect=DragDropEffects.Copy;};
   target.DragDrop+=(o,e)=>Guard(()=>{
    if(e.Data.GetDataPresent(SignalLabInfo.SignalFormat))AddView(new[]{(string)e.Data.GetData(SignalLabInfo.SignalFormat)},null);
    else if(e.Data.GetDataPresent(DataFormats.FileDrop))LoadFile(((string[])e.Data.GetData(DataFormats.FileDrop))[0]);
   });
  }
  view.DoubleClick+=(o,e)=>AddBlank();
  welcome.Click+=(o,e)=>Guard(()=>{if(data==null)LoadFile(Open(Openable).FirstOrDefault());else AddBlank();});
  welcome.Cursor=Cursors.Hand;welcome.Font=new Font(Font.FontFamily,12);
 }
 void JumpTo(PanelSpec target){
  if(target.Parked){target.Parked=false;enlarged=null;RefreshCharts(plan.Charts.IndexOf(target));}
  else SelectView(target,true);
 }
 void SelectView(PanelSpec chart,bool reveal){
  if(chart==null||chart.Parked||!cards.ContainsKey(chart))return;
  int index=plan.Charts.IndexOf(chart);
  plan.Active=index;UpdateToolbar();
  if(enlarged!=null&&chart!=enlarged){enlarged=chart;Arrange();}
  foreach(var pair in cards)pair.Value.Highlight(pair.Key==chart,pair.Key==enlarged);
  var tile=cards[chart];tile.BringToFront();
  if(reveal&&boardScroll.Visible){
   int offset=boardScroll.Value;
   if(tile.Top<0)offset+=tile.Top;
   else if(tile.Bottom>PageHeight)offset+=tile.Bottom-PageHeight;
   boardScroll.Value=Math.Max(0,Math.Min(boardScroll.Maximum-boardScroll.LargeChange+1,offset));
  }
 }
 void ToggleView(PanelSpec spec){
  enlarged=enlarged==spec?null:spec;
  Arrange();SelectView(spec,true);
 }
 ViewBox StoreBounds(Rectangle bounds){
  return new ViewBox{X=(double)bounds.X/PageWidth,Y=(double)(bounds.Y+boardScroll.Value)/PageHeight,
   W=(double)bounds.Width/PageWidth,H=(double)bounds.Height/PageHeight};
 }
 void SetBoundsFor(PanelSpec chart,Rectangle bounds){
  if(enlarged!=null)return;
  if(plan.Arrangement!="free"){
   foreach(var pair in cards)pair.Key.Position=StoreBounds(pair.Value.Bounds);
   plan.Arrangement="free";
  }
  chart.Position=StoreBounds(bounds);
  Arrange();
 }
 Rectangle FreeRect(ViewBox p,int w,int h){
  int width=Math.Max(295,Math.Min(w,(int)Math.Round(p.W*w)));
  int height=Math.Max(168,Math.Min(h,(int)Math.Round(p.H*h)));
  return new Rectangle(Math.Max(0,Math.Min(w-width,(int)Math.Round(p.X*w))),Math.Max(0,(int)Math.Round(p.Y*h)),width,height);
 }
 static Rectangle EmptySlot(List<Rectangle> used,int width,int height){
  int blockWidth=width>=600?(width-Gap)/2:width;
  int blockHeight=Math.Max(168,(height-Gap)/2);
  var test=new Rectangle(0,0,blockWidth,blockHeight);
  foreach(int y in new[]{0}.Concat(used.Select(r=>r.Bottom+Gap)).Distinct().OrderBy(v=>v)){
   test.Y=y;
   for(int x=0;x+blockWidth<=width;x+=blockWidth+Gap){
    test.X=x;
    if(!used.Any(r=>r.IntersectsWith(test)))return test;
   }
  }
  return new Rectangle(0,used.Max(r=>r.Bottom)+Gap,blockWidth,blockHeight);
 }
 Dictionary<PanelSpec,Rectangle> Positions(PanelSpec[] shown,int w,int h){
  var result=new Dictionary<PanelSpec,Rectangle>();
  if(shown.Length==0)return result;
  if(plan.Arrangement=="free"){
   foreach(var item in shown)if(item.Position!=null)result[item]=FreeRect(item.Position,w,h);
   foreach(var item in shown)if(item.Position==null)result[item]=EmptySlot(result.Values.ToList(),w,h);
  }else{
   int n=shown.Length;
   int cols=plan.Arrangement=="vertical"?1:Math.Min(Math.Max(1,w/Px(330)),(int)Math.Ceiling(Math.Sqrt(n)));
   int rows=(n+cols-1)/cols;
   int total=Math.Max(h,rows*(Px(190)+Gap)-Gap);
   int at=0;
   for(int row=0;row<rows;row++){
    int across=row==0?n-(rows-1)*cols:cols;
    int top=(total+Gap)*row/rows;
    for(int col=0;col<across;col++){
     int x=(w+Gap)*col/across;
     result[shown[at++]]=Rectangle.FromLTRB(x,top,(w+Gap)*(col+1)/across-Gap,(total+Gap)*(row+1)/rows-Gap);
    }
   }
  }
  return result;
 }
 void Arrange(){
  if(layingOut||view.IsDisposed||boardHost.ClientSize.Width<300||boardHost.ClientSize.Height<170)return;
  layingOut=true;view.SuspendLayout();
  try{
   var shown=plan.Charts.Where(p=>cards.ContainsKey(p)).ToArray();
   int w=PageWidth,h=PageHeight;
   var bounds=Positions(shown,w,h);
   int extent=bounds.Count==0?h:bounds.Values.Max(r=>r.Bottom);
   bool scroll=enlarged==null&&extent>h;
   if(scroll){
    w-=boardScroll.Width;
    bounds=Positions(shown,w,h);extent=bounds.Values.Max(r=>r.Bottom);
   }
   boardScroll.Visible=scroll;boardScroll.LargeChange=h;boardScroll.Maximum=Math.Max(h,extent)-1;
   boardScroll.Value=scroll?Math.Min(boardScroll.Value,Math.Max(0,extent-h)):0;
   foreach(var spec in shown){
    var tile=cards[spec];tile.Visible=enlarged==null||enlarged==spec;
    var rect=bounds[spec];
    if(plan.Arrangement=="free"&&spec.Position==null)
     spec.Position=new ViewBox{X=(double)rect.X/PageWidth,Y=(double)rect.Y/h,W=(double)rect.Width/PageWidth,H=(double)rect.Height/h};
    rect.Y-=boardScroll.Value;
    tile.Bounds=spec==enlarged?new Rectangle(0,0,w,h):rect;
    tile.Highlight(spec==ActiveChart,spec==enlarged);
   }
  }finally{view.ResumeLayout(true);layingOut=false;}
 }
 void ArrangeAll(string mode){
  enlarged=null;plan.Arrangement=mode;
  foreach(var p in plan.Charts)p.Position=null;
  Arrange();SelectView(ActiveChart,true);
 }
 void Preview(){
  if(data!=null&&phase.SelectedIndex>=0&&(clock.Span!=Selected()||clock.Data!=data)){
   StopPlay();clock.Set(data,Selected());ReadPoint();
  }
  view.SuspendLayout();
  try{
   var shown=plan.Charts.Where(p=>!p.Parked).ToArray();
   foreach(var old in cards.Keys.Except(shown).ToArray()){
    cards[old].Dispose();cards.Remove(old);
   }
   if(enlarged!=null&&!cards.ContainsKey(enlarged))enlarged=null;
   startPanel.Visible=data==null&&shown.Length==0;
   welcome.Visible=data!=null&&shown.Length==0;
   UpdateToolbar();
   welcome.Text=data==null?"拖入数据文件或 .csvproj 工程，或点击打开\r\n\r\n也可从「打开数据 ▾」中选择「打开示例」":
    "＋  点击添加空白视图，或将左侧信号拖到这里\r\n\r\n已收起的视图可以从「视图库」恢复";
   foreach(var spec in shown){
    ViewCard tile;
    if(!cards.TryGetValue(spec,out tile)){
     tile=new ViewCard(spec);cards.Add(spec,tile);view.Controls.Add(tile);
     tile.SelectCard=()=>SelectView(spec,false);
     tile.ToggleSize=()=>ToggleView(spec);
     tile.CloseCard=()=>Park(spec);
     tile.RemoveCard=RemoveChart;
     tile.AllReadings=on=>{foreach(var other in cards.Values)if(other.Plot!=null)other.SetReadings(on);};
     tile.FormatChart=()=>Guard(()=>EditFigure(spec));
     tile.Settings=()=>Guard(()=>{if(spec.Columns.Length==0)PickFor(spec);else EditChart(spec);});
     tile.Fill=()=>Guard(()=>PickFor(spec));
     tile.CloneCard=()=>Duplicate(spec);
     tile.MoveCard=bounds=>SetBoundsFor(spec,bounds);
     tile.BoardBounds=()=>new Rectangle(0,-boardScroll.Value,view.ClientSize.Width,PageHeight+boardScroll.Value);
     tile.DropKey=key=>Guard(()=>AddTo(spec,new[]{key}));
     tile.LoadCsv=file=>Guard(()=>LoadFile(file));
    }
    tile.UpdateCard(clock,spec==ActiveChart,spec==enlarged);
   }
   Arrange();
  }finally{view.ResumeLayout(true);}
 }
 void Park(PanelSpec spec){
  spec.Parked=true;
  RefreshCharts(plan.Charts.FindIndex(p=>!p.Parked));
 }
 string UniqueTitle(string label){
  string candidate=label;
  for(int n=2;plan.Charts.Any(p=>p.Title==candidate);n++)candidate=label+" "+n;
  return candidate;
 }
 void AddBlank(){AddView(new string[0],null);}
 void AddView(string[] keys,string label){
  if(string.IsNullOrWhiteSpace(label))label=keys.Length==0?"空白视图":string.Join(" · ",keys.Take(4))+(keys.Length>4?" …":"");
  AddPanel(new PanelSpec{Title=UniqueTitle(label),Columns=keys});
 }
 void AddPanel(PanelSpec spec){
  enlarged=null;
  plan.Charts.Add(spec);RefreshCharts(plan.Charts.Count-1);
 }
 void Duplicate(PanelSpec p){
  var copy=new PanelSpec{Title=UniqueTitle(p.Title+" 副本"),ShowReadings=p.ShowReadings,Columns=p.Columns.ToArray(),Hidden=p.Hidden.ToList(),
   X=p.X,Dots=p.Dots,
   CaptionOnly=p.CaptionOnly,PinLabels=p.PinLabels.ToDictionary(kv=>kv.Key,kv=>kv.Value),
   Notes=p.Notes.Select(n=>n.Copy()).ToList(),OmitPins=p.OmitPins,OmitNotes=p.OmitNotes,
   YName=p.YName,YUnit=p.YUnit,YFromUnit=p.YFromUnit,ShowGrid=p.ShowGrid,ExportTitle=p.ExportTitle};
  copy.CopyLines(p);copy.CopyLegend(p);AddPanel(copy);
 }
 void Separate(){
  Need();var keys=Picked();if(keys.Length==0)throw new Exception("请先勾选信号。");
  enlarged=null;
  foreach(var key in keys)plan.Charts.Add(new PanelSpec{Title=UniqueTitle(key),Columns=new[]{key}});
  RefreshCharts(plan.Charts.Count-keys.Length);
 }
 void PickFor(PanelSpec spec){
  if(data==null){LoadFile(Open(Openable).FirstOrDefault());if(data==null||!plan.Charts.Contains(spec))return;}
  var labels=Signals();
  ChooseItems("选择信号   /   "+spec.Title,labels,labels.Select(marked.Contains).ToArray(),selected=>{
   var keys=labels.Where((k,i)=>selected[i]).ToArray();
   if(keys.Length==0)throw new Exception("请选择信号。");
   AddTo(spec,keys);
  });
 }
 void ShowLibrary(){
  if(plan.Charts.Count==0){AddBlank();return;}
  ChooseItems("视图库   /   勾选需要展示的视图",plan.Charts.Select(p=>p.Title+"    ·    "+p.Columns.Length+" 条曲线").ToArray(),
   plan.Charts.Select(p=>!p.Parked).ToArray(),ShowOnly);
 }
 void ShowOnly(bool[] selected){
  int active=plan.Active;
  for(int i=0;i<selected.Length;i++)plan.Charts[i].Parked=!selected[i];
  enlarged=null;
  RefreshCharts(active>=0&&selected[active]?active:Array.IndexOf(selected,true));
 }
 void ChooseItems(string caption,string[] labels,bool[] selected,Action<bool[]> done){
  using(var dialog=new SignalLabForm{Text=caption,Font=Font,StartPosition=FormStartPosition.CenterParent,Size=new Size(530,520),MinimumSize=new Size(420,300),Padding=new Padding(12)}){
   var box=new CheckedListBox{Dock=DockStyle.Fill,CheckOnClick=true,HorizontalScrollbar=true,BorderStyle=BorderStyle.None};
   var query=new TextBox{Dock=DockStyle.Top};
   var visible=new List<int>();
   Action refresh=()=>{
    box.BeginUpdate();box.Items.Clear();visible.Clear();
    for(int i=0;i<labels.Length;i++)if(labels[i].IndexOf(query.Text.Trim(),StringComparison.OrdinalIgnoreCase)>=0){
     visible.Add(i);box.Items.Add(labels[i],selected[i]);
    }
    box.EndUpdate();
   };
   box.ItemCheck+=(o,e)=>selected[visible[e.Index]]=e.NewValue==CheckState.Checked;
   query.TextChanged+=(o,e)=>refresh();refresh();
   var footer=Row(Btn("全选",()=>{foreach(int i in visible)selected[i]=true;refresh();}),
    Btn("清空",()=>{Array.Clear(selected,0,selected.Length);refresh();}),
    Btn("确定",()=>{done(selected);dialog.Close();},true),Btn("取消",dialog.Close));
   footer.Dock=DockStyle.Bottom;
   dialog.Controls.Add(box);dialog.Controls.Add(footer);dialog.Controls.Add(query);
   var prompt=TextLabel("按名称搜索");prompt.Dock=DockStyle.Top;dialog.Controls.Add(prompt);
   dialog.ShowDialog(this);
  }
 }
 internal void TestDashboard(string dir){
  Action<bool,string> check=(condition,message)=>{if(!condition)throw new Exception("展示区测试失败 "+message);};
  Demo();Application.DoEvents();
  Apply(Plot.Read(Path.Combine(Root,"自由视图示例.json")));Application.DoEvents();
  check(cards.Count==5&&plan.Arrangement=="free","自由视图示例");
  using(var sample=new Bitmap(Width,Height)){
   DrawToBitmap(sample,new Rectangle(0,0,Width,Height));sample.Save(Path.Combine(dir,"custom.png"),System.Drawing.Imaging.ImageFormat.Png);
  }
  Demo();Application.DoEvents();
  var a=plan.Charts[0];var b=plan.Charts[1];var c=plan.Charts[2];
  ShowOnly(new[]{true,false,true});
  check(cards.Count==2&&cards.ContainsKey(a)&&cards.ContainsKey(c)&&b.Parked,"非连续视图");
  AddBlank();var blank=Current();
  check(blank.Columns.Length==0&&cards[blank].Plot==null,"空白视图");
  cards[blank].DropKey("加速度X");
  check(cards[blank].Plot!=null&&blank.Columns.SequenceEqual(new[]{"加速度X"}),"添加信号");
  Duplicate(blank);var copy=Current();
  AddTo(copy,new[]{"加速度Y"});
  check(copy.Columns.Length==2&&blank.Columns.Length==1,"独立副本");
  JumpTo(b);
  check(cards.Count==5&&Current()==b&&!b.Parked,"收回再展示");
  AddBlank();var empty=Current();Application.DoEvents();
  check(cards.Count==6&&cards.All(pair=>pair.Value.Height>150),"六个视图");
  var tile=cards[a];var start=tile.Bounds;
  tile.SimulateDrag(true,-42,-15);
  check(plan.Arrangement=="free"&&tile.Width<start.Width,"调整尺寸");
  tile.SimulateDrag(false,24,10);
  check(tile.Left==start.Left+24,"移动视图");
  var placed=tile.Bounds;
  ToggleView(a);check(tile.Width==view.Width&&tile.Height==view.Height,"放大");
  ToggleView(a);check(tile.Bounds==placed,"还原");
  Park(c);check(cards.Count==5&&tile.Bounds==placed,"收起保留布局");
  string json=Path.Combine(dir,"dashboard.json");Plot.Write(json,plan);
  Apply(Plot.Read(json));Application.DoEvents();
  check(plan.Charts[2].Parked&&cards.Count==5&&cards[plan.Charts[0]].Bounds==placed,"模板重放");
  check(Plot.Export(Path.Combine(dir,"dashboard"),data,plan.Charts,data.Phases.Take(1))==5,"空白视图不导出");
  ShowOnly(new bool[plan.Charts.Count]);check(cards.Count==0&&welcome.Visible,"清空展示区");
  ShowOnly(plan.Charts.Select(p=>p.Columns.Length!=0).ToArray());
  ArrangeAll("vertical");check(boardScroll.Visible&&cards.Count==5,"纵向滚动");
  SelectView(plan.Charts[4],true);check(boardScroll.Value>0,"滚动定位");
  ArrangeAll("tile");
  AddPanel(new PanelSpec{Title="反馈对比",Columns=new[]{"速度","目标速度"},X="目标速度",Dots=true});
  Application.DoEvents();
  using(var img=new Bitmap(Width,Height)){
   DrawToBitmap(img,new Rectangle(0,0,Width,Height));img.Save(Path.Combine(dir,"board.png"),System.Drawing.Imaging.ImageFormat.Png);
  }
 }
}

