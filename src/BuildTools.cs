// FieldKit · 第一作者 GPT-6.3 Astra  联合作者 开个玩啸（B 站）
using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Reflection;
using System.Diagnostics;
using System.Text;
namespace FieldKit {
static partial class BuildTools {
 internal const string Hash="C7CF94239BCFEB9203330DEBE7C68C8A02C07BB24DF44DDE8D69ACE934C69B19";
 const string Zip="FrostyModManager.zip", Url="https://github.com/CadeEvs/FrostyToolsuite/releases/download/v1.0.6.3/"+Zip;
#if FIELDKIT_TEST
 static string Root=>Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"QA-tools");
#else
 static string Root=>Path.Combine(UserData.Local,"FieldKit","Tools","1063");
#endif
 static string Side=>Path.Combine(AppDomain.CurrentDomain.BaseDirectory,Zip);
 static string Cached=>Path.Combine(Root,"verified-"+Zip);
 static void Verify(Stream f){
   if(f.Length!=ArchiveBytes||Store.Fingerprint(f)!=Hash)throw new IOException("Frosty 1.0.6.3 压缩包校验失败。请保留原文件，另选官方未重压的 ZIP。");
   f.Position=0;
 }
 internal static void Fetch(){
   System.Net.ServicePointManager.SecurityProtocol|=System.Net.SecurityProtocolType.Tls12;
   Store.Regular(Root);Directory.CreateDirectory(Root);
   string tmp=Cached+"."+Guid.NewGuid().ToString("N");
   try{
    using(var client=new HttpClient{Timeout=TimeSpan.FromMinutes(8)}){
     client.DefaultRequestHeaders.UserAgent.ParseAdd(Release.Agent);
     client.MaxResponseContentBufferSize=83316582;
     var bytes=client.GetByteArrayAsync(Url).GetAwaiter().GetResult();
     using(var data=new MemoryStream(bytes))Verify(data);
     using(var output=new FileStream(tmp,FileMode.CreateNew))output.Write(bytes,0,bytes.Length);
    }
    Store.Regular(Cached);
    if(File.Exists(Cached))File.Replace(tmp,Cached,null);else File.Move(tmp,Cached);
   }catch(Exception e){throw new IOException("无法获取官方组件。可把 1.0.6.3 原版 "+Zip+" 放到 FieldKit.exe 旁再试。\n"+Url+"\n"+e.Message,e);}
   finally{if(File.Exists(tmp))File.Delete(tmp);}
 }
 internal static void Unpack(string folder,string path,bool localization=false){
   LibraryHub.LocalOnly(path);
   if(Directory.Exists(path))VerifyFolder(path,folder,localization);
   else using(var f=File.OpenRead(path)){
    Verify(f);
    using(var zip=new ZipArchive(f,ZipArchiveMode.Read)){
      foreach(var pin in Components(localization)){
       string file=pin.Key;
       string key="FrostyModManager/"+file;
       var item=zip.Entries.Single(e=>Store.Same(e.FullName.Replace('\\','/'),key));
       var target=Path.Combine(folder,file);
       Directory.CreateDirectory(Path.GetDirectoryName(target));
       using(var input=item.Open())using(var output=new FileStream(target,FileMode.CreateNew))input.CopyTo(output);
       if(Store.Sha(target)!=pin.Value)throw new IOException("寒霜组件校验失败  "+file);
      }
    }
   }
   File.Copy(Path.Combine(folder,@"ThirdParty\Newtonsoft.Json.dll"),Path.Combine(folder,"Newtonsoft.Json.dll"));
   using(var input=Assembly.GetExecutingAssembly().GetManifestResourceStream("FieldKit.Build.exe"))
   using(var output=new FileStream(Path.Combine(folder,"FieldKit.Build.exe"),FileMode.CreateNew))input.CopyTo(output);
 }
 public static void Run(string[] request,Action<string> status,bool localization=false,string[] digests=null){
   Store.Regular(Root);Directory.CreateDirectory(Root);
   status("正在查找原包和已安装的 Frosty 组件…");
   var source=FindFrosty(request[0],request[1],localization);
#if FIELDKIT_TEST
   if(source.Path==null)throw new IOException("离线测试只使用本机校验过的 Frosty 原包。缺失时不联网。");
#endif
   if(source.Path==null){status("正在从 GitHub 获取 Frosty 1.0.6.3，约 80 MB…");Fetch();}
   status("正在核对 SHA-256 和准备 BF1 组件…");
   string folder=Path.Combine(Root,Guid.NewGuid().ToString("N"));Directory.CreateDirectory(folder);
   try{
    if(localization)status("正在核验寒霜本地化插件 FsLocalizationPlugin…");
    Unpack(folder,source.Path??Cached,localization);
    var cacheDir=Path.Combine(folder,"Caches");
    var index=Path.Combine(cacheDir,"bf1.cache");
    var cache=Path.Combine(Root,"bf1-"+Store.Sha(Path.Combine(request[0],@"Patch\layout.toc")).Substring(0,16)+"-"+Store.Sha(Path.Combine(request[0],@"Data\layout.toc")).Substring(0,16)+".cache");
    Store.Regular(cache);Store.Regular(cache+".sha256");
    Directory.CreateDirectory(cacheDir);
    bool warm=File.Exists(cache)&&File.Exists(cache+".sha256")&&new FileInfo(cache+".sha256").Length<128&&Store.Sha(cache)==File.ReadAllText(cache+".sha256");
    if(warm)File.Copy(cache,index);
    File.WriteAllLines(Path.Combine(folder,"request.txt"),request,new UTF8Encoding(false));
    var psi=new ProcessStartInfo(Path.Combine(folder,"FieldKit.Build.exe")){
      CreateNoWindow=true,UseShellExecute=false,WorkingDirectory=folder,RedirectStandardOutput=true,RedirectStandardError=true,
      StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8};
    status("正在读取游戏资源，首次索引可能需要几分钟…");
    BuildFailure Attempt(bool retry){
      using(var proc=Process.Start(psi)){
        var err=proc.StandardError.ReadToEndAsync();
        string line;
        while((line=proc.StandardOutput.ReadLine())!=null){
          if(line.StartsWith("Creating ModData"))status("正在生成方案资源…");
          if(line.StartsWith("Writing to cache (Super"))status("正在整理资源索引…");
        }
        proc.WaitForExit();
        string msg=err.GetAwaiter().GetResult();
        return proc.ExitCode==0?null:new BuildFailure(msg,request,retry,digests);
      }
    }
    var failure=Attempt(false);
    // A cache copied from a different language installation may pass the layout hashes.
    // Rebuild once in this private workspace, before any deployment files have been created.
    if(localization&&warm&&failure?.IndexMiss==true&&!Directory.Exists(request[2])&&!File.Exists(request[2])){
      status("旧索引中缺少语言资源，正在重新索引并重试一次…");
      Store.Regular(cacheDir);Store.Regular(index);
      File.Delete(index);
      warm=false;
      failure=Attempt(true);
    }
    if(failure!=null)throw failure;
    if(!warm&&File.Exists(index))try{
     if(File.Exists(cache))File.Delete(cache);
     if(File.Exists(cache+".sha256"))File.Delete(cache+".sha256");
     File.Move(index,cache);
     using(var writer=new StreamWriter(new FileStream(cache+".sha256",FileMode.CreateNew)))writer.Write(Store.Sha(cache));
    }catch(IOException){}
   }finally{try{DeployPack.Clean(folder);}catch{}}
 }
}
}
