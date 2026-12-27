// FieldKit · 第一作者 GPT-6.3 Astra · 联合作者 开个玩啸（B 站）
using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Automation;
using PathShape=System.Windows.Shapes.Path;
using static System.Windows.VerticalAlignment;
namespace FieldKit {
partial class App {
 int homeChoice;
 readonly Button[] homeActions=new Button[3];
 readonly string[] homeTitles={"部署模组","启动游戏","AI Patch 控制台"};
 readonly string[] homeDescriptions={"选择 .fbmod，按顺序生成游戏资源","检查环境，进入单人离线对局","调整地图、人数和人机参数"};
 Border homeSteps;
 Button homeContinue;
 string[] homeStates;
 static PathShape DrawIcon(string shape,Brush color,bool fill=false){
   return new PathShape{Data=Geometry.Parse(shape),Fill=fill?color:null,Stroke=fill?null:color,
    StrokeThickness=1.9,StrokeLineJoin=PenLineJoin.Round,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round};
 }
 static UIElement Symbol(int index,Brush fg,Brush tint){
   var icon=new Canvas{Width=36,Height=36,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=Center};
   if(index==0){
     icon.Children.Add(DrawIcon("M2,12 L18,4 34,12 18,20 Z",tint,true));
     icon.Children.Add(DrawIcon("M2,12 L18,4 34,12 18,20 Z M3,18 L18,26 33,18 M3,24 L18,32 33,24",fg));
   }else if(index==1){
     icon.Children.Add(DrawIcon("M18,2.5 A15.5,15.5 0 1 1 17.99,2.5 Z",tint,true));
     icon.Children.Add(DrawIcon("M18,2.5 A15.5,15.5 0 1 1 17.99,2.5 Z",fg));
     icon.Children.Add(DrawIcon("M14,10 L26,18 14,26 Z",fg,true));
   }else{
     icon.Children.Add(DrawIcon("M3,7 H9 M16,7 H33 M3,18 H20 M27,18 H33 M3,29 H11 M18,29 H33",fg));
     foreach(var pt in new[]{new Point(12.5,7),new Point(23.5,18),new Point(14.5,29)}){
       var dot=new System.Windows.Shapes.Ellipse{Width=7,Height=7,Stroke=fg,StrokeThickness=1.8,Fill=tint};
       Canvas.SetLeft(dot,pt.X-3.5);Canvas.SetTop(dot,pt.Y-3.5);icon.Children.Add(dot);
     }
   }
   return icon;
 }
 static TextBlock Caps(string txt,Brush color,int size=12){
   return new TextBlock{Text=txt,FontSize=size,FontFamily=new FontFamily("Segoe UI"),FontWeight=FontWeights.SemiBold,
     VerticalAlignment=Center,Foreground=color,TextTrimming=TextTrimming.CharacterEllipsis};
 }
 void RenderHome(){
   var host=pages[HomePage];host.Children.Clear();
   bool ready=lib!=null&&!opening;
   int count=ready?lib.Active.Count():0;
   string wait=opening?"正在读取模组库":"先定位游戏";
   homeStates=new[]{
     ready?(lib.Mods.Count==0?"还没有导入模组":count==0?"库中 "+lib.Mods.Count+" 个模组 · 尚未勾选":
       "已勾选 "+count+" 个  ·  "+lib.Built()):wait,
     !ready?wait:lastPlan==null?"进入后检查单人环境":lastPlan.CanStart?(lastPlan.Ready?"上次检查可启动":"还需部署单人环境"):"上次检查还缺少条件",
     !ready?wait:lastPlan==null?"进入后查找控制台":lastPlan.Source!=null?"上次已核验配套文件":lastPlan.Available?"有配套下载":"还需指定原包"};
   var body=new Grid{Margin=new Thickness(28,front?12:20,28,19)};
   foreach(double v in new[]{2.75,-47,2.47,-17,2.28})
     body.RowDefinitions.Add(new RowDefinition{Height=new GridLength(Math.Abs(v),v<0?GridUnitType.Pixel:GridUnitType.Star)});
   Add(host,body);
   var photo=new Border{CornerRadius=new CornerRadius(front?1:20),Background=front?Brushes.Transparent:Scenery.Photo(false)};
   if(!front){
     photo.Child=new Border{CornerRadius=photo.CornerRadius,BorderThickness=new Thickness(1),BorderBrush=Paint("78D2DCCF"),
      Background=Scenery.Fade(false,"FFF7F3E4","EBF8F3E5","6AF6F2DE","04F6F2DE","00F6F2DE")};
   }
   Add(body,photo);
   var headline=new StackPanel{VerticalAlignment=Center,HorizontalAlignment=HorizontalAlignment.Left,
     Margin=new Thickness(front?6:31,0,0,0),MaxWidth=690};
   var kicker=Horizontal();var accent=Paint(front?"FFAB62":"006C5D");
   kicker.Children.Add(new Border{Width=26,Height=3,Background=accent,Margin=new Thickness(0,1,10,0)});
   kicker.Children.Add(Caps("BATTLEFIELD  1     /     OFFLINE",accent,13));Add(headline,kicker);
   var heading=Label("战地 1 离线模组管理器",front?39:36,"123F39",true);
   heading.FontWeight=front?FontWeights.Normal:FontWeights.Bold;Add(headline,heading,0,0,7);
   string lead=opening?"正在打开本机模组库…":!ready?"首次使用？先选一项，下方会带你完成配置。":
     "当前方案   "+lib.Current+"     /     本地 "+lib.Mods.Count+" 个模组     /     已勾选 "+count+" 个";
   reading=Label(lead,14,"23473F");reading.Foreground=Paint(front?"EDF4FA":"254D43");
   reading.MaxWidth=600;reading.ToolTip=lead;Add(headline,reading,0,0,10);Add(body,headline);
   var intro=GridOf("A,*");Add(body,intro,1);
   Add(intro,Label("选择要做的事",17,"123F39",true));
   var sub=Label("先看步骤，确认后再操作",13,"577166");
   sub.Margin=new Thickness(14,1,0,0);Add(intro,sub,0,1);
   var tasks=GridOf("*,16,*,16,*");Add(body,tasks,2);
   for(int i=0;i<3;i++){
     int picked=i;
     var btn=homeActions[i]=ActionBtn("",()=>PickHome(picked,true));
     btn.Style=(Style)w.FindResource("Tile");btn.ClearValue(Control.PaddingProperty);
     btn.VerticalAlignment=VerticalAlignment.Stretch;
     AutomationProperties.SetName(btn,homeTitles[i]+"，查看步骤和状态");
     btn.ToolTip=homeDescriptions[i]+"。点这里仅显示操作步骤。";
     Add(tasks,btn,0,i*2);
   }
   homeSteps=Card(null,0);Add(body,homeSteps,4);
   PickHome(homeChoice,false);
 }
 void PaintHomeAction(int index){
   bool selected=homeChoice==index;
   var b=homeActions[index];
   Brush ink=Paint(front?"FFFFFF":selected?"FFFFFF":"113A34");
   Brush muted=Paint(front?"DBE7EE":selected?"E0F7F1":"4D6862");
   Brush accent=Paint(front?(selected?"FF9C45":"F8FCFF"):(selected?"B9F8E1":"007768"));
   b.Background=front?Paint(selected?"E620303D":"B313232F"):selected?
      Scenery.Fade(false,"00695F","087666"):Paint("FFFEFC");
   b.BorderBrush=Paint(front?(selected?"FF993D":"66899AAA"):(selected?"006A60":"DDE6E1"));
   var inner=GridOf("*","*,A,A");inner.Margin=new Thickness(23,13,23,18);
   var top=GridOf("A,*,A");Add(inner,top);
   Add(top,(FrameworkElement)Symbol(index,accent,Paint(front?"46788896":selected?"3440B498":"D6F2E9")));
   var arrow=new Border{Width=31,Height=31,CornerRadius=new CornerRadius(front?1:16),VerticalAlignment=Center,
     Background=Paint(front?(selected?"FF922F":"2CFFFFFF"):(selected?"26FFFFFF":"EBF4F0"))};
   var mark=DrawIcon(selected?"M1,4 L7,10 13,4":"M2,7 H14 M8,1 L14,7 8,13",
     selected&&front?Paint("1D252C"):accent);
   mark.HorizontalAlignment=HorizontalAlignment.Center;mark.VerticalAlignment=Center;
   arrow.Child=mark;Add(top,arrow,0,2);
   var label=Label(homeTitles[index],22,"123F39",true);label.Foreground=ink;
   label.FontWeight=front?FontWeights.Medium:FontWeights.Bold;
   Add(inner,label,1,0,5);
   var detail=Label(homeDescriptions[index],14);detail.Foreground=muted;Add(inner,detail,2,0,5);
   b.Content=inner;
   AutomationProperties.SetHelpText(b,(selected?"当前已展开。":"")+homeStates[index]);
 }
 void PickHome(int choice,bool animate){
   homeChoice=choice;
   for(int i=0;i<3;i++)PaintHomeAction(i);
   bool ready=lib!=null&&!opening;
   string[] instructions;
   string title=homeTitles[choice],status=homeStates[choice],action,effect;
   if(!ready){
     instructions=new[]{"选从零开始，或沿用 Frosty 原方案。","选择游戏里的 bf1.exe，核对模组目录。",
       new[]{"配置好后选模组，核对顺序再部署。","回到首页检查启动条件，选择是否带模组。","配置好后核对原包，再打开作者控制台。"}[choice]};
     title=opening?"正在读取":"先配置游戏";action="打开配置向导";effect="配置时不会部署或开游戏";
     if(!opening)status=new[]{"部署要用 Frosty 组件，可按提示获取。","开局还需要配套的 MSK 和 AI Patch。","设置人机参数无需订阅或 AI 密钥。"}[choice];
   }else if(choice==0&&lib.OriginalFrosty){
     instructions=new[]{"核对原方案的勾选、顺序和文件数量。","先点「保存到副本」，保留原配置。","确认要用的模组，再点「一键部署」。"};
     action="核对原方案";effect="副本仍共用原来的模组文件";
   }else if(choice==0){
     instructions=new[]{"把 .fbmod 拖进列表，勾选想用的模组。","调整顺序，看看有没有冲突或缺文件。","点「一键部署」，核对清单后确认。"};
     action="去选择模组";effect="部署只生成资源，不开游戏";
   }else if(choice==1){
     instructions=new[]{"核对 MSK 和 AI Patch，缺少时按提示补齐。","选择加载当前模组，或使用原版游戏资源。","读完确认框，再启动单人离线对局。"};
     action="检查启动条件";effect="下一页先检查，不会直接开局";
   }else{
     instructions=new[]{"查找配套控制台，或选择作者提供的原始 ZIP。","核对版本和来源，确认后打开 AI Patch。","在控制台里选地图、调整人数并保存参数。"};
     action="查看控制台";effect="设置人机无需开通 AI 服务";
   }
   var area=GridOf("*,1,*,A");area.ColumnDefinitions[0].Width=new GridLength(1.03,GridUnitType.Star);
   area.ColumnDefinitions[2].Width=new GridLength(1.95,GridUnitType.Star);
   area.Margin=new Thickness(23,10,25,10);
   var left=new StackPanel{VerticalAlignment=Center,Margin=new Thickness(0,0,12,0)};
   var titleRow=Horizontal();
   titleRow.Children.Add(new Border{Background=B("0B695F"),Width=3,Height=18,CornerRadius=new CornerRadius(1),Margin=new Thickness(0,0,9,0)});
   titleRow.Children.Add(Label(title,18,"123F39",true));Add(left,titleRow);
   Add(left,Para(status,13,"567269"),0,0,7);
   if(!string.IsNullOrEmpty(startNote)){
     var note=Para(startNote,12,"965424");note.MaxHeight=38;note.ToolTip=startNote;Add(left,note,0,0,4);
   }
   Add(area,left);Add(area,new Border{Width=1,Background=B("DDE3D9"),Margin=new Thickness(0,12,0,12)},0,1);
   var steps=new StackPanel{VerticalAlignment=Center,Margin=new Thickness(22,0,14,0)};
   for(int i=0;i<3;i++){
     var row=GridOf("31,*","A");row.Margin=new Thickness(0,4,0,4);
     var n=Caps((i+1).ToString("00"),B("0B695F"),13);Add(row,n);
     Add(row,Para(instructions[i],14,"23473F"),0,1);steps.Children.Add(row);
   }
   Add(area,steps,0,2);
   var next=new StackPanel{VerticalAlignment=Center,Width=215};
   homeContinue=ActionBtn(action+"    →",ContinueHome,true);homeContinue.FontSize=15;homeContinue.Height=44;
   homeContinue.IsEnabled=!opening;
   Add(next,homeContinue);
   var hint=Label(effect,12,"567269");hint.HorizontalAlignment=HorizontalAlignment.Center;
   Add(next,hint,0,0,8);Add(area,next,0,3);
   homeSteps.Child=area;if(animate)Animate(area);
 }
 void ContinueHome(){
   if(busy||deploying||!RequireLibrary())return;
   NavigateTo(homeChoice==0?0:homeChoice==1?4:PatchPage);
 }
}
}
