// FieldKit · 第一作者 GPT-6.3 Astra  联合作者 开个玩啸（B 站）
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using Dict=System.Collections.Generic.Dictionary<string,object>;
namespace FieldKit {
static class DeployPack {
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
 static void Validate(string dir,Store db){
   CheckAssets(dir,db);
   string json=Path.Combine(dir,"Patch","mods.json");Store.Regular(json);
   if(new FileInfo(json).Length>8000000)throw new InvalidDataException("资源清单异常。");
   var built=new JavaScriptSerializer(){MaxJsonLength=8000000}.Deserialize<List<Dict>>(File.ReadAllText(json));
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
 static void Swap(Store db,string stage,bool undo){
   string target=Target(db),old=Previous(db);
   db.Guard();CheckOwned(target);CheckOwned(old);
   string scratch=Path.Combine(db.Game,"ModData",".fk-old-"+Guid.NewGuid().ToString("N"));
   bool moved=Directory.Exists(target);
   if(moved)Directory.Move(target,scratch);
   try{Directory.Move(stage,target);}
   catch{if(moved)Directory.Move(scratch,target);throw;}
   if(moved){
    try{
     if(!undo&&Directory.Exists(old))Clean(old);
     Directory.Move(scratch,old);
    }catch{throw new IOException("新资源已部署。旧版归档未完成，请保留 "+scratch);}
   }
 }
 public static void Undo(Store db){
   using(db.Writer()){
    var old=Previous(db);if(!Owned(old))throw new IOException("没有可恢复的上一版部署。");
    CheckAssets(old,db);Swap(db,old,true);
   }
 }
 public static void Run(Store db,Action<string> status){
   using(db.Writer()){
    db.Guard();FirstRun.Check(db.Game);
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
