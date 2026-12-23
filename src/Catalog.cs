// FieldKit · 第一作者　GPT-6.3 Astra    联合作者　开个玩啸（B 站）
using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;
using Dict=System.Collections.Generic.Dictionary<string,object>;
namespace FieldKit{
partial class Catalog {
 public readonly List<Entry> Items=new List<Entry>();
 public readonly List<string> Log=new List<string>();
 public int SourceCount,Explained;
 public string Device,When;
 internal static bool HasVersionEvidence(string device,string body){
   var parts=(device??"").Split('·');
   if(parts.Length<2)return false;
   foreach(string part in parts.Take(2)){
     var version=Regex.Match(part,@"\b[vV]?(\d+\.\d+(?:\.\d+){0,2})\b");
     if(!version.Success||!Regex.IsMatch(body??"",@"(?<![\d.])"+Regex.Escape(version.Groups[1].Value)+@"(?!\d|\.\d)"))return false;
   }
   return true;
 }
 public static string Key(Store db){
   var live=db.Components().Split('\n');
   string Match(string line){var m=Regex.Match(line,@"\b[vV]?\d+\.\d+(\.\d+){0,2}\b");return m.Success?m.Value:"未知";}
   return "MSK "+Match(live[2])+"  ·  AI "+Match(live[3])+"  ·  Frosty "+Match(live[1]);
 }
 public void Match(Store db){
   Device=Key(db);var pieces=Device.Split('·');
   foreach(var e in Items){
     e.Match(db,pieces[1].Trim().Substring(3),pieces[0].Trim().Substring(4));
     if(e.Repo=="CadeEvs/FrostyToolsuite"){
       e.Local=pieces[2].Trim().Substring(7);
       if(Entry.Ver(e.Local)!=null&&Entry.Ver(e.Tag)!=null)e.Update=Entry.Ver(e.Tag)>Entry.Ver(e.Local);
     }
   }
 }
 static IEnumerable<string> LocalFiles(string dir,int depth){
   if(!Directory.Exists(dir)||depth<0)yield break;
   string[] sub,files;
   try{
     Store.Regular(dir);
     files=Directory.GetFiles(dir);
     sub=Directory.GetDirectories(dir);
   }catch{yield break;}
   foreach(var f in files)yield return f;
   foreach(var d in sub.Take(200)){
     if(depth==3&&!Regex.IsMatch(Path.GetFileName(d),"^(FieldKit下载|离线组合下载|离线模组下载|bf1_retail_bot)"))continue;
     foreach(var path in LocalFiles(d,depth-1))yield return path;
   }
 }
 void CheckCache(Store db,CancellationToken ct){
   foreach(var file in LocalFiles(Path.Combine(db.Game,"MOD"),3)){
     ct.ThrowIfCancellationRequested();
     foreach(var e in Items.Where(i=>i.CanGet&&i.Cached==""&&Store.Same(i.Asset,Path.GetFileName(file)))){
       try{Store.Regular(file);InstallJob.Verify(file,e);e.Cached=file;Log.Add("可复用已校验文件  "+e.Asset);}catch{}
     }
   }
 }
 public static IEnumerable<string> Extras(string s)=>s.Split(new[]{'\r','\n',',','，',' '},StringSplitOptions.RemoveEmptyEntries).Distinct(StringComparer.OrdinalIgnoreCase);
 public async Task Load(Options opts,Store db,string keyword,Action<string> notify,CancellationToken ct){
   notify("检索发布页与 B 站作者动态…");
   var projects=Net.Known.Concat(Extras(opts.Sources).Where(Net.RepoOK).Take(6)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
   var all=new List<Task<KeyValuePair<string,List<Entry>>>>();
   async Task<KeyValuePair<string,List<Entry>>> Get(string label,Func<Task<List<Entry>>> action){
     try{
       var result=await action();
       return new KeyValuePair<string,List<Entry>>(label+(result.Count==0?" · 暂无可用条目":" · "+result.Count+" 项"),result);
     }catch(Exception ex){ct.ThrowIfCancellationRequested();return new KeyValuePair<string,List<Entry>>(label+" · "+Net.Failure(ex),null);}
   }
   foreach(var p in projects)all.Add(Get(p,()=>Net.Repo(p,ct)));
   var gate=BiliHealth.Current;
   try{
     var more=await Net.Search(keyword==""?"BF1BOT in:name,description":"BF1 "+keyword+" in:name,description",ct);
     Log.Add("GitHub 仓库搜索 · "+more.Count+" 个补充项目");
     foreach(var p in more.Except(projects,StringComparer.OrdinalIgnoreCase))all.Add(Get(p,()=>Net.Repo(p,ct)));
   }catch(Exception ex){ct.ThrowIfCancellationRequested();Log.Add("GitHub 搜索 · "+Net.Failure(ex));}
   foreach(var pair in await Task.WhenAll(all)){
    Log.Add(pair.Key);if(pair.Value!=null){SourceCount++;Items.AddRange(pair.Value);}
   }
   ct.ThrowIfCancellationRequested();
   if(!opts.WebCheck){
     await CheckAuthors(Net.Bili,gate,ct);
     if(gate.Minutes==0){
       notify("按综合与最新发布查找 B 站模组视频…");
       await DiscoverVideos(VideoQuery.Plan(keyword).Take(3),Net.SearchVideos,gate,ct);
     }
   }
   When=DateTime.Now.ToString("MM-dd HH:mm");
   CheckCache(db,ct);
   var unmatched=db.Mods.Where(m=>!Items.Any(x=>x.Asset!=""&&Entry.Series(x.Asset)==Entry.Series(m.File))).ToList();
   Log.Add("\n未可靠匹配发布源的本地包（不能断定已是最新版）\n"+string.Join("\n",unmatched.Select(m=>m.File+"   "+m.Version)));
   if(CanLookup(opts,gate)&&unmatched.Any()){
     notify("按本机模组名称查找 B 站更新线索…");
     int done=0;
     foreach(var m in unmatched.GroupBy(Net.Query,StringComparer.OrdinalIgnoreCase).Select(g=>g.First()).Take(15)){
       try{
         var hits=await Net.SearchVideos(new VideoQuery(Net.Query(m)),ct);
         int added=0;
         foreach(var hit in hits){
           if(Items.Any(x=>Station.Duplicate(x,hit)))continue;
           hit.Intro+="   ·   核对「"+Net.Clean(m.Name,35)+"」";
           if(VideoQuery.Merge(Items,hit)&&++added==5)break;
         }
         done++;await Task.Delay(650,ct);
       }catch(Exception e){ct.ThrowIfCancellationRequested();if(BiliHealth.Restricted(e)){gate.Pause();BiliNotice=gate.Hint;}Log.Add("B 站按名称查找 · "+Net.Failure(e)+"，已停止批量查询");break;}
     }
     Log.Add("本轮 B 站按名查找 "+done+" 组，每轮最多查 15 个不同名称，每组最多新增 5 条。");
   }
   Match(db);
   var analysis=Items.Where(x=>!x.VideoClue).ToList();
   if(!opts.Ready||analysis.Count==0){
     Log.Add(!opts.Ready?"基础模式 · 使用公开发布信息和本地版本对照，不请求 AI。":"未取得候选项，不消耗模型额度。");return;
   }
   int batch=opts.Cli?12:8;
   for(int i=0;i<analysis.Count;i+=batch){
    ct.ThrowIfCancellationRequested();
    notify(opts.Label+" 正在核对依赖和版本   "+(i/batch+1)+" / "+((analysis.Count+batch-1)/batch));
    try{Explained+=await Net.Explain(opts,analysis.Skip(i).Take(batch).ToList(),Device,ct);}
    catch(Exception ex){ct.ThrowIfCancellationRequested();Log.Add("AI 分析 · "+Net.Failure(ex)+"，保留原始资料");break;}
   }
   foreach(var x in Items.Where(m=>m.Verdict=="AI 候选")){
     if(!HasVersionEvidence(Device,x.Body))
       x.Verdict="待核实";
   }
   Log.Add("AI 处理条目   "+Explained+" / "+analysis.Count+"（视频线索仅在本机展示）");
 }
}
}
