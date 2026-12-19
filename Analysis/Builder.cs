using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;

partial class Processing {
 static string Ref(string key){
  if(key.Contains("]"))throw new ArgumentException("列名中含有 ]，请更改 CSV 表头后重试。");
  return "["+key+"]";
 }
 static double ReadNumber(string s){
  double v;
  if(!double.TryParse(s,NumberStyles.Float,CultureInfo.InvariantCulture,out v)||!Data.Ok(v))
   throw new Exception("请填写有效数值，小数点使用英文句点。");
  return v;
 }
 TextBox Num(double value,int width=120){
  var edit=new TextBox{Text=Data.Num(value),Width=width};
  edit.TextChanged+=(o,e)=>Queue();return edit;
 }
 ComboBox Options(string[] choices,int selected,int width){
  var c=Drop();c.Items.AddRange(choices);c.Width=width;
  c.SelectedIndex=Math.Min(Math.Max(0,selected),choices.Length-1);
  c.SelectedIndexChanged+=(o,e)=>Queue();
  return c;
 }
 ComboBox SourceBox(int index,int width){
  var box=Options(signals,index,width);box.DropDownWidth=330;
  box.AutoCompleteSource=AutoCompleteSource.ListItems;box.AutoCompleteMode=AutoCompleteMode.SuggestAppend;
  inputs.Add(box);return box;
 }
 void Append(Control c){ScaleContents(c,LayoutDpi/96f);fields.Controls.Add(c);c.BringToFront();}
 void Row(string title,params Control[] items){
  Append(Line(new Control[]{Caption(title,104)}.Concat(items).ToArray()));
 }
 void Note(string text){
  var label=Caption(text,390);label.Height=45;label.ForeColor=Sub;
  Append(Line(label));
 }
 ComboBox SourceField(string title,int index=0){
  var box=SourceBox(index,275);Row(title,box);return box;
 }
 TextBox Numeric(string title,double value,string suffix=""){
  var input=Num(value);Row(title,input,Caption(suffix,143));return input;
 }
 Func<string> Operand(string title,double initial,int signal=-1){
  // A constant or an optionally scaled / shifted source, with no expression editing.
  var column=Options(new[]{"固定值"}.Concat(signals).ToArray(),signal+1,125);
  column.DropDownWidth=310;
  var op=Options(new[]{"×","＋","−","÷"},0,53);
  var amount=Num(initial,81);op.Enabled=column.SelectedIndex>0;
  column.SelectedIndexChanged+=(o,e)=>{
   bool enabled=column.SelectedIndex>0;
   if(enabled&&!op.Enabled)amount.Text="1";
   op.Enabled=enabled;
  };
  Row(title,column,op,amount);
  return ()=>{
   double value=ReadNumber(amount.Text);string num=Data.Num(value);
   if(column.SelectedIndex==0)return num;
   if(op.SelectedIndex==3&&value==0)throw new Exception("除数不能为零。");
   return "("+Ref(column.Text)+new[]{"*","+","-","/"}[op.SelectedIndex]+num+")";
  };
 }
 Func<string> Condition(string title,int index,string comparison,double level,bool criterion=false){
  var ops=new[]{"=",">",">=","<","<=","<>"};
  var lhs=SourceBox(index,125);var op=Options(ops,Array.IndexOf(ops,comparison),56);
  if(criterion){
   var threshold=Num(level,80);
   Row(title,lhs,op,threshold);
   return ()=>Ref(lhs.Text)+",\""+op.Text+Data.Num(ReadNumber(threshold.Text))+"\"";
  }
  var rhs=new ComboBox{Width=86,DropDownWidth=300,Text=Data.Num(level)};
  rhs.Items.AddRange(signals);
  rhs.TextChanged+=(o,e)=>Queue();
  rhs.SelectedIndexChanged+=(o,e)=>Queue();
  Row(title,lhs,op,rhs);
  return ()=>Ref(lhs.Text)+op.Text+(rhs.SelectedIndex>=0?Ref(rhs.Text):Data.Num(ReadNumber(rhs.Text)));
 }
 static Recipe FormulaStep(string expression){return new Recipe{Kind="公式",Expr=expression};}
 void Excel(string key,params Func<string>[] parameters){
  build=()=>FormulaStep(key+"("+string.Join(",",parameters.Select(f=>f()))+")");
 }
 void CountSelector(string title,int min,int max,int initial,Action<int> create){
  var choices=Enumerable.Range(min,max-min+1).Select(v=>v.ToString()).ToArray();
  var number=Options(choices,initial-min,90);
  Row(title,number);
  // Only add/remove trailing rows, so changing the count preserves earlier selections.
  var rows=new List<Control[]>();
  var boxes=new List<ComboBox[]>();
  Action update=()=>{
   fields.SuspendLayout();
   try{
    int size=number.SelectedIndex+min;
    while(rows.Count>size){
     foreach(var c in rows.Last())c.Dispose();
     foreach(var c in boxes.Last())inputs.Remove(c);
     rows.RemoveAt(rows.Count-1);boxes.RemoveAt(boxes.Count-1);
    }
    while(rows.Count<size){
     var before=fields.Controls.Cast<Control>().ToArray();int n=inputs.Count;
     create(rows.Count);
     rows.Add(fields.Controls.Cast<Control>().Except(before).ToArray());
     boxes.Add(inputs.Skip(n).ToArray());
    }
    rebuildCount=size;
   }finally{fields.ResumeLayout(true);}
   Queue();
  };
  update();number.SelectedIndexChanged+=(o,e)=>update();
 }
 int rebuildCount;
 void SetupExcel(string n){
  if(n=="SWITCH"){
   detail.Text="选择状态列，逐个指定每种状态的输出。可直接填数，也可选择另一列并乘以系数。";
   var key=SourceField("状态列");
   var fallback=Operand("其他状态",0);
   var states=new TextBox[16];var outputs=new Func<string>[16];
   CountSelector("状态数量",1,16,3,j=>{
    var v=states[j]=Num(j,80);Row("状态值 "+(j+1),v);
    outputs[j]=Operand("对应输出",j==0?0:j==2?-1:1,j==0?-1:1);
   });
   build=()=>{
    var parts=new List<string>{Ref(key.Text)};
    var seen=new HashSet<double>();
    for(int j=0;j<rebuildCount;j++){
     double v=ReadNumber(states[j].Text);if(!seen.Add(v))throw new Exception("状态值不能重复。");
     parts.Add(Data.Num(v));parts.Add(outputs[j]());
    }
    parts.Add(fallback());return FormulaStep("SWITCH("+string.Join(",",parts)+")");
   };return;
  }
  if(n=="IF"){
   detail.Text="条件右侧可填写数字或下拉选择信号。分别指定满足与不满足时的结果，乘以 −1 表示取反。";
   Excel(n,Condition("如果",0,"=",1),Operand("满足时",1,1),Operand("否则",-1,1));return;
  }
  if(n=="IFS"||n=="AND"||n=="OR"||n=="XOR"){
   bool branches=n=="IFS";
   var fallback=branches?Operand("都不满足",0):null;
   var rules=new Func<string>[12];var results=new Func<string>[12];
   CountSelector("条件个数",2,12,2,j=>{
    rules[j]=Condition("条件 "+(j+1),branches?0:j,branches?"=":">",branches?j:0);
    if(branches)results[j]=Operand("对应结果",j);
   });
   build=()=>{
    var parts=new List<string>();
    for(int j=0;j<rebuildCount;j++){parts.Add(rules[j]());if(branches)parts.Add(results[j]());}
    if(branches){parts.Add("TRUE()");parts.Add(fallback());}
    return FormulaStep(n+"("+string.Join(",",parts)+")");
   };return;
  }
  if(n=="NOT"){Excel(n,Condition("判断条件",0,"=",0));return;}
  if(n=="CHOOSE"){
   var index=SourceField("序号列");
   var offset=Numeric("序号偏移",0,"从 0 开始请填 1");
   var values=new Func<string>[16];
   CountSelector("选项数量",2,16,3,j=>values[j]=Operand("选项 "+(j+1),j+1));
   build=()=>FormulaStep("CHOOSE("+Ref(index.Text)+"+"+Data.Num(ReadNumber(offset.Text))+","+
     string.Join(",",values.Take(rebuildCount).Select(f=>f()))+")");
   return;
  }
  if(n=="IFERROR"){
   var col=SourceField("输入列");var op=Options(new[]{"直接使用","除以","乘以","加上","减去"},0,104);var other=SourceBox(1,158);
   Row("运算",op,other);other.Enabled=false;op.SelectedIndexChanged+=(o,e)=>other.Enabled=op.SelectedIndex!=0;
   var replacement=Operand("无效时",0);
   Excel(n,()=>Ref(col.Text)+(op.SelectedIndex==0?"":new[]{"","/","*","+","-"}[op.SelectedIndex]+Ref(other.Text)),replacement);
   return;
  }
  if(current.Group=="Excel · 条件汇总"){
   detail.Text+="。所有条件同时成立时计入，汇总值会在整列重复。";
   bool multiple=n.EndsWith("IFS");
   var value=n.StartsWith("COUNT")?null:SourceField("汇总列",1);
   var conditions=new Func<string>[12];
   if(multiple)CountSelector("条件个数",1,12,2,j=>conditions[j]=Condition("条件 "+(j+1),0,j==0?">":"<",j==0?0:10,true));
   else conditions[0]=Condition("条件",0,">",0,true);
   build=()=>{
    var parts=conditions.Take(multiple?rebuildCount:1).Select(c=>c()).ToList();
    if(value!=null)parts.Insert(multiple?0:parts.Count,Ref(value.Text));
    return FormulaStep(n+"("+string.Join(",",parts)+")");
   };return;
  }
  if(current.Group=="Excel · 汇总"||new[]{"MEDIAN","MODE.SNGL","VAR","VAR.S","VAR.P","STDEV","STDEV.P","STDEV.S"}.Contains(n)){
   bool product=n=="SUMPRODUCT";
   detail.Text+=product?"。先逐行相乘，再对全程求和。":"。选一列时汇总全程；两列以上按每行计算。";
   var columns=new ComboBox[16];
   CountSelector("输入列数",product?2:1,16,product?2:1,j=>columns[j]=SourceField("信号 "+(j+1),j));
   build=()=>FormulaStep(n+"("+string.Join(",",columns.Take(rebuildCount).Select(c=>Ref(c.Text)))+")");
   return;
  }
  if(n=="TRUE"||n=="FALSE"||n=="PI"||n=="ROW"){
   Note("该函数无需输入参数。点击应用即可生成新列。");Excel(n);return;
  }
  if(n=="MATCH"||n=="XLOOKUP"){
   var lookup=Operand("查找值",2);var key=SourceField("查找列",1);
   if(n=="MATCH")Excel(n,lookup,()=>Ref(key.Text),()=>"0");
   else{
    var result=SourceField("返回列");
    Excel(n,lookup,()=>Ref(key.Text),()=>Ref(result.Text),Operand("未找到时",0));
   }
   return;
  }
  bool pair=new[]{"SLOPE","INTERCEPT","CORREL","RSQ","ATAN2"}.Contains(n);
  var input=SourceField(pair?(n=="ATAN2"?"X 坐标":"因变量 Y"):"输入列");
  Func<string> a=()=>Ref(input.Text);
  if(pair){var second=SourceField(n=="ATAN2"?"Y 坐标":"自变量 X",1);Excel(n,a,()=>Ref(second.Text));return;}
  string label=null;double initial=2;
  switch(n){
   case "ROUND":case "ROUNDUP":case "ROUNDDOWN":case "TRUNC":label="小数位数";break;
   case "MOD":case "QUOTIENT":label="除数";break;
   case "POWER":label="指数";break;
   case "LOG":label="对数底数";initial=10;break;
   case "INDEX":label="行号";initial=1;break;
   case "LARGE":case "SMALL":label="排名";initial=1;break;
   case "QUARTILE.INC":label="分位 0–4";break;
   case "PERCENTILE.INC":label="百分位 (%)";initial=95;break;
  }
  if(label==null){Excel(n,a);return;}
  var arg=Operand(label,initial);
  Excel(n,a,()=>n=="PERCENTILE.INC"?"("+arg()+")/100":arg());
 }
}

