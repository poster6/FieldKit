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
 static string Detect(){
   for(var d=new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);d!=null;d=d.Parent)
     if(File.Exists(Path.Combine(d.FullName,"bf1.exe")))return d.FullName;
   foreach(var d in DriveInfo.GetDrives().Where(x=>x.DriveType==DriveType.Fixed))
    foreach(string path in new[]{@"SteamLibrary\steamapps\common",@"Program Files (x86)\Steam\steamapps\common",@"Program Files\EA Games",@"Program Files (x86)\Origin Games"}){
      string root=Path.Combine(d.Name,path,"Battlefield 1");
      if(File.Exists(Path.Combine(root,"bf1.exe")))return root;
    }
   return null;
 }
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
 public static bool Ready(){
   try{new Store().Open();return true;}catch{}
   string found=Detect();
   while(true){
    string game=found;found=null;
    if(game==null||MessageBox.Show("使用这里的战地 1 创建独立方案？\n\n"+game+"\n\n选择“否”可手动定位。不会安装或启动 Frosty 管理器。","FieldKit · 首次设置",MessageBoxButton.YesNo)!=MessageBoxResult.Yes){
      var dlg=new OpenFileDialog{Title="选择战地 1 目录里的 bf1.exe",Filter="战地 1 |bf1.exe"};
      if(dlg.ShowDialog()!=true)return false;
      if(!Store.Same(Path.GetFileName(dlg.FileName),"bf1.exe"))continue;
      game=Path.GetDirectoryName(dlg.FileName);
    }
    try{Create(Local,game);return true;}
    catch(Exception e){MessageBox.Show(e.Message,"FieldKit · 无法创建本地方案");}
   }
 }
}
}
