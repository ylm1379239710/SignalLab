using System;
using System.Collections.Generic;
using System.Linq;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Text;
using System.Xml;

// All image formats share the same physical layout, text positions and sample paths.
partial class Plot {
 public static Bitmap Render(Data data,PanelSpec spec,Span span,IEnumerable<CursorStamp> stamps=null){
  return new PaperChart(data,spec,span,stamps).Png();
 }
 public static void SaveSvg(string path,Data data,PanelSpec spec,Span span,IEnumerable<CursorStamp> stamps=null){
  new PaperChart(data,spec,span,stamps).Svg(path);
 }
 internal static Bitmap PreviewImage(Data data,PanelSpec chart,Span span,IEnumerable<CursorStamp> pins,
  out RectangleF plot,out RectangleF legend){
  var paper=new PaperChart(data,chart,span,pins);
  plot=paper.PlotArea;legend=paper.LegendBox;
  return paper.Png();
 }
 sealed partial class PaperChart {
  readonly int W,PlotHeight;
  const string ns="http://www.w3.org/2000/svg";
  readonly PanelSpec chart;
  readonly Data data;
  readonly Span range;
  readonly string[] keys;
  readonly double[] axis;
  readonly double x0,x1,y0,y1,factor,offset;
  readonly AxisTicks xt,yt;
  readonly bool valid;
  readonly LegendLayout legend;
  internal readonly RectangleF PlotArea,LegendBox;
  readonly int left,right,top,bottom,height,titleHeight;
  readonly float tickY,axisX,axisY;
  Graphics g;
  XmlWriter xml;
  static string Num(double n){return n.ToString("0.###",CultureInfo.InvariantCulture);}
  static string ColorHex(Color c){return "#"+c.R.ToString("X2")+c.G.ToString("X2")+c.B.ToString("X2");}
  static Font Face(string text,float size,bool bold=false){
   return new Font(text.Any(c=>c>0x2fff)?"Microsoft YaHei UI":"Arial",size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel);
  }
  static float Measure(Graphics gr,string text,float size){
   using(var f=Face(text,size))return gr.MeasureString(text,f).Width;
  }
  public PaperChart(Data d,PanelSpec panel,Span s,IEnumerable<CursorStamp> stamps,ImageSettings output=null){
   settings=output??new ImageSettings();settings.Validate();
   // Compose in physical 300-unit/inch coordinates, then draw directly into the requested pixel canvas.
   double width=settings.Mm(settings.Width)*300/25.4,requested=settings.Mm(settings.Height)*300/25.4;
   double layoutScale=settings.ScaleWithWidth?1800/width:Math.Max(1,Math.Max(720/width,requested>0?520/requested:1));
   if(width*layoutScale>200000||requested*layoutScale>200000)throw new Exception("图片长宽比过大，请调整尺寸。");
   W=(int)Math.Round(width*layoutScale);
   int fixedHeight=requested>0?Math.Max(1,(int)Math.Round(requested*layoutScale)):0;
   Output.Reduced=!settings.ScaleWithWidth&&layoutScale>1.00001;
   PlotHeight=(int)Math.Round(W*780/1800.0);
   chart=panel;data=d;range=s;
   keys=chart.Columns.Where(k=>!chart.Hidden.Contains(k)).ToArray();
   bool xy=!string.IsNullOrEmpty(chart.X);
   axis=xy?d.Get(chart.X):d.T;factor=panel.YFactor;
   double xmin=double.PositiveInfinity,xmax=double.NegativeInfinity,ymin=double.PositiveInfinity,ymax=double.NegativeInfinity;
   for(int i=s.Start;i<=s.End;i++)if(Data.Ok(axis[i])){
    xmin=Math.Min(xmin,axis[i]);xmax=Math.Max(xmax,axis[i]);
   }
   foreach(string key in keys){
    var a=d.Get(key);
    for(int i=s.Start;i<=s.End;i++)if(Data.Ok(a[i])&&Data.Ok(axis[i])){
     double v=a[i]*factor;
     if(!Data.Ok(v))throw new Exception("单位换算结果超出显示范围。");
     ymin=Math.Min(ymin,v);ymax=Math.Max(ymax,v);
    }
   }
   valid=Data.Ok(ymin);
   if(!valid){ymin=-1;ymax=1;}
   if(!Data.Ok(xmin)){xmin=0;xmax=1;}
   offset=!xy&&d.Mapping==null&&!d.ByRow&&Math.Abs(xmin)>1e6?xmin:0;
   double xp=xmin==xmax?(xy?Math.Max(.5,Math.Abs(xmin)*.04):.5):xy?(xmax-xmin)*.07:0;
   double yp=ymin==ymax?Math.Max(.5,Math.Abs(ymin)*.04):(ymax-ymin)*.07;
   x0=xmin-xp;x1=xmax+xp;y0=ymin-yp;y1=ymax+yp;
   if(!Data.Ok(x1-x0)||!Data.Ok(y1-y0)||x1<=x0||y1<=y0)throw new Exception("数值范围过大，请先调整数据量级。");
   var fonts=chart.Fonts;
   float xtSize=fonts.XTicks.Pixels(300),ytSize=fonts.YTicks.Pixels(300);
   float below=56+xtSize*1.46f+fonts.XTitle.Pixels(300)*1.46f;
   int margin=(int)Math.Ceiling(below);
   int estimate=fixedHeight>0?Math.Max(90,fixedHeight-margin-135):PlotHeight;
   yt=new AxisTicks(y0,y1,Math.Max(2,Math.Min(7,(int)(estimate/(1.8f*ytSize)))));
   titleHeight=chart.ExportTitle?(int)Math.Ceiling(fonts.Title.Pixels(300)*1.55+7):0;
   int labelHeight;
   using(var dot=new Bitmap(1,1))
   using(var m=Graphics.FromImage(dot)){
    axisX=15+fonts.YTitle.Pixels(300)*.72f;
    left=Math.Max(150,(int)Math.Ceiling(axisX*2+32+yt.Labels.Max(v=>fonts.YTicks.Measure(m,v,ytSize))));
    for(int n=8;n>=1;n--){
     xt=new AxisTicks(x0,x1,n,offset,xy?null:d);
     float labelWidth=xt.Labels.Max(v=>fonts.XTicks.Measure(m,v,xtSize));
     right=W-Math.Max(62,22+(int)Math.Ceiling(labelWidth/2));
     if(xt.Values.Count<2||xt.Step/(x1-x0)*(right-left)>labelWidth+30)break;
    }
    if(right-left<120)throw new Exception("绘图区太窄，请增大宽度或缩小刻度字号。");
    var style=chart.Legend;
    bool showLegend=keys.Length>1||keys.Length==1&&(style.ShowSingle||style.Inside||style.Names.ContainsKey(keys[0])||chart.AxisName!=keys[0]);
    if(showLegend&&!style.Inside)
     legend=new LegendLayout(m,style,keys,300,W-140,fixedHeight>0?fixedHeight*.3f:float.MaxValue);
    labelHeight=LayoutPins(m,stamps);
    top=Math.Max(52,(int)Math.Ceiling(ytSize*.74))+titleHeight+labelHeight+(legend==null?0:(int)Math.Ceiling(legend.Size.Height));
    if(fixedHeight>0)PlotHeight=fixedHeight-top-margin;
    if(PlotHeight<90)throw new Exception("高度不足以容纳坐标轴和标注，请增大高度或选择自动高度。");
    if(showLegend&&style.Inside)legend=new LegendLayout(m,style,keys,300,right-left-12,PlotHeight-12);
   }
   bottom=top+PlotHeight;
   tickY=bottom+22+xtSize*.72f;
   axisY=tickY+xtSize*.74f+14+fonts.XTitle.Pixels(300)*.71f;
   height=bottom+margin;
   Output.WidthMm=settings.Mm(settings.Width);
   Output.HeightMm=fixedHeight>0?settings.Mm(settings.Height):Output.WidthMm*height/W;
   Output.WidthPx=settings.Px(settings.Width);
   Output.HeightPx=fixedHeight>0?settings.Px(settings.Height):Math.Max(1,(int)Math.Round(Output.HeightMm*settings.Dpi/25.4));
   if(!settings.Vector)ImageSettings.CheckPixels(Output.WidthPx,Output.HeightPx);
   PlotArea=RectangleF.FromLTRB(left+6,top+6,right-6,bottom-6);
   if(legend!=null)LegendBox=chart.Legend.Inside?chart.Legend.Place(PlotArea,legend.Size):
    new RectangleF((W-legend.Size.Width)/2,20+titleHeight,legend.Size.Width,legend.Size.Height);
  }
  Bitmap Raster(int widthPx,int heightPx,int dpi){
   var image=new Bitmap(widthPx,heightPx,PixelFormat.Format24bppRgb);
   try{
    using(g=Graphics.FromImage(image)){
     g.Clear(Color.White);g.SmoothingMode=SmoothingMode.AntiAlias;
     g.ScaleTransform((float)widthPx/W,(float)heightPx/height);
     g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
     Paint();
    }
    image.SetResolution(dpi,dpi);
    return image;
   }catch{image.Dispose();throw;}
  }
  public void Svg(string path){
   using(var b=new Bitmap(1,1))
   using(g=Graphics.FromImage(b))
   using(xml=XmlWriter.Create(path,new XmlWriterSettings{Encoding=new UTF8Encoding(false),Indent=true})){
    xml.WriteStartElement("svg",ns);
    Attr("viewBox","0 0 "+W+" "+height);Attr("width",Num(Output.WidthMm)+"mm");Attr("height",Num(Output.HeightMm)+"mm");
    xml.WriteElementString("title",ns,chart.Title);
    xml.WriteElementString("desc",ns,range.Name+" · "+Data.Num(data.T[range.Start])+" – "+Data.Num(data.T[range.End]));
    xml.WriteStartElement("rect",ns);Attr("width","100%");Attr("height","100%");Attr("fill","white");xml.WriteEndElement();
    Paint();xml.WriteEndElement();
   }
  }
  void Attr(string name,string value){xml.WriteAttributeString(name,value);}
  void Text(string value,float x,float y,float size,float maxWidth,int align=0,bool vertical=false,bool bold=false,Color? tint=null,ChartFont lettering=null){
   if(string.IsNullOrEmpty(value))return;
   float width=lettering==null?Measure(g,value,size):lettering.Measure(g,value,size);
   if(width>maxWidth)size*=maxWidth/width;
   if(xml!=null){
    xml.WriteStartElement("text",ns);Attr("transform","translate("+Num(x)+" "+Num(y)+")"+(vertical?" rotate(-90)":""));
    Attr("text-anchor",align==0?"middle":align<0?"start":"end");
    Attr("y",Num(size*.34));Attr("font-family",lettering==null?"Arial, Microsoft YaHei, sans-serif":lettering.Family+", Microsoft YaHei, sans-serif");
    Attr("font-size",Num(size));Attr("fill",ColorHex(tint??AxisInk));if(bold)Attr("font-weight","bold");
    if(lettering!=null&&lettering.Italic)Attr("font-style","italic");
    if(value.Contains("  "))xml.WriteAttributeString("xml","space",null,"preserve");
    xml.WriteString(value);xml.WriteEndElement();return;
   }
   var state=g.Save();g.TranslateTransform(x,y);if(vertical)g.RotateTransform(-90);
   using(var f=lettering==null?Face(value,size,bold):lettering.Face(size))
   using(var brush=new SolidBrush(tint??AxisInk))
   using(var fmt=new StringFormat(StringFormat.GenericTypographic){Alignment=align==0?StringAlignment.Center:align<0?StringAlignment.Near:StringAlignment.Far,LineAlignment=StringAlignment.Center,FormatFlags=StringFormatFlags.NoWrap})
    g.DrawString(value,f,brush,PointF.Empty,fmt);
   g.Restore(state);
  }
  void Line(float a,float b,float c,float d,Color color,float weight,int pattern=0){
   Path(new[]{new PointF(a,b),new PointF(c,d)},color,weight,pattern);
  }
  void Path(PointF[] points,Color color,float weight,int pattern){
   if(points.Length==0)return;
   if(points.Length==1){Dot(points[0],color,weight);return;}
   if(xml==null){
    using(var p=SeriesPen(color,weight,pattern)){
     // GDI+ rounds thin EMF dashes up to a screen pixel. Widen in layout units
     // first to preserve the selected grid and cursor weights in vector viewers.
     if(settings.Format=="emf"&&pattern!=0&&points.Length==2&&points[0]!=points[1]){
      using(var stroke=new GraphicsPath())
      using(var brush=new SolidBrush(color)){
       stroke.AddLines(points);stroke.Widen(p);g.FillPath(brush,stroke);
      }
     }else g.DrawLines(p,points);
    }
    return;
   }
   var text=new StringBuilder();
   foreach(var point in points)text.Append(Num(point.X)).Append(',').Append(Num(point.Y)).Append(' ');
   xml.WriteStartElement("polyline",ns);Attr("points",text.ToString());Attr("fill","none");
   Attr("stroke",ColorHex(color));Attr("stroke-width",Num(weight));Attr("stroke-linejoin","round");
   if(pattern!=0)Attr("stroke-dasharray",string.Join(" ",Dashes[pattern].Select(t=>Num(t*weight))));
   xml.WriteEndElement();
  }
  void Dot(PointF pt,Color color,float r){
   if(xml==null){
    using(var b=new SolidBrush(color))g.FillEllipse(b,pt.X-r,pt.Y-r,2*r,2*r);
   }else{
    xml.WriteStartElement("circle",ns);Attr("cx",Num(pt.X));Attr("cy",Num(pt.Y));Attr("r",Num(r));
    Attr("fill",ColorHex(color));xml.WriteEndElement();
   }
  }
  float PX(double x){return left+(float)((x-x0)/(x1-x0)*(right-left));}
  float PY(double y){return bottom-(float)((y-y0)/(y1-y0)*PlotHeight);}
  void Paint(){
   int mid=(left+right)/2;
   var fonts=chart.Fonts;
   if(chart.ExportTitle)Text(chart.Title+(range.Name=="全程"?"":"   ·   "+range.Name),W/2,16+titleHeight/2,fonts.Title.Pixels(300),W-140,0,false,fonts.Title.Bold,null,fonts.Title);
   if(!chart.Legend.Inside)PaintLegend();
   if(chart.ShowGrid){
    if(xml!=null){xml.WriteStartElement("g",ns);Attr("id","grid");}
    var grid=chart.GridStroke;
    foreach(double v in xt.Grid(x0,x1,chart.GridDivisions))Line(PX(v),top,PX(v),bottom,grid.Color,grid.Pixels(300),grid.Pattern);
    foreach(double v in yt.Grid(y0,y1,chart.GridDivisions))Line(left,PY(v),right,PY(v),grid.Color,grid.Pixels(300),grid.Pattern);
    if(xml!=null)xml.WriteEndElement();
   }
   else if(y0<0&&y1>0&&Math.Min(y1,-y0)>.12*(y1-y0))Line(left,PY(0),right,PY(0),Guide,2);
   Line(left,top,left,bottom+1.25f,AxisInk,2.5f);
   Line(left,bottom,right,bottom,AxisInk,2.5f);
   for(int i=0;i<xt.Values.Count;i++){
    float x=PX(xt.Values[i]);
    Line(x,bottom,x,bottom+14,AxisInk,2.5f);
    Text(xt.Labels[i],x,tickY,fonts.XTicks.Pixels(300),(float)(right-left)/Math.Max(1,xt.Labels.Count),0,false,fonts.XTicks.Bold,null,fonts.XTicks);
   }
   for(int i=0;i<yt.Values.Count;i++){
    float y=PY(yt.Values[i]);
    Line(left-14,y,left,y,AxisInk,2.5f);
    Text(yt.Labels[i],left-26,y,fonts.YTicks.Pixels(300),left-axisX*2-28,1,false,fonts.YTicks.Bold,null,fonts.YTicks);
   }
   Text(chart.YCaption+yt.Suffix,axisX,(top+bottom)/2,fonts.YTitle.Pixels(300),PlotHeight,0,true,fonts.YTitle.Bold,null,fonts.YTitle);
   string time=chart.XCaption(data,offset!=0)+xt.Suffix;
   if(offset!=0)time+="    [t₀ = "+Data.Num(offset)+" s]";
   Text(time,mid,axisY,fonts.XTitle.Pixels(300),right-left,0,false,fonts.XTitle.Bold,null,fonts.XTitle);
   DrawPinLines();
   if(!valid){Text(keys.Length==0?"没有可见曲线":"此区间没有有效数据",mid,(top+bottom)/2,34,right-left);return;}
   foreach(string key in keys){
    var style=chart.Curve(key);
    Color color=style.Color;
    int pattern=style.Pattern;
    float weight=style.Pixels(300);
    var y=data.Get(key);
    var path=new List<PointF>();
    for(int i=range.Start;i<=range.End;i++){
     bool invalid=!Data.Ok(y[i])||!Data.Ok(axis[i]);
     if(invalid||data.DrawBreak(i)){
      if(path.Count>0){Path(path.ToArray(),color,weight,pattern);path.Clear();}
      if(invalid)continue;
     }
     var pt=new PointF(PX(axis[i]),PY(y[i]*factor));
     if(chart.Dots){Dot(pt,color,weight*1.1f);continue;}
     path.Add(pt);
     if(path.Count==8192&&i<range.End&&!data.DrawBreak(i+1)&&Data.Ok(y[i+1])&&Data.Ok(axis[i+1])){
      Path(path.ToArray(),color,weight,pattern);path.Clear();path.Add(pt);
     }
    }
    if(path.Count>0)Path(path.ToArray(),color,weight,pattern);
   }
   DrawAnnotations();
   if(chart.Legend.Inside)PaintLegend();
  }
  void PaintLegend(){
   if(legend==null)return;
   var style=chart.Legend;
   if(xml!=null){xml.WriteStartElement("g",ns);Attr("id","legend");}
   if(style.Inside&&style.White)WhiteBox(LegendBox);
   foreach(var entry in legend.Entries){
    var stroke=chart.Curve(entry.Key);
    float x=LegendBox.Left+entry.Rect.Left,y=LegendBox.Top+entry.Rect.Top+entry.Rect.Height/2;
    if(chart.Dots)Dot(new PointF(x+legend.Swatch/2,y),stroke.Color,stroke.Pixels(300)*1.1f);
    else Line(x,y,x+legend.Swatch,y,stroke.Color,stroke.Pixels(300),stroke.Pattern);
    Text(entry.Text,x+legend.Swatch+legend.Gap,y,legend.Pixels,entry.Rect.Width,-1,false,style.Bold,null,style);
   }
   if(xml!=null)xml.WriteEndElement();
  }
 }
}
