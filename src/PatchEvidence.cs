// FieldKit · 第一作者 GPT-6.3 Astra  联合作者 开个玩啸（B 站）
using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.RegularExpressions;
namespace FieldKit {
// Identification only. Never use a matching DLL or a version label as authority to install.
internal static class PatchEvidence {
 // The AI DLL identifies a local installation. It does not authorize a ZIP or console.
 internal static BotKit Classify(Probe dll,BotKit basis,bool external=false){
   var actual=BotKit.ByAI(dll.Hash);
   if(dll.Good){
     if(actual==null){dll.Code="VERSION";dll.Detail=Probe.Reason(dll.Code);}
     else if(external&&actual!=BotKit.Dev82){
       dll.Code="VERSION";dll.Detail=actual.Display+" 与 exFAT 的 0.8.2 控制台不匹配";
     }else if(basis!=null&&!actual.SameBase(basis)){
       dll.Code="VERSION";dll.Detail=actual.Display+" 与当前 MSK 不配套";
     }else dll.Detail=actual.Display;
   }
   return actual;
 }
 internal static string Installed(Probe dll,string state){
   if(dll==null)return state=="MISSING"?"尚未创建单人目录":state=="OK"?"未检查":"单人目录"+Probe.Reason(state);
   if(dll.Hash==null)return "dinput8.dll "+Probe.Reason(dll.Code);
   var actual=BotKit.ByAI(dll.Hash);
   if(actual!=null)return actual.Display+(dll.Good?"":"（与当前组合不符）");
   var msk=BotKit.Base(dll.Hash);
   return msk!=null?"该 DLL 匹配 MSK "+msk.Msk+"，请核对所在目录":"文件可读，版本未识别";
 }
 internal static string Expected(BotKit kit)=>kit==null?"待确认 MSK 版本":
   kit.SameBase(BotKit.Alpha51)?"MSK 0.5.1 配 AI Patch 0.8.1 开发版或指定的 0.8.2 开发版（临时兼容）":"MSK "+kit.Msk+" 配 "+kit.Display;
 internal static string CompareZip(string file,string installedHash){
   LibraryHub.LocalOnly(file);
   if(!Store.Same(Path.GetExtension(file),".zip")||(Probe.Attributes(file)&FileAttributes.Directory)!=0)
     throw new IOException("请选择已保存在本机的原始 ZIP。");
   using(var stream=File.OpenRead(file)){
     if(stream.Length<22||stream.Length>64L*1024*1024)throw new IOException("请选择 AI 控制台 ZIP（最大 64 MB），请勿选择游戏或 MSK 大包。");
     var hash=Store.Fingerprint(stream);stream.Position=0;
     var known=BotKit.All.FirstOrDefault(x=>x.Bytes==stream.Length&&x.Zip==hash);
     string title=known==null?"未核验原包":known.Display+" · 整包校验一致";
     if(known==null){
       var label=VersionWatch.Label(file);
       if(label!=null&&label.StartsWith("AI "))title+="（文件名标注 "+label+"）";
     }
     // Bound the index before ZipArchive materializes it. The known packs have under 100 entries.
     stream.Position=stream.Length-22;
     using(var tail=new BinaryReader(stream,System.Text.Encoding.UTF8,true)){
       if(tail.ReadUInt32()!=0x06054b50||tail.ReadUInt32()!=0||tail.ReadUInt16()>2048||
          tail.ReadUInt16()>2048||tail.ReadUInt32()>1024*1024||tail.ReadUInt32()<stream.Length-22-1024*1024||
          tail.ReadUInt16()!=0)
         throw new IOException("请选用常规单卷 AI 原包，不支持分卷、带注释或索引过大的 ZIP。");
     }
     stream.Position=0;
     using(var zip=new ZipArchive(stream,ZipArchiveMode.Read)){
       var entries=zip.Entries.Where(e=>Regex.IsMatch(e.FullName.Replace('\\','/'),@"\A(?:[^/:]+/)?files/dinput8\.dll\z",RegexOptions.IgnoreCase)).ToList();
       if(entries.Count!=1)throw new IOException("需要唯一的 files/dinput8.dll。请检查是否选错压缩包或重复打包。");
       var entry=entries[0];
       if(entry.Length<=0||entry.Length>8*1024*1024)throw new IOException("包内 DLL 大小超出检查范围。");
       var bytes=new byte[(int)entry.Length];
       using(var data=entry.Open()){
         int pos=0;
         while(pos<bytes.Length){
           int n=data.Read(bytes,pos,bytes.Length-pos);
           if(n==0)throw new IOException("包内 DLL 数据不完整。");
           pos+=n;
         }
         if(data.ReadByte()!=-1)throw new IOException("包内 DLL 长度异常。");
       }
       string dll;
       using(var buf=new MemoryStream(bytes,false))dll=Store.Fingerprint(buf);
       string result=installedHash==null?"未读到单人 DLL，无法对照":dll==installedHash?"包内 DLL 与单人 DLL 一致":"包内 DLL 与单人 DLL 不同";
       return title+"  /  "+result+"。\n原包 SHA256 "+hash+"\n包内 DLL SHA256 "+dll+
         "\n仅作对照，未选择安装源或修改文件。单个 DLL 相同不能证明整包可信或适配。";
     }
   }
 }
}
}
