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
// Known publisher packages. Never run an arbitrary executable selected via a file dialog.
sealed class BotKit {
 public static readonly BotKit Alpha51=new BotKit{
   Msk="0.5.1", Version="0.8.1", Folder="BF1BOT-AI-Patch-v0.8.1-win-x64-development",
   Bot="BD896005008DDB8208EBB9294497E5DA8B7EDDE101DE45E9AA87D03D54635FA5",
   Ai="790DF3A10DA4394043B0B6E9A0E934F4FE238DE3CC6EEF7D097E65B240975367",
   Tree="7550B8513E8DF2086847B7D6A7ECA3450F91EA30AEA96345ADE20D2655574902",
   Zip="A52B17F584E38057E54BFD2014DEAE9E998D670E069860036942581D6A6C046D",Bytes=12798933};
 public static readonly BotKit Alpha4=new BotKit{
   Msk="0.4", Version="0.7.9", Folder="BF1BOT-AI-Patch-v0.7.9-win-x64",
   Bot="B5D2334E66AA25A8F854F5CFA7F7D63EA49AA100FC20216C0E8E22DF6A035583",
   Ai="C018F42A87F775EC5260C9646A4DB898ABF565298812CE6585EE4E75A44A297A",
   Tree="0370283D8AFA6C431D20685A8A7AED7349BEC9D68F741B3623A7617D5450E19A",
   Zip="FF10CEC8AB0E423DF3506A74EDE0AE7562BDD3EDCC523A65FFCF8C8D969DE366",Bytes=12848920,
   Url="https://github.com/moom1zzziii-glitch/bf1_bot-Optimize/releases/download/v0.7.9/BF1BOT-AI-Patch-v0.7.9-win-x64.zip"};
 internal static readonly BotKit[] All={Alpha51,Alpha4};
 public string Msk,Version,Folder,Bot,Ai,Tree,Zip,Url;
 public int Bytes;
 public string Display=>"AI Patch "+Version+(this==Alpha51?" 开发版":" 公开版");
 public static string Home=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"FieldKit","Offline");
 static void ListFiles(string root,string dir,List<string> files){
   if(dir.Length-root.Length>160)throw new IOException("控制台路径过深。");
   foreach(string name in Directory.EnumerateFileSystemEntries(dir)){
     if(files.Count>=150||(File.GetAttributes(name)&FileAttributes.ReparsePoint)!=0)throw new IOException("控制台目录有额外文件或链接。");
     if(Directory.Exists(name))ListFiles(root,name,files);
     else files.Add(name.Substring(root.Length+1).Replace('\\','/'));
   }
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
     var kit=All.FirstOrDefault(x=>x.Bytes==f.Length);
     if(kit!=null&&Store.Sha(path)==kit.Zip)return kit;
   }
   throw new IOException("不是已核对的 AI Patch 原包。支持 0.8.1 开发包和 0.7.9 公开包。请勿重打包。");
 }
 public string Locate(string game,string home,string selected){
   if(selected!=null&&Identify(selected)==this)return selected;
   foreach(var dir in new[]{Path.Combine(home,Folder),Path.Combine(game,Folder),Path.Combine(AppDomain.CurrentDomain.BaseDirectory,Folder)}){
     if(!Directory.Exists(dir))continue;
     try{Verify(dir);return dir;}catch(IOException){}catch(UnauthorizedAccessException){}
   }
   foreach(var folder in new[]{AppDomain.CurrentDomain.BaseDirectory,Path.Combine(game,"MOD"),Path.Combine(game,"MOD","FieldKit下载")}){
     if(!Directory.Exists(folder))continue;
     Store.Regular(folder);
     foreach(var path in Directory.EnumerateFiles(folder,Folder+"*.zip").Take(10))
       try{if(Identify(path)==this)return path;}catch(IOException){}
   }
   return null;
 }
 public async Task<string> Prepare(string src,string home,CancellationToken token){
   if(src!=null&&Directory.Exists(src)){Verify(src);return src;}
   Store.Regular(home);Directory.CreateDirectory(home);
   var target=Path.Combine(home,Folder);
   if(Directory.Exists(target)){Verify(target);return target;}
   byte[] bytes;
   if(src==null){
     if(Url==null)throw new IOException("请选择与 0.5.1 配套的 0.8.1 开发版原包。");
     System.Net.ServicePointManager.SecurityProtocol|=System.Net.SecurityProtocolType.Tls12;
     using(var http=new HttpClient{Timeout=TimeSpan.FromMinutes(4),MaxResponseContentBufferSize=Bytes}){
      http.DefaultRequestHeaders.UserAgent.ParseAdd("FieldKit-BF1/0.6.0");
      using(var response=await http.GetAsync(Url,token).ConfigureAwait(false)){
       response.EnsureSuccessStatusCode();
       bytes=await response.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
      }
     }
   }else{
     if(Identify(src)!=this)throw new IOException("补丁与目标版本不一致。");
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
