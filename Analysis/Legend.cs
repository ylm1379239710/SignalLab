using System;
using System.Drawing;
using System.Collections.Generic;
using System.Linq;

// Legend text is a presentation setting. Signal keys remain unchanged.
public class LegendStyle:ChartFont {
 public Dictionary<string,string> Names=new Dictionary<string,string>();
 public bool Inside,Vertical,White=true,ShowSingle,ForceOutside;
 public double X=.97,Y=.04;
 internal void RestorePosition(){Inside=Vertical=ForceOutside=false;X=.97;Y=.04;}
 internal string Caption(string key){
  string name;
  return Names.TryGetValue(key,out name)&&!string.IsNullOrWhiteSpace(name)?name:key;
 }
 internal void Rename(string key,string name){
  name=(name??"").Trim();
  if(name==""||name==key)Names.Remove(key);else Names[key]=name;
 }
 internal LegendStyle Copy(){
  var style=(LegendStyle)MemberwiseClone();
  style.Names=Names==null?new Dictionary<string,string>():new Dictionary<string,string>(Names);
  style.Use(this);
  style.X=Limit(X);style.Y=Limit(Y);
  return style;
 }
 static double Limit(double v){return Data.Ok(v)?Math.Max(0,Math.Min(1,v)):0;}
 internal RectangleF Place(RectangleF area,SizeF size){
  return new RectangleF(area.Left+(float)X*Math.Max(0,area.Width-size.Width),
   area.Top+(float)Y*Math.Max(0,area.Height-size.Height),size.Width,size.Height);
 }
 internal void Move(RectangleF area,SizeF size,float left,float top){
  // Relative positions use the available travel, so edge alignment survives resizing.
  X=Limit((left-area.Left)/Math.Max(1,area.Width-size.Width));
  Y=Limit((top-area.Top)/Math.Max(1,area.Height-size.Height));
  Inside=true;ForceOutside=false;
 }

}

public partial class PanelSpec {
 public LegendStyle Legend=new LegendStyle();
 public int GridDivisions=1;
 internal void CopyLegend(PanelSpec source){
  Legend=source.Legend.Copy();Fonts=source.Fonts.Copy();GridDivisions=source.GridDivisions;
 }
}

// The on-screen legend, the publication files and the draggable preview use the same measurements.
sealed class LegendLayout {
 internal sealed class Item {
  public string Key,Text;
  public RectangleF Rect;
 }
 internal readonly List<Item> Entries=new List<Item>();
 internal readonly SizeF Size;
 internal readonly float Pixels,Swatch,Gap;
 internal LegendLayout(Graphics g,LegendStyle style,string[] keys,float dpi,float maxWidth,float maxHeight,bool paper=false){
  float pixels=(float)style.Points*dpi/72;
  float sample=pixels*2.1f,gap=pixels*.48f,space=pixels*(paper?1.45f:.9f),pad=pixels*.32f;
  maxWidth=Math.Max(10,maxWidth);maxHeight=Math.Max(10,maxHeight);
  float x=pad,y=pad,width=0;
  using(var f=style.Face(pixels)){
   float rowHeight=Math.Max(pixels*1.4f,f.GetHeight(g)+pixels*.1f);
   foreach(var key in keys){
    string label=style.Caption(key);
    float w=sample+gap+style.Measure(g,label,pixels)+pixels*.1f;
    if(x>pad&&(style.Inside&&style.Vertical||x+w+pad>maxWidth)){x=pad;y+=rowHeight;}
    Entries.Add(new Item{Key=key,Text=label,Rect=new RectangleF(x,y,w,rowHeight)});
    width=Math.Max(width,x+w+pad);
    x+=w+space;
   }
   y=Entries.Count==0?0:y+rowHeight+pad;
  }
  float scale=Math.Min(1,Math.Min(maxWidth/Math.Max(1,width),maxHeight/Math.Max(1,y)));
  Size=new SizeF(width*scale,y*scale);
  Pixels=pixels*scale;Swatch=sample*scale;Gap=gap*scale;
  if(scale<1)foreach(var item in Entries){
   var r=item.Rect;
   item.Rect=new RectangleF(r.X*scale,r.Y*scale,r.Width*scale,r.Height*scale);
  }
 }
}

// Densities are relative to the major ticks. Extra grid lines never add more tick labels.
partial class AxisTicks {
 internal static readonly int[] Densities={0,1,2,5,10};
 internal static readonly string[] DensityNames={"稀疏 · 每两格一条","标准 · 主刻度","较密 · 每格二等分","密集 · 每格五等分","精细 · 每格十等分"};
 internal IEnumerable<double> Grid(double low,double high,int divisions){
  if(divisions==0)return Values.Where((v,i)=>i%2==0);
  if(divisions<=1||!Densities.Contains(divisions)||Step<=0||Values.Count==0)return Values;
  return Subdivide(low,high,divisions);
 }
 IEnumerable<double> Subdivide(double low,double high,int divisions){
  double last=double.NegativeInfinity;
  for(int i=0;i<=Values.Count;i++){
   double start=i==0?Values[0]-Step:Values[i-1];
   double end=i==Values.Count?start+Step:Values[i];
   for(int j=0;j<divisions;j++){
    double point=start+(end-start)*j/divisions;
    if(point<low||point>high||point<=last)continue;
    yield return point;last=point;
   }
  }
 }
}
