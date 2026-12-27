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
 string StarterHint()=>lib.OriginalFrosty?"Frosty 原方案只读，先保存到副本再管理文件。":lib.Mods.Count==0?"用过 Frosty？点「配置向导」找回方案。":lib.Independent?"勾选模组 → 一键部署。准备好后再去「启动游戏」。":"按当前勾选部署到独立的 FieldKit 方案。";
 async void Deploy(){
   if(busy||deploying)return;
   bool completed=false;
   try{
    lib.Guard();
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
    if(fresh.Length>0){foreach(var m in fresh)m.On=true;plan.Compare();}else lib.Compare();
    var summary=string.Join("\n",enabled.Take(8).Select(m=>"  "+m.File));
    var conflicts=fresh.Length>0?plan.Conflicts:lib.Conflicts;
    string download="\n"+BuildTools.Consent;
    if(!Confirm((fresh.Length>0?"导入并部署 ":"部署 ")+enabled.Length+" 个包到 ModData\\FieldKit？\n"+summary+(enabled.Length>8?"\n  …":"")+
      (conflicts>0?"\n有 "+conflicts+" 对资源冲突，靠后的模组可能覆盖前者。":"")+
      download+(lib.Independent?"\n成功后保存当前独立方案。":"\n不改写 Frosty 配置。")+
      "\n保留上一次部署。仅使用可信模组。\n只生成资源，离线人机需另备兼容的 MSK 环境。"))return;
    for(int i=0;i<fresh.Length;i++){
      var item=lib.Mods.FirstOrDefault(m=>Store.Same(m.File,fresh[i].File));
      if(item==null){lib.Import(sources[i]);item=lib.Mods.Last();}
      if(item.Digest!=fresh[i].Digest)throw new IOException("同名文件内容不同，请核对 "+item.File);
      item.On=true;
      lib.Mods.Remove(item);lib.Mods.Add(item);
    }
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
    MessageBox.Show(w,"已生成 "+enabled.Length+" 个模组的资源。\n"+DeployPack.Target(lib)+
      (bot?"\n\n检测到单人组件文件。可在「启动游戏」页勾选加载 FieldKit 方案。":"\n\n当前未检测到常用的 MSK 单人组件。离线人机还需另备兼容环境和加载器。")+
      "\n未启动游戏，未验证实际加载。"+(lib.Dirty?"\n如需记住本次勾选，请点击「保存方案」。":""),"FieldKit · 部署完成");
   }catch(Exception ex){
     Render(true);Info(completed?"资源已部署，后续操作未完成。":"部署未完成，请打开「一键诊断」查看建议。");
     Error(ex,completed?FailureAt.SaveAfterDeploy:FailureAt.Deployment);
   }
   finally{deploying=false;w.IsEnabled=true;}
 }
}
}
