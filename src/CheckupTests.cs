#if FIELDKIT_TEST
using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
namespace FieldKit {
partial class App {
 string diagCapture;
 bool diagPainted;
 void CaptureCheck(Window win){
   win.UpdateLayout();
   var canvas=(FrameworkElement)win.Content;
   var bmp=new RenderTargetBitmap((int)canvas.ActualWidth,(int)canvas.ActualHeight,96,96,PixelFormats.Pbgra32);
   bmp.Render(canvas);
   var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bmp));
   using(var fs=new FileStream(diagCapture,FileMode.CreateNew))png.Save(fs);
   diagPainted=true;win.Close();
 }
 internal static int CheckTests(string root,string pinned,string config){
   void Test(bool value,string title){
     if(!value)throw new Exception("FAIL "+title);
     Console.Error.WriteLine("PASS "+title);
   }
   if(Directory.Exists(root))throw new IOException("New test directory required");
   var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
   var db=new Store(config);db.Open();
   if(File.ReadAllText(Path.Combine(db.Game,"bf1.exe")).Trim()!="test fixture only")throw new IOException("Expected a fixture");
   Directory.CreateDirectory(root);
   var game=Path.Combine(root,"中文 夹具");Directory.CreateDirectory(game);
   foreach(var rel in new[]{"bf1.exe",@"Patch\layout.toc",@"Data\layout.toc",@"Patch\initfs_Win32"}){
     string path=Path.Combine(game,rel);Directory.CreateDirectory(Path.GetDirectoryName(path));File.WriteAllText(path,"test fixture only");
   }
   var solo=Path.Combine(game,"BF1BOT_Alpha_Solo");Directory.CreateDirectory(solo);
   var dll=Path.Combine(solo,"bf1bot.dll");
   Test(Probe.Read(dll).Code=="MISSING","missing file");
   Directory.CreateDirectory(dll);Test(Probe.Read(dll).Code=="FOLDER","same-name folder");Directory.Delete(dll);
   File.WriteAllText(dll,"");Test(Probe.Read(dll).Code=="SHORT","empty file");
   File.WriteAllText(dll,"fake");Test(Probe.Read(dll,"fake").Code=="VERSION","mismatch");
   Test(Probe.Read(dll,Store.Sha(dll)).Good,"hash accepted");
   using(var locked=File.Open(dll,FileMode.Open,FileAccess.Read,FileShare.None))
     Test(Probe.Read(dll).Code=="LOCK","exclusive file lock");
   Test(Probe.ErrorCode(new UnauthorizedAccessException())=="DENIED","permission denial distinct from missing");
   Test(Probe.ErrorCode(new IOException("x",unchecked((int)0x80070017)))=="CRC","Win32 CRC");
   Test(Probe.ErrorCode(new IOException("x",unchecked((int)0x80070070)))=="SPACE","disk full");
   Test(Incidents.Classify(new IOException("数据错误(循环冗余检查)"))=="CRC","localized CRC");
   Test(Incidents.BuildMessage("log\r\nFK_IO CRC INDEX\r\n").Contains("尚未加载模组"),"builder phase");
   Test(Incidents.Classify(new IOException("[Errno 13] Permission denied"))=="DENIED","controller access failure");
   Test(Incidents.Classify(new IOException("优化组件校验未通过，已保留现有文件。"))=="VERSION","controller mismatch");
   var candidate=Path.Combine(game,"BF1BOT-AI-Patch-v0.8.2-win-x64-development.zip");
   File.WriteAllText(candidate,"not a valid ZIP");
   try{BotKit.Identify(candidate);throw new Exception("Unknown version accepted");}
   catch(IOException ex){Test(ex.Message.Contains("0.8.2")&&ex.Message.Contains("尚未适配"),"unverified author version never launched");}
   Test(VersionWatch.Local(game,null,null).Contains("0.8.2"),"newer archive is a hint");
   Test(VersionWatch.Line("AI",new[]{new Entry{Tag="0.8.2"}},"0.8.1",true).Contains("暂未适配"),"possible newer release");
   Test(VersionWatch.Line("AI",new[]{new Entry{Tag="0.7.9"}},"0.8.1",true).Contains("不建议降级"),"no downgrade");
   Test(VersionWatch.Line("MSK",new Entry[0],"0.5.1",false).Contains("暂无"),"unknown is not latest");
   File.WriteAllText(Path.Combine(solo,"config.txt"),"private-api-value");
   File.WriteAllText(Path.Combine(solo,"bf1stats_v2.bin"),"progress");
   File.WriteAllText(Path.Combine(solo,"private.txt"),"unknown");
   string dest=Path.Combine(root,"local-backup.zip");
   Test(SoloBackup.Create(solo,dest)==2,"backup only progress and known configuration");
   using(var z=new ZipArchive(File.OpenRead(dest),ZipArchiveMode.Read))
     Test(z.Entries.Count==2&&z.GetEntry("bf1stats_v2.bin")!=null&&z.GetEntry("config.txt")!=null,"backup intact");
   var sha=Store.Sha(dest);
   try{SoloBackup.Create(solo,dest);throw new Exception("Overwrite");}catch(IOException){}
   Test(Store.Sha(dest)==sha,"no overwrite");
   var bad=Path.Combine(game,"Frosty.zip");File.WriteAllText(bad,"not archive");
   var good=Path.Combine(game,"玩家改名 (2).zip");File.Copy(pinned,good);
   var choice=BuildTools.FindAmong(new[]{bad,good});
   Test(choice.Path==good&&choice.Warning.Contains("跳过"),"bad archive skipped, renamed original recognized");
   Test(BuildTools.FindFrosty(game,db.Dir).Path!=null,"automatic Frosty lookup");
   var clean=Path.Combine(root,"FrostyManager");
   BuildTools.Unpack(clean,good);BuildTools.VerifyFolder(clean);
   Test(BuildTools.FindAmong(new[]{clean}).Path==clean&&BuildTools.Pins.Count==13,"installed components verified");
   var trial=Path.Combine(root,"extracted-again");
   BuildTools.Unpack(trial,clean);BuildTools.VerifyFolder(trial);
   Test(File.Exists(Path.Combine(trial,"FieldKit.Build.exe")),"verified folder reuse");
   File.AppendAllText(Path.Combine(clean,"FrostyCore.dll"),"test");
   Test(BuildTools.FindAmong(new[]{clean}).Path==null,"modified DLL rejected");
   bool blocked=false;
   try{BuildTools.Unpack(Path.Combine(root,"recheck"),clean);}catch(IOException){blocked=true;}
   Test(blocked,"recheck on use");
   using(var file=File.Open(good,FileMode.Open,FileAccess.Write))file.WriteByte(0);
   Test(BuildTools.FindAmong(new[]{good}).Path==null,"same-size modified Frosty ZIP rejected");
   foreach(string name in new[]{"BF1BOT_Alpha_Client","BF1BOT_Alpha_Server","bf1bot_before_alpha_0123","BF1BOT_Alpha_Solo_old","ModData","BF1BOT-AI-Patch-v0.8.1-win-x64-development","BF1BOT-AI-Patch-v0.8.2-win-x64-development"})
     Directory.CreateDirectory(Path.Combine(game,name));
   var layout=GameFiles.Inspect(game,BotKit.Alpha51);
   Test(layout.Copies==3&&layout.Tools==2&&layout.Backups==1&&layout.Unknown==1&&layout.Resources==1,"distinguish active folders, tools, old copies, and backups");
   Test(layout.Different&&layout.Lines.Any(x=>x.Contains("客户端")),"separate incompatible client/solo");
   var asset=Path.Combine(game,"Data","one.cas");
   File.WriteAllText(asset,"sample");
   var token=System.Threading.CancellationToken.None;
   var readable=GameFiles.ReadResources(game,token,s=>{});
   Test(readable.Code=="OK"&&readable.Files==4,"check only indexed resource types");
   using(var held=File.Open(asset,FileMode.Open,FileAccess.Read,FileShare.None)){
     var failure=GameFiles.ReadResources(game,token,s=>{});
     Test(failure.Code=="LOCK"&&failure.Relative==@"Data\one.cas","resource read failure identified");
   }
   bool canceled=false;
   try{GameFiles.ReadResources(game,new System.Threading.CancellationToken(true),s=>{});}catch(OperationCanceledException){canceled=true;}
   Test(canceled,"large read cancellation");
   var one=Checkup.Scan(game,db.Dir,null,false,null,0,0,0,null);
   string report=one.Report();
   Test(!report.Contains(root)&&!report.Contains("private-api-value")&&!report.Contains(db.Dir)&&!report.Contains("玩家改名")&&!report.Contains("Solo_old")&&!report.Contains("before_alpha_0123"),"no paths / personal data in diagnosis");
   Test(report.Contains("0.8.2")&&report.Contains("bf1bot.dll")&&report.Contains("VERSION"),"actionable report");
   Test(Checkup.Scan(game,db.Dir,null,false,null,0,0,0,"CRC").Steps.First().Contains("磁盘"),"CRC priority");
   var ui=new App(db);
   ui.lib.Game=game;

   ui.w.WindowStartupLocation=WindowStartupLocation.Manual;ui.w.ShowActivated=false;ui.w.ShowInTaskbar=false;
   ui.w.Left=-4600;ui.w.Top=-2600;ui.w.Show();
   foreach(bool night in new[]{false,true}){
     ui.SetPalette(night);ui.diagPainted=false;
     ui.diagCapture=Path.Combine(root,night?"dark.png":"light.png");
     ui.Diagnostics();Test(ui.diagPainted,"render diagnostic window "+(night?"night":"day"));
   }
   ui.w.Close();app.Shutdown();
   return 0;
 }
}
}
#endif
