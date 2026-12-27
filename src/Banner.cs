// FieldKit · 第一作者 GPT-6.3 Astra · 联合作者 开个玩啸（B 站）
using System;
using System.Reflection;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
namespace FieldKit {
// Original embedded panoramas. Crop at the horizon, never stretch the aircraft.
internal static class Scenery {
 static readonly BitmapImage[] cache=new BitmapImage[2];
 static BitmapImage Load(bool front){
    int index=front?1:0;
    if(cache[index]!=null)return cache[index];
    var scene=new BitmapImage();
    using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream(front?"WesternFront.png":"Alpine.png")){
      scene.BeginInit();scene.CacheOption=BitmapCacheOption.OnLoad;scene.StreamSource=stream;scene.EndInit();
    }
    scene.Freeze();return cache[index]=scene;
 }
 internal static Brush Photo(bool dark,bool panoramic=false){
   var image=Load(dark);
   ImageSource source=image;
   // A narrow preview of the Western Front needs the higher flight line.
   if(dark&&panoramic){
     var band=new CroppedBitmap(image,new Int32Rect(0,(int)(image.PixelHeight*.08),image.PixelWidth,(int)(image.PixelHeight*.54)));
     band.Freeze();source=band;
   }
   var b=new ImageBrush(source){Stretch=Stretch.UniformToFill,AlignmentX=AlignmentX.Center,AlignmentY=AlignmentY.Center};
   b.Freeze();return b;
 }
 internal static Brush Fade(bool vertical,params string[] stops){
   var g=new LinearGradientBrush{StartPoint=new Point(0,0),EndPoint=vertical?new Point(0,1):new Point(1,0)};
   for(int i=0;i<stops.Length;i++)g.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString("#"+stops[i]),i/(stops.Length-1.0)));
   g.Freeze();return g;
 }
}
}
