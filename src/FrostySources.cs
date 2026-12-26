// FieldKit · 第一作者 GPT-6.3 Astra  联合作者 开个玩啸（B 站）
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text;
namespace FieldKit {
static partial class BuildTools {
 internal const long ArchiveBytes=83316582;
 internal const string Requirement="Frosty 1.0.6.3 · FrostyModManager.zip · 79.46 MiB（83,316,582 字节）。原包可改名，请勿自行重压。";
 internal const string Consent="先核验本机寒霜组件。没有匹配项时将从 GitHub 下载 1.0.6.3（约 80 MB）。离线可取消并点「一键诊断」选择原包或已安装的管理器。";
 static string Preferred=>Path.Combine(Root,"source-1063.txt");
 internal sealed class Source {
   internal string Path,Warning;
   internal bool Localization;
   internal string Status=>(Path==null?"尚未匹配":Directory.Exists(Path)?"13 项组件已核验":"原包已核验")
     +(Localization?(Path==null?" · 需要含 FsLocalizationPlugin 的完整寒霜原包":" · 含本地化插件 FsLocalizationPlugin"):"");
 }
 static IEnumerable<KeyValuePair<string,string>> Components(bool localization){
   foreach(var pin in Pins)yield return pin;
   if(localization)yield return new KeyValuePair<string,string>(LocalizationPin.Path,LocalizationPin.SHA256);
 }
 internal static void VerifyFolder(string dir,string output=null,bool localization=false){
   LibraryHub.LocalOnly(dir);
   foreach(var pin in Components(localization)){
     string path=Path.Combine(dir,pin.Key);
     if((Probe.Attributes(path)&FileAttributes.Directory)!=0)throw new IOException("同名目录 "+pin.Key);
     using(var f=File.OpenRead(path)){
       if(f.Length>128*1024*1024||Store.Fingerprint(f)!=pin.Value)throw new IOException("Frosty 组件不匹配  "+pin.Key);
       if(output!=null){
         // Rewind the same read-only handle. No other file in the installation is copied or executed.
         f.Position=0;string dest=Path.Combine(output,pin.Key);
         Directory.CreateDirectory(Path.GetDirectoryName(dest));
         using(var to=new FileStream(dest,FileMode.CreateNew))f.CopyTo(to);
         if(Store.Sha(dest)!=pin.Value)throw new IOException("Frosty 组件已变化。");
       }
     }
   }
 }
 internal static string VerifyPick(string path,bool localization=false){
   LibraryHub.LocalOnly(path);
   if(Store.Same(Path.GetFileName(path),"FrostyModManager.exe"))path=Path.GetDirectoryName(path);
   if(Directory.Exists(path))VerifyFolder(path,null,localization);
   else{
     if(!Store.Same(Path.GetExtension(path),".zip"))throw new IOException("请选择寒霜原包 ZIP 或 FrostyModManager.exe。");
     Probe.Attributes(path);
     using(var f=File.OpenRead(path)){
       if(f.Length!=ArchiveBytes)throw new IOException("所选 ZIP 约为 "+(f.Length/1048576.0).ToString("0.##")+" MiB，改名不能解决大小不符。\n"+Requirement);
       Verify(f);
     }
   }
   return path;
 }
 internal static void Remember(string path,bool localization=false){
   var source=VerifyPick(path,localization);
   Store.Regular(Preferred);Directory.CreateDirectory(Root);
   string tmp=Preferred+"."+Guid.NewGuid().ToString("N");
   File.WriteAllText(tmp,source,new UTF8Encoding(false));
   try{if(File.Exists(Preferred))File.Replace(tmp,Preferred,null);else File.Move(tmp,Preferred);}
   finally{if(File.Exists(tmp))File.Delete(tmp);}
 }
 static IEnumerable<string> Candidates(string game,string dir){
   string manual=null;
   try{Store.Regular(Preferred);if(File.Exists(Preferred)&&new FileInfo(Preferred).Length<=4096)manual=File.ReadAllText(Preferred);}
   catch(Exception e)when(Locations.Skip(e)){}
   if(!string.IsNullOrWhiteSpace(manual))yield return manual;
   yield return Side;yield return Cached;yield return Path.Combine(Root,Zip);
   string down=Locations.Downloads();
   var paths=new List<string>{AppDomain.CurrentDomain.BaseDirectory,game,Path.Combine(game,"MOD"),Path.Combine(game,"MOD","FieldKit下载"),down,
     Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory)};
   if(!string.IsNullOrWhiteSpace(dir)&&Path.GetDirectoryName(dir)!=null)paths.Insert(0,Path.GetDirectoryName(Path.GetDirectoryName(dir)));
   foreach(var folder in paths.Where(x=>!string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase)){
     string[] files;
     try{
       LibraryHub.LocalOnly(folder);
       if(Probe.DirectoryState(folder)!="OK")continue;
       files=Directory.EnumerateFiles(folder,"*.zip").Take(512).ToArray();
     }catch(Exception e)when(Locations.Skip(e)){continue;}
     yield return folder;
     foreach(var file in files)yield return file;
   }
   foreach(var mods in LibraryHub.Live.Paths(game)){
     if(!string.IsNullOrWhiteSpace(mods)&&Path.GetDirectoryName(mods)!=null)yield return Path.GetDirectoryName(Path.GetDirectoryName(mods));
   }
 }
 internal static Source FindFrosty(string game,string dir,bool localization=false)=>FindAmong(Candidates(game,dir),localization);
 internal static Source FindAmong(IEnumerable<string> paths,bool localization=false){
   var result=new Source{Localization=localization};int count=0;
   foreach(var path in paths.Distinct(StringComparer.OrdinalIgnoreCase)){
     if(string.IsNullOrWhiteSpace(path))continue;
     try{
       LibraryHub.LocalOnly(path);
       if(Directory.Exists(path)){
         if(!File.Exists(Path.Combine(path,"FrostyCore.dll")))continue;
       }else{
         var f=new FileInfo(path);
         if(!f.Exists||!Store.Same(f.Extension,".zip")||(f.Attributes&(FileAttributes.ReparsePoint|FileAttributes.Offline))!=0)continue;
         if(f.Length!=ArchiveBytes){
           if(f.Name.IndexOf("Frosty",StringComparison.OrdinalIgnoreCase)>=0)
             result.Warning="发现大小不符的寒霜 ZIP（"+(f.Length/1048576.0).ToString("0.##")+" MiB），已跳过。";
           continue;
         }
       }
       if(++count>16){result.Warning="候选较多，请手动选择。";break;}
       result.Path=VerifyPick(path,localization);return result;
     }catch(Exception e)when(Locations.Skip(e)){
       if(Probe.ErrorCode(e)=="CRC")throw;
       result.Warning="部分候选项不匹配或无法访问，已跳过。";
     }
   }
   return result;
 }
}
}
