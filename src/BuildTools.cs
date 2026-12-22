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
static class BuildTools {
 internal const string Hash="C7CF94239BCFEB9203330DEBE7C68C8A02C07BB24DF44DDE8D69ACE934C69B19";
 const string Zip="FrostyModManager.zip", Url="https://github.com/CadeEvs/FrostyToolsuite/releases/download/v1.0.6.3/"+Zip;
#if FIELDKIT_TEST
 static string Root=>Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"QA-tools");
#else
 static string Root=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"FieldKit","Tools","1063");
#endif
 static string Side=>Path.Combine(AppDomain.CurrentDomain.BaseDirectory,Zip);
 static string Cached=>Path.Combine(Root,Zip);
 internal static bool NeedDownload=>!File.Exists(Side)&&!File.Exists(Cached);
 static void Verify(Stream f){
   if(f.Length!=83316582||Store.Fingerprint(f)!=Hash)throw new IOException("Frosty 1.0.6.3 压缩包校验失败。请移走错误文件后重试，或放入官方原包。");
   f.Position=0;
 }
 internal static void Fetch(){
   System.Net.ServicePointManager.SecurityProtocol|=System.Net.SecurityProtocolType.Tls12;
   Store.Regular(Root);Directory.CreateDirectory(Root);
   string tmp=Cached+"."+Guid.NewGuid().ToString("N");
   try{
    using(var client=new HttpClient{Timeout=TimeSpan.FromMinutes(8)}){
     client.DefaultRequestHeaders.UserAgent.ParseAdd("FieldKit-BF1/0.6.2");
     client.MaxResponseContentBufferSize=83316582;
     var bytes=client.GetByteArrayAsync(Url).GetAwaiter().GetResult();
     using(var data=new MemoryStream(bytes))Verify(data);
     using(var output=new FileStream(tmp,FileMode.CreateNew))output.Write(bytes,0,bytes.Length);
    }
    File.Move(tmp,Cached);
   }catch(Exception e){throw new IOException("无法获取官方组件。可把 1.0.6.3 原版 "+Zip+" 放到 FieldKit.exe 旁再试。\n"+Url+"\n"+e.Message);}
   finally{if(File.Exists(tmp))File.Delete(tmp);}
 }
 static void Unpack(string folder){
   var path=File.Exists(Side)?Side:Cached;Store.Regular(path);
   using(var f=File.OpenRead(path)){
    Verify(f);
    using(var zip=new ZipArchive(f,ZipArchiveMode.Read)){
      foreach(string file in new[]{"FrostyCore","FrostySdk","FrostyControls","FrostyHash","Profiles/BF1SDK","ThirdParty/liblz4.so.1.8.0","ThirdParty/libzstd.0.0.6","ThirdParty/libzstd.1.1.5","ThirdParty/libzstd.1.2.0","ThirdParty/libzstd.1.3.4","ThirdParty/LZMA","ThirdParty/zlibwapi","ThirdParty/Newtonsoft.Json"}){
       string key="FrostyModManager/"+file+".dll";
       var item=zip.Entries.Single(e=>Store.Same(e.FullName.Replace('\\','/'),key));
       var target=Path.Combine(folder,file+".dll");
       Directory.CreateDirectory(Path.GetDirectoryName(target));
       using(var input=item.Open())using(var output=new FileStream(target,FileMode.CreateNew))input.CopyTo(output);
      }
    }
   }
   File.Copy(Path.Combine(folder,@"ThirdParty\Newtonsoft.Json.dll"),Path.Combine(folder,"Newtonsoft.Json.dll"));
   using(var input=Assembly.GetExecutingAssembly().GetManifestResourceStream("FieldKit.Build.exe"))
   using(var output=new FileStream(Path.Combine(folder,"FieldKit.Build.exe"),FileMode.CreateNew))input.CopyTo(output);
 }
 public static void Run(string[] request,Action<string> status){
   Store.Regular(Root);Directory.CreateDirectory(Root);
   if(NeedDownload){status("正在从 GitHub 获取 Frosty 1.0.6.3，约 80 MB…");Fetch();}
   status("正在核对 SHA-256 和准备 BF1 组件…");
   string folder=Path.Combine(Root,Guid.NewGuid().ToString("N"));Directory.CreateDirectory(folder);
   try{
    Unpack(folder);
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
    using(var proc=Process.Start(psi)){
      var err=proc.StandardError.ReadToEndAsync();
      string line;
      while((line=proc.StandardOutput.ReadLine())!=null){
        if(line.StartsWith("Creating ModData"))status("正在生成方案资源…");
        if(line.StartsWith("Writing to cache (Super"))status("正在整理资源索引…");
      }
      proc.WaitForExit();
      string msg=err.GetAwaiter().GetResult();
      if(proc.ExitCode!=0)throw new IOException("构建器未完成。请核对游戏文件、可用空间和模组适配版本。\n"+msg.Substring(0,Math.Min(msg.Length,650)));
    }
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
