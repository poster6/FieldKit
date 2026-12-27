// FieldKit · 第一作者　GPT-6.3 Astra    联合作者　开个玩啸（B 站）
using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using System.IO.Compression;
using System.Threading;
using System.Threading.Tasks;
using System.Text.RegularExpressions;
using System.Security.Cryptography;
namespace FieldKit {
static partial class Net {
 public static async Task Fetch(Entry x,Stream output,CancellationToken ct,Action<long> progress){
   if(!x.CanGet)throw new IOException("附件链接或发布摘要无效。");
   Uri uri=new Uri(x.Url);
   for(int redirect=0;redirect<=4;redirect++){
     using(var res=await Http.GetAsync(uri,HttpCompletionOption.ResponseHeadersRead,ct).ConfigureAwait(false)){
       if((int)res.StatusCode>=300&&(int)res.StatusCode<400&&res.Headers.Location!=null){
          uri=new Uri(uri,res.Headers.Location);
          if(uri.Scheme!="https"||!uri.IsDefaultPort||uri.UserInfo!=""||!new[]{"release-assets.githubusercontent.com","objects.githubusercontent.com","github.com"}.Contains(uri.Host))throw new IOException("未知的重定向地址");
          continue;
       }
       if(res.StatusCode!=HttpStatusCode.OK)throw new IOException("下载失败 HTTP "+(int)res.StatusCode);
       if(res.Content.Headers.ContentLength.HasValue&&res.Content.Headers.ContentLength.Value!=x.Bytes)throw new IOException("附件大小与发布页不符");
       using(var stream=await res.Content.ReadAsStreamAsync().ConfigureAwait(false))
       using(ct.Register(()=>stream.Dispose())){
         byte[] buf=new byte[131072];long total=0;int n;var next=DateTime.MinValue;
         while((n=await stream.ReadAsync(buf,0,buf.Length,ct).ConfigureAwait(false))>0){
          total+=n;if(total>x.Bytes)throw new IOException("文件过大");
          output.Write(buf,0,n);
          if(DateTime.UtcNow>next){progress(total);next=DateTime.UtcNow.AddMilliseconds(180);}
         }
         if(total!=x.Bytes)throw new IOException("下载不完整");
       }
       return;
     }
   }
   throw new IOException("重定向过多");
 }
}
class InstallJob : IDisposable {
 public readonly Store Db;
 public string Folder,NewName="";
 public List<string> Results=new List<string>();
 public List<Mod> Imported=new List<Mod>();
 public List<Mod> Enabled=new List<Mod>();
 public int Failed;
 public InstallJob(Store db){
   Db=db;
   Folder=Path.Combine(db.Game,"MOD","FieldKit下载",DateTime.Now.ToString("yyyy-MM-dd"));
 }
 static void Mark(string path){
   if(new DriveInfo(Path.GetPathRoot(path)).DriveFormat=="NTFS"){
    if(!NativeZone(path))throw new IOException("未能保留 Internet 安全标记，已中止导入。");
   }
 }
 [System.Runtime.InteropServices.DllImport("kernel32.dll",EntryPoint="CreateFileW",CharSet=System.Runtime.InteropServices.CharSet.Unicode,SetLastError=true)]
 static extern Microsoft.Win32.SafeHandles.SafeFileHandle CreateFile(string p,uint a,int sh,IntPtr sec,int create,int attr,IntPtr model);
 static bool NativeZone(string p){
   using(var h=CreateFile(p+":Zone.Identifier",0x40000000,1,IntPtr.Zero,2,128,IntPtr.Zero)){
    if(h.IsInvalid)return false;
    using(var s=new FileStream(h,FileAccess.Write)){
     var bytes=Encoding.ASCII.GetBytes("[ZoneTransfer]\r\nZoneId=3\r\n");s.Write(bytes,0,bytes.Length);
    }
   }
   return true;
 }
 public static void Verify(string path,Entry x){
   if(new FileInfo(path).Length!=x.Bytes||!Store.Same(Store.Sha(path),x.Hash))throw new IOException("大小或 SHA-256 与 GitHub 发布摘要不符。");
   using(var f=File.OpenRead(path)){
    var b=new byte[8];if(f.Read(b,0,8)!=8)throw new IOException("空文件");
    var header=BitConverter.ToString(b);
    if(!(x.Mod?header=="46-52-4F-53-54-59-00-01":x.Zip?header.StartsWith("50-4B-03-04"):
      x.Asset.EndsWith(".7z",StringComparison.OrdinalIgnoreCase)?header.StartsWith("37-7A-BC-AF-27-1C"):header.StartsWith("52-61-72-21-1A-07")))
      throw new IOException("文件类型与扩展名不一致");
   }
 }
 public async Task<string> Download(Entry x,CancellationToken ct,Action<long> progress){
   if(!x.CanGet)throw new IOException("仅提供作者页面");
   if(x.Cached!=""&&File.Exists(x.Cached)){
     Store.Regular(x.Cached);Verify(x.Cached,x);Store.Regular(Folder);Directory.CreateDirectory(Folder);
     return x.Cached;
   }
   string dir=Path.Combine(Folder,x.Hash.Substring(0,14));Store.Regular(dir);Directory.CreateDirectory(dir);
   string path=Path.Combine(dir,x.Asset);Store.Regular(path);
   if(File.Exists(path)){Verify(path,x);return path;}
   if(new DriveInfo(Path.GetPathRoot(path)).AvailableFreeSpace<x.Bytes*2+52428800)throw new IOException("磁盘空间不足");
   string tmp=Path.Combine(dir,Guid.NewGuid().ToString("N")+".part");
   try{
     using(var dst=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
      using(var timeout=CancellationTokenSource.CreateLinkedTokenSource(ct)){
       timeout.CancelAfter(TimeSpan.FromMinutes(20));await Net.Fetch(x,dst,timeout.Token,progress).ConfigureAwait(false);
      }
     }
     Verify(tmp,x);ct.ThrowIfCancellationRequested();Mark(tmp);File.Move(tmp,path);return path;
   }finally{if(File.Exists(tmp))File.Delete(tmp);}
 }
 static string ExtractPure(string p){
   using(var f=File.OpenRead(p))using(var z=new ZipArchive(f,ZipArchiveMode.Read)){
    if(z.Entries.Count>256)return null;
    var parts=z.Entries.Where(x=>x.Name!="").ToList();
    if(parts.Any(b=>!Regex.IsMatch(b.Name,@"(?i)\.(fbmod|txt|md|png|jpg|jpeg|json|pdf)$")))return null;
    var mods=parts.Where(b=>b.Name.EndsWith(".fbmod",StringComparison.OrdinalIgnoreCase)).ToArray();
    if(mods.Length!=1)return null;
    var a=mods[0];
    if(a.Length<32||a.Length>1024L*1024*1024||a.Length>Math.Max(1,a.CompressedLength)*200||!Store.ValidName(Path.GetFileNameWithoutExtension(a.Name))||a.Name.IndexOfAny(Path.GetInvalidFileNameChars())>=0)return null;
    string dest=Path.Combine(Path.GetDirectoryName(p),a.Name);
    Store.Regular(dest);
    string tmp=Path.Combine(Path.GetDirectoryName(p),Guid.NewGuid()+".part");
    try{
     using(var src=a.Open())using(var dst=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write)){
       var buf=new byte[81920];int n;long bytes=0;
       while((n=src.Read(buf,0,buf.Length))>0){bytes+=n;if(bytes>a.Length)throw new IOException("ZIP 解压长度不符");dst.Write(buf,0,n);}
       if(bytes!=a.Length)throw new IOException("ZIP 缺少数据");
     }
     if(File.Exists(dest)){if(Store.Sha(tmp)!=Store.Sha(dest))throw new IOException("解压目标存在不同内容");return dest;}
     Mark(tmp);File.Move(tmp,dest);return dest;
    }finally{if(File.Exists(tmp))File.Delete(tmp);}
   }
 }
 public string Add(Entry e,string path){
   Verify(path,e);
   if(e.Kind=="工具"||e.Kind=="核心"||(!e.Mod&&!e.Zip))return "仅下载 · 不处理程序和工具";
   string mod=e.Zip?ExtractPure(path):path;
   if(mod==null)return "仅下载 · 混合或多选压缩包，请单独核实";
   var parsed=Mod.Read(mod);
   if(parsed.Issue!="")throw new IOException(parsed.File+"\n"+parsed.Issue);
   if(parsed.Assets.Count==0)throw new IOException(parsed.File+" · 模组资源未识别。");
   var same=Db.Mods.FirstOrDefault(x=>Store.Same(x.File,parsed.File));
   if(same!=null){
    if(same.Issue!=""||Entry.Ver(parsed.Version)==null||Entry.Ver(same.Version)==null||Entry.Ver(parsed.Version)<=Entry.Ver(same.Version))
       return "已有同名包 · 原件保留，新包仅下载";
    string unique=Path.Combine(Path.GetDirectoryName(mod),Entry.Series(parsed.File)+"_v"+Entry.Ver(parsed.Version)+".fbmod");
    if(File.Exists(unique)){if(Store.Sha(unique)!=Store.Sha(mod))throw new IOException("同版本内容不同，已保留原件");}
    else File.Copy(mod,unique,false);
    mod=unique;
   }
   if(Db.Mods.Any(x=>Entry.Series(x.File)==Entry.Series(parsed.File)&&Entry.Ver(x.Version)!=null&&Entry.Ver(parsed.Version)!=null&&Entry.Ver(x.Version)>=Entry.Ver(parsed.Version)))return "版本未提高 · 新包仅下载";
   if(batch==null)batch=new Batch(Db);
   Db.Import(mod,batch.Plan);var added=Db.Mods.Last();Imported.Add(added);
   var old=Db.Active.Where(x=>Entry.Series(x.File)==Entry.Series(added.File)).ToList();
   if(old.Count>1||e.Verdict=="疑似冲突"||Db.Active.Any(x=>x.Issue!="")||
     (added.File.Contains("Uma-Soldiers")&&Db.Active.Except(old).Any(m=>m.File.Contains("Uma-Soldiers"))))return "已导入 · 待手动检查";
   foreach(var x in old)x.On=false;
   added.On=true;Db.Compare();
   if(added.Overlaps.Count>0){
     added.On=false;foreach(var x in old)x.On=true;Db.Compare();return "已导入 · 存在资源冲突，未勾选";
   }
   if(old.Count==1){
     int a=Db.Mods.IndexOf(old[0]),b=Db.Mods.IndexOf(added);
     Db.Mods[a]=added;Db.Mods[b]=old[0];
   }
   Enabled.Add(added);return "已导入并纳入新方案";
 }
 Batch batch;
 public void Dispose(){batch?.Dispose();batch=null;}
 public string Rollback(){
   if(batch==null)return "";
   try{return batch.Recover();}finally{Dispose();}
 }
 internal static string FreshName(Store db,string prefix){
   string name=prefix;
   for(int n=2;db.Packs.Keys.Any(k=>Store.Same(k,name));n++)name=prefix+"_"+n;
   return name;
 }
 public void Finish(){
   if(Imported.Count==0)return;
   string name=FreshName(Db,"FK_"+DateTime.Now.ToString("yyyyMMdd_HHmmss_fff"));
   foreach(var m in Imported)m.Listed=true;
   Db.Save(name,true);NewName=name;batch?.Complete();Dispose();
 }
 public string Record(){
   if(!Directory.Exists(Folder))return "";
   string p=Path.Combine(Folder,"下载记录_"+DateTime.Now.ToString("HHmmss")+"_"+Guid.NewGuid().ToString("N").Substring(0,5)+".txt");
   var text="FieldKit "+Release.Name+"  ·  "+DateTime.Now+"\r\n新方案  "+(NewName==""?"未生成":NewName)+"\r\n未执行安装器或生成 ModData。\r\n\r\n"+string.Join("\r\n\r\n",Results);
   using(var f=new FileStream(p,FileMode.CreateNew,FileAccess.Write))using(var w=new StreamWriter(f,Encoding.UTF8))w.Write(text);
   return p;
 }
}
}
