using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Globalization;
using System.Collections.Generic;
using Microsoft.VisualBasic.FileIO;

// A null separator or a zero row keeps that part of future imports automatic.
public sealed class TableOptions {
 public string Separator;
 public int HeaderRow;
}

// The probe, preview and final import reopen the same input. Pasted text stays in
// memory and is never stored as a filename or attached to a saved analysis.
sealed class TableSource {
 public readonly string Name;
 readonly string text;
 readonly Encoding encoding;
 public bool IsPaste{get{return text!=null;}}
 public bool HasTabs{get{return IsPaste&&text.IndexOf('\t')>=0;}}
 public TableSource(string path){Name=path;encoding=Data.TableEncoding(path);}
 TableSource(string value,string title){text=value;Name=title;}
 public static TableSource Pasted(string value){
  if(string.IsNullOrWhiteSpace(value)||value.TrimEnd('\r','\n').IndexOfAny(new[]{'\r','\n'})<0)
   throw new InvalidDataException("请先在 Excel 中选中表头和至少一行数据，按 Ctrl+C 复制后再粘贴。");
  return new TableSource(value,"粘贴的表格.tsv");
 }
 public TextReader Open(){
  if(IsPaste)return new StringReader(text);
  return new StreamReader(Name,encoding,true,65536);
 }
}

sealed class TableReader:IDisposable {
 internal const string Spaces=" ",Wide="  ";
 internal static readonly string[] Separators={"\t",",",";","|","，","；","｜","、","^",Spaces,Wide};
 internal static string Label(string s){
  switch(s){
   case null:return "自动识别";
   case "\t":return "制表符 Tab";
   case Spaces:return "空格或 Tab";
   case Wide:return "多空格或 Tab";
   case ",":return "逗号 ,";
   case ";":return "分号 ;";
   case "|":return "竖线 |";
   case "，":return "中文逗号 ，";
   case "；":return "中文分号 ；";
   case "｜":return "中文竖线 ｜";
   case "、":return "顿号 、";
   default:return s;
  }
 }
 TextFieldParser delimited;
 readonly TableSource source;
 readonly TextReader input;
 readonly char[] separatorChar;
 readonly bool whitespace,fastNumbers;
 readonly int headerWidth;
 string next;
 long number;
 int columns;
 public readonly string Separator;
 public readonly int HeaderRow;
 public int Renamed;
 public string Description{get{return Label(Separator)+"  ·  表头第 "+HeaderRow+" 行"+(Renamed>0?"  ·  自动命名 "+Renamed+" 列":"");}}
 public long LineNumber{get{return delimited!=null?delimited.LineNumber:number;}}
 public bool EndOfData{get{return delimited!=null?delimited.EndOfData:next==null;}}

 static bool Gap(char c){return char.IsWhiteSpace(c)||c=='\uFEFF';}
 // Keep single spaces inside unquoted labels such as "Motor speed" in aligned tables.
 static bool Boundary(string line,int i,bool wide){
  if(!Gap(line[i]))return false;
  return !wide||line[i]!=' '||i+1==line.Length||Gap(line[i+1]);
 }
 static string[] Split(string line,long n,bool wide){
  var fields=new List<string>();
  for(int i=0;i<line.Length;){
   if(Gap(line[i])){i++;continue;}
   if(line[i]!='"'){
    int start=i;
    while(i<line.Length&&!Boundary(line,i,wide))i++;
    fields.Add(line.Substring(start,i-start).Trim());
    continue;
   }
   i++;var value=new StringBuilder();bool closed=false;
   while(i<line.Length){
    char c=line[i++];
    if(c!='"'){value.Append(c);continue;}
    if(i<line.Length&&line[i]=='"'){value.Append('"');i++;continue;}
    closed=true;break;
   }
   if(!closed||i<line.Length&&!Gap(line[i]))throw new InvalidDataException("第 "+n+" 行的引号或分隔符有误。");
   fields.Add(value.ToString());
  }
  return fields.ToArray();
 }

