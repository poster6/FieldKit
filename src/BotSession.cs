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
 public bool Installed,Ready,Isolate;
 public BotLocation Saved;
 public bool Available=>Source!=null||Kit.Url!=null;
 internal AlphaStorage Storage;
 internal bool External=>Storage?.External==true;
 public bool CanStart=>Installed&&Available&&Issue==null&&!External;
 public string RootIssue,SoloIssue,SourceHint;
 internal Probe SoloDll;
 internal string SoloState;
 internal bool Limited,Rejected,Other;
 internal string SourceStatus=>Source!=null?(Isolate?"控制台待分离复核":Directory.Exists(Source)?"控制台已核验":"原包已核验"):
   (Rejected?"候选未通过校验":Other?"仅发现其他组合":Available?"可按需下载":"未找到配套原包或控制台")+(Limited?"（查找不完整）":"");
 static string CheckFile(string path,string expected=null,long min=1){
   var result=Probe.Read(path,expected,min);
   Probe.CheckPause(result.Code);
   return result.Problem;
 }
 static string Issues(string prefix,params string[] checks){
   var list=checks.Where(s=>s!=null).ToArray();
   return list.Length==0?null:prefix+string.Join("，",list)+"。";
 }
 internal static string CheckSolo(string solo,BotKit kit,Probe dll=null){
   return Issues("BF1BOT_Alpha_Solo 内",CheckFile(Path.Combine(solo,"bf1bot.dll"),kit.Bot),
     (dll??Probe.Read(Path.Combine(solo,"dinput8.dll"),kit.Ai)).Problem,CheckFile(Path.Combine(solo,"config.txt")),
     CheckFile(Path.Combine(solo,"navigation.bf1pack"),null,1024*1024));
 }
 public static BotPlan Inspect(string game,string home,string selected=null,bool classic=false,string extra=null){
   FirstRun.Check(game);
   var plan=new BotPlan{Game=game,Storage=AlphaStorage.Locate(game)};
   string solo=plan.Storage.Solo,dll=Path.Combine(game,"dinput8.dll");
   var file=Probe.Read(dll,digest:true);
   Probe.CheckPause(file.Code);
   if(!file.Good&&file.Code!="MISSING")plan.RootIssue="游戏根目录 "+file.Problem+"。";
   var root=file.Hash;
   var host=root==null&&plan.Storage.State=="OK"?Probe.Read(Path.Combine(solo,"bf1bot.dll"),digest:true):null;
   Probe.CheckPause(host?.Code);
   string local=host?.Hash;
   return Classify(plan,game,home,selected,classic,extra,root,local);
 }
 static BotPlan Classify(BotPlan plan,string game,string home,string selected,bool classic,string extra,string root,string local){
   var solo=plan.Storage.Solo;
   var state=plan.Storage.State;bool hasSolo=state=="OK";
   Probe.CheckPause(state);
   var found=BotKit.Base(root);
   var hint=found??BotKit.Base(local);
   if(hasSolo)plan.SoloDll=Probe.Read(Path.Combine(solo,"dinput8.dll"),digest:true);
   Probe.CheckPause(plan.SoloDll?.Code);
   var actual=BotKit.ByAI(plan.SoloDll?.Hash);
   var installed=actual!=null&&(hint==null||actual.SameBase(hint))?actual:null;
   plan.Saved=BotLocation.Load(home,game);
   string legacyCandidate=null;
   bool legacyFolder=selected==null&&extra==null&&plan.Saved.Folder!=null&&plan.Saved.Legacy;
   var savedPin=selected==null&&extra==null?plan.Saved.Pin:null;
   if(selected==null&&extra==null){
     extra=plan.Saved.Folder;
     if(extra!=null&&Probe.CheckedDirectory(extra)!="OK"){
       plan.Saved.Notice="上次指定的目录已移动或无法读取，已改查常用位置。";extra=null;
     }
     if(savedPin!=null&&((hint!=null&&!hint.SameBase(savedPin))||(installed!=null&&savedPin!=installed))){
       plan.Saved.Notice="记住的 "+savedPin.Display+" 与现有环境不配套，已跳过。";
       savedPin=null;extra=null;
     }else if(plan.Saved.Zip!=null){
       try{
         var saved=BotKit.Identify(plan.Saved.Zip);
         if(plan.External&&saved!=BotKit.Dev82)plan.Saved.Notice="exFAT 单人目录只与 0.8.2 配套，已跳过旧版 ZIP。";
         else if(savedPin!=null&&saved!=savedPin)plan.Saved.Notice="原位置的 ZIP 已换版本，仍只查找 "+savedPin.Display+"。请重新选择或忘记位置。";
         else if(plan.Saved.Legacy&&saved==BotKit.Dev82&&installed==null){
           legacyCandidate=plan.Saved.Zip;
           plan.Saved.Notice="旧版只记住了位置。该处现在是 0.8.2，已按普通候选查找，请核对本次来源。";
         }
         else if((hint==null||saved.SameBase(hint))&&(installed==null||saved==installed))selected=plan.Saved.Zip;
         else plan.Saved.Notice="保存的 ZIP 与当前的 MSK 或单人 AI 不配套，已跳过。";
       }catch(Exception e)when(Locations.CanSkipCandidate(e)){plan.Saved.Notice="保存的 ZIP 不可用或内容已变化，已改查常用位置。";}
     }
   }
   var pick=selected==null?null:BotKit.Identify(selected);
   if(hint!=null&&pick!=null&&!pick.SameBase(hint))throw new IOException("所选控制台与检测到的 MSK "+hint.Msk+" 不配套，未更改组件。");
   if(installed!=null&&pick!=null&&pick!=installed)
     throw new IOException("单人环境已安装 "+installed.Display+"。所选 "+pick.Display+" 不匹配。请选择同版原包。更换版本请先备份，再按作者说明更新，FK 不会替换 DLL。");
   var exact=installed??pick??savedPin;
   if(plan.External){
     if(pick!=null&&pick!=BotKit.Dev82)throw new IOException("在 exFAT 游戏盘上仅能核对指定的 0.8.2 开发版。请保留原包和进度。");
     if(savedPin!=null&&savedPin!=BotKit.Dev82)plan.Saved.Notice="exFAT 单人目录只与 0.8.2 配套，已跳过其他版本的位置。";
     exact=BotKit.Dev82;
   }
   plan.Kit=exact??hint??(classic?BotKit.Alpha4:BotKit.Alpha51);
   var fallback=exact==null&&plan.Kit==BotKit.Alpha51?BotKit.Dev82:null;
   var scan=Locations.Find(plan.Kit,game,home,selected,extra,found==null&&plan.Kit.SameBase(BotKit.Alpha51),fallback,legacyFolder);
   if(scan.Source==null&&fallback!=null&&legacyCandidate!=null&&BotKit.Identify(legacyCandidate)==fallback){
     scan.Found(fallback,legacyCandidate,false);scan.Finish();
   }
   plan.Kit=scan.Matched??plan.Kit;
   if(extra!=null&&plan.Saved.Pin!=null&&plan.Saved.Pin==plan.Kit&&
      !Store.Same(Locations.ControllerRoot(extra),scan.Source))
     plan.Saved.Notice="原位置未找到已核验的 "+plan.Kit.Display+"，已改查常用位置。";
   plan.Source=scan.Source;plan.Original=scan.Original;plan.Isolate=scan.Isolate;
   plan.Limited=scan.Limited;plan.Other=scan.Other;plan.Rejected=scan.Rejected;
   plan.SourceHint=(scan.Rejected?(scan.Reason??"发现不符合已核验版本的候选文件。"):"")+(scan.Other?"发现另一版本的 AI 包，不会混用。":"")+(scan.Limited?"部分位置未查完，可指定更小的文件夹。":"");
   plan.Installed=found!=null;
   if(found==null){
     if(root!=null)plan.RootIssue="游戏根目录 dinput8.dll 与支持的 MSK 版本不符。";
     else if(plan.RootIssue==null&&(hasSolo||File.Exists(Path.Combine(game,"navigation.bf1pack"))))
       plan.RootIssue="检测到既有组件，但游戏根目录缺少 MSK 的 dinput8.dll。请确认游戏位置。";
   }else plan.RootIssue=Issues("游戏根目录内",CheckFile(Path.Combine(game,"navigation.bf1pack"),null,1024*1024),CheckFile(Path.Combine(game,"config.txt")));
   plan.SoloState=state;
   if(plan.Storage.Issue!=null)plan.SoloIssue=plan.Storage.Issue;
   else if(plan.External&&hint!=null&&!hint.SameBase(BotKit.Dev82))plan.SoloIssue="exFAT 的 0.8.2 需要 MSK 0.5.1。请保留原进度，先核对版本。";
   else if(hasSolo){
     PatchEvidence.Classify(plan.SoloDll,plan.Kit,plan.External);
     plan.SoloIssue=CheckSolo(solo,plan.Kit,plan.SoloDll);
   }
   else if(state!="MISSING")plan.SoloIssue="BF1BOT_Alpha_Solo "+(state=="FILE"?"是同名文件":Probe.Reason(state))+"。";
   plan.Issue=plan.RootIssue??plan.SoloIssue;
   plan.Ready=hasSolo&&plan.Installed&&plan.Issue==null;
   return plan;
 }

