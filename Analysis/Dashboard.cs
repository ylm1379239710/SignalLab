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
 public Action<string> DropKey, RemoveKey;
 public Action<PanelSpec> SwapCard;
 public bool SwapOnDrag;
 public Action<Rectangle,bool> MoveCard;
 public Func<Rectangle> BoardBounds;
 public Action<string> LoadCsv;
 readonly ChartCaption caption;
 readonly Label grip;
 readonly Panel bar;
 bool maximized;
 readonly ContextMenuStrip actions=new ContextMenuStrip();
 readonly ToolTip tips=new ToolTip();
 Label blank;
 Point origin;
 Rectangle initial;
 bool moving,swapping;
 ViewCard target;
 public ViewCard(PanelSpec spec){
  Spec=spec;
  DoubleBuffered=true;Padding=new Padding(1);BackColor=Color.FromArgb(205,218,230);
  bar=new Panel{Dock=DockStyle.Top,Height=31};
  caption=new ChartCaption{Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true,Cursor=Cursors.SizeAll,UseMnemonic=false};
  tips.SetToolTip(caption,"拖到另一张图上换位，Shift + 拖动自由移动。自由布局中按 Alt 暂停吸附。双击放大或还原，右键管理信号");
  bar.Controls.Add(caption);
  AddChartTools();
  var format=actions.Items.Add("坐标轴与出图样式…",null,(o,e)=>FormatChart());
  actions.Items.Add("曲线设置…",null,(o,e)=>Settings());
  var remove=new ToolStripMenuItem("从此视图移除信号");
  actions.Items.Add(remove);
  actions.Opening+=(o,e)=>{
   remove.Visible=Spec.Columns.Length>0;
   MainForm.ClearMenu(remove.DropDownItems);
   foreach(var key in Spec.Columns){
    var text=Spec.Legend.Caption(key);
    if(text!=key)text+="  ("+key+")";
    remove.DropDownItems.Add(text.Replace("&","&&"),null,(sender,args)=>RemoveKey(key));
   }
  };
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
    Plot=new Scope(clock,Spec){ActivateView=()=>SelectCard(),FormatAxis=()=>FormatChart(),LegendChanged=SyncChartTools,AddSignal=key=>DropKey(key),RemoveSignal=key=>RemoveKey(key)};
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
 void MarkTarget(ViewCard next){
  if(target==next)return;
  if(target!=null&&!target.IsDisposed){
   target.bar.BackColor=Color.FromArgb(249,251,253);
   target.caption.Text="   "+target.Spec.Title;
  }
  target=next;
  if(target!=null){
   target.bar.BackColor=SignalLabStyle.Mint;
   target.caption.Text="   松开交换位置  ·  "+target.Spec.Title;
  }
 }
 ViewCard CardAt(Point screen){
  var point=Parent.PointToClient(screen);
  var card=Parent.ClientRectangle.Contains(point)?Parent.GetChildAtPoint(point,GetChildAtPointSkip.Invisible) as ViewCard:null;
  return card==this?null:card;
 }
 void Wire(Control handle,bool sizing){
  handle.MouseDown+=(o,e)=>{
   if(e.Button!=MouseButtons.Left)return;
   SelectCard();
   if(maximized||e.Clicks>1)return;
   swapping=!sizing&&SwapOnDrag&&(ModifierKeys&Keys.Shift)==0;
   origin=handle.PointToScreen(e.Location);initial=Bounds;moving=true;handle.Capture=true;
  };
  handle.MouseMove+=(o,e)=>{
   if(!moving||!handle.Capture)return;
   var point=handle.PointToScreen(e.Location);
   int dx=point.X-origin.X,dy=point.Y-origin.Y;
   if(swapping){MarkTarget(CardAt(point));return;}
   if(Math.Abs(dx)+Math.Abs(dy)<4&&Bounds==initial)return;
   Shift(initial,dx,dy,sizing);
  };
  handle.MouseUp+=(o,e)=>{
   var dest=moving&&swapping&&e.Button==MouseButtons.Left?CardAt(handle.PointToScreen(e.Location)):null;
   moving=false;MarkTarget(null);handle.Capture=false;
   if(dest!=null)SwapCard(dest.Spec);
  };
  handle.MouseCaptureChanged+=(o,e)=>{if(!handle.Capture){moving=false;MarkTarget(null);}};
 }
 internal void Shift(Rectangle start,int dx,int dy,bool sizing){
  var b=BoardBounds();
  if(sizing){
   start.Width=Math.Max(295,Math.Min(b.Right-start.X,start.Width+dx));
   start.Height=Math.Max(168,Math.Min(Parent.ClientSize.Height,start.Height+dy));
  }else{
   start.X=Math.Max(b.Left,Math.Min(b.Right-start.Width,start.X+dx));
   start.Y=Math.Max(b.Top,Math.Min(b.Bottom-42,start.Y+dy));
  }
  MoveCard(start,sizing);
 }
}

