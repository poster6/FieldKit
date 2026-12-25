#if FIELDKIT_TEST
// FieldKit · 第一作者 GPT-6.3 Astra  联合作者 开个玩啸（B 站）
using System;
using System.IO;
using System.Linq;
using Dict=System.Collections.Generic.Dictionary<string,object>;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
namespace FieldKit {
internal static class BiliTests {
 static void Expect(bool result,string message){
   if(!result)throw new Exception(message);Console.Error.WriteLine("PASS "+message);
 }
 static async Task RunCases(){
   const string feed="https://api.bilibili.com/x/polymer/web-dynamic/v1/feed/space?host_mid=519603070";
   Expect(Station.StatusText("guest").Contains("未登录")&&Station.StatusText("guest").Contains("不完整"),"explicit signed out warning");
   Expect(Station.StatusText("unknown").Contains("待确认")&&!Station.StatusText("unknown").Contains("已登录"),"unknown page not treated as logged in");
   Expect(Station.StatusText("user").Contains("已登录")&&Station.StatusText("verify").Contains("验证"),"signed in and challenge prompts");
   string reason=Station.ResourceRefusal(feed,412);
   Expect(reason.Contains("动态列表")&&reason.Contains("官网登录")&&BiliHealth.Restricted(new IOException(reason))&&!reason.Contains("519603070"),"recognize feed 412 with page HTTP 200 and omit query");
   Expect(Station.ResourceRefusal(feed,200)==""&&Station.ResourceRefusal(feed.Replace("api.bilibili.com","api.bilibili.com.example.org"),412)==""&&
     Station.ResourceRefusal("https://api.bilibili.com/image.png",412)=="","ignore unrelated assets and offsite responses");
   Expect(Station.ResourceRefusal("https://api.bilibili.com/x/web-interface/wbi/search/type?x=1",429).Contains("429"),"search response rate limit");
   var order=new List<string>();int gaps=0,failed=0;
   Func<int,Task> wait=ms=>{if(ms<3000)throw new Exception("too fast");gaps++;return Task.CompletedTask;};
   var completed=await BiliBatch.Run(new[]{"15","2","15","3"},()=>{},wait,(id,i,n)=>{
     order.Add(id);if(id=="2")throw new IOException("unreadable");return Task.CompletedTask;
   },msg=>failed++);
   Expect(completed==2&&failed==1&&gaps==2&&string.Join(",",order)=="15,2,3","sequential dedup, gaps and partial failure");
   foreach(string[] input in new[]{new string[0],new[]{"1","1/abc"},Enumerable.Range(1,11).Select(x=>x.ToString()).ToArray()}){
     try{await BiliBatch.Run(input,()=>{},wait,(id,i,n)=>{throw new Exception("unexpected navigation");},msg=>{});throw new Exception("accepted invalid batch");}
     catch(IOException){Expect(true,"invalid or oversize selection refused before visiting");}
   }
   order.Clear();
   try{await BiliBatch.Run(new[]{"1","2","3"},()=>{},wait,(id,i,n)=>{
     if(i==2)throw new IOException(reason);order.Add(id);return Task.CompletedTask;
   },msg=>{});throw new Exception("ignored 412");}
   catch(IOException ex){Expect(BiliHealth.Restricted(ex)&&order.Single()=="1","412 interrupts batch without losing previous authors");}
   bool stopped=false;order.Clear();
   try{await BiliBatch.Run(new[]{"1","2"},()=>{if(stopped)throw new OperationCanceledException();},ms=>{stopped=true;return Task.CompletedTask;},
     (id,i,n)=>{order.Add(id);return Task.CompletedTask;},msg=>{});throw new Exception("continued after stop");}
   catch(OperationCanceledException){Expect(order.Single()=="1","cancel during gap does not load another page");}
   var plan=VideoQuery.Plan("");
   Expect(plan.Length==5&&plan.Any(q=>q.Latest)&&plan.Any(q=>q.Term.Contains("战地一")),"default discovery variants");
   Expect(VideoQuery.Plan("载具").All(q=>q.Term.Contains("载具")),"topic preserved in expanded queries");
   Expect(VideoQuery.Plan("BF1 载具")[0].Term=="BF1 载具","existing game prefix kept");
   Expect(new VideoQuery("载具 &a=b").Query.EndsWith("%26a%3Db"),"URL escapes custom terms");
   string url="https://search.bilibili.com/video?keyword=BF1%20MOD&order=pubdate";
   Expect(Station.Same(url,"https://search.bilibili.com/zh-Hans/video/?order=pubdate&keyword=BF1+MOD&from=nav")
     &&!Station.Same(url,url+"&page=2")&&!Station.Same(url,url.Replace("BF1","BF5")),"search page identity");
   var cards=new List<Dict>();
   for(int i=0;i<32;i++)cards.Add(new Dict{{"bvid","BV"+i.ToString("D10")},{"title","<em>战地一</em> 载具模组 "+i},{"author","作者"},{"pubdate",long.MaxValue}});
   cards.Add(cards[0]);
   cards.Add(new Dict{{"bvid","BVabcdef1234"},{"title","战地5 武器模组"}});
   cards.Add(new Dict{{"bvid","bad"},{"title","战地1 MOD"}});
   cards.Add(new Dict{{"bvid","BVabcdef1235"},{"title","武器贴图替换"},{"tag","战地1"}});
   var response=new Dict{{"code",0},{"data",new Dict{{"result",cards}}}};
   var videos=Net.Videos(response);
   Expect(videos.Count==33&&videos[0].Title.StartsWith("战地一")&&videos.All(x=>x.VideoClue&&!x.CanGet&&!x.Update),"read past 20, reject invalid BV and wrong game, keep tag hits");
   Expect(!VideoQuery.Broad(videos.First())&&VideoQuery.Broad(videos.Last()),"keep ambiguous titles under broader results");
   var dup=new Station.Row{id="BVabcdef1236",title="战地1 离线人机 v0.5.6"};
   VideoQuery.Merge(videos,Station.Parse(dup,"video"));
   dup.uid=Station.AuthorId(false);
   Expect(!VideoQuery.Merge(videos,Station.Parse(dup,"video"))&&videos.Last().Repo=="MSK","duplicate keeps verified attribution");
   Expect(videos.Last().UpId==Station.AuthorId(false),"verified video UID retained");
   var post=Station.Parse(new Station.Row{id="feed",body="战地1 离线人机 MSK v1.2.3"},"UP 77777");
   Expect(post.UpId=="77777"&&post.Kind!="核心"&&!post.CanGet,"favorite author cannot claim core authority");
   var home=Path.Combine(Path.GetTempPath(),"FieldKit-shelf-"+Guid.NewGuid().ToString("N"));
   Expect(!UpShelf.Valid("01")&&!UpShelf.Valid("10\n")&&!UpShelf.Valid("1/abc")&&!UpShelf.Valid("１２"),"reject invalid author IDs");
   Expect(UpShelf.Edit(home,"77777","UP\t主\n名字",true)&&!UpShelf.Edit(home,"77777","other",true),"unique UID");
   Expect(UpShelf.Edit(home,"123","",true)&&UpShelf.Read(home)["77777"]=="UP 主 名字","persist sanitized name and manual UID");
   Expect(UpShelf.Edit(home,"77777","",false)&&UpShelf.Read(home).Single().Key=="123","remove only selected author");
   var responsePost=new Dict{{"code",0},{"data",new Dict{{"items",new[]{new Dict{
     {"id_str","1234567890123456"},{"modules",new Dict{
       {"module_author",new Dict{{"mid",Station.AuthorId(false)}}},
       {"module_dynamic",new Dict{{"major",new Dict{{"archive",new Dict{{"bvid",dup.id},{"title",dup.title}}}}}}}
     }}
   }}}}}};
   var linked=Net.DynamicFeed(false,responsePost).Single();
   Expect(linked.Page==videos.Last().Page&&!VideoQuery.Merge(videos,linked),"video and linked publisher post share BV");
   Expect(Net.Query(new Mod("战地1 手枪再平衡.fbmod"))=="战地1 手枪再平衡","local lookup respects non-AWER mod names");
   var test=new Catalog();var pause=new BiliHealth();int attempts=0;
   await test.DiscoverVideos(plan,(q,t)=>{
     if(++attempts==3)throw new IOException("HTTP 412");
     return Task.FromResult(videos);
   },pause,CancellationToken.None,0);
   Expect(attempts==3&&test.Items.Count==videos.Count&&pause.Minutes==15,"partial video results deduplicate and stop on access limit");
   await test.DiscoverVideos(plan,(q,t)=>{attempts++;return Task.FromResult(videos);},pause,CancellationToken.None,0);
   Expect(attempts==3,"skip further automatic video searches in cooldown");
   var cancel=new CancellationTokenSource();
   try{
     await new Catalog().DiscoverVideos(plan,(q,t)=>{cancel.Cancel();return Task.FromResult(videos);},new BiliHealth(),cancel.Token,0);
     throw new Exception("video cancellation ignored");
   }catch(OperationCanceledException){Expect(true,"cancel pending video results");}
   var opts=new Options{LookUp=true};
   var ct=CancellationToken.None;
   var now=DateTime.UtcNow;
   foreach(var err in new[]{"HTTP 412","HTTP 429","HTTP 403","动态受限 -352","检索受限 -412","MSK 动态返回 HTTP 412，请在页面查看提示。"}){
     var gate=new BiliHealth(()=>now);
     int calls=0;
     var cat=new Catalog();var project=new Entry{Title="GitHub",Update=true};cat.Items.Add(project);
     Func<bool,CancellationToken,Task<List<Entry>>> blocked=(ai,t)=>{calls++;throw new IOException(err);};
     await cat.CheckAuthors(blocked,gate,ct);
     Expect(gate.Minutes==15&&calls==1&&!cat.CanLookup(opts,gate),err+" stops further requests");
     Expect(cat.Items.Count==1&&cat.Items[0]==project&&cat.Summary(true).Contains("未核实"),err+" preserves public results and caution");
     var later=new Catalog();now=now.AddMinutes(14);await later.CheckAuthors(blocked,gate,ct);
     Expect(calls==1&&gate.Minutes==1,err+" pause shared across scans");
     now=now.AddMinutes(1);
     var fresh=new Catalog();await fresh.CheckAuthors((ai,t)=>Task.FromResult(new List<Entry>{new Entry()}),gate,ct);
     Expect(fresh.Items.Count==2&&fresh.CanLookup(opts,gate),err+" next explicit scan after pause");
   }
   var second=new Catalog();var limit=new BiliHealth();
   await second.CheckAuthors((ai,t)=>{if(ai)throw new IOException("HTTP 412");return Task.FromResult(new List<Entry>{new Entry{Title="MSK"}});},limit,ct);
   Expect(second.Items.Count==1&&second.Items[0].Title=="MSK"&&limit.Minutes>0,"first author's results survive second failure");
   var ok=new Catalog();var healthy=new BiliHealth();
   await ok.CheckAuthors((ai,t)=>{if(!ai)throw new IOException("HTTP 500");return Task.FromResult(new List<Entry>{new Entry()});},healthy,ct);
   Expect(ok.Items.Count==1&&healthy.Minutes==0&&!ok.CanLookup(opts,healthy),"server error is not a rate limit");
   var empty=new Catalog();
   await empty.CheckAuthors((ai,t)=>Task.FromResult(new List<Entry>()),healthy,ct);
   Expect(empty.BiliNotice!=""&&!empty.CanLookup(opts,healthy),"empty feeds not marked current");
   Expect(!new Catalog().CanLookup(new Options{LookUp=true,WebCheck=true},healthy),"web mode disables package queries");
   try{await empty.CheckAuthors(null,healthy,new CancellationToken(true));throw new Exception("cancel ignored");}
   catch(OperationCanceledException){Expect(healthy.Minutes==0,"cancellation preserved");}
 }
 internal static int Run(){
   RunCases().GetAwaiter().GetResult();
   var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
   var host=new Window{ShowInTaskbar=false,ShowActivated=false,Left=-5000,Top=-5000,Width=200,Height=120};
   host.Show();
   bool closed=false;var station=new Station();
   station.Open(host,"","test-modeless",ok=>closed=!ok);
   Expect(host.IsEnabled&&!closed&&host.OwnedWindows.Count==1,"main window interactive during Bili check");
   host.OwnedWindows[0].Close();
   Expect(closed&&host.IsEnabled,"closing web check leaves app enabled");
   host.Close();app.Shutdown();return 0;
 }
}
}
#endif
