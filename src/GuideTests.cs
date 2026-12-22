#if FIELDKIT_TEST
using System;
using System.IO;
using System.Windows;
using System.Linq;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using System.Windows.Media.Imaging;
using System.Windows.Media;
namespace FieldKit{
sealed partial class SetupGuide{
 static void Assert(bool ok,string name){
   if(!ok)throw new Exception(name);
   Console.Error.WriteLine("PASS "+name);
 }
 static void Reject(Action op,string name){
   try{op();}catch(IOException){Assert(true,name);return;}
   throw new Exception("Expected rejection "+name);
 }
 void Capture(string file){
   win.UpdateLayout();
   var el=(FrameworkElement)win.Content;
   var bmp=new RenderTargetBitmap((int)el.ActualWidth,(int)el.ActualHeight,96,96,PixelFormats.Pbgra32);
   bmp.Render(el);
   var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(bmp));
   using(var s=new FileStream(file,FileMode.CreateNew))enc.Save(s);
 }
 internal static int Tests(string root,string sample){
   var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
   if(Directory.Exists(root))throw new IOException("new fixture required");
   Directory.CreateDirectory(root);
   var hub=new LibraryHub(Path.Combine(root,"Local","FieldKit"));
   Directory.CreateDirectory(Path.GetDirectoryName(hub.Legacy));
   var game=Path.Combine(root,"游戏 BF1");
   foreach(var rel in new[]{"bf1.exe",@"Patch\layout.toc",@"Data\layout.toc",@"Patch\initfs_Win32"}){
     string path=Path.Combine(game,rel);Directory.CreateDirectory(Path.GetDirectoryName(path));File.WriteAllText(path,"test fixture only");
   }
   FirstRun.Create(hub.Local,game);
   string before=Store.Sha(hub.Local);
   string d=Path.Combine(root,@"外部位置\寒霜 1.0.6.3\Mods\bf1");
   Directory.CreateDirectory(d);
   string[] names=Enumerable.Range(1,41).Select(i=>"示例_"+(42-i).ToString("00")+".fbmod").ToArray();
   foreach(string f in names)File.Copy(sample,Path.Combine(d,f));
   string spec=string.Join("|",names.Select((f,i)=>f+":"+(i!=7).ToString()));
   var codec=new JavaScriptSerializer();
   Action<string> config=s=>File.WriteAllText(hub.Legacy,codec.Serialize(new{Games=new{bf1=new{GamePath=Path.Combine(game,"bf1.exe"),Options=new{SelectedPack="离线人机方案"},Packs=new Dictionary<string,string>{{"空方案",""},{"离线人机方案",s}}}}}));
   config(spec);string frost=Store.Sha(hub.Legacy);
   var previous=new Store(hub.Active());previous.Open();
   Assert(previous.Active.Count()==0&&previous.Mods.Count==0,"reproduced 0/0 with an independent empty library");
   var source=LibraryHub.Source.Read(hub.Legacy);
   Assert(source.Game==game,"original bf1.exe path normalized");
   Assert(source.Packs.Keys.SequenceEqual(new[]{"空方案","离线人机方案"}),"empty profile retained");
   Assert(source.Enabled(source.Selected).Count==40,"original pack has 40 enabled");
   Assert(LibraryHub.FromFile(Path.Combine(root,@"外部位置\寒霜 1.0.6.3\FrostyModManager.exe"))==d,"manager outside game folder");
   Assert(LibraryHub.FromFile(Path.Combine(d,names[0]))==d,"select individual fbmod");
   Assert(LibraryHub.Candidates(new[]{d,d,game}).Single()==d,"deduplicated candidates");
   Assert(hub.Paths(game).Any(p=>Store.Same(p,Path.Combine(game,@"FrostyModManager\Mods\bf1"))),"game default included");
   var wizard=new SetupGuide(null,game,hub);
   Assert(wizard.mode==0&&wizard.chosen==source.Selected,"default is existing Frosty profile");
   wizard.win.ShowInTaskbar=false;wizard.win.ShowActivated=false;wizard.win.WindowStartupLocation=WindowStartupLocation.Manual;wizard.win.Left=-4000;
   Exception error=null;
   wizard.win.ContentRendered+=(sender,args)=>{
     try{
       wizard.Capture(Path.Combine(root,"step1.png"));
       wizard.mode=0;wizard.Forward();wizard.folder=d;wizard.dirs=new List<string>{d};wizard.Draw();
       wizard.Capture(Path.Combine(root,"step2.png"));
       wizard.Forward();wizard.Capture(Path.Combine(root,"step3.png"));
       Assert(wizard.page==2&&wizard.want.Count==40&&wizard.names.Count==41,"three-step UI confirmation");
       wizard.Forward();
     }catch(Exception e){error=e;wizard.win.Close();}
   };
   var done=wizard.Run();if(error!=null)throw error;
   Assert(done,"wizard accepted");
   var db=new Store(hub.Active());db.Open();
   Assert(db.Active.Count()==40&&db.Mods.Count==41&&db.Packs.Count==2&&db.Dir==d,"reopen snapshot with 40/41 and two packs");
   Assert(db.Spec()==spec&&db.Active.All(x=>x.Issue=="")&&db.Mods[7].On==false,"exact order, disabled state, readable Frosty assets");
   db.Mods[7].On=true;db.Save("新方案",true);
   Assert(Store.Sha(hub.Legacy)==frost&&Store.Sha(hub.Local)==before,"Frosty and original standalone configs unchanged");
   var again=new Store(hub.Active());again.Open();
   Assert(again.Current=="新方案"&&again.Active.Count()==41,"selected independent save survives restart");
   var alt=hub.Create(game,null,null,null);hub.Activate(alt);
   Assert(hub.History().Count()==3,"new library plus previous copies");
   hub.Activate("local");Assert(hub.Active()==hub.Local,"switch back to original");
   var only=hub.Create(game,d,null,null);var manual=new Store(hub.PathFor(only));manual.Open();
   Assert(manual.Mods.Count==41&&!manual.Active.Any(),"files only never auto-enabled");
   var manifest=Path.Combine(root,"mods.json");
   File.WriteAllText(manifest,codec.Serialize(names.Take(40).Select(n=>new{file_name=n})));
   var exported=LibraryHub.Source.Read(manifest);
   var restored=new Store(hub.PathFor(hub.Create(game,d,exported,exported.Selected)));restored.Open();
   Assert(restored.Active.Select(m=>m.File).SequenceEqual(names.Take(40)),"ordered deployment manifest");
   string moved=Path.Combine(root,"moved");Directory.Move(d,moved);
   Reject(()=>restored.Open(),"moved external folder detected");
   Reject(()=>hub.Create(game,Path.Combine(game,@"MOD\FieldKit\Mods"),source,source.Selected),"wrong folder blocked");
   config("..\\bad.fbmod:True");Reject(()=>LibraryHub.Source.Read(hub.Legacy),"traversal rejected");
   Reject(()=>hub.Create(game,moved,source,source.Selected),"stale profile rejected");
   config("x.fbmod:True|X.fbmod:False");Reject(()=>LibraryHub.Source.Read(hub.Legacy),"duplicates rejected");
   Reject(()=>hub.PathFor("../a"),"invalid library key rejected");
   Directory.Move(moved,d);config(spec);
   Assert(new Store(hub.PathFor(only)).Fixture,"standalone profile store for tests");
   var fresh=new SetupGuide(null,game,hub);fresh.mode=1;fresh.Forward();fresh.Forward();
   Assert(fresh.targetFolder==null&&fresh.page==2,"new user onboarding");
   var past=new SetupGuide(null,game,hub);past.mode=2;past.history=new DirectoryInfo(Path.GetDirectoryName(db.Config)).Name;past.Forward();past.Forward();
   Assert(past.targetPack=="新方案"&&past.targetFolder==d,"returning user onboarding");
   var basicGuide=new SetupGuide(null,game,hub);basicGuide.mode=3;basicGuide.Forward();basicGuide.folder=d;basicGuide.Forward();
   Assert(basicGuide.want.Count==0&&basicGuide.page==2,"file only onboarding");
   File.WriteAllText(Path.Combine(root,"fixture.txt"),db.Config);
   app.Shutdown();return 0;
 }
}
}
#endif