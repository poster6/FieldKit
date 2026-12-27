// FieldKit · 第一作者　GPT-6.3 Astra    联合作者　开个玩啸（B 站）
using System;
using System.Linq;
using System.IO;
using System.Diagnostics;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Input;
using static System.Windows.VerticalAlignment;
namespace FieldKit{
partial class App{
 Catalog catalog=new Catalog();
 TextBox keyword,videoFilter;
 CheckBox broadVideos;
 StackPanel broadBox;
 TextBlock broadLabel;
 TextBlock videoHint;
 Grid localBox;
 Button find,cancel,accept,getOnly;
 ListBox list;
 StackPanel inspect,filters;
 Entry active;
 int onlineTab;
 ProgressBar bar;
 TextBlock countText,subtotal;
 static string Capacity(long n)=>n<1048576?(n/1024d).ToString("0.#")+" KB":n>1073741824?(n/1073741824d).ToString("0.00")+" GB":(n/1048576d).ToString("0.#")+" MB";
 TextBlock onlineEnvironment;
 void MakeOnline(){
   var root=GridOf("*","72,*,68");pages[1].Children.Add(root);
   var header=GridOf("*,188,10,A,A,A,A");header.Margin=new Thickness(26,0,26,0);Add(root,header);
   var stack=new StackPanel{VerticalAlignment=Center};Add(header,stack);
   Add(stack,Label("在线发现",20,"1C4339",true));Add(stack,onlineEnvironment=Label("",12,"61776B"),0,0,3);
   keyword=Input("");keyword.MaxLength=44;keyword.ToolTip="关键词会用于 GitHub 和 B 站检索。留空查找战地 1 模组，或输入武器、载具、作者等。";
   keyword.KeyDown+=(s,e)=>{if(e.Key==Key.Enter)RunScan();};
   var query=new Grid();Add(header,query,0,1);query.Children.Add(keyword);
   var hint=Label("补充搜索词（可选）",12,"768D80");hint.Margin=new Thickness(11,0,0,0);hint.IsHitTestVisible=false;query.Children.Add(hint);
   keyword.TextChanged+=(s,e)=>hint.Visibility=keyword.Text==""?Visibility.Visible:Visibility.Collapsed;
   find=ActionBtn("搜索并检查更新",RunScan,true);Add(header,find,0,4);
   webButton=ActionBtn("B 站查新",()=>Browse("expand"));webButton.ToolTip="从官网扩展搜索视频，留空查找战地 1 模组，也可以只输入主题。";webButton.Margin=new Thickness(0,0,8,0);Add(header,webButton,0,3);
   var authors=ActionBtn("我的作者",MyAuthors);authors.Margin=new Thickness(8,0,0,0);Add(header,authors,0,5);
   cancel=ActionBtn("停止",()=>stop?.Cancel());cancel.Margin=new Thickness(8,0,0,0);cancel.Visibility=Visibility.Collapsed;Add(header,cancel,0,6);
   var body=GridOf("*,16,337");body.Margin=new Thickness(26,0,26,0);Add(root,body,1);
   var left=GridOf("*","54,3,*,42");Add(body,Card(left,0));
   filters=Horizontal();filters.Margin=new Thickness(13,0,0,0);Add(left,filters);
   bar=new ProgressBar{Height=3,Foreground=B("CD873F"),Background=B("EFF1EC"),IsIndeterminate=true,Visibility=Visibility.Hidden};
   Add(left,bar,1);
   list=new ListBox{BorderThickness=new Thickness(0),Background=Brushes.Transparent};
   ScrollViewer.SetHorizontalScrollBarVisibility(list,ScrollBarVisibility.Disabled);ScrollViewer.SetCanContentScroll(list,false);
   list.SelectionChanged+=(s,e)=>{if(list.SelectedItem is ListBoxItem it){active=it.Tag as Entry;Inspect();}};
   Add(left,list,2);var info=GridOf("*,A,A");info.Margin=new Thickness(15,0,13,0);
   countText=Label("等候检索",12,"627265");Add(info,countText);
   videoFilter=Input("");videoFilter.Height=29;
   videoFilter.ToolTip="在已带回的 B 站结果中筛选标题、UP 主或 BV 号，不联网";
   videoFilter.TextChanged+=(s,e)=>{if(onlineTab==6)ShowItems();};
   localBox=new Grid{Visibility=Visibility.Collapsed};Add(info,localBox);localBox.Children.Add(videoFilter);
   videoHint=Label("筛选标题、UP 主或 BV 号",12,"768D80");
   videoHint.IsHitTestVisible=false;videoHint.Margin=new Thickness(9,0,0,0);
   localBox.Children.Add(videoHint);
   broadVideos=new CheckBox{VerticalAlignment=Center,Margin=new Thickness(0,0,5,0),
    ToolTip="同时显示标题未明确写出战地 1 或模组的视频。可能包含无关结果。"};
   broadBox=Horizontal();broadBox.Margin=new Thickness(8,0,8,0);broadBox.Visibility=Visibility.Collapsed;
   broadLabel=Label("",12,"52685F");broadLabel.Cursor=Cursors.Hand;
   broadLabel.MouseLeftButtonUp+=(s,e)=>{broadVideos.IsChecked=broadVideos.IsChecked!=true;ShowItems();};
   broadBox.Children.Add(broadVideos);broadBox.Children.Add(broadLabel);
   broadVideos.Click+=(s,e)=>ShowItems();Add(info,broadBox,0,1);
   var sourcesBtn=ActionBtn("查看核查记录",LogWindow);sourcesBtn.Height=28;sourcesBtn.FontSize=12;Add(info,sourcesBtn,0,2);Add(left,info,3);
   inspect=new StackPanel{Margin=new Thickness(0,0,6,0)};
   Add(body,Card(new ScrollViewer{Content=inspect,VerticalScrollBarVisibility=ScrollBarVisibility.Auto},18),0,2);
   var foot=GridOf("*,A,A,A");foot.Margin=new Thickness(26,0,26,0);Add(root,foot,2);
   notice=Label(settings.Ready?"查新时会调用 "+settings.Label+" 进行适配分析。":"基础模式已就绪，无需登录或填写密钥。",13,"355A4F");notice.Margin=new Thickness(0,0,12,0);Add(foot,notice);
   subtotal=Label("",13,"27463F",true);subtotal.Margin=new Thickness(0,0,13,0);Add(foot,subtotal,0,1);
   getOnly=ActionBtn("仅下载",()=>Install(false));getOnly.Margin=new Thickness(0,0,9,0);Add(foot,getOnly,0,2);
   accept=ActionBtn("下载并新建方案",()=>Install(true),true);Add(foot,accept,0,3);
 }
 void LogWindow(){
   var dlg=new Window{Owner=w,WindowStartupLocation=WindowStartupLocation.CenterOwner,Title="FieldKit · 核查记录",Width=620,Height=500,Background=B("F4F6F2"),FontFamily=w.FontFamily};
   var b=new TextBox{Text="最近一次检索  "+(catalog.When??"尚未检索")+"\n"+catalog.Device+"\n\n"+string.Join("\n",catalog.Log),Margin=new Thickness(20),Padding=new Thickness(16),FontSize=14,IsReadOnly=true,TextWrapping=TextWrapping.Wrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
   dlg.Content=b;dlg.ShowDialog();
 }
 void Web(string url){
   if(!Uri.TryCreate(url,UriKind.Absolute,out Uri u)||u.Scheme!="https"||!new[]{"github.com","t.bilibili.com","www.bilibili.com","space.bilibili.com"}.Contains(u.Host))return;
   Process.Start(new ProcessStartInfo(u.AbsoluteUri){UseShellExecute=true});
 }
 void Message(string s){notice.Text=s;notice.ToolTip=s;}
 void RefreshPick(){
   if(subtotal==null)return;
   var chosen=catalog.Items.Where(x=>x.Picked).ToList();
   subtotal.Text="已选 "+chosen.Count+"  ·  "+Capacity(chosen.Sum(x=>x.Bytes));
   getOnly.IsEnabled=!busy&&chosen.Any();accept.IsEnabled=!busy&&chosen.Any(x=>x.Rule=="检查 ZIP"||x.Rule=="可导入");
 }
 void ShowItems(){
   var all=catalog.Items;
   int broad=all.Count(VideoQuery.Broad);
   broadLabel.Text="含宽泛结果 "+broad;
   broadBox.Visibility=broad>0?Visibility.Visible:Visibility.Collapsed;
   if(broad>0&&broadVideos.IsChecked!=true)all=all.Where(x=>!VideoQuery.Broad(x)).ToList();
   countText.Visibility=onlineTab==6?Visibility.Collapsed:Visibility.Visible;
   localBox.Visibility=onlineTab==6?Visibility.Visible:Visibility.Collapsed;
   filters.Children.Clear();
   bool aiView=settings.Ready&&(catalog.When==null||catalog.Explained>0);
   var group=new[]{all,all.Where(x=>x.Update).ToList(),all.Where(x=>x.Kind=="模组").ToList(),all.Where(x=>x.Kind!="模组").ToList(),all.Where(x=>x.Picked).ToList(),all.Where(x=>aiView?x.Verdict=="AI 候选":x.Rule=="可导入").ToList(),all.Where(x=>x.Origin=="B 站").ToList()};
   for(int i=0;i<group.Length;i++){
     int tab=i;var b=ActionBtn(new[]{"全部","可更新","模组","组件","已选",aiView?"AI 候选":"可导入","B 站"}[i]+"  "+group[i].Count,()=>{onlineTab=tab;ShowItems();});
     b.BorderThickness=new Thickness(0);b.Background=B(i==onlineTab?"225446":"FFFFFF");b.Foreground=B(i==onlineTab?"FFFFFF":"46665A");b.Height=31;b.Padding=new Thickness(7,0,7,0);b.Margin=new Thickness(0,0,2,0);filters.Children.Add(b);
   }
   list.Items.Clear();
   var items=group[onlineTab].OrderByDescending(x=>x.Update).ThenByDescending(x=>x.Verdict=="AI 候选").ThenByDescending(x=>onlineTab==6?(x.Kind=="核心"?4:VideoQuery.Score(x)):0).ToList();
   if(onlineTab==6){
     var q=videoFilter.Text.Trim();
     if(q!="")items=items.Where(x=>(x.Title+" "+x.Intro+" "+x.Page).IndexOf(q,StringComparison.OrdinalIgnoreCase)>=0).ToList();
     videoHint.Visibility=q==""?Visibility.Visible:Visibility.Collapsed;
   }
   if(!items.Contains(active))active=items.FirstOrDefault();

   if(items.Count==0){
    var empty=new StackPanel{Margin=new Thickness(34,32,28,12)};
    if(catalog.Items.Count>0&&onlineTab==6){
      Add(empty,Label("没有符合当前筛选的 B 站结果",18,"1A463A",true));
      Add(empty,Para("清空下方筛选词，或勾选「含宽泛结果」查看标题不明确的视频。也可以点「B 站查新」继续搜索。",14));
    }else{
    Add(empty,Label(all.Count==0?"从本机版本开始查找":"这个分类暂时没有条目",20,"1A463A",true));
    Add(empty,Para(all.Count==0?"点「搜索并检查更新」查发布页和 B 站视频，或点「B 站查新」在官网扩展搜索。视频线索只在本机展示，不需要 AI。":"未匹配到新版本的项目可能缺少公开发布记录。查看核查记录可了解来源状态。",14),0,0,10);
    if(all.Count==0){
      Add(empty,Para("01    核对已安装的离线组件和模组\n02    对照作者版本、更新日期和发布说明\n03    自选附件，校验后导入一份独立方案",14,"295A49",true),0,0,23);
      var b=ActionBtn("开始查新  →",RunScan,true);b.HorizontalAlignment=HorizontalAlignment.Left;Add(empty,b,0,0,21);
    }
    }
    list.Items.Add(new ListBoxItem{Content=empty,Focusable=false});
   }
   foreach(var x in items){
     var row=new ListBoxItem{Tag=x};
     var panel=GridOf("36,*,114");panel.Margin=new Thickness(10,10,12,10);
     var cb=new CheckBox{IsEnabled=x.CanGet,Opacity=x.CanGet?1:.3,IsChecked=x.Picked,VerticalAlignment=Center,ToolTip=x.CanGet?"选择下载":"缺少可验证附件，请查看来源"};
     cb.Click+=(s,e)=>{
       if(cb.IsChecked==true&&x.Asset.Contains("Uma-Soldiers")&&all.Any(a=>a.Picked&&a.Asset.Contains("Uma-Soldiers"))){
         cb.IsChecked=false;Message("两种士兵外观互斥，请只选其中一个。");return;}
       x.Picked=cb.IsChecked==true;active=x;list.SelectedItem=row;RefreshPick();
       ((Button)filters.Children[4]).Content="已选  "+all.Count(i=>i.Picked);
       if(onlineTab==4&&!x.Picked)ShowItems();
     };
     Add(panel,cb);
     var mid=new StackPanel{Margin=new Thickness(6,0,9,0)};
     Add(mid,Label(x.Title,14,"133D33",true));
     Add(mid,Label(x.Intro,12,"5B7167"),0,0,4);
     Add(mid,Label((x.Origin=="B 站"?"B 站":x.Repo.Split('/')[0])+"   ·   "+x.Tag+"   ·   "+x.Date,11,"667E71"),0,0,4);
     Add(panel,mid,0,1);
     var end=new StackPanel{HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=Center};
     var badge=new Border{CornerRadius=new CornerRadius(5),Background=B(x.Update?"FDE7D0":x.Rule=="可导入"?"DFEFE9":"F2F3EC"),Padding=new Thickness(8,3,8,3),HorizontalAlignment=HorizontalAlignment.Right,
      Child=Label(x.Update?"可更新":x.Cached!=""?"已下载":x.Rule,12,x.Update?"954B20":x.Rule=="可导入"?"1A674C":"57685D",true)};
     Add(end,badge);var size=Label(x.Size,12,"5E7369");size.HorizontalAlignment=HorizontalAlignment.Right;Add(end,size,0,0,5);Add(panel,end,0,2);
     row.Content=panel;list.Items.Add(row);if(active==x)list.SelectedItem=row;
   }
   countText.Text=catalog.When==null?"尚未检索":catalog.When+"   ·   "+catalog.SourceCount+" 个来源可访问   ·   "+(aiView?settings.Label+" 分析 "+catalog.Explained+" 项":"基础版对照");
   Inspect();RefreshPick();
 }
 void Inspect(){
   inspect.Children.Clear();var x=active;
   if(inspect.Parent is ScrollViewer sc)sc.ScrollToTop();
   Action<string,int,string,bool,int> add=(s,f,c,b,t)=>Add(inspect,Para(s,f,c,b),0,0,t);
   void title(string s)=>add(s,14,"1B4B40",true,13);
   void note(string s)=>add(s,12,"52685F",false,5);
   void link(string text,string url){
    var b=ActionBtn(text,()=>Web(url));b.Height=32;b.HorizontalAlignment=HorizontalAlignment.Left;Add(inspect,b,0,0,9);
   }
   if(x==null){
     add("来源与安装范围",17,"1B3C34",true,0);
     title("GitHub Releases");note("优先查找正式发行的附件和作者提供的版本记录。缺少发布摘要时，只提供来源链接。");
     title("B 站作者动态");note("无法联网或需要登录时，建议手动核对动态和视频简介。");
     link("MSK 作者动态 ↗","https://space.bilibili.com/519603070/dynamic");
     link("MSK 视频与简介 ↗","https://www.bilibili.com/video/BV1nHUpzTEV8/");
     link("AI 补丁作者动态 ↗","https://space.bilibili.com/456388089/dynamic");
     title("独立方案");note("文件导入模组库，保存一份新方案。程序和安装器不会自动运行。");
   }else{
     add(x.Title,17,"193E34",true,0);note(x.Repo+"    "+x.Date);
     if(x.Origin=="B 站"&&x.Intro.StartsWith("UP 主"))note(x.Intro);
     if(x.Origin=="B 站"&&UpShelf.Valid(x.UpId)){
       var save=ActionBtn("收藏作者  ·  UID "+x.UpId,()=>{
         try{Message(UpShelf.Edit(Options.Home,x.UpId,x.UpName,true)?"已收藏到「我的作者」，可按需查动态。":"此 UID 已收藏，可在「我的作者」中管理。");}
         catch(Exception ex){Message("收藏未保存  ·  "+ex.Message);}
       });
       save.HorizontalAlignment=HorizontalAlignment.Left;save.FontSize=12;Add(inspect,save,0,0,8);
     }
     link("查看作者发布页  ↗",x.Page);
     title("版本与适配");
     note("发布   "+(x.Tag==""?"未标明":x.Tag)+(x.Local!=""?"    /    本机 "+x.Local:"    /    未匹配本地包"));
     if(x.Local!=""&&Entry.Ver(x.Tag)!=null&&Entry.Ver(x.Local)>Entry.Ver(x.Tag))note("本机版本较高，不建议降级。");
     add(x.Verdict+"   ·   "+(x.Notes!=""?x.Notes:"暂无完整的本机适配证据，请核对作者说明。"),13,"965424",false,7);
     if(x.Evidence!="")note("原文  “"+x.Evidence+"”");
     title("文件与处理");note(x.Asset==""?"未找到可直连附件":x.Asset+"  ·  "+x.Size);
     if(x.Cached!="")note("发现已校验的本地原包，将直接复用。");
     note(x.Rule=="仅来源页"?"无可验证直连，请前往来源页。":x.Rule=="仅下载"?"仅保存文件，不运行程序或安装器。":x.Rule=="检查 ZIP"?"仅自动导入单一 .fbmod 的纯资源包。":"校验后导入，资源冲突时保留为未勾选。");
     title(x.Notes==""?"发布说明":"AI 简介");note(x.Notes==""?Net.Trim(x.Body,610):x.Intro);
     if(x.Action!="")add(x.Action,13,"1B654B",true,12);
     if(x.Origin!="B 站"&&catalog.Log.Any(s=>s.StartsWith("B 站"))){
       title("B 站交叉核对");
       link("MSK 发布入口 ↗","https://www.bilibili.com/video/BV1nHUpzTEV8/");
       link("AI 作者动态 ↗","https://space.bilibili.com/456388089/dynamic");
     }
   }
   Animate(inspect);
 }
 async void RunScan(){
   if(busy)return;
   if(openStation!=null){openStation.FocusWindow();Message("请先带回结果或关闭 B 站窗口，再发起新检索。");return;}
   if(catalog.Items.Any(x=>x.Picked)&&!Confirm("重新检索会清空本轮勾选，继续吗？"))return;
   var next=new Catalog();var term=keyword.Text.Trim();
   bool openWeb=false;
   Busy(true);var token=stop.Token;
   try{
     var progress=new Progress<string>(Message);
     await Task.Run(()=>next.Load(settings,lib,term,m=>((IProgress<string>)progress).Report(m),token));
     var publicCount=next.Items.Count(x=>!x.VideoClue);
     token.ThrowIfCancellationRequested();
     if(settings.Ready&&publicCount>0)connected=next.Explained>0;
     openWeb=settings.WebCheck&&BiliHealth.Current.Minutes==0;
     if(settings.WebCheck&&!openWeb){next.BiliNotice=BiliHealth.Current.Hint;next.Log.Add(next.BiliNotice);}
     if(next.Items.Count==0&&catalog.Items.Count>0){catalog.Log.InsertRange(0,next.Log);Message(next.BiliNotice+" 本轮未取得结果，保留上次选单。");return;}
     catalog=next;active=null;onlineTab=0;videoFilter.Clear();ShowItems();Effects();
     Message(next.Summary(settings.Ready&&next.Explained<publicCount));
     Play(true);
   }catch(Exception ex){openWeb=false;Maintenance.Log(lib,"discovery",ex);Message(token.IsCancellationRequested?"已取消检索。":"查新未完成 · "+Net.Failure(ex));}
   finally{Busy(false);if(openWeb&&w.IsLoaded){Message("请在独立窗口核查 B 站，可继续使用本地模组和离线人机。");Browse("combined");}}
 }
 async void Install(bool import){
   if(busy)return;
   InstallJob job=null;
   try{
    var picks=catalog.Items.Where(x=>x.Picked&&x.CanGet).ToList();
    if(!picks.Any())return;
    if(import&&lib.OriginalFrosty){Message("Frosty 原方案只读。请到本地模组页点「保存到副本」，再导入新模组。");return;}
    if(import&&lib.Dirty){Message("请先在本地模组页保存或撤销改动。");return;}
    if(import){lib.Guard();if(Batch.Pending(lib)){Message("请在「本地模组 → 工具与备份」检查中断的安装。");return;}}
    string prompt=string.Join("\n",picks.Take(10).Select(x=>x.Repo.Split('/')[0]+"   "+x.Asset+" · "+(import?x.Rule:"仅下载")));
    if(!Confirm("将处理 "+picks.Count+" 个附件（"+Capacity(picks.Sum(x=>x.Bytes))+"）。仅选择你信任的来源。\n"+prompt+(picks.Count>10?"\n…":"")+
     (import?"\n\n从 "+lib.Current+" 复制新方案。失败或取消时回滚本批新增项，保留下载原包。适配状态未经实机验证，冲突项不自动启用。":"\n\n只保存原包。")+"\n不会运行安装器或启动游戏。"))return;
    var db=new Store();db.Open(lib.Current);if(import&&lib.Stamp!=db.Stamp)throw new IOException("本地配置已变化，请刷新。");
    job=new InstallJob(db);Busy(true);var token=stop.Token;bar.IsIndeterminate=false;bar.Maximum=100;
    int index=0;
    foreach(var x in picks){
      if(token.IsCancellationRequested)break;
      index++;bar.Value=0;string head=index+" / "+picks.Count+"  "+x.Asset;
      Message(head);
      var progress=new Progress<long>(n=>{if(busy){bar.Value=100.0*n/x.Bytes;Message(head+"   "+Capacity(n)+" / "+x.Size);}});
      string log="";try{
        string path=await Task.Run(()=>job.Download(x,token,n=>((IProgress<long>)progress).Report(n)));
        bool reused=x.Cached!=""&&Store.Same(x.Cached,path);
        x.Cached=path;log=path+"\nSHA-256  "+x.Hash;
        token.ThrowIfCancellationRequested();
        x.Action=import?await Task.Run(()=>job.Add(x,path)):(reused?"已复用 · 校验通过":"下载完成 · 校验通过");
        x.Picked=false;
      }catch(Exception ex){
        Maintenance.Log(lib,log==""?"download":"import",ex);
        x.Action=token.IsCancellationRequested?"用户停止":(log==""?"下载失败 · ":"下载成功，导入未完成 · ")+Net.Failure(ex);job.Failed++;
      }
      job.Results.Add(x.Title+"\n"+x.Page+"\n"+x.Action+"\n"+log);
    }
    string recovery="";
    if(import){
     if(job.Imported.Count>0&&job.Failed==0&&!token.IsCancellationRequested){
       try{await Task.Run(()=>{token.ThrowIfCancellationRequested();job.Finish();});}
       catch(Exception ex){Maintenance.Log(lib,"install.commit",ex);job.Results.Add("方案未生成。"+ex.Message);job.Failed++;}
     }
     if(job.NewName!=""){
       try{Choose(job.NewName);catalog.Match(lib);}catch(Exception ex){Maintenance.Log(lib,"install.refresh",ex);recovery="新方案已写入，请重新刷新。";}
     }else if(job.Failed>0||token.IsCancellationRequested){
       try{recovery=await Task.Run(()=>job.Rollback());}
       catch(Exception ex){Maintenance.Log(lib,"install.rollback",ex);recovery="回滚尚未完成。请在「工具与备份」重新检查。\n"+ex.Message;}
       foreach(var x in picks.Take(index))if(x.Action.StartsWith("已导入")){x.Action="未提交新方案，请查看回滚结果";x.Picked=true;}
       job.Results.Add("本批未提交。"+recovery);
     }
    }
    string report;
    try{report=job.Record();}catch(Exception ex){Maintenance.Log(lib,"install.record",ex);report="未能保存下载记录。";}
    string outcome=(job.NewName!=""?"已新建 "+job.NewName+"，请在本地方案页点击「一键部署」。\n":token.IsCancellationRequested?"已取消，未新建方案。\n":"未新建方案。\n")+
      "新方案导入 "+(job.NewName==""?0:job.Imported.Count)+" 个，失败或中断 "+job.Failed+" 项。"+(recovery==""?"":"\n"+recovery);
    Message(outcome.Replace("\n"," "));onlineTab=0;ShowItems();Play(true);
    MessageBox.Show(w,outcome+"\n\n"+string.Join("\n",picks.Take(index).Select(x=>Net.Trim(x.Title,27)+"  ·  "+x.Action).Take(8))+"\n\n"+report,"FieldKit · 下载结果");
   }catch(Exception ex){Error(ex);}
   finally{job?.Dispose();if(busy)Busy(false);bar.IsIndeterminate=true;}
 }
}
}
