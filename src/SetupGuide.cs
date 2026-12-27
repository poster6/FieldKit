// FieldKit · 第一作者 GPT-6.3 Astra  联合作者 开个玩啸（B 站）
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using Microsoft.Win32;
namespace FieldKit {
sealed partial class SetupGuide {
 readonly LibraryHub hub;
 readonly Window win;
 readonly StackPanel body=new StackPanel();
 readonly TextBlock title=new TextBlock(),step=new TextBlock();
 readonly Border[] progress=new Border[3];
 readonly Button next,back;
 readonly ScrollViewer scroll;
 LibraryHub.Source source;
 string game,chosen,folder,history;
 int page,mode; // 0 Frosty, 1 new, 2 saved, 3 files only
 List<string> dirs=new List<string>();
 HashSet<string> names=new HashSet<string>();
 readonly bool front;
 Brush Ink(string code){
   if(front)switch(code){
    case "E4F2ED":code="2A3946";break;
    case "006C5D":code="FFAB62";break;
    case "E0E7E1":code="41596B";break;
    case "FFFEFC":code="172735";break;
    case "F4F7F5":code="101B26";break;
    case "193F38":code="172D3D";break;
    case "FFD18F":case "8B5224":case "994C19":case "9C511A":code="FFB375";break;
    case "FFFFFF":code="223746";break;
    case "155647":code="AE420E";break;
    case "B6CEC8":case "CDDBD6":code="587282";break;
    case "415E56":code="C9DAE5";break;
    default:code="F3F7FA";break;
   }
   return new SolidColorBrush((Color)ColorConverter.ConvertFromString("#"+code));
 }
 Button Btn(string label,Action action,bool primary=false){
   var b=new Button{Content=label,Cursor=System.Windows.Input.Cursors.Hand,Padding=new Thickness(15,7,15,7),
    Foreground=primary?Brushes.White:Ink("1A4941"),Background=Ink(primary?"155647":"FFFFFF"),BorderBrush=Ink(primary?"155647":"B6CEC8"),MinHeight=35};
   b.Click+=(s,e)=>{try{action();}catch(Exception ex){MessageBox.Show(Window.GetWindow(b),ex.Message,"FieldKit · 请核对",MessageBoxButton.OK,MessageBoxImage.Warning);}};
   return b;
 }
 internal SetupGuide(Window owner,string current,LibraryHub storage,bool dark=false){
   front=dark;
   hub=storage;
   win=new Window{Title="FieldKit  /  配置向导",Width=Math.Min(760,SystemParameters.WorkArea.Width-16),Height=Math.Min(615,SystemParameters.WorkArea.Height-25),
     WindowStartupLocation=owner==null?WindowStartupLocation.CenterScreen:WindowStartupLocation.CenterOwner,
     FontFamily=new FontFamily("Microsoft YaHei UI"),FontSize=14,Background=Ink("F4F7F5")};
   if(owner!=null){
     win.Owner=owner;
     foreach(object key in owner.Resources.Keys)win.Resources[key]=owner.Resources[key];
   }
   var panel=new DockPanel{Background=Ink("F4F7F5")};win.Content=panel;
   var head=new StackPanel{Margin=new Thickness(26,15,26,16)};
   step.Foreground=Ink("FFD18F");step.FontSize=13;step.FontWeight=FontWeights.SemiBold;
   title.Foreground=Brushes.White;title.FontWeight=FontWeights.Bold;title.FontSize=23;title.Margin=new Thickness(0,7,0,0);
   var stages=new DockPanel();var line=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
   for(int i=0;i<3;i++){
     progress[i]=new Border{Height=3,Width=49,Margin=new Thickness(5,0,0,0),CornerRadius=new CornerRadius(front?0:2)};
     line.Children.Add(progress[i]);
   }
   DockPanel.SetDock(line,Dock.Right);stages.Children.Add(line);stages.Children.Add(step);
   head.Children.Add(stages);head.Children.Add(title);
   var strip=new Border{Background=Ink("193F38"),Child=head};DockPanel.SetDock(strip,Dock.Top);panel.Children.Add(strip);
   var foot=new DockPanel{Margin=new Thickness(26,12,26,17),LastChildFill=false};DockPanel.SetDock(foot,Dock.Bottom);panel.Children.Add(foot);
   next=Btn("下一步",Forward,true);back=Btn("上一步",()=>{page--;Draw();});
   var cancel=Btn("取消",()=>win.DialogResult=false);cancel.IsCancel=true;
   next.IsDefault=true;next.Margin=new Thickness(10,0,0,0);
   DockPanel.SetDock(next,Dock.Right);DockPanel.SetDock(cancel,Dock.Right);
   foot.Children.Add(next);foot.Children.Add(cancel);foot.Children.Add(back);
   body.Margin=new Thickness(26,10,26,14);
   scroll=new ScrollViewer{Content=body,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};panel.Children.Add(scroll);
   try{source=LibraryHub.Source.Read(hub.Legacy);}catch{}
   game=current??(Locations.ValidGame(source?.Game)?source.Game:Locations.Detect());
   chosen=source?.Selected;
   mode=source!=null?0:1;
   Draw();
 }
 TextBlock Text(string text,bool strong=false,string color=null){
   var t=new TextBlock{Text=text,TextWrapping=TextWrapping.Wrap,FontSize=strong?16:14,FontWeight=strong?FontWeights.SemiBold:FontWeights.Normal,
     Foreground=Ink(color??(strong?"153D35":"415E56")),Margin=new Thickness(0,strong?11:6,0,2)};
   body.Children.Add(t);return t;
 }
 void Row(string path,string label,Action click){
   var line=new DockPanel{Margin=new Thickness(0,6,0,5)};
   var b=Btn(label,click);b.VerticalAlignment=VerticalAlignment.Center;DockPanel.SetDock(b,Dock.Right);line.Children.Add(b);
   line.Children.Add(new TextBox{Text=path??"未找到",IsReadOnly=true,Padding=new Thickness(7,5,7,5),Margin=new Thickness(0,0,10,0),
     VerticalContentAlignment=VerticalAlignment.Center,BorderBrush=Ink("CDDBD6"),ToolTip=path,TextWrapping=TextWrapping.Wrap,MaxHeight=83,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
   body.Children.Add(line);
 }
 ComboBox List(IEnumerable<string> entries,int selected){
   var c=new ComboBox{Height=37,Padding=new Thickness(8,6,8,6),Margin=new Thickness(0,6,0,2),ItemsSource=entries.ToArray(),SelectedIndex=selected};
   body.Children.Add(c);return c;
 }
 string Pick(string label,string filter){
    var dlg=new OpenFileDialog{Title=label,Filter=filter,CheckFileExists=true,DereferenceLinks=false};
    return dlg.ShowDialog(win)==true?dlg.FileName:null;
 }
 void PickGame(){
   string f=Pick("选择战地 1 安装目录下的 bf1.exe","战地 1|bf1.exe");
   if(f==null)return;
   if(!Store.Same(Path.GetFileName(f),"bf1.exe"))throw new IOException("请选择 bf1.exe。");
   var g=Path.GetDirectoryName(f);LibraryHub.LocalOnly(g);FirstRun.Check(g);
   game=g;folder=null;Discover();Draw();
 }
 void PickConfig(){
   string file=Pick("选择原方案配置，不会改写它","方案配置|*.json;*.json.bak;*.bak");
   if(file==null)return;
   var s=LibraryHub.Source.Read(file);source=s;chosen=s.Selected;
   if(game==null&&Locations.ValidGame(s.Game))game=s.Game;
   folder=null;Discover();Draw();
 }
 void PickFolder(){
   var file=Pick("选择原寒霜程序，或实际模组库中的任意 .fbmod","寒霜管理器或模组|FrostyModManager.exe;*.fbmod|模组|*.fbmod|程序位置（仅读取目录）|*.exe");
   if(file==null)return;
   string d=LibraryHub.FromFile(file);
   var files=LibraryHub.Files(d);
   if(files.Count==0)throw new IOException("这里没有 .fbmod。请在原模组库中选择一个 .fbmod。");
   folder=d;if(!dirs.Any(x=>Store.Same(x,d)))dirs.Insert(0,d);Draw();
 }
 void Discover(){
   if(mode!=0&&mode!=3)return;
   dirs=LibraryHub.Candidates(hub.Paths(game??""));
   folder=null;
   if(dirs.Count==1)folder=dirs[0];
   else if(mode==0&&source!=null&&chosen!=null){
     var on=source.Enabled(chosen);
     if(on.Count>0){
       var exact=dirs.Where(x=>{try{return on.IsSubsetOf(LibraryHub.Files(x));}catch{return false;}}).ToList();
       if(exact.Count==1)folder=exact[0];
     }
   }
 }
 void Start(){
   Text("选一种方式。最后点「完成配置」才会保存，不会启动游戏。",false);
   var ids=hub.History().ToList();
   var options=new[]{"用过 Frosty，沿用原方案","从零开始，建立新方案","打开已保存的库","仅定位模组文件"};
   var notes=new[]{"复制勾选和顺序，保留原配置。两个管理器仍会共用模组文件。","选游戏里的 bf1.exe，之后再导入模组。开局还要准备 MSK 和 AI Patch。","切回之前保存的 FieldKit 模组库，或已经导入的方案副本。","只有 .fbmod 文件、找不到旧方案时选这项。初始全部不勾选。"};
   for(int i=0;i<options.Length;i++){
     if(i==2&&ids.Count==0)continue;
     int n=i;
     var card=new Border{Margin=new Thickness(0,8,0,0),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(front?1:10)};
     var col=new StackPanel{Margin=new Thickness(8,0,0,0)};
     col.Children.Add(new TextBlock{Text=options[i],FontWeight=FontWeights.SemiBold,FontSize=16,Foreground=Ink("174C40")});
     col.Children.Add(new TextBlock{Text=notes[i],TextWrapping=TextWrapping.Wrap,FontSize=13,Foreground=Ink("415E56"),Margin=new Thickness(0,3,0,0)});
     var r=new RadioButton{Content=col,GroupName="path",IsChecked=n==mode,Background=Brushes.Transparent,
       VerticalContentAlignment=VerticalAlignment.Center,Padding=new Thickness(6,10,9,10),Margin=new Thickness(13,0,0,0),
       HorizontalContentAlignment=HorizontalAlignment.Stretch,Cursor=System.Windows.Input.Cursors.Hand};
     System.Windows.Automation.AutomationProperties.SetName(r,options[i]+"。"+notes[i]);
     void Paint(){
       card.Background=Ink(r.IsChecked==true?"E4F2ED":"FFFEFC");
       card.BorderBrush=Ink(r.IsChecked==true||r.IsMouseOver||r.IsKeyboardFocused?"006C5D":"E0E7E1");
     }
     r.Checked+=(s,e)=>{mode=n;Paint();};r.Unchecked+=(s,e)=>Paint();
     r.MouseEnter+=(s,e)=>Paint();r.MouseLeave+=(s,e)=>Paint();r.GotKeyboardFocus+=(s,e)=>Paint();r.LostKeyboardFocus+=(s,e)=>Paint();
     card.Child=r;body.Children.Add(card);Paint();
   }
   Text("游戏、Frosty 和 FieldKit 可以放在不同盘。请选本机普通文件夹。",false,"8B5224");
 }
 void SelectPaths(){
   if(mode==2){
     Text("已保存的 FIELDKIT 库",true);
     var ids=hub.History().ToList();
     if(ids.Count==0){Text("没有可用的库，请返回上一步。");return;}
     var labels=new List<string>();
     foreach(var id in ids){
       try{var p=hub.PathFor(id);var s=LibraryHub.Source.Read(p);
         labels.Add((id=="local"?"原独立库":File.GetLastWriteTime(p).ToString("yyyy-MM-dd HH:mm"))+"   ·   "+s.Selected+"   ·   "+(s.Linked??s.Game));}
       catch{labels.Add("配置不可读，请核对备份");}
     }
     var c=List(labels,Math.Max(0,ids.IndexOf(history)));history=ids[c.SelectedIndex];
     c.SelectionChanged+=(s,e)=>history=ids[c.SelectedIndex];
     Text("下一步会先检查原目录是否还在，并显示当前选择。");return;
   }
   Text("游戏目录",true);Row(game,"选择 bf1.exe",PickGame);
   if(mode==1){Text("独立模组库",true);Text("使用游戏目录下的 MOD\\FieldKit\\Mods。首次打开时没有模组也可以继续。");return;}
   if(mode==0){
     Text("寒霜配置与方案",true);Row(source?.Config,"选择配置",PickConfig);
     if(source==null)Text("未读到标准配置。请选 %LOCALAPPDATA%\\Frosty\\manager_config.json 或有效备份，也可选原方案的 Patch\\mods.json。",false,"994C19");
     else{
       var keys=source.Packs.Keys.ToList();
       var c=List(keys.Select(x=>x+"    ·    启用 "+source.Enabled(x).Count),keys.IndexOf(chosen));
       c.SelectionChanged+=(s,e)=>{if(c.SelectedIndex>=0){chosen=keys[c.SelectedIndex];Draw();}};
       if(source.Game!=null&&!Store.Same(source.Game,game))Text("原配置与当前游戏路径不同。请确认所选 bf1.exe 属于要使用的安装。",false,"9C511A");
     }
   }
   Text("实际存放 .fbmod 的文件夹",true);
   if(dirs.Count>1){
     var c=List(new[]{"发现多个位置，请选择一个"}.Concat(dirs),dirs.FindIndex(x=>Store.Same(x,folder))+1);
     c.SelectionChanged+=(s,e)=>{folder=c.SelectedIndex<1?null:dirs[c.SelectedIndex-1];Draw();};
   }
   Row(folder,"定位寒霜或模组",PickFolder);
   if(folder==null)Text("选择 FrostyModManager.exe 或原库内任意一个 .fbmod，不会运行所选文件。");
   else{
     try{
       names=LibraryHub.Files(folder);var summary=names.Count+" 个 .fbmod";
       if(mode==0&&source!=null){var want=source.Enabled(chosen);summary+="    ·    已匹配启用项 "+want.Count(names.Contains)+" / "+want.Count;}
       Text(summary,true);
     }catch{Text("此位置无法读取，请重新选择。",false,"994C19");}
   }
 }
 string targetGame,targetFolder,targetPack;
 HashSet<string> want;
 void Preview(){
   if(mode==2){
     var s=LibraryHub.Source.Read(hub.PathFor(history));
     targetGame=s.Game;targetFolder=s.Linked??Path.Combine(targetGame,"MOD","FieldKit","Mods");targetPack=s.Selected;want=s.Enabled(targetPack);
   }else{
     if(mode==0&&source==null)throw new IOException("请选择寒霜配置。没有原始方案时，返回选择「仅定位模组文件」。");
     targetGame=game;targetPack=mode==0?chosen:"FieldKit";
     targetFolder=mode==1?null:folder;
     want=mode==0?source.Enabled(chosen):new HashSet<string>();
   }
   if(!Locations.ValidGame(targetGame))throw new IOException("游戏位置无效。请确认 bf1.exe、Data 和 Patch 文件完整。");
   if(mode!=1&&targetFolder==null)throw new IOException("请先确认模组库位置。");
   var d=targetFolder??Path.Combine(targetGame,"MOD","FieldKit","Mods");
   names=mode==1&&!Directory.Exists(d)?new HashSet<string>():LibraryHub.Files(d);
   var missing=want.Where(x=>!names.Contains(x)).ToArray();
   if(missing.Length>0&&mode==0){
     var note="还有 "+missing.Length+" 个启用项未匹配。请核对方案和文件夹，先不要部署。\n\n"+string.Join("\n",missing.Take(6))+
       "\n\n若原方案包含集合包或缺失文件，可返回选择「仅定位模组文件」。";
     throw new IOException(note);
   }
 }
 void Summary(){
   Text("游戏位置",true);Text(targetGame);
   Text("模组库  ·  "+names.Count+" 个文件",true);Text(targetFolder??Path.Combine(targetGame,"MOD","FieldKit","Mods"));
   Text("打开「"+targetPack+"」  ·  启用 "+want.Count+" 项",true);
   if(mode==0&&source.Game==null)Text("导入的是清单或无原路径的配置。请核对游戏与加载顺序。",false,"9C511A");
   if(mode==0)Text("保存 "+source.Packs.Count+" 个方案的勾选与顺序副本，原寒霜配置不变。两边共用模组文件，导入或删除文件会影响原库。只想停用时请取消勾选。");
   if(mode==0&&source.Game!=null&&!Store.Same(targetGame,source.Game))Text("游戏位置与原配置不同，完成前请再次确认。",false,"994C19");
   if(mode==1)Text("只使用原游戏资源时不用预装 Frosty。进入「启动游戏」后按检查结果操作，缺少 MSK 时先通过作者控制台导入。");
   if(mode==3)Text("只关联此目录，启用项需手动勾选。新导入的文件也会放在这里。");
   if(mode==2)Text("只切换当前库。完成后请检查缺失项和冲突提示。");
   Text("下一步怎么做",true);
   Text(mode==1?"核对版本搭配。MSK 0.5.1 配 AI Patch 0.8.1 开发版，MSK 0.4 配 0.7.9 公开版。环境就绪后点「启动离线游戏」。":"在「本地模组」检查已启用数量和加载顺序，确认后点「一键部署」，再到「启动游戏」检查环境。");
   Text("本次只保存库选择，不会自动部署、安装组件或启动游戏。",false,"8B5224");
 }
 void Forward(){
   if(page==0){Discover();page=1;Draw();return;}
   if(page==1){Preview();page=2;Draw();return;}
   Preview();
   if(mode==0&&want.Count==0&&source.Packs.Keys.Any(k=>source.Enabled(k).Count>0)&&
      MessageBox.Show(win,"当前选择的方案没有启用任何模组，其他方案里有启用项。仍然打开空方案？","FieldKit · 检查方案",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
   string id=mode==2?history:hub.Create(targetGame,targetFolder,mode==0?source:null,targetPack);
   hub.Activate(id);
   win.DialogResult=true;
 }
 void Draw(){
   body.Children.Clear();step.Text="FIELDKIT    /    配置向导        0"+(page+1)+"   /   03";
   title.Text=new[]{"你想怎样设置模组库？","确认游戏和模组的位置","检查配置，准备完成"}[page];
   for(int i=0;i<3;i++)progress[i].Background=Ink(i<=page?"FFD18F":"415E56");
   back.Visibility=page==0?Visibility.Collapsed:Visibility.Visible;
   next.Content=page==2?"完成配置":"下一步";
   if(page==0)Start();else if(page==1)SelectPaths();else Summary();
   scroll.ScrollToTop();
 }
 internal bool NewGame=>mode==1;
 internal bool Run()=>win.ShowDialog()==true;
}
}
