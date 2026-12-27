// FieldKit · 第一作者 GPT-6.3 Astra  联合作者 开个玩啸（B 站）
using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Diagnostics;
using Microsoft.Win32;
namespace FieldKit {
partial class App {
 string botZip,searchFolder;
 bool classic;
 int scanNumber;
 bool? botMods;
 TextBlock botNotice;
 static void Site(string url){Process.Start(new ProcessStartInfo(url){UseShellExecute=true});}
 void RememberBot(string path,bool zip,bool legacy,BotKit expected=null){
   string problem=null;
   try{BotLocation.Save(BotKit.Home,lib.Game,path,zip,expected);}
   catch(Exception e)when(Locations.Skip(e)){
     if(path==null||Probe.Pause(Probe.ErrorCode(e))){Error(e);return;}
     if(zip){
       try{if(expected==null||BotKit.Identify(path)!=expected){Error(e);return;}}
       catch(Exception changed)when(Locations.Skip(changed)){Error(changed);return;}
     }
     problem="未能保存位置，仅本次使用。请检查本机配置目录的访问权限。";
   }
   classic=legacy;
   botZip=problem!=null&&zip?path:null;
   searchFolder=problem!=null&&!zip?path:null;
   ShowBots(problem);
 }
 void ForgetBot()=>RememberBot(null,false,false);
 void PickKit(){
   var picker=new OpenFileDialog{Title="选择原始 BF1BOT AI Patch 压缩包",Filter="AI Patch |*.zip"};
   if(picker.ShowDialog(w)!=true)return;
   try{
   var kit=BotKit.Identify(picker.FileName);
   BotPlan.Inspect(lib.Game,BotKit.Home,picker.FileName,false,searchFolder);
   RememberBot(picker.FileName,true,kit==BotKit.Alpha4,kit);
   }catch(Exception ex){Error(ex);}
 }
 void PickSearch(){
   using(var dialog=new System.Windows.Forms.FolderBrowserDialog{Description="选择存放 AI 原包、控制台或 MSK 原包的文件夹。按游戏位置记在本机，最多向下五层。",ShowNewFolderButton=false}){
     if(dialog.ShowDialog()!=System.Windows.Forms.DialogResult.OK)return;
     RememberBot(dialog.SelectedPath,false,classic);
   }
 }
 void BotRow(StackPanel stack,string number,string title,string detail,string tag,bool good){
   var box=GridOf("43,*,A","A,A");box.Margin=new Thickness(0,14,0,0);
   var key=Label(number,15,"567269",true);key.FontFamily=new System.Windows.Media.FontFamily("Consolas");
   Add(box,key);Add(box,Label(title,15,"23473F",true),0,1);
   var pill=new Border{CornerRadius=new CornerRadius(10),Padding=new Thickness(11,3,11,3),
    Background=B(good?"E5F1EB":"F7F9F6"),Child=Label(tag,12,good?"206449":"904310",true)};
   Add(box,pill,0,2);
   var sub=Para(detail,13);Grid.SetColumnSpan(sub,2);Add(box,sub,1,1,3);
   stack.Children.Add(box);
 }
 async void ShowBots(string message=null){
   if(busy||deploying||lib==null||page!=4&&page!=PatchPage)return;
   lastPlan=null;primaryBot=null;int number=++scanNumber;
   bool panelView=page==PatchPage;
   var host=pages[panelView?PatchPage:4];host.Children.Clear();
   var frame=GridOf("*","A,*,A");frame.Margin=new Thickness(26,17,26,16);Add(host,frame);
   if(Probe.Pause(lastIncident)){
     var stop=new StackPanel();
     Add(stop,Label(lastIncident=="SECURITY"?"已暂停人机检查和启动":"遇到磁盘读取错误，已暂停检查",18,"904310",true));
     Add(stop,Para(Probe.Advice(lastIncident)),0,0,10);
     Add(stop,Para("核实后可在「一键诊断」中清除上次操作提示并重新检查。"),0,0,8);
     Add(stop,ActionBtn("一键诊断",Diagnostics,true),0,0,14);
     Add(frame,Card(stop,20));return;
   }
   var body=GridOf("*,16,354","A");
   var scroll=new ScrollViewer{Content=body,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,Margin=new Thickness(0,13,0,13)};
   Add(frame,scroll,1);
   var bar=GridOf("*,A","A");
   var heading=new StackPanel();
   Add(heading,Label(panelView?"AI Patch 控制台":"启动游戏  /  单人离线",22,"203F38",true));
   Add(heading,Label(panelView?"用作者工具导入 MSK，设置地图和人机。无需填写 AI 密钥。":"先检查组件，再选是否加载模组。确认后才会启动。",13,"567269"),0,0,4);
   Add(bar,heading);
   var scanActions=Horizontal();
   scanActions.Children.Add(ActionBtn("指定查找目录",PickSearch));
   var refresh=ActionBtn("重新检测",()=>ShowBots());refresh.Margin=new Thickness(8,0,0,0);
   scanActions.Children.Add(refresh);Add(bar,scanActions,0,1);Add(frame,bar);
   var left=new StackPanel();var right=new StackPanel();
   Add(body,Card(left,21));Add(body,Card(right,21),0,2);
   var lower=GridOf("*,A","A");var strip=Card(lower,16);Add(frame,strip,2);
   var pending=Para("正在检查游戏目录、MSK 和配套控制台。大目录需要多等一会儿…",14);left.Children.Add(pending);
   Add(right,Label("正在核对版本",16,"203F38",true));
   Add(right,Para("这里只读本地文件，不会下载或启动。",13),0,0,8);
   Add(lower,Para(message??"检测完成后，这里会显示下一步操作。"));
   BotPlan plan;
   try{
    var game=lib.Game;string pick=botZip,extra=searchFolder;bool legacy=classic;
#if FIELDKIT_TEST
    if(preview)game=Environment.GetEnvironmentVariable("FIELDKIT_TEST_GAME")??game;
    if(preview&&testPlan!=null)plan=testPlan;
    else
#endif
    plan=preview?BotPlan.Inspect(game,BotKit.Home,pick,legacy,extra):
       await Task.Run(()=>BotPlan.Inspect(game,BotKit.Home,pick,legacy,extra));
   }catch(Exception ex){
    if(number!=scanNumber)return;
    var stop=Incidents.Classify(ex);
    if(Probe.Pause(stop)){lastIncident=stop;ShowBots();return;}
    pending.Text="检查停在这里，未启动任何程序。\n"+ex.Message;
    right.Children.Clear();lower.Children.Clear();
    Add(right,Label("下一步",16,"203F38",true));
    Add(right,Para("如果刚移动过文件，可以重新指定位置。否则先打开诊断看游戏目录检查。"),0,0,7);
    Add(right,ActionBtn("重新选择 AI Patch 原包",PickKit),0,0,12);
    Add(right,ActionBtn("清除手动选择",ForgetBot),0,0,8);
    Add(lower,Para("请优先处理诊断中标出的文件。"));
    Add(lower,ActionBtn("一键诊断",Diagnostics,true),0,1);return;
   }
   if(number!=scanNumber||page!=(panelView?PatchPage:4))return;
   if(Probe.Pause(lastIncident)){ShowBots();return;}
   lastPlan=plan;
   var intent=NextOffline(plan,panelView);
   bool hasMods=!plan.External&&lib.Active.Any(),useMods=hasMods&&(botMods??true);
   left.Children.Clear();right.Children.Clear();lower.Children.Clear();
   Add(left,Label("安装检查",17,"203F38",true));
   BotRow(left,"01","战地 1   ·   Windows x64","已找到游戏程序、Data 和 Patch 的必要文件。","已定位",true);
   BotRow(left,"02","MSK Alpha "+plan.Kit.Msk,plan.RootIssue??(plan.Installed?"检测到匹配的组件和导航资源。":
     plan.Original!=null?"发现 0.5.1 ZIP，可在下方复制路径。请先核对来源和安全提示。":"基础人机组件需从作者获取。安装完成前不会提交启动请求。"),
     plan.RootIssue!=null?"需检查":plan.Installed?"已识别":"待导入",plan.Installed&&plan.RootIssue==null);
   bool either=plan.Source==null&&plan.Kit==BotKit.Alpha51&&plan.SoloDll?.Good!=true&&plan.Saved.Pin==null;
   BotRow(left,"03",either?"配套原包  /  AI Patch 0.8.1 或 0.8.2":"配套原包  /  "+plan.Kit.Display,plan.Source==null?plan.SourceHint+(plan.Available?"可从作者 GitHub 下载约 13 MB，校验后解压到本机。":
    either?"请选择 0.8.1 或指定的 0.8.2 开发版原始 ZIP，也可以指定解压目录。":plan.Kit.SourceHelp):
    (plan.Isolate?"原文件校验一致，将在确认后单独复制并复核，排除日志和缓存":Directory.Exists(plan.Source)?"已核对控制台目录":"已核对原始 ZIP")+"\n"+plan.Source,
    plan.Source==null?(plan.Limited?"未查完":plan.Available?"可下载":"待核验"):plan.Isolate?"待复核":"校验一致",plan.Source!=null&&!plan.Isolate);
   if(plan.Kit==BotKit.Dev82||either)Add(left,Para(BotKit.DevNotice,12,"904310"),0,0,6);
   if(plan.External)Add(left,Para(AlphaStorage.Notice,13,"904310"),0,0,6);
   BotRow(left,"04","单人环境","当前 AI  ·  "+PatchEvidence.Installed(plan.SoloDll,plan.SoloState)+"\n"+
     (plan.SoloIssue??(plan.External?"请到 0.8.2 控制台确认进度与开局设置。":plan.Ready?"启动将使用控制台中已保存的对局参数。":plan.Installed?"使用作者控制台部署单人环境，完成后再检查。":"导入 MSK 后返回这里，重新检测即可继续。")),plan.SoloIssue!=null?"需检查":plan.Ready?"已识别":plan.CanStart?"可部署":"待准备",plan.Ready);
   if(plan.SoloDll?.Code=="VERSION")Add(left,Para("点「一键诊断 → 比对 AI 原包」核对来源。选择原包不会替换已装 DLL，请勿手动覆盖或降级。",13,"904310"),0,0,7);
   if(plan.Saved.Any||botZip!=null||searchFolder!=null){
     var clear=ActionBtn("忘记位置",ForgetBot);
     clear.Margin=new Thickness(8,0,0,0);scanActions.Children.Add(clear);
     var info=plan.Saved.Notice??(searchFolder!=null||botZip!=null?"仅本次使用  "+(searchFolder??botZip):
       plan.Saved.Folder!=null?"已记住查找目录  "+plan.Saved.Folder:"已记住原始 ZIP，下次启动时重新校验。");
     Add(left,Para(info,12,plan.Saved.Notice==null?"567269":"904310"),0,0,8);
   }
   if(plan.Source==null)Add(left,Para("默认查找程序、游戏、MOD、缓存、下载和桌面。若另存到别处，请点「指定查找目录」。",12),0,0,8);
   var tools=new WrapPanel{Orientation=Orientation.Horizontal};Add(left,tools,0,0,14);
   if(plan.Available||plan.Issue!=null)tools.Children.Add(ActionBtn(plan.Available?"更换 AI 原包":"选择 AI 原包",PickKit));
   if(!plan.Installed&&plan.Issue==null&&!plan.External){
     var choose=ActionBtn(plan.Kit==BotKit.Alpha4?"切到 MSK 0.5.1":"使用 MSK 0.4 组合",()=>RememberBot(null,false,plan.Kit!=BotKit.Alpha4));
     choose.Margin=new Thickness(plan.Available?8:0,0,0,0);tools.Children.Add(choose);
   }
   if(plan.Original!=null&&!plan.Installed){
     var path=ActionBtn("复制 MSK 原包路径",()=>{Clipboard.SetText(plan.Original);botNotice.Text="已复制候选 ZIP 路径，核对来源后可粘贴进控制台的导入框。";});path.Margin=new Thickness(8,0,0,0);tools.Children.Add(path);
   }
   if(panelView){
     Add(right,Label("在控制台里可以做什么？",17,"203F38",true));
     Add(right,Para("第一次安装",14,"23473F",true),0,0,16);
     Add(right,Para("打开 AI Patch 后，到「高级与日志 → 原版离线模组导入」选择作者提供的 MSK 原包。"),0,0,5);
     Add(right,Para("想改对局设置",14,"23473F",true),0,0,14);
     Add(right,Para("在控制台里选择地图、模式和人数，保存后关闭控制台。回到这里点「重新检测」。"),0,0,5);
     Add(right,ActionBtn("去检查游戏启动条件  →",()=>NavigateTo(4)),0,0,14);
   }else{
   if(plan.External){
     Add(right,Label("本次请使用作者控制台",17,"203F38",true));
     Add(right,Para("在 AI Patch 页核对来源，再打开控制台。不要把用户目录里的进度搬回游戏盘。"),0,0,10);
   }else{
   Add(right,Label("本次使用的资源",17,"203F38",true));
   var mode=new CheckBox{IsChecked=useMods,IsEnabled=hasMods,Foreground=B("23473F"),FontSize=14,FontWeight=FontWeights.SemiBold,Content="加载当前勾选的 "+lib.Active.Count()+" 个模组"};
   var choice=Horizontal();choice.IsEnabled=hasMods;choice.Opacity=hasMods?1:0.65;
   choice.Children.Add(mode);var caption=Label(mode.Content.ToString(),14,"23473F",true);choice.Children.Add(caption);
   caption.Cursor=System.Windows.Input.Cursors.Hand;
   Add(right,choice,0,0,10);
   var explain=Para("");Add(right,explain,0,0,6);
   Action update=()=>{
    useMods=hasMods&&mode.IsChecked==true;
    explain.Text=useMods?(DeployPack.Matches(lib)?"复用上次部署的 FieldKit 资源。":"确认后会先按当前勾选部署资源，保留已保存的勾选和顺序。"):hasMods?"这次用原版游戏资源，不加载勾选的模组。":"这次用原版游戏资源。想加载模组，请先到「本地模组」勾选。";
    if(primaryBot!=null&&intent==OfflineIntent.Start)primaryBot.Content=LaunchLabel(plan,useMods);
   };
   update();mode.Click+=(s,e)=>{botMods=mode.IsChecked==true;update();};
   caption.MouseLeftButtonUp+=(s,e)=>{if(!hasMods)return;mode.IsChecked=mode.IsChecked!=true;botMods=mode.IsChecked==true;update();};
   Add(right,new Border{Background=B("DDE3D9"),Height=1},0,0,15);
   Add(right,Label(plan.Installed?"开始之前":"先安装基础人机组件",15,"23473F",true),0,0,14);
   Add(right,Para(plan.Installed?"退出游戏和旧控制台。启动时暂时切换资源，命令返回后恢复原设置。":
     "先从作者获取 MSK 和 AI Patch。在「AI Patch」页打开控制台，导入 MSK 原包后再回这里。"),0,0,7);
   Add(right,ActionBtn("查看 AI Patch 控制台  →",()=>NavigateTo(PatchPage)),0,0,13);
   }
   }
   var links=Horizontal();Add(right,links,0,0,13);
   links.Children.Add(ActionBtn("MSK 作者动态",()=>Site("https://space.bilibili.com/519603070/dynamic")));
   var ai=ActionBtn("AI 作者动态",()=>Site("https://space.bilibili.com/456388089/dynamic"));ai.Margin=new Thickness(8,0,0,0);links.Children.Add(ai);
   Add(right,Para("仅限离线使用。校验一致不代表安全，遇安全软件告警请停止并核实。",12,"904310"),0,0,14);
   string hint=intent==OfflineIntent.Diagnose?"检测到组件异常。请先看诊断总结，保留现有文件。":
     intent==OfflineIntent.Locate?"缺少配套 AI Patch。可选作者的原始 ZIP，或指定解压目录。":
     intent==OfflineIntent.Setup?(plan.External?"请通过 AI Patch 页打开 0.8.2 控制台。":"还没有配置基础人机组件。请先到 AI Patch 页完成安装。"):
     intent==OfflineIntent.Open?"只打开作者控制台，不会开局。确认前请核对来源。":
     plan.Ready?"启动条件已通过。请核对准备使用的资源，再确认开局。":"确认后由控制台准备单人环境，再启动离线游戏。";
   botNotice=Para(message??hint,13);botNotice.Margin=new Thickness(0,0,14,0);Add(lower,botNotice);
   primaryBot=ActionBtn(intent==OfflineIntent.Diagnose?"一键诊断":intent==OfflineIntent.Locate?"选择 AI 原包":
     intent==OfflineIntent.Setup?"去 AI Patch 页":intent==OfflineIntent.Open?
     (plan.Source==null?"下载并打开 AI Patch":"打开 AI Patch 控制台"):LaunchLabel(plan,useMods),
     ()=>{
      if(number!=scanNumber||busy||deploying)return;
      switch(intent){
        case OfflineIntent.Diagnose:Diagnostics();break;
        case OfflineIntent.Locate:PickKit();break;
        case OfflineIntent.Setup:NavigateTo(PatchPage);break;
        case OfflineIntent.Open:RunBots(plan,true,false);break;
        case OfflineIntent.Start:RunBots(plan,false,useMods);break;
      }
     },true);
   primaryBot.Height=40;Add(lower,primaryBot,0,1);
 }
 Button primaryBot;
 enum OfflineIntent { Diagnose, Locate, Setup, Open, Start }
 static OfflineIntent NextOffline(BotPlan plan,bool panel){
   if(plan.Issue!=null)return OfflineIntent.Diagnose;
   if(!plan.Available)return OfflineIntent.Locate;
   if(panel)return OfflineIntent.Open;
   return plan.CanStart?OfflineIntent.Start:OfflineIntent.Setup;
 }
 string LaunchLabel(BotPlan plan,bool mods){
   if(plan.Source==null)return "下载组件并启动";
   return !plan.Ready||mods&&!DeployPack.Matches(lib)?"部署并启动离线游戏":"启动离线游戏";
 }
 static bool GameWindow(){
   foreach(string name in new[]{"bf1","bf1_no_drm","BF1OFFLINE"}){
     bool visible=false;
     foreach(var process in Process.GetProcessesByName(name))
      using(process){try{visible|=process.MainWindowHandle!=IntPtr.Zero;}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}}
     if(visible)return true;
   }
   return false;
 }
 async Task WatchWindow(int id){
   for(int n=0;n<60;n++){
    await Task.Delay(1500);
    if(id!=scanNumber||page!=4||deploying||!w.IsLoaded)return;
    bool shown;
    try{shown=await Task.Run(()=>GameWindow());}catch{return;}
    if(id!=scanNumber||page!=4||deploying)return;
    if(shown){botNotice.Text="已检测到游戏窗口。对局与模组加载情况请在游戏内确认。";return;}
   }
   botNotice.Text="90 秒内未看到游戏窗口。请检查任务栏和控制台提示，先不要重复启动。";
 }
 async void RunBots(BotPlan plan,bool panel,bool mods){
   if(busy||deploying||Probe.Pause(lastIncident))return;
   if(plan==null||plan!=lastPlan||NextOffline(plan,panel)!=(panel?OfflineIntent.Open:OfflineIntent.Start)||
     page!=(panel?PatchPage:4)||panel&&mods)return;
   var note=botNotice;
   Action<string> progress=s=>w.Dispatcher.Invoke(()=>note.Text=s);
   string result=null;bool submitted=false;
   var phase=panel?FailureAt.Controller:FailureAt.Launch;
   try{
    lib.Guard();
    if(!panel&&mods){
     lib.Compare();
     if(!lib.Active.Any())throw new IOException("请重新选择模组。");
     Mod.ValidateSelection(lib.Active);
    }
    bool build=!panel&&mods&&!DeployPack.Matches(lib);
    if(build)DeployPack.CheckArchiveState(lib);
    var text=plan.Kit.Display+"   ·   MSK "+plan.Kit.Msk+"\n"+lib.Game+"\n\n"+
      (plan.Kit.SameBase(BotKit.Alpha51)?BotKit.MskNotice+"\n":"")+
      (plan.Kit==BotKit.Dev82?BotKit.DevNotice+" 校验一致仅表示与已知样本相同。\n":"")+
      (plan.External?AlphaStorage.Notice+"\n":"")+
      (plan.Source==null?"从作者 GitHub 获取补丁并校验。\n":"控制台来源  "+plan.Source+"\n")+
      (plan.Isolate?"将核验文件复制到独立缓存，不带入额外文件。\n":"")+
      (panel?"仅打开 AI Patch 控制台，不启动游戏。导入和安装由你在控制台确认。":
       (build?"构建 "+lib.Active.Count()+" 个模组到 ModData\\FieldKit。"+BuildTools.Consent+"\n":"")+
       (mods&&lib.Conflicts>0?"注意，存在 "+lib.Conflicts+" 对资源冲突。\n":"")+
       (plan.Ready?"":"运行作者部署命令，写入单人环境。"+(plan.Kit.SameBase(BotKit.Alpha51)?"该命令也会准备独立服文件，不开服。":"")+"\n")+
       "临时选择"+(mods?" FieldKit 方案":"原游戏资源")+"，通过作者控制台启动单人离线，命令返回后恢复原方案。")+
      "\n\n将运行第三方程序。请先退出游戏和旧控制台并备份存档。如果系统报毒或来源不明，请选否。确认继续？";
    if(!Confirm(text)){note.Text="已取消，未下载、部署或启动。";return;}
    deploying=true;w.IsEnabled=false;
    string selected=botZip,extra=searchFolder;bool old=classic;
    result=await Task.Run(async ()=>{
     var current=BotPlan.Inspect(lib.Game,BotKit.Home,selected,old,extra);plan.CheckSame(current);
     progress("正在准备并核验控制台…");
     var folder=await plan.Kit.Prepare(plan.Source,BotKit.Home,CancellationToken.None);
     if(build){
       phase=FailureAt.Deployment;
       DeployPack.Run(lib,progress);
       phase=FailureAt.StartAfterDeploy;
     }
     plan.CheckSame(BotPlan.Inspect(lib.Game,BotKit.Home,selected,old,extra),folder);
     return BotSession.Dispatch(lib,plan,folder,panel,mods,SessionProfile.State,BotSession.Call,progress);
    });
    if(build)ClearHistory();
    else if(!panel&&failedAt!=FailureAt.Build||panel&&failedAt==FailureAt.Controller){
      failedAt=lastBuild!=null?FailureAt.Build:FailureAt.None;lastIncident=lastBuild?.Code;
    }
    submitted=!panel;Maintenance.Log(lib,panel?"offline.console":"offline.request");Render(true);
   }catch(Exception ex){
     w.IsEnabled=true;Error(ex,phase);
     result=(ex is ArchiveFailure?"资源已切换，旧版归档失败。未启动游戏。":phase==FailureAt.StartAfterDeploy?"资源已部署，启动未确认。":panel?"未能确认控制台已打开。":"启动流程未完成。")+"请查看一键诊断。";
   }
   finally{w.IsEnabled=true;deploying=false;if(result!=null)ShowBots(result);}
   if(submitted&&result!=null&&result.StartsWith("控制台已接收"))await WatchWindow(scanNumber);
 }
}
}
