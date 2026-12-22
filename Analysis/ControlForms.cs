using System;
using System.Linq;
using System.Windows.Forms;

partial class Processing {
 static void RegisterControls(Action<string,string,string> Register){
  const string error="跟踪与性能",filter="滤波与微积分",limit="信号调理";
  Register(error,"跟踪误差","目标值减去反馈值。可从两列信号计算，也可以使用固定目标值。");
  Register(error,"阶跃响应","先在主图框选一次完整阶跃，再指定阶跃前值和目标值。结果仅针对当前时间范围，可直接导出。");
  Register(error,"PID 离线输出","以目标减反馈为误差，计算并联式 PID 的离线输出。微分作用于误差，不模拟执行器饱和。");
  Register(error,"绝对误差","计算目标和反馈之差的绝对值。");
  Register(error,"相对误差","输出百分比，按目标减反馈再除以目标绝对值。目标为零时留空。");
  Register(error,"累计 RMSE","从首个有效样本到当前点的均方根误差。各有效采样点权重相同。");
  Register(error,"累计 MAE","从首个有效样本到当前点的平均绝对误差。各有效采样点权重相同。");
  Register(error,"IAE","绝对误差积分。按采样时间进行梯形积分，末点为全程累计值。");
  Register(error,"ISE","平方误差积分。大误差的权重更高。");
  Register(error,"ITAE","时间加权绝对误差积分。权重从全程起点开始计时。");
  Register(error,"ITSE","时间加权平方误差积分。权重从全程起点开始计时。");
  Register(filter,"移动平均","取当前点和前面的样本求均值，忽略缺失值。");
  Register(filter,"移动中值","滑动窗口中位数，抑制孤立尖峰。忽略缺失值，最大窗口为 1001 点。");
  Register(filter,"滑动 RMS","计算窗口内有效样本的均方根，适合观察振动幅值。");
  Register(filter,"低通滤波","一阶指数低通，按实际时间差计算，用于平滑高频波动。");
  Register(filter,"高通滤波","输入减去一阶低通结果，用于去除直流分量和缓慢漂移。");
  Register(filter,"带通滤波","依次执行一阶高通和低通，保留两截止频率之间的成分。");
  Register(filter,"求导","相邻有效点的后向差分除以时间差。起始点和中断后首点留空。");
  Register(filter,"积分","按时间进行梯形积分，初值为零，不跨越缺失区间。");
  Register(limit,"限幅","将数值限制在上下限之间，超出部分截断到相应边界。");
  Register(limit,"死区","零点附近输出零。超出死区的部分保留符号并扣除半宽。");
  Register(limit,"迟滞开关","达到上限时输出 1，达到下限时输出 0。中间区域保持前值，初始默认 0。");
  Register(limit,"变化率限制","分别限制每个时间单位内允许的最大上升量和下降量。初值跟随输入。");
  Register(limit,"角度展开","校正跨周期跳变。相邻真实变化应小于半个周期。可用于航向角、编码器计数等。");
  Register(limit,"时间平移","正值延后，负值提前。使用线性插值，超出原时间范围的部分留空。");
  Register(limit,"增益与偏置","输入乘以增益，再加上偏置。可用于标定或单位换算。");
  Register("数学运算","四则运算","选择两列信号或信号与常数进行加减乘除。除数为零时结果留空。");
 }
 void SetupControl(string id){
  if(id=="阶跃响应"){
   var measured=SourceField("响应信号",Array.IndexOf(signals,"阶跃反馈"));
   var before=Numeric("阶跃前值",source.Get(measured.Text)[range.Start]);
   var after=Numeric("目标值",source.Get(measured.Text)[range.End]);
   measured.SelectedIndexChanged+=(o,e)=>{
    before.Text=Data.Num(source.Get(measured.Text)[range.Start]);after.Text=Data.Num(source.Get(measured.Text)[range.End]);
   };
   var tolerance=Numeric("误差带",2,"% 阶跃幅度");
   Note("默认前值和目标取自区间两端，请按真实指令修正。");
   Note("调节时间以最后一次越界后首个带内样本为准。");
   report=()=>ControlOps.Step(source.T,source.Get(measured.Text),range,ReadNumber(before.Text),ReadNumber(after.Text),ReadNumber(tolerance.Text),unit,source.Breaks);
   return;
  }
  if(current.Group=="跟踪与性能"){
   int actualIndex=0;
   int referenceIndex=Array.FindIndex(signals,s=>s.Contains("目标")||s.Contains("给定")||s.Contains("期望")||s.ToLowerInvariant().Contains("setpoint"));
   if(referenceIndex<0)referenceIndex=1;
   if(referenceIndex==0)actualIndex=1;
   var actual=SourceField("反馈信号",actualIndex);
   var desired=Operand("目标值",1,referenceIndex);
   Func<string> difference=()=>"("+desired()+"-"+Ref(actual.Text)+")";
   if(id=="PID 离线输出"){
    var kp=Numeric("比例 Kp",1);var ki=Numeric("积分 Ki",0);var kd=Numeric("微分 Kd",0);
    var tau=Numeric("微分滤波 τ",0,unit+"，0 为关闭");
    build=()=>new Recipe{Kind=id,Expr=difference(),Parameters=new[]{kp,ki,kd,tau}.Select(c=>ReadNumber(c.Text)).ToArray()};
   }else build=()=>{
    string err=difference();
    if(id=="绝对误差")return FormulaStep("ABS("+err+")");
    if(id=="相对误差")return FormulaStep(err+"*100/ABS("+desired()+")");
    if(id=="跟踪误差")return FormulaStep(err);
    return new Recipe{Kind=id,Expr=err};
   };
   Note("目标值可选信号列或固定值，列右侧的 × 1 表示原值。");
   return;
  }
  var input=SourceField("输入信号");
  Func<string> x=()=>Ref(input.Text);
  if(id=="四则运算"){
   var op=Options(new[]{"加上","减去","乘以","除以"},0,162);Row("运算",op);
   var other=Operand("第二项",1,1);
   build=()=>FormulaStep(x()+new[]{"+","-","*","/"}[op.SelectedIndex]+other());return;
  }
  if(id=="增益与偏置"){
   var gain=Numeric("增益",1);var offset=Numeric("偏置",0);
   build=()=>FormulaStep(x()+"*"+Data.Num(ReadNumber(gain.Text))+"+"+Data.Num(ReadNumber(offset.Text)));compare.Checked=true;return;
  }
  var p=new System.Collections.Generic.List<TextBox>();
  int points=Math.Min(source.T.Length,5);
  string hz=unit=="秒"?"Hz":"周期 / 点";
  double nominal=source.SamplePeriod>0?1/source.SamplePeriod:source.T.Length>1?(source.T.Length-1)/(source.T.Last()-source.T[0]):1;
  double cutoff=unit=="秒"?Math.Min(1,nominal/10):.1;
  switch(id){
   case "移动平均":case "移动中值":case "滑动 RMS":p.Add(Numeric("窗口点数",points,"点"));break;
   case "高通滤波":case "低通滤波":p.Add(Numeric("截止频率",cutoff,hz));break;
   case "带通滤波":p.Add(Numeric("下截止频率",cutoff/5,hz));p.Add(Numeric("上截止频率",cutoff,hz));break;
   case "限幅":case "迟滞开关":p.Add(Numeric("下限",id=="限幅"?-1:0));p.Add(Numeric("上限",1));break;
   case "死区":p.Add(Numeric("死区半宽",.1));break;
   case "变化率限制":p.Add(Numeric("上升速率",1,"单位 / "+unit));p.Add(Numeric("下降速率",1,"单位 / "+unit));break;
   case "时间平移":p.Add(Numeric("平移量",0,unit));break;
   case "角度展开":{
    var period=Numeric("周期",360);p.Add(period);
    var select=Options(new[]{"角度 360°","弧度 2π","自定义"},0,150);Row("单位",select);
    select.SelectedIndexChanged+=(o,e)=>{if(select.SelectedIndex<2)period.Text=select.SelectedIndex==0?"360":Data.Num(Math.PI*2);};break;
   }
  }
  if(id.EndsWith("滤波"))Note((source.SamplePeriod>0?"识别采样频率约 ":"平均采样频率 ")+nominal.ToString("G5")+" "+hz+"。建议截止频率低于其一半。");
  compare.Checked=id!="求导"&&id!="积分";
  build=()=>{
   double[] values=p.Select(c=>ReadNumber(c.Text)).ToArray();
   return new Recipe{Kind=id,Expr=x(),Arg=values.FirstOrDefault(),Parameters=values};
  };
 }
}

