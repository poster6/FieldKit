// FieldKit · 第一作者 GPT-6.3 Astra  联合作者 开个玩啸（B 站）
using System;
using System.IO;
using System.Linq;
using System.Windows;
using Microsoft.Win32;
using System.Web.Script.Serialization;
namespace FieldKit {
static class FirstRun {
 public static string Local=>Path.Combine(UserData.Local,"FieldKit","standalone.json");
 public static string Legacy=>Path.Combine(UserData.Local,"Frosty","manager_config.json");
 public static void Check(string root){
   Store.Regular(root);
   foreach(string part in new[]{@"bf1.exe",@"Data\layout.toc",@"Patch\layout.toc",@"Patch\initfs_Win32"}){
     var file=Path.Combine(root,part); Store.Regular(file);
     if(!File.Exists(file)||new FileInfo(file).Length==0)throw new IOException("请先修复游戏，缺少或为空的文件 "+part);
   }
 }
 static string Detect()=>Locations.Detect();
 internal static void Create(string file,string game){
    Check(game);Store.Regular(file);
    var dir=Path.Combine(game,"MOD","FieldKit","Mods");Store.Regular(dir);
    Directory.CreateDirectory(dir);Directory.CreateDirectory(Path.GetDirectoryName(file));
    var doc=new {Games=new {bf1=new {GamePath=game,Options=new{SelectedPack="FieldKit"},Packs=new{FieldKit=""}}}};
    var tmp=file+"."+Guid.NewGuid().ToString("N");
    try{
     using(var w=new StreamWriter(new FileStream(tmp,FileMode.CreateNew,FileAccess.Write)))w.Write(new JavaScriptSerializer().Serialize(doc));
     if(File.Exists(file))File.Replace(tmp,file,tmp+".bak");else File.Move(tmp,file);
    }finally{if(File.Exists(tmp))File.Delete(tmp);}
 }
 // Startup is a read-only probe. Only the guide can adopt or create a library.
 internal sealed class LibraryState {
   internal Store Db;
   internal string Hint;
 }
 internal static LibraryState Inspect(Action<int,int> report=null){
   var hub=LibraryHub.Live;
   var result=new LibraryState();
   try{
     var db=new Store();db.Open(null,report);
     result.Db=db;
     try{Check(db.Game);}
     catch{result.Hint="游戏文件检查没有通过。点右上角「一键诊断」查看缺少哪一项。";return result;}
     if(Batch.Pending(db))result.Hint="发现未完成的安装。请到「本地模组 → 工具与备份」检查中断的安装。";
     else if(db.Active.Any(m=>m.Issue=="文件缺失或集合包")||(!db.Independent&&db.Mods.Count==0))
       result.Hint="原库里找不到部分模组。点「配置向导」定位存放 .fbmod 的文件夹。";
     else if(db.OriginalFrosty)result.Hint="Frosty 方案只读。到「本地模组」保存副本后再编辑文件。";
     else if(db.Independent&&db.LinkedDir==null&&!db.Packs.Values.Any(x=>!String.IsNullOrEmpty(x as string))&&File.Exists(hub.Legacy)){
       var source=LibraryHub.Source.Read(hub.Legacy);
       if(source.Packs.Keys.Any(k=>source.Enabled(k).Count>0))
         result.Hint="还发现了 Frosty 旧方案。需要找回原来勾选的模组时，请点「配置向导」。";
     }
   }catch(Exception ex){
     if(result.Db==null&&(File.Exists(hub.Index)||File.Exists(hub.Local)||File.Exists(hub.Legacy)))
       result.Hint="上次的游戏或模组库无法打开。原文件已保留，请用「配置向导」重新定位。"+ex.Message;
   }
   return result;
 }
}
}
