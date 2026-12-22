// FieldKit · 第一作者　GPT-6.3 Astra    联合作者　开个玩啸（B 站）
using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.IO;
namespace FieldKit{
class Banner:FrameworkElement {
 public bool Aircraft,Front;
 static SolidColorBrush B(string color)=>new SolidColorBrush((Color)ColorConverter.ConvertFromString("#"+color));
 static Point P(double x,double y)=>new Point(x,y);
 static void Poly(DrawingContext d,Brush fill,string shape)=>d.DrawGeometry(fill,null,Geometry.Parse(shape));
 static void Line(DrawingContext d,Brush b,double w,double x,double y,double a,double c)=>d.DrawLine(new Pen(b,w),P(x,y),P(a,c));
 static void Plane(DrawingContext d,double x,double y,double k){
   d.PushTransform(new TranslateTransform(x,y));d.PushTransform(new RotateTransform(-9));d.PushTransform(new ScaleTransform(k,k));
   var ink=B("172F2C");
   Poly(d,ink,"M-82,3 L-87,-17 Q-86,-21 -78,-18 L-64,-4 L-16,-5 L-12,-9 0,-9 4,-5 27,-6 32,-11 56,-11 Q67,-11 66,1 L62,10 42,13 9,10 -72,4 Z");
   Poly(d,ink,"M-51,-29 L-47,-33 54,-30 Q59,-26 54,-25 L-48,-25Z M-23,3 L60,0 59,5 -19,10 -25,8Z M-90,-2 L-62,-3 -58,0 -89,1Z");
   foreach(int n in new[]{-26,25,45}){
    Line(d,ink,1.9,n,-28,n+12,4);Line(d,ink,1.5,n+12,-27,n+2,4);
   }
   d.DrawEllipse(ink,null,P(70,-2),1.6,31);d.DrawEllipse(ink,null,P(69,-2),6,3);
   d.DrawEllipse(ink,null,P(34,23),6,6);d.DrawEllipse(B("D29053"),null,P(34,23),2,2);
   Line(d,ink,2,15,8,34,24);Line(d,ink,2,50,6,34,24);
   d.DrawEllipse(B("D29053"),null,P(-33,0),3.6,3.6);d.DrawEllipse(ink,null,P(-33,0),2,2);
   d.Pop();d.Pop();d.Pop();
 }
 void Western(DrawingContext d,double w,double h){
   var r=new Random(1917);
   if(Aircraft){
     d.PushTransform(new TranslateTransform(w-1200,0));
     var spark=B("E6FFB15D");
     for(int i=0;i<66;i++){
       double x=r.Next(435,1190),y=r.Next(14,160),u=r.NextDouble();
       Line(d,spark,.3+u,x,y,x+u*3,y-u*3);
     }
     d.Pop();return;
   }
   var night=new LinearGradientBrush(Color.FromRgb(15,24,34),Color.FromRgb(83,112,128),new Point(.44,0),new Point(.8,1));
   d.DrawRectangle(night,null,new Rect(0,0,w,h));
   d.PushTransform(new TranslateTransform(w-1200,0));
   var light=new RadialGradientBrush(Color.FromRgb(255,225,161),Color.FromArgb(0,251,100,32));
   light.GradientStops.Add(new GradientStop(Color.FromRgb(244,131,61),.44));
   d.DrawEllipse(light,null,P(924,113),310,156);
   for(int i=0;i<180;i++){
     var x=r.Next(310,1290);double y=r.Next(-44,92),k=r.Next(40,152);
     var fog=new RadialGradientBrush(B(i%3==0?"35111F2D":"1BC5D4D9").Color,Colors.Transparent);
     d.DrawEllipse(fog,null,P(x,y),k,k*.37);
   }
   var smoke=B("6525343E");var land=B("17222E");var ink=B("0F1820");
   Poly(d,smoke,"M400,117L557,98 670,108 731,87 760,85 791,93 806,86 860,108 985,99 1064,80 1106,97 1200,73 1200,170 400,170Z");
   for(int i=0;i<3;i++){
     d.PushTransform(new TranslateTransform(750+i*163,95-6*i));
     d.PushTransform(new ScaleTransform(.58,.58));
     Poly(d,smoke,"M-50,25L-50,-8 -34,-9 -31,-18 -25,-18 -23,-37 -22,-37 -20,-15 -8,-25 4,-13 8,-20 19,-15 29,-18 29,-10 37,-9 38,20Z");
     d.Pop();d.Pop();
   }
   for(int i=0;i<8;i++)Line(d,B("99FFEAB4"),.65,515+i*90,4+i*2,546+i*90,16+i*2);
   Poly(d,land,"M322,112L587,122 704,104 789,116 905,106 957,112 1025,106 1055,109 1133,91 1226,114 1226,170 322,170Z");
   // Original rhomboid tank, rivets, track and sponson.
   d.PushTransform(new TranslateTransform(797,102));d.PushTransform(new RotateTransform(-5));
   Poly(d,ink,"M-94,-9 L-56,-33 46,-33 103,-18 100,-4 65,21 -55,21 -93,6Z M-30,-33L-26,-41 5,-41 12,-33Z");
   Poly(d,B("39434A"),"M-87,-7L-54,-28 42,-28 95,-15 93,-7 59,14 -52,14 -86,2Z");
   Poly(d,land,"M-81,-5L-51,-25 39,-25 90,-14 56,11 -49,11Z");
   Poly(d,ink,"M-40,-18L-16,-23 21,-21 24,8 -27,8 -40,0Z M-38,-18 L-43,-12 -95,-15 -95,-9 -42,-6Z");
   Line(d,B("CA9059"),1,-55,-33,45,-33);Line(d,B("EEB77B"),1,45,-33,102,-18);
   for(int i=-49;i<59;i+=7)d.DrawEllipse(B("7E8587"),null,P(i,12),.8,.8);
   d.Pop();d.Pop();
   // Helmet, field pack, coat, rifle and bayonet silhouetted against the flare.
   d.PushTransform(new TranslateTransform(1025,4));
   Poly(d,ink,"M-22,47L-22,37 -29,34 -33,27 -36,22 -31,20 Q-27,2 -6,3 Q15,4 19,24 L24,29 17,32 13,46 21,54 36,58 39,67 49,70 53,111 37,132 -53,132 -54,99 -40,64 -30,56 -32,50Z");
   Poly(d,B("202D36"),"M-39,25Q-8,17 23,27L24,31 -17,29 -39,30Z M-19,48L-30,51 -24,57 7,58 14,49 -3,54Z M9,59L-8,126 -2,126 18,59Z M22,66L50,71 51,104 25,101Z");
   Poly(d,B("DC8A4C"),"M-29,22Q-26,5 -6,3Q-23,8 -27,21Z M-28,55L-41,65 -54,99 -38,66Z M-39,26L-22,22 -2,22Z");
   d.PushTransform(new RotateTransform(26,30,89));
   Poly(d,ink,"M26,150L25,98 15,84 18,78 25,84 27,36 29,35 29,14 31,13 31,-21 33,-24 34,14 36,14 36,38 38,41 38,150Z");
   d.Pop();d.Pop();
   for(int i=0;i<9;i++){
     double x=550+i*91,y=113+r.Next(-11,22);
     Line(d,ink,4,x,y+43,x+10,y-7);Line(d,ink,.85,x-90,y+16,x+90,y-2);
     for(int k=0;k<6;k++){double a=x+k*14,c=y+7-1.4*k;Line(d,ink,1,a-2,c-3,a+2,c+3);}
   }
   d.Pop();
   var fade=new LinearGradientBrush(Color.FromRgb(12,21,30),Color.FromArgb(0,12,21,30),new Point(.24,0),new Point(.62,0));
   d.DrawRectangle(fade,null,new Rect(0,0,w,h));
 }
 protected override void OnRender(DrawingContext d){
   double w=ActualWidth,h=ActualHeight;
   d.PushClip(new RectangleGeometry(new Rect(0,0,w,h)));
   if(Front){Western(d,w,h);d.Pop();return;}
   if(Aircraft){
    d.PushTransform(new TranslateTransform(w-1200,0));
    Plane(d,977,66,.96); Plane(d,789,48,.39);Plane(d,732,71,.25);
    d.Pop();d.Pop();return;
   }
   var sky=new LinearGradientBrush(Color.FromRgb(20,45,43),Color.FromRgb(225,166,96),new Point(.26,.5),new Point(1,.35));
   sky.GradientStops.Add(new GradientStop(Color.FromRgb(76,104,89),.37));
   d.DrawRectangle(sky,null,new Rect(0,0,w,h));
   d.PushTransform(new TranslateTransform(w-1200,0));
   d.DrawEllipse(B("FFCA7B"),null,P(983,97),76,76);
   for(int i=0;i<5;i++){
    double y=65+i*10;Line(d,B("5DFEE5B3"),1,695+i*15,y,838+i*22,y);
    Line(d,B("69FCE0AE"),1,1059-i*12,y-35,1210,y-35);
   }
   Poly(d,B("7B8064"),"M380,145L500,49 571,88 658,38 780,99 825,78 904,112 971,89 1058,109 1118,58 1200,99 1200,160 380,160Z");
   Poly(d,B("C0AD79"),"M597,80L658,38 713,65 661,52 682,70 650,58 635,69 625,66Z M1088,86L1118,58 1151,74 1117,67 1108,79 1107,73Z");
   Poly(d,B("4F6657"),"M370,95 L516,51 604,102 685,83 743,117 828,92 924,120 1014,96 1091,123 1200,65 1200,166 365,166Z");
   Poly(d,B("304D42"),"M420,156L603,93 759,138 840,111 900,120 1003,139 1200,88 1200,170 420,170Z");
   var pine=B("183732");var r=new Random(79);
   for(int i=0;i<165;i++){
      double x=390+r.Next(813),t=139-0.21*Math.Max(0,x-976)+Math.Sin(x/40)*6,k=(9+r.Next(24))*(x>1110?1.55:1);
      d.PushTransform(new TranslateTransform(x,t));
      d.PushTransform(new ScaleTransform(k/25,k/25));
      Poly(d,pine,"M0,-24L-3,-14 -1,-15 -5,-8 -3,-9 -7,-1 7,-1 3,-9 5,-8 1,-15 3,-14Z");
      d.Pop();d.Pop();
   }
   Poly(d,pine,"M390,150L410,132 Q640,145 820,137 Q891,131 950,134 Q1056,134 1200,84 L1200,180 390,180Z");
   d.Pop();
   var veil=new LinearGradientBrush(Color.FromRgb(17,43,40),Color.FromArgb(0,17,43,40),new Point(.29,0),new Point(.68,0));
   d.DrawRectangle(veil,null,new Rect(0,0,w,h));
   d.Pop();
 }
}
}
