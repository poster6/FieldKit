// FieldKit · GPT-6.3 Astra / 开个玩啸
using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Frosty.Core;
using Frosty.Core.Mod;
using FrostySdk;
using FrostySdk.IO;
using FrostySdk.Managers;
using FrostySdk.Resources;

internal sealed class LocalizationError : Exception {
 internal readonly string Code;
 internal LocalizationError(string code,Exception inner=null):base(code,inner){Code=code;}
}

// Discover the actual BF1 text databases before parallel ingestion. A mod may reference
// an asset in a new bundle without replacing it. Only real replacements conflict.
internal sealed class LocalizationPlan {
 readonly Dictionary<string,Guid> targets=new Dictionary<string,Guid>(StringComparer.OrdinalIgnoreCase);
 readonly HashSet<Guid> binaries=new HashSet<Guid>(),histograms=new HashSet<Guid>();
 internal bool Matches(string name,string chunk)=>targets.TryGetValue(name,out var id)&&Guid.TryParse(chunk,out var actual)&&id==actual;
 internal bool ReferenceOnly(BaseModResource r)=>targets.Count!=0&&!r.IsModified&&
   ((r.Type==ModResourceType.Ebx&&targets.ContainsKey(r.Name))||
    (r.Type==ModResourceType.Chunk&&Guid.TryParse(r.Name,out var id)&&binaries.Contains(id)));
 internal void Check(List<FrostyMod> mods,AssetManager am){
   for(int i=0;i<mods.Count;i++){
     FieldKitBuilder.ModNumber=i+1;
     if(!mods[i].NewFormat)throw new InvalidDataException();
     var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
     int ordinal=0;
     foreach(var r in mods[i].Resources.Where(x=>x.HasHandler)){
       if(r.Type==ModResourceType.Chunk&&(uint)r.Handler==0xBD9BFB65u)continue;
       if(r.Type!=ModResourceType.Ebx||(uint)r.Handler!=LocalizationPin.Handler)
         throw new FieldKitBuilder.HandlerRequired();
       ordinal++;
       if(!seen.Add(r.Name))throw new LocalizationError("LOC_MIX");
       if(targets.ContainsKey(r.Name))continue;
       string suffix=" "+ordinal.ToString(System.Globalization.CultureInfo.InvariantCulture)+" "+LocalizationPin.Label(r.Name);
       string cause="LOC_LOOKUP";
       try{
         // The lightweight cache can have empty type names. Inspect the actual root.
         var source=am.GetEbxEntry(r.Name);
         if(source==null)throw new LocalizationError("LOC_MISSING"+suffix);
         cause="LOC_READ";
         var ebx=am.GetEbx(source);
         if(ebx==null||ebx.RootObject==null)throw new LocalizationError(cause+suffix);
         object root=ebx.RootObject;
         var type=root.GetType();
         if(type.Name!="FsUITextDatabase")throw new LocalizationError("LOC_TYPE"+suffix);
         cause="LOC_FIELDS";
         var binary=(Guid)type.GetProperty("BinaryChunk").GetValue(root);
         var histogram=(Guid)type.GetProperty("HistogramChunk").GetValue(root);
         cause="LOC_BINARY";
         if(am.GetChunkEntry(binary)==null)throw new LocalizationError(cause+suffix);
         cause="LOC_HIST";
         if(am.GetChunkEntry(histogram)==null)throw new LocalizationError(cause+suffix);
         if(!binaries.Add(binary))throw new LocalizationError("LOC_MIX");
         targets.Add(r.Name,binary);histograms.Add(histogram);
       }catch(Exception e)when(!(e is LocalizationError||e is OutOfMemoryException)){
         throw new LocalizationError(cause+suffix,e);
       }
     }
   }
   if(targets.Count==0)return;
   for(int i=0;i<mods.Count;i++){
     FieldKitBuilder.ModNumber=i+1;
     foreach(var r in mods[i].Resources.Where(x=>x.IsModified)){
       if(r.Type==ModResourceType.Ebx&&!r.HasHandler&&targets.ContainsKey(r.Name))
         throw new LocalizationError("LOC_MIX");
       if(r.Type==ModResourceType.Chunk&&Guid.TryParse(r.Name,out var id)&&(binaries.Contains(id)||histograms.Contains(id)))
         throw new LocalizationError("LOC_MIX");
     }
   }
 }
}

