using System;
using System.IO;
using System.Reflection;

[assembly: AssemblyTitle(SignalLabInfo.Name)]
[assembly: AssemblyProduct(SignalLabInfo.Name)]
[assembly: AssemblyDescription("时序数据分析、控制信号处理与科学绘图")]
[assembly: AssemblyVersion("1.1.0.0")]

internal static class SignalLabInfo {
 public const string Name="SignalLab";
 public const string SignalFormat=Name+".Signal";
 // Stable identifier for reading earlier projects, workspaces and Windows associations only.
 internal const string LegacyId="CSVStudio";

 public static string Workspace(string local){return Path.Combine(local,Name,"Workspace");}
 public static string LegacyWorkspace(string local){return Path.Combine(local,LegacyId,"Workspace");}

 static bool IsWorkspaceFile(string name){
  if(name=="current.json"||name=="previous.json"||name=="paused"||name=="recent-projects.txt")return true;
  Guid id;
  return Path.GetExtension(name)==".column"&&Guid.TryParseExact(Path.GetFileNameWithoutExtension(name),"N",out id);
 }
 // Publish only a complete snapshot. Never overwrite a new session or delete an old one.
 public static void ImportWorkspace(string previous,string target){
  if(Directory.Exists(target)||!Directory.Exists(previous))return;
  var lease=Path.Combine(previous,"writer.lock");
  using(var guard=File.Exists(lease)?File.Open(lease,FileMode.Open,FileAccess.Read,FileShare.None):null){
   if(Directory.Exists(target))return;
   var stage=target+".import-"+Guid.NewGuid().ToString("N");
   Directory.CreateDirectory(stage);
   try{
    foreach(var file in new DirectoryInfo(previous).EnumerateFiles()){
     if(!IsWorkspaceFile(file.Name)||(file.Attributes&FileAttributes.ReparsePoint)!=0)continue;
     File.Copy(file.FullName,Path.Combine(stage,file.Name));
    }
    Directory.Move(stage,target);
   }finally{
    if(Directory.Exists(stage)){
     foreach(var f in Directory.EnumerateFiles(stage))File.Delete(f);
     Directory.Delete(stage);
    }
   }
  }
 }
}
