using System;
using System.IO;
using System.Collections.Generic;
using System.Text;
using System.Linq;
using System.IO.Compression;
using System.Security.Cryptography;

// A link is kept only in local recovery. The document never chooses where a save will go.
sealed class ProjectLink {
 public string File,Checksum,Revision;
}

static class ProjectFile {
 public const string Extension=".csvproj";
 const int MaxManifest=96*1024*1024;
 static readonly byte[] Magic=Encoding.ASCII.GetBytes(SignalLabInfo.Name+".Project/1\r\n");
 static readonly byte[] PreviousMagic=Encoding.ASCII.GetBytes(SignalLabInfo.LegacyId+".Project/1\r\n");
 static readonly UTF8Encoding Utf8=new UTF8Encoding(false,true);
 public static bool Matches(string path){
  return string.Equals(Path.GetExtension(path),Extension,StringComparison.OrdinalIgnoreCase);
 }
 // Reflection can enumerate the same public fields in a different order after deserialization
 // or garbage collection. Compare by field name, preserving order only for arrays.
 static object InOrder(object value){
  var fields=value as IDictionary<string,object>;
  if(fields!=null){
   var result=new SortedDictionary<string,object>(StringComparer.Ordinal);
   foreach(var item in fields)result.Add(item.Key,InOrder(item.Value));
   if(fields.ContainsKey("Family")&&fields.ContainsKey("ChineseFamily")&&fields["ChineseFamily"]==null)
    result.Remove("ChineseFamily");
   return result;
  }
  var array=value as object[];
  return array==null?value:array.Select(InOrder).ToArray();
 }
 internal static bool SameManifest(string a,string b){
  if(a==b)return true;
  if(a==null||b==null||a.Length!=b.Length)return false;
  var json=SavedWorkspace.Serializer();
  return json.Serialize(InOrder(json.DeserializeObject(a)))==json.Serialize(InOrder(json.DeserializeObject(b)));
 }
 // Ignore playback, filtering and window navigation when deciding whether to prompt on exit.
 // Columns are immutable. Their local identities also detect recomputation under the same name.
 public static string Revision(SavedWorkspace s){
  var p=s.Plan;
  var state=new{p.Calendar,p.Output,p.Shared,p.DeletedSignals,p.Cursors,p.Steps,p.Charts,p.Arrangement,p.Grid,p.Panels,
   s.Columns,s.Phases,s.Removed,s.Positions,s.Deleted,s.Undo,s.Redo,s.OtherRules,s.Limits};
  var json=SavedWorkspace.Serializer();
  var fields=(IDictionary<string,object>)json.DeserializeObject(json.Serialize(state));
  if(p.Shared==null)fields.Remove("Shared");
  foreach(IDictionary<string,object> chart in (object[])fields["Charts"]){
   var legend=chart["Legend"] as IDictionary<string,object>;
   if(legend!=null&&object.Equals(legend["ForceOutside"],false))legend.Remove("ForceOutside");
   var notes=chart["Notes"] as object[];
   if(notes!=null)foreach(IDictionary<string,object> note in notes)if(note["Mark"]==null)note.Remove("Mark");
  }
  if(p.Output!=null){
   var output=(IDictionary<string,object>)fields["Output"];
   if(p.Output.Theme==0)output.Remove("Theme");
   if(!p.Output.WithPng)output.Remove("WithPng");
  }
  if(p.Grid==null)fields.Remove("Grid"); // Keep the saved revision of older projects.
  var ordered=InOrder(fields);
  using(var hash=SHA256.Create())
   return Convert.ToBase64String(hash.ComputeHash(Utf8.GetBytes(json.Serialize(ordered))));
 }
 static string Verify(FileStream file){
  byte[] header=new byte[Magic.Length],stored=new byte[32];
  WorkspaceStore.ReadExact(file,header,header.Length);
  if(!header.SequenceEqual(Magic)&&!header.SequenceEqual(PreviousMagic))throw new InvalidDataException("无法识别该工程或工程版本较新。");
  WorkspaceStore.ReadExact(file,stored,stored.Length);
  using(var sha=SHA256.Create())
   if(!sha.ComputeHash(file).SequenceEqual(stored))throw new InvalidDataException("工程校验失败，文件已损坏或复制不完整。");
  file.Position=Magic.Length+stored.Length;
  return Convert.ToBase64String(stored);
 }
 static void Check(SavedWorkspace s){
  if(s==null||s.Project!=null||s.Rows<1||s.Rows>int.MaxValue/8||string.IsNullOrWhiteSpace(s.File)||
    s.File!=Path.GetFileName(s.File)||s.File.IndexOfAny(Path.GetInvalidFileNameChars())>=0)
   throw new InvalidDataException("工程信息无效。");
  s.Validate();
  if(s.Order==null||s.Columns.Any(c=>string.IsNullOrWhiteSpace(c.Name)||string.IsNullOrEmpty(c.Id))||
    s.Columns.Any(c=>c.Name==s.Time&&c.Removed)||s.Index<0||s.Index>=s.Rows||
    s.Phases.Any(p=>p.Name==null)||s.Plan.Cursors.Any(p=>p==null)||
    s.Plan.Steps.Any(r=>r.Name==null||r.Kind==null||r.Expr==null)||
    s.Plan.Charts.Any(c=>c==null)||s.Removed.Any(c=>c==null)||s.Positions.Any(i=>i<0))
   throw new InvalidDataException("工程缺少必要的分析信息。");
 }
 // Header and SHA-256 of the compressed payload, then a length-prefixed UTF-8 manifest
 // and one length-prefixed binary64 stream per column, in manifest order.
 public static ProjectLink Save(string target,SavedWorkspace state,WorkspacePacket packet,string expected){
  if(!Matches(target))throw new IOException("请选择扩展名为 .csvproj 的工程文件。");
  Check(state);
  var manifest=Utf8.GetBytes(SavedWorkspace.Serializer().Serialize(state));
  if(manifest.Length>MaxManifest)throw new InvalidDataException("工程配置信息过大。");
  var result=new ProjectLink{File=Path.GetFullPath(target),Revision=Revision(state)};
  string temp=Path.Combine(Path.GetDirectoryName(result.File),Guid.NewGuid().ToString("N")+".part");
  bool created=false;
  try{
   using(var file=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None,65536)){
    created=true;
    file.Write(Magic,0,Magic.Length);file.Write(new byte[32],0,32);
    using(var sha=SHA256.Create())
    using(var output=new CryptoStream(file,sha,CryptoStreamMode.Write)){
     using(var zip=new GZipStream(output,CompressionLevel.Fastest,true)){
      var buffer=new byte[65536];
      zip.Write(BitConverter.GetBytes(manifest.Length),0,4);zip.Write(manifest,0,manifest.Length);
      foreach(var c in state.Columns){
       var values=packet.Columns[c.Id];
       if(values.Length!=state.Rows)throw new InvalidDataException("信号行数不一致。");
       WorkspaceStore.WriteValues(zip,values,buffer);
      }
     }
     output.FlushFinalBlock();
     result.Checksum=Convert.ToBase64String(sha.Hash);
     file.Position=Magic.Length;file.Write(sha.Hash,0,sha.Hash.Length);file.Flush(true);
    }
   }
   // The replacement is fully flushed before touching the original. A stale editor must save a copy.
   if(expected!=null){
    if(!File.Exists(result.File))throw new IOException("原工程已被移动。请用“工程另存为”保留当前分析。");
    using(var original=File.OpenRead(result.File))
     if(Verify(original)!=expected)throw new IOException("工程已被其他窗口修改。请用“工程另存为”保存副本。");
    File.Replace(temp,result.File,null,true);
   }else if(File.Exists(result.File))File.Replace(temp,result.File,null,true);
   else File.Move(temp,result.File);
   return result;
  }finally{if(created&&File.Exists(temp))File.Delete(temp);}
 }
 public static SavedWorkspace Read(string path,out Data data){
  using(var file=File.OpenRead(path)){
   string checksum=Verify(file);
   using(var zip=new GZipStream(file,CompressionMode.Decompress)){
    var buffer=new byte[65536];
    WorkspaceStore.ReadExact(zip,buffer,4);
    int len=BitConverter.ToInt32(buffer,0);
    if(len<=0||len>MaxManifest)throw new InvalidDataException("工程配置长度无效。");
    byte[] bytes=new byte[len];WorkspaceStore.ReadExact(zip,bytes,len);
    var state=SavedWorkspace.Serializer().Deserialize<SavedWorkspace>(Utf8.GetString(bytes));
    Check(state);
    // No CSV lookup, formula evaluation, extraction or re-use of foreign cache identifiers.
    data=Data.FromWorkspace(state,(id,rows)=>WorkspaceStore.ReadValues(zip,rows,buffer));
    if(zip.ReadByte()!=-1)throw new InvalidDataException("工程数据长度异常。");
    state.Project=new ProjectLink{File=Path.GetFullPath(path),Checksum=checksum};
    return state;
   }
  }
 }
}
