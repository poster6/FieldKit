// FieldKit · 第一作者　GPT-6.3 Astra    联合作者　开个玩啸（B 站）
using System;
using System.Collections.Generic;
using System.Linq;
using System.Diagnostics;
using System.Media;
using System.Threading;
using System.Threading.Tasks;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Input;
using System.Windows.Controls.Primitives;
using System.Text;
using System.Text.RegularExpressions;
using static System.Windows.VerticalAlignment;
namespace FieldKit{
partial class App{
 Options settings=Options.Load();
 const int HomePage=5,PatchPage=6;
 bool opening,checkedOnline,checkedRecover;
 string startNote;
 TextBlock reading;
 BotPlan lastPlan;
 readonly int[] navOrder={HomePage,0,4,PatchPage,1,2,3};
 readonly string[] navTitles={"本地模组","在线发现","AI 分析","外观与账号","启动游戏","首页","AI Patch"};
 static bool preview;
 Grid[] pages;int page;
 bool busy;
 CancellationTokenSource stop;
 Button[] nav=new Button[7];
 TextBox endpoint,model,sources;
 PasswordBox password;
 CheckBox auto,lookup;
 TextBlock testNote,notice;
 Button tryAi,applyAi;
 SoundPlayer click,music;
 bool connected;
 static SoundPlayer Tone(bool success){
   int n=success?8700:2350;var b=new MemoryStream();var data=new BinaryWriter(b);
   data.Write(Encoding.ASCII.GetBytes("RIFF"));data.Write(36+n*2);data.Write(Encoding.ASCII.GetBytes("WAVEfmt "));data.Write(16);
   data.Write((short)1);data.Write((short)1);data.Write(44100);data.Write(88200);data.Write((short)2);data.Write((short)16);
   data.Write(Encoding.ASCII.GetBytes("data"));data.Write(2*n);
   for(int i=0;i<n;i++){
     double t=i/44100.0,a=t*2*Math.PI;
     double v=success?Math.Sin(a*659)*Math.Exp(-24*t)+(t>.055?Math.Sin((t-.055)*2*Math.PI*988)*Math.Exp(-24*(t-.055)):0)
       :(Math.Sin(a*795)+.43*Math.Sin(a*1650))*Math.Exp(-103*t);
     data.Write((short)(Math.Min(1,500*t)*v*3200*Math.Min(1,(n-i)/250.0)));
   }
   b.Position=0;var player=new SoundPlayer(b);player.Load();return player;
 }
 void Play(bool success=false){if(!preview&&settings.Sound)try{(success?music:click)?.Play();}catch{}}
 void Animate(FrameworkElement e){
   if(preview||!settings.Effects)return;
   var t=new TranslateTransform();e.RenderTransform=t;
   var ease=new QuadraticEase{EasingMode=EasingMode.EaseOut};
   t.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(6,0,TimeSpan.FromMilliseconds(215)){EasingFunction=ease});
   e.BeginAnimation(UIElement.OpacityProperty,new DoubleAnimation(.58,1,TimeSpan.FromMilliseconds(190)));
 }
 void Effects(){
   Btn("Fx").Content=settings.Effects?"动效 · 开":"动效 · 关";
   Btn("Audio").Content=settings.Sound?"音效 · 开":"音效 · 关";
   Text("Connection").Text=settings.Ready?(connected?"●  ":"○  ")+settings.Label:"基础模式  ·  免登录";
 }
 void FitWindow(){
   if(w.ActualWidth<=0||w.ActualHeight<=0)return;
   var shell=El<Grid>("Shell");
   double scale=Math.Max(.53,Math.Min(1,Math.Min((w.ActualWidth-18)/1060,(w.ActualHeight-40)/640)));
   if(Math.Abs(shell.LayoutTransform.Value.M11-scale)>.0005)
     shell.LayoutTransform=scale>=.999?Transform.Identity:new ScaleTransform(scale,scale);
 }
 bool RequireLibrary(){
   if(lib!=null&&!opening)return true;
   Page(HomePage);
   if(!opening)Guide();
   return false;
 }
 void DrawNav(){
   for(int i=0;i<nav.Length;i++){
     var b=nav[i];bool selected=i==page;
     b.Foreground=B(selected?"0B695F":"23473F");
     b.Background=Brushes.Transparent;
     b.BorderBrush=selected?B("0B695F"):Brushes.Transparent;
     b.FontWeight=selected?FontWeights.Bold:FontWeights.Normal;
   }
   El<Border>("Veil").Visibility=page==HomePage?Visibility.Collapsed:Visibility.Visible;
   Btn("Brand").IsEnabled=Btn("Guide").IsEnabled=Btn("Diagnostics").IsEnabled=!busy&&!opening&&!deploying;
 }
 void NavigateTo(int p){
   if(busy||deploying||opening&&p!=HomePage)return;
   if(p!=HomePage&&p!=3&&!RequireLibrary())return;
   Page(p);
   if(preview||lib==null)return;
   if(p==0&&!checkedRecover){checkedRecover=true;if(!lib.Dirty)Recover(false);}
   if(p==1&&!checkedOnline){
     checkedOnline=true;
     if(settings.Auto&&catalog.When==null)RunScan();
   }
   if(p==2&&settings.Cli&&!connected&&String.IsNullOrEmpty(statusCLI))CheckStartup();
 }
 void Page(int p){
   if(busy&&p!=page||deploying)return;
   if(p!=HomePage&&p!=3&&(lib==null||opening))p=HomePage;
   if(page!=p)scanNumber++;
   page=p;
   for(int i=0;i<pages.Length;i++)pages[i].Visibility=i==p?Visibility.Visible:Visibility.Collapsed;
   DrawNav();
   if(p==HomePage)RenderHome();
   if(p==1){onlineEnvironment.Text=Catalog.Key(lib);ShowItems();RefreshPick();}
   if(p==4||p==PatchPage)ShowBots();
   Animate(pages[p]);
 }
 async void OpenLibrary(bool afterGuide){
   opening=true;lib=null;checkedRecover=false;startNote=null;
   Text("PathText").Text="只读检查游戏目录和模组库…";Text("PathText").ToolTip=null;
   Page(HomePage);
   try{
     // One pass over the actual library, with UI progress even for very large packages.
     IProgress<string> progress=new Progress<string>(msg=>{if(opening&&reading!=null)reading.Text=msg;});
     var state=await Task.Run(()=>FirstRun.Inspect((i,total)=>progress.Report("正在读取第 "+i+" / "+total+" 个模组，大包会多用一点时间。")));
     if(!w.IsLoaded)return;
     startNote=state.Hint;
     if(state.Db!=null){
       UseStore(state.Db);
       if(afterGuide&&startNote==null)startNote="配置已保存。请选择下面的一项继续。";
     }else Text("PathText").Text="还没有可用的游戏和模组目录";
   }catch(Exception ex){lib=null;startNote="库读取未完成，请用「配置向导」重新定位。"+ex.Message;}
   finally{
     opening=false;
     if(w.IsLoaded)Page(HomePage);
   }
 }
 Button ActionBtn(string text,Action run,bool green=false){
   var b=new Button{Content=text,VerticalAlignment=Center,Padding=new Thickness(13,0,13,0)};
   if(green)b.Style=(Style)w.FindResource("Primary");
   b.Click+=(s,e)=>{try{run();}catch(Exception ex){Error(ex);}};return b;
 }
 static TextBlock Para(string s,int size=13,string col="567269",bool strong=false){
   var t=Label(s,size,col,strong);t.TextWrapping=TextWrapping.Wrap;t.LineHeight=size+7;return t;
 }
 static void Add(Panel panel,FrameworkElement x,int row=0,int col=0,int top=0){
   Grid.SetRow(x,row);Grid.SetColumn(x,col);if(top!=0)x.Margin=new Thickness(0,top,0,0);panel.Children.Add(x);
 }
 static Grid GridOf(string cols,string rows="*"){
   var g=new Grid();
   Func<string,GridLength> len=x=>x=="*"?new GridLength(1,GridUnitType.Star):x=="A"?GridLength.Auto:new GridLength(int.Parse(x));
   foreach(var x in cols.Split(','))g.ColumnDefinitions.Add(new ColumnDefinition{Width=len(x)});
   foreach(var x in rows.Split(','))g.RowDefinitions.Add(new RowDefinition{Height=len(x)});
   return g;
 }
 Border Card(UIElement inner,int pad=18)=>new Border{Style=(Style)w.FindResource("Panel"),Child=inner,Padding=new Thickness(pad)};
 static StackPanel Horizontal()=>new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=Center};
 static TextBox Input(string value,int height=36)=>new TextBox{Text=value,Height=height,Padding=new Thickness(9,5,9,5),VerticalContentAlignment=Center,Foreground=B("23483D"),BorderBrush=B("CBD9D1"),FontSize=14};
 void Setup(){
   pages=new[]{El<Grid>("LocalPage"),El<Grid>("Online"),El<Grid>("Settings"),El<Grid>("Appearance"),El<Grid>("Bots"),El<Grid>("HomePage"),El<Grid>("ConsolePage")};
   Click("Brand",()=>NavigateTo(HomePage));
   foreach(int index in navOrder){
     var b=nav[index]=ActionBtn(navTitles[index],()=>NavigateTo(index));
     b.FontSize=14;b.BorderThickness=new Thickness(0,0,0,3);b.Height=65;
     b.MinWidth=index==HomePage?60:82;
     b.Padding=new Thickness(12,3,12,0);
     b.ToolTip=new[]{"选择、排序和部署模组","查找模组与作者新动态","可选的联网分析，与离线人机无关","切换界面主题，管理 B 站登录","检查离线组件，确认后开局","看操作步骤和当前状态","打开人机参数控制台，不启动游戏"}[index];
     El<StackPanel>("Navigate").Children.Add(b);
   }
   try{click=Tone(false);music=Tone(true);}catch{}
   w.AddHandler(ButtonBase.ClickEvent,new RoutedEventHandler((s,e)=>Play()),true);
   Click("Fx",()=>{settings.Effects=!settings.Effects;Effects();settings.Save();});
   Click("Audio",()=>{settings.Sound=!settings.Sound;Effects();settings.Save();});
   MakeSettings();MakeOnline();MakeAppearance();Effects();Page(HomePage);
   w.Loaded+=(s,e)=>{FitWindow();if(!preview&&lib==null)OpenLibrary(false);};
 }
 void Busy(bool activeJob){
   busy=activeJob;foreach(var b in nav)b.IsEnabled=!busy;DrawNav();
   if(busy){stop=new CancellationTokenSource();}else{stop?.Dispose();stop=null;}
   pages[2].IsEnabled=!busy;
   webButton.IsEnabled=!busy;find.IsEnabled=!busy;keyword.IsEnabled=!busy;
   cancel.Visibility=busy?Visibility.Visible:Visibility.Collapsed;
   bar.Visibility=busy?Visibility.Visible:Visibility.Hidden;
   list.IsEnabled=!busy;RefreshPick();
 }
}
}
