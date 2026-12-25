// FieldKit · 第一作者 GPT-6.3 Astra  联合作者 开个玩啸（B 站）
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Dict=System.Collections.Generic.Dictionary<string,object>;
namespace FieldKit {
internal sealed class VideoQuery {
 internal readonly string Term;
 internal readonly bool Latest;
 internal VideoQuery(string term,bool latest=false){Term=term;Latest=latest;}
 internal string Query=>"keyword="+Uri.EscapeDataString(Term)+(Latest?"&order=pubdate":"");
 internal string Label=>Term+(Latest?" · 最新发布":" · 综合");
 internal const string Game=@"(?:战地(?:风云)?|戰地(?:風雲)?|battlefield|bf)\s*(?:一|[1１](?!\d))";
 internal static VideoQuery[] Plan(string input){
   string q=Net.Clean(input,60);
   if(q=="")return new[]{new VideoQuery("战地1 MOD"),new VideoQuery("战地1 模组",true),
     new VideoQuery("战地一 MOD"),new VideoQuery("BF1 离线版",true),new VideoQuery("战地1 离线人机 MOD")};
   var topic=Regex.Replace(q,Game," ",RegexOptions.IgnoreCase).Trim();
   if(topic=="")return Plan("");
   var primary=topic==q?"战地1 "+q:q;
   var alt=Regex.Replace(topic,@"(?i)\bmod(s)?\b|模组",m=>m.Value=="模组"?"MOD":"模组");
   return new[]{new VideoQuery(primary),new VideoQuery(primary,true),new VideoQuery("战地一 "+alt),new VideoQuery("BF1 "+topic,true)}
    .GroupBy(x=>x.Query,StringComparer.OrdinalIgnoreCase).Select(g=>g.First()).ToArray();
 }
 internal static int Score(Entry e){
   if(e.Origin!="B 站"||e.Kind=="核心")return 0;
   string title=e.Title;
   bool game=Regex.IsMatch(title,Game,RegexOptions.IgnoreCase);
   bool mod=Regex.IsMatch(title,@"(?i)模[组組]|mods?(?![a-z])|fbmod|寒霜|frosty|补丁|再平衡|替换|移植|优化|离线|人机|bf1bot|msk");
   return game&&mod?3:mod?2:game?1:0;
 }
 internal static bool Broad(Entry e)=>e.VideoClue&&e.Kind!="核心"&&Score(e)<3;
 // Prefer a verified component attribution over a generic search hit for the same video.
 internal static bool Merge(List<Entry> list,Entry entry){
   if(entry==null)return false;
   int i=list.FindIndex(x=>Station.Duplicate(x,entry));
   if(i<0){list.Add(entry);return true;}
   if(entry.Kind=="核心"&&list[i].Kind!="核心")list[i]=entry;
   else if(list[i].UpId==""&&entry.UpId!=""&&list[i].Kind!="核心"){
     list[i].UpId=entry.UpId;list[i].UpName=entry.UpName;
   }
   return false;
 }
}
static partial class Net {
 internal static List<Entry> Videos(Dict response){
   if(Val(response,"code")!="0")throw new IOException("检索受限 "+Val(response,"code"));
   var hits=new List<Entry>();
   if(!response.TryGetValue("data",out var data)||!(data is Dict page)||!page.ContainsKey("result"))
     throw new IOException("未取得视频列表");
   foreach(var r in Children(page,"result").Take(60)){
     var row=new Station.Row{id=Val(r,"bvid"),uid=Val(r,"mid"),up=Val(r,"author"),
      title=WebUtility.HtmlDecode(Regex.Replace(Val(r,"title"),"<[^>]*>",""))};
     if(long.TryParse(Val(r,"pubdate"),out long t)&&t>0&&t<253402300800L)
       row.date=DateTimeOffset.FromUnixTimeSeconds(t).LocalDateTime.ToString("yyyy-MM-dd");
     var hit=Station.Parse(row,"video");
     if(hit==null)continue;
     if(hit.Kind!="核心"&&VideoQuery.Score(hit)==0&&!Regex.IsMatch(Val(r,"tag")+" "+Val(r,"description"),VideoQuery.Game,RegexOptions.IgnoreCase))continue;
     VideoQuery.Merge(hits,hit);
   }
   return hits.OrderByDescending(VideoQuery.Score).ToList();
 }
 internal static async Task<List<Entry>> SearchVideos(VideoQuery q,CancellationToken ct){
   string json=await Text("https://api.bilibili.com/x/web-interface/search/type?search_type=video&"+q.Query,ct);
   return Videos(Json().Deserialize<Dict>(json));
 }
}
partial class Catalog {
 internal async Task DiscoverVideos(IEnumerable<VideoQuery> plan,Func<VideoQuery,CancellationToken,Task<List<Entry>>> fetch,
   BiliHealth gate,CancellationToken ct,int delay=1100){
   int pages=0;
   foreach(var q in plan){
     ct.ThrowIfCancellationRequested();
     if(gate.Minutes>0){BiliNotice=gate.Hint;return;}
     if(pages>0)await Task.Delay(delay,ct);
     if(gate.Minutes>0){BiliNotice=gate.Hint;return;}
     try{
       var hits=await fetch(q,ct);
       ct.ThrowIfCancellationRequested();
       int added=hits.Count(x=>VideoQuery.Merge(Items,x));
       if(pages++==0)SourceCount++;
       Log.Add("B 站视频 · "+q.Label+" · 读到 "+hits.Count+" 条，新增 "+added+" 条");
     }catch(Exception ex){
       ct.ThrowIfCancellationRequested();
       if(BiliHealth.Restricted(ex))gate.Pause();
       BiliNotice=gate.Minutes>0?gate.Hint:"B 站视频搜索未完成，可点「B 站查新」继续。";
       Log.Add("B 站视频 · "+Net.Failure(ex)+"，已保留已有结果。"+BiliNotice);
       return;
     }
   }
 }
}
}
