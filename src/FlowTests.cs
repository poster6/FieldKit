#if FIELDKIT_TEST
// FieldKit · 第一作者 GPT-6.3 Astra · 联合作者 开个玩啸（B 站）
// This assembly is never distributed. All UI actions run in a throw-away library.
// All confirmations return "No" except one restricted deployment in --resource-tests.
using System;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Threading;
using System.Windows.Threading;
namespace FieldKit {
sealed partial class SetupGuide {
 internal void Picture(string path){
   win.ShowInTaskbar=false;win.ShowActivated=false;win.WindowStartupLocation=WindowStartupLocation.Manual;
   win.Left=-5200;win.Top=-4100;win.Show();Capture(path);
   var choices=body.Children.OfType<Border>().Select(b=>b.Child).OfType<RadioButton>().ToArray();
   Assert(choices.Length==4&&choices.Count(x=>x.IsChecked==true)==1,"four setup routes and a single selected card");
   foreach(var button in choices){
     button.IsChecked=true;
     Assert(mode==Array.IndexOf(choices,button)&&choices.Count(x=>x.IsChecked==true)==1,"setup switch "+mode+" without committing");
   }
   win.Close();
 }
}
partial class App {
 BotPlan testPlan;
 string testConfirmation;
 string testDeploymentRoot;
 Exception testUiError;
 internal static void DeployFromHome(Store db,string root,string[] expected){
   Store.Regular(root);
   var parent=Directory.GetParent(AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\')).FullName;
   if(!preview||!Store.Same(Path.GetDirectoryName(root),parent)||!Path.GetFileName(root).StartsWith("FieldKit-QA-Issue1-")||
      !db.Fixture||!Store.Same(db.Game,root)||File.ReadAllText(Path.Combine(root,"bf1.exe"))!="QA only - Not an executable")
      throw new InvalidOperationException("Dedicated gamecheck.py staging tree required.");
   var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
   var ui=new App(db);ui.OpenHidden();
   Expect(ui.page==HomePage&&ui.lib.Active.Select(x=>x.File).SequenceEqual(expected),"home loaded project plan");
   Tap(ui.homeActions[0]);ui.Idle();Tap(ui.homeContinue);ui.Idle();
   Expect(ui.page==0&&ui.Rows.Items.Count>=expected.Length,"home routes to local project library");
   ui.testDeploymentRoot=root;
   var frame=new DispatcherFrame();
   var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(50)};
   timer.Tick+=(s,e)=>{if(!ui.deploying)frame.Continue=false;};
   // A direct RaiseEvent before the dispatcher loop has no UI synchronization
   // context. Deliver the click on the same queue WPF uses for real input.
   ui.w.Dispatcher.BeginInvoke(DispatcherPriority.Input,new Action(()=>{
     Expect(SynchronizationContext.Current is DispatcherSynchronizationContext,"real dispatcher context for asynchronous deployment");
     Tap(ui.Btn("Deploy"));timer.Start();
   }));
   try{Dispatcher.PushFrame(frame);}finally{timer.Stop();}
   ui.Idle();
   if(ui.testUiError!=null)throw new IOException("Deployment from UI failed",ui.testUiError);
   Expect(ui.testDeploymentRoot==null&&ui.testConfirmation.Contains(expected.Length+" 个包")&&
     ui.Text("Status").Text.StartsWith("已部署")&&ui.w.IsEnabled&&DeployPack.Matches(ui.lib),"WPF one-click project deployment verified in order");
   ui.NavigateTo(HomePage);ui.Idle();
   Expect(ui.homeStates[0].Contains("已部署")&&!File.Exists(SessionProfile.State),"home reflects deployment without using controller profile");
   ui.w.Close();
 }
 static void Expect(bool ok,string description){
   if(!ok)throw new InvalidOperationException(description);
   Console.Error.WriteLine("PASS "+description);
 }
 static void Deny(Action act,string description){
   try{act();}catch(IOException){Expect(true,description);return;}
   throw new InvalidOperationException("Unexpected success: "+description);
 }
 static void Tap(Button button){
   if(button==null||!button.IsEnabled)throw new InvalidOperationException("Button unavailable");
   button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
 }
 void Idle(){
   w.UpdateLayout();w.Dispatcher.Invoke(()=>{},DispatcherPriority.ApplicationIdle);w.UpdateLayout();
 }
 void OpenHidden(){
   w.WindowStartupLocation=WindowStartupLocation.Manual;w.ShowActivated=false;w.ShowInTaskbar=false;
   w.Left=-4700;w.Top=-2600;w.Width=1220;w.Height=850;w.Show();Idle();
 }
 void ReadOnDispatcher(bool afterGuide){
   var frame=new DispatcherFrame();
   var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(30)};
   timer.Tick+=(s,e)=>{if(!opening)frame.Continue=false;};
   w.Dispatcher.BeginInvoke(DispatcherPriority.Input,new Action(()=>{
     OpenLibrary(afterGuide);timer.Start();
   }));
   try{Dispatcher.PushFrame(frame);}finally{timer.Stop();}
   Idle();
   Expect(page==HomePage&&!busy&&!deploying&&!opening&&Btn("Diagnostics").IsEnabled&&
     !checkedOnline&&!checkedRecover&&testUiError==null,"read-only startup returns to home before optional actions");
 }
 void Picture(string folder,string name){
   Idle();
   FrameworkElement el=(FrameworkElement)w.Content;var m=el.LayoutTransform.Value;
   var bmp=new RenderTargetBitmap((int)(el.ActualWidth*m.M11),(int)(el.ActualHeight*m.M22),96,96,PixelFormats.Pbgra32);
   bmp.Render(el);
   var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(bmp));
   using(var file=File.Open(Path.Combine(folder,name+".png"),FileMode.CreateNew))enc.Save(file);
 }
 bool Fits(FrameworkElement x){
   if(x==null||!x.IsVisible||x.ActualWidth<10||x.ActualHeight<10)return false;
   var shell=(FrameworkElement)w.Content;
   var rect=x.TransformToAncestor(shell).TransformBounds(new Rect(x.RenderSize));
   return rect.Top>=-1&&rect.Left>=-1&&rect.Right<=shell.ActualWidth+1&&rect.Bottom<=shell.ActualHeight+1;
 }
 bool FitRow(IEnumerable<FrameworkElement> controls){
   double pos=-2;
   foreach(var x in controls){
     if(!Fits(x))return false;
     var r=x.TransformToAncestor((Visual)w.Content).TransformBounds(new Rect(x.RenderSize));
     if(pos>r.Left+1)return false;pos=r.Right;
   }
   return true;
 }
 void InspectHome(string root,bool compact,bool dark){
   string name=(dark?"front":"modern")+(compact?"-small":"");
   w.Width=compact?920:1220;w.Height=compact?580:850;
   SetPalette(dark);ThemeIndicator();NavigateTo(HomePage);PickHome(0,false);Idle();
   Expect(FitRow(new[]{Btn("Brand")}.Concat(navOrder.Select(i=>nav[i])).Concat(new[]{Btn("Diagnostics"),Btn("Guide")})),name+" header reachable with no overlap");
   Picture(root,name+"-home");
   var db=lib;string before=db.Spec(),hash=Store.Sha(db.Config);
   for(int i=0;i<3;i++){
     NavigateTo(HomePage);testConfirmation=null;
     Tap(homeActions[i]);Idle();
     Expect(page==HomePage&&homeChoice==i&&FitRow(homeActions)&&Fits(homeContinue)&&Fits(homeSteps),name+" card "+i+" only shows guidance and fits");
     Expect(!busy&&!deploying&&testConfirmation==null&&db.Spec()==before&&!db.Dirty&&Store.Sha(db.Config)==hash,name+" card "+i+" no effects");
     if(i>0&&!compact)Picture(root,name+"-route"+i);
     Tap(homeContinue);Idle();
     Expect(page==(i==0?0:i==1?4:PatchPage)&&pages.Count(g=>g.IsVisible)==1&&testConfirmation==null,name+" route "+i+" opens its own screen");
     if(i==0){
       Expect(FitRow(new[]{Btn("Undo"),Btn("Save"),Btn("Deploy")})&&Fits(Btn("Import"))&&Fits(Btn("TrashMod")),name+" local controls fit");
       Picture(root,name+"-mods");Tap(Btn("Deploy"));
       Expect(testConfirmation!=null&&testConfirmation.Contains("只生成资源")&&testConfirmation.Contains("3 个包")&&!deploying&&!Directory.Exists(Path.Combine(db.Game,"ModData")),name+" rejected deployment leaves no stage");
     }else{
       Expect(Fits(primaryBot)&&primaryBot.Content.ToString()=="选择 AI 原包",name+" no controller cannot start");
       testPlan.Source=@"D:\Games\BF1BOT-AI-Patch-v0.8.1-win-x64-development.zip";
       testPlan.Installed=true;testPlan.Ready=true;testPlan.SoloState="OK";
       testPlan.SoloDll=new Probe{Code="OK",Hash=BotKit.Alpha51.Ai,Detail=BotKit.Alpha51.Display};
       ShowBots();Idle();
       Expect(Fits(primaryBot),name+" primary action visible with ready fixture");
       Picture(root,name+(i==1?"-play":"-patch"));
       Tap(primaryBot);
       Expect(testConfirmation!=null&&testConfirmation.Contains(BotKit.MskNotice)&&(i==1?testConfirmation.Contains("通过作者控制台启动单人离线")&&testConfirmation.Contains("构建 3 个模组"):
         testConfirmation.Contains("仅打开 AI Patch")&&!testConfirmation.Contains("启动单人离线")&&!testConfirmation.Contains("构建 3 个模组"))&&
         !deploying&&botNotice.Text.Contains("已取消"),name+" reject "+i+" protects third-party boundary");
       testPlan.Kit=BotKit.Dev82;
       testPlan.Source=@"D:\Games\BF1BOT-AI-Patch-v0.8.2-win-x64-development.zip";
       testPlan.SoloDll=new Probe{Code="OK",Hash=BotKit.Dev82.Ai,Detail=BotKit.Dev82.Display};
       testConfirmation=null;ShowBots();Idle();
       Expect(Fits(primaryBot)&&!primaryBot.Content.ToString().Contains("下载"),name+" temporary 0.8.2 does not offer download "+i);
       Picture(root,name+(i==1?"-play82":"-patch82"));
       Tap(primaryBot);
       Expect(testConfirmation!=null&&testConfirmation.Contains(BotKit.DevNotice)&&testConfirmation.Contains(BotKit.MskNotice)&&testConfirmation.Contains(testPlan.Source)&&
          !testConfirmation.Contains("0.8.1")&&!testConfirmation.Contains("从作者 GitHub")&&
          (i==1?testConfirmation.Contains("启动单人离线"):testConfirmation.Contains("仅打开 AI Patch")&&!testConfirmation.Contains("启动单人离线"))&&
          !deploying&&botNotice.Text.Contains("已取消"),name+" temporary controller consent and safe cancellation "+i);
       if(i==1){
         testPlan.SoloDll=null;testPlan.SoloState="MISSING";testPlan.Ready=false;
         testConfirmation=null;ShowBots();Idle();Tap(primaryBot);
         Expect(testConfirmation!=null&&testConfirmation.Contains("准备独立服文件")&&testConfirmation.Contains(BotKit.DevNotice)&&
           !deploying&&botNotice.Text.Contains("已取消"),name+" 0.8.2 first setup discloses additional server files");
       }
       testPlan.Storage=new AlphaStorage{External=true,Root=db.Game};
       testConfirmation=null;ShowBots();Idle();
       Expect(Fits(primaryBot)&&primaryBot.Content.ToString()==(i==1?"去 AI Patch 页":"打开 AI Patch 控制台"),
         name+" external storage has no direct game action "+i);
       if(i==2){
         Tap(primaryBot);
         Expect(testConfirmation!=null&&testConfirmation.Contains(AlphaStorage.Notice)&&testConfirmation.Contains(BotKit.MskNotice)&&
           !testConfirmation.Contains("构建 3 个模组")&&!deploying&&botNotice.Text.Contains("已取消"),name+" external control panel consent");
       }
       var prior=lastPlan;
       testConfirmation=null;lastIncident=i==1?"SECURITY":"CRC";
       RunBots(prior,i==2,false);
       Expect(testConfirmation==null&&!deploying,name+" old action disabled during safety pause "+i);
       ClearHistory();ShowBots();Idle();
       Expect(Probe.Pause(lastIncident)&&lastPlan==null&&primaryBot==null,name+" paused view cannot scan or call a controller "+i);
       ClearHistory(true);
       testPlan=EmptyPlan(db);
     }
   }
   Expect(Store.Sha(db.Config)==hash&&db.Spec()==before&&!File.Exists(SessionProfile.State)&&!Directory.Exists(Path.Combine(db.Game,"ModData")),name+" zero launch/profile side effects");
   Page(0);var selection=db.Active.First();selection.On=false;Render();
   var changed=db.Spec();
   Tap(nav[3]);Idle();
   if(!compact)Picture(root,name+"-appearance");
   Tap(looks[dark?0:1]);Idle();Tap(nav[0]);Idle();
   Expect(front!=dark&&lib.Dirty&&lib.Spec()==changed&&lib==db&&Store.Sha(db.Config)==hash,name+" theme switch keeps pending choices");
   selection.On=true;Render();SetPalette(dark);ThemeIndicator();
   if(!compact)new SetupGuide(w,db.Game,LibraryHub.Live,dark).Picture(Path.Combine(root,name+"-guide.png"));
   Tap(nav[1]);Idle();Picture(root,name+"-discover");
   Expect(FitRow(new FrameworkElement[]{keyword,webButton,find})&&Fits(accept)&&Fits(getOnly),name+" discovery actions reachable");
   Busy(true);Idle();
   Expect(FitRow(new FrameworkElement[]{keyword,webButton,find,cancel})&&cancel.IsEnabled&&!Btn("Guide").IsEnabled&&!nav[0].IsEnabled,name+" in-progress search cannot switch libraries and can stop");
   Tap(cancel);Expect(stop.IsCancellationRequested,name+" stop received");Busy(false);
   Tap(nav[2]);Idle();Picture(root,name+"-ai");
   Expect(FitRow(providers)&&!busy&&Btn("Guide").IsEnabled,name+" connection modes remain accessible after search");
   if(compact){
     Mode("api",true);Idle();
     saveOnly.BringIntoView();Idle();
     Expect(FitRow(new[]{tryAi,saveOnly,applyAi}.OrderBy(x=>x.TranslatePoint(new Point(),w).X)),name+" API actions reachable by scrolling");
     Mode("basic",true);Idle();
     var minWidth=w.MinWidth;var minHeight=w.MinHeight;
     w.MinWidth=700;w.MinHeight=400;w.Width=760;w.Height=470;
     NavigateTo(HomePage);PickHome(1,false);Idle();
     Expect(FitRow(homeActions)&&Fits(homeContinue)&&Fits(Btn("Guide")),name+" reduced logical work area");
     Picture(root,name+"-scaled");w.MinWidth=minWidth;w.MinHeight=minHeight;
   }
 }
 static BotPlan EmptyPlan(Store db)=>new BotPlan{Game=db.Game,Kit=BotKit.Alpha51,SourceHint="",Saved=new BotLocation(),SoloState="MISSING"};
 static void TestActions(Store db){
   var state=EmptyPlan(db);
   Expect(NextOffline(state,true)==OfflineIntent.Locate&&NextOffline(state,false)==OfflineIntent.Locate,"missing ZIP is a file chooser only");
   state.Source="fixture.zip";
   Expect(NextOffline(state,true)==OfflineIntent.Open&&NextOffline(state,false)==OfflineIntent.Setup,"install path routes to controller page without running");
   state.Installed=true;
   Expect(NextOffline(state,true)==OfflineIntent.Open&&NextOffline(state,false)==OfflineIntent.Start,"controller always separate from game");
   state.Issue="incompatible";
   Expect(NextOffline(state,true)==OfflineIntent.Diagnose&&NextOffline(state,false)==OfflineIntent.Diagnose,"incompatible blocks both operations");
 }
 static int FlowTests(string root,string config){
   var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
   var sandbox=Directory.GetParent(AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\')).FullName;
   string game=Path.Combine(sandbox,"demo");
   if(!Store.Same(Path.GetFullPath(root),Path.Combine(sandbox,"ui"))||!Store.Same(Path.GetFullPath(config),Path.Combine(game,"test.json"))
     ||Directory.Exists(root)||File.ReadAllText(Path.Combine(game,"bf1.exe"))!="test fixture only")
     throw new IOException("A fresh tools/qa.py sandbox is required.");
   Store.Regular(root);Store.Regular(config);Directory.CreateDirectory(root);
   UserData.TestProfile=Path.Combine(root,"profile");
   var empty=FirstRun.Inspect();
   Expect(empty.Db==null&&!Directory.Exists(UserData.Local),"cold startup does not create a library");
   var ui=new App(null);ui.OpenHidden();ui.ReadOnDispatcher(false);
   Expect(ui.page==HomePage&&ui.lib==null,"first visit always home");
   Tap(ui.Btn("Diagnostics"));ui.Idle();
   Expect(ui.testConfirmation.Contains("暂时无法检查")&&ui.page==HomePage&&!Directory.Exists(UserData.Local),"unconfigured diagnosis explains missing library before guide");
   for(int i=0;i<3;i++){
     if(i==0)ui.Picture(root,"first-use");
     Tap(ui.homeActions[i]);ui.Idle();
     Expect(ui.Fits(ui.homeContinue)&&ui.homeContinue.Content.ToString().Contains("配置向导"),"unconfigured route "+i+" requires setup");
     var lead=(StackPanel)((Grid)ui.homeSteps.Child).Children[0];
     Expect(lead.Children.OfType<TextBlock>().Any(t=>t.Text.Contains(new[]{"Frosty","MSK","订阅"}[i])),"unconfigured route "+i+" gives distinct prerequisites");
     Tap(ui.homeContinue);
     Expect(ui.page==HomePage&&!Directory.Exists(UserData.Local),"no implicit setup or writes "+i);
   }
   ui.w.Close();
   TestLegacy(root,config);
   string active=LibraryHub.Live.Active(),originalHash=Store.Sha(active),indexHash=Store.Sha(LibraryHub.Live.Index);
   var resume=new App(null);resume.OpenHidden();resume.ReadOnDispatcher(false);
   Expect(resume.lib!=null&&resume.lib.Current=="副本"&&resume.lib.Active.Count()==2,"saved selection reopens through normal startup reader");
   resume.ReadOnDispatcher(true);
   Expect(resume.page==HomePage&&resume.lib.Current=="副本"&&Store.Sha(active)==originalHash&&Store.Sha(LibraryHub.Live.Index)==indexHash&&
     !File.Exists(SessionProfile.State),"return from setup preserves selected library, original settings and launch state");
   resume.w.Close();
   var db=new Store(config);db.Open();
   Expect(Store.Same(db.Game,game)&&db.Active.Count()==3&&db.Mods.Count==9,"known synthetic library loaded");
   TestActions(db);
   var player=new App(db);player.OpenHidden();
   player.Text("PathText").Text=@"D:\Games\Battlefield 1    ·    隔离测试示例";
   player.testPlan=EmptyPlan(player.lib);
   Expect(player.page==HomePage,"returning user home");
   foreach(bool night in new[]{false,true})foreach(bool small in new[]{false,true})player.InspectHome(root,small,night);
   player.TestConnections();player.TestDiagnosis(root,db);
   player.w.Close();
   return 0;
 }
}
}
#endif
