// FieldKit · 第一作者 GPT-6.3 Astra  联合作者 开个玩啸（B 站）
using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Collections.Generic;
using System.Windows.Media.Imaging;
namespace FieldKit {
// Use the same parser as the library, without hashing whole multi-GB files or loading assets.
sealed class ModAudit {
 internal CancellationToken Token;
 internal string LocalName,Number,Error;
 internal int Added,References,Legacy,OddGuid,Skipped,FailedImages,Blocks;
 // Frosty 1.0.6.3 registers the UITextDatabase handler for BF1's FsUITextDatabase.
 internal const string Localization="EBX 0xDECFF314";
 internal readonly int[] Counts=new int[5];
 internal readonly Dictionary<string,int> Handlers=new Dictionary<string,int>();
 readonly HashSet<int> previews=new HashSet<int>();
 readonly List<Tuple<long,int>> images=new List<Tuple<long,int>>();
 static readonly string[] kinds={"内嵌","EBX","RES","Chunk","Bundle"};
 internal int Localized;
 readonly List<string> localeCodes=new List<string>();
 int otherHandlers;
 Mod mod;
 internal bool Warning=>Error!=null||Handlers.Count>0||FailedImages>0||OddGuid>0;
 // Only the package that failed in a prior build may need a full reread.
 // Compare on the same locked stream as the index. Do not export its hash.
 string expected;
 internal bool? SameBytes;
 internal void Compare(Stream file){
   if(string.IsNullOrEmpty(expected))return;
   file.Position=0;
   using(var sha=System.Security.Cryptography.SHA256.Create()){
     var buffer=new byte[1024*1024];int n;
     while((n=file.Read(buffer,0,buffer.Length))>0){
       Token.ThrowIfCancellationRequested();
       sha.TransformBlock(buffer,0,n,buffer,0);
     }
     sha.TransformFinalBlock(buffer,0,0);
     SameBytes=Store.Same(expected,BitConverter.ToString(sha.Hash).Replace("-",""));
   }
 }
 internal static ModAudit Inspect(string path,int order,CancellationToken token,string expected=null){
   token.ThrowIfCancellationRequested();
   var a=new ModAudit{Token=token,LocalName=Path.GetFileName(path),Number=order==0?"手选包":"#"+order.ToString("00")};
   if(!Store.ValidFile(a.LocalName)||!Store.Same(Path.GetExtension(path),".fbmod")){
     a.Error="非单文件";return a;
   }
   if(Path.GetFullPath(path).StartsWith(@"\\")){a.Error="非本机路径";return a;}
   try{LibraryHub.LocalOnly(Path.GetPathRoot(Path.GetFullPath(path)));}catch(IOException){a.Error="磁盘不可用";return a;}
   a.expected=expected;a.mod=Mod.ReadCore(path,a);return a;
 }
 internal void Failed(Exception e){
   Error=e is EndOfStreamException?"数据截断":e is InvalidDataException?"包头或索引异常":Probe.FileError(e);
 }
 internal void Resource(int i,int kind,int index,string name,byte flags,uint handler){
   Counts[kind]++;
   if(i<5&&index>=0)previews.Add(index);
   if(kind<1||kind>3)return;
   if(kind==3&&!Guid.TryParse(name,out _))OddGuid++;
   if(index<0){References++;return;}
   if((flags&8)!=0)Added++;
   if(handler==0)return;
   if(kind==1&&handler==LocalizationPin.Handler){Localized++;if(localeCodes.Count<16)localeCodes.Add(LocalizationPin.Label(name));return;}
   if(kind==3&&handler==0xBD9BFB65u){Legacy++;return;}
   string key=kinds[kind]+" 0x"+handler.ToString("X8");
   if(Handlers.TryGetValue(key,out int n))Handlers[key]=n+1;
   else if(Handlers.Count<12)Handlers.Add(key,1);
   else otherHandlers++;
 }
 internal void Blob(int index,long address,int size){
   if(previews.Contains(index))images.Add(Tuple.Create(address,size));
 }
 internal void Previews(BinaryReader reader,int blocks){
   Blocks=blocks;
   foreach(var image in images){
     Token.ThrowIfCancellationRequested();
     if(image.Item2>8*1024*1024){Skipped++;continue;}
     reader.BaseStream.Position=image.Item1;
     var data=reader.ReadBytes(image.Item2);
     if(data.Length!=image.Item2)throw new EndOfStreamException();
     try{
       using(var stream=new MemoryStream(data,false)){
         var frame=BitmapDecoder.Create(stream,BitmapCreateOptions.DelayCreation|BitmapCreateOptions.IgnoreColorProfile,BitmapCacheOption.None).Frames[0];
         if((long)frame.PixelWidth*frame.PixelHeight>16000000){Skipped++;continue;}
         frame.CopyPixels(new System.Windows.Int32Rect(0,0,1,1),new byte[32],32,0);
       }
     }catch(Exception e)when(e is IOException||e is NotSupportedException||e is ArgumentException||
       e is FormatException||e is InvalidOperationException||e is System.Runtime.InteropServices.COMException){
       FailedImages++;
     }
   }
 }
 internal string Advice {
   get{
     if(Error!=null){
       if(Probe.Pause(Error))return Probe.Advice(Error);
       if(Error=="DENIED"||Error=="MISSING"||Error=="LOCK"||Error=="LINK"||Error=="OFFLINE"||Error=="PATH")
         return Probe.Reason(Error)+"。请核对文件位置与读取状态。";
       return "无法完整检查，请核对本地文件及作者原包。";
     }
     if(Handlers.Count>0)return "发现当前构建器未支持的处理器标记。请向作者核对插件依赖，或暂时取消勾选该包。";
     if(OddGuid>0)return "分块标识异常，请核对原包。";
     if(FailedImages>0)return "预览图解码异常，可能影响寒霜读包，请核对原包。";
     return "";
   }
 }
 // Only fixed labels, counters and numeric IDs may leave the local window.
 internal string Summary(bool local=false){
   var s=new StringBuilder(local?"":Number+"  ");
   if(mod!=null)s.Append("v"+mod.Format+"  BF1 "+mod.Build+"  "+mod.Size+" B  ");
   if(Error!=null)return s.Append("未完成 ["+Error+"]").ToString();
   s.Append(string.Join("  ",kinds.Select((k,i)=>k+" "+Counts[i]))+"  数据块 "+Blocks);
   s.Append("  新增 "+Added+"  引用 "+References+"  Legacy "+Legacy+"  异常 GUID "+OddGuid);
   s.Append("  预览 "+images.Count+"（失败 "+FailedImages+"，跳过 "+Skipped+"）");
   if(Handlers.Count>0)s.Append((local?"\n":"  ")+"未支持标记 "+string.Join("、",Handlers.Select(x=>x.Key+" × "+x.Value)));
   if(Localized>0)s.Append((local?"\n":"  ")+"本地化 "+Localization+" × "+Localized+"  ["+string.Join(", ",localeCodes)+(Localized>localeCodes.Count?", …":"")+"]  FsUITextDatabase / FsLocalizationPlugin");
   if(otherHandlers>0)s.Append("  其余标记 "+otherHandlers+" 项");
   return s.ToString();
 }
}
}
