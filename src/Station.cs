// FieldKit · 第一作者　GPT-6.3 Astra    联合作者　开个玩啸（B 站）
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
namespace FieldKit{
internal sealed class Station {
 const string owner="519603070"; // BV1nHUpzTEV8 的发布者
 const string AI="456388089";
 internal static string AuthorId(bool ai)=>ai?AI:owner;
 const string Login="https://passport.bilibili.com/login";
 static string Author(string id)=>"https://space.bilibili.com/"+id+"/dynamic";
 static string Search(VideoQuery q)=>"https://search.bilibili.com/video?"+q.Query;
 internal readonly List<Entry> Found=new List<Entry>();
 internal readonly List<string> Journal=new List<string>();
 Window win;WebView2 browser;TextBlock note,address;TextBox term;Button finish;
 internal bool Incomplete;
 internal void FocusWindow(){if(!dead){if(win.WindowState==WindowState.Minimized)win.WindowState=WindowState.Normal;win.Activate();}}
 bool working,dead,ready;int step;
 CoreWebView2 core=>browser.CoreWebView2;
 public static bool Allowed(string raw){
    return Uri.TryCreate(raw,UriKind.Absolute,out var u)&&u.Scheme=="https"&&u.IsDefaultPort&&u.UserInfo==""&&
      new[]{"passport.bilibili.com","www.bilibili.com","search.bilibili.com","space.bilibili.com","t.bilibili.com"}.Contains(u.Host);
 }
 internal class Row { public string id="",title="",date="",body="",uid="",up=""; }
 static string Plain(string input,int size)=>Net.Clean(input??"",size);
 internal static Entry Parse(Row r,string source){
   if(r==null)return null;
   bool video=source=="video";
   bool clip=Regex.IsMatch(r.id??"",@"^BV[A-Za-z0-9]{10}\z");
   bool feed=!video&&r.id=="feed"&&(source=="MSK"||source=="AI 动态"||Regex.IsMatch(source,@"^UP \d{1,20}\z"));
   if(video&&!clip||!video&&!clip&&!feed&&!Regex.IsMatch(r.id??"",@"^\d{8,24}\z"))return null;
   string body=Plain(r.body,1200),title=Plain(r.title,120);
   if(video&&title.Length<2||!video&&body.Length<4)return null;
   string raw=title+" "+body;
   string data=Regex.Replace(raw,@"(?i)https?://\S+"," ");
   string subject=title==""?data:title;
   if(Regex.IsMatch(subject,@"(?i)(?:战地(?:风云)?|戰地(?:風雲)?|战场|优质战士|\bbf|battlefield)\s*(?:[23456Ⅴ二三四五六]|2042|1942|V\b)")&&!Regex.IsMatch(subject,VideoQuery.Game,RegexOptions.IgnoreCase))return null;
   bool msk=video?r.uid==owner:source=="MSK",ai=video?r.uid==AI:source=="AI 动态";
   if(!video&&!Regex.IsMatch(data,@"(?i)战地|人机|离线|bf1|battlefield|bot\b|msk|配备|sparta|ai\s*补丁|v0\.\d+\.\d+"))return null;
   var ver=Regex.Matches(data,@"(?i)(?<![a-z0-9.])v?(\d{1,2}\.\d{1,3}\.\d{1,3})(?![a-z0-9]|\.\d)").Cast<Match>()
      .Select(x=>x.Groups[1].Value).Distinct().ToList();
   bool component=(msk||ai)&&!Regex.IsMatch(data,"转发动态|转载|求助|旧版回顾")&&
     Regex.IsMatch(data,msk?@"(?i)msk|bf1_retail_bot|sparta|离线人机|离线版|bf1\s*人机":@"(?i)ai[- _]*(patch|补丁|优化)|bf1bot|优化补丁|人机优化");
   var shortVer=Regex.Matches(data,@"(?i)v(\d{1,2}\.\d{1,3})(?![\d.]|\.\d)").Cast<Match>().Select(x=>x.Groups[1].Value).Distinct().ToList();
   string tag=ver.Count==1&&shortVer.Count==0?"v"+ver[0]:ver.Count==0&&shortVer.Count==1?"v"+shortVer[0]:"待核实";
   if(component&&ai){
     var release=Regex.Match(subject,@"(?i)(?:人机优化|ai[- _]*(?:patch|补丁|优化)|优化补丁)\s*[:：-]?\s*v?(\d{1,2}\.\d{1,3}\.\d{1,3})(?![\d.])");
     if(Regex.IsMatch(subject,@"适配|基于|兼容"))tag=release.Success&&!Regex.IsMatch(subject,@"回退|旧版|测试失败")?"v"+release.Groups[1].Value:"待核实";
   }
   if(ai&&component&&Regex.IsMatch(subject,@"(?i)bf1bot[-_ ]*ai[-_ ]*\d")&&!Regex.IsMatch(subject,@"(?i)msk|离线人机"))component=false;
   string page=clip?"https://www.bilibili.com/video/"+r.id+"/":feed?Author(msk?owner:ai?AI:source.Substring(3)):"https://t.bilibili.com/"+r.id;
   string uid=video?r.uid:msk?owner:ai?AI:source.StartsWith("UP ")?source.Substring(3):"";
   return new Entry{Origin="B 站",UpId=UpShelf.Valid(uid)?uid:"",UpName=video?Plain(r.up,44):msk?"MSK":ai?"AI Patch":"",
     Repo=component?(msk?"MSK":"AI 动态"):video?"B 站视频":source+" · 线索",Kind=component?"核心":"模组",
     Title=video?title:source+"   /   "+Plain(title==""?body:title,62),Body=video?title:Plain(raw,1200),Intro=video?"UP 主   "+Plain(r.up,44)+(component?"   ·   已核对作者 UID":"   ·   视频线索"):Plain(Regex.Replace(body,@"(?i)https?://\S+","[链接]"),155),
     Tag=tag,Date=Plain(r.date,24).TrimStart('·',' '),Page=page,
     Notes="",Verdict="待核实"};
 }
 // Only read rendered public cards on a specific, verified author or video-search page.
 const string Extract=@"(()=>{
 const out=[], seen=new Set(), shown=e=>e&&e.getClientRects().length&&getComputedStyle(e).visibility!=='hidden',
 text=(e,n=1200)=>shown(e)?(e.innerText||'').trim().slice(0,n):'',
 path=a=>{try{return new URL(a.href,location.href)}catch{return null}};
 const strip=s=>s.replace(/^\/(?:zh-Hans|zh-Hant|en|zh-CN|zh-TW)(?=\/)/i,'');
 const uploads=location.origin==='https://space.bilibili.com'&&/^\/\d+\/upload\/video\/?$/.test(strip(location.pathname));
 if(uploads||(location.origin==='https://search.bilibili.com'&&/^\/(video|all)\/?$/.test(strip(location.pathname)))){
   for(const a of document.querySelectorAll('a[href*=""/video/BV""]')){
     let u=path(a),m=u&&u.hostname==='www.bilibili.com'&&strip(u.pathname).match(/^\/video\/(BV[a-zA-Z0-9]{10})(?:\/|$)/);
     if(!m||seen.has(m[1])||!shown(a))continue;
     const card=a.closest('.bili-video-card, .video-list-item, .video-item, .bili-cover-card, .small-item')||a;
     const title=text(card.querySelector('h3, .title, .bili-video-card__info--tit, .bili-video-card__title'),120)||text(a.querySelector('h3'),120)||(a.title||'').trim().slice(0,120);
     if(!title)continue;
     const link=card.querySelector('a[href*=""space.bilibili.com/""]'),url=link&&path(link),uid=url&&url.hostname==='space.bilibili.com'&&strip(url.pathname).match(/^\/(\d+)\/?$/);
     seen.add(m[1]);out.push({id:m[1],title,uid:uid?uid[1]:'',up:text(link,72).split('\n')[0],date:text(card.querySelector('.bili-video-card__info--date'),24)});
     if(out.length>=60)break;
   }
 }else if(location.origin==='https://space.bilibili.com'&&/^\/\d+\/dynamic\/?$/.test(strip(location.pathname))){
   for(const el of document.querySelectorAll('.bili-dyn-list__item')){
     const card=el.querySelector('.bili-dyn-item')||el;
     if(!shown(card)||card.querySelector('.bili-dyn-content__forw__orig, .bili-dyn-content__orig .bili-dyn-orig-author'))continue;
     const a=card.querySelector('.bili-dyn-time a, a.bili-dyn-time, a[href*=""t.bilibili.com/""], a[href*=""/opus/""]');
     const m=(a?.href||'').match(/(?:t\.bilibili\.com\/|\/opus\/)(\d+)/);
     const link=card.querySelector('a.bili-dyn-card-video, a[href*=""/video/BV""]'),u=link&&path(link);
     const bv=u&&u.hostname==='www.bilibili.com'&&strip(u.pathname).match(/^\/video\/(BV[a-zA-Z0-9]{10})(?:\/|$)/);
     const title=text(card.querySelector('.dyn-card-opus__title,.bili-dyn-card-video__title'),120);
     const id=bv?.[1]||card.getAttribute('data-did')||el.getAttribute('data-did')||m?.[1]||'feed';
     const body=text(card.querySelector('.dyn-card-opus__summary,.bili-dyn-card-video__desc'))||text(card.querySelector('.bili-dyn-content__orig__desc,.bili-dyn-content__rich,.bili-rich-text,.bili-dyn-content__orig__major .bili-dyn-card-video__title,.bili-dyn-content__orig__major,.bili-dyn-content'));
     const key=id==='feed'?title+body.slice(0,100):id;
     if(!id||!body||seen.has(key)||/仅粉丝可见|专属动态|充电专属|仅自己可见/.test(text(card)))continue;
     seen.add(key);out.push({id,title,body,date:text(card.querySelector('.bili-dyn-time'),24)});
     if(out.length>=30)break;
   }
 }
 return out;
})()";
 internal static bool Same(string a,string b){
   if(!Allowed(a)||!Allowed(b))return false;
   var u=new Uri(a);var v=new Uri(b);
   string norm(Uri x)=>Regex.Replace(x.AbsolutePath.TrimEnd('/'),@"^/(?:zh-Hans|zh-Hant|en|zh-CN|zh-TW)(?=/)","",RegexOptions.IgnoreCase);
   if(u.Host!=v.Host||norm(u)!=norm(v))return false;
   if(v.Host!="search.bilibili.com"||u.Query==v.Query)return true;
   string value(Uri url,string key){
     var pair=url.Query.TrimStart('?').Split('&').FirstOrDefault(p=>p.StartsWith(key+"=",StringComparison.Ordinal));
     return pair==null?"":System.Net.WebUtility.UrlDecode(pair.Substring(key.Length+1));
   }
   return new[]{"keyword","order","page"}.All(k=>value(u,k)==value(v,k));
 }
 async Task<List<Row>> Read(string target){
   if(!Same(core.Source,target))return new List<Row>();
   string json=await core.ExecuteScriptAsync(Extract);
   if(dead||!Same(core.Source,target)||json==null||json.Length>90000)return new List<Row>();
   return Net.Json().Deserialize<List<Row>>(json)??new List<Row>();
 }
 async Task<List<Row>> Visit(string url,string what,int run){
   note.Text="正在打开"+what+"，等待网页显示…";
   bool done=false;int code=0;
   var best=new List<Row>();int stable=0;
   EventHandler<CoreWebView2NavigationCompletedEventArgs> completed=(s,e)=>{done=true;code=e.HttpStatusCode;};
   var c=core;c.NavigationCompleted+=completed;
   try{
     c.Navigate(url);
     for(int i=0;i<35;i++){
       await Task.Delay(500);
       if(dead||step!=run)throw new OperationCanceledException();
       if(code>=400)throw new IOException(what+"返回 HTTP "+code+"，请在页面查看提示。");
       if(!done&&i<6)continue;
       var rows=await Read(url);
       if(dead||step!=run)throw new OperationCanceledException();
       if(done&&i>=5&&rows.Count==0&&best.Count==0&&Same(core.Source,url)&&new Uri(url).Host=="search.bilibili.com"){
         string empty=await core.ExecuteScriptAsync(@"(()=>{const el=document.querySelector('.search-empty,.search-no-result,.no-result,.vui_empty,.vui-empty');return !!el&&el.getClientRects().length>0&&/没有找到|未找到|暂无搜索结果|没有搜索到/.test(el.innerText);})()");
         if(dead||step!=run)throw new OperationCanceledException();
         if(empty=="true"&&Same(core.Source,url))return best;
       }
       if(rows.Count>best.Count){best=rows;stable=0;}
       else if(best.Count>0&&++stable>=2)return best;
     }
     if(best.Count>0)return best;
     throw new IOException(what+"尚无可读取条目。请登录、完成网页验证或检查页面后重试。");
   }finally{if(!dead)c.NavigationCompleted-=completed;}
 }
 internal static bool Duplicate(Entry a,Entry b)=>a.Page==b.Page&&(!a.Page.StartsWith("https://space.bilibili.com/")||a.Title==b.Title&&a.Body==b.Body);
 void AddRows(List<Row> rows,string kind,string label=null){
   int count=0;
   foreach(var row in rows){
     var e=Parse(row,kind);
     if(VideoQuery.Merge(Found,e))count++;
   }
   string msg=(label??(kind=="video"?"视频搜索":kind))+" · 读取 "+rows.Count+" 条，新增 "+count+" 条，累计 "+Found.Count+" 条。";
   Journal.Add("B 站网页 · "+msg);note.Text=msg+" 只对明确的组件版本作比较。";
   finish.Content="带回结果  "+Found.Count;
 }
 async Task Expand(int run){
   var plan=VideoQuery.Plan(term.Text);int before=Found.Count;
   for(int i=0;i<plan.Length;i++){
     if(i>0)await Task.Delay(1200);
     if(dead||step!=run)throw new OperationCanceledException();
     if(BiliHealth.Current.Minutes>0)throw new IOException(BiliHealth.Current.Hint);
     var q=plan[i];
     string label=(i+1)+" / "+plan.Length+"  "+q.Label;
     AddRows(await Visit(Search(q),label,run),"video",label);
   }
   note.Text="扩展搜索完成，新增 "+(Found.Count-before)+" 条，累计 "+Found.Count+" 条。可在网页翻页后点「读取本页」，或点「带回结果」。";
 }
 async Task Check(string op){
   if(!ready||dead)return;
   if(working){note.Text="正在等待网页。可点击「停止」后切换操作。";return;}
   int run=++step;working=true;
   try{
     if(op=="clear"){
       core.Navigate("about:blank");await Task.Delay(500);if(dead)return;
       await core.Profile.ClearBrowsingDataAsync();if(dead)return;
       Found.Clear();Journal.Clear();Incomplete=false;finish.Content="带回结果  0";
       note.Text="已清除此浏览器的登录和站点数据。";return;
     }
     if(op=="login"){core.Navigate(Login);note.Text="请在 B 站官网完成登录。登录后点击「核查作者」或「搜索视频」。";return;}
     if(op=="search"){
       var q=term.Text.Trim();if(q=="")q="战地1 MOD";
       AddRows(await Visit(Search(new VideoQuery(q)),"视频搜索",run),"video");return;
     }
     if(op=="expand"){
       if(BiliHealth.Current.Minutes>0){
         note.Text="自动检索暂停中，请按官网提示完成验证，或手动点「搜索视频」进行单次查询。";
         return;
       }
       await Expand(run);return;
     }
     if(op=="page"){
       string url=core.Source,kind="";
       if(Same(url,Author(AI)))kind="AI 动态";
       else if(Same(url,Author(owner)))kind="MSK";
       else if(Allowed(url)&&new Uri(url).Host=="search.bilibili.com")kind="video";
       else if(Allowed(url)&&new Uri(url).Host=="space.bilibili.com"){
         var match=Regex.Match(new Uri(url).AbsolutePath,@"^/(?:[a-zA-Z-]+/)?(\d{1,20})/dynamic/?$");
         if(match.Success)kind="UP "+match.Groups[1].Value;
         else if(Regex.IsMatch(new Uri(url).AbsolutePath,@"^/(?:[a-zA-Z-]+/)?\d{1,20}/upload/video/?$"))kind="uploads";
       }
       if(kind=="")throw new IOException("请打开视频搜索页、UP 主动态或投稿视频页。");
       var items=await Read(url);
       if(dead||run!=step)throw new OperationCanceledException();
       if(items.Count==0)throw new IOException("未读到公开卡片。请检查网页验证或改在浏览器中查看。");
       if(kind=="uploads"){
         items=items.Where(r=>Regex.IsMatch(r.title??"",VideoQuery.Game,RegexOptions.IgnoreCase)).ToList();
         AddRows(items,"video","投稿页 · 战地 1");
       }else AddRows(items,kind);
       return;
     }
     if(op.StartsWith("up/")&&UpShelf.Valid(op.Substring(3))){
       if(BiliHealth.Current.Minutes>0)throw new IOException(BiliHealth.Current.Hint);
       string uid=op.Substring(3),kind=uid==owner?"MSK":uid==AI?"AI 动态":"UP "+uid;
       AddRows(await Visit(Author(uid),kind,run),kind);return;
     }
     if(op=="msk"||op=="ai"){bool ai=op=="ai";var kind=ai?"AI 动态":"MSK";
       AddRows(await Visit(Author(AuthorId(ai)),kind,run),kind);return;
     }
     if(op=="authors"||op=="combined"){
       if(BiliHealth.Current.Minutes>0)throw new IOException(BiliHealth.Current.Hint);
       foreach(bool ai in new[]{false,true}){
         string kind=ai?"AI 动态":"MSK";
         try{AddRows(await Visit(Author(AuthorId(ai)),kind,run),kind);}
         catch(IOException ex) when(!BiliHealth.Restricted(ex)){
           Incomplete=true;Journal.Add("B 站网页 · "+ex.Message);
         }
       }
       if(op=="combined")await Expand(run);
       if(Incomplete)note.Text="部分页面未读取，请检查登录或网页验证。已保留 "+Found.Count+" 条，可带回或手动补查。";
     }
   }catch(OperationCanceledException){Incomplete=true;if(!dead)note.Text="已停止，已读结果仍保留。";}
   catch(Exception ex){Incomplete=true;if(BiliHealth.Restricted(ex))BiliHealth.Current.Pause();if(!dead){note.Text=ex is IOException?ex.Message:"网页暂时不可用，请重试或使用系统浏览器。";if(Found.Count>0)note.Text+=" 仍可带回 "+Found.Count+" 条已读取结果。";Journal.Add("B 站网页 · "+note.Text);}}
   finally{working=false;}
 }
 public bool Open(Window parent,string query,string initial,Action<bool> onClosed=null){
   bool accepted=false;
   win=new Window{Title="FieldKit    /    B 站公开发布页",Owner=parent.IsVisible?parent:null,Width=Math.Min(1190,SystemParameters.WorkArea.Width-16),Height=Math.Min(846,SystemParameters.WorkArea.Height-20),MinWidth=880,MinHeight=560,WindowStartupLocation=WindowStartupLocation.CenterOwner,FontFamily=parent.FontFamily};
   var root=new DockPanel{Background=System.Windows.Media.Brushes.White};win.Content=root;
   var line=new WrapPanel{Margin=new Thickness(10,10,10,6)};
   Action<UIElement,Dock> put=(x,d)=>{DockPanel.SetDock(x,d);root.Children.Add(x);};
   put(line,Dock.Top);
   term=new TextBox{Text=query,ToolTip="扩展搜索留空查全部，或输入武器、载具、作者等。搜索视频只查输入的原词。",MaxLength=60,Width=155,Height=32,Padding=new Thickness(6),VerticalContentAlignment=VerticalAlignment.Center};
   Button btn(string s,Action click){
     var b=new Button{Content=s,Height=32,Padding=new Thickness(8,0,8,0),Margin=new Thickness(3,0,3,4),Cursor=System.Windows.Input.Cursors.Hand};
     b.Click+=(a,e)=>click();line.Children.Add(b);return b;
   }
   btn("官网登录",()=>_=Check("login"));line.Children.Add(term);
   btn("搜索视频",()=>_=Check("search"));btn("扩展搜索",()=>_=Check("expand")).ToolTip="按多组关键词分别查综合和最新发布，自动按 BV 号去重。";btn("核查作者",()=>_=Check("authors"));btn("仅 MSK",()=>_=Check("msk"));btn("仅 AI 补丁",()=>_=Check("ai"));
   btn("读取本页",()=>_=Check("page")).ToolTip="翻页后可继续读取，也支持 UP 主动态或投稿视频页。";btn("停止",()=>{step++;if(ready)core.Stop();});
   btn("清除会话",()=>{if(!working&&MessageBox.Show(win,"清除 FieldKit 的 B 站登录、网页数据和本窗口结果？","清除会话",MessageBoxButton.YesNo)==MessageBoxResult.Yes)_=Check("clear");});
   finish=btn("带回结果  0",()=>{if(!ready)return;if(working)Incomplete=true;if(onClosed==null)win.DialogResult=true;else{accepted=true;win.Close();}});
   finish.Background=System.Windows.Media.Brushes.DarkSlateGray;finish.Foreground=System.Windows.Media.Brushes.White;
   address=new TextBlock{Margin=new Thickness(15,0,15,6),TextTrimming=TextTrimming.CharacterEllipsis,Text="正在初始化独立网页窗口…"};
   note=new TextBlock{Margin=new Thickness(15,9,15,9),FontSize=14,TextWrapping=TextWrapping.Wrap,Text="请在官网登录。仅带回公开标题、动态正文、日期和链接，不发送给 AI。"};
   put(address,Dock.Top);put(note,Dock.Bottom);
   browser=new WebView2{AllowExternalDrop=false};root.Children.Add(browser);
   win.Closed+=(s,e)=>{dead=true;step++;browser.Dispose();};
#if FIELDKIT_TEST
   if(initial=="test-modeless"){win.ShowInTaskbar=false;win.WindowStartupLocation=WindowStartupLocation.Manual;win.Left=-5000;win.ShowActivated=false;}
#endif
   win.Loaded+=async(s,e)=>{
#if FIELDKIT_TEST
     if(initial=="test-modeless")return;
#endif
     try{
       var dir=Path.Combine(Options.Home,"BiliWeb");Store.Regular(dir);
#if FIELDKIT_TEST
       if(initial=="qa")dir=Path.Combine(Path.GetTempPath(),"FieldKit-QA-"+Guid.NewGuid().ToString("N"));
#endif
       var env=await CoreWebView2Environment.CreateAsync(null,dir);
       if(dead)return;
       await browser.EnsureCoreWebView2Async(env);if(dead)return;
       var c=core;c.Settings.AreDevToolsEnabled=false;c.Settings.AreHostObjectsAllowed=false;
       c.Settings.IsWebMessageEnabled=false;c.Settings.IsPasswordAutosaveEnabled=false;c.Settings.IsGeneralAutofillEnabled=false;
       c.Settings.AreDefaultContextMenusEnabled=false;c.IsMuted=true;
       c.NavigationStarting+=(a,n)=>{if(!Allowed(n.Uri)&&n.Uri!="about:blank"){n.Cancel=true;note.Text="已拦截非 B 站导航。";}};
       c.SourceChanged+=(a,n)=>{var src=c.Source;address.Text=Allowed(src)?new Uri(src).GetLeftPart(UriPartial.Path)+"   ·   独立会话，登录仅保存在本机":"未打开站点";};
       c.NewWindowRequested+=(a,n)=>{n.Handled=true;if(n.IsUserInitiated&&Allowed(n.Uri)&&!working)c.Navigate(n.Uri);};
       c.DownloadStarting+=(a,n)=>n.Cancel=true;
       c.PermissionRequested+=(a,n)=>n.State=CoreWebView2PermissionState.Deny;
       c.LaunchingExternalUriScheme+=(a,n)=>n.Cancel=true;
       ready=true;
#if FIELDKIT_TEST
       if(initial=="qa"){
         await Check("expand");Console.Error.WriteLine(note.Text);
         foreach(var lineText in Journal)Console.Error.WriteLine(lineText);
         Console.Error.WriteLine("Verified cards "+Found.Count(x=>x.Kind=="核心"));
         var collection=new Catalog{When=DateTime.Now.ToString("MM-dd HH:mm"),SourceCount=1};collection.Items.AddRange(Found);
         File.WriteAllText("work/qa4videos.json",Net.Json().Serialize(collection));
         await Check("clear");Console.Error.WriteLine(note.Text);
         Console.Error.WriteLine("after clear="+Found.Count);
         if(Found.Count!=0)throw new Exception("clear failed");
         if(!dead)win.DialogResult=true;return;
       }
#endif
       await Check(initial);
     }catch(Exception ex){if(!dead){
#if FIELDKIT_TEST
         if(initial=="qa"){Console.Error.WriteLine(ex);win.Close();return;}
#endif
         MessageBox.Show(win,"无法初始化 B 站窗口。请检查 Microsoft Edge WebView2 运行时及随附的 DLL。其他功能可照常使用。\n"+ex.GetType().Name);win.Close();}}
   };
#if FIELDKIT_TEST
   if(initial=="qa"){win.ShowInTaskbar=false;win.ShowActivated=false;win.WindowStartupLocation=WindowStartupLocation.Manual;win.Left=-3000;}
#endif
   if(onClosed!=null){
     win.Closed+=(s,e)=>onClosed(accepted);
     win.Show();return true;
   }
   return win.ShowDialog()==true;
 }
}
}
