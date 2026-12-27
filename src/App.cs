// FieldKit · 第一作者　GPT-6.3 Astra    联合作者　开个玩啸（B 站）
using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using System.Windows.Markup;
using System.Reflection;
using System.Diagnostics;
using System.Collections.Generic;
using Microsoft.Win32;
using static System.Windows.VerticalAlignment;

[assembly:AssemblyTitle("FieldKit · 战地 1 离线模组管理器")]
[assembly:AssemblyProduct("FieldKit")]
[assembly:AssemblyCompany("GPT-6.3 Astra / 开个玩啸")]
[assembly:AssemblyDescription("第一作者 GPT-6.3 Astra ｜ 联合作者 开个玩啸 ｜ 战地 1 离线模组管理器")]
[assembly:AssemblyCopyright("第一作者 GPT-6.3 Astra · 联合作者 开个玩啸")]
namespace FieldKit {
partial class App {
 Store lib;
 Window w;
 T El<T>(string id)where T:FrameworkElement => (T)w.FindName(id);
 TextBlock Text(string id)=>El<TextBlock>(id);
 Button Btn(string id)=>El<Button>(id);
 ComboBox Profile=>El<ComboBox>("Profiles");
 ListBox Rows=>El<ListBox>("Rows");
 Mod selected; int filter;bool rendering;

