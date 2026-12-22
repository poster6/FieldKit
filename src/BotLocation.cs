// FieldKit · 第一作者 GPT-6.3 Astra  联合作者 开个玩啸（B 站）
using System;
using System.IO;
using System.Text;
namespace FieldKit {
// A hint scoped to the Windows profile and the selected game. Never a trust decision.
sealed class BotLocation {
 internal string Folder,Zip,Notice;
 internal bool Any=>Folder!=null||Zip!=null||Notice!=null;
 static string FileName(string home,string game){
   string key=Path.GetFullPath(game).TrimEnd('\\').ToUpperInvariant();
   using(var data=new MemoryStream(Encoding.UTF8.GetBytes(key)))
     return Path.Combine(home,"Locations",Store.Fingerprint(data)+".txt");
 }
 internal static BotLocation Load(string home,string game){
   try{
     var file=FileName(home,game);Store.Regular(file);
     if(!File.Exists(file))return new BotLocation();
     if(new FileInfo(file).Length>4096)throw new IOException();
     var parts=File.ReadAllLines(file,Encoding.UTF8);
     if(parts.Length!=2||parts[1].Length<3||parts[1].IndexOfAny(Path.GetInvalidPathChars())>=0)throw new IOException();
     string path=parts[1];
     LibraryHub.LocalOnly(path);
     if(parts[0]=="zip"&&Store.Same(Path.GetExtension(path),".zip"))return new BotLocation{Zip=path};
     if(parts[0]=="directory")return new BotLocation{Folder=path};
     throw new IOException();
   }catch(Exception e)when(Locations.Skip(e)){return new BotLocation{Notice="保存的位置不可用，已改查常用位置。"};}
 }
 internal static void Save(string home,string game,string path,bool zip){
   var file=FileName(home,game);Store.Regular(file);
   if(path==null){if(File.Exists(file))File.Delete(file);return;}
   LibraryHub.LocalOnly(path);
   path=Path.GetFullPath(path);
   if(zip)BotKit.Identify(path);
   else if(Probe.DirectoryState(path)!="OK")throw new IOException("请选择本机可访问的文件夹。");
   Directory.CreateDirectory(Path.GetDirectoryName(file));
   var temp=file+"."+Guid.NewGuid().ToString("N");
   try{
     using(var f=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
     using(var w=new StreamWriter(f,new UTF8Encoding(false))){
       w.WriteLine(zip?"zip":"directory");w.WriteLine(path);
     }
     if(File.Exists(file))File.Replace(temp,file,null);else File.Move(temp,file);
   }finally{if(File.Exists(temp))File.Delete(temp);}
 }
}
}
