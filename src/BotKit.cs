// FieldKit · 第一作者 GPT-6.3 Astra  联合作者 开个玩啸（B 站）
using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Net.Http;
using System.IO.Compression;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
namespace FieldKit {
// Exact reference archives, not a list of automatically trusted release names.
sealed class BotKit {
 public static readonly BotKit Alpha51=new BotKit{
   Msk="0.5.1", Version="0.8.1", Folder="BF1BOT-AI-Patch-v0.8.1-win-x64-development",
   Bot="BD896005008DDB8208EBB9294497E5DA8B7EDDE101DE45E9AA87D03D54635FA5",
   Ai="790DF3A10DA4394043B0B6E9A0E934F4FE238DE3CC6EEF7D097E65B240975367",
   Tree="7550B8513E8DF2086847B7D6A7ECA3450F91EA30AEA96345ADE20D2655574902",
   Zip="A52B17F584E38057E54BFD2014DEAE9E998D670E069860036942581D6A6C046D",Bytes=12798933};
 public static readonly BotKit Dev82=new BotKit{
   Msk=Alpha51.Msk,Version="0.8.2",Folder="BF1BOT-AI-Patch-v0.8.2-win-x64-development",
   Bot=Alpha51.Bot,
   Ai="B092B88F00D644CB561AA3FE9214DACC59B49A6B360D556BB2259EC5BEE932EB",
   Tree="BADBC9DA53F5130F53C56A4D7D9CDC35C3A6D80602AD895EBFBAB760D911F1AA",
   Zip="47A766DDE97EE903E0AE6319CA6E4D4F51FA716D0E33021182038BA98ADAFFF9",Bytes=12802441};
 public static readonly BotKit Alpha4=new BotKit{
   Msk="0.4", Version="0.7.9", Folder="BF1BOT-AI-Patch-v0.7.9-win-x64",
   Bot="B5D2334E66AA25A8F854F5CFA7F7D63EA49AA100FC20216C0E8E22DF6A035583",
   Ai="C018F42A87F775EC5260C9646A4DB898ABF565298812CE6585EE4E75A44A297A",
   Tree="0370283D8AFA6C431D20685A8A7AED7349BEC9D68F741B3623A7617D5450E19A",
   Zip="FF10CEC8AB0E423DF3506A74EDE0AE7562BDD3EDCC523A65FFCF8C8D969DE366",Bytes=12848920,
   Url="https://github.com/moom1zzziii-glitch/bf1_bot-Optimize/releases/download/v0.7.9/BF1BOT-AI-Patch-v0.7.9-win-x64.zip"};
 internal static readonly BotKit[] All={Alpha51,Dev82,Alpha4};
 public string Msk,Version,Folder,Bot,Ai,Tree,Zip,Url;
 public int Bytes;
 internal const string Combinations="MSK 0.5.1 配 AI Patch 0.8.1 开发版或指定的 0.8.2 开发版（临时兼容），MSK 0.4 配 0.7.9 公开版。";
 internal const string DevNotice="0.8.2 仅临时兼容这份开发包，不提供下载。请先确认来源可信。";
 internal const string MskNotice="维护测试中，第三方 MSK 0.5.1 组件副本被 Windows 隔离，尚未确认是否误报。请先暂停运行并向来源方核实，不要关闭防护或放行告警文件。";
 public string Display=>"AI Patch "+Version+(this==Dev82?" 开发版（临时兼容）":this==Alpha51?" 开发版":" 公开版");
 internal bool SameBase(BotKit other)=>other!=null&&Bot==other.Bot;
 internal static BotKit ByAI(string digest)=>All.FirstOrDefault(k=>k.Ai==digest);
 // One MSK can have more than one supported controller. This resolves only the base.
 internal static BotKit Base(string digest)=>All.FirstOrDefault(k=>k.Bot==digest);
 internal string SourceHelp=>this==Dev82?"请选与单人环境一致的 0.8.2 开发版原始 ZIP 或解压目录。":
   this==Alpha4?"请选择 0.7.9 公开版原始 ZIP 或解压目录。":"请选择 0.8.1 开发版原始 ZIP 或解压目录。";
 public static string Home=>Path.Combine(UserData.Local,"FieldKit","Offline");
 static void ListFiles(string root,string dir,List<string> files){
   if(dir.Length-root.Length>160)throw new IOException("控制台路径过深。");
   foreach(string name in Directory.EnumerateFileSystemEntries(dir)){
     if(files.Count>=150||(File.GetAttributes(name)&FileAttributes.ReparsePoint)!=0)throw new IOException("控制台目录有额外文件或链接。");
     if(Directory.Exists(name))ListFiles(root,name,files);
     else files.Add(name.Substring(root.Length+1).Replace('\\','/'));
   }
 }
 internal Dictionary<string,string> Pins=>this==Dev82?ControllerPins.Dev82:this==Alpha51?ControllerPins.Alpha51:
   this==Alpha4?ControllerPins.Alpha4:throw new IOException("未知控制台版本。");
 // Hint for picking a whitelist only. InspectFolder and Verify remain mandatory.
 internal static BotKit FolderHint(string root){
   var path=Path.Combine(root,"VERSION");
   Store.Regular(path);
   if(!File.Exists(path)||new FileInfo(path).Length>128)return null;
   var version=Probe.Read(path,digest:true);
   Probe.CheckPause(version.Code);
   return All.FirstOrDefault(k=>k.Pins["VERSION"]==version.Hash);
 }
 static bool SideFile(string rel){
   var leaf=Path.GetFileName(rel);
   return Store.Same(leaf,"desktop.ini")||Store.Same(leaf,"Thumbs.db")||
     rel.EndsWith(".log",StringComparison.OrdinalIgnoreCase)||
     (rel.Contains("/__pycache__/")&&rel.EndsWith(".pyc",StringComparison.OrdinalIgnoreCase));
 }
 // Side files are never passed to a running controller. A clean copy must pass the original full-tree check.
 internal bool InspectFolder(string root){
   Store.Regular(root);
   try{Verify(root);return false;}
   catch(IOException e)when(!Probe.Pause(Probe.ErrorCode(e))){
     var names=new List<string>();ListFiles(root,root,names);
     foreach(var item in Pins){
       string file=Path.Combine(root,item.Key);
       var result=Probe.Read(file,item.Value);
       Probe.CheckPause(result.Code);
       if(!result.Good)throw new IOException("控制台 "+item.Key+" "+result.Detail+"。请核实来源，另选原始 ZIP。");
     }
     var extra=names.Where(x=>!Pins.ContainsKey(x)).ToList();
     if(extra.Count==0||extra.Any(x=>!SideFile(x)))throw new IOException("控制台目录含未核验的额外文件。请保留原目录，另选原始 ZIP。");
     return true;
   }
 }
 string CleanController(string root,string home,CancellationToken token){
   Store.Regular(home);Directory.CreateDirectory(home);
   string target=Path.Combine(home,Folder+"-clean-"+Zip.Substring(0,10));
   Store.Regular(target);
   if(Directory.Exists(target)){Verify(target);return target;}
   string temp=Path.Combine(home,".clean-"+Guid.NewGuid().ToString("N"));
   try{
     foreach(var pair in Pins){
       token.ThrowIfCancellationRequested();
       var input=Path.Combine(root,pair.Key);var output=Path.Combine(temp,pair.Key);
       Store.Regular(input);Directory.CreateDirectory(Path.GetDirectoryName(output));
       using(var f=File.OpenRead(input)){
         if(f.Length>128*1024*1024||Store.Fingerprint(f)!=pair.Value)throw new IOException("控制台内容发生变化，已停止。");
         f.Position=0;
         using(var dst=new FileStream(output,FileMode.CreateNew))f.CopyTo(dst);
       }
     }
     Verify(temp);token.ThrowIfCancellationRequested();
     Directory.Move(temp,target);return target;
   }finally{if(Directory.Exists(temp))DeployPack.Clean(temp);}
 }
 public void Verify(string root){
   Store.Regular(root);var entries=new List<string>();ListFiles(root,root,entries);
   long size=0;var lines=new StringBuilder();
   foreach(var name in entries.OrderBy(n=>n,StringComparer.Ordinal)){
     string path=Path.Combine(root,name);
     if((size+=new FileInfo(path).Length)>128*1024*1024)throw new IOException("控制台目录超出已知版本的大小。");
     lines.Append(name).Append('|').Append(Store.Sha(path)).Append('\n');
   }
   using(var data=new MemoryStream(Encoding.UTF8.GetBytes(lines.ToString())))
    if(Store.Fingerprint(data)!=Tree)throw new IOException("控制台内容与已知版本不同。请保留原文件，另选原始 ZIP。");
 }
 internal static BotKit Identify(string path){
   Store.Regular(path);
   var f=new FileInfo(path);
   if(Store.Same(f.Extension,".zip")&&f.Exists){
     if(All.Any(x=>x.Bytes==f.Length)){
       var sha=Store.Sha(path);var kit=All.FirstOrDefault(x=>x.Bytes==f.Length&&x.Zip==sha);
       if(kit!=null)return kit;
     }
   }
   throw new IOException(VersionWatch.Unverified(path));
 }
 public async Task<string> Prepare(string src,string home,CancellationToken token){
   token.ThrowIfCancellationRequested();
   if(src!=null&&Directory.Exists(src))return InspectFolder(src)?CleanController(src,home,token):src;
   // Even a verified cache cannot stand in for a missing or changed explicit source.
   if(src!=null&&Identify(src)!=this)throw new IOException("所选原包和确认的 AI Patch 版本不一致。请重新检测。");
   if(src==null&&Url==null)throw new IOException(SourceHelp);
   Store.Regular(home);Directory.CreateDirectory(home);
   var target=Path.Combine(home,Folder);
   if(Directory.Exists(target)){
     try{Verify(target);return target;}
     catch(Exception e)when(Locations.CanSkipCandidate(e)){
       target=Path.Combine(home,Folder+"-verified-"+Zip.Substring(0,10));
       if(Directory.Exists(target)){Verify(target);return target;}
     }
   }
   byte[] bytes;
   if(src==null){
     System.Net.ServicePointManager.SecurityProtocol|=System.Net.SecurityProtocolType.Tls12;
     using(var http=new HttpClient{Timeout=TimeSpan.FromMinutes(4),MaxResponseContentBufferSize=Bytes}){
      http.DefaultRequestHeaders.UserAgent.ParseAdd(Release.Agent);
      using(var response=await http.GetAsync(Url,token).ConfigureAwait(false)){
       response.EnsureSuccessStatusCode();
       bytes=await response.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
      }
     }
   }else{
     bytes=File.ReadAllBytes(src);
   }
   token.ThrowIfCancellationRequested();
   string stage=Path.Combine(home,".download-"+Guid.NewGuid().ToString("N"));
   try{
    using(var data=new MemoryStream(bytes)){
     if(data.Length!=Bytes||Store.Fingerprint(data)!=Zip)throw new IOException("补丁 SHA-256 不符，已停止。");
     data.Position=0;Directory.CreateDirectory(stage);
     using(var zip=new ZipArchive(data,ZipArchiveMode.Read)){
      foreach(var item in zip.Entries){
       token.ThrowIfCancellationRequested();
       string name=item.FullName.Replace('\\','/');
       if(!name.StartsWith(Folder+"/",StringComparison.Ordinal)||name.Contains(":"))throw new IOException("压缩包目录不匹配。");
       if(name.EndsWith("/"))continue;
       string path=Path.GetFullPath(Path.Combine(stage,name.Substring(Folder.Length+1)));
       if(!path.StartsWith(stage+"\\",StringComparison.OrdinalIgnoreCase))throw new IOException("压缩包路径异常。");
       Directory.CreateDirectory(Path.GetDirectoryName(path));
       using(var from=item.Open())using(var to=new FileStream(path,FileMode.CreateNew))from.CopyTo(to);
      }
     }
    }
    Verify(stage);token.ThrowIfCancellationRequested();
    Directory.Move(stage,target);return target;
   }finally{if(Directory.Exists(stage))DeployPack.Clean(stage);}
 }
}
}
