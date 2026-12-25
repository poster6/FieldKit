// FieldKit · 第一作者 GPT-6.3 Astra  联合作者 开个玩啸（B 站）
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
namespace FieldKit {
// Keep temporary limits in memory. They apply only to Bilibili, never GitHub or a model endpoint.
internal sealed class BiliHealth {
 internal static readonly BiliHealth Current=new BiliHealth();
 readonly Func<DateTime> now;
 DateTime until;
 internal BiliHealth(Func<DateTime> clock=null){now=clock??(()=>DateTime.UtcNow);}
 internal int Minutes {get {lock(this)return Math.Max(0,(int)Math.Ceiling((until-now()).TotalMinutes));}}
 internal void Pause(){lock(this)until=now().AddMinutes(15);}
 internal static bool Restricted(Exception error){
   if(!(error is IOException))return false;
   string s=error.Message;
   foreach(string h in new[]{"401","403","412","418","429"})
     if(s=="HTTP "+h||s.Contains("返回 HTTP "+h+"，"))return true;
   return s.StartsWith("动态受限 ")||s.StartsWith("检索受限 ");
 }
 internal string Hint=>"B 站访问受限，版本未核实。查新暂停约 "+Minutes+" 分钟，请登录或按官网提示验证，稍后手动重试。";
}
partial class Catalog {
 internal string BiliNotice="";
 internal async Task CheckAuthors(Func<bool,CancellationToken,Task<List<Entry>>> load,BiliHealth gate,CancellationToken ct){
   foreach(var ai in new[]{false,true}){
     ct.ThrowIfCancellationRequested();
     if(gate.Minutes>0){BiliNotice=gate.Hint;Log.Add(BiliNotice);return;}
     var label=ai?"B 站 AI 补丁":"B 站 MSK";
     try{
       var rows=await load(ai,ct);
       ct.ThrowIfCancellationRequested();
       Items.AddRange(rows);SourceCount++;
       Log.Add(label+" · "+rows.Count+" 项");
       if(rows.Count==0)BiliNotice="部分作者未取得版本信息，可点「B 站查新」核对。";
     }catch(Exception e){
       ct.ThrowIfCancellationRequested();
       Log.Add(label+" · "+Net.Failure(e));
       BiliNotice="B 站作者核查不完整，可点「B 站查新」核对。";
       if(BiliHealth.Restricted(e)){
         gate.Pause();BiliNotice=gate.Hint;Log.Add(BiliNotice);return;
       }
     }
   }
 }
 internal bool CanLookup(Options opts,BiliHealth gate)=>opts.LookUp&&!opts.WebCheck&&gate.Minutes==0&&BiliNotice=="";
 internal string Summary(bool incomplete){
   string count="找到 "+Items.Count+" 项，匹配更新 "+Items.FindAll(x=>x.Update).Count+" 项。";
   return BiliNotice!=""?BiliNotice+" "+count:count+(incomplete?"部分条目未完成分析，已保留原始资料。":"请看核查记录。");
 }
}
}
