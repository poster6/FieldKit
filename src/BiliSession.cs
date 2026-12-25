// FieldKit · 第一作者 GPT-6.3 Astra  联合作者 开个玩啸（B 站）
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
namespace FieldKit {
internal static class BiliBatch {
 internal const int Limit=10,Gap=3000;
 internal static async Task<int> Run(IEnumerable<string> ids,Action check,Func<int,Task> delay,Func<string,int,int,Task> read,Action<string> failed){
   var queue=ids.Distinct().Take(Limit+1).ToArray();
   if(queue.Length<1||queue.Length>Limit||queue.Any(s=>!UpShelf.Valid(s)))throw new IOException("请勾选 1 至 "+Limit+" 位作者。");
   int successes=0;
   for(int i=0;i<queue.Length;i++){
     check();
     if(i!=0){await delay(Gap);check();}
     try{await read(queue[i],i+1,queue.Length);successes++;}
     catch(IOException e)when(!BiliHealth.Restricted(e)){failed(e.Message);}
   }
   return successes;
 }
}
internal sealed partial class Station {
 internal string[] SelectedAuthors;
 internal Action<string> ShowSession;
 internal string Warning="";
 TextBlock identity;
 string blocked="";
 int navigation;
 // Inspect visible website controls only. Do not access login forms, credentials or profile data.
 const string InspectSession=@"(()=>{
   const shown=e=>e.getClientRects().length>0&&getComputedStyle(e).visibility!=='hidden',
     has=q=>Array.from(document.querySelectorAll(q)).some(shown);
   if(has('.geetest_panel_box,.geetest_box,.bili-captcha,.bili-risk-control,iframe[src*=""captcha""]'))return 'verify';
   const guest=has('.header-avatar-unlogin-wrap,.header-avatar-unlogin-entry,.header-login-entry'),
     user=has('.header-avatar-wrap .bili-avatar-img,.header-avatar-wrap img,.header-avatar-wrap .bili-avatar,.header-avatar-wrap a[href*=""space.bilibili.com""]');
   return user===guest?'unknown':guest?'guest':'user';
 })()";
 internal static string StatusText(string state){
   switch(state){
     case "user":return "B 站已登录  ·  如遇验证，请在官网完成。";
     case "guest":return "B 站未登录  ·  搜索和作者动态可能不完整。点「官网登录」扫码后再核查。";
     case "verify":return "B 站需要验证  ·  请在当前官网页面完成验证，再手动核查。";
     case "passport":return "请在 B 站官网完成登录，返回后会重新识别。";
     default:return "B 站登录状态待确认  ·  未登录时查新可能不完整。";
   }
 }
 internal static string Refusal(string origin,int code){
   switch(code){
     case 401:case 403:case 412:case 418:case 429:
       return origin+"返回 HTTP "+code+"，请点「官网登录」或按官网提示完成验证。";
     default:return "";
   }
 }
 internal static string ResourceRefusal(string address,int code){
   if(!Uri.TryCreate(address,UriKind.Absolute,out var u)||u.Scheme!="https"||u.Host!="api.bilibili.com"||!u.IsDefaultPort)return "";
   switch(u.AbsolutePath.TrimEnd('/')){
     case "/x/polymer/web-dynamic/v1/feed/space":return Refusal("作者动态列表",code);
     case "/x/web-interface/search/type":case "/x/web-interface/wbi/search/type":return Refusal("视频搜索列表",code);
     default:return "";
   }
 }
 void SetSession(string state){
   if(dead)return;
   string value=StatusText(state);
   if(identity.Text==value)return;
   identity.Text=value;identity.Foreground=state=="user"?Brushes.DarkGreen:Brushes.SaddleBrown;
   ShowSession?.Invoke(value);
 }
 void Block(string reason){
   if(dead||reason==""||blocked!="")return;
   blocked=reason;Incomplete=true;
   BiliHealth.Current.Pause();
   Warning=reason+" 自动查新暂停 15 分钟，已读结果仍可带回。";
   Journal.Add("B 站网页 · "+Warning);note.Text=Warning;
 }
 void GuardRun(int run){
   if(dead||step!=run)throw new OperationCanceledException();
   if(blocked!="")throw new IOException(blocked);
   if(BiliHealth.Current.Minutes>0)throw new IOException(BiliHealth.Current.Hint);
 }
 async Task WatchSession(){
   while(!dead){
     int rev=navigation;
     try{
       string url=core.Source;
       if(Allowed(url)&&new Uri(url).Host!="passport.bilibili.com"){
         string state=await core.ExecuteScriptAsync(InspectSession);
         if(!dead&&navigation==rev&&url==core.Source){
           if(state=="\"user\"")SetSession("user");
           else if(state=="\"guest\"")SetSession("guest");
           else if(state=="\"verify\""){
             SetSession("verify");
             if(working&&blocked==""){
               step++;Incomplete=true;Warning=StatusText("verify");note.Text=Warning;
               Journal.Add(Warning);
             }
           }else SetSession("unknown");
         }
       }
     }catch(Exception){if(!dead&&navigation==rev)SetSession("unknown");}
     await Task.Delay(950);
   }
 }
 void Observe(){
   var c=core;
   c.NavigationStarting+=(s,e)=>{
     if(dead||e.Cancel)return;
     navigation++;
     SetSession(Allowed(e.Uri)&&new Uri(e.Uri).Host=="passport.bilibili.com"?"passport":"unknown");
   };
   c.NavigationCompleted+=(s,e)=>{
     if(!dead&&Allowed(c.Source))Block(Refusal("B 站页面",e.HttpStatusCode));
   };
   c.WebResourceResponseReceived+=(s,e)=>{
     if(dead)return;
     try{Block(ResourceRefusal(e.Request.Uri,e.Response.StatusCode));}
     catch(System.Runtime.InteropServices.COMException){/* webview closed during callback */}
   };
   _=WatchSession();
 }
 async Task ReadAuthors(string[] ids,int run){
   int before=Found.Count;
   int ok=await BiliBatch.Run(ids,()=>GuardRun(run),async ms=>{
     note.Text+="  3 秒后继续。";
     for(int i=0;i<ms;i+=250){await Task.Delay(250);GuardRun(run);}
   },async (id,i,n)=>{
     string kind=id==owner?"MSK":id==AI?"AI 动态":"UP "+id;
     string label=i+" / "+n+"   "+kind;
     var rows=await Visit(Author(id),label,run);
     GuardRun(run);AddRows(rows,kind,label);
   },message=>{Incomplete=true;note.Text=message;Journal.Add("B 站网页 · "+message);});
   GuardRun(run);
   note.Text="读到 "+ok+" / "+ids.Distinct().Count()+" 位作者的动态，新增 "+(Found.Count-before)+" 条。"+
     (Incomplete?"部分核查未完成，请核对登录状态和官网提示。":"")+"点「带回结果」合并到列表。";
   Journal.Add(note.Text);
 }
}
}
