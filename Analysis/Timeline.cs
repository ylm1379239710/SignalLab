using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

// Calendar fields remain the calendar mapping. A numeric primary can run alongside them.
public sealed class TimelineOptions {
 public string Primary,Auxiliary;
 public double AuxScale=1,Period;
 public int Reset=1; // 0 automatic, 1 independent recordings, 2 explicit intervals in seconds
 public double[] Intervals;
 public bool Expand=true,DetectGaps=true,BreakLines=true,KeepRaw=true;
 internal void Validate(CalendarMapping calendar,string time,string[] fields){
  if(!Data.Ok(Period)||Period<0||Period>0&&!Data.Ok(1/Period))throw new Exception("采样周期须为正数，留空可自动识别。");
  if(Reset<0||Reset>2||Reset==2&&(Intervals==null||Intervals.Length==0||Intervals.Any(x=>!Data.Ok(x)||x<=0)))
   throw new Exception("请填写大于 0 的重置间隔，多个间隔用逗号分开。");
  if(Primary!=null&&(calendar==null||!fields.Contains(Primary)||calendar.Fields().Contains(Primary)))
   throw new Exception("时间列设置有误，请选择独立的高频数值列。");
  if(Auxiliary!=null&&(calendar!=null||Auxiliary==time||!fields.Contains(Auxiliary)||!Data.Ok(AuxScale)||AuxScale<=0))
   throw new Exception("时间列设置有误，请核对辅助列及其单位。");
 }
}

partial class ClockGuess {
 internal TimelineOptions Timing;
 internal static double UnitScale(string name){
  string key=Regex.Replace(name.ToLowerInvariant(),@"[\s_\-\[\]（）()./]","").Replace("μ","u").Replace("µ","u");
  return Regex.IsMatch(key,"ms$|毫秒$")?.001:Regex.IsMatch(key,"us$|微秒$")?1e-6:Regex.IsMatch(key,"ns$|纳秒$")?1e-9:1;
 }
 public static ClockGuess Detect(string[] header,string[] row,Func<IList<string[]>> preview=null){
  var g=DetectBase(header,row);
  if(row==null||g.Calendar!=null&&g.Calendar.Fields().Any(s=>s=="采集时刻"||s=="拼接时刻")&&header.Contains("相对时间(s)"))return g;
  string primary=null,aux=null;
  var candidates=new List<int>();
  for(int j=0;j<header.Length&&j<row.Length;j++){
   string key=header[j];
   if(g.Calendar!=null&&g.Calendar.Fields().Contains(key))continue;
   double x;
   if(!double.TryParse(row[j],NumberStyles.Float,CultureInfo.InvariantCulture,out x)||!Data.Ok(x))continue;
   string n=Regex.Replace(key.ToLowerInvariant(),@"[\s_\-\[\]（）()./]","").Replace("μ","u").Replace("µ","u");
   n=Regex.Replace(n,@"(ms|us|ns|sec|毫秒|微秒|纳秒|秒|s)$","");
   if(Regex.IsMatch(n,@"^(辅助时间戳?|低频时间戳?|实际时间|系统时间|世界时间|绝对时间|aux(time|timestamp)?|walltime|wallclock|systemtime|utctime|slowtime|realtime)$"))aux=key;
   else if(Regex.IsMatch(n,@"^(高频时间戳?|主时间戳?|设备时间戳?|运行时间|相对时间|采样时间|elapsed(time)?|uptime|fasttime|devicetime|maintime)$"))primary=key;
   else if(Regex.IsMatch(n,@"^(time|timestamp|时间|时间戳|t|采集时间)[12]?$"))candidates.Add(j);
  }
  if(primary==null&&candidates.Count>0){
   int main=candidates[0];
   if(candidates.Count==2&&preview!=null){
    var rows=preview();
    // Prefer the clock with more distinct readings when both names are generic.
    var ranked=candidates.OrderByDescending(j=>rows.Select(r=>r[j]).Distinct().Count()).ToArray();
    main=ranked[0];
    if(g.Calendar==null&&aux==null)aux=header[ranked[1]];
   }
   primary=header[main];
  }
  if(primary==null)return g;
  if(g.Calendar!=null)g.Timing=new TimelineOptions{Primary=primary};
  else{
   g.Number=primary;
   if(aux!=null)g.Timing=new TimelineOptions{Auxiliary=aux,AuxScale=UnitScale(aux)};
  }
  g.Scale=UnitScale(primary);
  return g;
 }
}

partial class Data {
 internal TimelineOptions Timing=new TimelineOptions();
 internal string AuxKey;
 internal int Calibrated;
 internal double AuxPeriod;
 internal bool DrawBreak(int i){return Timing.BreakLines&&BreakBefore(i);}
 internal bool Independent{get{return Timing.Reset==1&&Breaks!=null;}}
 internal string AddTimeColumn(string key,double[] values){
  while(Y.ContainsKey(key))key+="_";
  Y.Add(key,values);return key;
 }
 internal void RecordingRanges(){
  if(!Independent)return;
  int start=0;
  for(int i=1;i<=T.Length;i++){
   if(i<T.Length&&!BreakBefore(i))continue;
   Phases.Add(new Span{Name="采集段 "+Phases.Count,Start=start,End=i-1});
   start=i;
  }
 }
 // A slow clock is used only at a counter reset. Never sample-and-hold it as the primary.
 double JoinInterval(int row,int end,double[] aux){
  if(Timing.Reset==2){
   var values=Timing.Intervals;
   if(values.Length>1&&Restarts>values.Length)throw new Exception("手动间隔数量不足，请为每次重置各填一个值，或用一个值统一设置。");
   return values.Length==1?values[0]:values[Restarts-1];
  }
  if(aux!=null){
   int left=row-1,right=row;
   int limit=Restarts>1?RestartRows[Restarts-2]:0;
   while(left>=limit&&!Ok(aux[left]))left--;
   while(right<end&&!Ok(aux[right]))right++;
   if(left>=limit&&right<end){
    double dt=(aux[right]-aux[left])*Timing.AuxScale-(T[row-1]-T[left])-(T[right]-T[row]);
    // Reject an isolated forward spike or a backwards tick on either side of the seam.
    if(Ok(dt)&&dt>0&&dt>=SamplePeriod*.5&&(left==limit||!Ok(aux[left-1])||aux[left]>=aux[left-1])&&
       (right+1==end||!Ok(aux[right+1])||aux[right+1]>=aux[right])){
     Calibrated++;return dt;
    }
   }
  }
  return SamplePeriod;
 }
 internal string ResetNote(){
  string s=Timing.Reset==1?"独立分段，重置 "+Restarts+" 处":"已拼接 "+Restarts+" 处";
  if(Timing.Reset==2)return s+"，已使用手动间隔";
  if(Calibrated>0)s+="，辅助时间估算 "+Calibrated+" 处";
  if(Restarts>Calibrated)s+="，"+(Restarts-Calibrated)+" 处实际间隔未知，按 1 个周期显示";
  return s;
 }
}
