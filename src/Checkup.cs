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
 internal AlphaStorage Storage;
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
 internal string ModStatus=>Last=="SECURITY"?"安全防护已拦截，停止后续读取":Last=="CRC"?"检测到 CRC，已停止继续读取":(Stopped?"已停止 · ":"")+"包结构已查 "+Mods.Count+" / "+EnabledCount+"，"+Mods.Count(m=>m.Warning)+" 个结构警告"+(BuildTrace==null?"":" · 上次构建失败");
 internal void InspectMods(string dir,string[] files,BuildFailure failure,System.Threading.CancellationToken token){
   EnabledCount=files.Length;Inspected=true;
   if(failure!=null){
     Previous=failure;
     OrderChanged=failure.Phase=="MODS"&&!failure.SameOrder(files);
     BuildTrace=failure.Trace+(OrderChanged?"（启用项或顺序已变，编号对应上次部署）":"");
     BuildFile=failure.FileName;
     BuildHint=failure.Message;
     if(!Probe.Pause(Last)&&failure.Phase=="MODS")Steps.Insert(0,"如果仍然失败，请复制摘要。上次构建的编号按当时的勾选顺序记录。");
   }
   if(Probe.Pause(Last))return;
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
       if(Probe.Pause(m.Error)){Last=m.Error;Steps.Insert(0,Probe.Advice(Last));return;}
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
   Checkup StopReading(string reason=null){
     c.Last=reason??c.Rows.First(x=>Probe.Pause(x.Code)).Code;
     c.Layout=null;c.Steps.Insert(0,Probe.Advice(c.Last));
     c.Source=(c.Last=="CRC"?"出现磁盘读取错误":"安全防护已拦截")+"，已停止后续检查";return c;
   }
   if(Probe.Pause(last))return StopReading(last);
   Probe Read(string part,string title,string expected=null,long min=1,bool hash=false){
     var item=Probe.Read(Path.Combine(game,part),expected,min,hash);
     item.Name=title;c.Rows.Add(item);return item;
   }
   foreach(var part in new[]{"bf1.exe",@"Data\layout.toc",@"Patch\layout.toc",@"Patch\initfs_Win32"})
     if(Probe.Pause(Read(part,part).Code))return StopReading();
   bool baseBad=c.BaseBad=c.Problems>0;
   var main=Read("dinput8.dll","游戏根目录  /  dinput8.dll",hash:true);
   if(Probe.Pause(main.Code))return StopReading();
   var kit=BotKit.Base(main.Hash);
   if(kit==null&&main.Good){main.Code="VERSION";main.Detail=Probe.Reason(main.Code);}
   if(kit!=null){c.MSK=kit.Msk;main.Detail="MSK "+kit.Msk;}
   try{c.Storage=AlphaStorage.Locate(game);}
   catch(IOException e)when(Probe.Pause(Probe.ErrorCode(e))){return StopReading(Probe.ErrorCode(e));}
   string solo=c.Storage.Solo;
   var dir=c.Storage.Issue==null?Probe.DirectoryState(solo):"STORAGE";
   if(c.Storage.Issue!=null)c.Steps.Add(c.Storage.Issue);
   if(c.Storage.External)c.Steps.Add(AlphaStorage.Notice);
   if(Probe.Pause(dir))return StopReading(dir);
   bool fresh=c.Fresh=dir=="MISSING"&&main.Code=="MISSING";
   if(!fresh){
     if(Probe.Pause(Read("config.txt","根目录  /  config.txt").Code))return StopReading();
     if(Probe.Pause(Read("navigation.bf1pack","根目录  /  导航资源",null,1024*1024).Code))return StopReading();
   }
   c.HasSolo=dir=="OK";
   Probe ai=null;
   if(c.HasSolo){
     var bot=Read(Path.Combine(solo,"bf1bot.dll"),"单人  /  bf1bot.dll",kit?.Bot,1,true);
     if(Probe.Pause(bot.Code))return StopReading();
     var local=BotKit.Base(bot.Hash);
     if(local!=null&&bot.Good)bot.Detail="MSK "+local.Msk;
     if(local==null&&bot.Good){bot.Code="VERSION";bot.Detail=Probe.Reason(bot.Code);}
     var match=kit??local;
     ai=Read(Path.Combine(solo,"dinput8.dll"),"单人  /  dinput8.dll",hash:true);
     if(Probe.Pause(ai.Code))return StopReading();
     var actual=PatchEvidence.Classify(ai,match,c.Storage.External);
     c.AI=actual?.Version;
     if(Probe.Pause(Read(Path.Combine(solo,"config.txt"),"单人  /  config.txt").Code))return StopReading();
     Read(Path.Combine(solo,"navigation.bf1pack"),"单人  /  导航资源",null,1024*1024);
   }else if(dir!="MISSING")c.Rows.Add(new Probe{Name="BF1BOT_Alpha_Solo",Code=dir=="FILE"?"FOLDER":dir,Detail=c.Storage.Issue??(dir=="FILE"?"发现同名文件":Probe.Reason(dir))});
   if(c.Rows.Any(x=>Probe.Pause(x.Code)))return StopReading();
   c.Layout=GameFiles.Inspect(game,kit,c.Storage);
   if(c.Layout.StopCode!=null)return StopReading(c.Layout.StopCode);
   if(!baseBad){
     try{
       var plan=BotPlan.Inspect(game,BotKit.Home,selected,classic,extra);
       if(plan.Saved.Notice!=null)c.Steps.Add(plan.Saved.Notice);
       if(plan.Source==null&&!string.IsNullOrEmpty(plan.SourceHint))c.Steps.Add(plan.SourceHint);
       c.Source="配套原包查找  ·  "+plan.SourceStatus+(plan.Source!=null?"  /  "+plan.Kit.Display:"");
       if(plan.Source==null&&plan.Other&&plan.SoloDll?.Good==true)c.Steps.Add(plan.Kit.SourceHelp);
       c.CanLocate=plan.Source==null;
     }catch(Exception e)when(Locations.Skip(e)){
       if(Probe.Pause(Probe.ErrorCode(e)))return StopReading(Probe.ErrorCode(e));
       c.CanLocate=true;c.Source="当前选择无法核验，请回到 AI Patch 页重新选择配套原包。";
     }
     try{
       c.AuthorHint=VersionWatch.Local(game,extra??BotLocation.Load(BotKit.Home,game).Folder,ai?.Hash);
       c.Frost=BuildTools.FindFrosty(game,mods,localization);
     }
     catch(Exception e)when(Locations.Skip(e)){
       if(Probe.Pause(Probe.ErrorCode(e)))return StopReading(Probe.ErrorCode(e));
       c.Frost=new BuildTools.Source{Warning=Probe.Reason(Probe.ErrorCode(e))+"。"};
     }
   }
   c.InstalledHash=ai?.Hash;
   c.Versions="当前识别    MSK "+(c.MSK??"待确认")+"    /    单人 AI "+PatchEvidence.Installed(ai,dir);
   c.Expected="支持组合    "+(c.Storage.External?"exFAT 仅核对 MSK 0.5.1 与 "+BotKit.Dev82.Display:PatchEvidence.Expected(kit));
   c.Source=c.Source??"已跳过控制台扫描";
   var issues=c.Rows.Where(x=>!x.Good).Select(x=>x.Code).Distinct().ToList();
   if(last!=null&&last!="IO"&&!issues.Contains(last))c.Steps.Add("上次操作提示  "+Incidents.Tip(last));
   if(baseBad)c.Steps.Add("先点「重新定位」选择实际游戏根目录的 bf1.exe。文件确实缺失时使用 Steam 验证或 EA app 修复。");
   if(!baseBad&&ai?.Code=="VERSION"&&ai.Hash!=null)
     c.Steps.Insert(0,"单人 dinput8.dll "+(c.AI==null?"版本未识别":c.Storage.External&&c.AI!=BotKit.Dev82.Version?"与 exFAT 的 0.8.2 控制台不匹配":"与根目录 MSK 不匹配")+"。点「比对 AI 原包」选择当时下载的 ZIP，再复制摘要反馈。请保留现有文件，勿手动替换或降级。");
   foreach(var code in issues.Where(x=>x!="MISSING"&&x!="SHORT")){
     if(code=="STORAGE")continue;
     if(code=="VERSION"&&!baseBad&&ai?.Code=="VERSION"&&ai.Hash!=null&&!c.Rows.Any(t=>t!=ai&&t.Code==code))continue;
     c.Steps.Add(Probe.Advice(code));
   }
   if(!baseBad&&!c.Storage.External&&issues.All(x=>x=="MISSING"||x=="SHORT")){
     if(fresh)c.Steps.Add("尚未识别 MSK。只管理模组可跳过。需要人机时先从作者获取配套原包，按「AI Patch」引导导入。");
     else if(issues.Count>0)c.Steps.Add("退出游戏和控制台，先备份。核实来源、版本和安全状态后再用配套作者安装包重新部署。若失败请保留原文件和首次报错。");
     else if(!c.HasSolo)c.Steps.Add("尚未创建单人目录。在「启动游戏」选择配套原包，确认后部署。");
   }
   if(c.Layout!=null&&(c.Layout.Different||c.Layout.Tools>1))c.Steps.Add(c.Layout.Advice);
   if(c.CanLocate&&!fresh)c.Steps.Add("点「指定查找目录」定位作者解压目录，也可在「AI Patch」手选配套 ZIP。选择位置不会替换单人 DLL。");
   if(last!="FROSTY"&&active>0&&c.Frost!=null&&c.Frost.Path==null)c.Steps.Add("构建模组时需要寒霜组件。可在下方选择 ZIP 或原管理器，或确认部署时下载。");
   if(total==0)c.Steps.Add("以前用过寒霜？点「重新定位 → 用过 Frosty，沿用原方案」，选择原配置或 mods.json，再指定原来的 .fbmod 文件夹。");
   if(invalid>0)c.Steps.Add("本地模组页切到「待检查」，核对丢失或无法读取的模组。");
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
