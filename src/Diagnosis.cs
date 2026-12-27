// FieldKit · 第一作者 GPT-6.3 Astra · 联合作者 开个玩啸（B 站）
using System;
using System.Linq;
namespace FieldKit {
internal enum FailureAt { None, Build, Deployment, SaveAfterDeploy, Controller, Launch, StartAfterDeploy, Archive }
internal enum AdviceLink { None, Local, Patch, Startup, Guide, Frosty, Recheck, Copy, Resources, Details, Clear }
/// <summary>Shared between the dialog and copied report. Never insert paths, exception messages or author text.</summary>
internal sealed class Diagnosis {
 internal readonly string Title,Evidence,Next;
 internal readonly AdviceLink Link;
 internal readonly bool Attention;
 Diagnosis(string title,string evidence,string next,AdviceLink link,bool attention=true){
   Title=title;Evidence=evidence;Next=next;Link=link;Attention=attention;
 }
 static Diagnosis Access(string code,string area,AdviceLink retry=AdviceLink.Recheck){
   var blocked=code=="DENIED"?"系统拒绝访问":code=="LOCK"?"文件被占用":"剩余空间不足";
   return new Diagnosis(blocked,area+"。这条错误不能判断模组好坏。",Probe.Advice(code),retry);
 }
 static bool Blocking(string code)=>code=="DENIED"||code=="SPACE"||code=="LOCK";
 internal static Diagnosis Explain(Checkup c){
   var build=c.Previous;
   var bad=c.Rows.FirstOrDefault(x=>!x.Good);
   var access=c.Rows.FirstOrDefault(x=>Blocking(x.Code));
   var problem=c.Mods.FirstOrDefault(x=>x.Error!=null)??c.Mods.FirstOrDefault(x=>x.Handlers.Count>0)??c.Mods.FirstOrDefault(x=>x.Warning);
   if(c.Last=="CRC"||c.Deep?.Code=="CRC"||c.Rows.Any(x=>x.Code=="CRC")||c.Manual?.Error=="CRC")
     return new Diagnosis("先暂停部署和大文件检查","Windows 报告了 CRC 读取错误。现在还不能判断是哪一个文件或设备出了问题。",Probe.Advice("CRC"),AdviceLink.Copy);
   if(c.Last=="SECURITY"||c.Deep?.Code=="SECURITY"||c.Rows.Any(x=>x.Code=="SECURITY")||c.Manual?.Error=="SECURITY")
     return new Diagnosis("Windows 安全防护拦截了文件","系统报告病毒或潜在不需要的软件。已停止后续检查。",Probe.Advice("SECURITY"),AdviceLink.Copy);
   if(c.Failure==FailureAt.Archive)
     return new Diagnosis("资源已切换，旧资源没有归档成功","当前资源可能已生效，暂时不能依赖「切换到上一次部署」。这不代表模组有问题。",
       "保留 ModData 下的 .fk-old- 文件夹。先别再次部署、回退或手动删文件，请复制摘要反馈。",AdviceLink.Copy);
   if(c.Layout?.PendingArchive==true)
     return new Diagnosis("有一份旧资源需要核对","发现 .fk-old- 开头的目录，之前的资源切换可能中断。只凭名称无法确认哪一份可以恢复。",
       "保留 ModData 下的文件夹，暂时不要继续部署或回退。请复制摘要反馈。",AdviceLink.Copy);
   if(c.Deep!=null&&c.Deep.Code!="OK"){
     if(Blocking(c.Deep.Code))return Access(c.Deep.Code,"读取游戏资源时中止");
     return new Diagnosis("游戏资源没有读完","可读性检查提前停止，请在下方查看停止位置。","先核对游戏目录和磁盘状态，确认存储正常后再用游戏平台验证文件。",AdviceLink.Resources);
   }
   if(c.Stopped)
     return new Diagnosis("检查已停止","只检查了 "+c.Mods.Count+" / "+c.EnabledCount+" 个勾选包，剩下的还没有结论。","准备好后重新检查，不需要删除或重装模组。",AdviceLink.Recheck);
   if(c.BaseBad){
     if(bad!=null&&Blocking(bad.Code))return Access(bad.Code,"检查战地 1 的必要文件时无法继续");
     return new Diagnosis("先检查战地 1 的位置和文件","游戏入口或必要索引没有通过读取检查，这一步还没有加载模组。",
       "在配置向导中重新选择正确的 bf1.exe。位置没错却缺文件时，再用游戏平台修复。",AdviceLink.Guide);
   }
   if(c.Failure==FailureAt.StartAfterDeploy||c.Failure==FailureAt.SaveAfterDeploy){
     bool save=c.Failure==FailureAt.SaveAfterDeploy;
     return new Diagnosis(save?"资源已部署，后续保存或刷新失败":"资源已部署，启动结果未确认",
       save?"构建已完成，保存方案与刷新列表是后续步骤。":"构建已完成，后续检查或控制台调用未完成。不要连续点启动。",
       Blocking(c.Last)?Probe.Advice(c.Last):save?"保留现有勾选，核对方案和写入权限后重试保存。":"先查看任务栏和控制台返回信息，确认游戏没有在运行，再检查启动条件。",
       save?AdviceLink.Local:AdviceLink.Startup);
   }
   if(Blocking(c.Last))return Access(c.Last,c.Failure==FailureAt.Controller?"上次尝试打开控制台时未完成":
     c.Failure==FailureAt.Launch?"上次启动时未完成":c.Failure==FailureAt.Build?"上次构建未完成":"上次操作未完成",AdviceLink.Clear);
   if(c.Failure==FailureAt.Controller||c.Failure==FailureAt.Launch)
     return new Diagnosis(c.Failure==FailureAt.Controller?"上次未能确认控制台已打开":"上次未能确认游戏启动",
       "问题发生在离线组件检查或调用阶段，不能据此判定模组部署失败。",
       "退出旧控制台，核对 MSK、AI Patch 和原包版本。保留首次报错，遇到安全告警先暂停。",AdviceLink.Patch);
   if(problem!=null){
     var num=problem.Number;
     if(Blocking(problem.Error))return Access(problem.Error,"本次检查无法读取勾选列表的 "+num);
     if(problem.Error!=null){
       bool invalid=problem.Error=="包头或索引异常"||problem.Error=="数据截断"||problem.Error=="非单文件";
       return new Diagnosis(invalid?"先核对 "+num+" 的格式和完整性":"当前读不到 "+num+" 的模组文件",
         invalid?"该文件的包头或索引没有通过检查。可能是文件不完整、格式不同，或当前版本还不支持。":"该项未通过本地读取检查。可能是文件已移动、目录选错或权限受限。",
         "在「本地模组」核对这个编号。可以先取消勾选它，再试其他包，保留原文件。",AdviceLink.Local);
     }
     if(problem.Handlers.Count>0)
       return new Diagnosis("当前版本不能处理 "+num+" 的一种资源","发现 FieldKit 尚未支持的资源处理器标记。这是兼容性限制，不能说明文件损坏。",
         "先取消勾选该包，再部署其余模组。可把诊断摘要和作者公开页面发给维护者。",AdviceLink.Local);
     return new Diagnosis(num+" 有一项需要核对",problem.OddGuid>0?"资源标识的格式异常，还需对照原包。":"有预览图无法解码。这可能影响读取，不能仅凭预览图判断部署结果。",
       "先核对原包。可以单独测试这个模组，或取消勾选后部署其他包。",AdviceLink.Local);
   }
   if(c.Unreadable>0)return new Diagnosis("模组列表里仍有无法读取的勾选项","清单与磁盘上的文件可能已有变化。快速检查不等于重载模组库。",
     "先保留未保存的勾选和顺序，再到本地模组刷新文件列表。",AdviceLink.Local);
   if(build!=null){
     if(build.Phase=="MODS"&&(c.OrderChanged||c.SamePackage==false))
       return new Diagnosis("上次失败后，方案或文件已有变化",
         c.SamePackage==false?"同名文件的内容与上次构建时不同。旧报错不能套到新文件上。":"勾选或顺序已经改变。下方的失败编号对应旧方案。",
         "先确认当前列表和顺序，再按需要部署。旧报错仅供参考，未验证新方案。",AdviceLink.Local);
     if(build.Phase=="INDEX")return new Diagnosis("上次停在读取游戏索引","当时还没有开始处理模组。只检查几个入口文件，无法确认全部游戏资源可读。",
       "先核对游戏路径。磁盘状态正常时，可在下方单独检查资源可读性。",AdviceLink.Resources);
     if(build.Phase=="WRITE")return new Diagnosis("上次停在生成部署文件","构建器在输出阶段返回错误。暂时没有证据指向某个模组。",
       "退出游戏及管理器，检查空间、权限和文件占用。再次失败请复制摘要。",AdviceLink.Copy);
     if(build.Detail=="MEMORY")return new Diagnosis("上次构建无法分配内存","处理大型资源时内存分配失败。这不能单独证明模组损坏。",
       "关闭占用内存较高的程序，减少本次勾选后再试。",AdviceLink.Local);
     if(build.Phase=="MODS"){
       string which=build.Number==null?"处理模组时":"处理 "+build.Number+" 时";
       string identity=build.Number==null?"":c.SamePackage==true?"该包与当时的文件内容一致。":"未核实当前文件是否与当时相同。";
       if(build.Detail=="LOC_PLUGIN")return new Diagnosis("上次缺少匹配的文本处理插件",
         "构建器未能使用需要的本地化插件。当前包结构通过也无法替代插件核验。","选择包含 FsLocalizationPlugin 的 Frosty 1.0.6.3 完整原包。",AdviceLink.Frosty);
       if(build.Detail=="LOC_MIX")return new Diagnosis("上次有多份游戏文本修改互相冲突","当时"+which+"，同一语言库出现重复补丁或整库替换。"+identity,
         "分开勾选修改文本的包，分别部署验证。先保留原文件。",AdviceLink.Local);
       if(build.Detail.StartsWith("LOC_",StringComparison.Ordinal)){
         bool data=build.Detail=="LOC_DATA";
         return new Diagnosis(data?"上次没能解析游戏文本补丁":"上次没能合并游戏文本",
           "当时"+which+"失败。"+identity+"本次只检查包结构，无法证明文本能合并。",
           data?"向作者核对适用版本和原包，仍失败请复制摘要。":"核对 BF1 语言资源和模组适用版本。仍失败请复制摘要，保留原文件。",AdviceLink.Copy);
       }
       if(build.Detail=="HANDLER")return new Diagnosis("上次遇到不支持的资源处理器","当时"+which+"失败。"+identity+"可能缺少插件或尚未适配。",
         "向作者核对插件要求，并把诊断摘要发给维护者。",AdviceLink.Copy);
       return new Diagnosis("上次"+which+"没有完成",identity+"本次检查没有复现构建过程，尚不能确定是包、组合、游戏文件还是 FieldKit 的问题。",
         c.EnabledCount>1?"先仅勾选相关模组和它的必需依赖，确认是否能部署。仍失败请复制摘要。":"如果该包已经单独测试过，请复制摘要，并附上作者的公开页面。",AdviceLink.Copy);
     }
     return new Diagnosis("上次构建未完成","没有足够证据定位到单个模组。结构检查结果只说明本次能读到的内容。","先核对游戏路径和寒霜组件，再复制摘要反馈。",AdviceLink.Copy);
   }
   if(c.Last=="FROSTY"||c.EnabledCount>0&&c.Frost!=null&&c.Frost.Path==null)
     return new Diagnosis("部署前需要匹配的寒霜组件","暂未确认本次部署所需的 Frosty 组件。无需额外打开寒霜管理器。",
       "可选择 Frosty 1.0.6.3 原始 ZIP 或已安装的管理器。也可在部署确认时同意下载。",AdviceLink.Frosty);
   if(c.Failure==FailureAt.Deployment)
     return new Diagnosis("上次部署未完成","没有拿到更具体的构建错误。可能停在文件检查、资源准备或结果核对阶段。",
       "查看首次报错并复制摘要。保留当前文件与旧部署，不要手改模组版本。",AdviceLink.Copy);
   if(c.Manual?.Warning==true)
     return new Diagnosis("单独选择的包需要核对","手选包检查独立于当前勾选列表，本次没有导入或启用它。",c.Manual.Advice,AdviceLink.Details);
   if(access!=null)return Access(access.Code,"本次检查无法读取离线组件");
   if(c.Storage?.Issue!=null)return new Diagnosis("请先核对单人进度所在位置",c.Storage.Issue,"保留现有文件和备份，暂缓启动。",AdviceLink.Patch);
   if(c.Storage?.External==true)return new Diagnosis("exFAT 游戏盘请使用 0.8.2 控制台",AlphaStorage.Notice,
     c.HasSolo&&bad==null?"已找到对应的用户目录，请核对配套原包。":"尚未核实完整的单人环境。请先保留进度，确认游戏位置和配套原包。",AdviceLink.Patch);
   if(!c.Fresh&&bad!=null)
     return new Diagnosis("单人离线环境需要核对",bad.Code=="VERSION"?"识别到未适配或不配套的组件。仅靠文件名无法判断作者版本。":"至少一项离线组件未通过检查。此结果不能用来判断模组包好坏。",
       c.HasSolo&&c.InstalledHash!=null?"看下方「文件检查」，用「比对 AI 原包」核对版本。先备份，别手动替换 DLL。":"核对游戏目录和配套原包，先备份进度，再按作者说明处理。",AdviceLink.Patch);
   if(c.ConflictPairs>0)
     return new Diagnosis("有 "+c.ConflictPairs+" 对模组修改了相同资源","同名资源内容不同，加载靠后的修改可能覆盖前面的修改。重叠并不必然导致失败。",
       "到本地模组查看冲突项。确认加载顺序或分开测试后再部署。",AdviceLink.Local);
   if(c.Fresh||!c.HasSolo||c.CanLocate)
     return new Diagnosis(c.Fresh?"只管理模组可以继续":"开局前还需要检查离线组件",
       c.Fresh?"没找到 MSK 单人环境。管理和部署普通模组可以先跳过离线人机。":!c.HasSolo?"尚未核实单人运行目录。":"单人文件与控制台原包分开检查。未核实原包，不能直接启动。",
       "要玩离线人机，请到 AI Patch 页核对作者原包和控制台位置。",AdviceLink.Patch,!c.Fresh);
   if(!c.Inspected)return new Diagnosis("基础检查已完成","本次尚未检查勾选包的结构。","请运行一键诊断，连同勾选项一起检查。",AdviceLink.Recheck,false);
   if(c.EnabledCount==0)return new Diagnosis("当前没有勾选模组","未发现关键文件读取异常。本次没有对模组作部署验证。",
     "要用模组，请到本地模组导入并勾选。只玩原版资源，可在启动游戏页检查开局条件。",AdviceLink.Local,false);
   return new Diagnosis("基础检查未发现阻碍","已检查 "+c.Mods.Count+" 个勾选包的结构和本机关键文件。未实际构建，也未验证游戏内效果。",
     "准备好后到「本地模组」点「一键部署」。若仍失败，请保留第一条报错并复制摘要。",AdviceLink.Local,false);
 }
}
}
