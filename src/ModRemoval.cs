// FieldKit · 第一作者 GPT-6.3 Astra  联合作者 开个玩啸（B 站）
using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using Dict=System.Collections.Generic.Dictionary<string,object>;

namespace FieldKit {
partial class Store {
 internal string ModBin=>Path.Combine(Dir,"FieldKit-Recycle");
 internal sealed class Removal {
   internal Mod Item;
   internal string Path,Hash,Stamp,Json;
   internal List<string> Profiles=new List<string>();
 }
 internal static bool ModFile(string name)=>!string.IsNullOrEmpty(name)&&ValidFile(name)&&Same(Path.GetExtension(name),".fbmod")&&ValidNameForPath(name);
 static bool ValidNameForPath(string name)=>name==name.Trim()&&!Regex.IsMatch(name,@"^(con|prn|aux|nul|com\d|lpt\d)(\.|$)",RegexOptions.IgnoreCase);
 void RemovalGuard(){
   if(Dirty)throw new IOException("有未保存的勾选或排序，请先保存方案或撤销更改。");
   Guard();
   if(Batch.Pending(this))throw new IOException("请先在「工具与备份」中检查中断的安装。");
   LibraryHub.LocalOnly(Dir);Regular(ModBin);
 }
 internal Removal ReviewRemoval(Mod item){
   RemovalGuard();
   if(item==null||!Mods.Contains(item)||!ModFile(item.File))throw new IOException("请选择当前库中的单个 .fbmod 文件。");
   var path=Path.Combine(Dir,item.File);Regular(path);
   if(!File.Exists(path))throw new IOException("文件已移动或缺失，请刷新模组库。");
   if(new FileInfo(path).Length!=item.Size&&item.Digest!="")throw new IOException("文件大小已改变，请刷新后核对。");
   var hash=item.Digest==""?Sha(path):item.Digest;
   var review=new Removal{Item=item,Path=path,Hash=hash,Stamp=Stamp};
   var source=LibraryHub.Source.Read(Config);
   if(source.Stamp!=Stamp)throw new IOException("方案配置已更改，请刷新。");
   var doc=Js().Deserialize<Dict>(File.ReadAllText(Config));
   var packs=(Dict)GetGame(doc)["Packs"];
   foreach(var pair in source.Packs){
     var entries=pair.Value.Split(new[]{'|'},StringSplitOptions.RemoveEmptyEntries);
     var remaining=entries.Where(e=>!Same(e.Substring(0,e.LastIndexOf(':')),item.File)).ToArray();
     if(remaining.Length==entries.Length)continue;
     review.Profiles.Add(pair.Key);
     packs[pair.Key]=string.Join("|",remaining);
   }
   if(review.Profiles.Count>0)review.Json=Js().Serialize(doc);
   Guard();return review;
 }
 internal string RemoveMod(Removal approved){
   using(var gate=Writer()){
     var next=ReviewRemoval(approved.Item);
     if(next.Stamp!=approved.Stamp||next.Path!=approved.Path||next.Hash!=approved.Hash||next.Json!=approved.Json)
       throw new IOException("确认期间文件或方案发生变化，已停止删除，请刷新后重试。");
     if(next.Item.Digest!=""&&Sha(next.Path)!=next.Hash)throw new IOException("文件内容已改变，请刷新后核对。");
     string folder=Path.Combine(ModBin,DateTime.Now.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N").Substring(0,12));
     string target=Path.Combine(folder,next.Item.File+".removed");
     Regular(target);Directory.CreateDirectory(folder);Regular(target);
     Guard();Regular(next.Path);
     File.Move(next.Path,target);
     try{
       Regular(target);
       if(Sha(target)!=next.Hash)throw new IOException("文件内容已变化，已中止操作。");
       Guard();
       if(next.Json!=null)WriteWithBackup(next.Json);
     }catch(Exception ex){
       try{Regular(next.Path);Regular(target);File.Move(target,next.Path);}
       catch(Exception rollback){throw new IOException("未能回退，原文件已移入模组回收站，请核对同名文件。\n"+target,new AggregateException(ex,rollback));}
       throw;
     }
     return target;
   }
 }
 internal sealed class BinItem {
   internal string Name,Path,Time;
   public override string ToString()=>Time+"    "+Name;
 }
 internal IEnumerable<BinItem> Recycled(){
   Regular(ModBin);
   if(!Directory.Exists(ModBin))yield break;
   foreach(var dir in new DirectoryInfo(ModBin).EnumerateDirectories().OrderByDescending(d=>d.Name)){
     if((dir.Attributes&FileAttributes.ReparsePoint)!=0||!Regex.IsMatch(dir.Name,@"^\d{8}-\d{6}-[0-9a-f]{12}$"))continue;
     foreach(var f in dir.EnumerateFiles("*.fbmod.removed")){
       if((f.Attributes&FileAttributes.ReparsePoint)!=0||!Same(f.Extension,".removed"))continue;
       string name=Path.GetFileNameWithoutExtension(f.Name);
       if(ModFile(name))yield return new BinItem{Name=name,Path=f.FullName,Time=dir.CreationTime.ToString("yyyy-MM-dd HH:mm")};
     }
   }
 }
 internal void RestoreMod(BinItem item){
   using(var gate=Writer()){
     RemovalGuard();
     var copy=Recycled().FirstOrDefault(x=>x.Path==item.Path&&x.Name==item.Name);
     if(copy==null)throw new IOException("回收站内容已更改，请重新打开。");
     var to=Path.Combine(Dir,copy.Name);
     Regular(copy.Path);Regular(to);
     if(File.Exists(to)||Directory.Exists(to))throw new IOException("模组库中已有同名文件。为防止覆盖，请先核对文件。");
     Guard();File.Move(copy.Path,to);
     // Keep any newer profile edits. Only the original file is restored.
     try{Directory.Delete(Path.GetDirectoryName(copy.Path),false);}catch(IOException){}catch(UnauthorizedAccessException){}
   }
 }
}

partial class App {
 bool CanTrash(Mod m)=>m!=null&&Store.ModFile(m.File)&&File.Exists(Path.Combine(lib.Dir,m.File));
 bool ModOperationReady(){
   if(busy||deploying){Info("请等待当前操作完成后再管理文件。");return false;}
   if(preview)return false;
   return true;
 }
 void TrashMod(Mod item){
   if(!ModOperationReady()||item==null)return;
   var db=lib;
   var plan=db.ReviewRemoval(item);
   var profiles=plan.Profiles;
   string impact=profiles.Count==0?"当前配置没有方案引用它。":
     "将从当前配置的 "+profiles.Count+" 个方案移除此文件并备份配置。\n"+
     string.Join("、",profiles.Take(6).Select(s=>"「"+s+"」"))+(profiles.Count>6?" 等":"");
   if(!Confirm("将这个模组移到 FieldKit 回收站？\n\n"+plan.Path+"\n\n"+impact+
     (!db.Independent&&profiles.Count>0?"\n当前直接编辑 Frosty 原配置，该配置也会更新。":"")+
     "\n共用此目录的其他管理器也将找不到该文件。仅想停用时请取消勾选。"+
     "\n\n现有部署不变。可从「工具与备份」还原文件，原勾选和顺序需另行恢复。"))return;
   if(db!=lib||!ModOperationReady())return;
   db.RemoveMod(plan);
   Maintenance.Log(db,"mod.recycled");
   selected=null;
   db.Open(db.Current);Render();
   Info("文件已移入「工具与备份 → 模组回收站」。"+(db.Active.Any()?"请重新部署以应用更改。":"离线启动时请取消加载模组方案。"));
 }
 void OpenModBin(){
   if(!ModOperationReady())return;
   var db=lib;
   var entries=db.Recycled().ToList();
   if(entries.Count==0){MessageBox.Show(w,"当前模组库的回收站为空。","FieldKit · 模组回收站");return;}
   var dialog=new Window{Owner=w,Title="FieldKit · 模组回收站",WindowStartupLocation=WindowStartupLocation.CenterOwner,
     Width=610,Height=390,MinWidth=470,MinHeight=305,Background=B("F4F6F2"),FontFamily=w.FontFamily,FontSize=14};
   var panel=new DockPanel{Margin=new Thickness(20)};
   dialog.Content=panel;
   var hint=Label("选择要还原的文件。还原后请核对勾选和顺序，重新部署后生效。",14,"23473F",true);
   hint.TextWrapping=TextWrapping.Wrap;hint.Margin=new Thickness(0,0,0,12);
   DockPanel.SetDock(hint,Dock.Top);panel.Children.Add(hint);
   var actions=new DockPanel{Margin=new Thickness(0,14,0,0)};
   DockPanel.SetDock(actions,Dock.Bottom);panel.Children.Add(actions);
   var open=new Button{Content="打开回收站目录",Padding=new Thickness(12,6,12,6)};
   var cancel=new Button{Content="取消",IsCancel=true,Padding=new Thickness(16,6,16,6)};
   var ok=new Button{Content="还原文件",Padding=new Thickness(16,6,16,6),Margin=new Thickness(10,0,0,0),IsEnabled=false};
   DockPanel.SetDock(ok,Dock.Right);actions.Children.Add(ok);
   DockPanel.SetDock(cancel,Dock.Right);actions.Children.Add(cancel);
   open.HorizontalAlignment=HorizontalAlignment.Left;actions.Children.Add(open);
   var list=new ListBox{ItemsSource=entries,Background=B("FFFFFF"),Foreground=B("23473F"),Padding=new Thickness(7)};
   panel.Children.Add(list);
   list.SelectionChanged+=(s,e)=>ok.IsEnabled=list.SelectedItem!=null;
   ok.Click+=(s,e)=>dialog.DialogResult=true;
   open.Click+=(s,e)=>{try{Store.Regular(db.ModBin);Explore(db.ModBin);}catch(Exception ex){MessageBox.Show(dialog,ex.Message);}};
   if(dialog.ShowDialog()!=true||db!=lib||!ModOperationReady())return;
   var item=(Store.BinItem)list.SelectedItem;
   db.RestoreMod(item);
   Maintenance.Log(db,"mod.restored");
   db.Open(db.Current);filter=0;selected=db.Mods.FirstOrDefault(x=>Store.Same(x.File,item.Name));
   El<TextBox>("Search").Clear();Render(true);
   Info("已还原 "+item.Name+"。请核对勾选和顺序，必要时从备份恢复方案。");
 }
}
}
