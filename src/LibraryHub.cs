// FieldKit · 第一作者 GPT-6.3 Astra  联合作者 开个玩啸（B 站）
using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using Dict=System.Collections.Generic.Dictionary<string,object>;
namespace FieldKit {
sealed class LibraryHub {
 internal readonly string Home;
 internal string Index=>Path.Combine(Home,"active-library.txt");
 internal string Saved=>Path.Combine(Home,"Libraries");
 internal string Local=>Path.Combine(Home,"standalone.json");
 internal string Legacy=>Path.Combine(Path.GetDirectoryName(Home),"Frosty","manager_config.json");
 internal static LibraryHub Live=>new LibraryHub(Path.GetDirectoryName(FirstRun.Local));
 internal LibraryHub(string home){Home=home;}
 internal string PathFor(string id){
   if(id=="local")return Local;
   if(id=="legacy")return Legacy;
   if(!Regex.IsMatch(id??"", @"\A[a-f0-9]{32}\z"))throw new IOException("库记录无效，请重新定位。");
   return Path.Combine(Saved,id,"standalone.json");
 }
 internal string Active(){
   Store.Regular(Index);
   if(!File.Exists(Index))return File.Exists(Local)?Local:Legacy;
   if(new FileInfo(Index).Length>100)throw new IOException("库记录过长。");
   return PathFor(File.ReadAllText(Index).Trim());
 }
 internal IEnumerable<string> History(){
   if(File.Exists(Local))yield return "local";
   if(!Directory.Exists(Saved))yield break;
   Store.Regular(Saved);
   foreach(var dir in new DirectoryInfo(Saved).GetDirectories().OrderByDescending(x=>x.CreationTimeUtc)){
      if(Regex.IsMatch(dir.Name,@"\A[a-f0-9]{32}\z")&&File.Exists(PathFor(dir.Name)))yield return dir.Name;
   }
 }
 internal void Activate(string id){
   string path=PathFor(id);Store.Regular(path);
   if(!File.Exists(path))throw new IOException("方案副本不存在。");
   var active=Source.Read(path);
   LocalOnly(active.Game);FirstRun.Check(active.Game);
   Files(active.Linked??Path.Combine(active.Game,"MOD","FieldKit","Mods"));
   Store.Regular(Index);Directory.CreateDirectory(Home);
   string temp=Index+"."+Guid.NewGuid().ToString("N")+".tmp";
   File.WriteAllText(temp,id,new UTF8Encoding(false));
   if(File.Exists(Index))File.Replace(temp,Index,null);else File.Move(temp,Index);
 }
 internal static void LocalOnly(string path){
   if(String.IsNullOrEmpty(path)||!Regex.IsMatch(path,@"^[a-zA-Z]:[\\/]")||new DriveInfo(Path.GetPathRoot(path)).DriveType==DriveType.Network)
     throw new IOException("请选择本机磁盘上的目录。");
   Store.Regular(path);
 }
 internal static string FromFile(string file){
   var dir=Path.GetDirectoryName(Path.GetFullPath(file));
   return Store.Same(Path.GetExtension(file),".exe")?Path.Combine(dir,"Mods","bf1"):dir;
 }
 internal sealed class Source {
   public string Config,Game,Selected,Stamp,Linked;
   public Dictionary<string,string> Packs=new Dictionary<string,string>();
   public HashSet<string> Enabled(string name){
     return new HashSet<string>(Packs[name].Split(new[]{'|'},StringSplitOptions.RemoveEmptyEntries)
       .Where(e=>bool.Parse(e.Substring(e.LastIndexOf(':')+1))).Select(e=>e.Substring(0,e.LastIndexOf(':'))),StringComparer.OrdinalIgnoreCase);
   }
   internal static Source Read(string path){
     LocalOnly(path);
     if(!File.Exists(path)||new FileInfo(path).Length>8000000)throw new IOException("找不到配置或配置过大。");
     var s=new Source{Config=path,Stamp=Store.Sha(path)};
     var codec=new JavaScriptSerializer{MaxJsonLength=8000000};
     if(Store.Same(Path.GetFileName(path),"mods.json")){
       var rows=codec.Deserialize<List<Dict>>(File.ReadAllText(path));
       var files=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
       var entries=new List<string>();
       foreach(var row in rows){
         object val;string n=row.TryGetValue("file_name",out val)?val as string:null;
         if(String.IsNullOrEmpty(n)||!Store.ValidFile(n)||!Store.Same(Path.GetExtension(n),".fbmod")||!files.Add(n))
            throw new IOException("部署清单存在重名、集合包或不支持的文件名。");
         entries.Add(n+":True");
       }
       if(entries.Count==0)throw new IOException("这份部署清单没有模组。");
       s.Selected="已部署方案";s.Packs.Add(s.Selected,string.Join("|",entries));return s;
     }
     var doc=codec.Deserialize<Dict>(File.ReadAllText(path));
     var bf=(Dict)((Dict)doc["Games"])["bf1"];
     object value;
     if(bf.TryGetValue("GamePath",out value)&&value is string&&Regex.IsMatch((string)value,@"^[a-zA-Z]:[\\/]"))
       s.Game=Store.NormalizeGame((string)value);
     if(bf.TryGetValue("Options",out value)&&value is Dict&&((Dict)value).TryGetValue("SelectedPack",out value))s.Selected=value as string;
     if(Store.Same(Path.GetFileName(path),"standalone.json")&&bf.TryGetValue("FieldKitModDir",out value))s.Linked=value as string;
     foreach(var pair in (Dict)bf["Packs"]){
       if(!Store.ValidName(pair.Key)||!(pair.Value is string))throw new IOException("存在不兼容的方案名称或格式。");
       var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
       foreach(var e in ((string)pair.Value).Split(new[]{'|'},StringSplitOptions.RemoveEmptyEntries)){
         int i=e.LastIndexOf(':');bool on;
         if(i<1||!bool.TryParse(e.Substring(i+1),out on)||!Store.ValidFile(e.Substring(0,i))||!seen.Add(e.Substring(0,i)))
            throw new IOException("方案中有异常路径、重复条目或未知格式。");
       }
       s.Packs.Add(pair.Key,(string)pair.Value);
     }
     if(s.Packs.Count==0)throw new IOException("此配置没有 BF1 方案。");
     if(s.Selected==null||!s.Packs.ContainsKey(s.Selected))s.Selected=s.Packs.Keys.First();
     return s;
   }
 }
 internal static HashSet<string> Files(string dir){
   LocalOnly(dir);
   var files=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
   foreach(var file in Directory.EnumerateFiles(dir,"*.fbmod")){
     if(!Store.Same(Path.GetExtension(file),".fbmod"))continue;
     Store.Regular(file);
     if(!files.Add(Path.GetFileName(file)))throw new IOException("存在重复模组文件名。");
   }
   return files;
 }
 internal static List<string> Candidates(IEnumerable<string> roots){
   var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
   var found=new List<string>();
   foreach(string root in roots){
     if(string.IsNullOrWhiteSpace(root))continue;
     try{
       var dir=Path.GetFullPath(root).TrimEnd('\\');
       if(!seen.Add(dir))continue;
       LocalOnly(dir);
       if(Directory.Exists(dir)&&Directory.EnumerateFiles(dir,"*.fbmod").Any())found.Add(dir);
     }catch(Exception e)when(Locations.Skip(e)){}
   }
   return found;
 }
 internal IEnumerable<string> Paths(string game){
   foreach(string id in History()){
     Source s=null;
     try{s=Source.Read(PathFor(id));}catch{continue;}
     if(Store.Same(game,s.Game)&&s.Linked!=null)yield return s.Linked;
   }
#if FIELDKIT_TEST
   var bases=new List<string>{game,AppDomain.CurrentDomain.BaseDirectory,UserData.Desktop,Locations.Downloads()};
#else
   foreach(var p in Process.GetProcessesByName("FrostyModManager")){
     string exe=null;using(p){try{exe=p.MainModule.FileName;}catch{}}
     if(exe!=null)yield return FromFile(exe);
   }
   var bases=new List<string>{game,string.IsNullOrEmpty(game)?null:Path.GetDirectoryName(game),AppDomain.CurrentDomain.BaseDirectory,
      Path.GetDirectoryName(AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\')),
      UserData.Desktop,
      Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"Downloads"),
      Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86)};
#endif
   if(!String.IsNullOrEmpty(game))bases.Add(Path.Combine(game,"MOD"));
   foreach(var d in DriveInfo.GetDrives()){
     try{if(d.DriveType==DriveType.Fixed&&d.IsReady)bases.Add(d.Name);}catch(Exception e)when(Locations.Skip(e)){}
   }
   foreach(var b in bases.Where(x=>!String.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase)){
     yield return Path.Combine(b,"Mods","bf1");
     yield return Path.Combine(b,"FrostyModManager","Mods","bf1");
     string[] children;
     try{LocalOnly(b);children=Directory.EnumerateDirectories(b).Take(400).Where(x=>Regex.IsMatch(Path.GetFileName(x),"Frosty|寒霜",RegexOptions.IgnoreCase)).Take(20).ToArray();}
     catch(Exception e)when(Locations.Skip(e)){continue;}
     foreach(var x in children)yield return Path.Combine(x,"Mods","bf1");
   }
 }
 internal string Create(string game,string dir,Source source,string chosen){
   LocalOnly(game);FirstRun.Check(game);
   if(source!=null){
     LocalOnly(source.Config);
     if(Store.Sha(source.Config)!=source.Stamp)throw new IOException("原方案已更改，请重新读取。");
     if(chosen==null||!source.Packs.ContainsKey(chosen))throw new IOException("请选择要打开的方案。");
   }else chosen="FieldKit";
   if(source!=null&&dir==null)throw new IOException("未确认模组库。");
   if(dir==null){
     dir=Path.Combine(game,"MOD","FieldKit","Mods");
     LocalOnly(dir);Directory.CreateDirectory(dir);
   }
   var inventory=Files(dir);
   if(source!=null&&!source.Enabled(chosen).IsSubsetOf(inventory))throw new IOException("启用项未匹配完整，请核对文件夹。");
   var sets=source==null?new Dictionary<string,string>{{"FieldKit",""}}:source.Packs;
   var bf=new {GamePath=game,FieldKitModDir=dir,Options=new{SelectedPack=chosen},Packs=sets};
   string id=Guid.NewGuid().ToString("N"),file=PathFor(id);
   Store.Regular(file);Directory.CreateDirectory(Path.GetDirectoryName(file));
   using(var w=new StreamWriter(File.Open(file,FileMode.CreateNew,FileAccess.Write)))
      w.Write(new JavaScriptSerializer{MaxJsonLength=8000000}.Serialize(new {Games=new {bf1=bf}}));
   var verify=Source.Read(file);
   if(verify.Selected!=chosen||!Store.Same(verify.Linked,dir)||verify.Packs.Count!=sets.Count||
      sets.Any(k=>!verify.Packs.ContainsKey(k.Key)||verify.Packs[k.Key]!=k.Value))throw new IOException("方案核对失败。");
   return id;
 }
}
}