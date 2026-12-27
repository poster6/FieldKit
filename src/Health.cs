// FieldKit · 第一作者 GPT-6.3 Astra  联合作者 开个玩啸（B 站）
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.IO.Compression;
using System.Text.RegularExpressions;
namespace FieldKit {
sealed class Probe {
 internal string Name,Code,Hash,Detail;
 internal long Size;
 internal bool Good=>Code=="OK";
 internal static bool Pause(string code)=>code=="CRC"||code=="SECURITY";
 internal static void CheckPause(string code){
   if(Pause(code))throw new IOException(Advice(code),code=="SECURITY"?unchecked((int)0x800700E1):unchecked((int)0x80070017));
 }
 internal string Problem=>Good?null:Name+" "+Detail;
 internal static string Reason(string code){
   switch(code){
    case "OK":return "校验一致";
    case "MISSING":return "未找到";
    case "DENIED":return "访问被拒绝";
    case "LOCK":return "文件被占用";
    case "LINK":return "路径包含链接，未跟随";
    case "FOLDER":return "同名文件夹";
    case "FILE":return "存在同名文件";
    case "OFFLINE":return "文件尚未保存在本机";
    case "CRC":return "CRC 读取错误";
    case "SECURITY":return "Windows 报告病毒或潜在不需要的软件";
    case "SHORT":return "为空或不完整";
    case "SIZE":return "大小异常";
    case "SPACE":return "磁盘空间不足";
    case "VERSION":return "与已支持版本不符";
    case "PATH":return "路径过长";
    default:return "读取失败";
   }
 }
 internal static string ErrorCode(Exception e){
   for(;e!=null;e=e.InnerException){
     if(e is UnauthorizedAccessException||e is System.Security.SecurityException)return "DENIED";
     if(e is FileNotFoundException||e is DirectoryNotFoundException)return "MISSING";
     if(e is PathTooLongException)return "PATH";
     var native=e as System.ComponentModel.Win32Exception;
     if(native==null&&(e.HResult & 0xffff0000L)!=0x80070000L)continue;
     switch(native!=null?native.NativeErrorCode:e.HResult & 65535){
       case 5:return "DENIED";
       case 23:return "CRC";
       case 32:case 33:return "LOCK";
       case 39:case 112:return "SPACE";
       case 225:case 226:return "SECURITY";
     }
   }
   return "IO";
 }
 internal static string Advice(string code){
   switch(code){
    case "SECURITY":return "请停止安装与启动。查看 Windows 安全中心的保护历史，向来源方核实。不要恢复或放行告警文件，也不要关闭防护。";
    case "DENIED":return "系统拒绝访问。先恢复安全防护，查保护历史或联系设备管理员。不要强改权限、放行告警或反复安装。";
    case "LOCK":return "退出游戏、独立服和旧控制台，等它们完全关闭再复查。仍被占用时重启电脑再检测。";
    case "CRC":return "暂停部署。先把重要数据备份到其他健康磁盘。如有反复读盘错误，先检查磁盘。确认存储正常后，用 Steam → 属性 → 已安装文件 → 验证完整性，或 EA app → 管理 → 修复。";
    case "SPACE":return "检查游戏盘与系统盘剩余空间，腾出空间后再部署。不要删除存档或未知的 ModData。";
    case "LINK":case "FILE":case "FOLDER":case "OFFLINE":case "PATH":return "在配置向导中选择真实的本地游戏目录，核对同名目录、链接和云端占位文件。不要删除链接目标。";
    case "VERSION":case "SIZE":return "可能是作者更新、混装或文件异常。保留现有文件，核对作者版本。未确认适配前不要降级或手动替换 DLL。";
    default:return "先确认游戏路径和版本。单人目录不完整时备份进度，使用配套原包重新部署。";
   }
 }
 // Walk parent first. File.Exists alone masks ACL errors as 'missing'.
 internal static FileAttributes Attributes(string file){
   var dir=Path.GetDirectoryName(file);
   if(!string.IsNullOrEmpty(dir))Attributes(dir);
   var a=File.GetAttributes(file);
   if((a&FileAttributes.ReparsePoint)!=0)throw new IOException("LINK");
   if((a&FileAttributes.Offline)!=0)throw new IOException("OFFLINE");
   return a;
 }
 internal static string FileError(Exception e)=>e.Message=="LINK"||e.Message=="OFFLINE"?e.Message:ErrorCode(e);
 internal static Probe Read(string path,string expected=null,long min=1,bool digest=false){
   var p=new Probe{Name=Path.GetFileName(path)};
   Probe End(string code,string text=null){p.Code=code;p.Detail=text??Reason(code);return p;}
   try{
     if((Attributes(path)&FileAttributes.Directory)!=0)return End("FOLDER");
     using(var stream=File.OpenRead(path)){
       p.Size=stream.Length;
       if(p.Size<min)return End("SHORT");
       if(expected==null&&!digest){stream.ReadByte();return End("OK","可读取");}
       if(p.Size>128L*1024*1024)return End("SIZE");
       p.Hash=Store.Fingerprint(stream);
     }
     if(expected==null||expected==p.Hash)return End("OK",expected==null?"可读取":null);
     foreach(var k in BotKit.All){
       if(p.Hash==k.Bot)return End("VERSION","检测到 MSK "+k.Msk+"，版本不匹配");
       if(p.Hash==k.Ai)return End("VERSION","检测到 AI Patch "+k.Version+"，版本不匹配");
     }
     return End("VERSION");
   }catch(Exception e)when(Locations.Skip(e)){return End(FileError(e));}
 }
#if FIELDKIT_TEST
 internal static string TestFolder,TestCode;
#endif
 internal static string DirectoryState(string path){
#if FIELDKIT_TEST
   if(TestFolder!=null&&Store.Same(path,TestFolder))return TestCode;
#endif
   try{return (Attributes(path)&FileAttributes.Directory)!=0?"OK":"FILE";}
   catch(Exception e)when(Locations.Skip(e)){return FileError(e);}
 }
 internal static string CheckedDirectory(string path){
   string state=DirectoryState(path);CheckPause(state);return state;
 }
}
sealed class BuildFailure:IOException {
 internal readonly string Code,Phase,Trace,FileName,Step,Detail,Digest,Number;
 internal readonly string Recorded=DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
 readonly string[] files;
 internal bool SameOrder(IEnumerable<string> current)=>files.SequenceEqual(current,StringComparer.OrdinalIgnoreCase);
 internal readonly bool IndexMiss;
 internal BuildFailure(string stderr,string[] request,bool rebuilt=false,string[] digests=null):base(Incidents.BuildMessage(stderr)){
   files=request.Skip(3).ToArray();
   var m=Incidents.BuildCode(stderr);
   Code=m.Success?m.Groups[1].Value:"IO";Phase=m.Success?m.Groups[2].Value:"UNKNOWN";
   int.TryParse(m.Groups[3].Value,out int order);
   if(Phase=="MODS"&&order>0&&order<=files.Length){
     FileName=files[order-1];Number="#"+order.ToString("00");
     if(digests!=null&&digests.Length==files.Length)Digest=digests[order-1];
   }
   Step=m.Groups[4].Value;Detail=m.Groups[5].Value;
   var detail=Detail;
   IndexMiss=!rebuilt&&Code=="IO"&&Phase=="MODS"&&m.Groups[4].Value=="RESOURCES"&&FileName!=null&&
     m.Groups[7].Success&&m.Groups[7].Value!="OTHER"&&(detail=="LOC_MISSING"||detail=="LOC_BINARY"||detail=="LOC_HIST");
   Trace=Phase+" / "+Code+(FileName==null?"":" / #"+order.ToString("00"))+
     (m.Groups[4].Success?" / "+m.Groups[4].Value+" / "+m.Groups[5].Value:"")+
     (m.Groups[6].Success?" / TEXT#"+m.Groups[6].Value+" / "+m.Groups[7].Value:"")+(rebuilt?" / 已重建索引重试":"");
 }
}
static class Incidents {
 internal static string Classify(Exception e){
   if(e is BuildFailure build)return build.Code;
   var code=Probe.ErrorCode(e);
   if(code!="IO")return code;
   var message=e.Message;
   if(Regex.IsMatch(message,@"(?i)\bCRC\b|cyclic redundancy|循环冗余|循環冗餘"))return "CRC";
   if(Regex.IsMatch(message,@"(?i)permission denied|access is denied|拒绝访问|访问被拒绝"))return "DENIED";
   if(message.Contains("文件被占用"))return "LOCK";
   if(message.Contains("磁盘空间不足"))return "SPACE";
   if(message.Contains("优化组件校验未通过"))return "VERSION";
   if(message.Contains("Frosty 1.0.6.3")||message.Contains("FrostyModManager.zip"))return "FROSTY";
   return "IO";
 }
 internal static Match BuildCode(string stderr)=>Regex.Match(stderr.TrimEnd('\r','\n'),
   @"(?m)^FK_IO (CRC|DENIED|SPACE|LOCK|IO) (INIT|INDEX|MODS|WRITE)(?: ([0-9]{1,7}) (START|OPEN|RESOURCES|MERGE|OUTPUT) (HANDLER|LOC_DATA|LOC_PLUGIN|LOC_TARGET|LOC_MIX|LOC_LOOKUP|LOC_MISSING|LOC_READ|LOC_TYPE|LOC_FIELDS|LOC_BINARY|LOC_HIST|MEMORY|EOF|INVALID|FORMAT|UNSUPPORTED|KEY|NULL|OVERFLOW|ARG|OTHER)(?: ([1-9][0-9]{0,5}) ("+LocalizationPin.Codes+@"))?)?\z");
 internal static string BuildMessage(string stderr){
   var m=BuildCode(stderr);
   string code=m.Success?m.Groups[1].Value:Classify(new IOException(stderr));
   string phase=m.Success?m.Groups[2].Value:"";
   string where=phase=="INDEX"?"读取游戏资源和索引时（尚未加载模组）":phase=="MODS"?"处理模组时":phase=="WRITE"?"生成部署文件时":"构建时";
   if(code=="IO"&&m.Groups[5].Value=="MEMORY")return where+"内存分配失败。请关闭占用较高的程序后重试。";
   if(code=="IO"&&phase=="MODS"){
     string which=int.TryParse(m.Groups[3].Value,out int n)&&n>0?"第 "+n+" 个模组":"模组";
     if(m.Groups[6].Success){
       var label=m.Groups[7].Value;
       string target=which+"的第 "+m.Groups[6].Value+" 个文本库（"+(label=="OTHER"?"非标准名称":label)+"）";
       switch(m.Groups[5].Value){
         case "LOC_LOOKUP":return target+"查询游戏资源索引时出错。";
         case "LOC_MISSING":return target+"未在游戏索引中找到。请核对作者要求的语言和游戏版本。";
         case "LOC_READ":return target+"已有索引，但读取或解析失败。请核对游戏资源。";
         case "LOC_TYPE":return target+"的资源类型与 BF1 文本库不符，请核对模组版本。";
         case "LOC_FIELDS":return target+"的文本库字段无法读取，请反馈诊断摘要。";
         case "LOC_BINARY":return target+"缺少文本数据块索引，请核对语言资源。";
         case "LOC_HIST":return target+"缺少字符表数据块索引，请核对语言资源。";
       }
     }
     if(m.Groups[5].Value=="LOC_PLUGIN")return which+"无法核验本地化插件。请在一键诊断中选择完整的 Frosty 1.0.6.3 原包。";
     if(m.Groups[5].Value=="LOC_DATA")return which+"本地化文本补丁格式异常，请核对模组原包。";
     if(m.Groups[5].Value=="LOC_TARGET")return which+"无法合并游戏文本资源，请核对 BF1 语言资源与模组适用版本。";
     if(m.Groups[5].Value=="LOC_MIX")return which+"同一语言库存在重复补丁或整库替换冲突，请拆分方案测试。";
     if(m.Groups[5].Value=="HANDLER")return which+"需要当前构建器未支持的资源处理器。请核对作者的插件要求。";
     return (m.Groups[4].Value=="OPEN"?"读取":"处理")+which+"时出错。请在「一键诊断」查看模组检查并复制摘要。";
   }
   if(code=="IO"||code=="FROSTY")return where+"出错。请打开「一键诊断」检查游戏路径、寒霜组件和模组适配。如仍失败，请附诊断摘要反馈。";
   return where+"遇到"+Probe.Reason(code)+"。\n"+Probe.Advice(code);
 }
 internal static string Tip(string code)=>code=="FROSTY"?"打开「一键诊断」选择官方 ZIP 或已安装的寒霜管理器。":Probe.Advice(code);
}
static class SoloBackup {
 // No recursion into game junctions. Only the local progress and known text settings.
 internal static readonly string[] Files={"bf1stats_v2.bin","config.txt","bf1bot_names.txt","bf1bot_tweaks.ini","bf1bot_patches.txt","bf1bot_spot.ini","MapList.txt"};
 internal static int Create(string solo,string destination){
   if(Probe.CheckedDirectory(solo)!="OK")throw new IOException("单人目录不可用。");
   LibraryHub.LocalOnly(destination);
   int n=0;bool created=false;
   try{
     using(var output=new FileStream(destination,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
       created=true;
       using(var zip=new ZipArchive(output,ZipArchiveMode.Create)){
         foreach(string leaf in Files.Distinct(StringComparer.OrdinalIgnoreCase)){
           var file=Path.Combine(solo,leaf);
           try{if((Probe.Attributes(file)&FileAttributes.Directory)!=0)throw new IOException("备份遇到同名目录。");}
           catch(FileNotFoundException){continue;}
           using(var input=File.OpenRead(file)){
             if(input.Length>128*1024*1024)throw new IOException("文件大小异常，已停止备份。");
             using(var entry=zip.CreateEntry(leaf).Open())input.CopyTo(entry);
           }
           n++;
         }
         if(n==0)throw new IOException("没有可备份的已知进度或配置文件。");
       }
     }
     return n;
   }catch{if(created)try{File.Delete(destination);}catch{}throw;}
 }
}
}
