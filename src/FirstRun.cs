// FieldKit · 第一作者 GPT-6.3 Astra  联合作者 开个玩啸（B 站）
using System;
using System.IO;
using System.Linq;
using System.Windows;
using Microsoft.Win32;
using System.Web.Script.Serialization;
namespace FieldKit {
static class FirstRun {
 public static string Local=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"FieldKit","standalone.json");
 public static string Legacy=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Frosty","manager_config.json");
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
 internal static bool Guided;
 public static bool Ready(){
   var hub=LibraryHub.Live;
   Store original=null;string game=null;
   try{
     var db=new Store();db.Open();Check(db.Game);game=db.Game;original=db;
     if(db.LinkedDir!=null)return true;
     if(!db.Independent){
       if(db.Mods.Count==0||db.Active.Any(m=>m.Issue=="文件缺失或集合包"))throw new IOException("原库为空或有缺失文件。");
       return true;
     }
     if(db.Packs.Values.Any(x=>!String.IsNullOrEmpty(x as string))||!File.Exists(hub.Legacy))return true;
     var source=LibraryHub.Source.Read(hub.Legacy);
     if(!source.Packs.Keys.Any(k=>source.Enabled(k).Count>0))return true;
   }catch(Exception ex){
     if(original!=null&&original.Independent)return true;
     if(original==null&&(File.Exists(hub.Index)||File.Exists(hub.Local)||File.Exists(hub.Legacy))){
       MessageBox.Show("上次的配置未能完整打开。可以重新定位原库，配置文件会保留。\n\n"+ex.Message,"FieldKit · 检查路径");
     }
   }
   var guide=new SetupGuide(null,game,hub);
   if(!guide.Run())return original!=null;
   Guided=true;return true;
 }
}
}