#if FIELDKIT_TEST
 internal static BotPlan Fixture(string game,string home,string selected){
   FirstRun.Check(game);
   if(File.ReadAllText(Path.Combine(game,"bf1.exe"))!="test")throw new IOException("fixture required");
   return Classify(new BotPlan{Game=game,Storage=AlphaStorage.Locate(game)},game,home,selected,false,null,BotKit.Alpha51.Bot,null);
 }
#endif
 public void CheckSame(BotPlan next,string prepared=null){
   // Extracting the confirmed ZIP can make its own verified cache the new first hit.
   bool ownCache=prepared!=null&&!next.Isolate&&Store.Same(prepared,next.Source);
   if(!ownCache&&(Isolate!=next.Isolate||!Store.Same(Source,next.Source)))
     throw new IOException("控制台来源发生变化，请重新检测。");
   if(Kit!=next.Kit||!Store.Same(Game,next.Game)||Installed!=next.Installed||Ready!=next.Ready||Issue!=next.Issue||SoloIssue!=next.SoloIssue||
      External!=next.External||!Store.Same(Storage?.Root,next.Storage?.Root)||SoloDll?.Hash!=next.SoloDll?.Hash||SoloState!=next.SoloState)
     throw new IOException("离线环境已改变，请刷新后重新确认。");
 }
}
// Expose only the user's selected scheme for the duration of the documented launch command.
sealed class SessionProfile:IDisposable {
 internal static string State=>Path.Combine(UserData.Local,"BF1BOT-AI-Patch","gui",".gui_state.json");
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
   if(plan.Issue!=null||!plan.Available||!Store.Same(plan.Game,db.Game))throw new IOException("离线组件或游戏位置无法确认，未调用控制台。");
   var storage=AlphaStorage.Locate(db.Game);
   if(storage.Issue!=null||plan.External!=storage.External||storage.External&&
      (!panel||mods||plan.Kit!=BotKit.Dev82||!Store.Same(plan.Storage.Root,storage.Root)||storage.State!=plan.SoloState))
     throw new IOException("单人数据位置需要重新核对。exFAT 仅允许打开配套的 0.8.2 控制台。");
   if(storage.External&&plan.SoloState=="OK"){
     var current=Probe.Read(Path.Combine(storage.ConfirmSolo(db.Game),"dinput8.dll"),BotKit.Dev82.Ai);
     Probe.CheckPause(current.Code);
     if(!current.Good)throw new IOException("单人 AI 组件已变化，未打开 0.8.2 控制台。");
   }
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
