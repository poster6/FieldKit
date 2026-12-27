#if FIELDKIT_TEST
// FieldKit · 第一作者 GPT-6.3 Astra  联合作者 开个玩啸（B 站）
using System;
using System.IO;
using System.Linq;
namespace FieldKit {
static class DeployTests {
 static void Check(bool ok,string reason){if(!ok)throw new Exception(reason);}
 static void Denied(Action command,string reason){try{command();}catch(IOException){return;}throw new Exception(reason);}
 internal static int Formats(string root){
   root=Path.GetFullPath(root);Store.Regular(root);
   Check(Path.GetFileName(root).StartsWith("FieldKit-QA-Issue1-")&&File.ReadAllText(Path.Combine(root,"bf1.exe")).Trim()=="QA only - Not an executable","Dedicated test root required");
   var config=Path.Combine(root,"standalone.json");
   if(!File.Exists(config))FirstRun.Create(config,root);
   var db=new Store(config);db.Open();
   Check(db.Independent&&Store.Same(root,db.Game)&&db.LinkedDir==null,"standalone test only");
   foreach(string file in new[]{"MP18-QA-v4.fbmod","MP18-QA-v5.fbmod","Effect-v5.fbmod"})
     if(!File.Exists(Path.Combine(db.Dir,file)))db.Import(Path.Combine(root,"Mods",file));
   db.Open();
   var four=db.Mods.Single(x=>x.File=="MP18-QA-v4.fbmod");
   var five=db.Mods.Single(x=>x.File=="MP18-QA-v5.fbmod");
   var other=db.Mods.Single(x=>x.File=="Effect-v5.fbmod");
   Check(four.Format==4&&five.Format==5&&four.Issue==""&&five.Issue==""&&other.Issue=="","parse");
   Check(four.Assets.Count==1&&four.Assets.All(x=>five.Assets[x.Key]==x.Value)&&four.Version==five.Version,"identical EBX map");
   var saved=new[]{four,five,other};var target=DeployPack.Target(db);
   void Build(params Mod[] active){
     db.Mods=active.ToList();
     foreach(var item in active)item.On=true;
     db.Compare();
     DeployPack.Run(db,Console.Error.WriteLine);
     Check(DeployPack.Matches(db),"manifest and order");
     Console.Error.WriteLine("PASS "+string.Join(" + ",active.Select(x=>x.File)));
   }
   // Persist, reopen and check a mixed selection before running the real builder.
   four.On=true;other.On=true;five.On=false;
   db.Mods=saved.ToList();db.Compare();db.Save("MixedQA",true);
   var reopened=new Store(config);reopened.Open("MixedQA");
   Check(reopened.Active.Select(m=>m.Format).SequenceEqual(new[]{4,5})&&reopened.Active.All(m=>m.Issue==""),"persisted mixed selection");
   Console.Error.WriteLine("PASS mixed selection saved and reopened");
   Build(five);
   string[] PatchDigests()=>Directory.GetFiles(Path.Combine(target,"Patch"),"*",SearchOption.AllDirectories)
     .Where(f=>!f.EndsWith(".cas",StringComparison.OrdinalIgnoreCase)&&!f.EndsWith("mods.json",StringComparison.OrdinalIgnoreCase))
     .OrderBy(f=>f).Select(Store.Sha).ToArray();
   var control=PatchDigests();
   Build(four);
   Check(control.SequenceEqual(PatchDigests()),"equivalent v4/v5 patch tables differ");
   Console.Error.WriteLine("PASS equivalent patch tables");
   Build(four,other);
   Build(other,four);
   var previous=Path.Combine(root,"ModData",".fieldkit-previous");
   string State()=>string.Join("|",new[]{target,previous}.SelectMany(d=>new[]{Store.Sha(Path.Combine(d,".fieldkit-v1.txt")),Store.Sha(Path.Combine(d,@"Patch\mods.json"))}));
   var before=State();var original=File.ReadAllBytes(Path.Combine(db.Dir,four.File));
   var bad=Path.Combine(root,"Bad-v4.fbmod");
   void Reject(byte[] data,string why){
     File.WriteAllBytes(bad,data);
     var broken=Mod.Read(bad);broken.On=true;
     Check(broken.Issue!=""&&broken.Digest==""&&broken.Assets.Count==0,why);
     db.Mods.Add(broken);
     try{DeployPack.Run(db,s=>{throw new Exception("unexpected builder");});throw new Exception("invalid accepted");}
     catch(IOException ex){Check(ex.Message.Contains(broken.File)&&ex.Message.Contains("未部署"),"missing error details");}
     db.Mods.Remove(broken);
     Check(before==State()&&DeployPack.Matches(db),"deployment changed");
     Console.Error.WriteLine("PASS "+why);
   }
   Reject(original.Take(36).ToArray(),"truncated metadata");
   Reject(original.Take(original.Length-1).ToArray(),"truncated data");
   var wrong=(byte[])original.Clone();wrong[25]=(byte)'x';Reject(wrong,"wrong game");
   var corrupt=(byte[])original.Clone();corrupt[8]=5;Reject(corrupt,"spoofed v5 header");
   var fake4=File.ReadAllBytes(Path.Combine(db.Dir,five.File));fake4[8]=4;Reject(fake4,"spoofed v4 header");
   var old=(byte[])original.Clone();old[8]=3;Reject(old,"unsupported v3");
   Reject(new byte[24],"unknown legacy");
   foreach(var m in saved)Check(Store.Sha(Path.Combine(db.Dir,m.File))==m.Digest&&Store.Sha(Path.Combine(root,"Mods",m.File))==m.Digest,"input changed");
   Check(!Directory.GetDirectories(Path.Combine(root,"ModData"),".fk-*").Any(),"staging leftovers");
   DeployPack.Undo(db);
   db.Mods=new[]{four,other}.ToList();
   Check(DeployPack.Matches(db),"prior order not restored");
   Console.Error.WriteLine("PASS rollback, input hashes, failed deployments retained both manifests");
   return 0;
 }
 // Continue on the disposable copy from Formats. No game, launcher or controller.
 internal static int Resources(string root,bool project=false){
   root=Path.GetFullPath(root);Store.Regular(root);
   Check(Path.GetFileName(root).StartsWith("FieldKit-QA-Issue1-")&&File.ReadAllText(Path.Combine(root,"bf1.exe")).Trim()=="QA only - Not an executable","Disposable root required");
   var config=Path.Combine(root,"standalone.json");var db=new Store(config);db.Open();
   Check(db.Independent&&Store.Same(root,db.Game)&&db.LinkedDir==null&&DeployPack.Matches(db),"unexpected library");
   var source=Path.Combine(root,"Mods");var target=DeployPack.Target(db);
   var previous=Path.Combine(root,"ModData",".fieldkit-previous");
   string Stamp()=>string.Join("|",new[]{target,previous}.SelectMany(d=>new[]{Store.Sha(Path.Combine(d,".fieldkit-v1.txt")),Store.Sha(Path.Combine(d,@"Patch\mods.json"))}));
   foreach(var f in Directory.GetFiles(source,"*.fbmod").OrderBy(x=>x))
     if(!File.Exists(Path.Combine(db.Dir,Path.GetFileName(f))))db.Import(f);
   db.Open("MixedQA");
   var items=db.Mods.ToArray();
   Mod Named(string name)=>items.Single(m=>m.File==name);
   void Enable(params Mod[] mods){
     db.Mods=mods.ToList();foreach(var m in db.Mods)m.On=true;db.Compare();
   }
   void Build(string why,params Mod[] mods){
     Enable(mods);DeployPack.Run(db,Console.Error.WriteLine);
     Check(DeployPack.Matches(db),why);
     Console.Error.WriteLine("PASS "+why);
   }
   var v4=Named("MP18-QA-v4.fbmod");
   var extra=items.Where(m=>m.File.StartsWith("Project-")).OrderBy(m=>m.File).ToArray();
   if(project){
     Check(extra.Any(),"project workload expected");
     Check(extra.All(m=>m.Issue==""&&m.Assets.Count>0),"real source read");
     Console.Error.WriteLine("PASS project imports "+extra.Length+" packages / "+extra.Sum(m=>m.Assets.Count)+" indexed edits");
     Enable(extra);db.Save("ProjectQA",true);
     App.DeployFromHome(db,root,extra.Select(m=>m.File).ToArray());
     db.Open("ProjectQA");Check(DeployPack.Matches(db),"real saved selection mismatch");
     Console.Error.WriteLine("PASS project plan reopened with matching deployment");
     return 0;
   }
   if(items.Any(m=>m.File=="Single.fbmod")){
     var single=Named("Single.fbmod");Check(single.NeedsLocalization,"missing localization");
     Build("localized v5 with two text targets",single);
     Build("v4 and two v5 localization edits in order",v4,Named("A.fbmod"),Named("B.fbmod"));
     foreach(var bad in new[]{"Invalid.fbmod","BadTarget.fbmod"}){
       var before=Stamp();var selected=Named(bad);
       Enable(v4,selected);
       try{DeployPack.Run(db,Console.Error.WriteLine);throw new Exception("unexpected localization success "+bad);}
       catch(BuildFailure e){
         Console.Error.WriteLine("Observed "+e.Trace);
         Check(e.Phase=="MODS"&&e.FileName==bad&&e.Detail.StartsWith("LOC_")&&e.Digest==selected.Digest,"wrong localized failure "+e.Trace);
         var check=new Checkup{Failure=FailureAt.Build};
         check.InspectMods(db.Dir,db.Active.Select(m=>m.File).ToArray(),e,System.Threading.CancellationToken.None);
         Check(check.SamePackage==true&&check.Report().Contains(e.Trace)&&!check.Report().Contains(root)&&!check.Report().Contains(bad),"report scope");
         Console.Error.WriteLine("PASS captured "+e.Detail+" on #02 with redacted summary");
       }
       Check(before==Stamp(),"invalid localization changed deployment");
       Console.Error.WriteLine("PASS localization error preserved both deployments");
     }
     DeployPack.Undo(db);Enable(single);Check(DeployPack.Matches(db),"localization rollback");
     Console.Error.WriteLine("PASS restored single localized file after failed builds");
   }
   foreach(var m in items)Check(Store.Sha(Path.Combine(db.Dir,m.File))==m.Digest&&Store.Sha(Path.Combine(source,m.File))==m.Digest,"input mutation");
   Check(!Directory.GetDirectories(Path.Combine(root,"ModData"),".fk-*").Any(),"stage left on disk");
   Console.Error.WriteLine("PASS all imported package hashes unchanged and no abandoned stage");
   return 0;
 }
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
