#if FIELDKIT_TEST
// FieldKit · 第一作者 GPT-6.3 Astra  联合作者 开个玩啸（B 站）
using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading;
namespace FieldKit {
static partial class BotTests {
 // Real AI archives only. MSK, game, navigation, profile and process calls are simulated.
 // Never run a supplied file. No writes to the input directories or the player's app data.
 static void VersionMatrix(string root,string zip79,string zip81,string zip82){
   var older=BotKit.Alpha51;var later=BotKit.Dev82;
   var token=CancellationToken.None;
   string game=Path.Combine(root,"两版并存"),solo=Path.Combine(game,"BF1BOT_Alpha_Solo");
   string cache=Path.Combine(root,"独立缓存"),both=Path.Combine(root,"离线补丁"),select=Path.Combine(root,"单独选择");
   string sandbox=Path.Combine(root,"隔离用户"),prev=UserData.TestProfile;
   string[] inputs={zip79,zip81,zip82};
   foreach(var original in inputs)Store.Regular(original);
   var basePin=older.Bot;
   Expect(basePin==later.Bot&&basePin=="BD896005008DDB8208EBB9294497E5DA8B7EDDE101DE45E9AA87D03D54635FA5","same 0.5.1 production reference for both versions");
   const string simulated="QA synthetic MSK marker, not an executable";
   var fingerprints=inputs.Select(Store.Sha).ToArray();
   UserData.TestProfile=sandbox;
   try{
     string home=BotKit.Home;
     string Place(BotKit kit,string zip,string folder)=>kit.Prepare(zip,folder,token).GetAwaiter().GetResult();
     void FilesAt(string dir){
       Directory.CreateDirectory(dir);
       File.WriteAllText(Path.Combine(dir,"config.txt"),"private QA config marker");
       using(var f=File.Create(Path.Combine(dir,"navigation.bf1pack")))f.SetLength(1024*1024);
     }
     FilesAt(game);
     foreach(string part in new[]{"bf1.exe",@"Data\layout.toc",@"Patch\layout.toc",@"Patch\initfs_Win32"}){
       string path=Path.Combine(game,part);Directory.CreateDirectory(Path.GetDirectoryName(path));File.WriteAllText(path,"test");
     }
     var main=Path.Combine(game,"dinput8.dll");File.WriteAllText(main,simulated);
     // Bot tests are single-threaded, compiled only into the QA executable and run in their own process.
     // Use a harmless sentinel for the shared host, never the live MSK DLL.
     older.Bot=later.Bot=Store.Sha(main);
     var dir82=Place(later,zip82,both);
     var dir81=Place(older,zip81,both);
     var local82=Path.Combine(dir82,"files","dinput8.dll");
     var local81=Path.Combine(dir81,"files","dinput8.dll");
     Expect(older.SameBase(later)&&older!=later&&!later.SameBase(BotKit.Alpha4),"same MSK is not the same controller");
     Expect(Directory.Exists(dir81)&&Directory.Exists(dir82)&&dir81!=dir82,"controller copies are independent");
     foreach(var kit in new[]{older,later}){
       var path=kit==older?dir81:dir82;
       Expect(kit.Pins.Count==88&&kit.Pins.All(p=>Store.Sha(Path.Combine(path,p.Key))==p.Value),kit.Version+" full controller digest list");
     }
     Expect(new FileInfo(local82).Length==423424&&Store.Sha(local82)==later.Ai,"real 0.8.2 package matches reported hash and size");
     Expect(PatchEvidence.CompareZip(zip82,later.Ai).Contains("与单人 DLL 一致")&&PatchEvidence.CompareZip(zip81,later.Ai).Contains("与单人 DLL 不同"),"ZIP comparison distinguishes the two 0.5.1 packages");
     BotPlan Plan(string zip=null,string extra=null)=>BotPlan.Inspect(game,home,zip,false,extra);
     var setup=Plan(null,both);
     Expect(setup.Kit==older&&Store.Same(setup.Source,dir81)&&setup.CanStart&&!setup.Ready,"automatic fresh setup prefers 0.8.1 if both are present");
     Expect(Plan(zip82).Kit==later&&Plan(zip81).Kit==older,"explicit controller choice for an empty 0.5.1 installation");
     foreach(var part in new[]{"","gui","files","tools","scripts"}){
       var path=Path.Combine(dir82,part);
       var manual=Plan(null,path);
       Expect(manual.Kit==later&&Store.Same(manual.Source,dir82),"explicit 0.8.2 folder wins over sibling "+part);
       BotLocation.Save(home,game,path,false);
       var reopened=Plan();
       Expect(reopened.Kit==later&&reopened.Saved.Pin==later&&Store.Same(reopened.Source,dir82),"remember explicit 0.8.2 folder "+part);
     }
     BotLocation.Save(home,game,null,false);
     Directory.CreateDirectory(select);
     var renamed=Path.Combine(select,"手工改名 (3).zip");
     File.Copy(zip82,renamed);
     var autoDir=Locations.Downloads();Directory.CreateDirectory(autoDir);
     var downloaded=Path.Combine(autoDir,"下载 (2).zip");
     File.Copy(zip82,downloaded);
     var automatic=Plan();
     Expect(automatic.Kit==later&&Store.Same(automatic.Source,downloaded),"Downloads alone can supply renamed 0.8.2");
     File.Delete(downloaded);
     BotLocation.Save(home,game,select,false);
     File.Copy(zip81,downloaded);
     Expect(Plan().Kit==later&&Store.Same(Plan().Source,renamed),"new broad folder selection wins over default downloads");
     File.Delete(downloaded);
     BotLocation.Save(home,game,renamed,true,later);
     Expect(Plan().Kit==later&&Store.Same(Plan().Source,renamed),"remember renamed local ZIP and build");
     var preference=Directory.GetFiles(Path.Combine(home,"Locations")).Single();
     var original=File.ReadAllLines(preference);
     File.WriteAllLines(preference,original.Take(2));
     File.Copy(zip81,downloaded);
     var migrated=Plan();
     Expect(migrated.Kit==older&&Store.Same(migrated.Source,downloaded)&&migrated.Saved.Notice!=null,
       "old two-line preference cannot silently opt into 0.8.2");
     File.Delete(downloaded);
     Expect(Plan().Kit==later&&Store.Same(Plan().Source,renamed),"old 0.8.2 path can still supply the sole verified alternative");
     File.WriteAllLines(preference,original);
     var cacheDir=Place(later,renamed,cache);
     File.Copy(zip81,renamed,true);
     var replacement=Plan();
     Expect(replacement.Kit==later&&!replacement.Available&&replacement.Saved.Notice!=null,"same path replacement never switches the saved ZIP version");
     Block(()=>Place(later,renamed,cache),"old ZIP blocked even with a clean 0.8.2 cache");
     Block(()=>BotLocation.Save(home,game,renamed,true,later),"swapped archive cannot be saved for a different confirmed version");
     File.Copy(zip82,renamed,true);
     using(var changed=File.Open(renamed,FileMode.Open,FileAccess.Write,FileShare.None))changed.WriteByte(0);
     Block(()=>Place(later,renamed,cache),"same size changed ZIP blocked despite a clean cache");
     Block(()=>Place(later,null,cache),"no hidden download or cache-only bypass");
     File.Delete(renamed);
     using(var copy=File.Create(renamed))using(var repack=new ZipArchive(copy,ZipArchiveMode.Create))
       using(var from=File.OpenRead(local82))using(var item=repack.CreateEntry("files/dinput8.dll").Open())from.CopyTo(item);
     var report=PatchEvidence.CompareZip(renamed,later.Ai);
     Expect(report.Contains("与单人 DLL 一致")&&report.Contains("未核验原包")&&!report.Contains(select),"same DLL in another ZIP is evidence only");
     Block(()=>Place(later,renamed,cache),"same DLL repack cannot use cache");
     File.Delete(renamed);BotLocation.Save(home,game,null,false);
     var side=Path.Combine(dir82,"gui","app.log");File.WriteAllText(side,"QA log");
     var withLog=Plan(null,dir82);
     Expect(withLog.Kit==later&&withLog.Isolate&&Store.Same(withLog.Source,dir82),"0.8.2 sidecar recognized for clean copy only");
     string fresh=Place(later,dir82,select);
     later.Verify(fresh);Expect(!File.Exists(Path.Combine(fresh,"gui","app.log"))&&File.Exists(side),"all 88 files rechecked, extra log left at source");
     File.Delete(side);
     var extraFile=Path.Combine(dir82,"extra.py");File.WriteAllText(extraFile,"test");
     Block(()=>Place(later,dir82,cache),"unexpected controller code blocked despite verified cache");
     File.Delete(extraFile);
     var engine=Path.Combine(dir82,"gui","engine.py");
     File.Copy(Path.Combine(dir81,"gui","engine.py"),engine,true);
     Block(()=>Place(later,dir82,cache),"mixed controller blocked even with correct DLL and VERSION");
     File.Copy(Path.Combine(cacheDir,"gui","engine.py"),engine,true);
     later.Verify(dir82);
     BotLocation.Save(home,game,dir82,false);
     var held=Path.Combine(root,"保留控制台");Directory.Move(dir82,held);Directory.Move(dir81,dir82);
     var swapped=Plan();
     Expect(swapped.Kit==later&&!swapped.Available&&swapped.Saved.Notice!=null,"remembered directory replaced by another version is not trusted");
     Directory.Move(dir82,dir81);Directory.Move(held,dir82);
     BotLocation.Save(home,game,zip81,true);
     FilesAt(solo);
     var bot=Path.Combine(solo,"bf1bot.dll");File.WriteAllText(bot,simulated);
     var installed=Path.Combine(solo,"dinput8.dll");File.Copy(local82,installed);
     var onlyOld=Plan();
     Expect(onlyOld.Kit==later&&onlyOld.Ready&&!onlyOld.CanStart&&onlyOld.Saved.Notice!=null,"0.8.2 without its source cannot use a remembered 0.8.1 ZIP");
     var cfg=Path.Combine(root,"standalone.json");
     FirstRun.Create(cfg,game);
     var db=new Store(cfg);db.Open();
     var state=Path.Combine(root,"模拟控制台",".gui_state.json");
     int invokes=0;
     Block(()=>BotSession.Dispatch(db,onlyOld,dir82,true,false,state,(d,g,op)=>{invokes++;return "";},s=>{}),"even a verified directory cannot replace a missing approved source");
     Block(()=>Plan(zip81),"refuse a manual downgrade over installed 0.8.2");
     Block(()=>Plan(zip79),"refuse 0.7.9 on MSK 0.5.1");
     var auto81=Path.Combine(game,"MOD");Directory.CreateDirectory(auto81);
     File.Copy(zip81,Path.Combine(auto81,"older.zip"));
     File.Copy(zip82,downloaded);
     var ready=Plan();
     Expect(ready.Kit==later&&ready.Ready&&ready.CanStart&&Store.Same(ready.Source,downloaded),"installed 0.8.2 wins over nearby 0.8.1 and stale preference");
     Block(()=>ready.CheckSame(Plan(zip82)),"confirmation bound to the selected ZIP even if bytes match");
     Block(()=>BotSession.Dispatch(db,ready,dir81,true,false,state,(d,g,op)=>{invokes++;return "";},s=>{}),"incorrect console executable directory rejected");
     var client=Path.Combine(game,"BF1BOT_Alpha_Client");Directory.CreateDirectory(client);
     File.WriteAllText(Path.Combine(client,"bf1bot.dll"),simulated);File.Copy(local81,Path.Combine(client,"dinput8.dll"));
     var inspect=Checkup.Scan(game,select,null,false,null,0,0,0,null);
     var summary=inspect.Report();
     Expect(inspect.MSK=="0.5.1"&&inspect.AI=="0.8.2"&&inspect.Problems==0&&inspect.InstalledHash==later.Ai,"reported MSK and AI pair recognized without a VERSION failure");
     Expect(inspect.Layout.Copies==2&&!inspect.Layout.Different&&inspect.Layout.Lines.Any(s=>s.Contains("客户端")&&s.Contains("0.8.1")),"different compatible client and solo versions may coexist");
     Expect(summary.Contains("0.8.2")&&summary.Contains("临时兼容")&&!summary.Contains("VERSION")&&!summary.Contains(root)&&!summary.Contains("private QA config marker"),"diagnosis states scope and preserves privacy");
     File.Copy(local81,installed,true);
     var old=Plan();
     Expect(old.Kit==older&&old.Ready&&old.CanStart&&Store.Same(old.Source,zip81),"installed 0.8.1 remains selected with 0.8.2 also available");
     Block(()=>Plan(zip82),"no implicit update of installed 0.8.1");
     Block(()=>ready.CheckSame(old),"0.8.2 to 0.8.1 switch after confirmation blocked");
     File.WriteAllText(installed,"unknown");
     var unknown=Plan();
     Expect(unknown.SoloIssue!=null&&!unknown.CanStart&&!unknown.Ready&&unknown.SoloDll.Code=="VERSION","unknown installed DLL stays blocked");
     File.Copy(local82,installed,true);File.Delete(bot);
     var missing=Plan();
     Expect(missing.Kit==later&&missing.SoloIssue.Contains("bf1bot.dll")&&!missing.CanStart,"partial installation cannot open launcher");
     Block(()=>BotSession.Dispatch(db,missing,dir82,true,false,state,(d,g,op)=>{invokes++;return "";},s=>{}),"partial environment cannot open panel by dispatch");
     Expect(invokes==0,"no third-party process requested for any failed check");
     // At this point the whole directory is a disposable synthetic fixture; move it aside.
     Directory.Move(solo,Path.Combine(root,"原始模拟环境"));
     var firstStart=Plan(zip82);int stages=0;
     string PrepareStub(string host,string dir,string op){
       Expect(Store.Same(dir,game)&&Store.Same(host,dir82),"0.8.2 confined to fixture");
       if(op==BotSession.Install){
         FilesAt(solo);File.WriteAllText(bot,simulated);
         File.Copy(stages==0?local81:local82,installed);
         ++stages;
       }else{
         Expect(stages==2&&op==BotSession.Launch&&File.ReadAllText(state).Contains("none"),"only verified prepare followed by launch stub");
         ++stages;
       }
       return "stub";
     }
     Block(()=>BotSession.Dispatch(db,firstStart,dir82,false,false,state,PrepareStub,s=>{}),"wrong solo version returned after prepare blocks launch");
     Expect(stages==1&&!File.Exists(state),"wrong returned version leaves GUI state alone");
     Directory.Move(solo,Path.Combine(root,"误装模拟环境"));
     BotSession.Dispatch(db,firstStart,dir82,false,false,state,PrepareStub,s=>{});
     Expect(stages==3&&!File.Exists(state),"0.8.2 clean install and launch order simulated, session restored");
     // Control values generated independently with Python hashlib.blake2s(digest_size=10).
     string Key(string path)=>AlphaStorage.DirectoryKey(0x12ab34cd,path);
     Expect(Key("E:/Battlefield 1")=="6ae26a161d0a7b0b68af"&&Key(@"D:\游戏\战地 1")=="be518190091f3582cec6","exFAT game identity handles case, slash and Unicode");
     Expect(Key(@"E:\"+new string('Y',52))=="a8e1664b2648074a06bd"&&Key(@"E:\"+new string('Y',53))=="3e626618117863dc4d94"&&
       Key(@"F:\"+new string('q',135))=="0ae6b6d3f0aeb3131d23","directory keys match controller at block boundary and over multiple blocks");
     AlphaStorage.TestExFat=game;
     try{
       var storage=AlphaStorage.Locate(game);
       Expect(storage.External&&storage.Issue==null&&storage.State=="MISSING"&&!Directory.Exists(storage.Root),"exFAT detection creates nothing and ignores stale game-side solo");
       var elsewhere=Path.Combine(Path.GetDirectoryName(storage.Root),"another-install","BF1BOT_Alpha_Solo");
       FilesAt(elsewhere);File.Copy(local81,Path.Combine(elsewhere,"dinput8.dll"));
       File.WriteAllText(Path.Combine(elsewhere,".bf1bot-alpha-solo"),"MSK 5161504 Alpha\n");
       var clean=Plan();
       Expect(clean.External&&!clean.Ready&&!clean.CanStart&&clean.Kit==later&&clean.SoloDll==null,"exFAT never adopts another game's profile or older selection");
       Block(()=>Plan(zip81),"exFAT does not open 0.8.1 over the external profile");
       string ext=storage.Solo,mark=Path.Combine(ext,".bf1bot-alpha-solo");
       FilesAt(ext);File.WriteAllText(Path.Combine(ext,"bf1bot.dll"),simulated);
       File.Copy(local82,Path.Combine(ext,"dinput8.dll"));
       Expect(Plan(zip82).Issue!=null,"exFAT ignores unmarked lookalike");
       File.WriteAllText(mark,"MSK 5161504 Alpha\n");
       var listed=Plan(zip82);
       Expect(listed.External&&listed.Issue==null&&listed.Ready&&!listed.CanStart,"exFAT supports the matched 0.8.2 console only");
       var remote=Checkup.Scan(game,select,zip82,false,null,0,0,0,null);
       Expect(remote.HasSolo&&remote.Layout.Copies==1&&remote.AI=="0.8.2"&&remote.Problems==0&&remote.Report().Contains("exFAT")&&
         !remote.Report().Contains(Path.GetFileName(storage.Root))&&!remote.Report().Contains(root),"diagnostics use marked exFAT profile and redact identity");
       var save=Path.Combine(root,"user-data-backup.zip");
       Expect(SoloBackup.Create(remote.Storage.ConfirmSolo(game),save)>=1,"backup reads only the selected external profile");
       Block(()=>BotSession.Dispatch(db,listed,dir82,false,false,state,PrepareStub,s=>{}),"no FieldKit launch on an exFAT game");
       Expect(BotSession.Dispatch(db,listed,dir82,true,false,state,(d,g,cmd)=>cmd,s=>{})==BotSession.Panel,"0.8.2 panel stub permits profile management only");
       var extDll=Path.Combine(ext,"dinput8.dll");
       File.Copy(local81,extDll,true);
       var mixed=Plan();
       var mixedScan=Checkup.Scan(game,select,null,false,null,0,0,0,null);
       Expect(mixed.Kit==later&&mixed.SoloIssue!=null&&!mixed.Ready&&mixed.SoloDll.Code=="VERSION"&&mixedScan.Layout.Different&&
         mixedScan.Steps.Any(s=>s.Contains("与 exFAT")),"auto-discovered 0.8.2 is not a match for external 0.8.1 even with shared MSK");
       Block(()=>BotSession.Dispatch(db,mixed,dir82,true,false,state,(d,g,cmd)=>{invokes++;return cmd;},s=>{}),"wrong external version rejects panel");
       Block(()=>BotSession.Dispatch(db,listed,dir82,true,false,state,(d,g,cmd)=>{invokes++;return cmd;},s=>{}),"last-minute external DLL change rejects panel");
       Expect(invokes==0,"mixed external version did not reach any real or stubbed controller");
       File.Copy(local82,extDll,true);
       File.WriteAllText(mark,"wrong");
       Block(()=>remote.Storage.ConfirmSolo(game),"changed marker stops stale backup");
       Block(()=>BotSession.Dispatch(db,listed,dir82,true,false,state,(d,g,cmd)=>cmd,s=>{}),"changed marker stops panel dispatch");
       var wrong=Checkup.Scan(game,select,zip82,false,null,0,0,0,null);
       Expect(!wrong.HasSolo&&wrong.Storage.Issue!=null&&wrong.Layout.Copies==0&&wrong.AI==null,"unmarked external mode never scanned as active");
     }finally{AlphaStorage.TestExFat=null;}
     BotLocation.Save(home,game,dir82,false);
     foreach(string code in new[]{"SECURITY","CRC"}){
       void MustPause(Action run,string label){
         string reason=null;
         try{run();}catch(IOException failure){reason=Probe.ErrorCode(failure);}
         Expect(reason==code,label+" blocks fallback on "+code);
       }
       try{
         Probe.TestCode=code;Probe.TestFolder=dir82;
         MustPause(()=>Plan(),"remembered location");
         MustPause(()=>BotLocation.Save(home,game,dir82,false),"manual folder");
         var reportStop=Checkup.Scan(game,select,null,false,null,0,0,0,null);
         Expect(reportStop.Last==code&&reportStop.Frost==null&&reportStop.Layout==null,"diagnostic stops while looking for saved patch "+code);
         Probe.TestFolder=solo;
         MustPause(()=>SoloBackup.Create(solo,Path.Combine(root,"skipped.zip")),"backup");
         MustPause(()=>AlphaStorage.Locate(game).ConfirmSolo(game),"pre-backup revalidation");
       }finally{Probe.TestCode=Probe.TestFolder=null;}
     }
     Expect(fingerprints.SequenceEqual(inputs.Select(Store.Sha)),"three supplied AI archives unchanged");
   }finally{older.Bot=later.Bot=basePin;UserData.TestProfile=prev;}
 }
}
}
#endif
