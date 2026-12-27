// FieldKit · 第一作者　GPT-6.3 Astra    联合作者　开个玩啸（B 站）
using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics;
namespace FieldKit{
partial class App{
 string draft="basic";
 readonly string[] ids={"basic","codex","deepseek","api"};
 readonly string[] choices={"基础模式","Codex CLI","DeepSeek","兼容 API"};
 Button[] providers=new Button[4];StackPanel modeBody;
 TextBlock infoSettings,automation,description;
 string statusCLI="";
 const string DeepURL=Options.DeepURL;
 void MakeSettings(){
   var body=GridOf("*,16,336","A");body.Margin=new Thickness(25,18,25,15);
   var main=new StackPanel();Add(body,Card(main,22));
   Add(main,Label("AI 分析  /  仅用于联网查新",21,"173A32",true));
   description=Para("",13);Add(main,description,0,0,5);
   var modes=GridOf("*,7,*,7,*,7,*");Add(main,modes,0,0,15);
   for(int i=0;i<ids.Length;i++){
     int k=i;var b=providers[i]=ActionBtn("",()=>Mode(ids[k]));
     b.Height=64;b.Padding=new Thickness(2);b.HorizontalContentAlignment=HorizontalAlignment.Center;
     var t=new StackPanel();
     t.Children.Add(new TextBlock{Text=choices[i],FontSize=14,FontWeight=FontWeights.Bold,HorizontalAlignment=HorizontalAlignment.Center});
     t.Children.Add(new TextBlock{Text=new[]{"无需账号","ChatGPT 登录","官方 API","含本地模型"}[i],FontSize=11,Opacity=.88,Margin=new Thickness(0,3,0,0),HorizontalAlignment=HorizontalAlignment.Center});
     b.Content=t;Add(modes,b,0,i*2);
   }
   modeBody=new StackPanel();Add(main,modeBody,0,0,14);
   var autoline=Horizontal();auto=new CheckBox{IsChecked=settings.Auto};automation=Label("");
   autoline.Children.Add(auto);autoline.Children.Add(automation);Add(main,autoline,0,0,8);
   var buttons=new WrapPanel();
   tryAi=ActionBtn("测试连接",()=>Connect(0));applyAi=ActionBtn("保存并查新",()=>Connect(2),true);
   saveOnly=ActionBtn("仅保存设置",()=>Connect(1));saveOnly.ToolTip="只在这台电脑保存，不连接模型，也不查询登录状态。";
   foreach(var b in new[]{tryAi,saveOnly,applyAi}){
    b.Margin=new Thickness(0,0,8,4);buttons.Children.Add(b);
   }
   Add(main,buttons,0,0,6);
   testNote=Para("",12);Add(main,testNote,0,0,7);
   var side=new StackPanel();Add(body,Card(side,20),0,2);
   Add(side,Label("公开来源",17,"1E4337",true));
   Add(side,Para("所有模式均可查找 GitHub 正式发行、离线内容包及 B 站作者动态。访问受限时请查看核查记录。"),0,0,8);
   Add(side,Label("补充 GitHub 来源   ·   最多 6 个",13,"264A41",true),0,0,15);
   Add(side,Para("每行一个 owner/repo，可留空。",12),0,0,4);
   sources=Input(settings.Sources,70);sources.VerticalContentAlignment=VerticalAlignment.Top;sources.AcceptsReturn=true;sources.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;
   Add(side,sources,0,0,7);
   lookup=new CheckBox{IsChecked=settings.LookUp};
   var lookupLine=Horizontal();lookupLine.Children.Add(lookup);lookupLine.Children.Add(Label("按未匹配包的名称补查 B 站"));
   Add(side,lookupLine,0,0,6);Add(side,Para("可选。将最多 15 个本地模组名称作为搜索词发给 B 站。",12),0,0,1);
   Add(side,Label("数据与用量",16,"1E4337",true),0,0,16);
   infoSettings=Para("");Add(side,infoSettings,0,0,7);
   var clear=ActionBtn("切回基础模式并清除连接",()=>{
     if(!Confirm("清除本版保存的模型连接、地址和密钥？不会退出 Codex，也不影响旧版配置。"))return;
     var basic=new Options{Front=settings.Front,WebCheck=settings.WebCheck,Effects=settings.Effects,Sound=settings.Sound,Sources=settings.Sources,Mode="basic"};
     basic.Save();settings=basic;connected=false;auto.IsChecked=false;lookup.IsChecked=false;
     sources.Text=basic.Sources;statusCLI="";Mode("basic",true);Effects();ResetList();
     testNote.Text="已切回基础模式，未更改 Codex 登录状态。";
   });clear.HorizontalAlignment=HorizontalAlignment.Left;clear.Height=32;Add(side,clear,0,0,13);
   pages[2].Children.Add(new ScrollViewer{Content=body,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
   Mode(ids.Contains(settings.Mode)?settings.Mode:"basic",true);
 }
 void ResetList(){
   catalog=new Catalog();active=null;onlineTab=0;
   notice.Text=settings.Ready?"已选择 "+settings.Label+"。点击右上角搜索并检查更新。":"基础模式已就绪，无需登录或填写密钥。";
 }
 void Mode(string id,bool force=false){
   if(!force&&draft==id)return;
   if(password!=null)password.Clear();
   endpoint=null;model=null;password=null;
   draft=id;
   for(int i=0;i<4;i++){
    bool pick=id==ids[i];var b=providers[i];b.Background=B(pick?"205749":"F5F8F4");b.Foreground=B(pick?"FFFFFF":"40584F");
    b.BorderBrush=B(pick?"205749":"D7E1D8");
   }
   modeBody.Children.Clear();tryAi.Visibility=id=="basic"?Visibility.Collapsed:Visibility.Visible;
   tryAi.Content=id=="codex"?"重新检测":"测试连接";
   automation.Text=id=="basic"?"首次进入「在线发现」时自动查新":"首次进入「在线发现」时自动查新与分析";
   testNote.Text=id==settings.Mode?"当前使用  ·  "+settings.Label:"尚未切换。保存后将替换本版原有的连接设置。";
   if(id=="basic"||id=="codex"){
     bool cli=id=="codex";
     description.Text=cli?"使用本机 Codex 的 ChatGPT 登录，不用单独填写 API 密钥。":"查找和管理离线模组，不需要 AI 订阅、密钥或 Codex CLI。";
     var b=new StackPanel();
     var box=new Border{CornerRadius=new CornerRadius(8),Background=B("EDF5EF"),Padding=new Thickness(17,15,17,15),Child=b};
     Add(b,Label(cli?"本机 Codex CLI":"无需配置，即可使用",16,"1A5446",true));
     Add(b,Para(cli?"通过本机签名有效的 codex.exe 查询登录状态。FieldKit 不读取登录凭据。":"本地管理、方案备份、资源冲突检查、公开来源查新、下载校验和导入新方案均可使用。",13),0,0,5);
     Add(modeBody,box);
     if(cli){
       Add(modeBody,Label("工作方式",14,"24483A",true),0,0,16);
       Add(modeBody,Para("先获取公开发布资料，再用 Codex 分析依赖和版本。调用使用只读临时会话，关闭命令工具与插件。下载和写入仍由 FieldKit 按你的选择完成。"),0,0,6);
       Add(modeBody,Para("若提示未登录，请先在 Codex 桌面端登录 ChatGPT，然后点「重新检测」。",12,"906125"),0,0,8);
       if(statusCLI!="")testNote.Text=statusCLI;
     }else{
       Add(modeBody,Label("没有 AI 时如何核查？",14,"24483A",true),0,0,16);
       Add(modeBody,Para("按文件名或已知项目匹配数字版本，展示作者原文和附件摘要。缺少证据时标记待核实。联网不可用时仍可编辑本地方案。"),0,0,6);
     }
     infoSettings.Text=cli?"登录检测不调用模型。分析会使用账号的 Codex 额度，仅提交版本摘要和公开资料。额度不足或登录失效时继续显示基础结果。":"基础模式不会访问 Codex 或请求 AI 服务。仅查新与下载需要联网，默认不上传本地模组名。";
   }else{
     bool deep=id=="deepseek";bool same=id==settings.Mode;
     description.Text=deep?"DeepSeek 官方接口已预填。输入你的 API 密钥即可。":"使用兼容 Chat Completions 的服务商或本地模型。";
     endpoint=Input(deep?DeepURL:same?settings.Endpoint:"");
     model=Input(same?settings.Model:deep?"deepseek-flash":"");
     password=new PasswordBox{Height=36,VerticalContentAlignment=VerticalAlignment.Center,Padding=new Thickness(9,5,9,5),BorderBrush=B("CBD9D1")};
     if(same)try{password.Password=settings.Decode();}catch{testNote.Text="无法解密原密钥，请重新输入。";}
     endpoint.TextChanged+=(s,e)=>{password.Clear();testNote.Text="地址已更改，已清空密钥框。";};
     if(!deep){
       var presets=Horizontal();Add(modeBody,presets);
       foreach(var item in new[]{new[]{"OpenAI","https://api.openai.com/v1"},new[]{"Ollama 本机","http://127.0.0.1:11434/v1"},new[]{"LM Studio 本机","http://127.0.0.1:1234/v1"}}){
         var b=ActionBtn(item[0],()=>{endpoint.Text=item[1];model.Focus();});b.Margin=new Thickness(0,0,7,0);b.Height=29;presets.Children.Add(b);
       }
     }
     endpoint.IsReadOnly=deep;
     void field(string caption,Control ctl){Add(modeBody,Label(caption,13,"264A41",true),0,0,10);Add(modeBody,ctl,0,0,4);}
     field(deep?"官方地址   /   只读":"API 地址   /   填至 v1 或完整 chat/completions 地址",endpoint);
     field("模型 ID",model);
     field(deep?"DeepSeek API 密钥":"API 密钥   /   无鉴权的本地服务可留空",password);
     if(deep){
       var link=ActionBtn("打开 DeepSeek 密钥管理页  ↗",()=>Process.Start(new ProcessStartInfo("https://platform.deepseek.com/api_keys"){UseShellExecute=true}));
       link.HorizontalAlignment=HorizontalAlignment.Left;link.Height=30;Add(modeBody,link,0,0,10);
     }
     infoSettings.Text="密钥由当前 Windows 用户加密保存。模型仅接收版本摘要和公开发布说明。测试连接及查新可能按用量计费。请使用可信的服务商。";
   }
   Animate(modeBody);
 }
 async void Connect(int action){
   if(busy)return;
   bool scan=false;
   try{
    var o=new Options{Front=settings.Front,WebCheck=settings.WebCheck,Mode=draft,Sound=settings.Sound,Effects=settings.Effects,Auto=auto.IsChecked==true,LookUp=lookup.IsChecked==true,Sources=sources.Text.Trim()};
    var repos=Catalog.Extras(o.Sources).ToList();if(repos.Count>6||repos.Any(x=>!Net.RepoOK(x)))throw new IOException("请按 owner/repo 格式填写，最多 6 个仓库。");
    if(draft=="deepseek"||draft=="api"){
      o.Endpoint=endpoint.Text.Trim();o.Model=model.Text.Trim();o.Key=Options.Encode(password.Password.Trim());o.Api();
      if(draft=="deepseek"&&(o.Endpoint!=DeepURL||o.Key==""))throw new IOException("请输入 DeepSeek 官方 API 密钥。");
    }
    if(action==1){
      o.Save();settings=o;connected=false;statusCLI="";Effects();ResetList();
      testNote.Text="已保存到本机，未连接服务。"+(o.Auto?"首次打开「在线发现」会按设置查新。":o.Ready?"需要验证时请点「测试连接」。":"");
      Play(true);return;
    }
    if(o.Ready&&!o.Cli&&!Confirm("连接 "+o.Api().GetLeftPart(UriPartial.Authority)+" ？\n"+(o.Key==""?"":"使用框中填写的 API 密钥。")+
      (action==0?"发送一条简短测试请求，不保存设置。":"先测试连接，再保存并查新，提交公开资料和本机版本摘要。")+"可能产生模型费用。"))return;
    Busy(true);
    string msg="基础模式已就绪";
    if(o.Cli){
      testNote.Text="正在检查本机程序和 ChatGPT 登录…";
      msg=statusCLI=await CodexCli.Status(stop.Token);
    }else if(o.Ready){
      testNote.Text="正在测试连接…";
      using(var quick=CancellationTokenSource.CreateLinkedTokenSource(stop.Token)){
        quick.CancelAfter(45000);await Net.Chat(o,"请只回复 OK",quick.Token);
      }
      msg="模型连接成功";
    }
    if(action!=0){
      o.Save();settings=o;connected=o.Ready;Effects();ResetList();scan=action==2;
    }else if(o.Cli&&settings.Cli){connected=true;Effects();}
    testNote.Text=msg+(action==0?(o.Cli&&settings.Cli?"":"  ·  仅检测，未保存"):"  ·  已保存");Play(true);
   }catch(Exception e){
     testNote.Text="未切换 · "+Net.Failure(e);
     if(settings.Cli&&draft=="codex"){connected=false;statusCLI=testNote.Text;Effects();}
   }finally{if(busy)Busy(false);}
   if(scan){checkedOnline=true;Page(1);RunScan();}
 }
}
}