 static TextBlock Label(string s,int font=13,string color="203F38",bool bold=false){
  return new TextBlock{Text=s,FontSize=font,Foreground=B(color),VerticalAlignment=Center,FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,TextTrimming=TextTrimming.CharacterEllipsis};
 }
 void Info(string msg){Text("Status").Text=msg;Text("Status").ToolTip=msg;}
 void Error(Exception ex,FailureAt origin=FailureAt.None){Maintenance.Log(lib,"operation",ex);
   var code=Incidents.Classify(ex);
   RememberFailure(ex,origin,code);
#if FIELDKIT_TEST
   if(preview){testUiError=ex;Console.Error.WriteLine(ex);return;}
#endif
   string text=ex.Message;
   if(ex is BuildFailure failure){
     if(failure.FileName!=null)text+="\n"+failure.FileName;
     if(MessageBox.Show(w,text+"\n\n现在打开「一键诊断」？","FieldKit · 部署未完成",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.Yes)==MessageBoxResult.Yes)
       w.Dispatcher.BeginInvoke(new Action(()=>{if(w.IsVisible)Diagnostics();}));
     return;
   }
   if(code!="IO"){
     var tip=Incidents.Tip(code);
     if(!text.Contains(tip))text+="\n\n"+tip;
     text+="\n\n点右上角「一键诊断」查看本机检查与反馈摘要。";
   }
   MessageBox.Show(w,text,"FieldKit · 操作未完成",MessageBoxButton.OK,MessageBoxImage.Warning);}
 bool Confirm(string msg){
#if FIELDKIT_TEST
   if(preview){testConfirmation=msg;return false;}
#endif
   return MessageBox.Show(w,msg,"FieldKit · 确认操作",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes;
 }
 bool Discard()=>lib==null||!lib.Dirty||Confirm("放弃当前方案尚未保存的勾选和排序？");
 void Click(string name,Action fn){Btn(name).Click+=(s,e)=>{try{fn();}catch(Exception ex){Error(ex);}};}
 void Choose(string key){
   var next=new Store(lib?.Fixture==true?lib.Config:null);next.Open(key);UseStore(next);
 }
 void UseStore(Store next){
   lib=next;
   selected=lib.Active.FirstOrDefault(m=>m.Overlaps.Count>0)??lib.Active.FirstOrDefault()??lib.Mods.FirstOrDefault();
   rendering=true; Profile.ItemsSource=lib.Packs.Keys.ToList();Profile.SelectedItem=lib.Current;
   El<TextBox>("Search").Text="";filter=0;rendering=false;
   Text("PathText").Text=lib.Game;Text("PathText").ToolTip=lib.Game;
   if(onlineEnvironment!=null)onlineEnvironment.Text="按本机版本对照公开更新";
   Btn("Frosty").Visibility=lib.Independent||!File.Exists(Path.Combine(lib.Game,"FrostyModManager","FrostyModManager.exe"))?Visibility.Collapsed:Visibility.Visible;
   Btn("Folder").ToolTip=lib.Dir;
   Btn("Save").Content=lib.OriginalFrosty?"保存到副本":"保存方案";
   Btn("Save").ToolTip=lib.OriginalFrosty?"另存到 FieldKit。保留 Frosty 原配置，共用原模组文件。":"备份并保存勾选和顺序，不会部署。";
   Btn("TrashMod").ToolTip=lib.OriginalFrosty?"请先保存到副本":"移到 FieldKit 回收站，确认前可查看关联方案";
   Info(StarterHint());
   Render(true);
 }
 public App(Store store){
  lib=store;opening=store==null&&!preview;
  using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("Main.xaml"))w=(Window)XamlReader.Load(stream);
  SetPalette(settings.Front);
  w.Title=Release.Title;Text("Version").Text="FIELDKIT    /    "+Release.Name;
  w.MinHeight=Math.Min(w.MinHeight,Math.Max(400,SystemParameters.WorkArea.Height-16));
  w.MinWidth=Math.Min(w.MinWidth,Math.Max(700,SystemParameters.WorkArea.Width-16));
  w.Height=Math.Min(w.Height,SystemParameters.WorkArea.Height-16);
  w.Width=Math.Min(w.Width,SystemParameters.WorkArea.Width-16);
  w.SizeChanged+=(s,e)=>FitWindow();
  Profile.SelectionChanged+=(s,e)=>{
    if(rendering)return;
    try{if(Discard()){Choose(Profile.SelectedItem as string);return;}}catch(Exception ex){Error(ex);}
    rendering=true;Profile.SelectedItem=lib.Current;rendering=false;
  };
  Rows.SelectionChanged+=(s,e)=>{if(rendering)return;selected=(Rows.SelectedItem as ListBoxItem)?.Tag as Mod;Details();};
  El<TextBox>("Search").TextChanged+=(s,e)=>{if(!rendering)Render(true);};
  foreach(string name in new[]{"Undo","Rescan"})Click(name,()=>{if(Discard())Choose(lib.Current);});
  Click("Folder",()=>Explore(lib.Dir));
  Click("Guide",Guide);
  Click("Diagnostics",()=>{
    if(opening||busy||deploying)return;
    if(lib!=null){Diagnostics();return;}
    if(Confirm("还没有可读取的游戏和模组目录，暂时无法检查文件。\n\n现在打开「配置向导」选择 bf1.exe 和模组库吗？配置后再点「一键诊断」。"))Guide();
  });

  var menu=new ContextMenu{FontFamily=w.FontFamily,FontSize=14};
  Action<string,Action> option=(label,command)=>{
    var item=new MenuItem{Header=label,Padding=new Thickness(9,7,16,7)};
    item.Click+=(s,e)=>{try{command();}catch(Exception ex){Error(ex);}};
    menu.Items.Add(item);
  };
  option("一键诊断与寒霜组件…",Diagnostics);
  option("首次配置与切换模组库…",Guide);
  option("切换到上一次部署的资源",()=>{
   if(!busy&&Confirm("交换 FieldKit 当前和上一版部署？只切换资源，不改动已保存的方案和勾选。")){
    DeployPack.Undo(lib);Render(true);Info("已切换资源，当前勾选未改变。");
   }
  });
  option("查看离线组件及启动方案",()=>MessageBox.Show(w,lib.Components(),"FieldKit · 本机状态"));
  option("打开游戏 MOD 文件夹",()=>Explore(Path.Combine(lib.Game,"MOD")));
  option("模组回收站…",OpenModBin);
  menu.Items.Add(new Separator());
  option("检查中断的安装",()=>{if(!lib.Dirty)Recover(true);else Info("请先保存或撤销本地改动。");});
  option("打开诊断日志",()=>Explore(Maintenance.LogDirectory(lib)));
  option("打开自动备份目录",()=>{Store.Regular(lib.Backup);Directory.CreateDirectory(lib.Backup);Explore(lib.Backup);});
  option("从备份恢复当前方案…",()=>{
    if(!Directory.Exists(lib.Backup)||Directory.GetFiles(lib.Backup,"manager_config-*.json").Length==0){Info("首次保存时会自动创建备份。");return;}
    var pick=new OpenFileDialog{Title="仅还原同名方案到编辑区",InitialDirectory=lib.Backup,Filter="FieldKit 备份|manager_config-*.json"};
    if(!Discard()||pick.ShowDialog(w)!=true)return;
    lib.RestorePreview(pick.FileName);filter=0;El<TextBox>("Search").Clear();selected=lib.Active.FirstOrDefault();Render(true);
    Info(lib.Dirty?"已读入备份预览。点击保存方案后写入。":"备份与当前方案一致。");
  });
  Click("Backups",()=>{menu.PlacementTarget=Btn("Backups");menu.Placement=System.Windows.Controls.Primitives.PlacementMode.Top;menu.IsOpen=true;});
  menu.Items.Add(new Separator());
  option("关于 FieldKit",()=>MessageBox.Show(w,
    "FieldKit  "+Release.Name+"\n战地 1 离线模组管理器\n\n第一作者　GPT-6.3 Astra\n联合作者　开个玩啸（B 站）\n\n特别致谢\nbili_19547018715（UID 519603070） · MSK 离线人机\n林-hanhan（UID 456388089） · BF1BOT AI Patch 与参数控制台\n感谢两位作者持续维护战地 1 的离线玩法。\n\n玩家自制，非官方工具。仅供离线使用。\ngithub.com/poster6/FieldKit",
    "关于 FieldKit",MessageBoxButton.OK,MessageBoxImage.Information));
  Click("Locate",()=>Explore(Path.Combine(lib.Dir,selected.File),true));
  Btn("TrashMod").Foreground=B("BA4D20");
  Click("TrashMod",()=>TrashMod(selected));
  Click("Up",()=>Move(-1));Click("Down",()=>Move(1));
  Click("Deploy",Deploy);Click("Save",()=>Save(false));Click("Clone",()=>Save(true));Click("Report",Report);
  Click("Import",()=>{var dlg=new OpenFileDialog{Title="导入本地 Frosty 模组",Filter="Frosty 模组|*.fbmod",Multiselect=true};
    string d=Path.Combine(lib.Game,"MOD");if(Directory.Exists(d))dlg.InitialDirectory=d;
    if(dlg.ShowDialog(w)==true)Import(dlg.FileNames);});
  Click("Frosty",()=>{
    if(lib.Dirty){Info("还有未保存的改动，请先保存或撤销。");return;}
    string p=Path.Combine(lib.Game,"FrostyModManager","FrostyModManager.exe");Store.Regular(p);
    if(!File.Exists(p))throw new IOException("没有找到 FrostyModManager.exe。");
    if(Process.GetProcessesByName("FrostyModManager").Length>0){Info("Frosty 已打开。");return;}
    if(Confirm("打开本机 Frosty Mod Manager？\n"+p+"\n请在 Frosty 中选择方案 "+lib.Current+"。此操作不会启动游戏。"))
     Process.Start(new ProcessStartInfo(p){WorkingDirectory=Path.GetDirectoryName(p),UseShellExecute=false});
  });
  w.PreviewDragOver+=(s,e)=>{e.Effects=page==0&&!busy&&e.Data.GetDataPresent(DataFormats.FileDrop)?DragDropEffects.Copy:DragDropEffects.None;e.Handled=true;};
  w.Drop+=(s,e)=>{try{if(page==0&&!busy&&e.Data.GetDataPresent(DataFormats.FileDrop))Import((string[])e.Data.GetData(DataFormats.FileDrop));}catch(Exception ex){Error(ex);}};
  w.PreviewKeyDown+=(s,e)=>{
   if(page!=0||busy)return;
   if(e.Key==Key.F5)Btn("Rescan").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   if(e.Key==Key.F&&Keyboard.Modifiers==ModifierKeys.Control)El<TextBox>("Search").Focus();
   if(e.Key==Key.S&&Keyboard.Modifiers==ModifierKeys.Control&&Btn("Save").IsEnabled)Btn("Save").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  };
  w.Closing+=(s,e)=>{if(deploying){e.Cancel=true;Info("正在构建资源，请完成后再关闭。");return;}if(busy){stop?.Cancel();e.Cancel=true;if(page==2)testNote.Text="正在停止连接，请稍候再关闭。";else notice.Text="正在停止，请稍候再关闭。";}else if(!Discard())e.Cancel=true;};
  if(lib!=null)Choose(null);
  Setup();
 }
 void Guide(){
   if(busy||deploying){MessageBox.Show(w,"请先停止当前查新或等待操作完成。");return;}
   if(openStation!=null){openStation.FocusWindow();MessageBox.Show(w,"请先带回结果或关闭 B 站窗口，再切换模组库。");return;}
   if(preview||opening||lib?.Fixture==true)return;
   if(lib!=null&&Batch.PendingHere(lib))throw new IOException("本库有中断的安装。请先在「本地模组 → 工具与备份」检查中断的安装。");
   if(!Discard())return;
   var guide=new SetupGuide(w,lib?.Game,LibraryHub.Live,front);
   if(!guide.Run())return;
   scanNumber++;ClearHistory();botZip=null;classic=false;searchFolder=null;botMods=null;
   ResetList();lastPlan=null;
   OpenLibrary(true);
 }
 void Explore(string path,bool file=false){
   if(file?!File.Exists(path):!Directory.Exists(path))throw new IOException("文件或目录不存在。");
   Process.Start(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe"),(file?"/select,":"")+"\""+path+"\"");
 }
 void Move(int delta){if(lib.Move(selected,delta)){Render(true);Info("已调整顺序，可直接部署。");}}
 void Import(string[] files){
   if(!files.Any())return;
   lib.NeedCopy();
   if(!Confirm("将 "+files.Length+" 个文件复制到模组库？\n"+lib.Dir+"\n不会覆盖同名文件。共用这个目录的管理器也会看到新增文件。\n新模组默认不勾选，仅导入你信任的文件。"))return;
   var errors=new List<string>();int n=0;
   foreach(var p in files){try{lib.Import(p);n++;}catch(Exception ex){Maintenance.Log(lib,"local.import",ex);errors.Add(Path.GetFileName(p)+"  ·  "+ex.Message);}}
   if(n>0){filter=0;El<TextBox>("Search").Clear();selected=lib.Mods.Last();Render(true);}
   Info("已导入 "+n+" 个模组，跳过 "+errors.Count+" 个。");
   if(errors.Any())MessageBox.Show(w,string.Join("\n",errors.Take(15)),"部分文件未导入");
 }
 string AskName(){
   var box=new TextBox{Text=lib.Current+"_副本",Padding=new Thickness(8),Margin=new Thickness(0,9,0,14),MaxLength=80};
   var ok=new Button{Content="另存为新方案",Width=130,Height=34,IsDefault=true,HorizontalAlignment=HorizontalAlignment.Right};
   var sp=new StackPanel{Margin=new Thickness(22)};sp.Children.Add(Label("新方案名称",14));sp.Children.Add(box);sp.Children.Add(ok);
   var dlg=new Window{Owner=w,Content=sp,Background=B("F4F6F2"),Title="FieldKit · 另存为",WindowStartupLocation=WindowStartupLocation.CenterOwner,ResizeMode=ResizeMode.NoResize,SizeToContent=SizeToContent.Height,Width=390,FontFamily=w.FontFamily,FontSize=14};
   ok.Click+=(s,e)=>{if(!Store.ValidName(box.Text)||lib.Packs.Keys.Any(x=>Store.Same(x,box.Text))){MessageBox.Show(dlg,"名称无效或已存在，请换一个名称。");return;}dlg.DialogResult=true;};
   dlg.Loaded+=(s,e)=>{box.Focus();box.SelectAll();};return dlg.ShowDialog()==true?box.Text:null;
 }
 void Save(bool clone){
   var name=clone?AskName():lib.Current;if(name==null)return;
   string extra=lib.Conflicts==0?"":"\n存在 "+lib.Conflicts+" 对资源冲突，可能互相覆盖。";
   if(lib.OriginalFrosty){
     if(!Confirm("把原方案复制到 FieldKit，并在副本中保存「"+name+"」的 "+lib.Active.Count()+" 个勾选项？"+extra+
       "\n\nFrosty 原配置不会改变。模组文件仍在原目录，新增和移走文件会影响共用该目录的管理器。\n"+lib.Dir+"\n\n完成后切到副本，不会启动或部署。"))return;
     lib.CopyFrosty(name,clone);Choose(name);startNote=null;
     Info("已切换到副本，Frosty 原配置保持不变。");return;
   }
   if(!Confirm("保存「"+name+"」的 "+lib.Active.Count()+" 个启用项和加载顺序？"+extra+"\n将备份并更新方案配置，不切换 AI 控制台方案，不重建 ModData。"))return;
   string backup=lib.Save(name,clone);
   Maintenance.Log(lib,"profile.saved");Choose(name);Info("已保存 "+name+"  ·  可点击「一键部署」生成资源。");Text("Status").ToolTip=backup;
 }
 void Report(){
   var d=new SaveFileDialog{Filter="文本报告|*.txt",FileName="FieldKit_"+lib.Current+"_"+DateTime.Now.ToString("yyyyMMdd_HHmmss")+".txt"};
   if(d.ShowDialog(w)!=true)return;
   var t=new StringBuilder();
   t.AppendLine("FieldKit  /  "+lib.Current+"    "+DateTime.Now.ToString("yyyy-MM-dd HH:mm"));
   t.AppendLine("FieldKit "+Release.Name+"    第一作者 GPT-6.3 Astra    联合作者 开个玩啸");
   t.AppendLine(lib.Built()+"    启用 "+lib.Active.Count()+"    资源冲突 "+lib.Conflicts+" 对");
   t.AppendLine("依据启用包的资源名称和摘要比较。清单一致只代表文件名、顺序和版本相符。");
   foreach(Mod m in lib.Mods.OrderByDescending(x=>x.On)){
    t.AppendLine("\n"+(m.On?"[启用] ":"[关闭] ")+m.File+"   "+m.Version+"   "+m.Author+"   "+m.Issue);
    foreach(var pair in m.Overlaps.Where(x=>lib.Mods.IndexOf(x.Key)>lib.Mods.IndexOf(m)))
       t.AppendLine("与 "+pair.Key.File+" 重叠\n  "+string.Join("\n  ",pair.Value));
   }
   if(!Store.Same(Path.GetExtension(d.FileName),".txt"))throw new IOException("请使用 .txt 扩展名。");
   using(var f=new FileStream(d.FileName,FileMode.CreateNew,FileAccess.Write))using(var sw=new StreamWriter(f,Encoding.UTF8))sw.Write(t.ToString());
   Info("报告已导出至 "+d.FileName);
 }
 void Render(bool center=false){
   rendering=true;
   lib.Compare();int on=lib.Active.Count(),issues=lib.Mods.Count(x=>x.Overlaps.Count>0||x.Issue!="");
   var search=El<TextBox>("Search").Text.Trim();El<TextBlock>("Placeholder").Visibility=search.Length>0?Visibility.Hidden:Visibility.Visible;
   var tabs=El<StackPanel>("Tabs");tabs.Children.Clear();
   string[] names={"全部  "+lib.Mods.Count,"已启用  "+on,"待检查  "+issues};
   for(int k=0;k<names.Length;k++){
    int index=k;
    var b=new Button{Content=names[k],Padding=new Thickness(11,0,11,0),Height=32,Margin=new Thickness(0,0,3,0),Background=B(filter==k?"254A42":"FFFFFF"),Foreground=B(filter==k?"FFFFFF":k==2&&issues>0?"AD4D24":"425D54"),BorderThickness=new Thickness(0)};
    b.Click+=(s,e)=>{filter=index;Render(true);};tabs.Children.Add(b);
   }
   var results=lib.Mods.OrderByDescending(m=>m.On).Where(m=>(filter==0||filter==1&&m.On||filter==2&&(m.Overlaps.Count>0||m.Issue!=""))&&
      (m.Name+" "+m.File+" "+m.Title+" "+m.Author+" "+m.Category).IndexOf(search,StringComparison.OrdinalIgnoreCase)>=0).ToList();
   if(!results.Contains(selected))selected=results.FirstOrDefault();
   double offset=0;var scroll=FindScroll(Rows);if(scroll!=null)offset=scroll.VerticalOffset;
   Rows.Items.Clear();var active=lib.Active.ToList();
   foreach(Mod m in results){
     var row=new ListBoxItem{Tag=m,Content=Row(m,active.IndexOf(m)+1),ToolTip=m.File};
     if(CanTrash(m)){
       var remove=new MenuItem{Header="删除文件…"};
       remove.Click+=(s,e)=>{try{TrashMod(m);}catch(Exception ex){Error(ex);}};
       row.ContextMenu=new ContextMenu{Items={remove}};
       row.PreviewMouseRightButtonDown+=(s,e)=>row.IsSelected=true;
     }
     Rows.Items.Add(row);if(m==selected)Rows.SelectedItem=row;
   }
   if(center&&Rows.SelectedItem!=null)Rows.ScrollIntoView(Rows.SelectedItem);
   else if(scroll!=null)scroll.ScrollToVerticalOffset(center?0:offset);
   El<TextBlock>("Empty").Text=lib.Mods.Count==0?"点右上角「导入模组」，或拖入 .fbmod 文件。":"没有符合条件的模组";
   El<TextBlock>("Empty").Visibility=results.Count==0?Visibility.Visible:Visibility.Collapsed;
   Text("ListInfo").Text="显示 "+results.Count+" 项    /    已启用 "+on+" 项";
   string built=lib.Built();
   Text("Build").Text=built;Text("Build").Foreground=B(built.StartsWith("已部署")?"206449":"904310");
   El<Border>("BuildTag").Background=B(built.StartsWith("已部署")?"D9EADF":"FDE8CF");
   El<Border>("BuildTag").ToolTip="部署状态按生成时记录和已扫描的模组核对，不表示游戏已加载。";
   Text("Overview").Text=(lib.Conflicts>0?lib.Conflicts+" 对冲突":"未发现资源冲突")+"    ·    "+on+" 个启用包";
   Text("Overview").Foreground=B(lib.Conflicts>0?"AB471C":"18654D");
   int unknown=lib.Active.Count(x=>x.Issue!="");
   Text("Hint").Text=unknown>0?unknown+" 个启用包无法核实，请在待检查中查看。":lib.Conflicts>0?"同名资源内容不同，后加载的模组可能覆盖前者。":"这里只对比同名资源。能否部署，要看实际构建结果。";
   Btn("Save").IsEnabled=lib.Dirty||lib.OriginalFrosty;Btn("Undo").IsEnabled=lib.Dirty;
   if(!lib.Dirty)Info(StarterHint());
   rendering=false;Details();
 }
 static ScrollViewer FindScroll(DependencyObject n){
   if(n is ScrollViewer)return (ScrollViewer)n;
   for(int i=0;i<VisualTreeHelper.GetChildrenCount(n);i++){var x=FindScroll(VisualTreeHelper.GetChild(n,i));if(x!=null)return x;}return null;
 }
 Grid Row(Mod m,int order){
   var g=new Grid{Height=55,Margin=new Thickness(14,0,0,0)};
   foreach(int v in new[]{37,50,-1,82,78})g.ColumnDefinitions.Add(new ColumnDefinition{Width=v==-1?new GridLength(1,GridUnitType.Star):new GridLength(v)});
   Action<FrameworkElement,int> add=(item,col)=>{Grid.SetColumn(item,col);g.Children.Add(item);};
   var c=new CheckBox{IsChecked=m.On,VerticalAlignment=Center,HorizontalAlignment=HorizontalAlignment.Left,ToolTip="更改启用状态"};
   c.Click+=(s,e)=>{m.On=c.IsChecked==true;selected=m;Render(true);Info(lib.Dirty?"勾选已更改，可以直接部署或单独保存。":"已恢复原方案。");};
   add(c,0);
   var o=Label(order==0?"—":order.ToString("00"),13,"647B71");o.FontFamily=new FontFamily("Consolas");o.Margin=new Thickness(11,0,0,0);add(o,1);
   var title=new StackPanel{VerticalAlignment=Center,Margin=new Thickness(0,0,9,0)};
   title.Children.Add(Label(m.Name,14,m.On?"173B34":"53675F",m.On));
   var sub=Label(m.Category+"    /    "+(m.Author!=""?m.Author:"未知作者"),11,"667B71");sub.Margin=new Thickness(0,2,0,0);title.Children.Add(sub);add(title,2);
   add(Label(m.Version==""?"—":m.Version,13,"526960"),3);
   int risk=m.Issue!=""?2:m.Overlaps.Count>0?1:0;
   if(risk>0){
    var flag=new Border{CornerRadius=new CornerRadius(4),Background=B("FBE7D6"),HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=Center,Padding=new Thickness(8,3,8,3)};
    flag.Child=Label(risk==2?"未知":"冲突",12,"A0451C",true);add(flag,4);
   }else add(Label(m.On?"✓  无重叠":"未启用",12,m.On?"2D7357":"7F8F88"),4);
   return g;
 }
 void Details(){
   if(!preview&&page==0)Animate(El<StackPanel>("Details"));
   var m=selected;var sp=El<StackPanel>("Details");sp.Children.Clear();
   var sv=sp.Parent as ScrollViewer;sv?.ScrollToTop();
   int i=lib.Active.ToList().IndexOf(m);
   Btn("Up").IsEnabled=i>0;Btn("Down").IsEnabled=i>=0&&i<lib.Active.Count()-1;
   Btn("Locate").IsEnabled=m!=null&&File.Exists(Path.Combine(lib.Dir,m.File));
   Btn("TrashMod").IsEnabled=CanTrash(m);
   Text("Number").Text=m==null?"":m.On?"加载顺序  "+(i+1).ToString("00"):"未启用";
   if(m==null){sp.Children.Add(Label("选择左侧模组查看详情"));return;}
   Action<string,int,string,bool,int> line=(str,size,color,bold,top)=>{
     var t=Label(str,size,color,bold);t.TextWrapping=TextWrapping.Wrap;t.LineHeight=size+6;t.Margin=new Thickness(0,top,0,0);sp.Children.Add(t);
   };
   line(m.Name,15,"1E5043",true,3);
   line(m.File,12,"65796E",false,4);
   if(m.Format==4||m.Format==5)line("包头格式   Frosty v"+m.Format,12,"465F55",false,4);
   if(m.Issue!="")line(m.Issue,13,"BA4D20",false,10);
   line("文件大小   "+m.DisplaySize+"    ·    资源 "+m.Assets.Count+" 项",12,"465F55",false,10);
   line("数据版本   "+(m.Build==0?"未知":m.Build.ToString()),12,"465F55",false,2);
   if(m.Overlaps.Any())foreach(var x in m.Overlaps){
    line("与「"+x.Key.Name+"」重叠 "+x.Value.Count+" 项",13,"AB491F",true,12);
    foreach(var key in x.Value.Take(6)){
     string file=key.Split('/').Last();var el=Label("•  "+file,12,"77513B");el.ToolTip=key;el.Margin=new Thickness(0,5,0,0);sp.Children.Add(el);
    }
    if(x.Value.Count>6)line("导出报告可查看全部路径。",12,"806957",false,5);
   }
   if(m.Desc.Trim()!=""){line("作者说明",13,"294E42",true,13);line(m.Desc.Trim().Substring(0,Math.Min(m.Desc.Trim().Length,1300)),12,"62746C",false,4);}
 }
#if FIELDKIT_TEST
 public void Preview(string file,int target=0){
   w.WindowStartupLocation=WindowStartupLocation.Manual;w.ShowInTaskbar=false;w.ShowActivated=false;
   w.Left=-2800;w.Top=-2400;w.Width=1220;w.Height=850;w.Show();w.UpdateLayout();
   w.Dispatcher.Invoke(()=>{},System.Windows.Threading.DispatcherPriority.ApplicationIdle);
   Page(target);w.UpdateLayout();
   SetPalette(!front);w.UpdateLayout();SetPalette(!front);ThemeIndicator();w.UpdateLayout();
   var grid=(FrameworkElement)w.Content;
   var bmp=new RenderTargetBitmap((int)grid.ActualWidth,(int)grid.ActualHeight,96,96,PixelFormats.Pbgra32);
   bmp.Render(grid);
   var first=lib.Mods.FirstOrDefault(x=>x.On);
   if(first!=null&&target==0){
     string before=lib.Spec();
     CheckBox cb=(CheckBox)((Grid)((ListBoxItem)Rows.Items[0]).Content).Children[0];
     cb.IsChecked=false;cb.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
     if(!lib.Dirty||!Btn("Save").IsEnabled||first.On)throw new Exception("checkbox test");
     Choose(lib.Current);
     if(lib.Spec()!=before||lib.Dirty)throw new Exception("reset test");
     El<TextBox>("Search").Text=first.File;
     if(Rows.Items.Count==0)throw new Exception("filter test");
     El<TextBox>("Search").Clear();
     if(lib.Packs.Count>1){Profile.SelectedIndex=Profile.SelectedIndex==0?1:0;if(lib.Current!=(string)Profile.SelectedItem)throw new Exception("profile test");}
   }
   var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(bmp));using(var f=new FileStream(file,FileMode.CreateNew,FileAccess.Write))enc.Save(f);w.Close();
 }
#endif
 [STAThread]static int Main(string[] args){
  try{
   preview=args.Length>0;
#if FIELDKIT_TEST
   if(args.Length>0)Console.SetError(new StreamWriter(Console.OpenStandardError(),Encoding.UTF8){AutoFlush=true});
   if(args.Length==1&&args[0]=="--web"){
     var sample=new Application();var station=new Station();return station.Open(new Window(),"","qa")?0:1;
   }
   if(args.Length==1&&args[0]=="--cli-status"){
     Console.Error.WriteLine(CodexCli.Status(System.Threading.CancellationToken.None).GetAwaiter().GetResult());return 0;
   }
   if(args.Length==1&&args[0]=="--cli-analysis"){
     var items=new List<Entry>{new Entry{Title="Sample offline pack",Tag="test",Body="Only tested on MSK 0.4. No AI patch compatibility test."}};
     var n=Net.Explain(new Options{Mode="codex"},items,"MSK 0.5.1, AI 0.8.1",System.Threading.CancellationToken.None).GetAwaiter().GetResult();
     Console.Error.WriteLine("Received "+n+" / "+items[0].Intro+" / "+items[0].Notes);return n==1?0:1;
   }
   if(args.Length==2&&args[0]=="--check-published"){
    var item=Net.Repo(Net.Extra,System.Threading.CancellationToken.None).GetAwaiter().GetResult().First(x=>x.Asset=="BF1-Bots-Extra.zip"&&x.Hash=="ade4edbe1073364c98ef4ecce1c15506e7efd47314f6b31732a99dc82de7bffa");
    var folder=Path.GetFullPath(args[1]);Directory.CreateDirectory(folder);
    var job=new InstallJob(new Store(){Game=folder});
    string path=job.Download(item,System.Threading.CancellationToken.None,n=>{}).GetAwaiter().GetResult();
    InstallJob.Verify(path,item);Console.Error.WriteLine("Real attachment verified "+item.Size+" "+Store.Sha(path));return 0;
   }
   if(args.Length==4&&args[0]=="--screen"){
     var sample=new Application();var window=new App(new Store(Environment.GetEnvironmentVariable("FIELDKIT_TEST_CONFIG")));
     if(args[1].StartsWith("f")||args[1].StartsWith("c")){
       window.SetPalette(args[1][0]=='f');window.ThemeIndicator();args[1]=args[1].Substring(1);
       if(args[1]=="6")args[1]="appearance";
     }
     if(args[1]=="3"||args[1]=="4"||args[1]=="5"){
       window.Mode(args[1]=="3"?"codex":args[1]=="4"?"deepseek":"api",true);
       if(args[1]=="3"){
         window.testNote.Text=CodexCli.Status(System.Threading.CancellationToken.None).GetAwaiter().GetResult();
         if(window.settings.Cli){window.connected=true;window.Effects();}
       }
       args[1]="2";
     }
     if(args[1]=="1"){
      window.catalog=Net.Json().Deserialize<Catalog>(File.ReadAllText(args[2]));
      if(window.catalog.Explained>0){window.settings=new Options{Mode="codex"};window.connected=true;window.Effects();}
      else{window.settings=new Options();window.Effects();}
      if(window.catalog.Items.Any(x=>x.Origin=="B 站")){
        window.onlineTab=6;window.catalog.Match(window.lib);
        window.Message("B 站视频仅作本地对照，请查看原文核对适配版本。");
      }else window.Message("GitHub 发布页已核查。B 站访问受限，详见核查记录。");
     }
     if(args[1]=="bots")window.Text("PathText").Text=@"D:\Games\Battlefield 1";
     window.Preview(args[3],args[1]=="home"?HomePage:args[1]=="patch"?PatchPage:args[1]=="bots"?4:args[1]=="appearance"?3:int.Parse(args[1]));return 0;
   }
   if(args.Length==2&&(args[0]=="--probe"||args[0]=="--cli-catalog")){
      var src=new Store();src.Open();var c=new Catalog();
      c.Load(new Options{Mode=args[0]=="--probe"?"basic":"codex"},src,"",m=>Console.Error.WriteLine(m),System.Threading.CancellationToken.None).GetAwaiter().GetResult();
      File.WriteAllText(args[1],Net.Json().Serialize(c));
      return 0;
   }
   if(args.Length==2&&args[0]=="--stop-fixture")return Tests.StopFixture(args[1]);
   if(args.Length==3&&args[0]=="--flow-tests")return FlowTests(args[1],args[2]);
   if(args.Length==4&&args[0]=="--check-tests")return CheckTests(args[1],args[2],args[3]);
   if(args.Length==1&&args[0]=="--bot-fetch")return BotTests.Fetch();
   if(args.Length==3&&args[0]=="--guide-tests")return SetupGuide.Tests(args[1],args[2]);
   if(args.Length==1&&args[0]=="--bili-tests")return BiliTests.Run();
   if(args.Length>=5&&args.Length<=6&&args[0]=="--bot-tests")
     return BotTests.Run(args[1],args[2],args[3],args[4],args.Length==6?args[5]:null);
   if(args.Length==1&&args[0]=="--test-fetch"){BuildTools.Fetch();return 0;}
   if(args.Length==2&&args[0]=="--formats")return DeployTests.Formats(args[1]);
   if(args.Length==2&&args[0]=="--project-tests")return DeployTests.Resources(args[1],true);
   if(args.Length==2&&args[0]=="--resource-tests")return DeployTests.Resources(args[1]);
   if(args.Length==2&&args[0]=="--deployment")return DeployTests.Run(args[1]);
   if(args.Length==2&&args[0]=="--test")return Tests.Run(args[1]);
#endif
   if(args.Length>0)return 2;
   var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
   var ui=new App(null);app.MainWindow=ui.w;app.ShutdownMode=ShutdownMode.OnMainWindowClose;
   app.Run(ui.w);
   return 0;
  }catch(Exception ex){
   if(args.Length>0){Console.Error.WriteLine(ex.ToString());return 1;}
   MessageBox.Show(ex.Message,"FieldKit · 请检查方案配置",MessageBoxButton.OK,MessageBoxImage.Warning);return 1;
  }
 }
}
}
