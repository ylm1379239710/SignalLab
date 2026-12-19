using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;

partial class MainForm {
 internal static void UpdateTests(string dir){
  Action<bool,string> check=(ok,label)=>{if(!ok)throw new Exception("更新 "+label);};
  Action<Action> reject=action=>{
   try{action();}catch(InvalidDataException){return;}
   throw new Exception("未拒绝异常更新");
  };
  var root=Directory.CreateDirectory(Path.Combine(dir,"updates")).FullName;
  string flag=Path.Combine(root,"updates.off");
  SetUpdateChecks(flag,false);check(File.Exists(flag),"关闭启动检查");
  SetUpdateChecks(flag,true);check(!File.Exists(flag),"重新开启");
  var update=new SignalLabUpdate{tag_name="v1.10.0"};
  check(update.NewerThan(new Version(1,9,0,0))&&!update.NewerThan(new Version(1,10,0,0))&&
   !update.NewerThan(new Version(2,0,0,0)),"版本号比较");
  update.prerelease=true;check(!update.NewerThan(new Version(1,1)),"忽略预发布");update.prerelease=false;
  update.tag_name="v1.10.0/..";reject(()=>update.NewerThan(new Version(1,1)));
  var app=File.ReadAllBytes(typeof(MainForm).Assembly.Location);
  byte[] zip;
  using(var buffer=new MemoryStream()){
   using(var archive=new ZipArchive(buffer,ZipArchiveMode.Create,true)){
    using(var entry=archive.CreateEntry("SignalLab/SignalLab.exe").Open())entry.Write(app,0,app.Length);
    archive.CreateEntry("../outside.txt");
   }
   zip=buffer.ToArray();
  }
  var asset=new SignalLabUpdate.Asset{size=zip.Length};
  using(var hash=SHA256.Create())asset.digest="sha256:"+BitConverter.ToString(hash.ComputeHash(zip)).Replace("-","").ToLowerInvariant();
  var bytes=SignalLabUpdate.Extract(zip,asset);
  check(bytes.SequenceEqual(app),"解包");
  asset.size++;reject(()=>SignalLabUpdate.Extract(zip,asset));asset.size--;
  zip[5]^=1;reject(()=>SignalLabUpdate.Extract(zip,asset));
  var target=Path.Combine(root,"SignalLab.exe");
  File.WriteAllBytes(target,app);
  update.tag_name="v0.0.0";
  reject(()=>update.Install(bytes,target));
  check(File.ReadAllBytes(target).SequenceEqual(app)&&Directory.GetFiles(root,"*.tmp").Length==0,"校验失败保留原程序");
  update.tag_name="v"+SignalLabUpdate.Current.ToString(3);
  File.WriteAllText(target+".bak","another file");
  try{update.Install(bytes,target);throw new Exception("覆盖了其他备份文件");}catch(IOException){}
  check(File.ReadAllText(target+".bak")=="another file","保留已有文件");
  File.Delete(target+".bak");
  File.AppendAllText(target,"previous");
  var before=File.ReadAllBytes(target);
  update.Install(bytes,target);
  check(File.ReadAllBytes(target).SequenceEqual(app)&&File.ReadAllBytes(target+".bak").SequenceEqual(before),"更新及备份");
  File.Replace(target+".bak",target,null,true);
  check(File.ReadAllBytes(target).SequenceEqual(before),"恢复旧版");
  File.WriteAllText(Path.Combine(dir,"update-pass.txt"),"PASS");
 }
}
