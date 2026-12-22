using System;
using System.Globalization;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

// Persist column names rather than positions so reordered files replay the same clock.
public sealed class CalendarMapping {
 public string Stamp,Date,Year,Month,Day,Clock,Hour,Minute,Second,Fraction;
 public string Order="ymd",FractionUnit="ms";
 public bool KeepComponents,ShowClock;
 internal IEnumerable<string> Fields(){
  return new[]{Stamp,Date,Year,Month,Day,Clock,Hour,Minute,Second,Fraction}.Where(x=>!string.IsNullOrEmpty(x));
 }
 internal bool HasDate{get{return Stamp!=null||Date!=null||Year!=null;}}
}
sealed class ClockGuess {
 public string Number;
 public double Scale=1;
 public CalendarMapping Calendar;
 public static ClockGuess Detect(string[] header,string[] row){
  var names=header.Select(x=>Regex.Replace(x.Trim().ToLowerInvariant(),@"[\s_\-\[\]（）()./]","").Replace("μ","u").Replace("µ","u")).ToArray();
  Func<string,string> match=choices=>{
   foreach(var name in choices.Split('|')){
    int at=Array.IndexOf(names,name);if(at>=0)return header[at];
   }
   return null;
  };
  Func<string,string> sample=key=>key!=null&&row!=null&&Array.IndexOf(header,key)<row.Length?row[Array.IndexOf(header,key)].Trim():"";
  var g=new ClockGuess();
  var m=new CalendarMapping{
   Year=match("年|年份|year|yyyy|yr"),Month=match("月|月份|month|mon|mo"),Day=match("日|日期日|day|dd"),
   Hour=match("时|小时|时钟时|hour|hours|hh|hr|h"),Minute=match("分|分钟|minute|minutes|min|mi"),
   Second=match("秒|秒数|second|seconds|ss|sec|secs"),Date=match("日期|年月日|采集日期|date|ymd|yyyymmdd"),
   Clock=match("时间|时刻|时分秒|time|clock|timeofday|hhmmss|采集时间|采集时刻|timestamp|时间戳")
  };
  if(m.Hour!=null&&match("y")!=null&&match("d")!=null&&header.Contains("M")&&header.Contains("m")){
   m.Year=match("y");m.Month="M";m.Day=match("d");m.Minute="m";
  }
  if(m.Year!=null&&m.Day!=null){
   if(m.Month==null)m.Month=header.FirstOrDefault(v=>v=="MM")??match("mm");
   if(m.Minute==null)m.Minute=header.FirstOrDefault(v=>v=="mm"&&v!=m.Month);
  }
  if(m.Hour!=null&&m.Minute==null)m.Minute=header.FirstOrDefault(v=>v=="mm"&&v!=m.Month)??(m.Month==null?match("mm"):null);
  if(m.Hour!=null&&m.Minute!=null&&m.Second==null)m.Second=match("s");
  foreach(string unit in new[]{"ms","us","ns"}){
   var col=match(unit=="ms"?"毫秒|ms|msec|millisecond|milliseconds|sss|fff":unit=="us"?"微秒|us|usec|microsecond|microseconds":"纳秒|ns|nsec|nanosecond|nanoseconds");
   if(col!=null){m.Fraction=col;m.FractionUnit=unit;break;}
  }
  bool ymd=m.Year!=null&&m.Month!=null&&m.Day!=null;
  bool hms=m.Hour!=null&&m.Minute!=null&&m.Second!=null;
  if(ymd)m.Date=null;else m.Year=m.Month=m.Day=null;
  if(hms)m.Clock=null;else m.Hour=m.Minute=m.Second=null;
  string stamp=match("datetime|日期时间|年月日时分秒|采集时刻|采集日期时间|timestamp|时间戳|日期时刻");
  if((ymd||m.Date!=null)&&(hms||m.Clock!=null)){
   g.Calendar=m;return g;
  }
  string candidate=new[]{stamp,m.Clock,m.Date,header[0]}.Where(v=>v!=null).Distinct()
   .FirstOrDefault(v=>Regex.IsMatch(sample(v),@"^\d{1,4}[-/.年]\d{1,2}[-/.月]\d{1,4}日?(?:[Tt ]|$|(?<=日)\d)|^\d{8}[Tt ]\d|^\d{14}(?:[.,]\d+)?$")&&
    (v==stamp||v==m.Clock||v==header[0]||!Regex.IsMatch(sample(v),@"^\d{14}$")));
  if(candidate!=null){
   if(candidate=="采集时刻"&&header.Length>1&&header[0]==candidate&&header[1]=="相对时间(s)")m.Fraction=null;
   g.Calendar=new CalendarMapping{Stamp=candidate,Fraction=m.Fraction,FractionUnit=m.FractionUnit};return g;
  }
  if(hms){g.Calendar=m;return g;}
  string clock=m.Clock??stamp??header[0];
  if(Regex.IsMatch(sample(clock),@"^\d{1,2}[:时]\d{1,2}")){
   g.Calendar=new CalendarMapping{Clock=clock,Fraction=m.Fraction,FractionUnit=m.FractionUnit};return g;
  }
  int index=Array.FindIndex(names,x=>Regex.IsMatch(x,@"^(time|timestamp|时间|时间戳|t|采样时间|相对时间|采集时间)(s|sec|秒|ms|毫秒|us|微秒|ns|纳秒)?$"));
  if(index<0)index=Array.FindIndex(header,x=>Regex.IsMatch(x,@"^(time|timestamp|时间|t)([ _\(].*)?$",RegexOptions.IgnoreCase));
  g.Number=header[Math.Max(0,index)];
  string column=names[Math.Max(0,index)];
  if(index>=0)g.Scale=Regex.IsMatch(column,"ms$|毫秒$")?.001:Regex.IsMatch(column,"us$|微秒$")?1e-6:Regex.IsMatch(column,"ns$|纳秒$")?1e-9:1;
  return g;
 }
}
sealed class CalendarReader {
 readonly CalendarMapping spec;
 readonly int[] components;
 readonly int stamp,date,year,month,day,clock,hour,minute,second,fraction;
 static readonly CultureInfo Invariant=CultureInfo.InvariantCulture;
 static readonly Regex DatePattern=new Regex(@"^(\d{1,4})[-./年](\d{1,2})[-./月](\d{1,4})日?$",RegexOptions.Compiled);
 static readonly Regex ZonePattern=new Regex(@"(Z|[+-]\d{2}:?\d{2})$",RegexOptions.Compiled|RegexOptions.IgnoreCase);
 public decimal Origin;
 public bool Utc;
 decimal previous,days;
 int samples;
 public CalendarReader(CalendarMapping spec,string[] header){
  this.spec=spec;
  var fields=spec.Fields().ToArray();
  if(fields.Length!=fields.Distinct().Count())throw new Exception("时间列不能重复选择。");
  Func<string,int> index=column=>{
   if(string.IsNullOrEmpty(column))return -1;
   int at=Array.IndexOf(header,column);
   if(at<0)throw new Exception("时间列缺失「"+column+"」。");
   return at;
  };
  components=fields.Select(index).ToArray();
  stamp=index(spec.Stamp);date=index(spec.Date);year=index(spec.Year);month=index(spec.Month);day=index(spec.Day);
  clock=index(spec.Clock);hour=index(spec.Hour);minute=index(spec.Minute);second=index(spec.Second);fraction=index(spec.Fraction);
  if(stamp<0&&clock<0&&Math.Min(hour,Math.Min(minute,second))<0)throw new Exception("时间列需要时、分、秒。");
  if((year>=0||month>=0||day>=0)&&Math.Min(year,Math.Min(month,day))<0)throw new Exception("时间列需要完整的年、月、日。");
 }
 static int Integer(string s,string label){
  int value;
  if(!int.TryParse(s.Trim(),NumberStyles.AllowDecimalPoint,Invariant,out value))throw new FormatException(label+"不是有效整数");
  return value;
 }
 static decimal Seconds(string s){
  decimal value;
  if(!decimal.TryParse(s.Trim().Replace(',','.'),NumberStyles.AllowDecimalPoint,Invariant,out value)||value>=60||decimal.Round(value,9)!=value)
   throw new FormatException("秒应为 0 到 60 之间，可保留 9 位小数");
  return value;
 }
 static decimal Day(int y,int m,int d){
  if(y<1000||y>9999)throw new FormatException("请使用四位年份，或调整日期顺序");
  try{return new DateTime(y,m,d).Ticks/TimeSpan.TicksPerSecond;}
  catch(ArgumentOutOfRangeException){throw new FormatException("日期无效，请检查年月日及闰年");}
 }
 decimal ParseDate(string s){
  var match=DatePattern.Match(s);
  if(s.Length==8&&s.All(char.IsDigit))return Day(Integer(s.Substring(0,4),"年"),Integer(s.Substring(4,2),"月"),Integer(s.Substring(6),"日"));
  if(!match.Success)throw new FormatException("无法识别日期「"+s+"」");
  int a=Integer(match.Groups[1].Value,"日期"),b=Integer(match.Groups[2].Value,"日期"),c=Integer(match.Groups[3].Value,"日期");
  return spec.Order=="dmy"?Day(c,b,a):spec.Order=="mdy"?Day(c,a,b):Day(a,b,c);
 }
 static decimal TimeOfDay(int h,int m,decimal s){
  if(h>23||m>59)throw new FormatException("小时应为 0–23，分钟应为 0–59");
  return h*3600+m*60+s;
 }
 static decimal ParseClock(string value){
  string s=value.Trim().Replace('时',':').Replace('分',':').TrimEnd('秒');
  var parts=s.Split(':');
  if(parts.Length==4&&parts[3].Length>=1&&parts[3].Length<=9&&parts[3].All(char.IsDigit))
   return TimeOfDay(Integer(parts[0],"时"),Integer(parts[1],"分"),Seconds(parts[2]+"."+parts[3]));
  if(parts.Length==2||parts.Length==3)return TimeOfDay(Integer(parts[0],"时"),Integer(parts[1],"分"),parts.Length==2?0:Seconds(parts[2]));
  int whole=s.Split('.',',')[0].Length;
  if(whole>0&&whole<5){s=s.PadLeft(s.Length+6-whole,'0');whole=6;}
  if(whole==5||whole==6)return TimeOfDay(Integer(s.Substring(0,whole-4),"时"),Integer(s.Substring(whole-4,2),"分"),Seconds(s.Substring(whole-2)));
  throw new FormatException("无法识别时刻「"+value+"」");
 }
 decimal Parse(string[] row){
  decimal value=0;int offset=0;bool zone=false;
  string time=clock>=0?row[clock].Trim():null;
  if(stamp>=0){
   string s=row[stamp].Trim();
   int split=s.IndexOfAny(new[]{' ','T','t'});
   if(split<0&&s.IndexOf('日')>=0&&!s.EndsWith("日"))split=s.IndexOf('日')+1;
   if(split<0&&s.Length>=14&&s.Substring(0,14).All(char.IsDigit))split=8;
   if(split<0){value=ParseDate(s);time="00:00:00";}
   else{
    value=ParseDate(s.Substring(0,split));time=s.Substring(split).TrimStart(' ','T','t');
   }
  }else if(date>=0)value=ParseDate(row[date].Trim());
  else if(year>=0)value=Day(Integer(row[year],"年"),Integer(row[month],"月"),Integer(row[day],"日"));
  if(time!=null){
   var match=ZonePattern.Match(time);
   if(match.Success){
    zone=true;time=time.Substring(0,match.Index).Trim();
    string z=match.Value.Replace(":","");
    if(z.Length>1){
     int hh=Integer(z.Substring(1,2),"时区"),mm=Integer(z.Substring(3,2),"时区");
     if(mm>59||hh>14||hh==14&&mm>0)throw new FormatException("时区偏移无效");
     offset=(z[0]=='-'?-1:1)*(hh*3600+mm*60);
    }
   }
   value+=ParseClock(time);
  }else value+=TimeOfDay(Integer(row[hour],"时"),Integer(row[minute],"分"),Seconds(row[second]));
  if(samples>0&&Utc!=zone)throw new FormatException("请勿混用带时区与不带时区的记录");
  Utc=zone;
  if(fraction>=0){
   int n=Integer(row[fraction],spec.Fraction);
   int divisor=spec.FractionUnit=="ns"?1000000000:spec.FractionUnit=="us"?1000000:1000;
   if(n>=divisor||value!=decimal.Truncate(value)&&n!=0)throw new FormatException("小数秒分量超出范围或与秒列重复");
   value+=(decimal)n/divisor;
  }
  value-=offset;
  if(!spec.HasDate){
   if(samples>0&&previous-days>=18*3600&&value<6*3600)days+=86400;
   value+=days;
  }
  if(spec.HasDate&&(value<0||value>=315537897600m))throw new FormatException("日期超出支持范围");
  if(samples==0)Origin=value;
  samples++;previous=value;return value;
 }
 public double Read(string[] row,long line){
  if(samples>0)foreach(int index in components)if(string.IsNullOrWhiteSpace(row[index]))return double.NaN;
  try{return (double)(Parse(row)-Origin);}
  catch(FormatException e){throw new Exception("时间列第 "+line+" 行错误，"+e.Message+"。");}
 }
 public static string Display(decimal stamp,bool date,bool utc){
  stamp=decimal.Round(stamp,9);
  if(!date)stamp=(stamp%86400+86400)%86400;
  var dt=new DateTime((long)decimal.Truncate(stamp)*TimeSpan.TicksPerSecond);
  string part=(stamp-decimal.Truncate(stamp)).ToString(".#########",Invariant);
  return dt.ToString(date?"yyyy-MM-dd HH:mm:ss":"HH:mm:ss",Invariant)+part+(utc?"Z":"");
 }
}

