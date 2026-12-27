// FieldKit · 第一作者 GPT-6.3 Astra  联合作者 开个玩啸（B 站）
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using Dict=System.Collections.Generic.Dictionary<string,object>;
namespace FieldKit {
// The swap already happened. Retrying automatically could overwrite the only usable rollback.
sealed class ArchiveFailure : IOException {
 internal ArchiveFailure(string retained,Exception cause):base(
   "当前资源已切换，但旧资源未能归档。请先停止部署和回退，保留以下文件夹，并复制诊断摘要。\n"+retained,cause){}
}
static partial class DeployPack {
 const string Marker=".fieldkit-v1.txt";
 public static string Target(Store db)=>Path.Combine(db.Game,"ModData","FieldKit");
 static string Previous(Store db)=>Path.Combine(db.Game,"ModData",".fieldkit-previous");
 static string Record(Store db)=>"FieldKit-BF1/1\n"+string.Join("\n",db.Active.Select(m=>m.Digest+" "+m.File));
 static bool Owned(string dir){
   Store.Regular(dir);
   var file=Path.Combine(dir,Marker);Store.Regular(file);
   return File.Exists(file)&&new FileInfo(file).Length<4000000&&File.ReadLines(file).FirstOrDefault()=="FieldKit-BF1/1";
 }
 static void CheckAssets(string dir,Store db){
   foreach(var leaf in new[]{@"Data\layout.toc",@"Patch\layout.toc",@"Patch\initfs_Win32",@"Patch\mods.json"}){
     var file=Path.Combine(dir,leaf);
     if(!File.Exists(file)||new FileInfo(file).Length==0)throw new IOException("生成结果不完整 "+leaf);
   }
   if(Directory.Exists(Path.Combine(db.Game,"Update"))&&!Directory.Exists(Path.Combine(dir,"Update")))throw new IOException("缺少 Update 资源。");
 }
 static List<Dict> ReadManifest(string dir,Store db){
   CheckAssets(dir,db);
   string json=Path.Combine(dir,"Patch","mods.json");Store.Regular(json);
   if(new FileInfo(json).Length>8000000)throw new InvalidDataException("资源清单异常。");
   try{
     var result=new JavaScriptSerializer(){MaxJsonLength=8000000}.Deserialize<List<Dict>>(File.ReadAllText(json));
     if(result==null||result.Count==0||result.Any(r=>r==null||!r.ContainsKey("file_name")||!(r["file_name"] is string)||!r.ContainsKey("version")))
       throw new IOException("资源清单不完整。");
     return result;
   }catch(Exception ex)when(ex is ArgumentException||ex is InvalidOperationException||ex is FormatException){
     throw new IOException("资源清单无法解析，已保留现有资源。",ex);
   }
 }
 static void Validate(string dir,Store db){
   var built=ReadManifest(dir,db);
   var wanted=db.Active.ToArray();
   if(wanted.Length==0||wanted.Length!=built.Count)throw new IOException("模组数量不符。");
   for(int i=0;i<built.Count;i++)
    if(!Store.Same(built[i]["file_name"] as string,wanted[i].File)||Convert.ToString(built[i]["version"])!=wanted[i].Version)
     throw new IOException("生成的名称、顺序或版本不符。");
 }
 internal static bool Matches(Store db){
   try{
    string dir=Target(db);
    if(!Owned(dir)||File.ReadAllText(Path.Combine(dir,Marker))!=Record(db))return false;
    Validate(dir,db);return true;
   }catch{return false;}
 }
 // Never descend into Data / Update junctions. Never reset attributes on hard links.
 internal static void Clean(string dir){
   var info=new DirectoryInfo(dir);
   if((info.Attributes&FileAttributes.ReparsePoint)==0)
     foreach(var f in info.EnumerateFileSystemInfos()){
       if(f is DirectoryInfo)Clean(f.FullName);else f.Delete();
     }
   info.Delete(false);
 }
 static void CheckOwned(string dir){
   Store.Regular(dir);
   if(File.Exists(dir)||Directory.Exists(dir)&&!Owned(dir))throw new IOException("已有非本工具创建的同名内容，未覆盖。\n"+dir);
 }
 internal static bool PendingArchive(string md){
   Store.Regular(md);
   return Directory.Exists(md)&&Directory.EnumerateDirectories(md,".fk-old-*",SearchOption.TopDirectoryOnly)
     .Any(x=>System.Text.RegularExpressions.Regex.IsMatch(Path.GetFileName(x),@"^\.fk-old-[0-9a-f]{32}$",System.Text.RegularExpressions.RegexOptions.IgnoreCase));
 }
 internal static void CheckArchiveState(Store db){
   if(PendingArchive(Path.Combine(db.Game,"ModData")))
     throw new IOException("上一次资源切换可能中断。本次不会再部署或回退。请保留 ModData 下 .fk-old- 开头的文件夹，点「一键诊断」复制摘要。");
 }
 static void CheckUndoPair(Store db){
   var pair=new[]{Target(db),Previous(db)};
   for(int i=0;i<pair.Length;i++){
     string dir=pair[i],which=i==0?"当前":"上一版";
     if(!Owned(dir))throw new IOException("找不到能确认由 FieldKit 管理的"+which+"部署。没有切换资源。");
     var built=ReadManifest(dir,db);
     var recorded=File.ReadAllLines(Path.Combine(dir,Marker));
     if(recorded.Length!=built.Count+1)throw new IOException(which+"的模组清单数量不符。没有切换资源。");
     for(int j=0;j<built.Count;j++){
       string line=recorded[j+1];
       if(line.Length<=65||line[64]!=' '||!line.Take(64).All(Uri.IsHexDigit)||
          !Store.Same(line.Substring(65),built[j]["file_name"] as string))
         throw new IOException(which+"的部署记录和清单不一致。没有切换资源。");
     }
   }
 }
 static void Swap(Store db,string stage,bool undo){
   string target=Target(db),old=Previous(db);
   db.Guard();CheckArchiveState(db);CheckOwned(target);CheckOwned(old);
   if(undo)CheckUndoPair(db);
   string scratch=Path.Combine(db.Game,"ModData",".fk-old-"+Guid.NewGuid().ToString("N"));
   bool moved=Directory.Exists(target);
   if(moved)Directory.Move(target,scratch);
   try{Directory.Move(stage,target);}
   catch{if(moved)Directory.Move(scratch,target);throw;}
   if(moved){
    try{
     if(!undo&&Directory.Exists(old))Clean(old);
     Directory.Move(scratch,old);
    }catch(Exception ex){throw new ArchiveFailure(scratch,ex);}
   }
 }
 public static void Undo(Store db){
   using(db.Writer()){
    Swap(db,Previous(db),true);
   }
 }
 public static void Run(Store db,Action<string> status){
   using(db.Writer()){
    db.Guard();CheckArchiveState(db);FirstRun.Check(db.Game);
    if(!db.Active.Any())throw new IOException("请先启用模组。");
    Mod.ValidateSelection(db.Active);
    if(new DriveInfo(Path.GetPathRoot(db.Game)).DriveFormat!="NTFS")throw new IOException("游戏需要位于本机 NTFS 磁盘。");
    var md=Path.Combine(db.Game,"ModData");Store.Regular(md);
    CheckOwned(Target(db));CheckOwned(Previous(db));
    var locks=new List<FileStream>();var stage=Path.Combine(md,".fk-"+Guid.NewGuid().ToString("N"));
    try{
     foreach(var m in db.Active){
       var file=Path.Combine(db.Dir,m.File);Store.Regular(file);
       if(m.Issue!=""||m.Digest=="")throw new IOException(m.File+" "+m.Issue);
       var locked=File.OpenRead(file);locks.Add(locked);
       if(locked.Length!=m.Size||Store.Fingerprint(locked)!=m.Digest)throw new IOException("文件已变化，请刷新后重试。"+m.File);
     }
     Directory.CreateDirectory(md);
     var req=new[]{db.Game,db.Dir,stage}.Concat(db.Active.Select(x=>x.File)).ToArray();
     BuildTools.Run(req,status,db.Active.Any(m=>m.NeedsLocalization),db.Active.Select(m=>m.Digest).ToArray());
     status("正在核对生成结果和模组顺序…");
     Validate(stage,db);File.WriteAllText(Path.Combine(stage,Marker),Record(db));
     Swap(db,stage,false);
    }finally{
     foreach(var f in locks)f.Dispose();
     if(Directory.Exists(stage))try{Clean(stage);}catch{}
    }
   }
 }
}
}