 // Probe just a bounded prefix. The actual delimited reader still handles quoted line breaks.
 static string[] Probe(string line,string sep){
  if(sep==Spaces||sep==Wide){
   try{return Split(line,0,sep==Wide);}catch(InvalidDataException){return new string[0];}
  }
  var values=new List<string>();
  bool quoted=false;int start=0;
  for(int i=0;i<line.Length;i++){
   if(line[i]=='"')quoted=!quoted;
   else if(!quoted&&line[i]==sep[0]){
    values.Add(line.Substring(start,i-start).Trim().Trim('"'));start=i+1;
   }
  }
  values.Add(line.Substring(start).Trim().Trim('"'));return values.ToArray();
 }
 static bool Numeric(string s){
  double value;return double.TryParse(s,NumberStyles.Float,CultureInfo.InvariantCulture,out value);
 }
 static string[] AlignHeader(string[] fields,int width){
  if(width<1||fields.Length<=width)return fields;
  // Some loggers pad the header with separators. Never remove a field if rows use its position.
  int end=fields.Length,start=0;
  while(end>width&&string.IsNullOrWhiteSpace(fields[end-1]))end--;
  while(end-start>width&&string.IsNullOrWhiteSpace(fields[start]))start++;
  if(end-start==width)return fields.Skip(start).Take(width).ToArray();
  var labels=fields.Where(f=>!string.IsNullOrWhiteSpace(f)).ToArray();
  if(labels.Length==width)return labels;
  // Whitespace loggers sometimes prefix the labels with a comment marker and put
  // units in separate tokens. Only join them if the data independently confirms the width.
  var joined=new List<string>();
  foreach(var value in labels){
   if(joined.Count==0&&(value=="#"||value=="//"||value=="%"))continue;
   if(joined.Count>0&&value.Length>2&&(value.StartsWith("(")&&value.EndsWith(")")||
      value.StartsWith("[")&&value.EndsWith("]")))joined[joined.Count-1]+=value;
   else joined.Add(value);
  }
  return joined.Count==width?joined.ToArray():fields;
 }
 sealed class Match {
  public double Score=double.NegativeInfinity;
  public int Row,Width;
  public string Separator;
 }
 static Match Detect(TableSource source,TableOptions options){
  int requested=options==null?0:options.HeaderRow;
  string chosen=options==null?null:options.Separator;
  if(chosen!=null&&chosen!=Wide&&(chosen.Length!=1||chosen[0]=='"'||chosen[0]=='\r'||chosen[0]=='\n'))
   throw new InvalidDataException("请选择分隔符，或输入一个分隔字符。");
  var lines=new List<string>();var numbers=new List<int>();
  using(var reader=source.Open()){
   int total=0;
   for(int i=1;lines.Count<32&&total<524288;i++){
    var text=reader.ReadLine();if(text==null)break;
    if(i<requested)continue;
    if(string.IsNullOrWhiteSpace(text)){
     if(i==requested)throw new InvalidDataException("指定的第 "+i+" 行是空行，请调整表头行号。");
     continue;
    }
    lines.Add(text);numbers.Add(i);total+=text.Length;
   }
  }
  if(lines.Count==0)throw new InvalidDataException(requested==0?"文件中没有可读取的表头和数据。":"找不到指定的表头行。");
  var best=new Match{Row=numbers[0],Separator=chosen??","};
  foreach(var sep in chosen==null?Separators:new[]{chosen}){
   if(chosen==null&&sep!=Spaces&&sep!=Wide&&!lines.Any(l=>l.IndexOf(sep[0])>=0))continue;
   var cells=lines.Select(l=>Probe(l,sep)).ToArray();
   for(int k=0;k<Math.Min(requested>0?1:12,lines.Count);k++){
    var h=cells[k];
    if(k>0&&(h.Any(Numeric)||cells[k-1].Any(Numeric)))break; // Never silently promote a numeric sample to header.
    if(h.Length<2)continue;
    var sample=cells.Skip(k+1).Take(16).ToArray();
    int width=sample.GroupBy(a=>a.Length).OrderByDescending(g=>g.Count()).Select(g=>g.Key).FirstOrDefault();
    if(width>=2&&sample.Count(a=>a.Length==width)>sample.Length/2)h=AlignHeader(h,width);
    int fit=0,values=0,numeric=0;
    foreach(var row in sample){
     if(row.Length!=h.Length&&!(row.Length>h.Length&&row.Skip(h.Length).All(string.IsNullOrWhiteSpace)))continue;
     fit++;
     foreach(var item in row){
      if(string.IsNullOrWhiteSpace(item))continue;
      values++;if(Numeric(item))numeric++;
     }
    }
    // Require strong evidence before skipping any leading title or comment lines.
    if(k>0&&(fit!=sample.Length||numeric==0||h.All(string.IsNullOrWhiteSpace)))continue;
    double score=100.0*fit/Math.Max(1,sample.Length)+15.0*numeric/Math.Max(1,values)
      +Math.Min(12,h.Count(f=>!string.IsNullOrWhiteSpace(f)))-k*3;
    if(sep!=Spaces&&sep!=Wide)score+=4;
    if(sep==Wide)score-=1;
    if(h.All(string.IsNullOrWhiteSpace))score-=12;
    if(score>best.Score)best=new Match{Score=score,Row=numbers[k],Separator=sep,Width=h.Length};
    if(k==0&&fit==sample.Length&&numeric>0&&!h.All(string.IsNullOrWhiteSpace))break;
   }
  }
  return best;
 }
 public TableReader(TableSource source,TableOptions options=null){
  var match=Detect(source,options);
  Separator=match.Separator;HeaderRow=match.Row;headerWidth=match.Width;
  this.source=source;separatorChar=new[]{Separator[0]};
  whitespace=Separator==Spaces||Separator==Wide;
  fastNumbers=Separator!=Wide&&"0123456789.+-eE".IndexOf(Separator[0])<0;
  input=source.Open();
  for(number=0;number<HeaderRow-1;number++)input.ReadLine();
  Advance();
 }
 void Advance(){
  do{next=input.ReadLine();number++;}while(next!=null&&string.IsNullOrWhiteSpace(next));
 }
 // Ordinary decimal sensor rows need neither a string nor a culture lookup per cell.
 // Leave the line untouched on any unusual field so ReadFields handles the full grammar.
 public bool TryNumbers(double[] values){
  if(!fastNumbers||delimited!=null||next==null)return false;
  string s=next;int i=0,len=s.Length;
  char sep=Separator[0];bool spaces=Separator==Spaces;
  for(int j=0;j<values.Length;j++){
   if(spaces)while(i<len&&Gap(s[i]))i++;
   bool quoted=i<len&&s[i]=='"';
   if(quoted)i++;
   int field=i;
   bool negative=i<len&&s[i]=='-';
   if(negative||i<len&&s[i]=='+')i++;
   int start=i;
   long value=0;
   while(i<len&&(uint)(s[i]-'0')<=9)value=value*10+s[i++]-'0';
   int digits=i-start,places=0;
   if(i<len&&s[i]=='.'){
    start=++i;
    while(i<len&&(uint)(s[i]-'0')<=9)value=value*10+s[i++]-'0';
    places=i-start;digits+=places;
   }
   // Preserve .NET Framework rounding for long fractions and scientific notation.
   if(digits>15||places>4||i<len&&(s[i]=='e'||s[i]=='E')){
    while(i<len&&s[i]!='"'&&!(spaces?Gap(s[i]):s[i]==sep))i++;
    double x;
    values[j]=double.TryParse(s.Substring(field,i-field),NumberStyles.Float,CultureInfo.InvariantCulture,out x)&&Data.Ok(x)?x:double.NaN;
   }else if(digits!=0){
    double x=places==0?value:value/Powers[places];
    values[j]=negative&&value!=0?-x:x;
   }else if(i==field&&(!spaces||quoted))values[j]=double.NaN;
   else return false;
   if(quoted&&(i==len||s[i++]!='"'))return false;
   if(j+1<values.Length){
    if(i==len||!(spaces?Gap(s[i]):s[i]==sep))return false;
    i++;
   }
  }
  if(spaces)while(i<len&&Gap(s[i]))i++;
  if(i!=len)return false;
  Advance();return true;
 }
 static readonly double[] Powers={1,10,100,1000,1e4};
 string[] SimpleFields(){
  var fields=next.Split(separatorChar);
  for(int i=0;i<fields.Length;i++){
   string field=fields[i].Trim();
   if(field.IndexOf('"')>=0){
    if(field.Length<2||field[0]!='"'||field.IndexOf('"',1)!=field.Length-1)return null;
    field=field.Substring(1,field.Length-2).Trim();
   }
   fields[i]=field;
  }
  return fields;
 }
 public string[] ReadFields(){
  string[] fields=null;
  long line=LineNumber;
  if(delimited==null){
   if(next==null)return null;
   fields=whitespace?Split(next,number,Separator==Wide):SimpleFields();
   if(fields!=null)Advance();
   else{
    // The full CSV parser handles embedded delimiters, escaped quotes and line breaks.
    delimited=new TextFieldParser(source.Open());
    delimited.SetDelimiters(Separator);
    for(long i=1;i<number;i++)delimited.ReadLine();
   }
  }
  if(delimited!=null){
   try{fields=delimited.ReadFields();}
   catch(MalformedLineException ex){throw new InvalidDataException("第 "+ex.LineNumber+" 行无法按“"+Label(Separator)+"”拆分，请检查引号和分隔符。",ex);}
  }
  if(fields==null)return null;
  if(columns==0){
   fields=AlignHeader(fields,headerWidth);
   columns=fields.Length;
  }else if(fields.Length!=columns){
   if(fields.Length>columns&&fields.Skip(columns).All(string.IsNullOrWhiteSpace))Array.Resize(ref fields,columns);
   else throw new InvalidDataException("第 "+line+" 行按“"+Label(Separator)+"”读到 "+fields.Length+" 列，第 "+HeaderRow+" 行表头有 "+columns+" 列。请检查分隔符或缺失值。");
  }
  return fields;
 }
 public void Dispose(){
  if(delimited!=null)delimited.Dispose();
  input.Dispose();
 }
}
