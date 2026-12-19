using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using System.Drawing;
class Library:SignalLabForm {
 internal static string[][] Entries(){
  using(var r=new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("functions"))){
   return r.ReadToEnd().Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries).Select(s=>s.Split('|')).ToArray();
  }
 }
 public string Result;
 public Library(string[] columns){
  Text="函数库   ·   按名称或用途搜索";
  Font=new Font("Microsoft YaHei UI",10);StartPosition=FormStartPosition.CenterParent;
  ClientSize=new Size(790,520);MinimumSize=new Size(710,460);Padding=new Padding(14);
  var rows=Entries();
  var search=new TextBox{Dock=DockStyle.Top};
  var list=new ListView{Dock=DockStyle.Fill,View=View.Details,FullRowSelect=true,MultiSelect=false,HideSelection=false};
  list.Columns.Add("分类",95);list.Columns.Add("用途",285);list.Columns.Add("示例",360);
  var hint=new Label{Dock=DockStyle.Bottom,Height=62,TextAlign=ContentAlignment.MiddleLeft,
    Text="SUM([A]) 汇总整列，SUM([A],[B]) 逐行相加。整列统计结果在每行重复。"+Environment.NewLine+"下方指定 A 和 B 对应的信号，双击示例或点击插入。"};
  var options=new FlowLayoutPanel{Dock=DockStyle.Bottom,Height=42};
  var boxes=new ComboBox[2];
  for(int j=0;j<2;j++){
   var box=boxes[j]=new ComboBox{Width=208,DropDownStyle=ComboBoxStyle.DropDownList};
   box.Items.AddRange(columns);if(columns.Length>0)box.SelectedIndex=Math.Min(j,columns.Length-1);
   options.Controls.Add(new Label{Text=j==0?"A":"B",Width=24,Padding=new Padding(0,4,0,0)});
   options.Controls.Add(box);
  }
  var button=new Button{Text="插入公式",Size=new Size(116,34)};SignalLabStyle.StyleButton(button,true);
  options.Controls.Add(button);
  Action insert=()=>{
   if(list.SelectedItems.Count==0)return;
   string example=list.SelectedItems[0].SubItems[2].Text;
   Result=System.Text.RegularExpressions.Regex.Replace(example,@"\[([AB])\]",m=>{
    var box=boxes[m.Groups[1].Value=="A"?0:1];
    return box.SelectedIndex<0?m.Value:"["+box.Text+"]";});
   DialogResult=DialogResult.OK;
  };
  button.Click+=(s,e)=>insert();list.DoubleClick+=(s,e)=>insert();
  Action update=()=>{
   list.BeginUpdate();list.Items.Clear();
   foreach(var row in rows)if(row.Any(s=>s.IndexOf(search.Text.Trim(),StringComparison.OrdinalIgnoreCase)>=0))
    list.Items.Add(new ListViewItem(row));
   if(list.Items.Count>0)list.Items[0].Selected=true;
   list.EndUpdate();
  };
  search.TextChanged+=(s,e)=>update();
  Controls.Add(list);Controls.Add(search);Controls.Add(hint);Controls.Add(options);
  Shown+=(s,e)=>{update();search.Focus();};
 }
}
