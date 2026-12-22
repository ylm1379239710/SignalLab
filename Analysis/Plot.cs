using System;
using System.Linq;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.Web.Script.Serialization;

partial class Plot {
 static readonly Color[] palette={Color.FromArgb(33,102,172),Color.FromArgb(183,55,39),Color.FromArgb(12,129,107),
  Color.FromArgb(127,76,151),Color.FromArgb(195,126,15),Color.FromArgb(74,81,89),Color.FromArgb(51,155,182),Color.FromArgb(163,72,114)};
 public static Color Hue(PanelSpec chart,string key){
  StrokeStyle stroke;
  if(chart.CurveStrokes.TryGetValue(key,out stroke)&&stroke.Ink.HasValue)return stroke.Color;
  int color;
  return chart.Colors.TryGetValue(key,out color)?Color.FromArgb(color):palette[Math.Max(0,Array.IndexOf(chart.Columns,key))%palette.Length];
 }
 public static Template Read(string file){
  return new JavaScriptSerializer().Deserialize<Template>(File.ReadAllText(file));
 }
 public static void Write(string file,Template t){
  File.WriteAllText(file,new JavaScriptSerializer().Serialize(t));
 }
 public static Data Run(string file,Template t){
  var d=Data.Load(file,t.Time,t.Scale,t.ByRow,t.Calendar,t.Table,t.Timing);
  foreach(var r in t.Steps)d.Apply(r);
  if(t.DeletedSignals!=null)d.RemoveSignals(t.DeletedSignals);
  ValidateCharts(d,t);
  return d;
 }
 internal static void ValidateCharts(Data d,Template t){
  foreach(var p in t.Charts){
   if(p==null||p.Columns==null||p.Hidden==null||p.Colors==null||p.Title==null)throw new Exception("图表模板无效");
   p.NormalizeLines();
   p.Fonts=p.Fonts==null?new ChartFonts():p.Fonts.Copy();
   p.Legend=p.Legend==null?new LegendStyle():p.Legend.Copy();
   if(!AxisTicks.Densities.Contains(p.GridDivisions))p.GridDivisions=1;
   if(p.PinLabels==null)p.PinLabels=new Dictionary<string,PinLabelPosition>();
   if(p.Notes==null)p.Notes=new List<PlotNote>();
   p.Notes.RemoveAll(n=>n==null||(n.Mark==null?string.IsNullOrWhiteSpace(n.Text):string.IsNullOrEmpty(n.Mark.Signal)||!Data.Ok(n.Mark.Time))||!Data.Ok(n.X)||!Data.Ok(n.Y));
   foreach(var note in p.Notes)note.Use(note);
   Units.Factor(p.YFromUnit,p.YUnit);
   if(!string.IsNullOrEmpty(p.X))d.Get(p.X);
   foreach(var col in p.Columns)d.Get(col);
  }
 }
 public static string Safe(string title){
  return Regex.Replace(title,@"[\\/:*?""<>|\x00-\x1F]","_").Substring(0,Math.Min(48,title.Length)).TrimEnd(' ','.');
 }
 public static int Export(string folder,Data d,IEnumerable<PanelSpec> charts,IEnumerable<Span> phases,IEnumerable<CursorStamp> stamps=null,ImageSettings output=null){
  output=output??new ImageSettings();output.Validate();
  Directory.CreateDirectory(folder);
  int i=0;
  foreach(var s in phases)foreach(var p in charts){
   if(p.Columns.Length==0)continue;
   string path=Path.Combine(folder,(++i).ToString("D3")+"_"+Safe(p.Title)+"_"+Safe(s.Name)+"."+output.Format);
   SaveFigure(path,d,p,s,stamps,output);
  }
  return i;
 }
}
