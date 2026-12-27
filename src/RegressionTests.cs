#if FIELDKIT_TEST
// FieldKit · 第一作者 GPT-6.3 Astra · 联合作者 开个玩啸（B 站）
using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Web.Script.Serialization;
namespace FieldKit {
partial class App {
 static void TestLegacy(string root,string config){
   Directory.CreateDirectory(Path.GetDirectoryName(FirstRun.Legacy));
   File.Copy(config,FirstRun.Legacy);var hash=Store.Sha(FirstRun.Legacy);
   var legacy=FirstRun.Inspect();
   Expect(legacy.Db!=null&&legacy.Db.OriginalFrosty&&legacy.Hint.Contains("只读")&&!File.Exists(LibraryHub.Live.Index),"existing Frosty found read-only");
   var old=new Store(FirstRun.Legacy);old.Open();
   Deny(()=>old.Save("FieldKit"),"original cannot be overwritten");
   Deny(()=>old.Save("Elsewhere",true),"direct legacy clone cannot be committed to original");
   Deny(()=>old.Import(Path.Combine(old.Dir,old.Active.First().File)),"original mode cannot import");
   Deny(()=>old.ReviewRemoval(old.Active.First()),"original mode cannot remove");
   old.Active.First().On=false;var wanted=old.Spec();
   string copy=old.CopyFrosty("副本",true);
   var adopted=FirstRun.Inspect();
   Expect(adopted.Db!=null&&adopted.Db.Independent&&adopted.Db.Config==copy&&adopted.Db.Dir==old.Dir&&adopted.Db.Current=="副本"&&adopted.Db.Spec()==wanted,"confirmed copy switches index and keeps pending selection");
   Expect(Store.Sha(FirstRun.Legacy)==hash&&adopted.Db.Packs.Count==2,"copy keeps original byte-for-byte");

   var a=new Store(config);a.Open();
   var b=new Store(config);b.Open();
   a.Backup=b.Backup=Path.Combine(root,"pending");Directory.CreateDirectory(a.Backup);
   b.LinkedDir=Path.Combine(root,"second");Directory.CreateDirectory(b.Dir);
   string oldJournal=Path.Combine(a.Backup,"import-pending.json");
   File.WriteAllText(oldJournal,new JavaScriptSerializer().Serialize(new Batch.Journal{Id=Guid.NewGuid().ToString("N"),Game=a.Game,Library=a.Dir}));
   string journalHash=Store.Sha(oldJournal);
   Expect(Batch.PendingHere(a)&&!Batch.PendingHere(b)&&!Batch.Pending(b),"journal of a different library does not lock switching");
   Deny(()=>{using(var wrong=new Batch(b,true))wrong.Recover();},"foreign recovery refused");
   using(var batch=new Batch(b))batch.Plan("absent.fbmod",new string('5',64));
   Expect(Batch.PendingHere(b)&&Batch.PendingHere(a),"independent installation records coexist");
   using(var own=new Batch(b,true))own.Recover();
   Expect(!Batch.Pending(b)&&Store.Sha(oldJournal)==journalHash,"recovery never modifies foreign record");
   using(var own=new Batch(a,true))own.Recover();
   Expect(!Batch.Pending(a)&&!Batch.Pending(b),"legacy recovery allowed only at correct library");
   File.WriteAllText(oldJournal,"{}");
   Expect(Batch.Pending(a)&&!Batch.PendingHere(a),"unknown record blocks file operations without trapping user");
   Deny(()=>{using(var wrong=new Batch(a,true))wrong.Recover();},"unknown record cannot be applied");
   Expect(File.ReadAllText(oldJournal)=="{}"&&Store.Sha(FirstRun.Legacy)==hash,"unreadable intent and old profile preserved");
 }
 void TestConnections(){
   NavigateTo(2);Mode("api",true);
   endpoint.Text="http://127.0.0.1:1/v1";model.Text="offline-check";password.Clear();
   auto.IsChecked=false;Tap(saveOnly);Idle();
   Expect(!busy&&!connected&&Options.Load().Mode=="api"&&testNote.Text.Contains("未连接"),"local-only API save completes without request");
   Mode("codex",true);Tap(saveOnly);Idle();
   Expect(!busy&&!connected&&Options.Load().Cli&&testNote.Text.Contains("未连接"),"CLI save without login or probe");
   for(int i=0;i<3;i++){NavigateTo(HomePage);NavigateTo(2);}
   Expect(statusCLI==""&&!busy,"repeated visits do not start CLI work");
   Mode("basic",true);Tap(saveOnly);Idle();
   Expect(!Options.Load().Ready,"basic mode needs no AI");
 }
 void TestDiagnosis(string root,Store db){
   var folder=Path.Combine(root,"comparisons");Directory.CreateDirectory(folder);
   string privateName="PRIVATE_MOD_918.fbmod",file=Path.Combine(folder,privateName);
   var samples=db.Active.Select(m=>Path.Combine(db.Dir,m.File)).ToList();
   File.Copy(samples[0],file);string sha=Store.Sha(file);
   var request=new[]{db.Game,folder,"stage",privateName};
   BuildFailure Problem(string detail,string location="MODS 1 RESOURCES ")=>
     new BuildFailure("PRIVATE_MODEL_KEY\nFK_IO IO "+location+detail,request,false,new[]{sha});
   var failure=Problem("LOC_TARGET");
   Checkup Read(BuildFailure item,CancellationToken token=default(CancellationToken)){
     var check=new Checkup{Failure=FailureAt.Build};
     check.InspectMods(folder,new[]{privateName},item,token);return check;
   }
   var same=Read(failure);var summary=Diagnosis.Explain(same);
   Expect(same.SamePackage==true&&summary.Title.Contains("合并游戏文本")&&!same.Mods[0].Warning,"valid headers can coexist with localization failure");
   string export=same.Report();
   Expect(export.Contains(summary.Title)&&export.Contains(summary.Next)&&export.Contains(summary.Evidence)&&export.Contains("LOC_TARGET"),"same conclusion in UI and feedback");
   Expect(!export.Contains(privateName)&&!export.Contains(folder)&&!export.Contains(sha)&&!export.Contains("PRIVATE_MODEL_KEY"),"no raw paths, file names, hashes of mods or builder output");
   var previous=File.GetLastWriteTimeUtc(file);var size=new FileInfo(file).Length;
   File.Copy(samples[1],file,true);File.SetLastWriteTimeUtc(file,previous);
   var replaced=Read(failure);
   Expect(new FileInfo(file).Length==size&&replaced.SamePackage==false&&!replaced.OrderChanged&&Diagnosis.Explain(replaced).Title.Contains("已有变化"),"same file name, size and write time cannot inherit failure");
   Expect(replaced.Report().Contains("同名文件内容已变"),"replaced package explained in text report");
   var order=new Checkup();
   order.InspectMods(db.Dir,db.Active.Select(m=>m.File).Reverse().ToArray(),failure,CancellationToken.None);
   Expect(order.OrderChanged&&Diagnosis.Explain(order).Evidence.Contains("旧方案"),"stale order never identifies new package as cause");
   var stop=Read(failure,new CancellationToken(true));
   Expect(stop.Stopped&&Diagnosis.Explain(stop).Link==AdviceLink.Recheck,"cancel never reports a pass");
   var crc=new Checkup{Last="CRC",Previous=failure,Stopped=true};
   Expect(Diagnosis.Explain(crc).Evidence.Contains("CRC"),"CRC outranks cancellation and history");
   var dupe=new Checkup{Manual=new ModAudit{Number="手选包",Error="非单文件"}};
   Expect(Diagnosis.Explain(dupe).Title.Contains("单独"),"manual-only findings are scoped");
   var warn=new Checkup();var audit=new ModAudit{Number="#04"};audit.Handlers["EBX 0x1"]=1;warn.Mods.Add(audit);
   Expect(Diagnosis.Explain(warn).Evidence.Contains("兼容性")&&Diagnosis.Explain(warn).Title.Contains("#04"),"unknown handler names a compatibility limit");
   var missing=new Checkup();missing.Mods.Add(new ModAudit{Number="#01",Error="MISSING"});
   Expect(Diagnosis.Explain(missing).Title.Contains("读不到"),"missing current mod is not called corrupt");
   var blocked=new Checkup{Last="DENIED"};
   Expect(Diagnosis.Explain(blocked).Title.Contains("拒绝"),"access refused has own advice");
   var baseline=new Checkup{Inspected=true,EnabledCount=3,HasSolo=true};baseline.InspectMods(db.Dir,db.Active.Select(m=>m.File).ToArray(),null,CancellationToken.None);
   Expect(!Diagnosis.Explain(baseline).Attention&&Diagnosis.Explain(baseline).Evidence.Contains("未实际构建"),"healthy report still states validation boundary");
   baseline.ConflictPairs=2;
   Expect(Diagnosis.Explain(baseline).Title.Contains("相同资源"),"resource overlaps are not a deployment verdict");
   baseline.Deep=new GameFiles.Result{Code="CRC"};
   Expect(Diagnosis.Explain(baseline).Evidence.Contains("CRC"),"disk result updates summary");
   var unknown=new Checkup{Previous=Problem("OTHER")};
   Expect(Diagnosis.Explain(unknown).Evidence.Contains("尚不能确定"),"unknown does not blame mod, user or manager");
   Expect(Diagnosis.Explain(new Checkup{Previous=Problem("INDEX","")}).Title.Contains("索引"),"index failure precedes mods");
   Expect(Diagnosis.Explain(new Checkup{Previous=Problem("WRITE","")}).Title.Contains("生成"),"resource write failure separated");
   Expect(Diagnosis.Explain(new Checkup{Previous=Problem("LOC_PLUGIN")}).Link==AdviceLink.Frosty,"localization plugin has dedicated action");
   Expect(Diagnosis.Explain(new Checkup{Previous=Problem("LOC_MIX")}).Title.Contains("冲突"),"localization conflict separated");
   Expect(Diagnosis.Explain(new Checkup{Fresh=true}).Link==AdviceLink.Patch,"no MSK is optional for resource-only use");
   RememberFailure(failure,FailureAt.Deployment,"IO");
   Expect(lastBuild==failure&&failedAt==FailureAt.Build,"build history recorded");
   RememberFailure(new IOException("secret"),FailureAt.StartAfterDeploy,"IO");
   var launch=new Checkup{Failure=failedAt,Last=lastIncident,Previous=lastBuild};
   Expect(lastBuild==null&&Diagnosis.Explain(launch).Title.Contains("已部署")&&Diagnosis.Explain(launch).Link==AdviceLink.Startup,"launch failure cannot undo successful resource build");
   RememberFailure(new IOException(),FailureAt.SaveAfterDeploy,"IO");
   Expect(Diagnosis.Explain(new Checkup{Failure=failedAt}).Title.Contains("保存"),"post-deployment save error has own guidance");
   ClearHistory();Expect(lastBuild==null&&lastIncident==null&&failedAt==FailureAt.None,"clear only operation evidence");
 }
}
}
#endif
