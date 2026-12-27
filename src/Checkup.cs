// FieldKit · 第一作者 GPT-6.3 Astra  联合作者 开个玩啸（B 站）
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text;
namespace FieldKit {
sealed class Checkup {
 internal readonly List<Probe> Rows=new List<Probe>();
 internal readonly List<string> Steps=new List<string>();
 internal string Summary,Versions,AuthorHint,Source,Last,MSK,AI;
 internal string Expected,CompareResult,InstalledHash;
 internal BuildTools.Source Frost;
 internal bool HasSolo,CanLocate;
 internal GameFiles Layout;
 internal GameFiles.Result Deep;
 internal readonly List<ModAudit> Mods=new List<ModAudit>();
 internal ModAudit Manual;
 internal string BuildTrace,BuildFile,BuildHint;
 internal bool OrderChanged,Stopped,BaseBad,Fresh,Inspected;
 internal FailureAt Failure;
 internal int ConflictPairs,Unreadable;
 internal BuildFailure Previous;
 internal bool? SamePackage;
 internal int EnabledCount;
 internal string ModStatus=>Last=="CRC"?"检测到 CRC，已停止继续读取":(Stopped?"已停止 · ":"")+"包结构已查 "+Mods.Count+" / "+EnabledCount+"，"+Mods.Count(m=>m.Warning)+" 个结构警告"+(BuildTrace==null?"":" · 上次构建失败");
 internal void InspectMods(string dir,string[] files,BuildFailure failure,System.Threading.CancellationToken token){
   EnabledCount=files.Length;Inspected=true;
   if(failure!=null){
     Previous=failure;
     OrderChanged=failure.Phase=="MODS"&&!failure.SameOrder(files);
     BuildTrace=failure.Trace+(OrderChanged?"（启用项或顺序已变，编号对应上次部署）":"");
     BuildFile=failure.FileName;
     BuildHint=failure.Message;
     if(Last!="CRC"&&failure.Phase=="MODS")Steps.Insert(0,"如果仍然失败，请复制摘要。上次构建的编号按当时的勾选顺序记录。");
   }
   if(Last=="CRC")return;
   try{
     foreach(string file in files){
       token.ThrowIfCancellationRequested();
       bool match=Store.Same(file,BuildFile);
       var m=ModAudit.Inspect(Path.Combine(dir,file),Mods.Count+1,token,match?failure?.Digest:null);
       if(match){
         SamePackage=m.SameBytes;
         if(SamePackage==false)BuildTrace+="（同名文件内容已变）";
       }
       Mods.Add(m);
       if(m.Error=="CRC"){Last="CRC";Steps.Insert(0,Probe.Advice("CRC"));return;}
     }
   }catch(OperationCanceledException){Stopped=true;}
   if(Stopped)Steps.Insert(0,"启用包检查未完成，可点「重新检查」重试。");
   else if(Mods.Any(x=>x.Warning))Steps.Insert(0,"请先核对「模组检查」标出的项目。可取消勾选相关模组后，再部署其余模组。");
 }
 internal string ScanTime=DateTime.Now.ToString("yyyy-MM-dd HH:mm");
 internal int Problems=>Rows.Count(p=>!p.Good);
 internal static Checkup Scan(string game,string mods,string selected,bool classic,string extra,int total,int active,int invalid,string last,bool localization=false){
   var c=new Checkup{Last=last,EnabledCount=active};
   c.Summary="本地模组 "+total+"    /    已启用 "+active+"    /    列表读取异常 "+invalid;
   Checkup StopReading(){
     c.Last="CRC";c.Layout=null;c.Steps.Insert(0,Probe.Advice("CRC"));
     c.Source="出现磁盘读取错误，已跳过后续检查";return c;
   }
   if(last=="CRC")return StopReading();
   Probe Read(string part,string title,string expected=null,long min=1,bool hash=false){
     var item=Probe.Read(Path.Combine(game,part),expected,min,hash);
     item.Name=title;c.Rows.Add(item);return item;
   }
   foreach(var part in new[]{"bf1.exe",@"Data\layout.toc",@"Patch\layout.toc",@"Patch\initfs_Win32"})
     if(Read(part,part).Code=="CRC")return StopReading();
   bool baseBad=c.BaseBad=c.Problems>0;
   var main=Read("dinput8.dll","游戏根目录  /  dinput8.dll",hash:true);
   if(main.Code=="CRC")return StopReading();
   var kit=BotKit.All.FirstOrDefault(k=>k.Bot==main.Hash);
   if(kit==null&&main.Good){main.Code="VERSION";main.Detail=Probe.Reason(main.Code);}
   if(kit!=null){c.MSK=kit.Msk;main.Detail="MSK "+kit.Msk;}
   string solo=Path.Combine(game,"BF1BOT_Alpha_Solo");
   var dir=Probe.DirectoryState(solo);
   if(dir=="CRC")return StopReading();
   bool fresh=c.Fresh=dir=="MISSING"&&main.Code=="MISSING";
   if(!fresh){
     if(Read("config.txt","根目录  /  config.txt").Code=="CRC")return StopReading();
     if(Read("navigation.bf1pack","根目录  /  导航资源",null,1024*1024).Code=="CRC")return StopReading();
   }
   c.HasSolo=dir=="OK";
   Probe ai=null;
   if(c.HasSolo){
     var bot=Read(@"BF1BOT_Alpha_Solo\bf1bot.dll","单人  /  bf1bot.dll",kit?.Bot,1,true);
     if(bot.Code=="CRC")return StopReading();
     var local=BotKit.All.FirstOrDefault(k=>k.Bot==bot.Hash);
     if(local!=null&&bot.Good)bot.Detail="MSK "+local.Msk;
     if(local==null&&bot.Good){bot.Code="VERSION";bot.Detail=Probe.Reason(bot.Code);}
     var match=kit??local;
     ai=Read(@"BF1BOT_Alpha_Solo\dinput8.dll","单人  /  dinput8.dll",match?.Ai,1,true);
     if(ai.Code=="CRC")return StopReading();
     var actual=BotKit.All.FirstOrDefault(k=>k.Ai==ai.Hash);
     c.AI=actual?.Version;
     if(actual!=null&&ai.Good)ai.Detail=actual.Display;
     if(actual==null&&ai.Good){ai.Code="VERSION";ai.Detail=Probe.Reason(ai.Code);}
     if(Read(@"BF1BOT_Alpha_Solo\config.txt","单人  /  config.txt").Code=="CRC")return StopReading();
     Read(@"BF1BOT_Alpha_Solo\navigation.bf1pack","单人  /  导航资源",null,1024*1024);
   }else if(dir!="MISSING")c.Rows.Add(new Probe{Name="BF1BOT_Alpha_Solo",Code=dir=="FILE"?"FOLDER":dir,Detail=dir=="FILE"?"发现同名文件":Probe.Reason(dir)});
   bool crc=last=="CRC"||c.Rows.Any(x=>x.Code=="CRC");
   if(!crc)c.Layout=GameFiles.Inspect(game,kit);
   if(c.Layout!=null&&c.Layout.Crc){crc=true;c.Layout=null;}
   if(!baseBad&&!crc){
     try{
       var plan=BotPlan.Inspect(game,BotKit.Home,selected,classic,extra);
       if(plan.Saved.Notice!=null)c.Steps.Add(plan.Saved.Notice);
       if(plan.Source==null&&!string.IsNullOrEmpty(plan.SourceHint))c.Steps.Add(plan.SourceHint);
       c.Source="配套原包查找  ·  "+plan.SourceStatus;
       c.CanLocate=plan.Source==null;
     }catch(Exception e)when(Locations.Skip(e)){
       if(Probe.ErrorCode(e)=="CRC")return StopReading();
       c.CanLocate=true;c.Source="当前选择无法核验，请回到 AI Patch 页重新选择配套原包。";
     }
     c.AuthorHint=VersionWatch.Local(game,extra??BotLocation.Load(BotKit.Home,game).Folder,ai?.Hash);
     try{c.Frost=BuildTools.FindFrosty(game,mods,localization);}
     catch(Exception e)when(Locations.Skip(e)){
       crc=Probe.ErrorCode(e)=="CRC";c.Frost=new BuildTools.Source{Warning=Probe.Reason(Probe.ErrorCode(e))+"。"};
     }
   }
   c.InstalledHash=ai?.Hash;
   c.Versions="当前识别    MSK "+(c.MSK??"待确认")+"    /    单人 AI "+PatchEvidence.Installed(ai,dir);
   c.Expected="支持组合    "+PatchEvidence.Expected(kit);
   c.Source=c.Source??"已跳过控制台扫描";
   var issues=c.Rows.Where(x=>!x.Good).Select(x=>x.Code).Distinct().ToList();
   if(crc){c.Layout=null;c.Last="CRC";c.Steps.Add(Probe.Advice("CRC"));}
   if(!crc&&last!=null&&last!="IO"&&!issues.Contains(last))c.Steps.Add("上次操作提示  "+Incidents.Tip(last));
   if(!crc&&baseBad)c.Steps.Add("先点「重新定位」选择实际游戏根目录的 bf1.exe。文件确实缺失时使用 Steam 验证或 EA app 修复。");
   if(!crc&&!baseBad&&ai?.Code=="VERSION"&&ai.Hash!=null)
     c.Steps.Insert(0,"单人 dinput8.dll "+(c.AI==null?"版本未识别":"与根目录 MSK 不匹配")+"。点「比对 AI 原包」选择当时下载的 ZIP，再复制摘要反馈。请保留现有文件，勿手动替换或降级。");
   if(!crc)foreach(var code in issues.Where(x=>x!="MISSING"&&x!="SHORT")){
     if(code=="VERSION"&&!baseBad&&ai?.Code=="VERSION"&&ai.Hash!=null&&!c.Rows.Any(t=>t!=ai&&t.Code==code))continue;
     c.Steps.Add(Probe.Advice(code));
   }
   if(!crc&&!baseBad&&issues.All(x=>x=="MISSING"||x=="SHORT")){
     if(fresh)c.Steps.Add("尚未识别 MSK。只管理模组可跳过。需要人机时先从作者获取配套原包，按「AI Patch」引导导入。");
     else if(issues.Count>0)c.Steps.Add("退出游戏和控制台，先备份。核实来源、版本和安全状态后再用配套作者安装包重新部署。若失败请保留原文件和首次报错。");
     else if(!c.HasSolo)c.Steps.Add("尚未创建单人目录。在「启动游戏」选择配套原包，确认后部署。");
   }
   if(c.Layout!=null&&(c.Layout.Different||c.Layout.Tools>1))c.Steps.Add(c.Layout.Advice);
   if(!crc&&c.CanLocate&&!fresh)c.Steps.Add("点「指定查找目录」定位作者解压目录，也可在「AI Patch」手选配套 ZIP。选择位置不会替换单人 DLL。");
   if(!crc&&last!="FROSTY"&&active>0&&c.Frost!=null&&c.Frost.Path==null)c.Steps.Add("构建模组时需要寒霜组件。可在下方选择 ZIP 或原管理器，或确认部署时下载。");
   if(!crc&&total==0)c.Steps.Add("以前用过寒霜？点「重新定位 → 用过 Frosty，沿用原方案」，选择原配置或 mods.json，再指定原来的 .fbmod 文件夹。");
   if(!crc&&invalid>0)c.Steps.Add("本地模组页切到「待检查」，核对丢失或无法读取的模组。");
   return c;
 }
 internal string Report(){
   var sb=new StringBuilder("FieldKit "+Release.Name+"  /  本机诊断  "+ScanTime+"\r\n第一作者 GPT-6.3 Astra  ·  开个玩啸（B 站）\r\n");
   var result=Diagnosis.Explain(this);
   sb.AppendLine("诊断总结  "+result.Title).AppendLine("依据  "+result.Evidence).AppendLine("建议  "+result.Next);
   sb.AppendLine(Summary).AppendLine(Versions).AppendLine(Expected).AppendLine(Source).AppendLine(AuthorHint);
   if(BuildTrace!=null)sb.AppendLine("上次构建  "+BuildTrace+"    "+Previous?.Recorded);
   sb.AppendLine("模组检查  "+ModStatus);
   foreach(var m in Mods.OrderByDescending(x=>x.Warning).ThenByDescending(x=>Store.Same(x.LocalName,BuildFile)).Take(60))
     sb.AppendLine(m.Summary());
   if(Mods.Count>60)sb.AppendLine("仅列出 60 项，需核对项优先。");
   if(Manual!=null)sb.AppendLine(Manual.Summary());
   if(CompareResult!=null)sb.AppendLine("原包比对  "+CompareResult);
   if(Layout!=null)sb.AppendLine(Layout.Summary).AppendLine(Layout.Advice);
   if(Deep!=null)sb.AppendLine("资源可读性  "+Deep.Summary);
   if(Last!=null)sb.AppendLine("上次操作  "+Last);
   foreach(var t in Rows)sb.AppendLine(t.Name+"   ["+t.Code+"]  "+t.Detail+(t.Hash==null?"":"  "+t.Size+" B  SHA256 "+t.Hash));
   sb.AppendLine("Frosty 1.0.6.3  "+(Frost?.Status??"未扫描")+"  "+Frost?.Warning);
   foreach(var s in Steps)sb.AppendLine("· "+s);
   return sb.ToString();
 }
}
}
