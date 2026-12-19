using System;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Globalization;

partial class Formula {
 const double NA=double.NaN;
 static bool Valid(double x){return Data.Ok(x);}
 static Fn Constant(double x){return i=>x;}
 static Fn Unary(Fn arg,Func<double,double> op){
  return i=>{double x=arg(i);return Valid(x)?op(x):NA;};
 }
 static Fn Binary(Fn a,Fn b,Func<double,double,double> op){
  return i=>{double x=a(i),y=b(i);return Valid(x)&&Valid(y)?op(x,y):NA;};
 }
 static double RoundValue(double x,double digits,string mode){
  double scale=Math.Pow(10,Math.Truncate(digits)),v=x*scale;
  if(!Valid(v)||scale==0)return NA;
  if(mode=="ROUND")return Math.Round(v,MidpointRounding.AwayFromZero)/scale;
  return (mode=="ROUNDUP"?Math.Sign(v)*Math.Ceiling(Math.Abs(v)):Math.Truncate(v))/scale;
 }
 static bool In(string name,string names){return (" "+names+" ").Contains(" "+name+" ");}
 Fn Function(string word){
  string n=word.ToUpperInvariant();
  bool single=In(n,"COUNTIF SUMIF AVERAGEIF");
  bool multi=In(n,"COUNTIFS SUMIFS AVERAGEIFS MAXIFS MINIFS");
  var args=new List<Fn>();
  if(!Eat(")")){
   do{
    int j=args.Count;
    bool criterion=(single&&j==1)||(multi&&j%2==(n=="COUNTIFS"?1:0)&&j>0);
    if(criterion){
     string op="=";Fn threshold;
     if(Eat("\"")){
      int end=text.IndexOf('"',pos);if(end<0)throw Error();
      var match=Regex.Match(text.Substring(pos,end-pos).Trim(),@"^(>=|<=|<>|!=|==|>|<|=)?\s*(.+)$");
      double num;
      if(!match.Success||!double.TryParse(match.Groups[2].Value,NumberStyles.Float,CultureInfo.InvariantCulture,out num))
       throw new Exception(n+" 的条件应为数字或带比较符的数字，例如 \">=2\"");
      if(match.Groups[1].Success)op=match.Groups[1].Value;
      threshold=Constant(num);pos=end+1;
     }else threshold=Read(0);
     args.Add(Binary(args[j-1],threshold,(x,y)=>Calc(op,x,y)));
    }else args.Add(Read(0));
   }while(Eat(",")||Eat("，")||Eat(";"));
   if(!Eat(")"))throw Error();
  }
  int count=args.Count;
  var invalid=new Exception(n+" 参数个数错误，请查看函数库示例");
  if(n=="PI"||n=="ROW"||n=="TRUE"||n=="FALSE"){
   if(count!=0)throw invalid;
   if(n=="ROW")return i=>i+1;
   return Constant(n=="PI"?Math.PI:n=="TRUE"?1:0);
  }
  if(count<1)throw invalid;
  Fn a=args[0],b=count>1?args[1]:Constant(0);
  if(single||multi){
   bool counting=n.StartsWith("COUNT");
   if(single&&(count<2||count>(counting?2:3)))throw invalid;
   if(multi&&(count<2||count%2!=(counting?0:1)))throw invalid;
   int first=single||counting?1:2;
   Fn value=single&&count==3?args[2]:a;
   var selected=Enumerable.Range(0,data.T.Length).Where(i=>{
    for(int j=first;j<count;j+=2)if(args[j](i)!=1)return false;
    return true;
   });
   if(counting)return Constant(selected.Count());
   string operation=n.Substring(0,n.IndexOf("IF",StringComparison.Ordinal));
   double result=Stat(operation,selected.Select(i=>value(i)));
   if((operation=="MAX"||operation=="MIN")&&double.IsNaN(result))result=0;
   return Constant(result);
  }
  if(In(n,"SUM PRODUCT SUMSQ COUNT COUNTBLANK AVERAGE MIN MAX MEDIAN STDEV.S STDEV.P VAR.S VAR.P STDEV VAR MODE.SNGL")){
   // One argument covers the series. Multiple arguments are evaluated on the current row.
   if(count==1)return Constant(Stat(n,Series(a)));
   if(count==2&&n=="MIN")return Binary(a,b,Math.Min);
   if(count==2&&n=="MAX")return Binary(a,b,Math.Max);
   return i=>Stat(n,args.Select(f=>f(i)));
  }
  if(n=="SUMPRODUCT"){
   double sum=0;
   for(int i=0;i<data.T.Length;i++){
    double product=1;
    foreach(var f in args){var v=f(i);if(!Valid(v)){product=0;break;}product*=v;}
    sum+=product;
   }
   return Constant(sum);
  }
  if(n=="IF"){
   if(count!=3)throw invalid;
   return i=>{var v=a(i);return !Valid(v)?NA:v!=0?b(i):args[2](i);};
  }
  if(n=="IFS"){
   if(count%2!=0)throw invalid;
   return i=>{for(int j=0;j<count;j+=2){double v=args[j](i);if(!Valid(v))return NA;if(v!=0)return args[j+1](i);}return NA;};
  }
  if(n=="SWITCH"){
   if(count<3)throw invalid;
   return i=>{var v=a(i);if(!Valid(v))return NA;
    for(int j=1;j+1<count;j+=2)if(v==args[j](i))return args[j+1](i);
    return count%2==0?args[count-1](i):NA;};
  }
  if(n=="CHOOSE"){
   if(count<2)throw invalid;
   return i=>{int j=(int)a(i);return j>=1&&j<count?args[j](i):NA;};
  }
  if(In(n,"AND OR XOR")){
   return i=>{int hits=0;foreach(var f in args){var v=f(i);if(!Valid(v))return NA;if(v!=0)hits++;}
    return n=="AND"?(hits==count?1:0):n=="OR"?(hits>0?1:0):hits%2;};
  }
  if(n=="XLOOKUP"||n=="MATCH"){
   if(n=="XLOOKUP"?(count!=3&&count!=4):(count!=2&&count!=3))throw invalid;
   var map=new Dictionary<double,double>();
   for(int i=0;i<data.T.Length;i++){
    double key=b(i);
    if(Valid(key)&&!map.ContainsKey(key))map.Add(key,n=="MATCH"?i+1:args[2](i));
   }
   return i=>{double result;
    if(n=="MATCH"&&count==3&&args[2](i)!=0)return NA;
    return map.TryGetValue(a(i),out result)?result:count==4?args[3](i):NA;};
  }
  if(count==2){
   switch(n){
    case "IFERROR":return i=>{var v=a(i);return Valid(v)?v:b(i);};
    case "POWER":return Binary(a,b,Math.Pow);
    case "LOG":return Binary(a,b,Math.Log);
    case "ATAN2":return Binary(a,b,(x,y)=>x==0&&y==0?NA:Math.Atan2(y,x));
    case "MOD":return Binary(a,b,(x,y)=>y==0?NA:x-y*Math.Floor(x/y));
    case "QUOTIENT":return Binary(a,b,(x,y)=>Math.Truncate(x/y));
    case "ROUND":case "ROUNDDOWN":case "ROUNDUP":case "TRUNC":return Binary(a,b,(x,y)=>RoundValue(x,y,n));
    case "INDEX":{
     var values=Series(a).ToArray();
     return Unary(b,j=>j>=1&&j<=values.Length&&j==Math.Truncate(j)?values[(int)j-1]:NA);
    }
    case "LARGE":case "SMALL":case "PERCENTILE.INC":case "QUARTILE.INC":{
     var sorted=Series(a).Where(Valid).OrderBy(x=>x).ToArray();
     return Unary(b,k=>{
      if(n=="LARGE"||n=="SMALL")return k>=1&&k<=sorted.Length&&k==Math.Truncate(k)?sorted[n=="LARGE"?sorted.Length-(int)k:(int)k-1]:NA;
      if(n=="QUARTILE.INC")k=Math.Truncate(k)/4;
      if(k<0||k>1||sorted.Length==0)return NA;
      double pos=k*(sorted.Length-1);int j=(int)pos;
      return sorted[j]+(pos-j)*(sorted[(int)Math.Ceiling(pos)]-sorted[j]);
     });
    }
    case "CORREL":case "SLOPE":case "INTERCEPT":case "RSQ":return Constant(PairStat(n,a,b));
   }
  }
  if(count!=1)throw invalid;
  switch(n){
   case "ISNUMBER":return i=>Valid(a(i))?1:0;
   case "ISERROR":case "ISBLANK":return i=>Valid(a(i))?0:1;
   case "NOT":return Unary(a,x=>x==0?1:0);
   case "ABS":return Unary(a,Math.Abs);
   case "SQRT":return Unary(a,Math.Sqrt);
   case "INT":return Unary(a,Math.Floor);
   case "TRUNC":return Unary(a,Math.Truncate);
   case "SIGN":return Unary(a,x=>Math.Sign(x));
   case "EXP":return Unary(a,Math.Exp);
   case "LN":return Unary(a,Math.Log);
   case "LOG":return word=="log"?Unary(a,Math.Log):Unary(a,Math.Log10);
   case "LOG10":return Unary(a,Math.Log10);
   case "RADIANS":return Unary(a,x=>x*Math.PI/180);
   case "DEGREES":return Unary(a,x=>x*180/Math.PI);
   case "SIN":return Unary(a,Math.Sin);
   case "COS":return Unary(a,Math.Cos);
   case "TAN":return Unary(a,Math.Tan);
   case "ASIN":return Unary(a,Math.Asin);
   case "ACOS":return Unary(a,Math.Acos);
   case "ATAN":return Unary(a,Math.Atan);
   case "SINH":return Unary(a,Math.Sinh);
   case "COSH":return Unary(a,Math.Cosh);
   case "TANH":return Unary(a,Math.Tanh);
   default:throw new Exception("未识别函数或参数数量有误："+word+"，请查看函数库");
  }
 }
 IEnumerable<double> Series(Fn f){for(int i=0;i<data.T.Length;i++)yield return f(i);}
 static double Stat(string n,IEnumerable<double> values){
  int count=0,blank=0;double sum=0,product=1,sq=0,lo=double.PositiveInfinity,hi=double.NegativeInfinity,mean=0,m2=0;
  var list=n=="MEDIAN"||n=="MODE.SNGL"?new List<double>():null;
  foreach(double v in values){
   if(!Valid(v)){blank++;continue;}
   count++;sum+=v;product*=v;sq+=v*v;lo=Math.Min(lo,v);hi=Math.Max(hi,v);
   double delta=v-mean;mean+=delta/count;m2+=delta*(v-mean);
   if(list!=null)list.Add(v);
  }
  if(n=="COUNT")return count;
  if(n=="COUNTBLANK")return blank;
  if(n=="SUM")return sum;
  if(n=="SUMSQ")return sq;
  if(count==0)return NA;
  switch(n){
   case "AVERAGE":return mean;
   case "MIN":return lo;
   case "MAX":return hi;
   case "PRODUCT":return product;
   case "MEDIAN":list.Sort();return (list[count/2]+list[(count-1)/2])/2;
   case "MODE.SNGL":var g=list.GroupBy(x=>x).OrderByDescending(x=>x.Count()).First();return g.Count()>1?g.Key:NA;
   default:
    int divisor=n.EndsWith(".P")?count:count-1;
    if(divisor==0)return NA;
    return n.StartsWith("VAR")?m2/divisor:Math.Sqrt(m2/divisor);
  }
 }
 double PairStat(string n,Fn y,Fn x){
  double mx=0,my=0,xx=0,yy=0,xy=0;int count=0;
  for(int i=0;i<data.T.Length;i++){
   double u=x(i),v=y(i);if(!Valid(u)||!Valid(v))continue;
   count++;double dx=u-mx,dy=v-my;mx+=dx/count;my+=dy/count;
   xx+=dx*(u-mx);yy+=dy*(v-my);xy+=dx*(v-my);
  }
  if(xx==0)return NA;
  if(n=="SLOPE")return xy/xx;
  if(n=="INTERCEPT")return my-xy/xx*mx;
  double r=xy/Math.Sqrt(xx*yy);return n=="RSQ"?r*r:r;
 }
}
