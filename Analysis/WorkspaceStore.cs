using System;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Linq;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

sealed class WorkspacePacket {
 public string Json;
 public readonly Dictionary<string,double[]> Columns=new Dictionary<string,double[]>();
}

sealed class WorkspaceStore:IDisposable {
 readonly string root,current,backup,paused;
 readonly FileStream lease;
 readonly ConditionalWeakTable<double[],string> ids=new ConditionalWeakTable<double[],string>();
 HashSet<string> committed=new HashSet<string>();
 bool rotate,loaded;
 public bool Enabled{get;private set;}
 public bool UsedBackup{get;private set;}
 public string ColumnId(double[] values){return ids.GetValue(values,_=>Guid.NewGuid().ToString("N"));}
 public WorkspaceStore(string directory){
  root=directory;current=Path.Combine(root,"current.json");backup=Path.Combine(root,"previous.json");
  paused=Path.Combine(root,"paused");
  Directory.CreateDirectory(root);
  lease=new FileStream(Path.Combine(root,"writer.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);
  Enabled=!File.Exists(paused);
  rotate=File.Exists(current);
 }
 public void Dispose(){lease.Dispose();}
 public void Enable(bool on){
  if(on)File.Delete(paused);else File.WriteAllText(paused,"off");
  Enabled=on;
 }
 string ColumnPath(string key){
  Guid id;
  if(!Guid.TryParseExact(key,"N",out id))throw new InvalidDataException("无效的数据列标识。");
  return Path.Combine(root,id.ToString("N")+".column");
 }
 static FileStream Create(string file){
  return new FileStream(file,FileMode.Create,FileAccess.Write,FileShare.None,65536,FileOptions.SequentialScan);
 }
 // Numeric samples are stored losslessly, including NaNs, with a row count and GZip checksum.
 static void WriteColumn(string file,double[] values,byte[] buffer){
  string temp=file+".part";
  try{
   using(var output=Create(temp)){
    using(var zip=new GZipStream(output,CompressionLevel.Fastest,true)){
     WriteValues(zip,values,buffer);
    }
    output.Flush(true);
   }
   File.Move(temp,file);
  }finally{if(File.Exists(temp))File.Delete(temp);}
 }
 internal static void WriteValues(Stream zip,double[] values,byte[] buffer){
  var size=BitConverter.GetBytes(values.Length);zip.Write(size,0,size.Length);
  for(long i=0;i<values.LongLength;){
   int count=(int)Math.Min(buffer.Length/8,values.LongLength-i);
   Buffer.BlockCopy(values,checked((int)(i*8)),buffer,0,count*8);
   zip.Write(buffer,0,count*8);i+=count;
  }
 }
 internal static double[] ReadValues(Stream zip,int rows,byte[] buffer){
  ReadExact(zip,buffer,4);
  if(BitConverter.ToInt32(buffer,0)!=rows||rows>int.MaxValue/8)throw new InvalidDataException("工作区数据行数不匹配。");
  var values=new double[rows];
  for(int offset=0;offset<rows*8;){
   int count=Math.Min(buffer.Length,rows*8-offset);
   ReadExact(zip,buffer,count);
   Buffer.BlockCopy(buffer,0,values,offset,count);offset+=count;
  }
  return values;
 }
 internal static void ReadExact(Stream stream,byte[] buffer,int length){
  for(int i=0;i<length;){
   int n=stream.Read(buffer,i,length-i);
   if(n==0)throw new InvalidDataException("工作区数据被截断。");
   i+=n;
  }
 }
 double[] ReadColumn(string id,int rows,byte[] buffer){
  using(var input=File.OpenRead(ColumnPath(id)))
  using(var zip=new GZipStream(input,CompressionMode.Decompress)){
   var values=ReadValues(zip,rows,buffer);
   if(zip.ReadByte()!=-1)throw new InvalidDataException("工作区列长度错误。");
   ids.Add(values,id);return values;
  }
 }
 static SavedWorkspace ReadManifest(string file){
  if(new FileInfo(file).Length>96*1024*1024)throw new InvalidDataException("工作区配置过大。");
  var s=SavedWorkspace.Serializer().Deserialize<SavedWorkspace>(File.ReadAllText(file,Encoding.UTF8));
  if(s==null)throw new InvalidDataException("工作区配置为空。");
  s.Validate();return s;
 }
 public SavedWorkspace Load(out Data data){
  data=null;
  if(!Enabled)return null;
  loaded=true;
  Exception error=null;
  foreach(string file in new[]{current,backup}){
   if(!File.Exists(file))continue;
   try{
    var s=ReadManifest(file);var buffer=new byte[65536];
    data=s.Rows==0?null:Data.FromWorkspace(s,(id,count)=>ReadColumn(id,count,buffer));
    committed=new HashSet<string>(s.Columns.Select(c=>c.Id));
    UsedBackup=file==backup;rotate=!UsedBackup;
    return s;
   }catch(Exception ex){error=ex;rotate=false;}
  }
  if(error!=null)throw new InvalidDataException("无法恢复上次的工作区。"+error.Message,error);
  return null;
 }
 void ResolvePriorManifest(){
  // An explicit command-line file bypasses startup recovery. Keep only the previous
  // generation's columns when rotating, without loading its numeric arrays.
  if(loaded)return;
  foreach(var file in new[]{current,backup}){
   if(!File.Exists(file))continue;
   try{
    committed=new HashSet<string>(ReadManifest(file).Columns.Select(c=>c.Id));
    rotate=file==current;break;
   }catch(Exception){rotate=false;}
  }
  loaded=true;
 }
 public void Write(WorkspacePacket packet){
  if(!Enabled)throw new InvalidOperationException("自动保存已关闭。");
  ResolvePriorManifest();
  var buffer=new byte[65536];
  foreach(var item in packet.Columns){
   var file=ColumnPath(item.Key);
   if(!File.Exists(file))WriteColumn(file,item.Value,buffer);
  }
  string temp=current+".part";
  var bytes=Encoding.UTF8.GetBytes(packet.Json);
  using(var f=Create(temp)){f.Write(bytes,0,bytes.Length);f.Flush(true);}
  // Validate the replacement before the atomic commit. A failed write cannot displace a good save.
  var checkedState=ReadManifest(temp);
  if(checkedState.Columns.Any(c=>!packet.Columns.ContainsKey(c.Id)))throw new InvalidDataException("工作区列不完整。");
  if(File.Exists(current))File.Replace(temp,current,rotate?backup:null,true);
  else File.Move(temp,current);
  var keep=new HashSet<string>(packet.Columns.Keys);keep.UnionWith(committed);
  bool canClean=committed.Count!=0||!File.Exists(backup);
  committed=new HashSet<string>(packet.Columns.Keys);
  rotate=true;UsedBackup=false;
  // Keep columns referenced by the previous manifest. Ignore unrelated files in the directory.
  if(canClean)try{CleanColumns(keep);}catch(IOException){}catch(UnauthorizedAccessException){}
 }
 void CleanColumns(HashSet<string> keep){
  foreach(string path in Directory.EnumerateFiles(root,"*.column*")){
   string name=Path.GetFileName(path);
   Guid id;
   if(name.Length<=32||!Guid.TryParseExact(name.Substring(0,32),"N",out id))continue;
   string suffix=name.Substring(32);
   if(suffix==".column.part"||suffix==".column"&&!keep.Contains(id.ToString("N")))File.Delete(path);
  }
 }
 public void Clear(){
  Enable(false);
  File.Delete(current);File.Delete(backup);File.Delete(current+".part");
  committed.Clear();rotate=false;loaded=true;CleanColumns(committed);
 }
}