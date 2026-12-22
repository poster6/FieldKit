#if FIELDKIT_TEST
// FieldKit · 第一作者 GPT-6.3 Astra  联合作者 开个玩啸（B 站）
using System;
using System.IO;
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