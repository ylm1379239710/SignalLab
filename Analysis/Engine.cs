using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

public class Recipe {
 public string Name, Expr, Kind;
 public double Arg;
 public double[] Parameters;
 public bool NumbersOnly;
 internal bool IsStage{get{return Kind=="条件分段"||Kind=="时间分段";}}
 internal bool ActiveStage{get{return IsStage&&!NumbersOnly;}}
}
public class ViewBox {
 public double X,Y,W,H;
}
public partial class PanelSpec {
 public string YName="",YUnit="",YFromUnit="";
 public bool ShowGrid,ExportTitle,OmitPins,OmitNotes,CaptionOnly;
 public Dictionary<string,PinLabelPosition> PinLabels=new Dictionary<string,PinLabelPosition>();
 public List<PlotNote> Notes=new List<PlotNote>();
 public string Title;
 public string GeneratedFor;
 public string[] SavedOrder;
 public string SavedX;
 public string[] Columns;
 public string X;
 public List<string> Hidden=new List<string>();
 public Dictionary<string,int> Colors=new Dictionary<string,int>();
 public bool Dots;
 public bool Parked,ShowReadings;
 public ViewBox Position;
}
public class CursorStamp {
 public int Id;
 public double Time;
 public bool Reference,Active,HideTime,HideName;
 public StrokeStyle Style=new StrokeStyle();
 public string Caption="";
}
public class Template {
 public TableOptions Table;
 public CalendarMapping Calendar;
 public TimelineOptions Timing;
 public ImageSettings Output=new ImageSettings();
 public List<string> DeletedSignals=new List<string>();
 public List<CursorStamp> Cursors=new List<CursorStamp>();
 public List<Recipe> Steps = new List<Recipe>();
 public List<PanelSpec> Charts = new List<PanelSpec>();
 public string Time;
 public double Scale=1;
 public bool ByRow;
 public int Panels=1;
 public string Arrangement="tile";
 public ViewGrid Grid;
 public SharedStyles Shared;
 internal SharedStyles StyleDefaults(){return Shared??(Shared=new SharedStyles());}
 public int Active;
}
public class Span {
 public string Name;
 public int Start, End;
 public string Rule;
 public override string ToString(){return Name+"  ("+(End-Start+1)+" 点)";}
}
partial class Data {
 public Dictionary<string,HashSet<string>> Inputs=new Dictionary<string,HashSet<string>>();
 public bool ByRow;
 public Dictionary<string,double[]> Y = new Dictionary<string,double[]>();
 public double[] T;
 public string Time;
 public List<Span> Phases = new List<Span>();
 public static bool Ok(double x){return !double.IsInfinity(x)&&!double.IsNaN(x);}
 public static string Num(double x){return Ok(x)?x.ToString("R",CultureInfo.InvariantCulture):"";}
 // Many Windows data loggers write Chinese column names with the local GBK code page.
 internal TableOptions Table;
 internal string TableDescription;
 internal static Encoding TableEncoding(string path){
  Encoding encoding=Encoding.UTF8;
  using(var stream=File.OpenRead(path)){
   var bytes=new byte[32768];int length=stream.Read(bytes,0,bytes.Length);
   if(length>=2&&!(bytes[0]==0xff&&bytes[1]==0xfe||bytes[0]==0xfe&&bytes[1]==0xff||
      length>=3&&bytes[0]==0xef&&bytes[1]==0xbb&&bytes[2]==0xbf)){
    // BOM-less UTF-16 logs have alternating NULs throughout their numeric rows.
    int low=0,high=0;
    for(int j=0;j+1<length;j+=2){if(bytes[j]==0)low++;if(bytes[j+1]==0)high++;}
    if(high>=4&&high>length/8&&high>8*low)return Encoding.Unicode;
    if(low>=4&&low>length/8&&low>8*high)return Encoding.BigEndianUnicode;
    try{new UTF8Encoding(false,true).GetDecoder().GetCharCount(bytes,0,length,length==stream.Length);}
    catch(DecoderFallbackException){encoding=Encoding.GetEncoding(936);}
   }
  }
  return encoding;
 }
 internal static string[] Header(TableReader p){
  var h=p.ReadFields();
  if(h==null||h.Length==0)throw new InvalidDataException("找不到表头，请检查表头行号和分隔符。");
  for(int j=0;j<h.Length;j++)h[j]=h[j].Trim().Trim('\uFEFF','\u200B').Trim();
  // Some loggers use MM for both month and minute in YYYY,MM,DD,HH,MM,SS.
  for(int i=0;i+5<h.Length;i++){
   if(h[i].ToUpperInvariant()=="Y"&&string.Join(",",h.Skip(i).Take(6)).ToUpperInvariant()=="Y,M,D,H,M,S"){
    h[i+1]="M";h[i+4]="m";
   }
   if(h[i].ToUpperInvariant()=="YYYY"&&string.Join(",",h.Skip(i).Take(6)).ToUpperInvariant()=="YYYY,MM,DD,HH,MM,SS"){
    h[i+1]="MM";h[i+4]="mm";
   }
  }
  var reserved=new HashSet<string>(h);
  var seen=new HashSet<string>();
  for(int j=0;j<h.Length;j++){
   if(h[j].Length!=0&&seen.Add(h[j]))continue;
   string basis=h[j].Length==0?"列"+(j+1):h[j],key=basis;
   for(int suffix=2;reserved.Contains(key)||seen.Contains(key);suffix++)key=basis+"_"+suffix;
   h[j]=key;seen.Add(key);p.Renamed++;
  }
  return h;
 }
 static bool MatchesClock(double[] seconds,List<double> relative){
  for(int i=0;i<seconds.Length;i++)
   if(!Ok(relative[i])||!Ok(seconds[i])||i>0&&seconds[i]<=seconds[i-1]||Math.Abs(seconds[i]-relative[i])>0.5e-9)return false;
  return true;
 }
 public static Data Load(string path,string time=null,double scale=1,bool byRow=false,CalendarMapping calendar=null,TableOptions options=null,TimelineOptions timing=null){
  return Load(new TableSource(path),time,scale,byRow,calendar,options,null,timing);
 }
 internal static Data Load(TableSource source,string time=null,double scale=1,bool byRow=false,CalendarMapping calendar=null,TableOptions options=null,Action<int> progress=null,TimelineOptions timing=null){
  var d=new Data{ByRow=byRow,Table=options};
  using(var p=new TableReader(source,options)){
   var h=Header(p);d.TableDescription=p.Description;
   long n=p.LineNumber;var row=p.ReadFields();
   if(row==null)throw new InvalidDataException("表头后没有数据行。");
   if(time==null&&!byRow&&calendar==null){
    var guess=ClockGuess.Detect(h,row,()=>{
     var sample=new List<string[]>();
     using(var probe=new TableReader(source,options)){
      Header(probe);
      while(sample.Count<8&&!probe.EndOfData)sample.Add(probe.ReadFields());
     }
     return sample;
    });
    calendar=guess.Calendar;time=guess.Number;
    if(scale==1)scale=guess.Scale;
    if(timing==null)timing=guess.Timing;
   }
   if(!Ok(scale)||scale<=0)throw new Exception("无效时间比例");
   if(!byRow&&timing!=null)d.Timing=timing;
   d.Timing.Validate(calendar,time,h);
   bool dual=d.Timing.Primary!=null;
   if(dual)time=d.Timing.Primary;
   d.InputScale=scale;d.InputCalendar=calendar;
   var reader=calendar==null?null:new CalendarReader(calendar,h);
   var skip=reader!=null&&!calendar.KeepComponents?new HashSet<string>(calendar.Fields()):new HashSet<string>();
   int timeIndex=(reader==null||dual)&&!byRow?Array.IndexOf(h,time):-1;
   if(reader==null&&!byRow&&timeIndex<0)throw new Exception("找不到数值列 "+time);
   var issues=new Dictionary<int,long>();
   double previous=double.NegativeInfinity;
   var relative=new List<double>();
   var cols=h.Select(x=>skip.Contains(x)?null:new List<double>()).ToArray();
   var values=new double[h.Length];
   bool fast=false;int count=0;
   do{
    double moment=reader==null?0:dual?reader.ReadOptional(row,n):reader.Read(row,n);
    if(reader!=null)relative.Add(moment);
    for(int j=0;j<h.Length;j++){
     if(cols[j]==null)continue;
     double x=values[j];
     if(!fast&&(!double.TryParse(row[j],NumberStyles.Float,CultureInfo.InvariantCulture,out x)||!Ok(x)))x=double.NaN;
     if(j==timeIndex)moment=x*scale;
     cols[j].Add(x);
    }
    if(!Ok(moment)||moment<previous){
     if(count==0||double.IsInfinity(moment))throw new Exception("时间列第 "+n+" 行不是有效数值。");
     issues.Add(count,n);
    }
    previous=moment;
    count++;
    if(progress!=null&&(count&8191)==0)progress(count);
    n=p.LineNumber;
    fast=reader==null&&p.TryNumbers(values);
    if(!fast)row=p.ReadFields();
   }while(fast||row!=null);
   for(int j=0;j<h.Length;j++)if(cols[j]!=null&&cols[j].Any(Ok))d.Y.Add(h[j],cols[j].ToArray());
   d.Time=time;
   double[] aux=null;
   if(dual){
    aux=relative.ToArray();
    d.Origin=reader.Origin;d.Utc=reader.Utc;
    d.RawTimeKey=time;
    var original=d.Get(time);
    var elapsed=new double[count];
    for(int i=0;i<count;i++)elapsed[i]=(original[i]-original[0])*scale;
    d.Time=d.AddTimeColumn("相对时间(s)",elapsed);
    if(d.Timing.KeepRaw)d.AuxKey=d.AddTimeColumn("辅助相对时间(s)",aux);
    else d.Y.Remove(time);
   }else if(reader!=null){
    d.Origin=reader.Origin;d.Utc=reader.Utc;
    d.Time="相对时间(s)";
    // A displayed timestamp rounds to nanoseconds. Keep the full numeric precision of our CSV export.
    double[] exported;
    bool reuse=(calendar.Stamp=="采集时刻"||calendar.Clock=="采集时刻"||calendar.Stamp=="拼接时刻"||calendar.Clock=="拼接时刻")&&d.Y.TryGetValue(d.Time,out exported)&&
       exported[0]==0&&MatchesClock(exported,relative);
    if(!reuse){
     while(d.Y.ContainsKey(d.Time))d.Time+="_";
     d.Y.Add(d.Time,relative.ToArray());
    }
   }
   if(!byRow){
    d.T=d.Get(d.Time);
    if(scale!=1&&reader==null)for(int i=0;i<d.T.Length;i++)d.T[i]*=scale;
    if(d.Timing.Auxiliary!=null){
     d.AuxKey=d.Timing.Auxiliary;
     if(!d.Y.TryGetValue(d.AuxKey,out aux))aux=cols[Array.IndexOf(h,d.AuxKey)].ToArray();
     if(!d.Timing.KeepRaw)d.Y.Remove(d.AuxKey);
    }
    d.PrepareTimeline(issues,aux);
    if(dual&&!d.ByRow){
     int at=Array.FindIndex(aux,Ok);
     if(at>=0&&d.T[at]<315537897600d)d.Origin-=(decimal)d.T[at];
     else d.NoCalendar=true;
     if(calendar.HasDate&&(d.Origin<0||d.T.Last()>=315537897600d||d.Origin+(decimal)d.T.Last()>=315537897600m))d.NoCalendar=true;
    }
    if(!dual&&d.Timing.KeepRaw&&(d.FirstBackstep>0||d.EstimatedTimes>0&&(reader==null||timing!=null))&&(!d.ByRow||reader!=null)&&d.Y.Count>=2){
     d.RawTimeKey=reader==null?"原始时间(s)":"原始相对时间(s)";
     while(d.Y.ContainsKey(d.RawTimeKey))d.RawTimeKey+="_";
     var raw=reader==null?cols[timeIndex].ToArray():relative.ToArray();
     if(reader==null&&scale!=1)for(int i=0;i<raw.Length;i++)raw[i]*=scale;
     d.Y.Add(d.RawTimeKey,raw);
    }
    if(d.ByRow){
     if(reader!=null)d.Y.Remove(d.Time);
     else d.Y[d.Time]=cols[timeIndex].ToArray();
    }
   }
   if(d.ByRow){
    int length=reader==null?cols[0].Count:relative.Count;
    d.Time="样本序号";while(d.Y.ContainsKey(d.Time))d.Time+="_";
    d.T=Enumerable.Range(0,length).Select(i=>(double)i).ToArray();
    d.Y.Add(d.Time,d.T);
   }
   if(d.Y.Count<2)throw new Exception("缺少信号列，请检查文件或改用样本序号。");
   d.Phases.Add(new Span{Name="全程",End=d.T.Length-1});
   d.RecordingRanges();
   return d;
  }
 }
 public double[] Get(string s){
  double[] x;
  if(!Y.TryGetValue(s,out x))throw new Exception("找不到数值列 "+s);
  return x;
 }
 public void Apply(Recipe r){
  string name=r.Name.Trim();
  if(Removed.ContainsKey(name))throw new Exception("该名称已在已删信号中，请先恢复或换一个名称。");
  if(name==""||Y.ContainsKey(name)||name.Contains("]"))throw new Exception("请使用未占用的名称，不能含 ]");
  var formula=new Formula(this,r.Expr);
  var f=formula.Parse();
  var a=new double[T.Length];
  if(Independent){
   // Aggregate and lookup formulas must see only the current recording.
   for(int start=0,end;start<T.Length;start=end){
    end=start+1;while(end<T.Length&&!BreakBefore(end))end++;
    var part=new Data{T=new double[end-start],Time=Time};
    Array.Copy(T,start,part.T,0,end-start);
    foreach(var key in formula.References){
     var col=new double[end-start];Array.Copy(Get(key),start,col,0,col.Length);part.Y.Add(key,col);
    }
    var evaluate=new Formula(part,r.Expr).Parse();
    for(int i=start;i<end;i++)a[i]=evaluate(i-start);
   }
  }else for(int i=0;i<T.Length;i++)a[i]=f(i);
  for(int i=0;i<a.Length;i++)if(!Ok(a[i]))a[i]=double.NaN;
  int n=a.Length;
  var b=new double[n];
  if(r.IsStage){
   int count=0;
   for(int i=0;i<n;i++){
    if(!Ok(a[i])||a[i]==0)continue;
    int start=i;
    while(i+1<n&&!BreakBefore(i+1)&&Ok(a[i+1])&&a[i+1]!=0)i++;
    if(T[i]-T[start]<r.Arg)continue;
    count++;
    if(!r.NumbersOnly)Phases.Add(new Span{Name=name+" #"+count,Rule=name,Start=start,End=i});
    for(int j=start;j<=i;j++)b[j]=count;
   }
   if(count==0)throw new Exception("没有符合条件和最短时长的阶段");
  }else if(r.Kind=="公式")b=a;
  else if(r.Kind=="移动平均"){
   if(r.Arg<1||r.Arg>n||r.Arg!=Math.Floor(r.Arg))throw new Exception("窗口须为 1 至样本数之间的整数");
   int w=(int)r.Arg,k=0,start=0; double sum=0;
   for(int i=0;i<n;i++){
    if(BreakBefore(i)){sum=0;k=0;start=i;}
    if(Ok(a[i])){sum+=a[i];k++;}
    if(i-start>=w&&Ok(a[i-w])){sum-=a[i-w];k--;}
    b[i]=k==0?double.NaN:sum/k;
   }
  }else if(r.Kind=="低通滤波"||r.Kind=="求导"||r.Kind=="积分"){
   if(r.Kind=="低通滤波"&&r.Arg<=0)throw new Exception("截止频率必须为正数");
   double total=0;
   for(int i=0;i<n;i++){
    if(Independent&&BreakBefore(i))total=0;
    bool first=i==0||BreakBefore(i)||!Ok(a[i-1]);
    double dt=first?0:T[i]-T[i-1];
    if(!Ok(a[i]))b[i]=double.NaN;
    else if(r.Kind=="求导")b[i]=first?double.NaN:(a[i]-a[i-1])/dt;
    else if(r.Kind=="积分"){
     if(!first)total+=(a[i]+a[i-1])*0.5*dt;
     b[i]=total;
    }else b[i]=first?a[i]:a[i]+(b[i-1]-a[i])*Math.Exp(-2*Math.PI*r.Arg*dt);
   }
  }else b=ControlOps.Calculate(r,a,T,Breaks,Independent);
  for(int i=0;i<n;i++)if(!Ok(b[i]))b[i]=double.NaN;
  if(!b.Any(Ok))throw new Exception("计算没有产生有效数值，请检查输入和公式");
  r.Name=name;Y.Add(name,b);Inputs.Add(name,formula.References);
 }
 public void Save(string path,Span s){
  var names=new[]{Time}.Concat(Y.Keys.Where(x=>x!=Time)).ToArray();
  var cols=names.Select(Get).ToArray();
  if(!ByRow&&Mapping==null&&InputScale!=1){
   names[0]="时间(s)";while(names.Skip(1).Contains(names[0]))names[0]+="_";
  }
  using(var w=new StreamWriter(path,false,new UTF8Encoding(true))){
   string label=ClockLabel;while(names.Contains(label))label+="_";
   w.WriteLine((Mapping==null?"":label+",")+string.Join(",",names.Select(x=>"\""+x.Replace("\"","\"\"")+"\"")));
   for(int i=s.Start;i<=s.End;i++)w.WriteLine((Mapping==null?"":StampAt(i)+",")+string.Join(",",cols.Select(x=>Num(x[i]))));
  }
 }
}