internal static class Localization {
 const string Asset="FsLocalizationPlugin.ModifiedFsLocalizationAsset";
 static readonly Lazy<Assembly> Plugin=new Lazy<Assembly>(LoadPinned);
 static Assembly LoadPinned(){
   try{
     string path=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,LocalizationPin.Path);
     if(((File.GetAttributes(path)|File.GetAttributes(Path.GetDirectoryName(path)))&FileAttributes.ReparsePoint)!=0)
       throw new InvalidDataException();
     using(var f=File.OpenRead(path))
     using(var sha=SHA256.Create()){
       if(f.Length!=35840)throw new InvalidDataException();
       var bytes=new BinaryReader(f).ReadBytes(35840);
       if(BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","")!=LocalizationPin.SHA256)
         throw new InvalidDataException();
       return Assembly.Load(bytes);
     }
   }catch(Exception e){throw new LocalizationError("LOC_PLUGIN",e);}
 }
 internal static ICustomActionHandler Create(){
   var type=Plugin.Value.GetType("FsLocalizationPlugin.FsLocalizationCustomActionHandler",true);
   return (ICustomActionHandler)Activator.CreateInstance(type);
 }
 // Never pass mod-supplied type names to ModifiedResource.Read or a CLR type resolver.
 // Bound and validate the strings before letting the fixed plugin parse the body.
 internal static object Merge(object previous,byte[] data,Sha1 expected){
   try{
     if(data==null||data.Length>32*1024*1024||Utils.GenerateSha1(data)!=expected)throw new InvalidDataException();
     int end=Array.IndexOf(data,(byte)0,0,Math.Min(512,data.Length));
     if(end<=0)throw new InvalidDataException();
     var header=Encoding.ASCII.GetString(data,0,end).Split(',');
     if(header.Length<2||header[0]!=Asset||header[1].Trim()!="FsLocalizationPlugin")throw new InvalidDataException();
     int pos=end+1;
     uint first=BitConverter.ToUInt32(data,pos);pos+=4;
     bool wide=first==0xABCD0001u;
     uint count=wide?BitConverter.ToUInt32(data,pos):first;
     if(wide)pos+=4;
     if(count>250000)throw new InvalidDataException();
     for(int i=0;i<count;i++){
       pos+=4;
       int start=pos;
       while(true){
         if(pos-start>1048576||pos+(wide?2:1)>data.Length)throw new InvalidDataException();
         if(wide){pos+=2;if(data[pos-2]==0&&data[pos-1]==0)break;}
         else if(data[pos++]==0)break;
       }
     }
     if(pos!=data.Length)throw new InvalidDataException();
     var type=Plugin.Value.GetType(Asset,true);
     var delta=(ModifiedResource)Activator.CreateInstance(type);
     using(var reader=new NativeReader(new MemoryStream(data,false))){
       reader.Position=end+1;
       delta.ReadInternal(reader);
     }
     if(previous==null)return delta;
     type.GetMethod("Merge").Invoke(previous,new object[]{delta});
     return previous;
   }catch(Exception e)when(!(e is LocalizationError||e is OutOfMemoryException)){
     throw new LocalizationError("LOC_DATA",e);
   }
 }
 internal static byte[] Apply(IModCustomActionHandler handler,AssetEntry entry,AssetManager am,RuntimeResources runtime,object delta){
   try{
     int before=runtime.Resources.Count();
     handler.Modify(entry,am,runtime,delta,out byte[] data);
     if(data==null||data.Length==0||runtime.Resources.Count()!=before+1)
       throw new LocalizationError("LOC_TARGET");
     return data;
   }catch(Exception e)when(!(e is LocalizationError||e is OutOfMemoryException)){
     throw new LocalizationError("LOC_TARGET",e);
   }
 }
}
