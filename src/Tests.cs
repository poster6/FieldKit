// FieldKit · 第一作者　GPT-6.3 Astra    联合作者　开个玩啸（B 站）
#if FIELDKIT_TEST
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Web.Script.Serialization;
namespace FieldKit{
class Tests{
 static void Check(bool ok,string why){if(!ok)throw new Exception(why);}
 public static int StopFixture(string dir){
   if(!File.Exists(Path.Combine(dir,"isolated.qa")))return 2;
   var store=new Store(Path.Combine(dir,"test.json"));store.Open();
   if(!Store.Same(store.Game,Path.Combine(dir,"Game")))return 3;
   var imp=new Batch(store);store.Import(Path.Combine(dir,"Interrupted.fbmod"),imp.Plan);
   Environment.Exit(42);return 4;
 }
 public static int Run(string dir){
  dir=Path.GetFullPath(dir);
  var src=new Store(Environment.GetEnvironmentVariable("FIELDKIT_TEST_CONFIG"));src.Open();
  Check(!Directory.Exists(dir),"Use an empty, new test path");
  string fake=Path.Combine(Path.GetFullPath(dir),"Game"), mods=Path.Combine(fake,"FrostyModManager","Mods","bf1");
  Directory.CreateDirectory(mods);
  string cfg=Path.Combine(dir,"test.json");
  var doc=new {Games=new {bf1=new {GamePath=fake,Options=new{SelectedPack=src.Current},Packs=src.Packs}}};
  File.WriteAllText(cfg,new JavaScriptSerializer().Serialize(doc));
  foreach(var m in src.Mods)File.Copy(Path.Combine(src.Dir,m.File),Path.Combine(mods,m.File));
  var s=new Store(cfg);s.Open();
  var report=new List<string>();
  Check(Station.Allowed("https://passport.bilibili.com/login")&&!Station.Allowed("https://www.bilibili.com.example.org/")&&!Station.Allowed("https://user@space.bilibili.com/")&&!Station.Allowed("http://t.bilibili.com/"),"website origin");
  var post=new Station.Row{id="1234567890123456",body="连夜修复 v0.5.2：更新 bf1_retail_bot。"};
  var item=Station.Parse(post,"MSK");
  item.Match(s,"v0.8.1","v0.5.1");
  Check(item.Update&&!item.CanGet&&item.Tag=="v0.5.2","new MSK release");
  post.body+="旧版 v0.4.9";Check(Station.Parse(post,"MSK").Tag=="待核实","multiple versions");
  post.body="BF1BOT AI 优化补丁 v0.8.1";item=Station.Parse(post,"AI 动态");item.Match(s,"v0.8.1","v0.5.1");
  Check(!item.Update&&item.Local=="v0.8.1","AI same version");
  var hit=new Station.Row{id="BV1nHUpzTEV8",uid="123",title="战地1离线人机v0.9.9更新"};
  item=Station.Parse(hit,"video");item.Match(s,"v0.8.1","v0.5.1");Check(!item.Update&&!item.CanGet,"unverified author");
  hit.uid="519603070";item=Station.Parse(hit,"video");item.Match(s,"v0.8.1","v0.5.1");Check(item.Update&&!item.CanGet,"verified video");
  var actual=new Station.Row{id="BV1ptScz2EFa",title="MSK离线人机优化V0.8.1，适配了V0.5.1",body="链接 https://wwbfv.lanzouu.com/example"};
  item=Station.Parse(actual,"AI 动态");
  Check(item!=null&&item.Tag=="v0.8.1"&&item.Repo=="AI 动态","mixed title and URL containing bfv");
  actual.title="BF1BOT-AI-3.6.14优化版正式发布";item=Station.Parse(actual,"AI 动态");item.Match(s,"v0.8.1","v0.5.1");
  Check(!item.Update,"legacy AI branch");
  var opus=Station.Parse(new Station.Row{id="feed",title="bf1人机v0.5.1更新",body="发布说明 v0.5.1"},"MSK");
  Check(opus.Repo=="MSK"&&opus.Tag=="v0.5.1"&&opus.Page.EndsWith("/519603070/dynamic"),"opus fallback");
  hit.id="invalid";Check(Station.Parse(hit,"video")==null,"reject invalid video");
  report.Add("PASS: Bilibili navigation, authors, versions, video and source-only links");
  string feed=@"{""code"":0,""data"":{""items"":[{""id_str"":""1234567898765432"",""modules"":{""module_author"":{""mid"":456388089},""module_dynamic"":{""major"":{""archive"":{""title"":""MSK离线人机优化V0.8.1，适配了V0.5.1""}}}}}]}}";
  Func<string,bool,List<Entry>> parseFeed=(data,ai)=>Net.DynamicFeed(ai,Net.Json().Deserialize<Dictionary<string,object>>(data));
  var release=parseFeed(feed,true).Single();
  release.Match(s,"v0.7.9","v0.5.1");
  Check(release.Tag=="v0.8.1"&&release.Update,"anonymous AI video update");
  Check(!parseFeed(feed,false).Any(),"reject unrelated author");
  Check(parseFeed(feed.Replace("优化V0.8.1","优化"),true).Single().Tag=="待核实","compatibility alone");
  var basePost=parseFeed(feed.Replace("456388089","519603070").Replace("MSK离线人机优化V0.8.1，适配了V0.5.1","战地1离线人机 v0.5.1 更新"),false).Single();
  basePost.Match(s,"v0.8.1","v0.5");Check(basePost.Update&&basePost.Tag=="v0.5.1","MSK update");
  report.Add("PASS: anonymous publisher feeds, video metadata, author and compatibility filtering");
  var basic=new Options();
  Check(!basic.Ready&&!basic.Auto&&!basic.Cli&&basic.Mode=="basic","basic default");
  var ds=new Options{Mode="deepseek",Endpoint=Options.DeepURL,Model="deepseek-flash"};
  Check(ds.Api().AbsoluteUri==Options.DeepURL,"deepseek preset");
  ds.Endpoint="https://example.org/v1";
  bool rejected=false;try{ds.Api();}catch(IOException){rejected=true;}
  Check(rejected,"deepseek only at official endpoint");
  string device="MSK v0.5.1 · AI v0.8.1 · Frosty 1.0.6.3";
  Check(Catalog.HasVersionEvidence(device,"MSK v0.5.1. AI 0.8.1."),"published versions");
  Check(!Catalog.HasVersionEvidence(device,"MSK v0.5.10 AI 0.8.1"),"exact versions");
  Check(!Catalog.HasVersionEvidence(device.Replace("v0.5.1","未知"),"AI 0.8.1 Frosty 1.0.6.3"),"unknown MSK");
  var cli=new Options{Mode="codex"};
  Check(cli.Cli&&cli.Ready&&cli.Key==""&&!cli.Auto,"codex no API");
  var rest=Net.Json().Deserialize<Options>(Net.Json().Serialize(cli));
  Check(rest.Mode=="codex"&&rest.Cli,"settings roundtrip");
  report.Add("PASS: basic default, DeepSeek endpoint, CLI key-free settings, mode persistence");
  foreach(string name in s.Packs.Keys.ToList()){
   s.Open(name);src.Open(name);
   Check(s.Spec()==src.Spec()&&s.Conflicts==src.Conflicts,"roundtrip "+name);
   int overlaps=0;foreach(var m in s.Active)foreach(var pair in m.Overlaps)overlaps+=pair.Value.Count;
   report.Add(name+" enabled="+s.Active.Count()+" conflicts="+s.Conflicts+" overlaps="+overlaps/2+" status="+src.Built());
  }
  s.Open();string orig=s.Spec();var a=s.Active.First();Check(s.Move(a,1),"move");var order=s.Spec();
  Check(s.Dirty&&order!=orig,"dirty");
  string from=Store.Sha(cfg);string bak=s.Save("Fixture-copy");Check(Store.Sha(bak)==from,"backup");
  Check(s.Spec()==order,"order");s.Active.First().On=false;
  string disabled=s.Spec();var second=s.Save(s.Current);
  Check(s.Spec()==disabled,"toggle");
  s.RestorePreview(second);Check(s.Dirty&&s.Spec()==order,"restore preview");
  s.Open();Check(s.Spec()==orig,"source unchanged");
  var file=Path.Combine(s.Dir,s.Mods.First().File);string temp=Path.Combine(dir,"new test.fbmod");File.Copy(file,temp);
  bool blocked=false;try{s.Import(temp);}catch(IOException){blocked=true;}Check(blocked,"duplicate");
  var off=s.Mods.First(x=>!x.Listed);string name2=off.File;
  string other=Path.Combine(dir,name2);File.Move(Path.Combine(s.Dir,name2),other);s.Open();
  int count=s.Mods.Count;s.Import(other);Check(s.Mods.Count==count+1&&!s.Mods.Last().On,"import");
  s.Open();var secondOff=s.Mods.Last(x=>!x.Listed);
  string outside=Path.Combine(dir,"Fixture_0.3.fbmod");File.Move(Path.Combine(s.Dir,secondOff.File),outside);s.Open();
  var job=new InstallJob(s);
  var x1=new Entry{Repo="owner/sample",Tag="0.3",Asset=Path.GetFileName(outside),Hash=Store.Sha(outside),Bytes=new FileInfo(outside).Length,Url="https://github.com/owner/sample/releases/download/0.3/Fixture_0.3.fbmod"};
  Check(x1.CanGet,"URL");x1.Url=x1.Url.Replace("github.com","invalid.com");Check(!x1.CanGet,"bad host");
  var zip=Path.Combine(dir,"example.zip");
  using(var z=new System.IO.Compression.ZipArchive(File.Create(zip),System.IO.Compression.ZipArchiveMode.Create)){
   using(var output=z.CreateEntry("one/ExampleMod.fbmod").Open())using(var f=File.OpenRead(outside))f.CopyTo(output);
  }
  var zipEntry=new Entry{Asset="example.zip",Hash=Store.Sha(zip),Bytes=new FileInfo(zip).Length};
  blocked=false;try{InstallJob.Verify(zip,new Entry{Asset="example.zip",Hash="bad",Bytes=zipEntry.Bytes});}catch(IOException){blocked=true;}
  Check(blocked,"digest check");
  report.Add(job.Add(zipEntry,zip));Check(job.Imported.Count==1,"automatic import");
  job.Finish();Check(job.NewName!=""&&s.Packs.ContainsKey(job.NewName),"new pack");s.Open();Check(s.Spec()==orig,"original preserved");
  var dual=Path.Combine(dir,"mixed.zip");
  using(var z=new System.IO.Compression.ZipArchive(File.Create(dual),System.IO.Compression.ZipArchiveMode.Create)){
   z.CreateEntry("setup.exe");z.CreateEntry("mod.fbmod");
  }
  var mixed=new Entry{Asset="mixed.zip",Hash=Store.Sha(dual),Bytes=new FileInfo(dual).Length};
  Check(job.Add(mixed,dual).StartsWith("仅下载"),"mixed blocked");
  if(!int.TryParse(Environment.GetEnvironmentVariable("FIELDKIT_TEST_PORT"),out int port))port=18496;
  var op=new Options{Mode="api",Endpoint="http://127.0.0.1:"+port+"/v1",Model="mock",Key=Options.Encode("sample-key")};
  Check(op.Decode()=="sample-key"&&op.Key!="sample-key","DPAPI");
  var entries=new List<Entry>{new Entry{Title="Sample",Body="Support MSK 0.5.1"}};
  int done=Net.Explain(op,entries,"test",System.Threading.CancellationToken.None).GetAwaiter().GetResult();
  Check(done==1&&entries[0].Notes=="OK"&&entries[0].Url==""&&entries[0].Evidence=="Support MSK 0.5.1","AI mock");
  report.Add("PASS: download URL, bad digest, ZIP import, new scheme, mixed archive, key protection, mock chat");
  File.AppendAllText(cfg," ");blocked=false;try{s.Save(s.Current);}catch(IOException){blocked=true;}Check(blocked,"stale");
  Check(Store.Sha(src.Config)==src.Stamp,"live config");
  report.Add("PASS: profile, order, toggle, backup, import, duplicate, concurrent edit, original unchanged");
  s.Open();
  string proposed="FK_20261222_224212_000";s.Save(proposed,true);
  string startStamp=Store.Sha(cfg);string prev=s.Spec();
  blocked=false;try{s.Save(proposed,true);}catch(IOException){blocked=true;}
  Check(blocked&&Store.Sha(cfg)==startStamp,"same pack name");
  string nextName=InstallJob.FreshName(s,proposed);
  Check(nextName==proposed+"_2","name suffix");
  s.Active.First().On=false;s.Save(nextName,true);
  Check((string)s.Packs[proposed]==prev&&s.Spec()!=prev,"original preserved on collision");
  report.Add("PASS: exact name collision, create-only, original pack intact");
  s.Open();startStamp=Store.Sha(cfg);
  string changedPath=Path.Combine(s.Dir,s.Active.First().File);
  byte[] originalBytes=File.ReadAllBytes(changedPath);
  var changed=(byte[])originalBytes.Clone();changed[changed.Length-1]^=1;
  File.WriteAllBytes(changedPath,changed);
  blocked=false;try{s.Save(s.Current);}catch(IOException){blocked=true;}
  Check(blocked&&Store.Sha(cfg)==startStamp,"same size changed file");
  File.WriteAllBytes(changedPath,originalBytes);
  string tmpMissing=Path.Combine(dir,"detached.fbmod");File.Move(changedPath,tmpMissing);
  blocked=false;try{s.Save(s.Current);}catch(IOException){blocked=true;}
  Check(blocked&&Store.Sha(cfg)==startStamp,"missing active");File.Move(tmpMissing,changedPath);
  report.Add("PASS: same-size content damage and missing active package blocked");
  string cfg2=Path.Combine(dir,"exe-config.json");
  var alt=new {Games=new {bf1=new {GamePath=Path.Combine(fake,"bf1.exe"),Options=new{SelectedPack=s.Current},Packs=s.Packs}}};
  File.WriteAllText(cfg2,new JavaScriptSerializer().Serialize(alt));var altStore=new Store(cfg2);altStore.Open();
  string altSpec=altStore.Spec();altStore.Active.First().On=false;var backup=altStore.Save(altStore.Current);
  altStore.RestorePreview(backup);Check(altStore.Spec()==altSpec&&altStore.Dirty,"restore exe");
  report.Add("PASS: directory and bf1.exe restore previews");
  var scratch=s.Mods.First(m=>!m.Listed&&!s.Packs.Values.Any(v=>((string)v).Contains(m.File+":")));
  string ext=Path.Combine(dir,"Interrupted.fbmod"),dest=Path.Combine(s.Dir,Path.GetFileName(ext));
  File.Move(Path.Combine(s.Dir,scratch.File),ext);s.Open();
  var resource=new Entry{Asset="Interrupted.fbmod",Bytes=new FileInfo(ext).Length,Hash=Store.Sha(ext)};
  using(var j=new InstallJob(s)){
    j.Add(resource,ext);Check(Batch.Pending(s)&&File.Exists(dest),"journal intent");
    blocked=false;try{using(var rival=new Batch(s,true)){} }catch(IOException){blocked=true;}
    Check(blocked,"concurrent recovery");
    var bad=new Entry{Asset="broken.fbmod",Bytes=resource.Bytes,Hash="bad"};
    blocked=false;try{j.Add(bad,ext);}catch(IOException){blocked=true;}
    Check(blocked,"bad follow-up");
    j.Rollback();Check(!File.Exists(dest)&&File.Exists(ext)&&!Batch.Pending(s)&&Store.Sha(cfg)==startStamp,"failed batch rollback");
  }
  report.Add("PASS: incomplete import rolled back, original download kept, concurrent recovery refused");
  s.Open();File.WriteAllText(Path.Combine(dir,"isolated.qa"),"test");
  var pi=new System.Diagnostics.ProcessStartInfo(System.Reflection.Assembly.GetExecutingAssembly().Location,"--stop-fixture \""+dir+"\""){UseShellExecute=false,CreateNoWindow=true,WindowStyle=System.Diagnostics.ProcessWindowStyle.Hidden};
  using(var child=System.Diagnostics.Process.Start(pi)){Check(child.WaitForExit(15000)&&child.ExitCode==42,"interrupted import");}
  Check(File.Exists(dest)&&Batch.Pending(s),"restart pending");
  s.Open();using(var recovery=new Batch(s,true)){recovery.Recover();}
  Check(!File.Exists(dest)&&!Batch.Pending(s)&&Store.Sha(cfg)==startStamp,"restart rollback");
  s.Open();using(var pending=new Batch(s)){s.Import(ext,pending.Plan);}
  File.AppendAllText(dest,"changed");s.Open();using(var pending=new Batch(s,true)){pending.Recover();}
  Check(File.Exists(dest)&&Store.Sha(dest)!=resource.Hash,"changed preserved");
  File.Move(dest,Path.Combine(dir,"changed.fbmod"));s.Open();
  using(var pending=new Batch(s)){s.Import(ext,pending.Plan);s.Mods.Last().Listed=true;s.Save("Committed",true);}
  s.Open();using(var pending=new Batch(s,true)){pending.Recover();}
  Check(File.Exists(dest)&&!Batch.Pending(s),"commit survived interrupted cleanup");
  Check(Store.Sha(src.Config)==src.Stamp,"live config unchanged");
  report.Add("PASS: abrupt child exit, restart, preserve externally changed and committed files");
  foreach(string layout in new[]{"空库 空格","测试目录_纯中文","English Folder"}){
    string root=Path.Combine(dir,layout);string lib=Path.Combine(root,"FrostyModManager","Mods","bf1");Directory.CreateDirectory(lib);
    string config=Path.Combine(root,"Case.json");var data=new{Games=new{bf1=new{GamePath=layout=="English Folder"?Path.Combine(root,"bf1.exe"):root,Options=new{SelectedPack="Default"},Packs=new{Default=""}}}};
    File.WriteAllText(config,new JavaScriptSerializer().Serialize(data));
    var check=new Store(config);check.Open();Check(!check.Mods.Any()&&!check.Dirty,"empty");
    check.Import(ext);check.Mods.Single().On=true;var b=check.Save("编辑方案 1",true);Check(check.Active.Count()==1&&File.Exists(b),"paths");
    check.Open("Default");Check(check.Active.Count()==0,"unselected profile");
    check.RestorePreview(b);Check(!check.Dirty,"restore default");
    using(check.Writer()){blocked=false;try{check.Save("collision",true);}catch(IOException){blocked=true;}Check(blocked,"writer exclusion");}
    using(var t=new Batch(check)){t.Plan("NotMoved.fbmod",resource.Hash);}
    using(var t=new Batch(check,true)){t.Recover();}Check(!Batch.Pending(check),"interrupted before move");
  }
  report.Add("PASS: empty library, Unicode and space paths, exe path, competing saves, interrupted pre-move");
  File.WriteAllLines(Path.Combine(dir,"result.txt"),report);
  return 0;
 }
}
}
#endif
