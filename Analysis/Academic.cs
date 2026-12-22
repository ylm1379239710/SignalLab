using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;

static class Units {
 sealed class Definition {
  public string Group;
  public double Size;
  public Definition(string group,double size){Group=group;Size=size;}
 }
 static readonly Dictionary<string,Definition> units=new Dictionary<string,Definition>{
  {"m/s",new Definition("speed",1)},{"km/h",new Definition("speed",1.0/3.6)},{"cm/s",new Definition("speed",.01)},{"mm/s",new Definition("speed",.001)},
  {"m/s²",new Definition("acc",1)},{"g",new Definition("acc",9.80665)},
  {"m",new Definition("length",1)},{"mm",new Definition("length",.001)},{"cm",new Definition("length",.01)},{"km",new Definition("length",1000)},
  {"°",new Definition("angle",Math.PI/180)},{"rad",new Definition("angle",1)},
  {"°/s",new Definition("angular",Math.PI/180)},{"rad/s",new Definition("angular",1)},{"rpm",new Definition("angular",Math.PI/30)},
  {"V",new Definition("voltage",1)},{"mV",new Definition("voltage",.001)},{"A",new Definition("current",1)},{"mA",new Definition("current",.001)},
  {"N",new Definition("force",1)},{"kN",new Definition("force",1000)},{"N·m",new Definition("torque",1)},{"mN·m",new Definition("torque",.001)},
  {"Pa",new Definition("pressure",1)},{"kPa",new Definition("pressure",1000)},{"MPa",new Definition("pressure",1e6)},{"bar",new Definition("pressure",1e5)},
  {"s",new Definition("time",1)},{"ms",new Definition("time",.001)},{"µs",new Definition("time",1e-6)},
  {"Hz",new Definition("freq",1)},{"kHz",new Definition("freq",1000)},
  {"%",new Definition("ratio",.01)},{"1",new Definition("ratio",1)}
 };
 public static string[] Names{get{return units.Keys.ToArray();}}
 public static string[] Targets(string origin){
  if(!units.ContainsKey(origin))return new string[0];
  return units.Keys.Where(k=>units[k].Group==units[origin].Group).ToArray();
 }
 public static double Factor(string origin,string unit){
  if(string.IsNullOrEmpty(origin))return 1;
  Definition from,to;
  if(!units.TryGetValue(origin,out from)||string.IsNullOrEmpty(unit)||!units.TryGetValue(unit,out to)||from.Group!=to.Group)
   throw new Exception("请选择可以互相换算的单位，或关闭数值换算。");
  return from.Size/to.Size;
 }
}

public partial class PanelSpec {
 internal double YFactor{get{return Units.Factor(YFromUnit,YUnit);}}
 internal string AxisName{
  get{
   if(!string.IsNullOrWhiteSpace(YName))return YName.Trim();
   return Columns.Length==1?Columns[0]:"数值";
  }
 }
 internal string YCaption{
  get{return AxisName+(string.IsNullOrWhiteSpace(YUnit)?"":" ("+YUnit.Trim()+")");}
 }
 internal string XCaption(Data d,bool offset){
  return !string.IsNullOrEmpty(X)?X:d.ByRow?"样本序号":d.ClockLabels?d.ClockTitle():d.Restarts>0?"拼接时间 (s)":offset||d.Mapping!=null?"相对时间 (s)":"时间 (s)";
 }
 internal PanelSpec ForPreview(){
  var draft=(PanelSpec)MemberwiseClone();draft.CopyLines(this);draft.CopyLegend(this);
  draft.Notes=Notes.Select(n=>n.Copy()).ToList();return draft;
 }
 internal void StyleFrom(PanelSpec other){
  YName=other.YName;YUnit=other.YUnit;YFromUnit=other.YFromUnit;
  CopyLines(other);CopyLegend(other);
  for(int i=0;i<Math.Min(Notes.Count,other.Notes.Count);i++)Notes[i].Use(other.Notes[i]);
  CaptionOnly=other.CaptionOnly;ExportTitle=other.ExportTitle;ShowGrid=other.ShowGrid;OmitPins=other.OmitPins;OmitNotes=other.OmitNotes;
 }
}

partial class AxisTicks {
 public readonly List<double> Values=new List<double>();
 public readonly List<string> Labels=new List<string>();
 public readonly string Suffix;
 public readonly double Step;
 public AxisTicks(double low,double high,int target,double offset=0,Data calendar=null){
  Suffix="";
  double range=high-low;
  if(!Data.Ok(range)||range<=0)return;
  double raw=range/Math.Max(1,target);
  double power=Math.Pow(10,Math.Floor(Math.Log10(raw)));
  if(power<=0||!Data.Ok(power))return;
  double f=raw/power;
  Step=power*(f<1.5?1:f<2.3?2:f<3.6?2.5:f<7.5?5:10);
  if(Step<=0||!Data.Ok(Step))return;
  // Small panels still need a visible scale on either side of zero.
  if(Math.Floor((high-offset)/Step+1e-9)<=Math.Ceiling((low-offset)/Step-1e-9))Step*=.5;
  if(Step==0)return;
  double magnitude=Math.Max(Math.Abs(low-offset),Math.Abs(high-offset));
  double scale=1;
  if(magnitude>=1e5||magnitude<.001){
   int exponent=(int)Math.Floor(Math.Log10(magnitude));
   scale=Math.Pow(10,exponent);
   if(scale<=0||!Data.Ok(scale))scale=1;
   else Suffix="  ×10"+Superscript(exponent);
  }
  double first=Math.Ceiling((low-offset)/Step-1e-9);
  for(int i=0;i<64;i++){
   double value=(first+i)*Step;
   if(value>high-offset+Step*1e-8)break;
   double point=Math.Max(low,Math.Min(high,value+offset));
   if(Values.Count>0&&point<=Values.Last())continue;
   Values.Add(point);
   Labels.Add((Math.Abs(value)<Step*1e-10?0:value/scale).ToString("G14",CultureInfo.InvariantCulture).Replace("-","−"));
  }
  if(Values.Count==0){
   Values.Add(low);Labels.Add(((low-offset)/scale).ToString("G15",CultureInfo.InvariantCulture));
  }
  if(Labels.Distinct().Count()!=Labels.Count)for(int i=0;i<Values.Count;i++)
   Labels[i]=((Values[i]-offset)/scale).ToString("R",CultureInfo.InvariantCulture);
  if(calendar!=null&&calendar.ClockLabels){
   Suffix="";
   for(int i=0;i<Values.Count;i++)Labels[i]=calendar.AxisMoment(Values[i]);
  }
 }
 static string Superscript(int n){
  return string.Concat(n.ToString(CultureInfo.InvariantCulture).Select(c=>c=='-'?'⁻':"⁰¹²³⁴⁵⁶⁷⁸⁹"[c-'0']));
 }
}

partial class Plot {
 internal static readonly Color AxisInk=Color.FromArgb(36,44,52),Guide=Color.FromArgb(225,230,233);
 internal static readonly float[][] Dashes={null,new float[]{5.5f,2.7f},new float[]{5,2,1.2f,2},new float[]{1.2f,2},new float[]{8,2,1.2f,2,1.2f,2}};
 internal static Pen SeriesPen(Color color,float size,int line){
  var pen=new Pen(color,size){LineJoin=LineJoin.Round};
  if(line>0)pen.DashPattern=Dashes[line];
  return pen;
 }
}
