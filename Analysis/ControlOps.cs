using System;
using System.Collections.Generic;
using System.Linq;

static class ControlOps {
 static void Require(bool ok,string message){if(!ok)throw new ArgumentException(message);}
 static int Window(double value,int max){
  Require(value>=1&&value<=max&&value==Math.Truncate(value),"窗口点数应为 1 到 "+max+" 的整数。");
  return (int)value;
 }
 static double[] Rolling(double[] x,double size,bool median,bool[] breaks){
  int w=Window(size,median?Math.Min(1001,x.Length):x.Length);
  var result=new double[x.Length];
  var sorted=new List<double>();
  int count=0,start=0;double sum=0;
  for(int i=0;i<x.Length;i++){
   if(breaks!=null&&breaks[i]){sorted.Clear();count=0;sum=0;start=i;}
   if(i-start>=w&&Data.Ok(x[i-w])){
    double old=x[i-w];count--;
    if(median)sorted.RemoveAt(sorted.BinarySearch(old));
    else sum=count==0?0:sum-old*old;
   }
   if(Data.Ok(x[i])){
    double v=x[i];count++;
    if(median){int at=sorted.BinarySearch(v);sorted.Insert(at<0?~at:at,v);}
    else sum+=v*v;
   }
   result[i]=count==0?double.NaN:median?(sorted[(count-1)/2]+sorted[count/2])/2:Math.Sqrt(Math.Max(0,sum)/count);
  }
  return result;
 }
 // Positive offsets delay the signal. Interpolate only inside adjacent valid samples.
 static double[] Delay(double[] x,double[] t,double offset,bool[] breaks,bool independent){
  var result=new double[x.Length];int j=0,start=0,end=0;
  for(int i=0;i<x.Length;i++){
   double at=t[i]-offset;
   if(independent){
    if(i==end){
     start=i;end=i+1;while(end<t.Length&&!breaks[end])end++;
    }
    if(at<t[start]||at>t[end-1]){result[i]=double.NaN;continue;}
   }
   while(j<t.Length&&t[j]<at)j++;
   if(j<t.Length&&t[j]==at)result[i]=x[j];
   else if(j==0||j==t.Length||breaks!=null&&breaks[j])result[i]=double.NaN;
   else result[i]=x[j-1]+(x[j]-x[j-1])*((at-t[j-1])/(t[j]-t[j-1]));
  }
  return result;
 }
 static double Penalty(string op,double error,double elapsed){
  double cost=op=="ISE"||op=="ITSE"?error*error:Math.Abs(error);
  return op=="ITAE"||op=="ITSE"?elapsed*cost:cost;
 }
 public static double[] Calculate(Recipe recipe,double[] x,double[] t,bool[] breaks=null,bool independent=false){
  var p=recipe.Parameters??new double[0];
  string op=recipe.Kind;
  Require(p.All(Data.Ok),"参数必须是有限数字。");
  switch(op){
   case "移动中值":case "滑动 RMS":
    Require(p.Length==1,"请指定窗口点数。");return Rolling(x,p[0],op=="移动中值",breaks);
   case "时间平移":
    Require(p.Length==1,"请指定平移量。");return Delay(x,t,p[0],breaks,independent);
   case "高通滤波":Require(p.Length==1&&p[0]>0,"截止频率必须大于零。");break;
   case "带通滤波":Require(p.Length==2&&p[0]>0&&p[1]>p[0],"上截止频率必须大于下截止频率，且两者必须为正。");break;
   case "限幅":case "迟滞开关":Require(p.Length==2&&p[0]<p[1],"下限必须小于上限。");break;
   case "变化率限制":Require(p.Length==2&&p[0]>0&&p[1]>0,"上升和下降速率都应为正数。");break;
   case "死区":Require(p.Length==1&&p[0]>=0,"死区半宽不能为负。");break;
   case "角度展开":Require(p.Length==1&&p[0]>0,"周期必须为正数。");break;
   case "PID 离线输出":Require(p.Length==4&&p[3]>=0,"请填写三个增益和非负的微分滤波时间常数。");break;
   case "IAE":case "ISE":case "ITAE":case "ITSE":case "累计 RMSE":case "累计 MAE":break;
   default:throw new ArgumentException("未知操作 "+op);
  }
  double[] y=new double[x.Length];
  double integral=0,previousHigh=0,derivative=0,mean=0;
  int count=0,start=0;
  for(int i=0;i<x.Length;i++){
   if(independent&&breaks[i]){integral=mean=0;count=0;start=i;}
   double v=x[i];
   if(!Data.Ok(v)){y[i]=double.NaN;continue;}
   bool first=i==0||!Data.Ok(x[i-1])||breaks!=null&&breaks[i];
   double dt=first?0:t[i]-t[i-1],prev=first?v:x[i-1];
   switch(op){
    case "限幅":y[i]=Math.Max(p[0],Math.Min(p[1],v));break;
    case "死区":y[i]=Math.Sign(v)*Math.Max(0,Math.Abs(v)-p[0]);break;
    case "迟滞开关":y[i]=v>=p[1]?1:v<=p[0]||first?0:y[i-1];break;
    case "变化率限制":
     y[i]=first?v:Math.Min(y[i-1]+p[0]*dt,Math.Max(y[i-1]-p[1]*dt,v));break;
    case "角度展开":{
     double delta=(v-prev)%p[0];
     if(delta>p[0]/2)delta-=p[0];else if(delta< -p[0]/2)delta+=p[0];
     y[i]=first?v:y[i-1]+delta;break;
    }
    case "高通滤波":case "带通滤波":{
     // Complement of the existing exponential low-pass, then optionally smooth.
     double hp=first?0:Math.Exp(-2*Math.PI*p[0]*dt)*(previousHigh+v-prev);
     previousHigh=hp;
     y[i]=op=="高通滤波"||first?hp:hp+(y[i-1]-hp)*Math.Exp(-2*Math.PI*p[1]*dt);break;
    }
    case "PID 离线输出":
     if(!first)integral+=.5*(v+prev)*dt;
     derivative=first?0:((v-prev)+p[3]*derivative)/(p[3]+dt);
     y[i]=p[0]*v+p[1]*integral+p[2]*derivative;break;
    case "累计 RMSE":case "累计 MAE":
     mean+=((op=="累计 MAE"?Math.Abs(v):v*v)-mean)/++count;
     y[i]=op=="累计 RMSE"?Math.Sqrt(mean):mean;break;
    default:
     if(!first)integral+=dt*.5*(Penalty(op,v,t[i]-t[start])+Penalty(op,prev,t[i-1]-t[start]));
     y[i]=integral;break;
   }
  }
  return y;
 }

