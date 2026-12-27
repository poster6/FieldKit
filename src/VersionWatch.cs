// FieldKit · 第一作者 GPT-6.3 Astra  联合作者 开个玩啸（B 站）
using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Text.RegularExpressions;
using System.Collections.Generic;
namespace FieldKit {
static class VersionWatch {
 internal const string Msk="https://space.bilibili.com/519603070/dynamic",Ai="https://space.bilibili.com/456388089/dynamic";
 internal static string Label(string path){
   var match=Regex.Match(Path.GetFileName(path)??"", @"^(BF1BOT[-_ ]AI[-_ ]Patch|BF1BOT_\d+_Alpha)[-_ ]v?(\d{1,3}\.\d{1,3}(?:\.\d{1,3})?)(?=[-_ (]|\.zip$|$)", RegexOptions.IgnoreCase);
   return match.Success?(match.Groups[1].Value.IndexOf("Alpha",StringComparison.OrdinalIgnoreCase)>=0?"MSK ":"AI ")+match.Groups[2].Value:null;
 }
 internal static string Unverified(string path){
   string label=Label(path);
   if(label!=null&&!BotKit.All.Any(x=>"AI "+x.Version==label||"MSK "+x.Msk==label))
     return "文件名标注 "+label+"，当前 FieldKit 尚未适配。请保留原有组合，核对作者说明，等待适配。不会执行或降级。";
   if(label=="AI 0.8.2")return "文件名标注 AI 0.8.2，内容与临时兼容的开发包不一致。请核对原始 ZIP，不要重压或替换 DLL。";
   return "AI 原包未通过校验。"+BotKit.Combinations+"请核对版本和来源，勿自行重压。";
 }
 internal static string Local(string game,string extra,string aiHash){
   var labels=new HashSet<string>();int trees=0;
   foreach(string dir in new[]{Locations.ControllerRoot(extra),game,Path.Combine(game,"MOD"),BotKit.Home,AppDomain.CurrentDomain.BaseDirectory,Locations.Downloads(),UserData.Desktop}){
     if(string.IsNullOrEmpty(dir))continue;
     try{
       LibraryHub.LocalOnly(dir);if(Probe.CheckedDirectory(dir)!="OK")continue;
       foreach(string f in new[]{dir}.Concat(Directory.EnumerateFileSystemEntries(dir,"BF1BOT*").Take(80))){
         string label=Label(f);if(label==null)continue;
         bool folder=Directory.Exists(f);
         if(!folder&&!Store.Same(Path.GetExtension(f),".zip"))continue;
         bool known=BotKit.All.Any(k=>"AI "+k.Version==label||"MSK "+k.Msk==label);
         if(!known)labels.Add(label);
         if(!known&&folder&&label.StartsWith("AI ")&&aiHash!=null&&trees++<6){
           var entry=Probe.Read(Path.Combine(f,"files","dinput8.dll"),digest:true);
           Probe.CheckPause(entry.Code);
           if(entry.Hash==aiHash)labels.Add(label+"（同目录包的 DLL 与单人文件相同）");
         }
       }
     }catch(Exception e)when(Locations.CanSkipCandidate(e)){}
   }
   return labels.Count==0?"":"本地名称线索  "+string.Join("、",labels.OrderBy(x=>x).Take(5))+"。尚未核验包来源与兼容性，不能据此认定已安装。";
 }
 internal static string Line(string name,IEnumerable<Entry> items,string local,bool ai){
   var latest=items.Where(i=>Regex.IsMatch(i.Tag??"",@"(?i)^v?\d{1,3}\.\d{1,3}(?:\.\d{1,3})?$")).OrderByDescending(i=>Entry.Ver(i.Tag)).FirstOrDefault();
   if(latest==null)return name+"   暂无可核对的版本";
   var v=Entry.Ver(latest.Tag);var installed=Entry.Ver(local);
   bool known=BotKit.All.Any(k=>Entry.Ver(ai?k.Version:k.Msk)==v);
   string tag=latest.Tag.TrimStart('v','V');
   return name+"   "+tag+"  ·  "+(installed==null?"本机版本待确认":installed<v?"有较新版本线索":installed==v?"与本机版本号相同":"低于本机版本，不建议降级")+
      (ai&&v==Entry.Ver(BotKit.Dev82.Version)?"。0.8.2 只临时兼容指定开发包，同号发布包需另行核验。":
       known?"，仍需核对配套版本和原包":"，本版暂未适配");
 }
 internal static async Task<string> Check(string msk,string ai,bool webOnly,CancellationToken ct){
   var c=new Catalog();var result=new List<string>();
   try{result.Add(Line("GitHub  /  AI 公开版",await Net.Repo(Net.AI,ct),ai,true));}
   catch(Exception){ct.ThrowIfCancellationRequested();result.Add("GitHub  /  暂未核实");}
   if(webOnly)result.Add("当前使用网页模式，请到「在线发现 → B 站查新」核查作者动态。");
   else{
     await c.CheckAuthors(Net.Bili,BiliHealth.Current,ct);
     result.Add(Line("B 站  /  MSK",c.Items.Where(x=>x.Repo=="MSK"),msk,false));
     result.Add(Line("B 站  /  AI",c.Items.Where(x=>x.Repo=="AI 动态"),ai,true));
     if(c.BiliNotice!="")result.Add(c.BiliNotice);
   }
   return string.Join("\n",result);
 }
}
}
