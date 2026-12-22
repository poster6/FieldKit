#if FIELDKIT_TEST
// FieldKit · 第一作者 GPT-6.3 Astra  联合作者 开个玩啸（B 站）
using System;
using System.IO;
using System.Linq;
namespace FieldKit {
static class DeployTests {
 static void Check(bool ok,string reason){if(!ok)throw new Exception(reason);}
 static void Denied(Action command,string reason){try{command();}catch(IOException){return;}throw new Exception(reason);}
 internal static int Run(string root){
   root=Path.GetFullPath(root);Store.Regular(root);
   Check(Path.GetFileName(root).StartsWith("FieldKit-QA-")&&File.ReadAllText(Path.Combine(root,"bf1.exe")).Trim()=="QA only - Not an executable","Dedicated test root required");
   var config=Path.Combine(root,"standalone.json");
   if(!File.Exists(config))FirstRun.Create(config,root);
   var db=new Store(config);db.Open();
   Check(db.Independent&&Store.Same(root,db.Game),"bootstrap");
   if(db.Mods.Count==0)foreach(string path in Directory.GetFiles(Path.Combine(root,"Mods"),"*.fbmod").OrderBy(p=>p))db.Import(path);
   Check(db.Mods.Count>=2,"fixtures");
   foreach(var m in db.Mods){Check(m.Issue=="",m.Issue);m.On=true;}
   db.Compare();db.Save(db.Current);
   var target=DeployPack.Target(db);
   if(!Directory.Exists(target)){
     Directory.CreateDirectory(target);
     Denied(()=>DeployPack.Run(db,Console.WriteLine),"foreign directory");
     Directory.Delete(target,false);
   }
   DeployPack.Run(db,Console.WriteLine);Check(DeployPack.Matches(db),"first deployment");Console.WriteLine("FIRST_OK");
   db.Active.Last().On=false;
   DeployPack.Run(db,Console.WriteLine);Check(DeployPack.Matches(db),"replacement");
   DeployPack.Undo(db);db.Open();Check(DeployPack.Matches(db),"rollback");
   var active=db.Active.First();active.Digest="changed";
   Denied(()=>DeployPack.Run(db,Console.WriteLine),"modified file");
   db.Open();Check(DeployPack.Matches(db),"failed operation affected active pack");
   Console.WriteLine("DEPLOY_PASS");return 0;
 }
}
}
#endif
