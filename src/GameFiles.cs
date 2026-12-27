// FieldKit · 第一作者 GPT-6.3 Astra  联合作者 开个玩啸（B 站）
using System;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text.RegularExpressions;
using System.Threading;
namespace FieldKit {
sealed class GameFiles {
 internal readonly List<string> Lines=new List<string>();
 internal int Copies,Tools,Backups,Unknown,Resources;
 internal bool Different,Limited,Crc,PendingArchive;
 internal string Summary=>"运行目录 "+Copies+"    控制台目录 "+Tools+"    备份 "+Backups+"    其他候选 "+Unknown+"    资源方案目录 "+Resources+(Limited?"    部分未检查":"");
 internal string Advice=>Different?"运行目录中存在不匹配或无法核实的组件。先分清单人、客户端和独立服，再核查对应版本。":
    Tools>1?"有多份控制台。请在「AI Patch」核对当前来源，选与 MSK 配套的原包。多份目录不一定冲突。":
    "不同模式目录可以共存。备份和旧目录不要按名称直接删除。";
 internal static GameFiles Inspect(string game,BotKit kit){
   var r=new GameFiles();
   try{
     if(Probe.DirectoryState(game)!="OK"){r.Limited=true;return r;}
     var folders=Directory.EnumerateDirectories(game)
        .Where(x=>Regex.IsMatch(Path.GetFileName(x),@"^(?:BF1[-_ ]?BOT|BOT[-_ ]?BF1|MSK|ModData)",RegexOptions.IgnoreCase))
        .Take(81).ToList();
     r.Limited=folders.Count>80;
     foreach(string folder in folders.OrderBy(x=>x,StringComparer.OrdinalIgnoreCase).Take(80)){
       string n=Path.GetFileName(folder),type;
       string state=Probe.DirectoryState(folder);
       if(state=="CRC"){r.Crc=true;break;}
       if(state!="OK"){r.Limited=true;r.Lines.Add(n+"    ·    "+Probe.Reason(state));continue;}
       if(n.StartsWith("ModData",StringComparison.OrdinalIgnoreCase)){
         type="资源方案目录";r.Resources++;
         if(Store.Same(n,"ModData")&&DeployPack.PendingArchive(folder)){
           r.PendingArchive=true;type+="  /  发现待核实的旧资源目录，请保留";
         }
       }else if(Regex.IsMatch(n,@"(?i)backup|before[_-]|\.bak\b|备份")){
         type="备份，建议保留";r.Backups++;
       }else if(Regex.IsMatch(n,@"(?i)^BF1BOT[-_ ]AI[-_ ]Patch")||
                (File.Exists(Path.Combine(folder,"VERSION"))&&File.Exists(Path.Combine(folder,"参数控制台.bat")))){
         type="控制台候选";r.Tools++;
         var file=Path.Combine(folder,"files","dinput8.dll");
         var part=Probe.Read(file,digest:true);
         if(part.Code=="CRC"){r.Crc=true;break;}
         var pin=BotKit.All.FirstOrDefault(k=>k.Ai==part.Hash);
         type+=pin!=null?"  /  组件 "+pin.Version+(kit!=null&&kit!=pin?"（另一组合）":""):"  /  组件待核实";
       }else{
         var m=Regex.Match(n,@"^BF1BOT_Alpha_(Solo|Client|Server)$",RegexOptions.IgnoreCase);
         if(m.Success){
           r.Copies++;
           var role=m.Groups[1].Value.ToLowerInvariant();
           type=role=="solo"?"单人":role=="client"?"客户端":"独立服";
           var bot=Probe.Read(Path.Combine(folder,"bf1bot.dll"),kit?.Bot,1,true);
           var ai=Probe.Read(Path.Combine(folder,"dinput8.dll"),kit?.Ai,1,true);
           if(bot.Code=="CRC"||ai.Code=="CRC"){r.Crc=true;break;}
           var msk=BotKit.All.FirstOrDefault(k=>k.Bot==bot.Hash);
           var patch=BotKit.All.FirstOrDefault(k=>k.Ai==ai.Hash);
           string desc(Probe p,string version)=>version??(p.Good?"版本未知":p.Detail);
           type+="  /  MSK "+desc(bot,msk?.Msk)+"  /  AI "+desc(ai,patch?.Version);
           if(msk==null||patch==null||msk!=patch||kit!=null&&kit!=msk){
             r.Different=true;type+="  ·  需核对";
           }
           if(File.Exists(Path.Combine(folder,"bf1stats_v2.bin")))type+="  ·  含进度文件";
         }else{r.Unknown++;type="其他候选，可能含旧配置或进度";}
       }
       r.Lines.Add(n+"    ·    "+type);
     }
   }catch(Exception e)when(Locations.Skip(e)){r.Limited=true;r.Crc=Probe.ErrorCode(e)=="CRC";}
   return r;
 }
 internal sealed class Result {
   internal long Bytes;
   internal int Files,Skipped;
   internal string Code,Relative;
   internal string Count=>Files+" 个文件   /   "+(Bytes/1048576d).ToString("N1")+" MiB   /   跳过 "+Skipped+" 项";
   internal string Summary=>(Code=="OK"?"所查文件可读":Code=="EMPTY"?"未发现可检查的资源":Probe.Reason(Code))+"   ·   "+Count;
   internal string Detail=>Summary+(string.IsNullOrEmpty(Relative)?"。仅检查可读性，不等同平台完整性验证。":"\n停止位置  "+Relative+"\n"+Probe.Advice(Code));
 }
 // Optional, cancellable byte-read pass, game resources only. Never visit ModData or links.
 internal static Result ReadResources(string root,CancellationToken token,Action<string> progress){
   var r=new Result();var watch=Stopwatch.StartNew();
   string current=root;
   try{
     LibraryHub.LocalOnly(root);
     var queue=new Queue<string>();
     foreach(string part in new[]{"Data","Patch","Update"})queue.Enqueue(Path.Combine(root,part));
     var buffer=new byte[1024*1024];
     while(queue.Count>0){
       token.ThrowIfCancellationRequested();
       current=queue.Dequeue();
       var state=Probe.DirectoryState(current);
       if(state=="MISSING"&&Store.Same(Path.GetFileName(current),"Update"))continue;
       if(state=="LINK"||state=="OFFLINE"){r.Skipped++;continue;}
       if(state!="OK"){r.Code=state;break;}
       string folder=current;
       foreach(string f in Directory.EnumerateFileSystemEntries(folder)){
         token.ThrowIfCancellationRequested();current=f;
         var attr=File.GetAttributes(f);
         if((attr&(FileAttributes.ReparsePoint|FileAttributes.Offline))!=0){r.Skipped++;continue;}
         if((attr&FileAttributes.Directory)!=0){
           if(queue.Count>4096||f.Length-root.Length>230){r.Skipped++;continue;}
           queue.Enqueue(f);continue;
         }
         if(!Regex.IsMatch(Path.GetFileName(f),@"(?i)\.(?:toc|cas|cat|sb|bundle)$|^initfs_Win32$"))continue;
         Probe.Attributes(f);
         using(var input=new FileStream(f,FileMode.Open,FileAccess.Read,FileShare.Read,65536,FileOptions.SequentialScan)){
           long left=input.Length;
           while(left>0){
             token.ThrowIfCancellationRequested();
             int got=input.Read(buffer,0,(int)Math.Min(buffer.Length,left));
             if(got==0)throw new EndOfStreamException();
             r.Bytes+=got;left-=got;
             if(watch.ElapsedMilliseconds>=300){progress(r.Count+"   ·   "+Path.GetFileName(f));watch.Restart();}
           }
         }
         r.Files++;current=folder;
       }
     }
   }catch(Exception e)when(Locations.Skip(e)){r.Code=Probe.FileError(e);}
   if(r.Code!=null)r.Relative=current.Length>root.Length?current.Substring(root.Length).TrimStart('\\'):"游戏目录";
   else r.Code=r.Files==0?"EMPTY":"OK";
   return r;
 }
}
}