// Compile only the supported arithmetic grammar. No script runtime or file access.
partial class Formula {
 delegate double Fn(int i);
 public readonly HashSet<string> References=new HashSet<string>();
 Data data;
 string text;
 int pos,depth;
 static string[][] ops={new[]{"||"},new[]{"&&"},new[]{">=","<=","==","!=","<>","=",">","<"},new[]{"+","-"},new[]{"*","/"},new[]{"^"}};
 public Formula(Data d,string s){data=d;text=s.Trim();if(text.StartsWith("="))text=text.Substring(1);if(text.Length>2048)throw new Exception("公式过长");}
 bool Eat(string s){
  while(pos<text.Length&&char.IsWhiteSpace(text[pos]))pos++;
  if(string.CompareOrdinal(text,pos,s,0,s.Length)!=0)return false;
  pos+=s.Length;return true;
 }
 Exception Error(){return new Exception("公式第 "+(pos+1)+" 个字符附近有误，请用 [列名] 引用数据");}
 public Func<int,double> Parse(){var f=Read(0);if(pos!=text.Length)throw Error();return i=>f(i);}
 Fn Read(int level){
  if(++depth>128)throw Error();
  Fn f;
  if(level==ops.Length){f=Atom();while(Eat("%")){var prev=f;f=i=>prev(i)/100;}}
  else{
   f=Read(level+1);
   while(true){
    string op=ops[level].FirstOrDefault(Eat);
    if(op==null)break;
    var left=f;var right=Read(op=="^"?level:level+1);
    f=i=>Calc(op,left(i),right(i));
   }
  }
  depth--;return f;
 }
 Fn Atom(){
  if(Eat("-")){var a=Read(5);return i=>-a(i);}
  if(Eat("+"))return Read(5);
  if(Eat("(")){var a=Read(0);if(!Eat(")"))throw Error();return a;}
  if(Eat("[")){
   int end=text.IndexOf(']',pos);if(end<0)throw Error();
   string key=text.Substring(pos,end-pos);References.Add(key);
   var col=data.Get(key);pos=end+1;return i=>col[i];
  }
  var m=Regex.Match(text.Substring(pos),@"^((?:\d+\.?\d*|\.\d+)(?:[Ee][+-]?\d+)?|[\p{L}_][\w.]*)");
  if(!m.Success)throw Error();
  string word=m.Value;pos+=word.Length;
  double v;if(double.TryParse(word,NumberStyles.Float,CultureInfo.InvariantCulture,out v))return i=>v;
  if(Eat("("))return Function(word);
  if(!data.Y.ContainsKey(word)){
   if(word.ToUpperInvariant()=="TRUE")return i=>1;
   if(word.ToUpperInvariant()=="FALSE")return i=>0;
  }
  if(word!="t")References.Add(word);
  var values=word=="t"?data.T:data.Get(word);
  return i=>values[i];
 }
 static double Calc(string op,double a,double b){
  if(!Data.Ok(a)||!Data.Ok(b))return double.NaN;
  switch(op){
   case "+":return a+b;case "-":return a-b;case "*":return a*b;case "/":return b==0?double.NaN:a/b;
   case "^":return Math.Pow(a,b);
   case ">":return a>b?1:0;case "<":return a<b?1:0;case ">=":return a>=b?1:0;case "<=":return a<=b?1:0;
   case "=":case "==":return a==b?1:0;case "<>":case "!=":return a!=b?1:0;case "&&":return a!=0&&b!=0?1:0;
   default:return a!=0||b!=0?1:0;
  }
 }
}
