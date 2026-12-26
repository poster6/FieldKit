#if FIELDKIT_TEST
using System;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;
using System.Collections.Generic;
namespace FieldKit {
partial class App {
 static void RemovalCases(string root,Action<bool,string> test){
   string area=Path.Combine(root,"删除测试"),game=Path.Combine(area,"Game");
   string dir=Path.Combine(area,"共享模组库"),config=Path.Combine(area,"standalone.json");
   Directory.CreateDirectory(dir);Directory.CreateDirectory(game);
   const string name="试验 A.fbmod",other="试验 A2.fbmod";
   var source=Path.Combine(root,"resources-4-2.fbmod");
   string digest=Store.Sha(source),path=Path.Combine(dir,name);
   File.Copy(source,path);File.Copy(Path.Combine(root,"resources-5-9.fbmod"),Path.Combine(dir,other));
   var archive=Path.Combine(dir,"试验 A.archive");
   File.WriteAllText(archive,"keep");
   var deployment=Path.Combine(game,"ModData","FieldKit");
   Directory.CreateDirectory(deployment);var marker=Path.Combine(deployment,"marker");
   File.WriteAllText(marker,"keep");
   var packs=new Dictionary<string,string>{
     {"主方案",name+":True|"+other+":True"},{"备选",other+":True|试验 a.FBMOD:False"},{"无关",other+":False"}};
   string content=new JavaScriptSerializer().Serialize(new{Games=new{bf1=new{GamePath=game,FieldKitModDir=dir,Options=new{SelectedPack="主方案"},Packs=packs},other=new{Key=13}}});
   File.WriteAllText(config,content);
   var db=new Store(config);db.Open();
   var item=db.Mods.Single(m=>m.File==name);
   var plan=db.ReviewRemoval(item);
   test(plan.Profiles.Count==2&&plan.Profiles.Contains("主方案")&&plan.Profiles.Contains("备选")&&File.Exists(path)&&File.ReadAllText(config)==content,"review/cancel keeps active and disabled references");
   void Block(Action act,string label){
     bool blocked=false;
     try{act();}catch(IOException){blocked=true;}catch(UnauthorizedAccessException){blocked=true;}
     test(blocked,label);
   }
   item.On=false;Block(()=>db.RemoveMod(plan),"dirty selection protected");item.On=true;
   using(var gate=db.Writer())Block(()=>db.RemoveMod(plan),"parallel writer blocked");
   File.AppendAllText(config," ");
   Block(()=>db.RemoveMod(plan),"external config edit blocked");File.WriteAllText(config,content);
   File.AppendAllText(path,"changed");
   Block(()=>db.RemoveMod(plan),"source changed after preview blocked");
   File.Copy(source,path,true);
   byte[] different=File.ReadAllBytes(source);different[different.Length-1]^=1;
   File.WriteAllBytes(path,different);
   Block(()=>db.RemoveMod(plan),"same-size replacement refused");
   File.Copy(source,path,true);
   string pending=Path.Combine(db.Backup,"import-pending.json");
   File.WriteAllText(pending,"{}");
   Block(()=>db.RemoveMod(plan),"pending install prevents removal");
   File.Move(pending,pending+".saved");
   using(var held=File.Open(path,FileMode.Open,FileAccess.Read,FileShare.Read))
     Block(()=>db.RemoveMod(plan),"locked mod preserved");
   using(var held=File.Open(config,FileMode.Open,FileAccess.Read,FileShare.Read))
     Block(()=>db.RemoveMod(plan),"locked configuration aborts removal");
   test(Store.Sha(path)==digest&&File.ReadAllText(config)==content&&!db.Recycled().Any(),"rollback moves file back on commit failure");
   var dest=db.RemoveMod(plan);
   db.Open();
   test(!File.Exists(path)&&Store.Sha(dest)==digest&&db.Mods.Count==1&&db.Active.Single().File==other,"v4 moved, v5 remains enabled");
   test((string)db.Packs["备选"]==other+":True"&&(string)db.Packs["无关"]==other+":False"&&File.ReadAllText(config).Contains("\"Key\":13"),"only matching references removed across profiles");
   test(File.ReadAllText(archive)=="keep"&&File.ReadAllText(marker)=="keep"&&Store.Sha(source)==digest,"archive, deployed resources and source untouched");
   test(Directory.GetFiles(db.Backup,"manager_config-*.json").Any(f=>File.ReadAllText(f)==content),"original config backed up");
   var bin=db.Recycled().Single();
   test(bin.Name==name&&bin.Path==dest,"recycle listing after reload");
   var stamp=db.Stamp;
   File.WriteAllText(path,"new");
   Block(()=>db.RestoreMod(bin),"restore refuses name collision");
   test(File.ReadAllText(path)=="new"&&Store.Sha(dest)==digest,"collision keeps both files");
   File.Move(path,Path.Combine(dir,"other.keep"));
   Block(()=>db.RestoreMod(new Store.BinItem{Name=name,Path=source}),"foreign restore path refused");
   db.RestoreMod(bin);db.Open();
   test(db.Mods.Count==2&&!db.Mods.Single(m=>m.File==name).On&&db.Stamp==stamp&&Store.Sha(path)==digest&&!db.Recycled().Any(),"restore into library without overwriting profiles");
   var old=db.ReviewRemoval(db.Mods.Single(m=>m.File==name));
   db.RemoveMod(old);db.Open();
   test(db.Stamp==stamp&&db.Recycled().Count()==1,"unlisted package leaves config unchanged");
   db.RestoreMod(db.Recycled().Single());
   string bad=Path.Combine(dir,"broken.fbmod");File.WriteAllText(bad,"short");db.Open();
   var broken=db.Mods.Single(m=>m.File=="broken.fbmod");
   var brokenPlan=db.ReviewRemoval(broken);File.WriteAllText(bad,"other");
   Block(()=>db.RemoveMod(brokenPlan),"unparseable file also rechecked");
   db.RemoveMod(db.ReviewRemoval(broken));
   test(!File.Exists(bad)&&File.ReadAllText(db.Recycled().Single().Path)=="other","unparseable mod recoverable");
   test(!Store.ModFile(@"..\abc.fbmod")&&!Store.ModFile("test.dll")&&!Store.ModFile("test.fbmod.bak")&&!Store.ModFile("CON.fbmod"),"non-mod, device and traversal names refused");
 }
}
}
#endif
