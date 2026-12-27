// FieldKit · 第一作者　GPT-6.3 Astra    联合作者　开个玩啸（B 站）
using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Diagnostics;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Dict=System.Collections.Generic.Dictionary<string,object>;

namespace FieldKit {
class Mod {
 public string File,Name,Title="",Author="",Version="",Desc="",Issue="",Category="装备";
 public int Build,Format; public long Size; public string Digest="";
 public bool On,Listed,NeedsLocalization;
 public Dictionary<string,string> Assets=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
 public Dictionary<Mod,List<string>> Overlaps=new Dictionary<Mod,List<string>>();
 public string OverlapInfo => string.Join("\n",Overlaps.Select(x=>x.Key.Name+"   ·   "+x.Value.Count+" 项"));
 public string DisplaySize=>Size<1048576 ? (Size/1024.0).ToString("0.#")+" KB":(Size/1048576.0).ToString("0.##")+" MB";
 static string Str(BinaryReader r) {
   var bytes=new List<byte>(); byte v;
   while((v=r.ReadByte())!=0){ if(bytes.Count>262144)throw new InvalidDataException();bytes.Add(v);}
   try{return new UTF8Encoding(false,true).GetString(bytes.ToArray());}
   catch(DecoderFallbackException){return Encoding.GetEncoding(54936).GetString(bytes.ToArray());}
 }
 static int Count(BinaryReader r,int limit) {
   int n=r.ReadInt32(); if(n<0||n>limit)throw new InvalidDataException();return n;
 }
 public Mod(string file){
   File=Path.GetFileName(file);Name=Path.GetFileNameWithoutExtension(File);
   string[] codes={"All_Sidearms","Assault_Primaries","Medic_Primaries","Support_Primaries"};
   string[] labels={"全副武器","突击兵主武器","医疗兵主武器","支援兵主武器"};
   for(int i=0;i<codes.Length;i++)if(File.StartsWith("BF1_"+codes[i]+"_Rebalance_"))Name=labels[i]+" · 再平衡";
   if(Name.Contains("再平衡")||Name.Contains("加强"))Category="武器";
   if(Name.Contains("贴图")||Name.Contains("屏幕")||Name.Contains("缩放")||Name.Contains("机瞄"))Category="视觉";
   if(Name.Contains("载具"))Category="载具";
 }
 public static Mod Read(string file)=>ReadCore(file,null);
 internal static Mod ReadCore(string file,ModAudit audit){
   var m=new Mod(file);
   try{
    if(audit!=null)Probe.Attributes(file);
    Store.Regular(file);
    using(var fs=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read))
    using(var r=new BinaryReader(fs)){
     m.Size=fs.Length;
     if(Encoding.ASCII.GetString(r.ReadBytes(8))!="FROSTY\0\u0001")
       throw new InvalidDataException("未识别 FROSTY 包头。请检查文件是否完整，分卷 .archive 旧格式暂不支持。");
     m.Format=r.ReadInt32();
     if(m.Format!=4&&m.Format!=5)
       throw new InvalidDataException("仅支持 BF1 Frosty v4 或 v5 单文件包。请勿修改版本字节。");
     long offset=r.ReadInt64();
     if(offset<25||offset>fs.Length||offset>256*1024*1024)throw new InvalidDataException("索引范围异常");
     int blobs=Count(r,250000);
     if(offset+16L*blobs>fs.Length)throw new InvalidDataException("数据索引不完整");
     int len=r.ReadByte();if(!Store.Same(Encoding.ASCII.GetString(r.ReadBytes(len)),"bf1"))throw new InvalidDataException("仅支持 BF1 模组");
     m.Build=r.ReadInt32();m.Title=Str(r);m.Author=Str(r);Str(r);m.Version=Str(r);m.Desc=Str(r);
     // The Link field first appears in v5. In v4 the count immediately follows Description.
     if(m.Format==5)Str(r);
     int total=Count(r,250000);
     // FrostyMod always accesses the icon and four screenshot slots.
     if(total<5||fs.Position>offset)throw new InvalidDataException("缺少图标或截图资源槽，请检查包头与资源表。");
     for(int i=0;i<total;i++){
       if(audit!=null&&(i&255)==0)audit.Token.ThrowIfCancellationRequested();
       int kind=r.ReadByte(),index=r.ReadInt32();
       if(kind>4||index < -1||index>=blobs)throw new InvalidDataException("不支持的资源索引");
       if(i<5&&kind!=0)throw new InvalidDataException("预览资源槽与包头不匹配。");
       string name=Str(r),hash="";
       byte flags=0;uint handler=0;
       if(index!=-1){
         var digest=r.ReadBytes(20);
         if(audit==null)hash=BitConverter.ToString(digest);
         r.ReadInt64();flags=r.ReadByte();handler=r.ReadUInt32();Str(r);
       }
       if(kind==1&&handler==LocalizationPin.Handler)m.NeedsLocalization=true;
       audit?.Resource(i,kind,index,name,flags,handler);
       int n=Count(r,1000000);fs.Position+=4L*n;
       if(kind==2){fs.Position+=12;int n2=Count(r,16777216);fs.Position+=n2;}
       if(kind==3)fs.Position+=24;
       if(kind==4){Str(r);fs.Position+=4;}
       if(kind!=0&&hash!=""&&name.Length>0)m.Assets[name]=hash;
       if(fs.Position>offset)throw new InvalidDataException("资源表越界");
     }
     if(fs.Position!=offset)throw new InvalidDataException("未知资源表");
     long payload=fs.Length-offset-16L*blobs;
     for(int i=0;i<blobs;i++){
       if(audit!=null&&(i&255)==0)audit.Token.ThrowIfCancellationRequested();
       long start=r.ReadInt64(),size=r.ReadInt64();
       if(start<0||size<0||size>int.MaxValue||start>payload||size>payload-start)throw new InvalidDataException("资源数据截断或大小超出读取范围。");
       audit?.Blob(i,fs.Length-payload+start,(int)size);
     }
     if(audit==null){fs.Position=0;m.Digest=Store.Fingerprint(fs);}
     else {audit.Previews(r,blobs);audit.Compare(fs);}
    }
   }catch(OperationCanceledException){throw;}
   catch(Exception e){
     audit?.Failed(e);
     string reason=e is EndOfStreamException?"文件不完整或元数据被截断。":e.Message;
     m.Issue="未解析 · "+(m.Format>0?"Frosty v"+m.Format+" · ":"")+reason;
     m.Assets.Clear();
   }
   return m;
 }
 internal static void ValidateSelection(IEnumerable<Mod> selected,string operation="部署"){
   var invalid=selected.Where(x=>x.Issue!=""||x.Digest=="").ToList();
   if(invalid.Count==0)return;
   var lines=invalid.Take(6).Select(x=>x.File+"  ·  "+(x.Issue!=""?x.Issue:"缺少文件校验结果，请刷新。"));
   throw new IOException("有 "+invalid.Count+" 个模组未通过检查，本次未"+operation+"。原有部署保留。\n"+
     string.Join("\n",lines)+(invalid.Count>6?"\n其余请在「待检查」中查看。":"")+
     "\n可先取消勾选这些包后重试，无需删除文件或修改包头。");
 }
}
partial class Store {
 public string Game,Config,Backup,Current,Selected,Original,Stamp;
 public bool Fixture;
 public List<Mod> Mods=new List<Mod>();
 public bool Independent=>Same(Path.GetFileName(Config),"standalone.json");
 // If only Frosty's original manager_config.json is present, keep it read-only.
 internal bool OriginalFrosty=>Same(Config,FirstRun.Legacy);
 internal void NeedCopy(){
   if(OriginalFrosty)throw new IOException("Frosty 原方案只读。先到「本地模组」点「保存到副本」，再管理文件。");
 }
 internal string LinkedDir;
 public string Dir=>LinkedDir??(Independent?Path.Combine(Game,"MOD","FieldKit","Mods"):Path.Combine(Game,"FrostyModManager","Mods","bf1"));
 public Dict Packs;
 static JavaScriptSerializer Js()=>new JavaScriptSerializer(){MaxJsonLength=8000000};
 public static string Fingerprint(Stream input){
   using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(input)).Replace("-","");
 }
 public static string NormalizeGame(string path){
   if(string.IsNullOrWhiteSpace(path)||!Path.IsPathRooted(path))throw new IOException("游戏路径无效。");
   string full=Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar);
   return Same(Path.GetFileName(full),"bf1.exe")?Path.GetDirectoryName(full):full;
 }
 public static string Sha(string file){
   using(var s=System.IO.File.OpenRead(file))using(var h=SHA256.Create())
     return BitConverter.ToString(h.ComputeHash(s)).Replace("-","");
 }
 public static void Regular(string path){
   if(Path.GetFullPath(path).StartsWith(@"\\"))throw new IOException("只支持本机目录。");
   for(string p=Path.GetFullPath(path);!string.IsNullOrEmpty(p);p=Path.GetDirectoryName(p)){
     if((System.IO.File.Exists(p)||Directory.Exists(p)) && (System.IO.File.GetAttributes(p)&FileAttributes.ReparsePoint)!=0)
       throw new IOException("为保护原文件，请选择非链接路径。");
   }
 }
 public static bool Same(string a,string b)=>string.Equals(a,b,StringComparison.OrdinalIgnoreCase);
 static Dict GetGame(Dict doc)=>(Dict)((Dict)doc["Games"])["bf1"];
 public Store(string test=null){
   string local=UserData.Local;
   Config=Path.GetFullPath(test??LibraryHub.Live.Active());
   Fixture=test!=null;
   Backup=Path.Combine(test==null?local:Path.GetDirectoryName(Config),"FieldKit","Backups");
 }
 public static bool ValidName(string s)=>!string.IsNullOrWhiteSpace(s)&&s.Length<=80&&s==s.Trim()&&!s.EndsWith(".")&&
   s.IndexOfAny(Path.GetInvalidFileNameChars())<0 && !Regex.IsMatch(s,@"^(con|prn|aux|nul|com\d|lpt\d)(\.|$)",RegexOptions.IgnoreCase);
 public void Open(string choose=null,Action<int,int> progress=null){
   if(!File.Exists(Config))throw new IOException("未找到方案，请重新定位战地 1。");
   Regular(Config);
   string stamp=Sha(Config);
   var bf=GetGame(Js().Deserialize<Dict>(File.ReadAllText(Config)));
   var opts=(Dict)bf["Options"];
   Selected=opts.ContainsKey("SelectedPack")?(string)opts["SelectedPack"]:null;
   Game=NormalizeGame((string)bf["GamePath"]);
   Regular(Game);
   object custom;
   LinkedDir=null;
   if(Independent&&bf.TryGetValue("FieldKitModDir",out custom)){
     LibraryHub.LocalOnly((string)custom);LinkedDir=Path.GetFullPath((string)custom);
   }
   if(!Fixture && !File.Exists(Path.Combine(Game,"bf1.exe")))throw new IOException("战地 1 路径无效，请重新定位。");
   if(!Directory.Exists(Dir))throw new IOException("未找到模组目录 "+Dir);
   Regular(Dir);
   Packs=(Dict)bf["Packs"];
   Current=choose??Selected;
   if(Current==null||!Packs.ContainsKey(Current)) Current=Packs.Keys.FirstOrDefault();
   if(Current==null||!ValidName(Current))throw new IOException("没有可用的 方案。");
   Stamp=stamp;
   Parse((string)Packs[Current],progress);Original=Spec();
 }
 void Parse(string value,Action<int,int> progress=null){
   var list=new List<Mod>();
   var all=Directory.EnumerateFiles(Dir,"*.fbmod").Where(x=>Same(Path.GetExtension(x),".fbmod")).ToDictionary(x=>Path.GetFileName(x),StringComparer.OrdinalIgnoreCase);
   int total=all.Count,read=0;
   Mod ReadOne(string file){progress?.Invoke(++read,total);return Mod.Read(file);}
   var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
   foreach(string entry in (value??"").Split(new[]{'|'},StringSplitOptions.RemoveEmptyEntries)){
      int i=entry.LastIndexOf(':');bool on=false;
      if(i<=0||!bool.TryParse(entry.Substring(i+1),out on))throw new IOException("存在无法识别的方案格式，为防止丢失内容已停止编辑。");
      string name=entry.Substring(0,i);
      if(!ValidFile(name)||!seen.Add(name))throw new IOException("方案中存在嵌套路径或重复条目，请先核对原配置。");
      Mod m=all.ContainsKey(name)?ReadOne(all[name]):new Mod(name){Issue="文件缺失或集合包"};
      m.Listed=true;m.On=on;list.Add(m);all.Remove(name);
   }
   foreach(var p in all.Values.OrderBy(x=>x))list.Add(ReadOne(p));
   Mods=list;Compare();
 }
 public void RestorePreview(string file){
   Regular(file);
   if(!Same(Path.GetDirectoryName(Path.GetFullPath(file)),Backup)||new FileInfo(file).Length>8000000)
     throw new IOException("请选择本工具备份目录里的配置。");
   var bf=GetGame(Js().Deserialize<Dict>(File.ReadAllText(file)));
   var old=(Dict)bf["Packs"];
   if(!Same(NormalizeGame((string)bf["GamePath"]),Game.TrimEnd('\\'))||!old.ContainsKey(Current))
     throw new IOException("备份中没有这款游戏的同名方案。");
   Parse((string)old[Current]);
 }
 public string Components(){
   string ai="未知",msk="未知",pick="未读取",build="未知",fmm="未识别";
   string solo=Path.Combine(Game,"BF1BOT_Alpha_Solo");
   Func<string,string> hash=p=>{try{Regular(p);return File.Exists(p)?Sha(p):"";}catch{return "";}};
   string botHash=hash(Path.Combine(solo,"bf1bot.dll"));
   if(botHash=="")botHash=hash(Path.Combine(Game,"dinput8.dll"));
   string aiHash=hash(Path.Combine(solo,"dinput8.dll"));
   if(botHash=="BD896005008DDB8208EBB9294497E5DA8B7EDDE101DE45E9AA87D03D54635FA5")msk="Alpha v0.5.1";
   if(botHash=="B5D2334E66AA25A8F854F5CFA7F7D63EA49AA100FC20216C0E8E22DF6A035583")msk="Alpha v0.4";
   var recognized=BotKit.All.FirstOrDefault(kit=>kit.Ai==aiHash);
   if(recognized!=null)ai=recognized.Display;
   Func<string,string,string> field=(p,k)=>{try{Regular(p);if(new FileInfo(p).Length<=1048576)return Convert.ToString(Js().Deserialize<Dict>(File.ReadAllText(p))[k]);}catch{}return "未知";};
   build=field(Path.Combine(Game,"version.json"),"build");
   pick=field(Path.Combine(UserData.Local,"BF1BOT-AI-Patch","gui",".gui_state.json"),"launch_profile");
   var exe=Path.Combine(Game,"FrostyModManager","FrostyModManager.exe");
   if(File.Exists(exe))fmm=FileVersionInfo.GetVersionInfo(exe).FileVersion;
   return "游戏版本    "+build+"\nFrosty 管理器    "+fmm+"（部署无需安装）"+"\n单人 MSK    "+msk+"\n单人 AI    "+ai+
     (Independent?"\n\n独立方案    ":"\n\nFrosty 选中    ")+Selected+"\nAI 控制台记忆    "+pick+"\n当前编辑    "+Current+
     "\n\n只核对本地文件和配置。匹配版本不能证明文件安全或已在游戏中加载。\n保存编辑不会切换启动方案。";
 }
 internal static bool ValidFile(string s)=>s!=""&&s==Path.GetFileName(s)&&s.IndexOfAny(Path.GetInvalidFileNameChars())<0&&s!="."&&s!="..";
 public string Spec()=>string.Join("|",Mods.Where(m=>m.Listed||m.On).Select(m=>m.File+":"+m.On));
 public bool Dirty=>Spec()!=Original;
 public IEnumerable<Mod> Active=>Mods.Where(m=>m.On);
 public int Conflicts=>Active.Sum(m=>m.Overlaps.Count)/2;
 public void Compare(){
   var assets=new Dictionary<string,List<Mod>>(StringComparer.OrdinalIgnoreCase);
   foreach(var m in Mods)m.Overlaps.Clear();
   foreach(var m in Active)foreach(string key in m.Assets.Keys){
     if(!assets.ContainsKey(key))assets[key]=new List<Mod>();
     foreach(var old in assets[key])if(m.Assets[key]!=old.Assets[key]){
       if(!old.Overlaps.ContainsKey(m))old.Overlaps[m]=m.Overlaps[old]=new List<string>();
       old.Overlaps[m].Add(key);
     }
     assets[key].Add(m);
   }
 }
 public bool Move(Mod m,int change){
   var enabled=Active.ToList();int i=enabled.IndexOf(m),j=i+change;
   if(i<0||j<0||j>=enabled.Count)return false;
   int from=Mods.IndexOf(m),to=Mods.IndexOf(enabled[j]);
   Mods[from]=Mods[to];Mods[to]=m;return true;
 }
 public string Built(){
   if(DeployPack.Matches(this))return Dirty?"已部署 · 未保存":"已部署";
   if(Dirty)return "更改未保存";
   if(Independent||Same(Current,"FieldKit")&&File.Exists(Path.Combine(DeployPack.Target(this),".fieldkit-v1.txt")))return Directory.Exists(DeployPack.Target(this))?"需重新部署":"尚未部署";
   string p=Path.Combine(Game,"ModData",Current,"patch","mods.json");
   try{
     if(!File.Exists(p))return "尚未部署";
     var built=Js().Deserialize<List<Dict>>(File.ReadAllText(p));
     var active=Active.ToArray();
     if(built.Count!=active.Length)return "需重新部署";
     for(int i=0;i<active.Length;i++)
       if(!Same(built[i]["file_name"] as string,active[i].File)||active[i].Version!=Convert.ToString(built[i]["version"])||active[i].Issue!="")return "需重新部署";
     return "仅 Frosty 清单一致";
   }catch{return "Frosty 清单未核实";}
 }
 public void Guard(){
   if(!Fixture)foreach(string n in new[]{"bf1","bf1_no_drm","BF1OFFLINE","FrostyModManager"})
     if(Process.GetProcessesByName(n).Length>0)throw new IOException("请先关闭战地 1 和 Frosty Mod Manager，再重试。");
   if(!Fixture&&!Same(Config,LibraryHub.Live.Active()))throw new IOException("当前模组库已在其他窗口切换，请重开管理器。");
   Regular(Config);Regular(Dir);
   if(Stamp!=Sha(Config))throw new IOException("方案配置已被其他程序修改。请刷新后再操作。");
 }
 public string Save(string name,bool newOnly=false){
   NeedCopy();
   using(var gate=Writer()){
     return SaveLocked(name,newOnly);
   }
 }
 internal string CopyFrosty(string name,bool create){
   if(!OriginalFrosty||!ValidName(name)||!create&&!Same(name,Current))throw new IOException("请重新选择要复制的 Frosty 方案。");
   using(Writer())return SaveLocked(name,create,true);
 }
 internal FileStream Writer(){
   Regular(Backup);Directory.CreateDirectory(Backup);
   string path=Path.Combine(Backup,"writer.lock");Regular(path);
   try{return File.Open(path,FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);}
   catch(IOException ex){throw new IOException("另一项方案写入正在进行，请稍后重试。",ex);}
 }
 string SaveLocked(string name,bool newOnly,bool separate=false){
   if(newOnly&&Packs.Keys.Any(k=>Same(k,name)))throw new IOException("该名称已经存在，未覆盖任何方案。");
   var locks=new List<FileStream>();
   try{
     Guard();
     Mod.ValidateSelection(Active,"保存");
     foreach(var m in Active){
       string path=Path.Combine(Dir,m.File);Regular(path);
       if(m.Issue!=""||m.Digest==""||!File.Exists(path))throw new IOException("模组缺失或不可读取，请刷新后再保存。");
       var stream=File.Open(path,FileMode.Open,FileAccess.Read,FileShare.Read);locks.Add(stream);
       if(stream.Length!=m.Size||Fingerprint(stream)!=m.Digest)throw new IOException("模组内容已变化，已阻止保存。请刷新并核对 "+m.File);
     }
     if(!separate)return Commit(name);
     var hub=LibraryHub.Live;
     var source=LibraryHub.Source.Read(Config);
     if(source.Stamp!=Stamp||!Same(source.Game,Game))throw new IOException("Frosty 配置已变化，请刷新后再试。");
     source.Packs[name]=Spec();
     string id=hub.Create(Game,Dir,source,name);
     Guard();hub.Activate(id);return hub.PathFor(id);
   }finally{foreach(var file in locks)file.Dispose();}
 }
 string Commit(string name){
   Guard();
   if(!ValidName(name)||Packs.Keys.Any(k=>k!=Current&&Same(k,name))||(name!=Current&&Same(Current,name)))throw new IOException("方案名称无效或已存在。");
   Mod.ValidateSelection(Active,"保存");
   if(Active.Any(x=>!File.Exists(Path.Combine(Dir,x.File))))throw new IOException("有模组已移动或被删除，请刷新后重新核对。");
   var doc=Js().Deserialize<Dict>(File.ReadAllText(Config));
   var packs=(Dict)GetGame(doc)["Packs"];
   packs[name]=Spec();
   if(Independent)((Dict)GetGame(doc)["Options"])["SelectedPack"]=name;
   var json=Js().Serialize(doc);
   if((string)((Dict)GetGame(Js().Deserialize<Dict>(json))["Packs"])[name]!=Spec())throw new IOException("配置回读异常。");
   string file=WriteWithBackup(json);
   Open(name);return file;
 }
 string WriteWithBackup(string json){
   NeedCopy();
   Regular(Backup);Directory.CreateDirectory(Backup);
   string suffix=DateTime.Now.ToString("yyyyMMdd-HHmmss-fff")+"-"+Guid.NewGuid().ToString("N").Substring(0,5);
   string file=Path.Combine(Backup,"manager_config-"+suffix+".json");
   File.Copy(Config,file,false);
   if(Sha(file)!=Stamp)throw new IOException("备份校验失败。");
   string temp=Config+"."+suffix+".tmp";
   try{
     using(var f=new FileStream(temp,FileMode.CreateNew,FileAccess.Write))using(var w=new StreamWriter(f,new UTF8Encoding(false)))w.Write(json);
     Guard();File.Replace(temp,Config,null);
   }finally{if(File.Exists(temp))File.Delete(temp);}
   return file;
 }
 public void Import(string src,Action<string,string> plan=null,string confirmedDigest=null){
   NeedCopy();Guard();
   string n=Path.GetFileName(src),target=Path.Combine(Dir,n);
   if(!ValidFile(n)||!Same(Path.GetExtension(n),".fbmod"))throw new IOException("只接受 .fbmod 文件。");
   if(File.Exists(target))throw new IOException("已存在同名包，已跳过。");
   var mod=Mod.Read(src);
   if(mod.Issue!="")throw new IOException(mod.File+"\n"+mod.Issue);
   string hash=mod.Digest;
   if(confirmedDigest!=null&&hash!=confirmedDigest)throw new IOException("确认后文件已变化，未导入 "+n);
   foreach(var m in Mods.Where(x=>x.Size==mod.Size))if(Sha(Path.Combine(Dir,m.File))==hash)throw new IOException("相同内容已存在于 "+m.File);
   string tmp=Path.Combine(Dir,".fieldkit-"+Guid.NewGuid().ToString("N")+".tmp");
   try{File.Copy(src,tmp,false);if(Sha(tmp)!=hash)throw new IOException("复制校验失败。");Guard();plan?.Invoke(n,hash);File.Move(tmp,target);}
   finally{if(File.Exists(tmp))File.Delete(tmp);}
   Mods.Add(mod);
 }
}
}
