#if FIELDKIT_TEST
// FieldKit · 第一作者 GPT-6.3 Astra  联合作者 开个玩啸（B 站）
using System;
using System.IO;
using System.Linq;
using System.Threading;
namespace FieldKit {
static class BotTests {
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
 internal static int Run(string game,string alpha4,string alpha51,string readOnly){
   string temp=Path.Combine(Path.GetTempPath(),"FieldKit-Bot-QA-"+Guid.NewGuid().ToString("N"));
   var home=Path.Combine(temp,"工具 Home");Directory.CreateDirectory(temp);
   try{
    var db=new Store(Path.Combine(game,"standalone.json"));db.Open();
    if(!Store.Same(db.Game,game)||File.ReadAllText(Path.Combine(game,"bf1.exe")).Trim()!="test fixture only")throw new IOException();
    var empty=BotPlan.Inspect(game,home);
    Expect(!empty.Installed&&!empty.CanStart,"fresh game cannot launch prematurely");
    var live=BotPlan.Inspect(readOnly,home);
    Expect(live.Kit==BotKit.Alpha51&&live.CanStart&&live.Ready,"read-only detection of installed 0.5.1 with 0.8.1");
    var original=Path.Combine(temp,"controller",".gui_state.json");Directory.CreateDirectory(Path.GetDirectoryName(original));
    foreach(var src in new[]{alpha4,alpha51}){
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
