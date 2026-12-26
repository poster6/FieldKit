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
 void RememberBot(string path,bool zip,bool legacy){
   string problem=null;
   try{BotLocation.Save(BotKit.Home,lib.Game,path,zip);}
   catch(Exception e)when(Locations.Skip(e)){
     if(path==null){Error(e);return;}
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
   RememberBot(picker.FileName,true,kit==BotKit.Alpha4);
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
   int number=++scanNumber;
   var host=pages[4];host.Children.Clear();
   var body=GridOf("*,16,362","A,A,A");
   body.Margin=new Thickness(25,17,25,18);
   var scroll=new ScrollViewer{Content=body,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
   host.Children.Add(scroll);
   var bar=GridOf("*,A","A");Grid.SetColumnSpan(bar,3);
   Add(bar,Label("单人离线   /   快速开局",21,"203F38",true));
   var scanActions=Horizontal();
   scanActions.Children.Add(ActionBtn("指定查找目录",PickSearch));
   var refresh=ActionBtn("重新检测",()=>ShowBots());refresh.Margin=new Thickness(8,0,0,0);
   scanActions.Children.Add(refresh);Add(bar,scanActions,0,1);Add(body,bar);
   var left=new StackPanel();var right=new StackPanel();
   Add(body,Card(left,21),1,0,13);Add(body,Card(right,21),1,2,13);
   var lower=GridOf("*,A","A");var strip=Card(lower,16);Grid.SetColumnSpan(strip,3);Add(body,strip,2,0,13);
   var pending=Para("正在核对游戏、MSK 和控制台文件…",14);left.Children.Add(pending);
   BotPlan plan;
   try{
    var game=lib.Game;string pick=botZip,extra=searchFolder;bool legacy=classic;
#if FIELDKIT_TEST
    if(preview)game=Environment.GetEnvironmentVariable("FIELDKIT_TEST_GAME")??game;
#endif
    plan=preview?BotPlan.Inspect(game,BotKit.Home,pick,legacy,extra):
       await Task.Run(()=>BotPlan.Inspect(game,BotKit.Home,pick,legacy,extra));
   }catch(Exception ex){
    pending.Text="未能完成检查，请点右上角「一键诊断」。\n"+ex.Message;right.Children.Add(ActionBtn("重新选择 AI 包",PickKit));
    right.Children.Add(ActionBtn("清除手动选择",ForgetBot));return;
   }
   if(number!=scanNumber||page!=4)return;
   bool hasMods=lib.Active.Any(),useMods=hasMods&&(botMods??true);
   left.Children.Clear();
   Add(left,Label("安装检查",17,"203F38",true));
   BotRow(left,"01","战地 1   ·   Windows x64","已找到游戏程序、Data 和 Patch 的必要文件。","已定位",true);
   BotRow(left,"02","MSK Alpha "+plan.Kit.Msk,plan.RootIssue??(plan.Installed?"检测到匹配的组件和导航资源。":
     plan.Original!=null?"发现 0.5.1 ZIP，可在下方复制路径。请先核对来源和安全提示。":"基础人机组件需从作者获取。安装完成前不会提交启动请求。"),
     plan.RootIssue!=null?"需检查":plan.Installed?"已识别":"待导入",plan.Installed&&plan.RootIssue==null);
   BotRow(left,"03","配套原包  /  "+plan.Kit.Display,plan.Source==null?plan.SourceHint+(plan.Available?"可从作者 GitHub 下载约 13 MB，校验后解压到本机。":"请选择作者发布的 0.8.1 开发版 ZIP，公开版 0.7.9 适配另一组合。"):
    (plan.Isolate?"原文件校验一致，将在确认后单独复制并复核，排除日志和缓存":Directory.Exists(plan.Source)?"已核对控制台目录":"已核对原始 ZIP")+"\n"+plan.Source,
    plan.Source==null?(plan.Limited?"未查完":plan.Available?"可下载":"待核验"):plan.Isolate?"待复核":"校验一致",plan.Source!=null&&!plan.Isolate);
   BotRow(left,"04","单人环境","当前 AI  ·  "+PatchEvidence.Installed(plan.SoloDll,plan.SoloState)+"\n"+
     (plan.SoloIssue??(plan.Ready?"启动将使用控制台中已保存的对局参数。":plan.Installed?"使用作者控制台部署单人环境，完成后再检查。":"导入 MSK 后返回这里，重新检测即可继续。")),plan.SoloIssue!=null?"需检查":plan.Ready?"已识别":plan.CanStart?"可部署":"待准备",plan.Ready);
   if(plan.SoloDll?.Code=="VERSION")Add(left,Para("点「一键诊断 → 比对 AI 原包」核对来源。选择原包不会替换已装 DLL，请勿手动覆盖或降级。",13,"904310"),0,0,7);
   if(plan.Saved.Any||botZip!=null||searchFolder!=null){
     var clear=ActionBtn("忘记位置",ForgetBot);
     clear.Margin=new Thickness(8,0,0,0);scanActions.Children.Add(clear);
     var info=plan.Saved.Notice??(searchFolder!=null||botZip!=null?"仅本次使用  "+(searchFolder??botZip):
       plan.Saved.Folder!=null?"已记住查找目录  "+plan.Saved.Folder:"已记住原始 ZIP，下次启动时重新校验。");
     Add(left,Para(info,12,plan.Saved.Notice==null?"567269":"904310"),0,0,8);
   }
   if(plan.Source==null)Add(left,Para("已查找程序、游戏及 MOD、FieldKit 缓存、下载和桌面常用位置。可指定其他目录。",12),0,0,8);
   var tools=Horizontal();Add(left,tools,0,0,17);
   if(plan.Available||plan.Issue!=null)tools.Children.Add(ActionBtn(plan.Available?"更换 AI 包":"选择 AI 原包",PickKit));
   if(!plan.Installed&&plan.Issue==null){
     var choose=ActionBtn(plan.Kit==BotKit.Alpha4?"切到 MSK 0.5.1":"使用 MSK 0.4 组合",()=>RememberBot(null,false,plan.Kit!=BotKit.Alpha4));
     choose.Margin=new Thickness(plan.Available?8:0,0,0,0);tools.Children.Add(choose);
   }
   if(plan.Original!=null&&!plan.Installed){
     var path=ActionBtn("复制 MSK 原包路径",()=>{Clipboard.SetText(plan.Original);botNotice.Text="已复制候选 ZIP 路径，核对来源后可粘贴进控制台的导入框。";});path.Margin=new Thickness(8,0,0,0);tools.Children.Add(path);
   }
   Add(right,Label("本次启动",17,"203F38",true));
   var mode=new CheckBox{IsChecked=useMods,IsEnabled=hasMods,Foreground=B("23473F"),FontSize=14,FontWeight=FontWeights.SemiBold,Content="加载 FieldKit 方案   ·   "+lib.Active.Count()+" 个模组"};
   var choice=Horizontal();choice.IsEnabled=hasMods;choice.Opacity=hasMods?1:0.65;
   choice.Children.Add(mode);var caption=Label(mode.Content.ToString(),14,"23473F",true);choice.Children.Add(caption);
   caption.Cursor=System.Windows.Input.Cursors.Hand;
   Add(right,choice,0,0,10);
   var explain=Para("");Add(right,explain,0,0,6);
   Action update=()=>{
    useMods=mode.IsChecked==true;
    explain.Text=useMods?(DeployPack.Matches(lib)?"复用已部署资源。":"按当前勾选自动构建资源，不改写已保存方案。"):hasMods?"使用原游戏资源，无需 Frosty。":"当前使用原游戏资源。如需加载模组，请先在「本地模组」勾选。";
   };
   update();mode.Click+=(s,e)=>{botMods=mode.IsChecked==true;update();};
   caption.MouseLeftButtonUp+=(s,e)=>{mode.IsChecked=mode.IsChecked!=true;botMods=mode.IsChecked==true;update();};
   Add(right,new Border{Background=B("DDE3D9"),Height=1},0,0,15);
   Add(right,Label(plan.Installed?"开局前请确认":"第一次安装",15,"23473F",true),0,0,14);
   Add(right,Para(plan.Installed?"关闭游戏和旧控制台。单人启动会暂时切换资源方案，命令返回后恢复原设置。":
    "从作者取得配套 MSK。打开控制台，在「高级与日志 → 原版离线模组导入」选择原包，完成后关闭控制台并重新检测。"),0,0,7);
   var links=Horizontal();Add(right,links,0,0,13);
   links.Children.Add(ActionBtn("MSK 作者动态",()=>Site("https://space.bilibili.com/519603070/dynamic")));
   var ai=ActionBtn("AI 作者动态",()=>Site("https://space.bilibili.com/456388089/dynamic"));ai.Margin=new Thickness(8,0,0,0);links.Children.Add(ai);
   Add(right,Para("仅限离线使用。校验一致不代表安全，遇安全软件告警请停止并核实。",12,"904310"),0,0,14);
   botNotice=Para(message??(plan.Issue!=null?"点「一键诊断」查看处理步骤、备份进度并核对版本。不要覆盖原文件。":(!plan.Available?"需要匹配版本的 AI 控制台原包。":plan.CanStart?"准备就绪。启动前会列出将要执行的操作。":"先在作者控制台完成基础人机组件导入。")),13);
   botNotice.Margin=new Thickness(0,0,14,0);Add(lower,botNotice);
   var buttons=Horizontal();Add(lower,buttons,0,1);
   if(plan.Issue!=null){
     buttons.Children.Add(ActionBtn("一键诊断",Diagnostics,true));
     return;
   }
   if(plan.CanStart){
    var open=ActionBtn("参数控制台",()=>RunBots(plan,true,false));open.Margin=new Thickness(0,0,9,0);buttons.Children.Add(open);
   }
   string label=!plan.Available?"选择 AI 原包":!plan.CanStart?(plan.Source==null?"下载并打开控制台":"打开作者控制台"):plan.Ready?"启动单人离线":"部署并启动";
   buttons.Children.Add(ActionBtn(label,()=>{if(!plan.Available)PickKit();else RunBots(plan,!plan.CanStart,useMods);},true));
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
   if(busy||deploying)return;
   var note=botNotice;
   Action<string> progress=s=>w.Dispatcher.Invoke(()=>note.Text=s);
   string result=null;bool submitted=false;
   try{
    lib.Guard();
    if(!panel&&mods){
     lib.Compare();
     if(!lib.Active.Any())throw new IOException("请重新选择模组。");
     Mod.ValidateSelection(lib.Active);
    }
    bool build=!panel&&mods&&!DeployPack.Matches(lib);
    var text=plan.Kit.Display+"   ·   MSK "+plan.Kit.Msk+"\n"+lib.Game+"\n\n"+
      (plan.Source==null?"从作者 GitHub 获取补丁并校验。\n":"控制台来源  "+plan.Source+"\n")+
      (plan.Isolate?"将核验文件复制到独立缓存，不带入额外文件。\n":"")+
      (panel?"仅打开作者控制台，导入和安装由你在控制台确认。":
       (build?"构建 "+lib.Active.Count()+" 个模组到 ModData\\FieldKit。"+BuildTools.Consent+"\n":"")+
       (mods&&lib.Conflicts>0?"注意，存在 "+lib.Conflicts+" 对资源冲突。\n":"")+
       (plan.Ready?"":"运行作者部署命令，写入单人环境。"+(plan.Kit==BotKit.Alpha51?"该命令也会准备独立服文件，不开服。":"")+"\n")+
       "临时选择"+(mods?" FieldKit 方案":"原游戏资源")+"，通过作者控制台启动单人离线，命令返回后恢复原方案。")+
      "\n\n将运行第三方程序。请先退出游戏和旧控制台并备份存档。如果系统报毒或来源不明，请选否。确认继续？";
    if(!Confirm(text))return;
    deploying=true;w.IsEnabled=false;
    string selected=botZip,extra=searchFolder;bool old=classic;
    result=await Task.Run(async ()=>{
     var current=BotPlan.Inspect(lib.Game,BotKit.Home,selected,old,extra);plan.CheckSame(current);
     if(current.Source!=plan.Source)throw new IOException("控制台来源发生变化，请重新检测。");
     progress("正在准备并核验控制台…");
     var folder=await plan.Kit.Prepare(plan.Source,BotKit.Home,CancellationToken.None);
     if(build)DeployPack.Run(lib,progress);
     plan.CheckSame(BotPlan.Inspect(lib.Game,BotKit.Home,selected,old,extra));
     return BotSession.Dispatch(lib,plan,folder,panel,mods,SessionProfile.State,BotSession.Call,progress);
    });
    if(!panel)lastIncident=null;
    if(build)lastBuild=null;
    submitted=!panel;Maintenance.Log(lib,panel?"offline.console":"offline.request");Render(true);
   }catch(Exception ex){w.IsEnabled=true;Error(ex);result="操作未完成，请查看提示并重新检查。";}
   finally{w.IsEnabled=true;deploying=false;if(result!=null)ShowBots(result);}
   if(submitted&&result!=null&&result.StartsWith("控制台已接收"))await WatchWindow(scanNumber);
 }
}
}
