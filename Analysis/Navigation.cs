using System;
using System.Drawing;
using System.Windows.Forms;
using System.Linq;
using System.IO;
using System.Diagnostics;

partial class MainForm {
 static readonly Color Accent=SignalLabStyle.Blue;
 ToolStripButton findTool,overlayTool;
 ToolStripSplitButton processTool;
 ToolStripMenuItem swapItem,reuseItem;
 ToolStripDropDownButton viewsTool,helpTool;
 static readonly Color Ink=Color.FromArgb(33,55,83);
 ToolStripSplitButton pinTool,drawTool,exportTool;
 ToolStripButton addTextTool;
 ToolStripDropDownButton gridTool;
 readonly Label phaseCaption=new Label{Text="阶段",Width=37,Dock=DockStyle.Left,TextAlign=ContentAlignment.MiddleLeft};
 static ToolStripMenuItem Command(ToolStripItemCollection menu,string text,Action action,string shortcut=null,bool enabled=true){
  var item=new ToolStripMenuItem(text){Enabled=enabled};
  if(shortcut!=null)item.ShortcutKeyDisplayString=shortcut;
  item.Click+=(o,e)=>Guard(action);menu.Add(item);return item;
 }
 static void Divide(ToolStripItemCollection menu){menu.Add(new ToolStripSeparator());}
 static ToolStrip Bar(Font font,bool header=false){
  var bar=header?new HeaderStrip():new ToolStrip();
  bar.GripStyle=ToolStripGripStyle.Hidden;bar.BackColor=Color.White;bar.ForeColor=Ink;
  bar.Renderer=new FlatBarRenderer();bar.Font=font;bar.AutoSize=false;bar.Height=46;
  bar.Padding=new Padding(4,3,4,3);bar.Dock=DockStyle.Top;return bar;
 }
 sealed class FlatBarRenderer:ToolStripProfessionalRenderer {
  static bool Header(ToolStrip bar){return bar!=null&&bar.BackColor==SignalLabStyle.Navy;}
  protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e){
   if(e.Item!=null&&Header(e.Item.Owner))e.ArrowColor=e.Item.ForeColor;
   base.OnRenderArrow(e);
  }
  protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e){
   if(Header(e.ToolStrip))e.TextColor=e.Item.ForeColor;
   base.OnRenderItemText(e);
  }
  protected override void OnRenderButtonBackground(ToolStripItemRenderEventArgs e){Surface(e);}
  public FlatBarRenderer(){RoundedEdges=false;}
  protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e){
   if(e.ToolStrip is ToolStripDropDown)base.OnRenderToolStripBorder(e);
  }
  protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e){e.Graphics.Clear(Header(e.ToolStrip)?SignalLabStyle.Navy:Color.White);}
  static void Surface(ToolStripItemRenderEventArgs e){
   var over=Header(e.ToolStrip)?Color.FromArgb(48,78,114):SignalLabStyle.Wash;
   if(e.Item.BackColor==SignalLabStyle.Blue)over=Color.FromArgb(18,77,158);
   if(e.Item.ForeColor==SignalLabStyle.Navy)over=Color.FromArgb(133,242,219);
   using(var b=new SolidBrush(e.Item.Selected?over:e.Item.BackColor))
    e.Graphics.FillRectangle(b,new Rectangle(Point.Empty,e.Item.Size));
  }
  protected override void OnRenderSplitButtonBackground(ToolStripItemRenderEventArgs e){
   Surface(e);
   var split=(ToolStripSplitButton)e.Item;
   var bounds=split.DropDownButtonBounds;
   using(var b=new SolidBrush(split.ForeColor)){
    int x=bounds.Left+bounds.Width/2,y=bounds.Top+bounds.Height/2;
    e.Graphics.FillPolygon(b,new[]{new Point(x-4,y-2),new Point(x+4,y-2),new Point(x,y+2)});
   }
  }
  protected override void OnRenderDropDownButtonBackground(ToolStripItemRenderEventArgs e){Surface(e);}
 }
 static ToolStripSplitButton Primary(ToolStrip bar,string label,Action action){
  var b=new ToolStripSplitButton(label){DisplayStyle=ToolStripItemDisplayStyle.Text,AutoSize=false,Size=new Size(111,35),
   DropDownButtonWidth=24,Margin=new Padding(2,2,4,2),BackColor=Color.White,ForeColor=Ink};
  b.ButtonClick+=(o,e)=>Guard(action);bar.Items.Add(b);return b;
 }
 static ToolStripDropDownButton MenuGroup(ToolStrip bar,string text){
  var b=new ToolStripDropDownButton(text){DisplayStyle=ToolStripItemDisplayStyle.Text,Padding=new Padding(9,3,9,3),
   Margin=new Padding(1,3,1,3),ForeColor=Ink};
  bar.Items.Add(b);return b;
 }
 Control Navigation(Action toggleFormula){
  var head=new HeaderPanel{Height=56,BackColor=SignalLabStyle.Navy,Dock=DockStyle.Top};
  var stage=new Panel{Dock=DockStyle.Right,Width=192,Padding=new Padding(6,14,9,7)};
  phase.Dock=DockStyle.Fill;phase.DropDownWidth=260;
  stage.Controls.Add(phase);stage.Controls.Add(phaseCaption);stage.Visible=false;
  phaseCaption.ForeColor=Color.FromArgb(191,215,240);
  phase.FlatStyle=FlatStyle.Flat;phase.ForeColor=Ink;
  var bar=Bar(Font,true);bar.Dock=DockStyle.Fill;bar.BackColor=SignalLabStyle.Navy;bar.ImageScalingSize=new Size(19,19);
  var brand=new ToolStripLabel(SignalLabInfo.Name){Font=new Font("Segoe UI",12,FontStyle.Bold),Image=SignalLabStyle.Glyph("wave",SignalLabStyle.Mint),ForeColor=Color.White,Margin=new Padding(10,0,14,0)};
  bar.Items.Add(brand);
  var open=Primary(bar,"打开数据",()=>LoadFile(Open(Openable).FirstOrDefault()));
  open.Image=SignalLabStyle.Glyph("open",SignalLabStyle.Mint);open.DisplayStyle=ToolStripItemDisplayStyle.ImageAndText;open.ToolTipText="打开 CSV / TSV / TXT 或工程    Ctrl+O";
  var file=open.DropDownItems;
  AddProjectMenu(open);
  Command(file,"打开数据或工程…",()=>LoadFile(Open(Openable).FirstOrDefault()),"Ctrl+O");
  Command(file,"粘贴 Excel 表格…",PasteTable,"Ctrl+V").ToolTipText="复制时请包含表头，粘贴后可预览分列和时间轴";
  Command(file,"指定分隔符和时间列…",()=>Import(Open(Files).FirstOrDefault()));
  var remap=Command(file,"重新设置分隔符和时间轴…",Reimport);
  Command(file,"打开示例",Demo);Command(file,"时间分列示例…",TimeExample);Divide(file);
  reuseItem=Command(file,"换数据并沿用当前分析…",ChooseReuse,"Ctrl+Shift+O");
  swapItem=Command(file,"返回上一份分析",SwitchBack,"Alt+←");
  open.DropDownOpening+=(o,e)=>{
   remap.Enabled=reuseItem.Enabled=data!=null;swapItem.Enabled=previous!=null;
   swapItem.Text=previous==null?"返回上一份分析":"返回  "+Path.GetFileName(previous.File).Replace("&","&&");
  };
  Divide(file);
  AddWorkspaceMenu(open);
  Command(file,"应用模板…",LoadPlan);Command(file,"保存模板…",SavePlan,"Ctrl+Alt+S");Command(file,"模板批处理…",Batch);
  var views=viewsTool=MenuGroup(bar,"视图");
  views.DropDownOpening+=(o,e)=>{
   var m=views.DropDownItems;
   ClearMenu(m);
   Command(m,"添加空白视图",AddBlank,"Ctrl+N");
   Command(m,"视图库…",ShowLibrary);
   if(plan.Charts.Count>0){
    var jump=new ToolStripMenuItem("切换到视图");
    foreach(var spec in plan.Charts){
     var target=spec;
     Command(jump.DropDownItems,target.Title+(target.Parked?"  (已收起)":""),()=>JumpTo(target));
    }
    m.Add(jump);
   }
   Divide(m);
   Command(m,"自动平铺",()=>ArrangeAll("tile")).Checked=plan.Arrangement=="tile";
   bool grid=plan.Arrangement=="grid"&&plan.Grid!=null;
   Command(m,grid?"自定义行列   "+plan.Grid.Rows+" × "+plan.Grid.Columns+"…":"自定义行列…",ChooseGrid).Checked=grid;
   Command(m,"纵向排列",()=>ArrangeAll("vertical")).Checked=plan.Arrangement=="vertical";
   Command(m,"自由布局",FreeLayout).Checked=plan.Arrangement=="free";
   Command(m,"复位坐标轴",ResetZoom,"Home");
   if(data!=null&&data.Mapping!=null)
    Command(m,"横轴显示"+data.ClockLabel,ToggleClock).Checked=data.ClockLabels;
   Command(m,focusMode?"退出专注模式":"专注看图",ToggleFocus,"F11",data!=null);
   if(ActiveChart!=null&&ActiveChart.Columns.Length>0)Command(m,"图例复位",()=>cards[Current()].Plot.RestoreLegend());
   Divide(m);
   Command(m,"坐标轴与出图样式…",()=>EditFigure(Current()),null,ActiveChart!=null&&ActiveChart.Columns.Length>0);
   Command(m,"曲线设置…",EditCurrent,null,ActiveChart!=null);
   Command(m,"删除当前图",RemoveChart,null,ActiveChart!=null);
   if(removedCharts.Count>0)Command(m,"恢复图表",RestoreChart,"Ctrl+Z");
  };
  Command(views.DropDownItems,"添加空白视图",AddBlank);
  var process=processTool=Primary(bar,"数据处理",()=>ProcessData());process.ToolTipText="控制计算与 Excel 函数";
  var tools=process.DropDownItems;
  Command(tools,"控制与信号处理…",()=>ProcessData());
  Command(tools,"Excel 函数…",()=>ProcessData("SWITCH"));
  Command(tools,"手写公式栏  显示 / 隐藏",toggleFormula);
  Command(tools,"撤销上次计算",Undo);Divide(tools);
  Command(tools,"数据表…",ShowTable);Command(tools,"区间统计与阶段对比…",Statistics,"Ctrl+I");
  AddSignalCommands(tools,refresh=>process.DropDownOpening+=(sender,ev)=>refresh());
  AddStageMenu(bar);
  pinTool=Primary(bar,"＋ 游标",TogglePins);pinTool.Width=98;
  pinTool.ToolTipText="Shift + 单击放游标，Ctrl + 单击曲线标注 X/Y 值";
  Command(pinTool.DropDownItems,"开始放置",TogglePins);
  pinTool.DropDownOpening+=(o,e)=>FillPinMenu(pinTool.DropDownItems,clock.ActivePin);
  addTextTool=new ToolStripButton("添加文本"){DisplayStyle=ToolStripItemDisplayStyle.Text,
    Padding=new Padding(6,3,6,3),ToolTipText="在当前图中央添加文本，拖动可调整位置"};
  addTextTool.Click+=(o,e)=>Guard(()=>{
   var chart=Current();
   if(chart.Columns.Length==0)throw new Exception("请先添加曲线。");
   cards[chart].Plot.AddText();
  });
  bar.Items.Add(addTextTool);
  gridTool=MenuGroup(bar,"网格");gridTool.ToolTipText="设置当前图的网格疏密，出图也使用该设置";
  Command(gridTool.DropDownItems,"标准",()=>{});
  gridTool.DropDownOpening+=(o,e)=>{
   var m=gridTool.DropDownItems;ClearMenu(m);
   var chart=ActiveChart;
   if(chart==null||chart.Columns.Length==0){Command(m,"先选择有数据的图表",()=>{},null,false);return;}
   GridMenu.Fill(m,chart,()=>cards[chart].Plot.RefreshLayer());
   Divide(m);
   Command(m,"网格样式与同步…",()=>EditFigure(chart,true));
   Command(m,"将当前网格应用到全部视图",()=>ApplyGridEverywhere(chart));
  };

  var export=exportTool=Primary(bar,"导出",SaveImage);export.Width=92;export.Image=SignalLabStyle.Glyph("export",SignalLabStyle.Navy);export.DisplayStyle=ToolStripItemDisplayStyle.ImageAndText;
  export.ToolTipText="导出当前图表，选择图片格式、DPI 和尺寸";
  var save=export.DropDownItems;
  Command(save,"当前图表（格式、DPI 和尺寸）…",SaveImage,"Ctrl+E");Command(save,"展示区截图（含游标）…",Snapshot);
  Command(save,"全部图表与阶段…",All);Divide(save);
  Command(save,"当前阶段数据 CSV…",SaveData);
  var pinExport=Command(save,"游标读数 CSV…",ExportPins);
  Command(save,"阶段清单 CSV…",SavePhases);
  export.DropDownOpening+=(o,e)=>pinExport.Enabled=clock.Pins.Count>0;
  var help=(helpTool=MenuGroup(bar,"帮助")).DropDownItems;
  Command(help,"查找功能…",FindAction,"Ctrl+K");
  findTool=new ToolStripButton("查找功能   Ctrl K",SignalLabStyle.Glyph("search",Color.White),(o,e)=>FindAction()){
   ToolTipText="搜索操作、图表、控制工具或 Excel 函数    Ctrl+K",Margin=new Padding(4,0,6,0),Alignment=ToolStripItemAlignment.Right,Padding=new Padding(5,3,5,3)
  };
  bar.Items.Add(findTool);
  foreach(ToolStripItem item in bar.Items){
   item.ForeColor=Color.White;item.BackColor=SignalLabStyle.Navy;
   if(item is ToolStripDropDownItem){
    var drop=((ToolStripDropDownItem)item).DropDown;
    drop.BackColor=Color.White;drop.ForeColor=Ink;
   }
  }
  export.BackColor=SignalLabStyle.Mint;export.ForeColor=SignalLabStyle.Navy;
  findTool.BackColor=Color.FromArgb(39,61,89);
  restoreChart.BackColor=SignalLabStyle.Navy;restoreChart.ForeColor=SignalLabStyle.Mint;
  layoutNavigation=()=>{
   int width=bar.ClientSize.Width*96/uiDpi;
   bool small=width<960;
   bar.ImageScalingSize=new Size(Px(19),Px(19));
   brand.DisplayStyle=width>=1020||data==null?ToolStripItemDisplayStyle.ImageAndText:ToolStripItemDisplayStyle.Image;
   brand.Margin=new Padding(Px(10),0,Px(small?9:14),0);
   foreach(var item in new[]{views,stageMenu,gridTool,helpTool})item.Padding=new Padding(Px(small?3:7),Px(3),Px(small?3:7),Px(3));
   foreach(var item in new[]{open,process,pinTool,export}){item.DropDownButtonWidth=Px(21);item.Height=Px(35);}
   open.Width=Px(small?96:117);open.DisplayStyle=small?ToolStripItemDisplayStyle.Text:ToolStripItemDisplayStyle.ImageAndText;
   process.Width=Px(small?96:111);pinTool.Width=Px(small?82:96);
   export.Width=Px(small?69:92);export.DisplayStyle=small?ToolStripItemDisplayStyle.Text:ToolStripItemDisplayStyle.ImageAndText;
   helpTool.Visible=width>=840||data==null;
   findTool.DisplayStyle=width>=1140||data==null?ToolStripItemDisplayStyle.ImageAndText:ToolStripItemDisplayStyle.Image;
  };
  bar.ClientSizeChanged+=(o,e)=>layoutNavigation();layoutNavigation();
  Command(help,"打开示例",Demo);Command(help,"使用说明",()=>Process.Start(Path.Combine(Root,"使用说明.txt")));
  AddUpdateMenu(help);
  restoreChart.FlatAppearance.BorderSize=0;
  restoreChart.Click+=(o,e)=>RestoreChart();
  head.Controls.Add(bar);head.Controls.Add(restoreChart);head.Controls.Add(stage);InstallWindowBar(head,bar,brand);return head;
 }
 void ConfigureSignals(Panel left){
  left.Padding=new Padding(12,9,12,9);left.BackColor=Color.White;
  var line=SignalHeader();
  var buttons=Bar(Font);buttons.Dock=DockStyle.Bottom;
  drawTool=Primary(buttons,"新建图表",()=>{if(marked.Count==0)AddBlank();else Draw();});
  drawTool.BackColor=SignalLabStyle.Blue;drawTool.ForeColor=Color.White;
  overlayTool=new ToolStripButton("叠加到图",null,(o,e)=>Guard(()=>AddTo(Current(),Picked()))){
   AutoSize=false,Width=86,Height=35,BackColor=SignalLabStyle.Wash,ForeColor=Accent,Margin=new Padding(3,2,0,2),
   ToolTipText="把已勾选的信号叠加到当前图表"};
  buttons.Items.Add(overlayTool);
  buttons.ClientSizeChanged+=(o,e)=>UpdateSelection();
  Action<ToolStripItemCollection> fill=m=>{
   Command(m,"合并为一张新图",Draw);
   Command(m,"每列单独出图",Separate);
   Command(m,"叠加到当前图",()=>AddTo(Current(),Picked()));
   Command(m,"添加空白视图",AddBlank,"Ctrl+N");
   Divide(m);Command(m,"全选筛选结果",()=>Check(true));Command(m,"清空勾选",()=>Check(false));
   Command(m,"插入手写公式",Insert);
  };
  fill(drawTool.DropDownItems);
  var context=new ContextMenuStrip{Font=Font};fill(context.Items);columns.ContextMenuStrip=context;
  AddSignalCommands(context.Items,refresh=>context.Opening+=(sender,ev)=>refresh());
  columns.MouseDown+=(o,e)=>{
   if(e.Button!=MouseButtons.Right)return;
   var item=columns.GetItemAt(e.X,e.Y);
   if(item!=null){item.Selected=true;item.Focused=true;}
   else columns.SelectedItems.Clear();
  };
  FormClosed+=(o,e)=>context.Dispose();
  columns.Columns.Add("信号",148);columns.Columns.Add("实时值",100,HorizontalAlignment.Right);
  columns.ShowItemToolTips=true;columns.HeaderStyle=ColumnHeaderStyle.Nonclickable;
  columns.ForeColor=Ink;columns.Font=new Font(Font.FontFamily,10);
  columns.Resize+=(o,e)=>FitColumns();
  var rows=new ImageList{ImageSize=new Size(1,26)};columns.SmallImageList=rows;
  FormClosed+=(o,e)=>rows.Dispose();
  columns.ItemChecked+=(o,e)=>{
   if(changing)return;
   if(e.Item.Checked)marked.Add(e.Item.Text);else marked.Remove(e.Item.Text);
   UpdateSelection();
   if(signalMode==1&&!e.Item.Checked&&!batchMarking)BeginInvoke(new Action(Filter));
  };
  columns.ItemDrag+=(o,e)=>columns.DoDragDrop(new DataObject(SignalLabInfo.SignalFormat,((ListViewItem)e.Item).Text),DragDropEffects.Copy);
  columns.DoubleClick+=(o,e)=>{
   if(columns.SelectedItems.Count==0)return;
   if(expr.Visible)Insert();else AddView(new[]{columns.SelectedItems[0].Text},null);
  };
  columns.SelectedIndexChanged+=(o,e)=>{
   if(!changing&&columns.SelectedItems.Count>0)probeSignal.SelectedItem=columns.SelectedItems[0].Text;
  };
  search.TextChanged+=(o,e)=>Filter();
  left.Controls.Add(noMatches);noMatches.ContextMenuStrip=context;left.Controls.Add(columns);left.Controls.Add(line);left.Controls.Add(buttons);left.Controls.Add(Measurements());
  left.Controls.SetChildIndex(columns,0);
  UpdateSelection();
 }
 void UpdateSelection(){
  if(drawTool==null||overlayTool==null||batchMarking)return;
  bool overlay=marked.Count>0&&ActiveChart!=null;
  overlayTool.Visible=overlay;
  drawTool.Height=overlayTool.Height=Px(35);overlayTool.Width=Px(86);drawTool.DropDownButtonWidth=Px(24);
  drawTool.Width=Math.Max(Px(134),drawTool.Owner.ClientSize.Width-Px(overlay?108:18));
  signalTabs[1].Text=marked.Count>0?"已选 "+marked.Count:"已选";
  clearSelection.Visible=marked.Count>0;
  drawTool.ToolTipText=marked.Count==0?"添加空白视图，或勾选信号后新建图表":"将已勾选信号合并为一张图";
  drawTool.Text=marked.Count==0?"＋ 空白视图":"＋ 新建图表   ("+marked.Count+")";
 }
}

static class GridMenu {
 public static void Fill(ToolStripItemCollection items,PanelSpec panel,Action update){
  var off=new ToolStripMenuItem("关闭网格"){Checked=!panel.ShowGrid};
  off.Click+=(o,e)=>{panel.ShowGrid=false;update();};items.Add(off);
  items.Add(new ToolStripSeparator());
  for(int i=0;i<AxisTicks.Densities.Length;i++){
   int count=AxisTicks.Densities[i];
   var choice=new ToolStripMenuItem(AxisTicks.DensityNames[i]){Checked=panel.ShowGrid&&panel.GridDivisions==count};
   choice.Click+=(o,e)=>{panel.ShowGrid=true;panel.GridDivisions=count;update();};
   items.Add(choice);
  }
 }
}
