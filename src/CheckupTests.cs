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
 // Independent, small parser fixtures. No game assets and no deployment.
 static void FormatCases(string root,Action<bool,string> test){
   string Fixture(int format,string link,byte marker,bool localized=false){
     string path=Path.Combine(root,"resources-"+format+"-"+marker+".fbmod");
     var png=Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII=");
     var blobs=new[]{png,png,new byte[]{marker},new byte[]{3}};
     using(var s=File.Create(path))using(var w=new BinaryWriter(s)){
       void Text(string value){w.Write(System.Text.Encoding.UTF8.GetBytes(value));w.Write((byte)0);}
       void Slot(byte type,int index,string name,uint handler=0){
         w.Write(type);w.Write(index);Text(name);
         if(index>=0){
           using(var sha=System.Security.Cryptography.SHA1.Create())w.Write(sha.ComputeHash(blobs[index]));
           w.Write(blobs[index].LongLength);w.Write((byte)0);w.Write(handler);Text("");
         }
         w.Write(type==2?1:0);if(type==2)w.Write(77);
       }
       w.Write(new byte[]{70,82,79,83,84,89,0,1});w.Write(format);w.Write(0L);w.Write(4);
       w.Write((byte)3);w.Write(new byte[]{98,102,49});w.Write(1386013);
       Text("测试资源");Text("QA");Text("Other");Text("1.2");Text("版本无关");
       if(format==5)Text(link);
       w.Write(localized?7:9);Slot(0,0,"Icon");Slot(0,1,"Screenshot0");
       for(int i=1;i<=3;i++)Slot(0,-1,"Screenshot"+i);
       if(localized){
         Slot(1,2,"qa/en",0xDECFF314);Slot(1,3,"qa/zh",0xDECFF314);
       }else{
       Slot(1,-1,"reference");Slot(2,2,"qa/texture");
       w.Write(0x5C4954A6);w.Write(9L);w.Write(16);w.Write(new byte[16]);
       Slot(3,3,"00000000-0000-0000-0000-000000000001");w.Write(new byte[24]);
       Slot(4,-1,"bundle");Text("qa/bundle");w.Write(1);
       }
       long data=s.Position;
       long offset=0;
       foreach(var blob in blobs){w.Write(offset);w.Write(blob.LongLength);offset+=blob.LongLength;}
       foreach(var blob in blobs)w.Write(blob);
       s.Position=12;w.Write(data);
     }
     return path;
   }
   var path=Fixture(4,"",2);var hash=Store.Sha(path);
   var a=Mod.Read(path);var b=Mod.Read(Fixture(5,"https://example.org/",2));
   var c=Mod.Read(Fixture(5,"",9));
   test(a.Issue==""&&a.Format==4&&a.Digest==hash&&a.Title=="测试资源"&&a.Desc=="版本无关","v4 metadata and unmodified source");
   test(b.Issue==""&&c.Issue==""&&b.Format==5&&c.Format==5,"v5 nonempty and empty links");
   test(a.Assets.Count==2&&a.Assets.ContainsKey("qa/texture")&&a.Assets.All(x=>b.Assets[x.Key]==x.Value),"v4 and v5 preview, RES, Chunk, bundle and EBX reference alignment");
   a.On=b.On=c.On=true;
   var set=new Store(Path.Combine(root,"test-config")){Mods=new System.Collections.Generic.List<Mod>{a,b}};
   set.Compare();test(set.Conflicts==0,"identical mixed resources do not conflict");
   set.Mods[1]=c;set.Compare();
   test(set.Conflicts==1&&a.Overlaps[c].Single()=="qa/texture","cross-version conflict names the changed resource");
   byte[] bad=File.ReadAllBytes(path);
   int index=checked((int)BitConverter.ToInt64(bad,12));Array.Copy(BitConverter.GetBytes(long.MaxValue),0,bad,index,8);
   File.WriteAllBytes(Path.Combine(root,"invalid-offset.fbmod"),bad);
   var parsed=Mod.Read(Path.Combine(root,"invalid-offset.fbmod"));
   test(parsed.Issue!=""&&parsed.Digest==""&&parsed.Assets.Count==0&&Store.Sha(path)==hash,"v4 blob out of bounds rejected; input preserved");
   var local=Fixture(5,"",7,true);
   var token=System.Threading.CancellationToken.None;
   var normal=ModAudit.Inspect(path,1,token);
   test(!normal.Warning&&normal.Counts.SequenceEqual(new[]{5,1,1,1,1})&&normal.References==1&&normal.Blocks==4&&normal.Summary().Contains("预览 2"),"v4 audit aligns with library and decodes previews");
   var special=ModAudit.Inspect(local,2,token);
   test(special.Localized==2&&!special.Warning&&special.Summary().Contains("FsLocalizationPlugin")&&Mod.Read(local).NeedsLocalization,"two FsUITextDatabase handler flags");
   test(ModAudit.Inspect(Path.Combine(root,"invalid-offset.fbmod"),1,token).Error!=null,"invalid offset flagged by diagnostics");
   var invalid=File.ReadAllBytes(path);
   invalid[index+4*16]=0;
   var broken=Path.Combine(root,"corrupt-preview.fbmod");File.WriteAllBytes(broken,invalid);
   var image=ModAudit.Inspect(broken,1,token);
   test(image.FailedImages==1&&image.Error==null&&image.Warning,"invalid preview warning");
   var legacy=new ModAudit();
   legacy.Resource(6,3,1,Guid.Empty.ToString(),8,0xBD9BFB65);
   test(legacy.Legacy==1&&legacy.Added==1&&!legacy.Warning,"supported legacy chunk not misclassified");
   legacy.Resource(7,3,2,"invalid",0,0xDEADBEEF);
   test(legacy.OddGuid==1&&legacy.Handlers.ContainsKey("Chunk 0xDEADBEEF"),"chunk and handler flags");
   var req=new[]{root,root,root,Path.GetFileName(path),Path.GetFileName(local)};
   var failure=new BuildFailure("private-api-value\nFK_IO IO MODS 2 RESOURCES HANDLER\r\n",req);
   foreach(string reason in new[]{"LOC_PLUGIN","LOC_DATA","LOC_MIX","LOC_TARGET"}){
     var issue=new BuildFailure("FK_IO IO MODS 2 RESOURCES "+reason,req);
     test(issue.Trace.EndsWith(reason)&&issue.FileName==req[4]&&!issue.Message.Contains("时出错"),"localization diagnosis "+reason);
   }
   test(LocalizationPin.Label("localization/fs_zh_loc")=="ZH"&&LocalizationPin.Label("LOCALIZATION/FS_US_LOC")=="US"&&LocalizationPin.Label("private")=="OTHER","locale labels restricted");
   foreach(var reason in new[]{"LOC_LOOKUP","LOC_MISSING","LOC_READ","LOC_TYPE","LOC_FIELDS","LOC_BINARY","LOC_HIST"}){
     var fail=new BuildFailure("FK_IO IO MODS 2 RESOURCES "+reason+" 2 ZH",req);
     test(fail.Trace.Contains(reason+" / TEXT#2 / ZH")&&fail.Message.Contains("第 2 个文本库")&&fail.FileName==req[4],"target failure "+reason);
   }
   test(!Incidents.BuildCode("FK_IO IO MODS 2 RESOURCES LOC_READ 1 private").Success,"reject arbitrary text tags");
   const string miss="FK_IO IO MODS 2 RESOURCES LOC_MISSING 1 ZH";
   test(new BuildFailure(miss,req).IndexMiss&&!new BuildFailure(miss,req,true).IndexMiss,"single index retry");
   foreach(var other in new[]{miss.Replace("IO MODS","CRC MODS"),miss.Replace("ZH","OTHER"),miss.Replace("LOC_MISSING","LOC_READ"),miss.Replace("RESOURCES","MERGE")})
     test(!new BuildFailure(other,req).IndexMiss,"no retry for unrelated failure "+other);
   var unknown=new ModAudit();unknown.Resource(5,2,0,"qa/res",0,LocalizationPin.Handler);
   test(unknown.Warning&&unknown.Localized==0,"matching id on wrong resource type still blocked");
   var result=new Checkup();
   result.InspectMods(root,req.Skip(3).ToArray(),failure,token);
   test(result.BuildFile==Path.GetFileName(local)&&!result.OrderChanged&&failure.Trace.Contains("#02")&&failure.Message.Contains("资源处理器"),"builder failure matched to corresponding mod");
   result.Manual=ModAudit.Inspect(broken,0,token);
   var report=result.Report();
   test(report.Contains("MODS / IO / #02 / RESOURCES / HANDLER")&&report.Contains("EBX 0xDECFF314 × 2")&&report.Contains("手选包")&&!report.Contains(root)&&!report.Contains("private-api-value")&&!report.Contains(".fbmod")&&!report.Contains("qa/en"),"redacted handler detail and manual result");
   var switched=new Checkup();
   switched.InspectMods(root,new[]{"absent.fbmod"},failure,token);
   test(switched.OrderChanged&&switched.Mods.Single().Error=="MISSING"&&switched.Report().Contains("顺序已变"),"missing mod and changed order");
   var stop=new Checkup();
   stop.InspectMods(root,req.Skip(3).ToArray(),null,new System.Threading.CancellationToken(true));
   test(stop.Stopped&&stop.Mods.Count==0,"mod scan canceled");
   var crc=new Checkup{Last="CRC"};crc.InspectMods(root,req.Skip(3).ToArray(),failure,token);
   test(crc.Mods.Count==0&&crc.BuildTrace!=null,"CRC suppresses file reads");
   test(Store.Sha(path)==hash&&Mod.Read(local).Issue=="","audit preserves originals and parsing behavior");
 }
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
   FormatCases(root,Test);
   RemovalCases(root,Test);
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
   foreach(int winError in new[]{225,226}){
     var alert=new IOException("untrusted host file",unchecked((int)0x80070000)|winError);
     Test(Incidents.Classify(alert)=="SECURITY"&&!Locations.CanSkipCandidate(alert),"Windows security error aborts scan "+winError);
     Test(Incidents.Classify(new IOException("outer",new System.ComponentModel.Win32Exception(winError)))=="SECURITY","native console error "+winError);
   }
   Test(Probe.ErrorCode(new System.ComponentModel.Win32Exception(23))=="CRC","native CRC when starting an external command");
   var stoppedAtAlert=Checkup.Scan(game,db.Dir,null,false,null,1,1,0,"SECURITY");
   stoppedAtAlert.InspectMods(db.Dir,new[]{"absent.fbmod"},null,System.Threading.CancellationToken.None);
   Test(stoppedAtAlert.Rows.Count==0&&stoppedAtAlert.Mods.Count==0&&stoppedAtAlert.Layout==null&&
     stoppedAtAlert.Report().Contains("保护历史")&&!stoppedAtAlert.Report().Contains("原包已核验"),"security alert stops checks and warns without blaming mod");
   Test(Incidents.Classify(new UnauthorizedAccessException())!="SECURITY","access denied alone is not a security detection");
   Test(Probe.ErrorCode(new IOException("x",unchecked((int)0x80070017)))=="CRC","Win32 CRC");
   Test(Probe.ErrorCode(new IOException("x",unchecked((int)0x80070070)))=="SPACE","disk full");
   Test(Incidents.Classify(new IOException("数据错误(循环冗余检查)"))=="CRC","localized CRC");
   Test(Incidents.BuildMessage("log\r\nFK_IO CRC INDEX\r\n").Contains("尚未加载模组"),"builder phase");
   Test(Incidents.Classify(new IOException("[Errno 13] Permission denied"))=="DENIED","controller access failure");
   Test(Incidents.Classify(new IOException("优化组件校验未通过，已保留现有文件。"))=="VERSION","controller mismatch");
   var candidate=Path.Combine(game,"BF1BOT-AI-Patch-v0.8.2-win-x64-development.zip");
   File.WriteAllText(candidate,"not a valid ZIP");
   try{BotKit.Identify(candidate);throw new Exception("Unknown version accepted");}
   catch(IOException ex){Test(ex.Message.Contains("0.8.2")&&ex.Message.Contains("不一致"),"same version is not proof of a verified archive");}
   Test(!VersionWatch.Local(game,null,null).Contains("0.8.2"),"known version is not listed as an unknown update");
   var future=Path.Combine(game,"BF1BOT-AI-Patch-v0.8.3-win-x64-development.zip");
   File.WriteAllText(future,"unknown version");
   try{BotKit.Identify(future);throw new Exception("Unknown version accepted");}
   catch(IOException ex){Test(ex.Message.Contains("0.8.3")&&ex.Message.Contains("尚未适配"),"unverified author version never launched");}
   Test(VersionWatch.Local(game,null,null).Contains("0.8.3"),"newer archive is a hint");
   var unknown=Path.Combine(root,"BF1BOT-AI-Patch-v0.9.9-win-x64-development");
   Directory.CreateDirectory(unknown);
   Test(VersionWatch.Local(game,unknown,null).Contains("0.9.9"),"selected folder name is a clue");
   var fake=Path.Combine(solo,"dinput8.dll");
   File.WriteAllBytes(fake,new byte[]{1,2,3});
   string sample=Path.Combine(root,Path.GetFileName(candidate));
   void ZipDll(string zip,int copies){
     using(var z=new ZipArchive(File.Create(zip),ZipArchiveMode.Create))
       for(int i=0;i<copies;i++)using(var entry=z.CreateEntry("folder/files/dinput8.dll").Open())entry.Write(new byte[]{1,2,3},0,3);
   }
   ZipDll(sample,1);
   var matched=PatchEvidence.CompareZip(sample,Store.Sha(fake));
   Test(matched.Contains("未核验原包")&&matched.Contains("0.8.2")&&matched.Contains("与单人 DLL 一致")&&!matched.Contains(root),"same DLL not trusted, compare redacted");
   Test(PatchEvidence.CompareZip(sample,Store.Sha(dll)).Contains("与单人 DLL 不同"),"different DLL");
   Test(PatchEvidence.CompareZip(sample,null).Contains("无法对照"),"missing installed DLL");
   foreach(var n in new[]{0,2}){
     ZipDll(sample,n);
     try{PatchEvidence.CompareZip(sample,null);throw new Exception("invalid layout accepted");}
     catch(IOException ex){Test(ex.Message.Contains("唯一"),"reject ZIP with "+n+" DLLs");}
   }
   var v4=Path.Combine(root,"test4.fbmod");
   File.WriteAllBytes(v4,new byte[]{70,82,79,83,84,89,0,1,4,0,0,0});
   var old=Mod.Read(v4);
   Test(old.Format==4&&old.Issue.Contains("不完整")&&old.Digest=="","truncated v4 rejected");
   var malformed=Mod.Read(fake);
   try{Mod.ValidateSelection(new[]{old,malformed});throw new Exception("invalid mods accepted");}
   catch(IOException ex){Test(ex.Message.Contains("test4.fbmod")&&ex.Message.Contains("dinput8.dll")&&ex.Message.Contains("原有部署保留"),"report each blocked package");}
   Test(File.ReadAllBytes(v4).Length==12&&File.ReadAllBytes(v4)[8]==4,"original preserved");
   var mixed=new Store(config);mixed.Open();mixed.Game=game;
   Test(mixed.Active.Any(x=>x.Format==5&&x.Digest!=""),"v5 fixture parsed");
   old.On=true;mixed.Mods.Add(old);
   string target=DeployPack.Target(mixed);Directory.CreateDirectory(target);
   var sentinel=Path.Combine(target,"previous.txt");File.WriteAllText(sentinel,"old deployment");
   var pre=Store.Sha(v4);
   try{DeployPack.Run(mixed,s=>{throw new Exception("should not start builder");});throw new Exception("mixed selection accepted");}
   catch(IOException ex){Test(ex.Message.Contains("test4.fbmod"),"mixed selection blocked in deployment preflight");}
   Test(Store.Sha(v4)==pre&&Store.Sha(config)==mixed.Stamp&&File.ReadAllText(sentinel)=="old deployment"&&
     Directory.GetDirectories(Path.GetDirectoryName(target)).Length==1,"old deployment, profile and mod preserved without staging");
   Test(VersionWatch.Line("AI",new[]{new Entry{Tag="0.8.3"}},"0.8.2",true).Contains("暂未适配"),"possible newer release");
   Test(VersionWatch.Line("AI",new[]{new Entry{Tag="v0.8.2"}},"0.8.1",true).Contains("指定开发包"),"future same-label builds need separate verification");
   Test(VersionWatch.Line("AI",new[]{new Entry{Tag="0.8.1"}},"0.8.2",true).Contains("不建议降级"),"development package does not trigger rollback");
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
   Test(BuildTools.FindAmong(new[]{clean},true).Path==null,"localization requires an extra pin");
   var loc=Path.Combine(root,"with-localization");
   BuildTools.Unpack(loc,good,true);
   Test(BuildTools.FindAmong(new[]{clean,loc},true).Path==loc,"skip incomplete installation and find localization plugin");
   var pluginCopy=Path.Combine(root,"plugin-copy");
   BuildTools.Unpack(pluginCopy,loc,true);
   Test(Store.Sha(Path.Combine(pluginCopy,LocalizationPin.Path))==LocalizationPin.SHA256,"plugin copied from verified manager");
   File.AppendAllText(Path.Combine(loc,LocalizationPin.Path),"invalid");
   Test(BuildTools.FindAmong(new[]{loc},true).Path==null&&BuildTools.FindAmong(new[]{loc}).Path==loc,"reject changed plugin only when required");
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
   Test(one.Versions.Contains("版本未识别")&&one.Expected.Contains("待确认")&&one.Steps.First().Contains("比对 AI 原包"),"separate actual and expected AI");
   one.CompareResult=matched;
   string report=one.Report();
   Test(!report.Contains(root)&&!report.Contains("private-api-value")&&!report.Contains(db.Dir)&&!report.Contains("玩家改名")&&!report.Contains("Solo_old")&&!report.Contains("before_alpha_0123"),"no paths / personal data in diagnosis");
   Test(report.Contains("0.8.2")&&report.Contains("bf1bot.dll")&&report.Contains("VERSION"),"actionable report");
   Test(Checkup.Scan(game,db.Dir,null,false,null,0,0,0,"CRC").Steps.First().Contains("磁盘"),"CRC priority");
   var ui=new App(db);ui.Page(0);
   ui.lib.Game=game;
   var fixture=Path.Combine(root,"resources-5-7.fbmod");
   ui.lib.LinkedDir=root;
   ui.lib.Mods.Clear();
   ui.lib.Mods.Add(Mod.Read(fixture));ui.lib.Mods[0].On=true;ui.lib.Original=ui.lib.Spec();
   ui.Render();
   ui.lastBuild=new BuildFailure("FK_IO IO MODS 1 RESOURCES LOC_MISSING 2 OTHER",new[]{root,root,root}.Concat(ui.lib.Active.Select(x=>x.File)).ToArray());

   ui.w.WindowStartupLocation=WindowStartupLocation.Manual;ui.w.ShowActivated=false;ui.w.ShowInTaskbar=false;
   ui.w.Left=-4600;ui.w.Top=-2600;ui.w.Show();
   ui.w.UpdateLayout();
   Test(ui.Btn("TrashMod").IsEnabled&&ui.Btn("TrashMod").ActualWidth>=68&&
     ((System.Windows.Controls.ListBoxItem)ui.Rows.Items[0]).ContextMenu!=null,"local removal button and row menu");
   ui.El<System.Windows.Controls.TextBox>("Search").Text="no matches "+Guid.NewGuid().ToString("N");
   Test(!ui.Btn("TrashMod").IsEnabled&&ui.selected==null,"filtered-out selection cannot be deleted");
   ui.El<System.Windows.Controls.TextBox>("Search").Clear();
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
