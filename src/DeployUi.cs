// FieldKit · 第一作者 GPT-6.3 Astra  联合作者 开个玩啸（B 站）
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using Microsoft.Win32;
namespace FieldKit {
partial class App {
 bool deploying;
 static void CheckQuickImport(Store db,Mod[] requested){
   db.NeedCopy();db.Guard();DeployPack.CheckArchiveState(db);
   if(db.Active.Any())throw new IOException("当前勾选已改变，请重新核对后再部署。");
   Mod.ValidateSelection(requested);
   if(requested.GroupBy(x=>x.File,StringComparer.OrdinalIgnoreCase).Any(g=>g.Count()>1))
     throw new IOException("选中了多个同名包，请只保留一份。");
   if(requested.GroupBy(x=>x.Digest).Any(g=>g.Count()>1))
     throw new IOException("选择的包里有重复内容。请核对文件，只选择其中一份。");
   foreach(var item in requested){
     if(!Store.ValidFile(item.File)||!Store.Same(Path.GetExtension(item.File),".fbmod"))throw new IOException("只接受 .fbmod 文件。");
     var match=db.Mods.FirstOrDefault(m=>Store.Same(m.File,item.File));
     var file=Path.Combine(db.Dir,item.File);Store.Regular(file);
     if(match!=null){
       if(item.Digest!=match.Digest||!File.Exists(file))throw new IOException("库里有同名文件但内容不同或已移走，请核对 "+item.File);
     }else{
       if(File.Exists(file)||Directory.Exists(file))throw new IOException("库里已有同名文件，请刷新后核对 "+item.File);
       var duplicate=db.Mods.FirstOrDefault(m=>m.Digest==item.Digest);
       if(duplicate!=null)throw new IOException("库里已有相同的内容，请勾选 "+duplicate.File);
     }
   }
 }
 // Copying individual files may fail. Only change the selection after the
 // complete, confirmed set is present. Never auto-delete a partially copied batch.
 static void ApplyQuickImport(Store db,string[] paths,Mod[] requested){
   if(requested.Length==0)return;
   if(paths.Length!=requested.Length)throw new IOException("导入列表已变化，请重新选择。");
   using(db.Writer()){
     CheckQuickImport(db,requested);
     var first=db.Mods.Count;
     try{
       var resolved=new Mod[requested.Length];
       for(int i=0;i<requested.Length;i++){
         var wanted=requested[i];
         if(!Store.Same(Path.GetFileName(paths[i]),wanted.File))throw new IOException("文件名称已变化，请重新选择。");
         var current=db.Mods.FirstOrDefault(m=>Store.Same(m.File,wanted.File));
         if(current==null){db.Import(paths[i],confirmedDigest:wanted.Digest);current=db.Mods.Last();}
         else if(Store.Sha(Path.Combine(db.Dir,current.File))!=wanted.Digest)
           throw new IOException("库中的文件已经变化，请刷新后核对 "+current.File);
         resolved[i]=current;
       }
       db.Guard();
       var ordered=db.Mods.Except(resolved).Concat(resolved).ToList();
       foreach(var item in resolved)item.On=true;
       db.Mods=ordered;
     }catch(Exception ex){
       int n=db.Mods.Count-first;
       throw new IOException("导入中断，未部署。原有勾选和顺序不变。"+
         (n>0?"已复制到库的 "+n+" 个新文件保持未勾选，请核对列表后再试。":"没有新增模组。")+"\n"+ex.Message,ex);
     }
   }
 }
 bool ConfirmDeployment(string text){
#if FIELDKIT_TEST
   if(preview&&testDeploymentRoot!=null){
     string root=testDeploymentRoot;testDeploymentRoot=null;
     if(!lib.Fixture||!lib.Independent||lib.LinkedDir!=null||!Store.Same(lib.Game,root)||
        !Store.Same(lib.Config,Path.Combine(root,"standalone.json"))||
        !lib.Active.Any()||lib.Active.Any(m=>!m.File.StartsWith("Project-",StringComparison.Ordinal))||
        !text.Contains("只生成资源")||File.ReadAllText(Path.Combine(root,"bf1.exe"))!="QA only - Not an executable")
       throw new IOException("Deployment preview refused outside project fixture.");
     testConfirmation=text;
     return true;
   }
#endif
   return Confirm(text);
 }
 string StarterHint()=>lib.OriginalFrosty?"Frosty 原方案只读，先保存到副本再管理文件。":lib.Mods.Count==0?"用过 Frosty？点「配置向导」找回方案。":lib.Independent?"勾选模组 → 一键部署。准备好后再去「启动游戏」。":"按当前勾选部署到独立的 FieldKit 方案。";
 async void Deploy(){
   if(busy||deploying)return;
   bool completed=false;
   try{
    lib.Guard();DeployPack.CheckArchiveState(lib);
    string[] sources=new string[0];
    if(!lib.Active.Any()){
      lib.NeedCopy();
      var extras=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Mods");Store.Regular(extras);
      if(!lib.Mods.Any()&&Directory.Exists(extras))sources=Directory.GetFiles(extras,"*.fbmod").OrderBy(x=>x).ToArray();
      if(sources.Length==0){
        var pick=new OpenFileDialog{Title="选择要启用并部署的战地 1 模组",Filter="Frosty 模组|*.fbmod",Multiselect=true,InitialDirectory=lib.Dir};
        if(pick.ShowDialog(w)!=true)return;sources=pick.FileNames;
      }
    }
    var fresh=sources.Select(Mod.Read).ToArray();
    var enabled=fresh.Length>0?fresh:lib.Active.ToArray();
    Mod.ValidateSelection(enabled);
    if(enabled.GroupBy(m=>m.File,StringComparer.OrdinalIgnoreCase).Any(g=>g.Count()>1))throw new IOException("选中了多个同名包。");
    var plan=new Store{Mods=enabled.ToList()};
    if(fresh.Length>0){CheckQuickImport(lib,fresh);foreach(var m in fresh)m.On=true;plan.Compare();}else lib.Compare();
    var summary=string.Join("\n",enabled.Take(8).Select(m=>"  "+m.File));
    var conflicts=fresh.Length>0?plan.Conflicts:lib.Conflicts;
    string download="\n"+BuildTools.Consent;
    if(!ConfirmDeployment((fresh.Length>0?"导入并部署 ":"部署 ")+enabled.Length+" 个包到 ModData\\FieldKit？\n"+summary+(enabled.Length>8?"\n  …":"")+
      (conflicts>0?"\n有 "+conflicts+" 对资源冲突，靠后的模组可能覆盖前者。":"")+
      download+(lib.Independent?"\n成功后保存当前独立方案。":"\n不改写 Frosty 配置。")+
      "\n保留上一次部署。仅使用可信模组。\n只生成资源，离线人机需另备兼容的 MSK 环境。"))return;
    ApplyQuickImport(lib,sources,fresh);
    lib.Compare();Render(true);
    deploying=true;w.IsEnabled=false;Info("正在检查方案和可用组件…");
    var current=lib;
    try{await Task.Run(()=>DeployPack.Run(current,msg=>w.Dispatcher.Invoke(()=>Info(msg))));}
    finally{w.IsEnabled=true;}
    completed=true;ClearHistory();
    if(lib.Independent&&lib.Dirty){
     try{lib.Save(lib.Current);}catch(Exception ex){throw new IOException("资源已部署，保存独立方案时出错。"+ex.Message);}
    }
    Maintenance.Log(lib,"deploy.ok");Render(true);
    Info("已部署到 ModData\\FieldKit  ·  切到「启动游戏」即可检查启动环境。");
    var bot=File.Exists(Path.Combine(lib.Game,@"BF1BOT_Alpha_Solo\bf1bot.dll"));
    if(!preview)MessageBox.Show(w,"已生成 "+enabled.Length+" 个模组的资源。\n"+DeployPack.Target(lib)+
      (bot?"\n\n检测到单人组件文件。可在「启动游戏」页选择加载当前勾选的模组。":"\n\n当前未检测到常用的 MSK 单人组件。离线人机还需另备兼容环境和加载器。")+
      "\n未启动游戏，未验证实际加载。"+(lib.Dirty?"\n如需记住本次勾选，请点击「保存方案」。":""),"FieldKit · 部署完成");
   }catch(Exception ex){
     Render(true);Info(ex is ArchiveFailure?"资源已切换，旧版归档失败。请保留文件并打开「一键诊断」。":completed?"资源已部署，后续操作未完成。":"部署未完成，请打开「一键诊断」查看建议。");
     Error(ex,completed?FailureAt.SaveAfterDeploy:FailureAt.Deployment);
   }
   finally{deploying=false;w.IsEnabled=true;}
 }
}
}