 // Inspect one already isolated step. Do not infer steady state from the final value.
 public static Dictionary<string,double> Step(double[] t,double[] y,Span s,double initial,double target,double tolerance,string unit,bool[] breaks=null){
  double delta=target-initial;
  Require(Data.Ok(delta)&&delta!=0,"阶跃前值和目标值必须不同。");
  Require(tolerance>0&&tolerance<100,"误差带请输入大于 0、小于 100 的百分数。");
  Require(s.End>s.Start,"请至少选择两个采样点。");
  double low=double.NaN,high=double.NaN,peak=double.NegativeInfinity,previous=0;
  int peakAt=s.Start,outside=s.Start-1;
  for(int i=s.Start;i<=s.End;i++){
   Require(i==s.Start||breaks==null||!breaks[i],"阶跃区间跨越时间缺口，请选择一段连续的有效数据。");
   Require(Data.Ok(y[i]),"阶跃区间存在缺失值，请选择一段连续的有效数据。");
   double z=(y[i]-initial)/delta;
   if(z>peak){peak=z;peakAt=i;}
   if(Math.Abs(z-1)>tolerance/100+1e-12)outside=i;
   if(double.IsNaN(low)&&z>=.1)low=Cross(t,i,s.Start,previous,z,.1);
   if(double.IsNaN(high)&&z>=.9)high=Cross(t,i,s.Start,previous,z,.9);
   previous=z;
  }
  return new Dictionary<string,double>{
   {"上升时间 10%–90% ("+unit+")",high-low},
   {"超调量 (%)",Math.Max(0,(peak-1)*100)},
   {"方向峰值",y[peakAt]},
   {"峰值时间 ("+unit+")",t[peakAt]-t[s.Start]},
   {"调节时间 ("+unit+")",outside==s.End?double.NaN:t[outside+1]-t[s.Start]},
   {"末点误差",target-y[s.End]}
  };
 }
 static double Cross(double[] t,int i,int start,double prev,double value,double threshold){
  if(i==start)return 0;
  return (t[i-1]-t[start])+(t[i]-t[i-1])*(threshold-prev)/(value-prev);
 }
}
