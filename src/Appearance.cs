// FieldKit · 第一作者　GPT-6.3 Astra    联合作者　开个玩啸（B 站）
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
namespace FieldKit{
partial class App{
 static bool front;
 static Dictionary<string,SolidColorBrush> swatch=new Dictionary<string,SolidColorBrush>();
 static string Night(string key){
   switch(key){
    case "F2F3ED":return "0A1420";
    case "0B695F":return "FFAB63";
    case "DBEFEA":return "3B332F";
    case "CBDDD7":return "65788A";
    case "123F39":return "F7FAFE";
    case "173730":return "101B25";
    case "244B42":case "254B41":return "314453";
    case "FFFFFF":return "172636";
    case "FCFDF9":case "F4F6F2":case "EFF1EC":return "14212C";
    case "F7F9F6":case "F5F8F4":case "EDF5EF":case "F2F3EC":return "253746";
    case "E5F1EB":return "374C5D";
    case "F4F7F3":return "293A49";
    case "EFF1EB":return "30414E";
    case "DDE3D9":case "DDE2DD":case "D8E0D6":return "394D5D";
    case "CCD4CA":case "CBD9D1":case "D7E1D8":return "566A7A";
    case "ADBDB5":case "39574F":return "B6CAD9";
    case "225446":case "254A42":case "205749":return "FFD09A";
    case "18594C":return "B04410";
    case "1D6754":return "CB591E";
    case "619182":case "FFCB7B":case "FFC673":case "CD873F":return "FF893E";
    case "FFD28D":case "FFE2AB":return "FFB472";
    case "FBE7D6":case "FDE7D0":case "FDE8CF":return "503324";
    case "D9EADF":case "DFEFE9":return "23454D";
    case "2D7357":case "18654D":case "1B654B":case "206449":case "1A674C":return "9CDBE2";
    case "A0451C":case "AB471C":case "AB491F":case "AD4D24":case "BA4D20":case "954B20":case "965424":case "904310":case "906125":case "77513B":case "806957":return "FFAE71";
    case "BFDBD1":case "BDD3C6":case "C6D7CC":case "C6DED0":return "CADAE7";
   }
   return key[0]>='5'&&key[0]<='7'?"B6C9D8":"F4F6F9";
 }
 static string Day(string key){
   switch(key){
    case "F2F3ED":return "F6F6EF";
    case "18594C":return "006D63";
    case "1D6754":return "08766A";
    case "1E3834":return "123A36";
    case "619182":return "078779";
    case "597469":case "60736D":return "4C6962";
    case "DDE3D9":return "D7E4DE";
   }
   return key;
 }
 static SolidColorBrush Paint(string value)=>new SolidColorBrush((Color)ColorConverter.ConvertFromString("#"+value));
 static Color Shade(string key)=>(Color)ColorConverter.ConvertFromString("#"+(front?Night(key):Day(key)));
 static SolidColorBrush B(string key){
   if(!swatch.TryGetValue(key,out var brush))swatch[key]=brush=new SolidColorBrush(Shade(key));
   return brush;
 }
 void SetPalette(bool dark){
   front=dark;
   foreach(var pair in swatch)pair.Value.Color=Shade(pair.Key);
   foreach(var key in "173730 18594C 1D6754 1E3834 23473F 244B42 39574F 597469 60736D 619182 ADBDB5 BDD3C6 C6D7CC C6DED0 CCD4CA D8E0D6 DDE2DD DDE3D9 E5F1EB EFF1EB F2F3ED F4F6F2 F4F7F3 F7F9F6 FCFDF9 FFC673 FFCB7B FFD28D FFFDF3 FFFFFF".Split(' '))
     w.Resources["ink"+key]=new SolidColorBrush(Shade(key));
   w.Resources["curve"]=new CornerRadius(dark?1:14);
   w.Resources["soft"]=new CornerRadius(dark?1:8);
   w.Resources["tileRadius"]=new CornerRadius(dark?2:19);
   w.Resources["rail"]=Paint(dark?"CC0C1721":"FFFFFEFA");
   w.Resources["surface"]=Paint(dark?"E1162532":"FFFFFF");
   w.Resources["rule"]=Paint(dark?"485D7281":"DDE6E0");
   w.Resources["accent"]=Paint(dark?"FF903A":"00786C");
   w.Resources["tileShadow"]=dark?Brushes.Transparent:Paint("FFFFFF");
   El<Grid>("Sky").Visibility=dark?Visibility.Visible:Visibility.Collapsed;
   El<Border>("Landscape").Background=Scenery.Photo(true);
   El<Border>("SkyShade").Background=Scenery.Fade(true,"33081420","02081520","99061320","D9091420","EE08111C");
   El<Border>("HorizonShade").Background=Scenery.Fade(false,"BE08111D","66081220","00091014","1009111E");
   if(pages!=null){
    DrawNav();
    if(page==HomePage)RenderHome();
   }
 }
 Button webButton;
 TextBlock lookHint;
 Button[] looks=new Button[2];
 void ThemeIndicator(){
   lookHint.Text="当前主题    /    "+(front?"战地 1 · 西线暮色":"现代 · 雪岭晨光");
   for(int i=0;i<looks.Length;i++){
     looks[i].BorderThickness=new Thickness(i==(front?1:0)?3:1);
     looks[i].BorderBrush=B(i==(front?1:0)?"CD873F":"CBD9D1");
   }
 }
 void MakeAppearance(){
   var body=GridOf("*,18,365","A");body.Margin=new Thickness(26,20,26,18);
   var left=new StackPanel();Add(body,Card(left,23));
   Add(left,Label("界面主题",21,"173A32",true));lookHint=Para("");Add(left,lookHint,0,0,6);
   for(int i=0;i<2;i++){
     bool night=i==1;
     var b=looks[i]=ActionBtn("",()=>{
       if(front==night)return;
       bool prior=settings.Front;settings.Front=night;
       try{settings.Save();}catch{settings.Front=prior;throw;}
       SetPalette(night);ThemeIndicator();Animate(lookHint);Play(true);
     });
     var thumb=new Grid{ClipToBounds=true};
     thumb.Children.Add(new Border{CornerRadius=new CornerRadius(6),Background=Scenery.Photo(night,true)});
     thumb.Children.Add(new Border{CornerRadius=new CornerRadius(6),Background=night?
       Scenery.Fade(false,"E50A1826","60091624","00091624"):Scenery.Fade(false,"FDF9F6E4","91FAF6E4","00F8F5EF")});
     var name=new StackPanel{Margin=new Thickness(24,0,0,0),VerticalAlignment=VerticalAlignment.Center};
     name.Children.Add(new TextBlock{Text=night?"02     /     WESTERN FRONT":"01     /     FIRST LIGHT",FontFamily=new FontFamily("Segoe UI"),FontSize=12,FontWeight=FontWeights.SemiBold,Foreground=Paint(night?"FFAF65":"0B695F")});
     name.Children.Add(new TextBlock{Text=night?"战地 1  ·  西线暮色":"现代  ·  雪岭晨光",FontWeight=FontWeights.SemiBold,FontSize=23,Margin=new Thickness(0,6,0,0),Foreground=Paint(night?"FFFFFF":"163C36")});
     thumb.Children.Add(name);
     b.Content=thumb;b.Padding=new Thickness(0);b.Height=120;
     b.HorizontalContentAlignment=HorizontalAlignment.Stretch;b.VerticalContentAlignment=VerticalAlignment.Stretch;
     Add(left,b,0,0,15);
   }
   Add(left,Para("点击预览图立即切换。已选模组、方案顺序和未保存的编辑都会保留。",13),0,0,17);
   var side=new StackPanel();Add(body,Card(side,21),0,2);
   Add(side,Label("B 站账号与查新",19,"173A32",true));
   Add(side,Para("使用独立的 B 站官网窗口扫码登录。登录由网页处理，不需要粘贴 Cookie。",13),0,0,10);
   biliSession=Para("打开 B 站网页后自动识别登录状态，未登录时查新可能不完整。",13,"965424");
   Add(side,biliSession,0,0,8);
   var login=ActionBtn("打开 B 站登录窗口   ↗",()=>Browse("login"),true);
   Add(side,login,0,0,14);
   var line=GridOf("*,8,*","A");Add(side,line,0,0,9);
   Add(line,ActionBtn("搜索视频",()=>Browse("search")));
   Add(line,ActionBtn("核查两位作者",()=>Browse("authors")),0,2);
   var check=new CheckBox{IsChecked=settings.WebCheck};var row=Horizontal();
   row.Children.Add(check);row.Children.Add(Label("查新时打开 B 站网页核查作者",13,"27463F",true));
   check.Click+=(s,e)=>{
      settings.WebCheck=check.IsChecked==true;
      try{settings.Save();lookup.IsEnabled=!settings.WebCheck;}catch(Exception ex){settings.WebCheck=!settings.WebCheck;check.IsChecked=settings.WebCheck;Error(ex);}
   };
   Add(side,row,0,0,12);
   Add(side,Para("开启后先核查两位作者，再搜索视频。网页窗口可单独操作，暂停匿名接口及按包名补查。点击「带回结果」合并到列表。",13),0,0,3);
   Add(side,Label("登录与隐私",15,"27463F",true),0,0,18);
   Add(side,Para("登录只保存在此设备的独立浏览器内。网页结果仅供本地对照。要移除登录，请在窗口中选择「清除会话」。",13),0,0,7);
   Add(side,Para("若遇到 412 请登录或按官网提示验证。查新暂停 15 分钟，已有结果可带回。访问受限不能说明已是最新版。",12,"965424"),0,0,10);
   pages[3].Children.Add(new ScrollViewer{Content=body,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
   ThemeIndicator();lookup.IsEnabled=!settings.WebCheck;
 }
 Station openStation;
 TextBlock biliSession;
 void Browse(string op,string[] authors=null){
   if(lib==null||opening){RequireLibrary();return;}
   if(openStation!=null){openStation.FocusWindow();return;}
   if(busy)return;
   var station=new Station{SelectedAuthors=authors,ShowSession=status=>{
     if(biliSession!=null)biliSession.Text="最近检测  "+DateTime.Now.ToString("HH:mm")+"  ·  "+status;
   }};
   openStation=station;
   try{
     station.Open(w,keyword.Text.Trim(),op,accepted=>{
       openStation=null;
       if(!w.IsLoaded)return;
       try{
         if(!accepted||station.Found.Count==0){
           if(op!="login"){
             catalog.Log.AddRange(station.Journal);
             catalog.Log.Add("B 站网页 · 未带回结果，作者版本未核实。");
             Message(station.Warning!=""?station.Warning:"未带回 B 站结果，不能确认作者最新版本。其他来源仍可使用。");
           }
           return;
         }
         catalog.Log.AddRange(station.Journal);
         int count=0;
         foreach(var entry in station.Found){
           if(VideoQuery.Merge(catalog.Items,entry))count++;
         }
         catalog.When=DateTime.Now.ToString("MM-dd HH:mm");catalog.Match(lib);
         if(count>0)catalog.SourceCount++;
         catalog.Log.Add("B 站网页 · 合并 "+count+" 项，仅作本地对照。");
         videoFilter.Clear();onlineTab=6;active=null;
         if(station.Found.All(VideoQuery.Broad))broadVideos.IsChecked=true;
         if(!busy){if(page==3)Page(1);else if(page==1)ShowItems();}
         Message("B 站新增 "+count+" 项。"+(station.Warning!=""?station.Warning:station.Incomplete?"部分核查未完成，请核对作者动态。":"视频线索请核对原文。"));
       }catch(Exception ex){Message("网页结果处理失败 · "+Net.Failure(ex));}
     });
   }catch(Exception ex){openStation=null;Message("B 站窗口不可用，其他来源仍可使用。");Maintenance.Log(lib,"station",ex);}
 }
}
}
