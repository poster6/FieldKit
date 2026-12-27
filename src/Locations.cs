// FieldKit · 第一作者 GPT-6.3 Astra  联合作者 开个玩啸（B 站）
using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.Win32;
namespace FieldKit {
static class Locations {
 internal static bool CanSkipCandidate(Exception e)=>Skip(e)&&!Probe.Pause(Probe.ErrorCode(e));
 internal static bool Skip(Exception e)=>e is IOException||e is UnauthorizedAccessException||e is System.Security.SecurityException||e is ArgumentException||e is NotSupportedException;
 static string Local(string path){
   try{
     if(string.IsNullOrWhiteSpace(path)||!Regex.IsMatch(path,@"^[a-zA-Z]:[\\/]"))return null;
     path=Path.GetFullPath(path);
     if(new DriveInfo(Path.GetPathRoot(path)).DriveType==DriveType.Network)return null;
     Store.Regular(path);
     return Directory.Exists(path)?new DirectoryInfo(path).FullName:null;
   }catch(Exception e)when(CanSkipCandidate(e)){return null;}
 }
 static string Reg(string key,string name){
   try{return Registry.GetValue(key,name,null) as string;}catch(Exception e)when(Skip(e)){return null;}
 }
 internal static IEnumerable<string> Libraries(string steam){
   var list=new List<string>();
   var root=Local(steam);
   if(root==null)return list;
   list.Add(root);
   try{
     var path=Path.Combine(root,"steamapps","libraryfolders.vdf");Store.Regular(path);
     if(File.Exists(path)&&new FileInfo(path).Length<1048576)
       foreach(Match m in Regex.Matches(File.ReadAllText(path),"(?im)^\\s*\"(?:path|[0-9]+)\"\\s+\"([^\"]+)\"")){
         var dir=Local(m.Groups[1].Value.Replace(@"\\",@"\"));
         if(dir!=null)list.Add(dir);
       }
   }catch(Exception e)when(Skip(e)){}
   return list.Distinct(StringComparer.OrdinalIgnoreCase);
 }
 internal static bool ValidGame(string path){
   try{
     if(Local(path)==null)return false;
     FirstRun.Check(path);return true;
   }catch(Exception e)when(Skip(e)){return false;}
 }
#if FIELDKIT_TEST
 internal static string Downloads()=>Path.Combine(UserData.Local,"Downloads");
#else
 internal static string Downloads()=>Reg(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\User Shell Folders","{374DE290-123F-4565-9164-39C4925E467B}")??Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"Downloads");
#endif
 internal static string Detect(){
   for(var d=new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);d!=null;d=d.Parent)
     if(ValidGame(d.FullName))return d.FullName;
   var roots=new List<string>();
   foreach(var key in new[]{@"HKEY_LOCAL_MACHINE\SOFTWARE\EA Games\Battlefield 1",@"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\EA Games\Battlefield 1"})
     roots.Add(Reg(key,"Install Dir"));
   foreach(var s in new[]{Reg(@"HKEY_CURRENT_USER\Software\Valve\Steam","SteamPath"),Reg(@"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Valve\Steam","InstallPath"),Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),"Steam")})
     foreach(var lib in Libraries(s))roots.Add(Path.Combine(lib,"steamapps","common","Battlefield 1"));
   foreach(var d in DriveInfo.GetDrives()){
     try{
       if(d.DriveType!=DriveType.Fixed||!d.IsReady)continue;
       foreach(var rel in new[]{@"SteamLibrary\steamapps\common",@"Program Files (x86)\Steam\steamapps\common",@"Program Files\EA Games",@"Program Files (x86)\Origin Games","Games","EA Games"})
         roots.Add(Path.Combine(d.Name,rel,"Battlefield 1"));
     }catch(Exception e)when(Skip(e)){}
   }
   return roots.Distinct(StringComparer.OrdinalIgnoreCase).FirstOrDefault(ValidGame);
 }
 internal static string ControllerRoot(string path){
   var root=Local(path);
   if(root==null)return null;
   try{
     var selected=new DirectoryInfo(root);
     if(Regex.IsMatch(selected.Name,@"^(files|gui|scripts|tools)$",RegexOptions.IgnoreCase)&&selected.Parent!=null){
       string parent=Local(selected.Parent.FullName);
       if(parent!=null&&Probe.CheckedDirectory(Path.Combine(parent,"gui"))=="OK"&&
         File.Exists(Path.Combine(parent,"VERSION"))&&File.Exists(Path.Combine(parent,"gui","server.py")))return parent;
     }
   }catch(Exception e)when(CanSkipCandidate(e)){}
   return root;
 }
 internal sealed class Scan {
   public string Source,Original;
   public bool Other,Rejected,Limited,Isolate;
   public string Reason;
   internal BotKit Matched {get;private set;}
   int hashes,trees;
   readonly Dictionary<string,int> seen=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
   readonly BotKit kit,alternative;
   string deferred;
   bool deferredIsolate;
   readonly bool needOriginal;
   bool Done=>Source!=null&&(!needOriginal||Original!=null);
   internal Scan(BotKit k,bool want,BotKit fallback=null){
     kit=k;needOriginal=want;
     if(fallback!=null&&!k.SameBase(fallback))throw new ArgumentException("不同 MSK 不能互作备选。");
     alternative=fallback;
   }
   // A fresh install may use a second *verified* package for this MSK. A working
   // solo DLL or a remembered explicit selection always requests one exact build.
   internal void Found(BotKit match,string path,bool isolate){
     if(match==kit){Matched=kit;Source=path;Isolate=isolate;}
     else if(match==alternative){
       if(deferred==null){deferred=path;deferredIsolate=isolate;}
     }else Other=true;
   }
   internal void Finish(){
     if(Source==null&&deferred!=null){Matched=alternative;Source=deferred;Isolate=deferredIsolate;}
   }
   bool Named(string path)=>Path.GetFileName(path).StartsWith(kit.Folder,StringComparison.OrdinalIgnoreCase)||
     (alternative!=null&&Path.GetFileName(path).StartsWith(alternative.Folder,StringComparison.OrdinalIgnoreCase));
   void Candidate(string file){
     if(!Store.Same(Path.GetExtension(file),".zip"))return;
     var f=new FileInfo(file);
     if((f.Attributes&(FileAttributes.ReparsePoint|FileAttributes.Offline))!=0)return;
     if(needOriginal&&Original==null&&f.Length>0&&Regex.IsMatch(f.Name,@"^BF1BOT_5161504_Alpha_v0\.5\.1\s*(?:\(\d+\))?\.zip$",RegexOptions.IgnoreCase))Original=file;
     if(Source!=null)return;
     bool named=Named(file);
     if(!BotKit.All.Any(k=>f.Length==k.Bytes)){
       if(named)Rejected=true;
       else if(VersionWatch.Label(file)?.StartsWith("AI ")==true){
         Rejected=true;Reason=Reason??VersionWatch.Unverified(file);
       }
       return;
     }
     if(hashes>=24){Limited=true;return;}
     hashes++;
     try{
       Found(BotKit.Identify(file),file,false);
     }catch(IOException e)when(CanSkipCandidate(e)){if(named||f.Length==kit.Bytes||f.Length==alternative?.Bytes){Rejected=true;Reason=Reason??VersionWatch.Unverified(file);}}
   }
   void Controller(string path){
     if(Source!=null)return;
     bool named=Named(path);
     if(!File.Exists(Path.Combine(path,"VERSION"))){
       if(named){Rejected=true;Reason=Reason??"控制台未找到 VERSION，请核对解压层级。";}
       return;
     }
     string server=Path.Combine(path,"gui","server.py");
     Store.Regular(server);
     if(!File.Exists(server)){if(named){Rejected=true;Reason=Reason??"控制台缺少 gui/server.py，请核对原始 ZIP。";}return;}
     if(trees>=12){Limited=true;return;}
     trees++;
     try{
       var match=BotKit.FolderHint(path);
       if(match==null)throw new IOException("控制台 VERSION 无法核验，请核对原始 ZIP。");
       if(match!=kit&&match!=alternative){Other=true;return;}
       Found(match,path,match.InspectFolder(path));
     }
     catch(Exception e)when(CanSkipCandidate(e)){
       Rejected=true;
       Reason=Reason??(e.Message.StartsWith("控制台")?e.Message:"控制台文件"+Probe.Reason(Probe.ErrorCode(e))+"。");
     }
   }
   // Typical portable layout: E:\bot\FieldKit next to E:\bot\BF1BOT-AI-Patch-...
   internal void Siblings(string app){
     if(Done)return;
     try{
       var parent=new DirectoryInfo(app).Parent;
       if(parent==null||Local(parent.FullName)==null)return;
       Search(Path.Combine(parent.FullName,kit.Folder),0);
       if(Done)return;
       foreach(var f in parent.EnumerateFileSystemInfos("BF1BOT-AI-Patch*").Take(24)){
         if((f.Attributes&(FileAttributes.ReparsePoint|FileAttributes.Offline))!=0)continue;
         if(f is DirectoryInfo)Search(f.FullName,0);else Candidate(f.FullName);
         if(Done)return;
       }
     }catch(Exception e)when(CanSkipCandidate(e)){Limited=true;}
   }
   internal void Chosen(string path,bool legacyFolder=false){
     var root=ControllerRoot(path);
     if(root==null){Limited=true;return;}
     Search(root,5);
     if(!legacyFolder)Finish();
     if(Path.GetFileName(root).StartsWith("BF1BOT-AI-Patch",StringComparison.OrdinalIgnoreCase)){
       Siblings(root);if(!legacyFolder)Finish();
     }
   }
   internal void Search(string path,int depth,bool narrow=false){
     if(Done)return;
     var root=Local(path);
     if(root==null)return;
     var q=new Queue<Tuple<string,int>>();q.Enqueue(Tuple.Create(root,0));
     int dirs=0,items=0;
     while(q.Count>0&&!Done){
       var next=q.Dequeue();string dir=next.Item1;int at=next.Item2;
       int prior;if(seen.TryGetValue(dir,out prior)&&prior>=depth-at)continue;seen[dir]=depth-at;
       if(++dirs>120){Limited=true;return;}
       try{
         Store.Regular(dir);
         Controller(dir);
         if(Done)return;
         foreach(var p in Directory.EnumerateFileSystemEntries(dir)){
           if(++items>4500){Limited=true;return;}
           try{
             var attr=File.GetAttributes(p);
             if((attr&(FileAttributes.ReparsePoint|FileAttributes.Offline|FileAttributes.System))!=0)continue;
             if((attr&FileAttributes.Directory)==0){Candidate(p);if(Done)return;continue;}
             if(at>=depth)continue;
             string n=Path.GetFileName(p);
             if(narrow&&at==0&&!Regex.IsMatch(n,@"bf1|battlefield|fieldkit|战地|模组|补丁|msk|bot|^mods?$|人机|离线",RegexOptions.IgnoreCase))continue;
             if(Regex.IsMatch(n,@"^(?:Data|Patch|ModData.*|BF1BOT_Alpha_Solo|\.git|node_modules|AppData|work|EAAntiCheat)$",RegexOptions.IgnoreCase))continue;
             if(q.Count<160)q.Enqueue(Tuple.Create(p,at+1));else Limited=true;
           }catch(Exception e)when(CanSkipCandidate(e)){Limited=true;}
         }
       }catch(Exception e)when(CanSkipCandidate(e)){Limited=true;}
     }
   }
 }
 internal static Scan Find(BotKit k,string game,string home,string selected,string extra,bool needOriginal,BotKit fallback=null,bool legacyFolder=false){
   var s=new Scan(k,needOriginal,fallback);
   if(selected!=null){
     if(BotKit.Identify(selected)!=k)throw new IOException("所选控制台与 MSK 版本不匹配。");
     s.Found(k,selected,false);
   }
   var app=AppDomain.CurrentDomain.BaseDirectory;
   if(extra!=null)s.Chosen(extra,legacyFolder);
   foreach(var d in new[]{home,game,app})s.Search(Path.Combine(d,k.Folder),0);
   var mod=Path.Combine(game,"MOD");
   s.Search(Path.Combine(mod,"bf1_retail_bot"),0);
   s.Search(app,2);s.Search(game,0);s.Search(Path.Combine(mod,"FieldKit下载"),1);
   s.Siblings(app);
   s.Search(home,2);s.Search(mod,4);s.Search(game,2);
   s.Search(Downloads(),3,true);
   s.Search(UserData.Desktop,2,true);
   s.Finish();
   return s;
 }
}
}
