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
 Banner art=new Banner();
 Banner planes=new Banner{Aircraft=true,IsHitTestVisible=false};
 static bool preview;
 Grid[] pages;int page;
 bool busy;
 CancellationTokenSource stop;
 Button[] nav=new Button[5];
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
   var t=new TranslateTransform();planes.RenderTransform=t;
   if(settings.Effects&&!preview){
     Func<double,double,DoubleAnimation> anim=(n,s)=>new DoubleAnimation(-n,n,TimeSpan.FromSeconds(s)){
        AutoReverse=true,RepeatBehavior=RepeatBehavior.Forever,EasingFunction=new SineEase{EasingMode=EasingMode.EaseInOut}};
     t.BeginAnimation(TranslateTransform.XProperty,anim(13,6.4));t.BeginAnimation(TranslateTransform.YProperty,anim(4,3.1));
   }
   Btn("Fx").Content=settings.Effects?"动效 · 开":"动效 · 关";
   Btn("Audio").Content=settings.Sound?"音效 · 开":"音效 · 关";
   Text("Connection").Text=settings.Ready?(connected?"●  ":"○  ")+settings.Label:"基础模式  ·  免登录";
 }
 void Page(int p){
   if(busy&&p!=page)return;
   page=p;
   for(int i=0;i<pages.Length;i++){
     pages[i].Visibility=i==p?Visibility.Visible:Visibility.Collapsed;
     nav[i].Foreground=B(i==p?"FFE2AB":"BFDBD1");nav[i].Background=B(i==p?"254B41":"173730");
   }
   var u=El<Border>("Underline");
   double prior=(u.RenderTransform as TranslateTransform)?.X??0;
   var trans=new TranslateTransform(p*116,0);u.RenderTransform=trans;
   if(!preview&&settings.Effects)trans.BeginAnimation(TranslateTransform.XProperty,new DoubleAnimation(prior,p*116,TimeSpan.FromMilliseconds(210)){EasingFunction=new QuadraticEase{EasingMode=EasingMode.EaseOut}});
   Animate(pages[p]);
   if(p==1){ShowItems();RefreshPick();}
   if(p==4)ShowBots();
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
   El<Grid>("Hero").Children.Insert(1,planes);
   pages=new[]{El<Grid>("LocalPage"),El<Grid>("Online"),El<Grid>("Settings"),El<Grid>("Appearance"),El<Grid>("Bots")};
   for(int i=0;i<nav.Length;i++){
     int index=i;var b=nav[i]=ActionBtn("",()=>Page(index));
     var line=Horizontal();var icon=new TextBlock{FontFamily=new FontFamily("Segoe MDL2 Assets"),Text=new[]{"\uE8B7","\uE774","\uE713","\uE790","\uE7FC"}[i],VerticalAlignment=Center,Margin=new Thickness(0,0,8,0)};
     line.Children.Add(icon);line.Children.Add(new TextBlock{Text=new[]{"本地模组","在线发现","AI 设置","外观与账号","离线人机"}[i]});
     b.Content=line;b.FontWeight=FontWeights.SemiBold;b.FontSize=14;b.BorderThickness=new Thickness(0);b.Height=46;b.Width=116;
     El<StackPanel>("Navigate").Children.Add(b);
   }
   try{click=Tone(false);music=Tone(true);}catch{}
   w.AddHandler(ButtonBase.ClickEvent,new RoutedEventHandler((s,e)=>Play()),true);
   Click("Fx",()=>{settings.Effects=!settings.Effects;Effects();settings.Save();});
   Click("Audio",()=>{settings.Sound=!settings.Sound;Effects();settings.Save();});
   MakeSettings();MakeOnline();MakeAppearance();Effects();Page(0);
   w.Loaded+=(s,e)=>{if(preview)return;Recover(false);if(FirstRun.Guided){if(lib.Mods.Count==0)Page(4);return;}if(settings.Auto){Page(1);RunScan();}else{if(lib.Independent&&lib.Mods.Count==0)Page(4);if(settings.Cli)CheckStartup();}};
 }
 void Busy(bool activeJob){
   busy=activeJob;foreach(var b in nav)b.IsEnabled=!busy;
   if(busy){stop=new CancellationTokenSource();}else{stop?.Dispose();stop=null;}
   pages[2].IsEnabled=!busy;
   webButton.IsEnabled=!busy;find.IsEnabled=!busy;keyword.IsEnabled=!busy;
   cancel.Visibility=busy?Visibility.Visible:Visibility.Collapsed;
   bar.Visibility=busy?Visibility.Visible:Visibility.Hidden;
   list.IsEnabled=!busy;RefreshPick();
 }
}
}