partial class MainForm {
 readonly Panel view=new Panel{Dock=DockStyle.Fill,AllowDrop=true};
 readonly Panel boardHost=new Panel{Dock=DockStyle.Fill};
 readonly HScrollBar boardAcross=new HScrollBar{Dock=DockStyle.Bottom,Visible=false,SmallChange=55};
 readonly VScrollBar boardScroll=new VScrollBar{Dock=DockStyle.Right,Visible=false,SmallChange=55};
 readonly Dictionary<PanelSpec,ViewCard> cards=new Dictionary<PanelSpec,ViewCard>();
 readonly Label welcome=new Label{Dock=DockStyle.Fill,BackColor=Color.White,TextAlign=ContentAlignment.MiddleCenter,ForeColor=Color.SlateGray,AllowDrop=true};
 PanelSpec enlarged;
 bool layingOut;
 const int Gap=9;
 int PageWidth{get{return Math.Max(300,boardHost.ClientSize.Width);}}
 int PageHeight{get{return Math.Max(170,boardHost.ClientSize.Height-(boardAcross.Visible?boardAcross.Height:0));}}
 PanelSpec ActiveChart{get{return plan.Active>=0&&plan.Active<plan.Charts.Count?plan.Charts[plan.Active]:null;}}
 void InitBoard(){
  boardHost.Controls.Add(view);boardHost.Controls.Add(boardScroll);boardHost.Controls.Add(boardAcross);
  startPanel=new StartPanel(()=>Guard(()=>LoadFile(Open(Openable).FirstOrDefault())),()=>Guard(Demo),()=>Guard(FindAction));
  view.Controls.Add(welcome);view.Controls.Add(startPanel);
  boardHost.Resize+=(o,e)=>Arrange();
  boardScroll.ValueChanged+=(o,e)=>Arrange();
  boardAcross.ValueChanged+=(o,e)=>Arrange();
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
  if(reveal){
   Reveal(boardAcross,tile.Left,tile.Right);
   Reveal(boardScroll,tile.Top,tile.Bottom);
  }
 }
 static void Reveal(ScrollBar bar,int low,int high){
  if(!bar.Visible)return;
  int delta=low<0||high-low>=bar.LargeChange?low:Math.Max(0,high-bar.LargeChange);
  bar.Value=Math.Max(0,Math.Min(bar.Maximum-bar.LargeChange+1,bar.Value+delta));
 }
 void ToggleView(PanelSpec spec){
  enlarged=enlarged==spec?null:spec;
  Arrange();SelectView(spec,true);
 }
 ViewBox StoreBounds(Rectangle bounds){
  int w=Math.Max(1,view.ClientSize.Width);
  return new ViewBox{X=(double)(bounds.X+boardAcross.Value)/w,Y=(double)(bounds.Y+boardScroll.Value)/PageHeight,
   W=(double)bounds.Width/w,H=(double)bounds.Height/PageHeight};
 }
 void SwapViews(PanelSpec source,PanelSpec target){
  int a=plan.Charts.IndexOf(source),b=plan.Charts.IndexOf(target);
  plan.Charts[a]=target;plan.Charts[b]=source;plan.Active=b;
  Arrange();SelectView(source,true);
 }
 void FreeLayout(){
  if(enlarged!=null){enlarged=null;Arrange();}
  if(plan.Arrangement=="free")return;
  foreach(var pair in cards)pair.Key.Position=StoreBounds(pair.Value.Bounds);
  plan.Arrangement="free";
  foreach(var tile in cards.Values)tile.SwapOnDrag=false;
 }
 // Snap each axis independently to the nearest aligned edge or standard gutter.
 int SnapEdge(int start,int end,bool sizing,int first,int last,IEnumerable<Rectangle> others,bool horizontal){
  int best=Px(7)+1;
  Action<int> consider=delta=>{if(Math.Abs(delta)<Math.Abs(best))best=delta;};
  if(!sizing)consider(first-start);
  consider(last-end);
  foreach(var rect in others){
   int low=horizontal?rect.Left:rect.Top,high=horizontal?rect.Right:rect.Bottom;
   if(!sizing){consider(low-start);consider(high+Gap-start);}
   consider(high-end);consider(low-Gap-end);
   if(sizing)consider((high-low)-(end-start));
  }
  return best>Px(7)?0:best;
 }
 void SetBoundsFor(PanelSpec chart,Rectangle bounds,bool sizing){
  if(enlarged!=null)return;
  FreeLayout();
  if((ModifierKeys&Keys.Alt)==0){
   var others=cards.Where(p=>p.Key!=chart).Select(p=>p.Value.Bounds);
   int dx=SnapEdge(bounds.Left,bounds.Right,sizing,-boardAcross.Value,view.ClientSize.Width,others,true);
   int dy=SnapEdge(bounds.Top,bounds.Bottom,sizing,-boardScroll.Value,PageHeight,others,false);
   if(sizing){
    bounds.Width=Math.Max(295,bounds.Width+dx);
    bounds.Height=Math.Max(168,Math.Min(PageHeight,bounds.Height+dy));
   }else{
    bounds.X=Math.Max(-boardAcross.Value,bounds.X+dx);
    bounds.Y=Math.Max(-boardScroll.Value,bounds.Y+dy);
   }
  }
  chart.Position=StoreBounds(bounds);
  Arrange();
 }
 Rectangle FreeRect(ViewBox p,int w,int h){
  int x=(int)Math.Round(p.X*w),y=(int)Math.Round(p.Y*h);
  int width=Math.Max(295,Math.Min(w,(int)Math.Round((p.X+p.W)*w)-x));
  int height=Math.Max(168,Math.Min(h,(int)Math.Round((p.Y+p.H)*h)-y));
  return new Rectangle(Math.Max(0,p.X+p.W>1.000001?x:Math.Min(w-width,x)),Math.Max(0,y),width,height);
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
  if(plan.Arrangement=="grid"&&plan.Grid!=null){
   var grid=plan.Grid;
   int n=shown.Length;
   int width=Math.Max(w,grid.UsedColumns(n)*(Math.Max(295,Px(234))+Gap)-Gap);
   int height=Math.Max(h,grid.UsedRows(n)*(Math.Max(168,Px(150))+Gap)-Gap);
   for(int i=0;i<n;i++)result[shown[i]]=grid.Cell(i,n,width,height,Gap);
  }else if(plan.Arrangement=="free"){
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
 static void SetScroll(ScrollBar bar,int size,int extent){
  bar.Visible=extent>size;
  bar.LargeChange=size;bar.Maximum=Math.Max(size,extent)-1;
  bar.Value=Math.Min(bar.Value,Math.Max(0,extent-size));
 }
 void Arrange(){
  if(layingOut||view.IsDisposed||boardHost.ClientSize.Width<300||boardHost.ClientSize.Height<170)return;
  layingOut=true;view.SuspendLayout();
  try{
   var shown=plan.Charts.Where(p=>cards.ContainsKey(p)).ToArray();
   int w=PageWidth,h=boardHost.ClientSize.Height;
   var bounds=Positions(shown,w,h);
   // Either scrollbar can make the other necessary.
   bool horizontal=false,vertical=false;
   while(enlarged==null){
    bool moreX=!horizontal&&bounds.Values.Any(r=>r.Right>w);
    bool moreY=!vertical&&bounds.Values.Any(r=>r.Bottom>h);
    if(!moreX&&!moreY)break;
    if(moreX){horizontal=true;h-=boardAcross.Height;}
    if(moreY){vertical=true;w-=boardScroll.Width;}
    bounds=Positions(shown,w,h);
   }
   SetScroll(boardAcross,w,horizontal?bounds.Values.Max(r=>r.Right):w);
   SetScroll(boardScroll,h,vertical?bounds.Values.Max(r=>r.Bottom):h);
   foreach(var spec in shown){
    var tile=cards[spec];tile.SwapOnDrag=plan.Arrangement!="free"&&shown.Length>1;
    tile.Visible=enlarged==null||enlarged==spec;
    var rect=bounds[spec];
    if(plan.Arrangement=="free"&&spec.Position==null)
     spec.Position=new ViewBox{X=(double)rect.X/w,Y=(double)rect.Y/h,W=(double)rect.Width/w,H=(double)rect.Height/h};
    rect.X-=boardAcross.Value;rect.Y-=boardScroll.Value;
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
  view.SuspendLayout();
  try{
   var shown=plan.Charts.Where(p=>!p.Parked).ToArray();
   foreach(var old in cards.Keys.Except(shown).ToArray()){
    cards[old].Dispose();cards.Remove(old);
   }
   // Changing the clock can repaint synchronously. Detach the previous dataset's charts first.
   if(data!=null&&phase.SelectedIndex>=0&&(clock.Span!=Selected()||clock.Data!=data)){
    StopPlay();clock.Set(data,Selected());ReadPoint();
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
     tile.MoveCard=(bounds,sizing)=>SetBoundsFor(spec,bounds,sizing);
     tile.SwapCard=dest=>SwapViews(spec,dest);
     tile.RemoveKey=key=>Guard(()=>RemoveFromView(spec,key));
     tile.BoardBounds=()=>new Rectangle(-boardAcross.Value,-boardScroll.Value,view.ClientSize.Width+boardAcross.Value,PageHeight+boardScroll.Value);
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
 static string ViewTitle(string[] keys){
  return keys.Length==0?"空白视图":string.Join(" · ",keys.Take(4))+(keys.Length>4?" …":"");
 }
 void AddView(string[] keys,string label){
  if(string.IsNullOrWhiteSpace(label))label=ViewTitle(keys);
  AddPanel(new PanelSpec{Title=UniqueTitle(label),Columns=keys});
 }
 void AddPanel(PanelSpec spec,bool inherit=true){
  if(inherit&&plan.Shared!=null)plan.Shared.Apply(spec);
  enlarged=null;
  plan.Charts.Add(spec);RefreshCharts(plan.Charts.Count-1);
 }
 void Duplicate(PanelSpec p){
  var copy=new PanelSpec{Title=UniqueTitle(p.Title+" 副本"),ShowReadings=p.ShowReadings,Columns=p.Columns.ToArray(),Hidden=p.Hidden.ToList(),
   X=p.X,Dots=p.Dots,
   CaptionOnly=p.CaptionOnly,PinLabels=p.PinLabels.ToDictionary(kv=>kv.Key,kv=>kv.Value),
   Notes=p.Notes.Select(n=>n.Copy()).ToList(),OmitPins=p.OmitPins,OmitNotes=p.OmitNotes,
   YName=p.YName,YUnit=p.YUnit,YFromUnit=p.YFromUnit,ShowGrid=p.ShowGrid,ExportTitle=p.ExportTitle};
  copy.CopyLines(p);copy.CopyLegend(p);AddPanel(copy,false);
 }
 void Separate(){
  Need();var keys=Picked();if(keys.Length==0)throw new Exception("请先勾选信号。");
  enlarged=null;
  foreach(var key in keys){
   var chart=new PanelSpec{Title=UniqueTitle(key),Columns=new[]{key}};
   if(plan.Shared!=null)plan.Shared.Apply(chart);
   plan.Charts.Add(chart);
  }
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
}
