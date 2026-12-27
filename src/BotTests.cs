#if FIELDKIT_TEST
// FieldKit · 第一作者 GPT-6.3 Astra  联合作者 开个玩啸（B 站）
using System;
using System.IO;
using System.Linq;
using System.Threading;
namespace FieldKit {
static partial class BotTests {
 static void Expect(bool ok,string label){if(!ok)throw new Exception(label);Console.Error.WriteLine("PASS  "+label);}
 static void Block(Action run,string name){try{run();}catch(IOException){Expect(true,name);return;}throw new Exception(name);}
 internal static int Fetch(){
   var root=Path.Combine(Path.GetTempPath(),"FieldKit-fetch-"+Guid.NewGuid().ToString("N"));
   try{
    var kit=BotKit.Alpha4;
    var actual=kit.Prepare(null,root,CancellationToken.None).GetAwaiter().GetResult();
    kit.Verify(actual);Expect(Directory.Exists(actual),"0.7.9 HTTPS download, pin and full directory verified");return 0;
   }finally{if(Directory.Exists(root))DeployPack.Clean(root);}
 }
 internal static int Run(string game,string alpha4,string alpha51,string readOnly,string dev82=null){
   string temp=Path.Combine(Path.GetTempPath(),"FieldKit-Bot-QA-"+Guid.NewGuid().ToString("N"));
   var home=Path.Combine(temp,"工具 Home");Directory.CreateDirectory(temp);
   try{
    var db=new Store(Path.Combine(game,"standalone.json"));db.Open();
    if(!Store.Same(db.Game,game)||File.ReadAllText(Path.Combine(game,"bf1.exe")).Trim()!="test fixture only")throw new IOException();
    var empty=BotPlan.Inspect(game,home);
    Expect(!empty.Installed&&!empty.CanStart,"fresh game cannot launch prematurely");
    if(dev82!=null){
      var next=BotKit.Identify(dev82);
      Expect(next.Version=="0.8.2"&&next.Msk=="0.5.1"&&next.Url==null,"specific 0.8.2 development ZIP, no download");
      Expect(next.Ai=="B092B88F00D644CB561AA3FE9214DACC59B49A6B360D556BB2259EC5BEE932EB","matches reported 423424-byte AI component");
      VersionMatrix(temp,alpha4,alpha51,dev82);
    }
    if(readOnly!="-"){
      var live=BotPlan.Inspect(readOnly,home);
      Expect(live.Kit==BotKit.Alpha51&&live.CanStart&&live.Ready,"read-only detection of installed 0.5.1 with 0.8.1");
    }
    string downloads=Path.Combine(temp,"自定义下载"),nested=Path.Combine(downloads,"离线模组","第二层");
    Directory.CreateDirectory(nested);
    var renamed=Path.Combine(nested,"玩家改名 (2).zip");
    File.Copy(alpha51,renamed);File.Copy(alpha4,Path.Combine(downloads,"旧版.zip"));
    var wrong=Path.Combine(downloads,BotKit.Alpha51.Folder+".zip");
    using(var f=File.Create(wrong))f.SetLength(BotKit.Alpha51.Bytes);
    var scan=new Locations.Scan(BotKit.Alpha51,false);
    scan.Search(downloads,1);
    Expect(scan.Source==null&&scan.Rejected&&scan.Other,"wrong version and same-size bogus ZIP rejected");
    var matched=BotPlan.Inspect(game,home,null,false,downloads);
    Expect(matched.Source==renamed&&!matched.CanStart,"renamed current ZIP wins among mixed versions");
    string steam=Path.Combine(temp,"Steam"),apps=Path.Combine(steam,"steamapps");
    Directory.CreateDirectory(apps);
    File.WriteAllText(Path.Combine(apps,"libraryfolders.vdf"),"\"libraryfolders\"\n{\n\"0\"\n{\n\"path\"  \""+game.Replace(@"\",@"\\")+"\"\n}\n}");
    Expect(Locations.Libraries(steam).Contains(game)&&Locations.ValidGame(game)&&!Locations.ValidGame(downloads),"custom Steam library and game layout");
    var solo=Path.Combine(temp,"BF1BOT_Alpha_Solo");Directory.CreateDirectory(solo);
    var issue=BotPlan.CheckSolo(solo,BotKit.Alpha51);
    Expect(new[]{"bf1bot.dll","dinput8.dll","config.txt","navigation.bf1pack"}.All(n=>issue.Contains(n)),"separate missing solo filenames");
    var mirror=Path.Combine(temp,"游戏副本");Directory.CreateDirectory(mirror);
    foreach(var n in new[]{@"bf1.exe",@"Patch\layout.toc",@"Data\layout.toc",@"Patch\initfs_Win32","config.txt"}){
      var f=Path.Combine(mirror,n);Directory.CreateDirectory(Path.GetDirectoryName(f));File.WriteAllText(f,"test");
    }
    // No game executable or DLL is copied into the isolated fixture.
    using(var f=File.Create(Path.Combine(mirror,"navigation.bf1pack")))f.SetLength(1024*1024);
    string broken=Path.Combine(mirror,"BF1BOT_Alpha_Solo");Directory.CreateDirectory(broken);
    File.WriteAllText(Path.Combine(broken,"config.txt"),"keep player config");
    var backupHash=Store.Sha(Path.Combine(broken,"config.txt"));
    Directory.CreateDirectory(Path.Combine(mirror,"MOD","中文二级目录","再一层"));
    var autoZip=Path.Combine(mirror,"MOD","中文二级目录","再一层","人机原版.zip");
    File.Copy(alpha51,autoZip);
    var partial=BotPlan.Fixture(mirror,home,null);
    Expect(partial.RootIssue==null&&partial.Installed&&partial.SoloIssue.Contains("bf1bot.dll")&&!partial.Ready&&!partial.CanStart,"incomplete solo blocks launch without mislabeling root MSK");
    Expect(partial.Source==autoZip&&Store.Sha(Path.Combine(broken,"config.txt"))==backupHash,"auto-detected nested archive and kept player config");
    Block(()=>BotPlan.Fixture(mirror,home,alpha4),"manual wrong AI version refused");
    var renamedHome=Path.Combine(temp,"自定义文件夹");
    var consoleDir=BotKit.Alpha51.Prepare(alpha51,renamedHome,CancellationToken.None).GetAwaiter().GetResult();
    var custom=Path.Combine(renamedHome,"自定义控制台");Directory.Move(consoleDir,custom);
    var tree=new Locations.Scan(BotKit.Alpha51,false);tree.Search(renamedHome,2);
    Expect(tree.Source==custom,"renamed extracted controller verified");
    var memory=Path.Combine(temp,"位置记录");
    BotLocation.Save(memory,mirror,custom,false);
    var fromDisk=BotPlan.Inspect(mirror,memory);
    Expect(Store.Same(fromDisk.Source,custom)&&fromDisk.Saved.Folder==custom,"remember directory on fresh inspect");
    Expect(!BotLocation.Load(memory,game).Any,"game-specific preferences");
    BotLocation.Save(memory,mirror,renamed,true);
    Expect(BotPlan.Inspect(mirror,memory).Source==renamed,"ZIP selection overrides saved folder");
    File.Move(renamed,renamed+".moved");
    var fallback=BotPlan.Inspect(mirror,memory);
    Expect(fallback.Source==autoZip&&fallback.Saved.Notice!=null,"missing ZIP falls back without blocking");
    File.Move(renamed+".moved",renamed);
    BotLocation.Save(memory,mirror,null,false);
    Expect(!BotLocation.Load(memory,mirror).Any&&File.Exists(renamed),"forget only removes pointer");
    var siblings=Path.Combine(temp,"bot");var fk=Path.Combine(siblings,"FieldKit");
    Directory.CreateDirectory(fk);
    var sibling=BotKit.Alpha51.Prepare(alpha51,siblings,CancellationToken.None).GetAwaiter().GetResult();
    var hunt=new Locations.Scan(BotKit.Alpha51,false);hunt.Siblings(fk);
    Expect(hunt.Source==sibling,"portable sibling layout");
    foreach(string part in new[]{"files","gui","scripts","tools"}){
      var sub=new Locations.Scan(BotKit.Alpha51,false);sub.Chosen(Path.Combine(sibling,part));
      Expect(sub.Source==sibling,"resolve controller from "+part);
    }
    var compared=PatchEvidence.CompareZip(alpha51,BotKit.Alpha51.Ai);
    Expect(compared.Contains("整包校验一致")&&compared.Contains("与单人 DLL 一致"),"real AI 0.8.1 comparison");
    Expect(PatchEvidence.CompareZip(alpha4,BotKit.Alpha4.Ai).Contains("与单人 DLL 一致"),"real AI 0.7.9 comparison");
    var log=Path.Combine(sibling,"gui","output.log");File.WriteAllText(log,"runtime");
    hunt=new Locations.Scan(BotKit.Alpha51,false);hunt.Siblings(fk);
    Expect(hunt.Source==sibling&&hunt.Isolate,"sidecar requires clean copy");
    Block(()=>BotKit.Alpha51.Verify(sibling),"no direct launch of folder with extras");
    var isolated=BotKit.Alpha51.Prepare(sibling,memory,CancellationToken.None).GetAwaiter().GetResult();
    BotKit.Alpha51.Verify(isolated);
    Expect(!File.Exists(Path.Combine(isolated,"gui","output.log"))&&File.Exists(log),"excluded log, kept original");
    File.AppendAllText(Path.Combine(sibling,"gui","server.py"),"test");
    hunt=new Locations.Scan(BotKit.Alpha51,false);hunt.Siblings(fk);
    Expect(hunt.Source==null&&hunt.Rejected&&hunt.Reason.Contains("server.py"),"changed file named and rejected");
    Block(()=>BotKit.Alpha51.Prepare(sibling,memory,CancellationToken.None).GetAwaiter().GetResult(),"tampering blocked despite clean cache");
    BotLocation.Save(memory,mirror,sibling,false);
    var result=BotPlan.Inspect(mirror,memory);
    Expect(result.Source!=sibling,"remembered location is never trusted blindly");
    File.WriteAllText(Path.Combine(custom,"extra.py"),"test");
    var invalid=new Locations.Scan(BotKit.Alpha51,false);invalid.Search(renamedHome,2);
    Expect(invalid.Source==null,"modified controller not selected");
    Directory.Move(custom,consoleDir);
    var repaired=BotKit.Alpha51.Prepare(alpha51,renamedHome,CancellationToken.None).GetAwaiter().GetResult();
    Expect(repaired!=consoleDir&&File.Exists(Path.Combine(consoleDir,"extra.py")),"corrupt cache kept, verified ZIP staged separately");
    var statePath=Path.Combine(temp,"state.json");File.WriteAllText(statePath,"{\"launch_profile\":\"none\",\"game_dir\":\"old\"}");
    var beforeHash=Store.Sha(statePath);
    using(var state=new SessionProfile(statePath,game,"none"))Expect(!File.ReadAllText(statePath).Contains("\"old\""),"temporary correction of stale game path");
    Expect(Store.Sha(statePath)==beforeHash,"original console path restored");

    var original=Path.Combine(temp,"controller",".gui_state.json");Directory.CreateDirectory(Path.GetDirectoryName(original));
    foreach(var src in new[]{alpha4,alpha51,dev82}.Where(x=>x!=null)){
     var kit=BotKit.Identify(src);string id=kit.Version+" ";
     var dir=kit.Prepare(src,home,CancellationToken.None).GetAwaiter().GetResult();
     kit.Verify(dir);Expect(Directory.Exists(dir),id+"ZIP and complete extracted file set");
     var plan=BotPlan.Inspect(game,home,src);
     Expect(plan.Kit==kit&&plan.Available&&!plan.Installed,id+"manual selection");
     int calls=0;Func<string,string,string,string> runner=(folder,g,op)=>{
       calls++;Expect(g==game&&folder==dir,id+"only test directory passed to stub");
       var command=BotSession.Command(folder,g,op);
       Expect(!command.UseShellExecute&&command.Arguments.EndsWith(op)&&command.Arguments.Contains("\""+game+"\""),id+"command quoting");
       if(op==BotSession.Launch)Expect(File.ReadAllText(original).Contains("\"none\""),id+"no implicit mod loading");
       return "ok";
     };
     Block(()=>BotSession.Dispatch(db,plan,dir,false,false,original,runner,s=>{}),id+"no launch with missing MSK");
     Expect(calls==0,id+"no process requested");
     BotSession.Dispatch(db,plan,dir,true,false,original,runner,s=>{});
     Expect(calls==1,id+"console only");
     plan.Installed=true;plan.Ready=true;
     File.WriteAllText(original,"{\"launch_profile\":\"custom:Original\",\"other\":2}");
     var old=Store.Sha(original);
     BotSession.Dispatch(db,plan,dir,false,false,original,runner,s=>{});
     Expect(old==Store.Sha(original)&&calls==2,id+"launch stub succeeded and restored state");
     Block(()=>BotSession.Dispatch(db,plan,dir,false,false,original,(a,b,c)=>{throw new IOException();},s=>{}),id+"launcher error");
     Expect(old==Store.Sha(original),id+"rollback after launch failure");
     Block(()=>BotSession.Dispatch(db,plan,dir,false,true,original,runner,s=>{}),id+"stale ModData blocked");
     plan.Ready=false;
     Block(()=>BotSession.Dispatch(db,plan,dir,false,false,original,(a,b,op)=>{
       Expect(op==BotSession.Install,id+"prepare requested before launch");
       return "test only";
     },s=>{}),id+"unsuccessful prepare postcheck prevents launch");
     File.WriteAllText(Path.Combine(dir,"extra.py"),"");
     Block(()=>kit.Verify(dir),id+"unexpected file blocked");
     File.Delete(Path.Combine(dir,"extra.py"));
     File.AppendAllText(Path.Combine(dir,"VERSION"),"x");
     Block(()=>kit.Verify(dir),id+"tampered kit blocked");
    }
    File.Delete(original);
    using(var state=new SessionProfile(original,game,"custom:FieldKit"))Expect(File.ReadAllText(original).Contains("custom:FieldKit"),"temporary custom scheme");
    Expect(!File.Exists(original),"clean state restored");
    File.WriteAllText(original,"{}");
    Block(()=>{using(var state=new SessionProfile(original,game,"none"))File.WriteAllText(original,"{\"new\":true}");},"concurrent controller edit detected");
    Expect(File.ReadAllText(original).Contains("new"),"concurrent edit retained");
    var bad=Path.Combine(temp,"fake.zip");File.WriteAllText(bad,"invalid");
    Block(()=>BotKit.Identify(bad),"incorrect archive rejected");
    return 0;
   }finally{DeployPack.Clean(temp);}
 }
}
}
#endif
