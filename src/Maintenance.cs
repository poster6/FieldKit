// FieldKit · 第一作者　GPT-6.3 Astra    联合作者　开个玩啸（B 站）
using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Windows;

namespace FieldKit {
static class Maintenance {
 internal static string LogDirectory(Store db){
   string path=Path.Combine(Path.GetDirectoryName(db.Backup),"Logs");
   Store.Regular(path);Directory.CreateDirectory(path);return path;
 }
 internal static void Log(Store db,string area,Exception error=null){
   try{
     var file=Path.Combine(LogDirectory(db),DateTime.Now.ToString("yyyy-MM-dd")+".log");Store.Regular(file);
     string type=error==null?"OK":error.GetType().Name+" "+error.HResult.ToString("X8");
     File.AppendAllText(file,DateTime.Now.ToString("HH:mm:ss")+"  "+Release.Name+"  "+area+"  "+type+Environment.NewLine,Encoding.UTF8);
   }catch{}
 }
}

// One intent per newly imported file. A crash never requires restoring the entire Frosty config.
sealed class Batch:IDisposable {
 internal class Journal {
   public string Game="",Id="",Library="",Config="";
   public Dictionary<string,string> Files=new Dictionary<string,string>();
 }
 static string RecordFor(Store db){
   var key=(db.Game+"\n"+db.Dir).ToUpperInvariant();
   using(var bytes=new MemoryStream(Encoding.UTF8.GetBytes(key)))
     return Path.Combine(db.Backup,"import-pending-"+Store.Fingerprint(bytes).Substring(0,24)+".json");
 }
 static Journal ReadJournal(string path){
   Store.Regular(path);
   if(!File.Exists(path)||new FileInfo(path).Length>1048576)throw new IOException("没有可用的安装记录。");
   var j=new JavaScriptSerializer().Deserialize<Journal>(File.ReadAllText(path));
   if(j==null||!Regex.IsMatch(j.Id??"",@"\A[a-f0-9]{32}\z")||j.Files==null||string.IsNullOrEmpty(j.Game))
     throw new IOException("无法识别安装记录，保留了原始记录和全部文件。");
   return j;
 }
 static bool SameFolder(Journal j,Store db)=>Store.Same(j.Game,db.Game)&&
   (string.IsNullOrEmpty(j.Library)?db.LinkedDir==null:Store.Same(j.Library,db.Dir));
 // Recognize older unscoped records only in their own library. A malformed
 // record blocks a write but never prevents switching back to a different library.
 static string Location(Store db){
   var legacy=Path.Combine(db.Backup,"import-pending.json");Store.Regular(legacy);
   if(File.Exists(legacy)){
     try{if(SameFolder(ReadJournal(legacy),db))return legacy;}
     catch(Exception e)when(Locations.Skip(e)||e is InvalidOperationException){return legacy;}
   }
   var path=RecordFor(db);Store.Regular(path);return path;
 }
 public static bool Pending(Store db)=>File.Exists(Location(db));
 internal static bool PendingHere(Store db){
   try{
     var p=Location(db);if(!File.Exists(p))return false;
     var j=ReadJournal(p);
     return SameFolder(j,db)&&(string.IsNullOrEmpty(j.Config)||Store.Same(j.Config,db.Config));
   }catch(Exception e)when(Locations.Skip(e)||e is InvalidOperationException){return false;}
 }
 readonly Store db;
 readonly string path;
 FileStream gate;
 Journal state;
 internal Batch(Store store,bool reopen=false){
   db=store;
   Store.Regular(db.Backup);Directory.CreateDirectory(db.Backup);
   string lockPath=Path.Combine(db.Backup,"install.lock");Store.Regular(lockPath);
   try{gate=File.Open(lockPath,FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);}
   catch(IOException e){throw new IOException("另一项安装仍在进行，请稍后重试。",e);}
   try{
     db.Guard();path=Location(db);
     if(!reopen){
       db.NeedCopy();
       if(File.Exists(path))throw new IOException("有中断的安装。请在「工具与备份」中完成检查。");
       state=new Journal{Game=db.Game,Library=db.Dir,Config=db.Config,Id=Guid.NewGuid().ToString("N")};
     }else{
       state=ReadJournal(path);
       if(!SameFolder(state,db)||!string.IsNullOrEmpty(state.Config)&&!Store.Same(state.Config,db.Config))
         throw new IOException("记录属于另一个模组库。请用配置向导切回当时的库，所有文件已保留。");
     }
   }catch{Dispose();throw;}
 }
 internal void Plan(string name,string sha){
   if(File.Exists(Path.Combine(db.Dir,name)))throw new IOException("已有同名文件，已停止安装。");
   state.Files.Add(name,sha);
   string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
   try{
     byte[] bytes=Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(state));
     using(var f=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){f.Write(bytes,0,bytes.Length);f.Flush(true);}
     if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);
   }finally{if(File.Exists(temp))File.Delete(temp);}
 }
 internal void Complete(){
   try{if(File.Exists(path))File.Delete(path);Maintenance.Log(db,"install.committed");}
   catch(Exception ex){Maintenance.Log(db,"install.journal",ex);}
 }
 internal string Recover(){
   if(!File.Exists(path))return "";
   int moved=0,used=0,changed=0;
   var folder=Store.Same(Path.GetPathRoot(db.Dir),Path.GetPathRoot(db.Game))
     ?Path.Combine(db.Game,"MOD","FieldKit下载","回滚",state.Id)
     :Path.Combine(db.Dir,"FieldKit回滚",state.Id);
   using(db.Writer()){
     db.Guard();
     var usedNames=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
     foreach(var raw in db.Packs.Values){
       if(raw==null)continue;
       if(!(raw is string))throw new IOException("方案格式异常，已停止回滚。");
       foreach(var entry in ((string)raw).Split(new[]{'|'},StringSplitOptions.RemoveEmptyEntries)){
         int colon=entry.LastIndexOf(':');
         if(colon<1)throw new IOException("方案格式异常，已停止回滚。");
         usedNames.Add(Path.GetFileName(entry.Substring(0,colon)));
       }
     }
     foreach(var pair in state.Files){
       string name=pair.Key;
       if(Path.GetFileName(name)!=name||name.IndexOfAny(Path.GetInvalidFileNameChars())>=0||
          !Store.Same(Path.GetExtension(name),".fbmod")||!Regex.IsMatch(pair.Value??"",@"^[a-fA-F0-9]{64}\z"))
          throw new IOException("安装记录包含无效条目，已停止。");
       string src=Path.Combine(db.Dir,name);Store.Regular(src);
       if(!File.Exists(src))continue;
       if(usedNames.Contains(name)){used++;continue;}
       using(var f=File.Open(src,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete)){
         if(!Store.Same(Store.Fingerprint(f),pair.Value)){changed++;continue;}
         Store.Regular(folder);Directory.CreateDirectory(folder);
         string dst=Path.Combine(folder,name);Store.Regular(dst);
         db.Guard();
         File.Move(src,dst);moved++;
       }
     }
     File.Delete(path);
   }
   Maintenance.Log(db,"install.recovered moved="+moved+" referenced="+used+" changed="+changed);
   return "已移出 "+moved+" 项，方案引用保留 "+used+" 项，文件变化保留 "+changed+" 项。"+(moved>0?"\n回滚目录  "+folder:"");
 }
 public void Dispose(){gate?.Dispose();gate=null;}
}
partial class App {
 void Recover(bool explicitCheck){
   try{
     if(!Batch.Pending(lib)){if(explicitCheck)Info("未发现本库中断的安装。");return;}
     if(!Batch.PendingHere(lib)){Info("安装记录不属于当前方案或无法识别。已保留文件，可用配置向导切换。");return;}
     if(!Confirm("检测到未完成的安装记录。检查并移出本批次新增、内容未变化且未被任何方案引用的模组？\n下载原包保留。可稍后从「工具与备份」重新检查。"))return;
     string msg;
     using(var job=new Batch(lib,true))msg=job.Recover();
     Choose(lib.Current);MessageBox.Show(w,msg,"FieldKit · 恢复结果");
   }catch(Exception ex){Maintenance.Log(lib,"startup.recovery",ex);Error(ex);}
 }
}
}
