#if FIELDKIT_TEST
// FieldKit · 第一作者 GPT-6.3 Astra · 联合作者 开个玩啸（B 站）
// This assembly is never distributed. All UI actions run in a throw-away library.
// Confirmation prompts record their text and return "No", including the launch paths.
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
   win.Left=-5200;win.Top=-4100;win.Show();Capture(path);win.Close();
 }
}
partial class App {
 BotPlan testPlan;
 string testConfirmation;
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
       Expect(testConfirmation!=null&&(i==1?testConfirmation.Contains("通过作者控制台启动单人离线")&&testConfirmation.Contains("构建 3 个模组"):
         testConfirmation.Contains("仅打开 AI Patch")&&!testConfirmation.Contains("启动单人离线")&&!testConfirmation.Contains("构建 3 个模组"))&&
         !deploying&&botNotice.Text.Contains("已取消"),name+" reject "+i+" protects third-party boundary");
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
   if(!compact){
     new SetupGuide(w,db.Game,LibraryHub.Live,dark).Picture(Path.Combine(root,name+"-guide.png"));
     Tap(nav[1]);Idle();Picture(root,name+"-discover");
     Tap(nav[2]);Idle();Picture(root,name+"-ai");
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
   var ui=new App(null);ui.OpenHidden();
   Expect(ui.page==HomePage&&ui.lib==null,"first visit always home");
   for(int i=0;i<3;i++){
     if(i==0)ui.Picture(root,"first-use");
     Tap(ui.homeActions[i]);ui.Idle();
     Expect(ui.Fits(ui.homeContinue)&&ui.homeContinue.Content.ToString().Contains("配置向导"),"unconfigured route "+i+" requires setup");
     Tap(ui.homeContinue);
     Expect(ui.page==HomePage&&!Directory.Exists(UserData.Local),"no implicit setup or writes "+i);
   }
   ui.w.Close();
   TestLegacy(root,config);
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
