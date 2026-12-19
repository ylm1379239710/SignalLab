using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Security.Cryptography;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

internal sealed class SignalLabUpdate {
 const string Repo="ylm1379239710/SignalLab";
 const string Package="SignalLab-Windows-x64.zip";
 const int MaxBytes=32*1024*1024;
 public const string Releases="https://github.com/"+Repo+"/releases";
 public static readonly Version Current=typeof(SignalLabUpdate).Assembly.GetName().Version;
 public sealed class Asset {
  public string name{get;set;}
  public long size{get;set;}
  public string digest{get;set;}
 }
 public string tag_name{get;set;}
 public bool draft{get;set;}
 public bool prerelease{get;set;}
 public Asset[] assets{get;set;}

 static async Task<byte[]> Get(string address,int limit){
  using(var client=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false})){
   client.DefaultRequestHeaders.UserAgent.ParseAdd("SignalLab/"+Current.ToString(3));
   client.MaxResponseContentBufferSize=limit;
   client.Timeout=TimeSpan.FromSeconds(45);
   using(var response=await client.GetAsync(address).ConfigureAwait(false)){
    if(response.StatusCode==HttpStatusCode.Found){
     var url=response.Headers.Location;
     if(url==null||!url.IsAbsoluteUri||url.Scheme!="https"||!url.IsDefaultPort||
        (url.Host!="release-assets.githubusercontent.com"&&url.Host!="objects.githubusercontent.com"))
      throw new InvalidDataException("更新包下载地址异常。");
     return await client.GetByteArrayAsync(url).ConfigureAwait(false);
    }
    response.EnsureSuccessStatusCode();
    return await response.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
   }
  }
 }
 public static async Task<SignalLabUpdate> Latest(){
  ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
  var json=await Get("https://api.github.com/repos/"+Repo+"/releases/latest",1024*1024).ConfigureAwait(false);
  return new JavaScriptSerializer().Deserialize<SignalLabUpdate>(System.Text.Encoding.UTF8.GetString(json));
 }
 public bool NewerThan(Version installed){
  Version version;
  if(draft||prerelease)return false;
  if(string.IsNullOrEmpty(tag_name)||!Version.TryParse(tag_name.Substring(1),out version)||
     version.Build<0||version.Revision>=0||tag_name!="v"+version)
   throw new InvalidDataException("无法识别发行版本。");
  return version>installed;
 }
 public async Task<byte[]> Download(){
  var asset=(assets??new Asset[0]).SingleOrDefault(a=>a.name==Package);
  if(asset==null||asset.size<=0||asset.size>MaxBytes||string.IsNullOrEmpty(asset.digest))
   throw new InvalidDataException("该版本暂未提供可校验的 Windows x64 便携包。");
  var zip=await Get(Releases+"/download/"+tag_name+"/"+Package,(int)asset.size).ConfigureAwait(false);
  return Extract(zip,asset);
 }
 internal static byte[] Extract(byte[] zip,Asset asset){
  using(var sha=SHA256.Create()){
   var digest="sha256:"+BitConverter.ToString(sha.ComputeHash(zip)).Replace("-","");
   if(zip.Length!=asset.size||!digest.Equals(asset.digest,StringComparison.OrdinalIgnoreCase))
    throw new InvalidDataException("安装包大小或 SHA-256 校验失败。");
  }
  using(var archive=new ZipArchive(new MemoryStream(zip),ZipArchiveMode.Read)){
   var entry=archive.Entries.SingleOrDefault(e=>e.FullName=="SignalLab/SignalLab.exe");
   if(entry==null||entry.Length<=0||entry.Length>MaxBytes)throw new InvalidDataException("安装包中缺少有效的程序。");
   using(var input=entry.Open()){
    var program=new byte[(int)entry.Length];
    WorkspaceStore.ReadExact(input,program,program.Length);
    if(input.ReadByte()!=-1)throw new InvalidDataException("程序大小不匹配。");
    return program;
   }
  }
 }
 internal void Install(byte[] program,string target){
  var temp=target+"."+Guid.NewGuid().ToString("N")+".tmp";
  var backup=target+".bak";
  try{
   using(var file=new FileStream(temp,FileMode.CreateNew,FileAccess.Write))file.Write(program,0,program.Length);
   var info=FileVersionInfo.GetVersionInfo(temp);
   if(info.ProductName!=SignalLabInfo.Name||info.ProductVersion!=tag_name.Substring(1)+".0")
    throw new InvalidDataException("下载的程序与发布版本不符。");
   // Windows can return cached version resources for the running executable after another window updated it.
   if(AssemblyName.GetAssemblyName(target).Version!=Current)
    throw new IOException("当前程序已被替换，请重新启动。");
   if(File.Exists(backup)&&FileVersionInfo.GetVersionInfo(backup).ProductName!=SignalLabInfo.Name)
    throw new IOException("备份文件名已被其他文件占用，请先移走 "+backup);
   File.Replace(temp,target,backup,true);
  }finally{if(File.Exists(temp))File.Delete(temp);}
 }
}