partial class Data {
 internal CalendarMapping InputCalendar;
 public CalendarMapping Mapping{get{return ByRow?null:InputCalendar;}}
 // An automatic sample axis must not force subsequent files in the template to ignore their clocks.
 internal string FallbackTime;
 internal string InputTime{get{return FallbackTime??Time;}}
 internal bool InputByRow{get{return ByRow&&FallbackTime==null;}}
 internal int EstimatedTimes;
 internal double SamplePeriod;
 internal static string PeriodLabel(double period){
  return "采样周期约 "+period.ToString("G5")+" s（"+(1/period).ToString("G5")+" Hz）";
 }
 internal string TimeNote{
  get{
   if(FallbackTime!=null)return "时间间隔无法分辨，已按样本序号计算";
   string period=SamplePeriod>0?PeriodLabel(SamplePeriod):"";
   return EstimatedTimes==0?period:period+(period==""?"":"  ·  ")+"已估算 "+EstimatedTimes.ToString("N0")+" 个时刻";
  }
 }
 // Repeated clock readings represent a group of samples between two distinct timestamps.
 internal static double DetectPeriod(double[] times){
  if(times.Length<3)return 0;
  var steps=new double[Math.Min(times.Length-1,4096)];
  int count=0;
  var random=new Random(17);
  for(int first=0,next;first<times.Length-1;first=next){
   next=first+1;
   while(next<times.Length&&times[next]==times[first])next++;
   if(next==times.Length)break;
   double dt=(times[next]-times[first])/(next-first);
   if(!(dt>0)||!Ok(dt))continue;
   // Reservoir sampling bounds the cost of sorting long recordings.
   int slot=count<steps.Length?count:random.Next(count+1);
   if(slot<steps.Length)steps[slot]=dt;
   count++;
  }
  int n=Math.Min(count,steps.Length);
  if(n<2)return 0;
  Array.Sort(steps,0,n);
  double median=steps[n/2];
  int matches=0;
  for(int i=0;i<n;i++)if(Math.Abs(steps[i]-median)<=median*.05)matches++;
  return matches*5>=n*3&&Ok(1/median)?median:0;
 }
 internal void PrepareTimeline(Dictionary<int,long> issues){
  SamplePeriod=DetectPeriod(T);
  if(SamplePeriod>0&&issues.Count>0){
   for(int i=1;i<T.Length-1;i++){
    double left=T[i-1],right=T[i+1];
    if(T[i]>=left&&T[i]<=right)continue;
    // Both neighbours must agree on exactly one missing sample. Leave genuine gaps intact.
    double span=right-left;
    if(!Ok(span)||Math.Abs(span-2*SamplePeriod)>SamplePeriod*.1)continue;
    double middle=left+span/2;
    if(middle<=left||middle>=right)continue;
    T[i]=middle;
    EstimatedTimes++;
   }
  }
  foreach(var issue in issues){
   int i=issue.Key;
   if(!Ok(T[i]))throw new Exception("时间列第 "+issue.Value+" 行为空或不是有效数值，无法推断时间。");
   if(i>0&&T[i]<T[i-1])throw new Exception("时间列第 "+issue.Value+" 行时间倒退，早于上一条时间。请检查日期或文件顺序。");
  }
  ResolveTies();
 }
 // Keep the measured anchors and avoid spreading duplicate frames across a recording pause.
 void ResolveTies(){
  double step=0;
  for(int i=1;i<T.Length;i++){
   if(T[i]>T[i-1]){step=T[i]-T[i-1];continue;}
   int first=i-1;
   double start=T[first];
   while(i<T.Length&&T[i]==start)i++;
   if(i<T.Length)step=(T[i]-start)/(i-first);
   if(SamplePeriod>0&&(i==T.Length||T[i]-start>(i-first+.5)*SamplePeriod))step=SamplePeriod;
   for(int j=first+1;j<i;j++){
    double value=start+step*(j-first);
    if(!Ok(value)||value<=T[j-1]||i<T.Length&&value>=T[i]||
       Mapping!=null&&Mapping.HasDate&&(value>=315537897600d||decimal.Round(Origin+(decimal)value,9)>=315537897600m)){
     FallbackTime=Time;
     ByRow=true;
     EstimatedTimes=0;SamplePeriod=0;
     return;
    }
    T[j]=value;
    EstimatedTimes++;
   }
  }
 }
 public double InputScale=1;
 internal decimal Origin;
 internal bool Utc;
 internal bool ClockLabels{get{return Mapping!=null&&Mapping.ShowClock;}}
 internal string AxisMoment(double seconds){
  decimal value=Origin+(decimal)seconds;
  if(Mapping.HasDate&&(value<0||value>=315537897600m))return "";
  var text=CalendarReader.Display(value,Mapping.HasDate,false);
  if(Mapping.HasDate)return T.Last()<86400?text.Substring(11):T.Last()<31536000?text.Substring(5):text;
  if(seconds<86400)return text;
  return "+"+(int)(seconds/86400)+"d "+text;
 }
 internal string ClockTitle(){
  string title=Utc?"采集时刻 (UTC)":"采集时刻";
  if(!Mapping.HasDate||T.Last()>=86400)return title;
  var start=StampAt(0).Substring(0,10);var end=StampAt(T.Length-1).Substring(0,10);
  return title+"   "+start+(start==end?"":" — "+end);
 }
 public string StampAt(int index){
  return Mapping==null?"":CalendarReader.Display(Origin+(decimal)T[index],Mapping.HasDate,Utc);
 }
}
