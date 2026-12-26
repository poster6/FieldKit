// FieldKit · 第一作者 GPT-6.3 Astra  联合作者 开个玩啸（B 站）
// GPL-3.0. Build only. Receives the ordered list via a UTF-8 file in its private working directory.
using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Reflection;
using System.Threading;
using System.Runtime.InteropServices;
using System.Collections.Generic;
using Frosty.Core;
using Frosty.ModSupport;
using FrostySdk;
using FrostySdk.IO;
using FrostySdk.Interfaces;
using Microsoft.Win32.SafeHandles;

class FieldKitBuilder : ILogger {
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern bool CreateHardLink(string dst,string source,IntPtr reserved);
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern SafeFileHandle CreateFile(string path,uint access,uint share,IntPtr security,uint create,uint flags,IntPtr template);
 [DllImport("kernel32.dll",SetLastError=true)] static extern bool DeviceIoControl(SafeFileHandle file,uint code,byte[] data,int size,IntPtr output,int len,out int written,IntPtr overlap);
 static void Junction(string dest,string src){
   if(!Directory.Exists(src)||Directory.Exists(dest))throw new IOException("资源目录异常。");
   var target=Encoding.Unicode.GetBytes(@"\??\"+Path.GetFullPath(src));
   var display=Encoding.Unicode.GetBytes(Path.GetFullPath(src));
   Directory.CreateDirectory(dest);
   using(var h=CreateFile(dest,0x40000000,0,IntPtr.Zero,3,0x02200000,IntPtr.Zero))
   using(var buf=new MemoryStream())using(var w=new BinaryWriter(buf)){
    w.Write(0xA0000003u);w.Write((ushort)(12+target.Length+display.Length));w.Write((ushort)0);
    w.Write((ushort)0);w.Write((ushort)target.Length);w.Write((ushort)(target.Length+2));w.Write((ushort)display.Length);
    w.Write(target);w.Write((ushort)0);w.Write(display);w.Write((ushort)0);
    int written;
    if(h.IsInvalid||!DeviceIoControl(h,0x900A4,buf.ToArray(),(int)buf.Length,IntPtr.Zero,0,out written,IntPtr.Zero))
      throw new IOException("无法连接基础资源，请确认本地 NTFS 目录可写。错误 "+Marshal.GetLastWin32Error());
   }
 }
 static string stage;
 public static string Output(string path){
   string full=Path.GetFullPath(path);
   if(!String.Equals(full.TrimEnd('\\'),stage,StringComparison.OrdinalIgnoreCase))Below(stage,full);
   return full;
 }
 static string Below(string root,string path){
    string full=Path.GetFullPath(path), prefix=Path.GetFullPath(root).TrimEnd('\\')+"\\";
    if(!full.StartsWith(prefix,StringComparison.OrdinalIgnoreCase))throw new IOException("资源路径越界。");
    return full.Substring(prefix.Length);
 }
 public static string PatchDirectory(string output,string src,string folder){
   return Path.Combine(output,"patch",Below(Path.Combine(src,"patch"),folder));
 }
 public static void ReferenceFiles(string src,string output,IEnumerable<Tuple<string,string>> files){
    foreach(var pair in files){
      var dest=Path.GetFullPath(pair.Item2);var original=Path.GetFullPath(pair.Item1);
      var relative=Below(Path.Combine(output,"patch"),dest);
      var input=Below(src,original);
      if(!input.Equals("Patch\\"+relative,StringComparison.OrdinalIgnoreCase)&&!input.Equals("Data\\"+relative,StringComparison.OrdinalIgnoreCase))
        throw new IOException("非预期的资源路径 "+relative);
      switch(Path.GetExtension(dest).ToLowerInvariant()){
       case ".cas":
        if(!CreateHardLink(dest,original,IntPtr.Zero))throw new IOException("无法建立只读用途的 CAS 引用。请使用同一 NTFS 磁盘。错误 "+Marshal.GetLastWin32Error());
        break;
       case ".toc": case ".sb":File.Copy(original,dest,false);break;
       default:throw new IOException("不支持的资源扩展名。");
      }
    }
 }
 public void Log(string s,params object[] args){if(!s.StartsWith("progress:"))Console.WriteLine(s);}
 public void LogError(string s,params object[] args){Console.Error.WriteLine(s);}
 public void LogWarning(string s,params object[] args){Log(s,args);}
 internal static string Phase="INIT";
 internal static int ModNumber;
 internal static string Step="START";
 internal sealed class HandlerRequired:Exception {}
 internal static string Detail(Exception e){
   for(;e!=null;e=e.InnerException){
     if(e is LocalizationError loc)return loc.Code;
     if(e is HandlerRequired)return "HANDLER";
     if(e is OutOfMemoryException)return "MEMORY";
     if(e is EndOfStreamException)return "EOF";
     if(e is InvalidDataException)return "INVALID";
     if(e is FileFormatException)return "FORMAT";
     if(e is NotSupportedException)return "UNSUPPORTED";
     if(e is FormatException)return "FORMAT";
     if(e is KeyNotFoundException)return "KEY";
     if(e is NullReferenceException)return "NULL";
     if(e is OverflowException)return "OVERFLOW";
     if(e is ArgumentException)return "ARG";
   }
   return "OTHER";
 }
 internal static string Failure(Exception e){
   for(;e!=null;e=e.InnerException){
     if(e is UnauthorizedAccessException)return "DENIED";
     if((e.HResult & 0xffff0000L)==0x80070000L)switch(e.HResult & 65535){
       case 5:return "DENIED";
       case 23:return "CRC";
       case 32:case 33:return "LOCK";
       case 39:case 112:return "SPACE";
     }
   }
   return "IO";
 }
 [STAThread]static int Main(){
  try{
   Console.OutputEncoding=new UTF8Encoding(false);
   var p=File.ReadAllLines("request.txt",Encoding.UTF8);
   string game=Path.GetFullPath(p[0]),root=Path.GetFullPath(p[1]),dest=Path.GetFullPath(p[2]);
   stage=dest;
   var files=p.Skip(3).ToArray();
   if(!System.Text.RegularExpressions.Regex.IsMatch(Path.GetFileName(dest),@"^\.fk-[0-9a-f]{32}$")||Directory.Exists(dest)||files.Length==0)throw new InvalidDataException("构建参数无效");
   foreach(var name in files)if(Path.GetFileName(name)!=name||name.Contains(":")||!name.EndsWith(".fbmod",StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("模组路径无效");
   AppDomain.CurrentDomain.AssemblyResolve+=(s,e)=>e.Name.Split(',')[0]=="EbxClasses"?Assembly.LoadFrom(Path.GetFullPath("Profiles/BF1SDK.dll")):null;
   var log=new FieldKitBuilder();App.Logger=log;
   TypeLibrary.Initialize(false);ProfilesLibrary.Initialize(new Profile[0]);
   if(!ProfilesLibrary.Initialize("bf1"))throw new InvalidDataException("缺少 BF1 支持。");
   TypeLibrary.Initialize();
   var fs=new FileSystem(game);
   foreach(var s in ProfilesLibrary.Sources)fs.AddSource(s.Path,s.SubDirs);
   fs.Initialize();
   int result=new FrostyModExecutor().Run(fs,CancellationToken.None,log,root,dest,"",files);
   if(result!=0)throw new IOException("资源生成失败");
   foreach(string leaf in new[]{"Data","Update"}){
     string from=Path.Combine(game,leaf);
     if(leaf=="Data"||Directory.Exists(from))Junction(Path.Combine(dest,leaf),from);
   }
   return 0;
  }catch(Exception e){
   Console.Error.WriteLine("FK_IO "+Failure(e)+" "+Phase+" "+ModNumber+" "+Step+" "+Detail(e));
   return 1;
  }
 }
}
