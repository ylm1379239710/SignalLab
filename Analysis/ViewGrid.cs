using System;
using System.Drawing;
using System.Windows.Forms;

public sealed class ViewGrid {
 internal const int Limit=12;
 int rows=2,columns=2;
 public int Rows{get{return rows;}set{rows=Math.Max(1,Math.Min(Limit,value));}}
 public int Columns{get{return columns;}set{columns=Math.Max(1,Math.Min(Limit,value));}}
 public bool ByColumn;
 internal int Capacity{get{return rows*columns;}}
 internal int UsedRows(int count){
  return ByColumn?Math.Min(rows,count):Math.Min(rows,(count+columns-1)/columns);
 }
 internal int UsedColumns(int count){
  return ByColumn?Math.Min(columns,(count+rows-1)/rows):Math.Min(columns,count);
 }
 // Each occupied row (or column) divides the whole span. Round shared boundaries only once.
 internal Rectangle Cell(int index,int count,int width,int height,int gap){
  int group=index/Capacity,local=index%Capacity;
  int n=Math.Min(Capacity,count-group*Capacity);
  int x=ByColumn?local/rows:local%columns;
  int y=ByColumn?local%rows:local/columns;
  int across=ByColumn?UsedColumns(n):Math.Min(columns,n-y*columns);
  int down=ByColumn?Math.Min(rows,n-x*rows):UsedRows(n);
  int w=width+gap,h=height+gap,top=group*h;
  return Rectangle.FromLTRB(w*x/across,top+h*y/down,w*(x+1)/across-gap,top+h*(y+1)/down-gap);
 }
}

sealed class ViewGridDialog:SignalLabForm {
 readonly NumericUpDown rows=CountBox("行数"),columns=CountBox("列数");
 readonly RadioButton byRow=new RadioButton{Text="按行排，末行铺满",AutoSize=true};
 readonly RadioButton byColumn=new RadioButton{Text="按列排，末列铺满",AutoSize=true};
 readonly PictureBox preview=new PictureBox{BackColor=Color.White};
 readonly Label summary=new Label{ForeColor=SignalLabStyle.Grey,TextAlign=ContentAlignment.MiddleLeft};
 readonly int count;
 static NumericUpDown CountBox(string name){
  return new NumericUpDown{AccessibleName=name,Minimum=1,Maximum=ViewGrid.Limit,TextAlign=HorizontalAlignment.Center};
 }
 internal ViewGrid Result{get{return new ViewGrid{Rows=(int)rows.Value,Columns=(int)columns.Value,ByColumn=byColumn.Checked};}}
 public ViewGridDialog(Font font,ViewGrid initial,int count){
  this.count=count;
  Text="自定义行列";Font=font;FixedSize=true;MaximizeBox=MinimizeBox=false;
  StartPosition=FormStartPosition.CenterParent;ClientSize=new Size(436,358);
  rows.Value=initial.Rows;columns.Value=initial.Columns;
  byColumn.Checked=initial.ByColumn;byRow.Checked=!initial.ByColumn;
  var rowLabel=new Label{Text="行数",TextAlign=ContentAlignment.MiddleLeft};
  var colLabel=new Label{Text="列数",TextAlign=ContentAlignment.MiddleLeft};
  rowLabel.SetBounds(22,18,48,30);rows.SetBounds(70,20,128,30);
  colLabel.SetBounds(236,18,48,30);columns.SetBounds(284,20,130,30);
  byRow.Location=new Point(22,63);byColumn.Location=new Point(236,63);
  summary.SetBounds(22,96,392,29);preview.SetBounds(22,131,392,150);
  var apply=SignalLabStyle.Button("应用布局",()=>DialogResult=DialogResult.OK,true);
  var cancel=SignalLabStyle.Button("取消",Close);
  apply.Location=new Point(311,302);cancel.Location=new Point(198,302);
  Controls.AddRange(new Control[]{rowLabel,rows,colLabel,columns,byRow,byColumn,summary,preview,cancel,apply});
  AcceptButton=apply;CancelButton=cancel;
  rows.ValueChanged+=UpdatePreview;columns.ValueChanged+=UpdatePreview;byColumn.CheckedChanged+=UpdatePreview;
  preview.Paint+=PaintPreview;UpdatePreview(null,EventArgs.Empty);
 }
 void UpdatePreview(object sender,EventArgs e){
  int capacity=Result.Capacity;
  summary.Text=count==0?"布局示例  ·  添加视图后自动排列":count+" 个视图  ·  "+
   (count>capacity?"向下滚动查看全部，以下预览最后一组":"布局预览");
  preview.Invalidate();
 }
 void PaintPreview(object sender,PaintEventArgs e){
  var grid=Result;
  int start=count==0?0:(count-1)/grid.Capacity*grid.Capacity;
  int shown=count==0?grid.Capacity:count-start;
  using(var fill=new SolidBrush(SignalLabStyle.Wash))
  using(var edge=new Pen(Color.FromArgb(165,199,239))){
   for(int i=0;i<shown;i++){
    var cell=grid.Cell(i,shown,preview.Width,preview.Height,Px(4));
    e.Graphics.FillRectangle(fill,cell);
    e.Graphics.DrawRectangle(edge,cell.X,cell.Y,cell.Width-1,cell.Height-1);
    string number=(start+i+1).ToString();
    if(cell.Height>=Font.Height&&TextRenderer.MeasureText(number,Font).Width<=cell.Width)
     TextRenderer.DrawText(e.Graphics,number,Font,cell,SignalLabStyle.Blue,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
   }
  }
 }
}

partial class MainForm {
 void ChooseGrid(){
  using(var dialog=new ViewGridDialog(Font,plan.Grid??new ViewGrid(),cards.Count)){
   if(dialog.ShowDialog(this)!=DialogResult.OK)return;
   plan.Grid=dialog.Result;
   ArrangeAll("grid");
  }
 }
}
