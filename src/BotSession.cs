// FieldKit · 第一作者 GPT-6.3 Astra  联合作者 开个玩啸（B 站）
using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using Dict=System.Collections.Generic.Dictionary<string,object>;
namespace FieldKit {
sealed class BotPlan {
 public BotKit Kit; public string Source,Issue,Original,Game;
 public bool Installed,Ready;
 public bool Available=>Source!=null||Kit.Url!=null;
 public bool CanStart=>Installed&&Available&&Issue==null;
 public static string Digest(string path){
   Store.Regular(path);if(!File.Exists(path))return null;
   if(new FileInfo(path).Length>128*1024*1024)throw new IOException("组件大小异常，请核对文件。");
   return Store.Sha(path);
 }
 static bool Present(string root,string item,long min=1){
   var file=Path.Combine(root,item);Store.Regular(file);
   return File.Exists(file)&&new FileInfo(file).Length>=min;
 }
 public static BotPlan Inspect(string game,string home,string selected=null,bool classic=false){
   FirstRun.Check(game);
   var plan=new BotPlan{Game=game};
   var solo=Path.Combine(game,"BF1BOT_Alpha_Solo");
   string root=Digest(Path.Combine(game,"dinput8.dll"));
   var found=BotKit.All.FirstOrDefault(k=>k.Bot==root);
   var pick=selected==null?null:BotKit.Identify(selected);
   var mod=Path.Combine(game,"MOD","bf1_retail_bot");
   Store.Regular(mod);
   const string archive="BF1BOT_5161504_Alpha_v0.5.1.zip";
   foreach(string dir in new[]{mod,Path.Combine(game,"MOD"),AppDomain.CurrentDomain.BaseDirectory}){
     if(Present(dir,archive)){plan.Original=Path.Combine(dir,archive);break;}
   }
   if(found!=null&&pick!=null&&pick!=found)throw new IOException("所选控制台与本机 MSK 不配套，未更改任何组件。");
   plan.Kit=found??pick??(classic&&plan.Original==null?BotKit.Alpha4:BotKit.Alpha51);
   plan.Source=plan.Kit.Locate(game,home,selected);
   plan.Installed=found!=null;
   if(found==null){
    if(root!=null||Directory.Exists(solo)||Present(game,"navigation.bf1pack"))
     plan.Issue="发现其他版本或残留组件。请在原控制台核对版本，FieldKit 不会覆盖。";
    return plan;
   }
   if(!Present(game,"navigation.bf1pack",1024*1024)||!Present(game,"config.txt"))
     plan.Issue="MSK 资源或配置不完整，请从作者控制台检查安装。";
   else if(Directory.Exists(solo)){
     string bot=Digest(Path.Combine(solo,"bf1bot.dll")),ai=Digest(Path.Combine(solo,"dinput8.dll"));
     if(bot!=found.Bot||ai!=found.Ai||!Present(solo,"config.txt")||!Present(solo,"navigation.bf1pack",1024*1024))
       plan.Issue="已有单人目录与当前组合不符或不完整。请在原控制台修复，避免覆盖存档。";
     else plan.Ready=true;
   }
   return plan;
 }
 public void CheckSame(BotPlan next){
   if(Kit!=next.Kit||!Store.Same(Game,next.Game)||Installed!=next.Installed||Ready!=next.Ready||Issue!=next.Issue)
     throw new IOException("离线环境已改变，请刷新后重新确认。");
 }
}
// Expose only the user's selected scheme for the duration of the documented launch command.
sealed class SessionProfile:IDisposable {
 internal static string State=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"BF1BOT-AI-Patch","gui",".gui_state.json");
 readonly string file,backup,stamp;
 public SessionProfile(string path,string game,string profile){
   file=path;Store.Regular(path);Directory.CreateDirectory(Path.GetDirectoryName(path));
   if(profile!="none"&&profile!="custom:FieldKit")throw new IOException("启动方案不受支持。");
   bool had=File.Exists(path);var dict=new Dict();string original=null;
   if(had){
    if(new FileInfo(path).Length>1048576)throw new IOException("控制台记录过大，请在控制台检查。");
    original=Store.Sha(path);
    dict=Net.Json().Deserialize<Dict>(File.ReadAllText(path));
    if(dict==null)throw new IOException("无法读取控制台配置。");
    if(dict.ContainsKey("launch_profile")&&(dict["launch_profile"] as string)==profile)return;
   }
   dict["game_dir"]=game;dict["launch_profile"]=profile;
   string tmp=path+"."+Guid.NewGuid().ToString("N");
   try{
    using(var w=new StreamWriter(new FileStream(tmp,FileMode.CreateNew),new UTF8Encoding(false)))w.Write(Net.Json().Serialize(dict));
    stamp=Store.Sha(tmp);
    if(had){
     if(Store.Sha(path)!=original)throw new IOException("控制台配置刚刚发生变化，请关闭控制台后再试。");
     backup=tmp+".bak";File.Replace(tmp,path,backup);
    }else File.Move(tmp,path);
   }finally{if(File.Exists(tmp))File.Delete(tmp);}
 }
 public void Dispose(){
   if(stamp==null)return;
   Store.Regular(file);
   if(!File.Exists(file)||Store.Sha(file)!=stamp)throw new IOException("启动期间控制台记录被其他程序更改，已保留当前设置。"+(backup==null?"":"原始备份 "+backup));
   if(backup!=null){Store.Regular(backup);File.Replace(backup,file,null);}else File.Delete(file);
 }
}
static class BotSession {
 internal const string Panel="--app",Install="--prepare-alpha-solo",Launch="--launch-game";
 internal static ProcessStartInfo Command(string folder,string game,string operation){
   if(operation!=Panel&&operation!=Install&&operation!=Launch)throw new ArgumentException();
   string gui=Path.Combine(folder,"gui"),script=Path.Combine(gui,"server.py");
   var start=new ProcessStartInfo(Path.Combine(gui,"runtime","python.exe"),
      "-I -B -X utf8 \""+script+"\" --game-dir \""+game+"\" "+operation){
     UseShellExecute=false,WorkingDirectory=gui,CreateNoWindow=true
   };
   if(operation!=Panel){
    start.RedirectStandardOutput=start.RedirectStandardError=true;
    start.StandardOutputEncoding=start.StandardErrorEncoding=Encoding.UTF8;
   }
   return start;
 }
 internal static string Call(string folder,string game,string operation){
   using(var p=Process.Start(Command(folder,game,operation))){
     if(operation==Panel)return "已请求打开作者控制台。完成设置后，返回本页点「重新检测」。";
     var output=p.StandardOutput.ReadToEndAsync();var err=p.StandardError.ReadToEndAsync();
     p.WaitForExit();string text=output.GetAwaiter().GetResult().Trim(),error=err.GetAwaiter().GetResult().Trim();
     if(p.ExitCode!=0){
       var msg=error.Length>0?error:text;
       throw new IOException("控制台返回错误 "+p.ExitCode+"。请先核查安装与安全提示。\n"+msg.Substring(Math.Max(0,msg.Length-480)));
     }
     return text;
   }
 }
 internal static string Dispatch(Store db,BotPlan plan,string folder,bool panel,bool mods,string state,Func<string,string,string,string> call,Action<string> progress){
   db.Guard();plan.Kit.Verify(folder);
   if(panel)return call(folder,db.Game,Panel);
   if(!plan.CanStart)throw new IOException("离线环境尚未就绪。");
   using(db.Writer()){
    db.Guard();
    if(mods){
     if(!DeployPack.Matches(db))throw new IOException("FieldKit 资源与勾选不一致，请重新部署。");
     foreach(var m in db.Active){
       var path=Path.Combine(db.Dir,m.File);Store.Regular(path);
       if(!File.Exists(path)||Store.Sha(path)!=m.Digest)throw new IOException("模组在编辑期间发生变化，请先刷新本地模组列表。");
     }
    }
    if(!plan.Ready){
      progress("正在调用作者控制台准备单人环境，请等待完成…");
      call(folder,db.Game,Install);
      db.Guard();plan.Kit.Verify(folder);
      var after=BotPlan.Inspect(db.Game,Path.GetDirectoryName(folder));
      if(!after.CanStart||!after.Ready||after.Kit!=plan.Kit)throw new IOException("未核实到配套的单人环境，未启动。请回控制台查看。");
    }
    progress("正在向作者控制台提交单人启动请求…");
    string result;
    using(var temp=new SessionProfile(state,db.Game,mods?"custom:FieldKit":"none")){
      result=call(folder,db.Game,Launch);
    }
    if(mods&&result.IndexOf("FieldKit",StringComparison.OrdinalIgnoreCase)<0)
      return "控制台已返回，但未确认使用 FieldKit 方案。请检查游戏与控制台显示的资源方案。";
    return "控制台已接收启动请求。"+(mods?"方案为 FieldKit。":"使用原游戏资源。")+"请等待游戏窗口，尚未确认进入对局。";
   }
 }
}
}
