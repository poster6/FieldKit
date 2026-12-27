// FieldKit · 第一作者 GPT-6.3 Astra  联合作者 开个玩啸（B 站）
using System;
using System.Linq;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Threading;
using System.Threading.Tasks;
using System.Text;
using Microsoft.Win32;
namespace FieldKit {
partial class App {
 string lastIncident;
 BuildFailure lastBuild;
 FailureAt failedAt;
 void ClearHistory(bool reviewed=false){
   if(reviewed||!Probe.Pause(lastIncident))lastIncident=null;
   lastBuild=null;failedAt=FailureAt.None;
 }
 void RememberFailure(Exception ex,FailureAt origin,string code){
   if(Probe.Pause(lastIncident)&&!Probe.Pause(code))return;
   // A successful build stays successful even if a subsequent operation fails.
   if(ex is ArchiveFailure){
     lastBuild=null;failedAt=FailureAt.Archive;lastIncident=code;
   }else if(ex is BuildFailure failure){
     lastBuild=failure;failedAt=FailureAt.Build;lastIncident=code;
   }else if(origin!=FailureAt.None||code!="IO"){
     failedAt=origin;lastIncident=code;
     if(origin==FailureAt.SaveAfterDeploy||origin==FailureAt.StartAfterDeploy||origin==FailureAt.Deployment)
       lastBuild=null;
   }
 }
 void Diagnostics(){
   if(busy||deploying){MessageBox.Show(w,"请先完成当前操作，或停止查新。");return;}
   var win=new Window{Owner=w,Width=Math.Min(916,SystemParameters.WorkArea.Width-26),Height=Math.Min(770,SystemParameters.WorkArea.Height-36),
     Title="FieldKit  /  一键诊断",WindowStartupLocation=WindowStartupLocation.CenterOwner,
     MinWidth=650,MinHeight=440,Background=B("F2F3ED"),FontFamily=w.FontFamily,FontSize=14,UseLayoutRounding=true};
   foreach(object key in w.Resources.Keys)win.Resources[key]=w.Resources[key];
   var grid=GridOf("*","A,*,A");grid.Background=B("F2F3ED");win.Content=grid;
   var head=GridOf("*,A","A,A");head.Margin=new Thickness(22,16,22,13);
   Add(head,Label("一键诊断",22,"203F38",true));
   var status=Para("本地检查不上传文件，不更改游戏。");Add(head,status,1,0,3);Add(grid,head);
   var content=new StackPanel{Margin=new Thickness(22,0,22,6)};
   var scroll=new ScrollViewer{Content=content,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
   Add(grid,scroll,1);
   var footer=GridOf("*,A","A");footer.Margin=new Thickness(22,10,22,16);Add(grid,footer,2);
   var note=Para("报告不含完整路径、账号、配置内容或模组名称。",12);note.Margin=new Thickness(0,0,8,0);Add(footer,note);
   var row=Horizontal();Add(footer,row,0,1);
   var cts=new CancellationTokenSource();Checkup scan=null;
   bool working=false,closed=false,writing=false;
   StackPanel modSection=null,resourceSection=null;
   Action next=null;
   Button ButtonOn(Panel panel,string name,Action action,bool primary=false){
     var button=ActionBtn(name,()=>{try{action();}catch(Exception ex){MessageBox.Show(win,ex.Message,"FieldKit · 请核对");}},primary);
     button.Margin=new Thickness(0,0,8,6);panel.Children.Add(button);return button;
   }
   void Leave(Action action){next=action;win.Close();}
   void CopyReport(){if(scan!=null){Clipboard.SetText(scan.Report());note.Text="诊断摘要已复制。可直接粘贴给维护者。";}}
   var copy=ButtonOn(row,"复制摘要",CopyReport);
   var export=ButtonOn(row,"导出报告",()=>{
     if(scan==null)return;
     var dlg=new SaveFileDialog{FileName="FieldKit-诊断-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".txt",Filter="纯文本|*.txt"};
     if(dlg.ShowDialog(win)==true){
       LibraryHub.LocalOnly(dlg.FileName);
       using(var f=new FileStream(dlg.FileName,FileMode.CreateNew))using(var sw=new StreamWriter(f,new UTF8Encoding(true)))sw.Write(scan.Report());
       note.Text="诊断报告已保存。";
     }
   });
   ButtonOn(row,"关闭",()=>win.Close());
   CancellationTokenSource deep=null;
   var abort=ButtonOn(row,"停止检查",()=>deep?.Cancel());abort.Visibility=Visibility.Collapsed;
   Button refresh=null;refresh=ActionBtn("重新检查",()=>_=Load(),true);Add(head,refresh,0,1);
   StackPanel Section(string title,string caption=null){
     var s=new StackPanel();var b=Card(s,15);Add(content,b,0,0,9);
     Add(s,Label(title,16,"23473F",true));
     if(!string.IsNullOrEmpty(caption))Add(s,Para(caption),0,0,4);
     return s;
   }
   WrapPanel Actions(StackPanel section){var actions=new WrapPanel();Add(section,actions,0,0,10);return actions;}
   async Task Frosty(){
     if(working)return;
     var dialog=new OpenFileDialog{Title="选择未重压的寒霜 ZIP 或 FrostyModManager.exe（仅读取旁边的组件）",Filter="Frosty 组件来源|*.zip;FrostyModManager.exe|原始 ZIP|*.zip|原管理器|FrostyModManager.exe"};
     if(dialog.ShowDialog(win)!=true)return;
     string file=dialog.FileName;
     try{
       writing=true;Lock(true);note.Text="正在核对组件…";
       bool localization=lib.Active.Any(m=>m.NeedsLocalization);
       await Task.Run(()=>BuildTools.Remember(file,localization));
       note.Text="验证通过，已在本机记住位置。请保留源文件。";
     }catch(Exception ex){if(PauseCheck(ex))return;note.Text="未采用所选文件，之前的设置保留。";MessageBox.Show(win,ex.Message+"\n请使用 Frosty 1.0.6.3 完整原包，或选择含所需插件的原管理器。","FieldKit · 未通过校验");return;}
     finally{writing=false;Lock(false);}
     await Load();
   }
   bool PauseCheck(Exception ex){
     var code=Incidents.Classify(ex);
     if(!Probe.Pause(code))return false;
     lastIncident=code;
     if(!closed&&scan!=null){
       scan.Last=code;scan.Layout=null;scan.Steps.Insert(0,Probe.Advice(code));
       note.Text=Probe.Advice(code);content.Children.Clear();Draw();scroll.ScrollToTop();
     }
     return true;
   }
   async Task Backup(){
     if(working||MessageBox.Show(win,"请先退出游戏、独立服和控制台。仅备份单人目录中已有的 bf1stats_v2.bin 与已知配置，不含其他存档或游戏资源。配置可能含敏感信息，仅供本人保管，切勿分享。继续？","备份单人进度与配置",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
     try{
       lib.Guard();writing=true;Lock(true);
       string dir=Path.Combine(Path.GetDirectoryName(FirstRun.Local),"SoloBackups");
       Store.Regular(dir);Directory.CreateDirectory(dir);
       string dest=Path.Combine(dir,"Solo-"+DateTime.Now.ToString("yyyyMMdd-HHmmss-fff")+".zip");
       string solo=scan.Storage.ConfirmSolo(lib.Game);
       int n=await Task.Run(()=>SoloBackup.Create(solo,dest));
       note.Text="已备份 "+n+" 个文件。请检查备份范围，切勿分享此 ZIP。";Explore(dest,true);
     }catch(Exception ex){if(!PauseCheck(ex))MessageBox.Show(win,"请先核实备份状态。\n"+ex.Message,"FieldKit · 单人备份");}
     finally{writing=false;Lock(false);}
   }
   void Lock(bool value){
     working=value;refresh.IsEnabled=!value;content.IsEnabled=!value;copy.IsEnabled=export.IsEnabled=!value&&scan!=null;
   }
   async Task ReadDisk(TextBlock text){
     if(working||Probe.Pause(scan.Last)||MessageBox.Show(win,"只读检查 Data、Patch 和 Update 中的游戏资源，可能读取数十 GB，可中途停止。若磁盘已报告 CRC、异响或反复掉盘，请先停止使用并备份重要数据。检测不替代平台验证。继续？","游戏资源可读性",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
     try{
       Lock(true);abort.Visibility=Visibility.Visible;
       deep=CancellationTokenSource.CreateLinkedTokenSource(cts.Token);
       var token=deep.Token;string root=lib.Game;
       note.Text="正在逐个读取游戏资源，可随时停止。";scan.Deep=null;
       var result=await Task.Run(()=>GameFiles.ReadResources(root,token,line=>win.Dispatcher.Invoke(()=>note.Text=line)));
       if(closed)return;
       scan.Deep=result;text.Text=result.Detail;
       if(Probe.Pause(result.Code)){lastIncident=scan.Last=result.Code;}
       note.Text="检查结束，总结已更新。资源明细仅在本机显示。";content.Children.Clear();Draw();scroll.ScrollToTop();
     }catch(OperationCanceledException){if(!closed)note.Text="已停止，未修改游戏文件。";}
     catch(Exception e){if(!PauseCheck(e)&&!closed)note.Text="检查中止  "+Probe.Reason(Probe.ErrorCode(e));}
     finally{deep?.Dispose();deep=null;if(!closed){abort.Visibility=Visibility.Collapsed;Lock(false);}}
   }
   async Task ComparePatch(TextBlock text){
     if(working||Probe.Pause(scan.Last))return;
     var dlg=new OpenFileDialog{Title="选择 AI Patch 原始 ZIP，仅对照，不安装",Filter="AI 补丁 ZIP|*.zip"};
     if(dlg.ShowDialog(win)!=true)return;
     try{
       Lock(true);scan.CompareResult=null;text.Text="正在本机只读比对…";
       string file=dlg.FileName,solo=Path.Combine(scan.Storage.ConfirmSolo(lib.Game),"dinput8.dll"),hash=scan.InstalledHash;
       string result=await Task.Run(()=>{
         string info=PatchEvidence.CompareZip(file,hash);
         var now=Probe.Read(solo,digest:true);
         Probe.CheckPause(now.Code);
         if(now.Hash!=hash)throw new IOException("单人文件已变化，请重新检查后再比对。");
         return info;
       });
       if(closed)return;
       text.Text=scan.CompareResult=result;note.Text="比对结果已加入摘要，不含原包路径。";
     }catch(Exception ex){
       if(!closed){
         if(PauseCheck(ex))return;
         text.Text="未完成比对。"+(ex is InvalidDataException?"压缩包结构异常或已损坏，请核对原始 ZIP。":ex.Message);
         note.Text="本次未加入比对结果。";
       }
     }finally{if(!closed){Lock(false);text.BringIntoView();}}
   }
   async Task News(TextBlock text){
     if(working)return;
     try{
       Lock(true);text.Text="正在查阅作者公开发布信息…";
       var info=await VersionWatch.Check(scan.MSK,scan.AI,settings.WebCheck,cts.Token);
       if(!closed)text.Text=DateTime.Now.ToString("HH:mm")+"   /   只比较版本线索，不代表可以安装\n"+info;
     }catch(Exception){if(!closed)text.Text="未完成核对。保留本地组合，可从作者动态查看原文。";}
     finally{if(!closed)Lock(false);}
   }
   async Task SingleMod(){
     if(working||Probe.Pause(scan.Last))return;
     var picker=new OpenFileDialog{Title="只读检查一个模组，不导入或启用",Filter="战地 1 模组|*.fbmod",InitialDirectory=lib.Dir};
     if(picker.ShowDialog(win)!=true)return;
     string path=picker.FileName;
     try{
       Lock(true);note.Text="正在读取所选模组的索引与预览图…";
       var item=await Task.Run(()=>ModAudit.Inspect(path,0,cts.Token));
       if(closed)return;
       scan.Manual=item;
       if(Probe.Pause(item.Error)){lastIncident=scan.Last=item.Error;scan.Steps.Insert(0,Probe.Advice(item.Error));}
       content.Children.Clear();scroll.ScrollToTop();Draw();
       note.Text="手选包已加入摘要。重新检查会清除手选结果。";
     }catch(OperationCanceledException){}
     catch(Exception ex){if(!PauseCheck(ex)&&!closed)note.Text="手选包未加入摘要，请确认文件在本机且可读。";}
     finally{if(!closed)Lock(false);}
   }
   void DrawMods(){
     var panel=modSection=Section("模组检查   /   "+scan.ModStatus);
     if(scan.BuildTrace!=null)Add(panel,Para("上次构建失败  ·  "+scan.BuildHint+
       (scan.BuildFile==null?"":"\n当时处理的文件  "+scan.BuildFile)+
       (scan.OrderChanged?"\n启用项或顺序已变，当前编号可能不同。":"")+
       (scan.SamePackage==false?"\n同名包已更换，不能把旧报错归给当前文件。":""),13,"904310",true),0,0,6);
     void Detail(StackPanel target,ModAudit m){
       Add(target,Para(m.Number+"    "+m.LocalName,13,m.Warning?"904310":"23473F",true),0,0,9);
       Add(target,Para(m.Summary(true),12),0,0,2);
       if(m.Warning)Add(target,Para(m.Advice,13,"904310"),0,0,3);
     }
     int localized=scan.Mods.Sum(m=>m.Localized);
     if(localized>0)Add(panel,Para("本地化文本 "+localized+" 项 · "+(scan.Frost?.Localization==true&&scan.Frost.Path!=null?
       "FsLocalizationPlugin 已核验。游戏文本库需在部署时另行检查。":"请在「寒霜构建组件」中核验含 FsLocalizationPlugin 的完整原包。"),13),0,0,5);
     if(scan.Manual!=null)Detail(panel,scan.Manual);
     var ordered=scan.Mods.OrderByDescending(x=>x.Warning).ThenByDescending(x=>Store.Same(x.LocalName,scan.BuildFile)).ThenByDescending(x=>x.Localized>0).ToArray();
     int shown=ordered.Length==1?1:Math.Min(3,ordered.Count(x=>x.Warning||x.Localized>0||Store.Same(x.LocalName,scan.BuildFile)));
     foreach(var m in ordered.Take(shown))Detail(panel,m);
     if(ordered.Length>shown){
       var more=new StackPanel();
       var expand=new Expander{Header="查看其余 "+(ordered.Length-shown)+" 项（文件名仅本机可见）",Content=more,Foreground=B("39574F")};
       expand.Expanded+=(s,e)=>{if(more.Children.Count==0)foreach(var m in ordered.Skip(shown))Detail(more,m);};
       Add(panel,expand,0,0,8);
     }
     Add(panel,Para("按当前启用顺序编号。只读检查索引、预览图和处理器标记，未验证全部资源或游戏内效果。",12),0,0,8);
     if(!Probe.Pause(scan.Last))ButtonOn(Actions(panel),"另选 .fbmod 检查",()=>_=SingleMod());
   }
   void ClearPrevious(){
     if(scan.Last=="SECURITY"&&MessageBox.Show(win,"请先核实保护历史和文件来源，不要放行被拦截的文件。清除提示后重新检查本机文件？","重新检查",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
     if(scan.Last=="CRC"&&MessageBox.Show(win,"只有在确认磁盘正常后才继续。清除提示会重新读取本地文件，确定已准备好吗？","重新检查",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
     ClearHistory(true);_=Load();
   }
   void DrawSummary(){
     var d=Diagnosis.Explain(scan);
     var block=new StackPanel();
     var box=Card(block,18);
     box.BorderThickness=new Thickness(4,1,1,1);box.BorderBrush=B(d.Attention?"BA4D20":"0B695F");
     Add(content,box,0,0,4);
     var main=GridOf("*,A","A");Add(block,main);
     var headline=new StackPanel{VerticalAlignment=System.Windows.VerticalAlignment.Center};
     Add(headline,Label("诊断总结",13,d.Attention?"BA4D20":"0B695F",true));
     Add(headline,Para(d.Title,19,"123F39",true),0,0,3);Add(main,headline);
     var actions=Horizontal();Add(main,actions,0,1);
     switch(d.Link){
       case AdviceLink.Copy:ButtonOn(actions,"复制诊断摘要",CopyReport,true);break;
       case AdviceLink.Recheck:ButtonOn(actions,"重新检查",()=>_=Load(),true);break;
       case AdviceLink.Guide:ButtonOn(actions,"重新定位游戏",()=>Leave(Guide),true);break;
       case AdviceLink.Local:ButtonOn(actions,"查看本地模组",()=>Leave(()=>NavigateTo(0)),true);break;
       case AdviceLink.Startup:ButtonOn(actions,"检查启动条件",()=>Leave(()=>NavigateTo(4)),true);break;
       case AdviceLink.Patch:ButtonOn(actions,"查看 AI Patch",()=>Leave(()=>NavigateTo(PatchPage)),true);break;
       case AdviceLink.Resources:ButtonOn(actions,"查看游戏目录检查",()=>resourceSection?.BringIntoView(),true);break;
       case AdviceLink.Frosty:ButtonOn(actions,"选择 ZIP 或原管理器",()=>_=Frosty(),true);break;
       case AdviceLink.Details:ButtonOn(actions,"查看模组检查",()=>modSection?.BringIntoView(),true);break;
       case AdviceLink.Clear:ButtonOn(actions,"清除提示并复查",ClearPrevious,true);break;
     }
     Add(block,Para(d.Evidence,14),0,0,7);
     Add(block,Para("建议先做  ·  "+d.Next,14,"23473F",true),0,0,5);
   }
   void Draw(){
     status.Text=scan.ScanTime+"    ·    "+scan.Summary+"    ·    本地只读检查";
     DrawSummary();
     bool first=!Probe.Pause(scan.Last)&&(scan.BuildTrace!=null||scan.Manual!=null||scan.Mods.Any(m=>m.Warning));
     if(first)DrawMods();
     var todo=Section("版本与其他检查建议");
     Add(todo,Para(string.Join("\n",new[]{scan.Versions,scan.Expected,scan.Source,scan.CompareResult}.Where(x=>!string.IsNullOrEmpty(x)))),0,0,6);
     int i=0;
     foreach(string step in scan.Steps.Distinct())Add(todo,Para((++i)+"   "+step,13,"904310"),0,0,5);
     var ops=Actions(todo);
     if(!Probe.Pause(scan.Last)&&scan.HasSolo&&scan.Layout!=null){
       var compare=Para("",12);Add(todo,compare);
       ButtonOn(ops,"比对 AI 原包",()=>_=ComparePatch(compare),scan.Rows.Any(x=>x.Code=="VERSION"));
     }
     if(!Probe.Pause(scan.Last)){
     if(scan.HasSolo&&scan.Layout!=null)ButtonOn(ops,"备份单人进度与配置",()=>_=Backup());
     ButtonOn(ops,"重新定位",()=>Leave(Guide));
     ButtonOn(ops,"启动前检查",()=>Leave(()=>NavigateTo(4)));
     ButtonOn(ops,"AI Patch 控制台",()=>Leave(()=>NavigateTo(PatchPage)));
     if(!Probe.Pause(scan.Last)&&scan.CanLocate)
       ButtonOn(ops,"指定查找目录",()=>Leave(()=>{Page(4);PickSearch();}));
     }
     if(lastIncident!=null||lastBuild!=null)ButtonOn(ops,"清除上次操作提示",ClearPrevious);
     if(scan.Last=="CRC"||scan.Rows.Any(x=>x.Code=="CRC")){
       if(scan.Deep!=null)Add(todo,Para(scan.Deep.Detail,13,"904310"),0,0,6);
       ButtonOn(ops,"Steam 验证说明",()=>Site("https://help.steampowered.com/zh-cn/faqs/view/0C48-FCBD-DA71-93EB"));
       ButtonOn(ops,"EA 修复说明",()=>Site("https://help.ea.com/zh/articles/orders-and-rewards/ea-app-game-download-installation-loading-not-working/"));
     }
     if(scan.Last=="SECURITY"||scan.Rows.Any(x=>x.Code=="DENIED"||x.Code=="SECURITY"))ButtonOn(ops,"Windows 保护历史",()=>Site("windowsdefender://history/"));
     if(!first)DrawMods();
     if(scan.Layout!=null&&!Probe.Pause(scan.Last)){
       var layout=scan.Layout;
       var files=resourceSection=Section("游戏目录检查",layout.Summary);
       if(!layout.Different&&layout.Tools<=1)Add(files,Para(layout.Advice,12),0,0,3);
       var list=new StackPanel();
       string displayRoot=lib.Game;
#if FIELDKIT_TEST
       if(diagCapture!=null)displayRoot=@"D:\Games\Battlefield 1    （隔离测试示例）";
#endif
       Add(list,Para(displayRoot,12));
       foreach(string item in layout.Lines)Add(list,Para(item,12,item.Contains("需核对")?"904310":"39574F"),0,0,4);
       if(layout.Lines.Count==0)Add(list,Para("未在根目录发现常见的 BF1BOT 或 ModData 目录。"));
       Add(files,new Expander{Header="查看各目录及已识别版本（仅在本机显示）",Content=list,Foreground=B("39574F"),IsExpanded=layout.Different},0,0,7);
       var text=Para(scan.Deep?.Detail??"快速检查覆盖游戏入口与关键索引。可按需读取大型资源，发现读错时显示具体位置。",12);
       Add(files,text,0,0,6);
       var actions=Actions(files);
       ButtonOn(actions,"打开游戏目录",()=>Explore(lib.Game));
       ButtonOn(actions,"检查资源可读性",()=>_=ReadDisk(text));
       ButtonOn(actions,"版本与重装指引",()=>MessageBox.Show(win,
         "1. 先退出游戏、独立服和全部控制台。记录原来的 MSK 和 AI 版本。不同模式各有目录，请勿批量删除。\n\n"+
         "2. 先备份单人进度与配置。客户端、独立服和自定义存档请另外备份。确认已有备份可用。\n\n"+
         "3. 发现更新版、目录无法读取或安全软件告警时先停止。核对作者版本或联系作者，避免混装。\n\n"+
         "4. 仅在来源与版本确认、权限正常、组件缺失时，将匹配的 AI Patch 完整解压到新目录。按包内说明运行「一键安装.bat」，选择含 bf1.exe 的游戏根目录。完成后回此页重新检查。\n\n"+
         "5. 仍提示组件校验失败时请保留原文件，复制诊断摘要和首条错误给作者。不要盲目重装或替换 DLL。",
         "单人环境  /  先备份再处理"));
     }
     var details=Section("文件检查   /   "+scan.Problems+" 项需核对");
     void Line(StackPanel parent,Probe t){
       var g=GridOf("*,A","A");Add(g,Label(t.Name,13,"39574F"));
       var result=Label(t.Detail,13,t.Good?"206449":"904310",true);result.ToolTip=t.Hash==null?t.Code:"SHA-256  "+t.Hash;Add(g,result,0,1);Add(parent,g,0,0,6);
     }
     foreach(var t in scan.Rows.Where(x=>!x.Good||x.Hash!=null))Line(details,t);
     var more=scan.Rows.Where(x=>x.Good&&x.Hash==null).ToArray();
     if(more.Length>0){
       var items=new StackPanel();foreach(var t in more)Line(items,t);
       Add(details,new Expander{Header="其余 "+more.Length+" 项可读取",Content=items,Foreground=B("567269")},0,0,8);
     }
     if(scan.Layout==null||Probe.Pause(scan.Last))return;
     var tool=Section("寒霜构建组件   /   "+(scan.Frost?.Status??"已跳过"),(scan.Frost?.Warning??"")+BuildTools.Requirement);
     if(scan.Frost?.Path!=null)Add(tool,Para(scan.Frost.Path,12),0,0,4);
     var tools=Actions(tool);
     ButtonOn(tools,"选择 ZIP 或原管理器",()=>_=Frosty(),scan.Frost?.Path==null);
     ButtonOn(tools,"寒霜官方发布页",()=>Site("https://github.com/CadeEvs/FrostyToolsuite/releases/tag/v1.0.6.3"));
     var news=Section("作者更新   /   MSK 与 AI Patch",BotKit.Combinations+"更新线索不会自动覆盖已安装的组件。");
     if(!string.IsNullOrEmpty(scan.AuthorHint))Add(news,Para(scan.AuthorHint,13,"904310"),0,0,6);
     var resultText=Para("按需联网查询 GitHub 和 B 站，不上传诊断内容，不调用 AI。");Add(news,resultText,0,0,6);
     var buttons=Actions(news);ButtonOn(buttons,"检查作者更新",()=>_=News(resultText),true);
     ButtonOn(buttons,"MSK 动态",()=>Site(VersionWatch.Msk));ButtonOn(buttons,"AI 补丁动态",()=>Site(VersionWatch.Ai));
     ButtonOn(buttons,"FieldKit 发布页",()=>Site("https://github.com/poster6/FieldKit/releases"));
     Add(news,Para("仅限离线。校验一致不能证明安全，遇到防护告警请停止并核实。",12),0,0,3);
   }
   async Task Load(){
     if(working)return;
     try{
       Lock(true);content.Children.Clear();scroll.ScrollToTop();status.Text="检查文件读取、已知版本和本机寒霜组件…";
       string game=lib.Game,dir=lib.Dir,zip=botZip,extra=searchFolder,incident=lastIncident;
       bool legacy=classic,localization=lib.Active.Any(m=>m.NeedsLocalization);int total=lib.Mods.Count,count=lib.Active.Count(),invalid=lib.Mods.Count(m=>m.Issue!="");
       var files=lib.Active.Select(m=>m.File).ToArray();var failure=lastBuild;
       scan=null;note.Text="报告不含完整路径、账号、配置内容或模组名称。";
       var result=await Task.Run(()=>Checkup.Scan(game,dir,zip,legacy,extra,total,count,invalid,incident,localization));
       if(closed)return;
       result.Failure=failedAt;result.ConflictPairs=lib.Conflicts;
       status.Text=failure?.Digest!=null?"检查包结构，并核对上次出错包的内容。大包需要多等一会，可停止…":
         "正在检查 "+files.Length+" 个启用包的索引、预览图与处理器…";
       using(var phase=CancellationTokenSource.CreateLinkedTokenSource(cts.Token)){
         deep=phase;abort.Visibility=Visibility.Visible;
         try{await Task.Run(()=>result.InspectMods(dir,files,failure,phase.Token));}
         finally{deep=null;abort.Visibility=Visibility.Collapsed;}
       }
       if(closed)return;
       if(Probe.Pause(result.Last))lastIncident=result.Last;
       int blocked=lib.Active.Count(m=>m.Issue!=""),v4=lib.Active.Count(m=>m.Format==4&&m.Issue!="");
       result.Unreadable=blocked;
       if(!Probe.Pause(result.Last)&&blocked>0)result.Steps.Insert(0,"已启用的模组中有 "+blocked+" 个无法部署。"+(v4>0?"其中 "+v4+" 个 v4 单文件包未通过结构检查。":"")+"请在「本地模组 → 待检查」查看并取消勾选，无需删除文件。");
       scan=result;Draw();
#if FIELDKIT_TEST
       if(diagCapture!=null){Lock(false);CaptureCheck(win);}
#endif
     }catch(Exception e){
#if FIELDKIT_TEST
       if(diagCapture!=null)Console.Error.WriteLine(e);
#endif
       if(PauseCheck(e)){if(!closed)status.Text=Probe.Advice(lastIncident);return;}
       if(!closed){status.Text="检查未完成，可重试或重新定位。";Add(content,Para(e.Message));ButtonOn(content,"重新定位",()=>Leave(Guide));}}
     finally{
       if(!closed)Lock(false);
#if FIELDKIT_TEST
       if(diagCapture!=null&&!closed){Console.Error.WriteLine(status.Text);win.Close();}
#endif
     }
   }
#if FIELDKIT_TEST
   if(diagCapture!=null){
     win.ShowInTaskbar=false;win.ShowActivated=false;win.WindowStartupLocation=WindowStartupLocation.Manual;win.Left=-4400;win.Top=-2000;
   }
#endif
   win.Loaded+=(sender,args)=>_=Load();
   win.Closing+=(sender,args)=>{if(writing){args.Cancel=true;return;}closed=true;cts.Cancel();};
   win.ShowDialog();
   if(next!=null)next();else if(page==4||page==PatchPage)ShowBots();
 }
}
}
