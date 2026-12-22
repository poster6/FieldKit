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
 public string RootIssue,SoloIssue,SourceHint;
 static string CheckFile(string path,string expected=null,long min=1){
   var file=Path.GetFileName(path);
   try{
     Store.Regular(path);
     if(!File.Exists(path))return "缺少 "+file;
     if(new FileInfo(path).Length<min)return file+" 为空或不完整";
     if(expected!=null){
       string actual=Digest(path);
       if(actual!=expected){
         foreach(var k in BotKit.All){
           if(actual==k.Bot)return file+" 检测到 MSK "+k.Msk+"，版本不匹配";
           if(actual==k.Ai)return file+" 检测到 AI Patch "+k.Version+"，版本不匹配";
         }
         return file+" 与已支持版本不符";
       }
     }
     return null;
   }catch(Exception e)when(Locations.Skip(e)){return file+" 无法读取或为链接";}
 }
 static string Issues(string prefix,params string[] checks){
   var list=checks.Where(s=>s!=null).ToArray();
   return list.Length==0?null:prefix+string.Join("，",list)+"。";
 }
 internal static string CheckSolo(string solo,BotKit kit){
   return Issues("BF1BOT_Alpha_Solo 内",CheckFile(Path.Combine(solo,"bf1bot.dll"),kit.Bot),
     CheckFile(Path.Combine(solo,"dinput8.dll"),kit.Ai),CheckFile(Path.Combine(solo,"config.txt")),
     CheckFile(Path.Combine(solo,"navigation.bf1pack"),null,1024*1024));
 }
 public static BotPlan Inspect(string game,string home,string selected=null,bool classic=false,string extra=null){
   FirstRun.Check(game);
   var plan=new BotPlan{Game=game};
   string solo=Path.Combine(game,"BF1BOT_Alpha_Solo"),dll=Path.Combine(game,"dinput8.dll");
   string root=null,local=null;
   try{root=Digest(dll);}catch(Exception e)when(Locations.Skip(e)){plan.RootIssue="游戏根目录 dinput8.dll 无法读取或为链接。";}
   bool hasSolo=Directory.Exists(solo);
   if(hasSolo)try{local=Digest(Path.Combine(solo,"bf1bot.dll"));}catch(Exception e)when(Locations.Skip(e)){}
   return Classify(plan,game,home,selected,classic,extra,root,local);
 }
 static BotPlan Classify(BotPlan plan,string game,string home,string selected,bool classic,string extra,string root,string local){
   var solo=Path.Combine(game,"BF1BOT_Alpha_Solo");
   bool hasSolo=Directory.Exists(solo);
   var found=BotKit.All.FirstOrDefault(k=>k.Bot==root);
   var hint=found??BotKit.All.FirstOrDefault(k=>k.Bot==local);
   var pick=selected==null?null:BotKit.Identify(selected);
   if(hint!=null&&pick!=null&&pick!=hint)throw new IOException("所选控制台与检测到的 MSK "+hint.Msk+" 不配套，未更改组件。");
   plan.Kit=hint??pick??(classic?BotKit.Alpha4:BotKit.Alpha51);
   var scan=Locations.Find(plan.Kit,game,home,selected,extra,found==null&&plan.Kit==BotKit.Alpha51);
   plan.Source=scan.Source;plan.Original=scan.Original;
   plan.SourceHint=(scan.Rejected?"发现未通过校验的候选文件。":"")+(scan.Other?"发现了另一版本的 AI 包。":"")+(scan.Limited?"部分位置未查完，可指定更小的文件夹。":"");
   plan.Installed=found!=null;
   if(found==null){
     if(root!=null)plan.RootIssue="游戏根目录 dinput8.dll 与支持的 MSK 版本不符。";
     else if(plan.RootIssue==null&&(hasSolo||File.Exists(Path.Combine(game,"navigation.bf1pack"))))
       plan.RootIssue="检测到既有组件，但游戏根目录缺少 MSK 的 dinput8.dll。请确认游戏位置。";
   }else plan.RootIssue=Issues("游戏根目录内",CheckFile(Path.Combine(game,"navigation.bf1pack"),null,1024*1024),CheckFile(Path.Combine(game,"config.txt")));
   if(hasSolo)plan.SoloIssue=CheckSolo(solo,plan.Kit);
   else if(File.Exists(solo))plan.SoloIssue="存在同名文件 BF1BOT_Alpha_Solo，无法创建单人目录。";
   plan.Issue=plan.RootIssue??plan.SoloIssue;
   plan.Ready=hasSolo&&plan.Installed&&plan.Issue==null;
   return plan;
 }

#if FIELDKIT_TEST
 internal static BotPlan Fixture(string game,string home,string selected){
   FirstRun.Check(game);
   if(File.ReadAllText(Path.Combine(game,"bf1.exe"))!="test")throw new IOException("fixture required");
   return Classify(new BotPlan{Game=game},game,home,selected,false,null,BotKit.Alpha51.Bot,null);
 }
#endif
 public void CheckSame(BotPlan next){
   if(Kit!=next.Kit||!Store.Same(Game,next.Game)||Installed!=next.Installed||Ready!=next.Ready||Issue!=next.Issue||SoloIssue!=next.SoloIssue)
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
    if(dict.ContainsKey("launch_profile")&&(dict["launch_profile"] as string)==profile&&dict.ContainsKey("game_dir")&&Store.Same(dict["game_dir"] as string,game))return;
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
