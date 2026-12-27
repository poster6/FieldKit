// FieldKit · 第一作者 GPT-6.3 Astra  联合作者 开个玩啸（B 站）
using System;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
namespace FieldKit {
// Only the current game and the current user's matching directory may be inspected.
// Do not search sibling IDs, follow junctions or treat an old game-side save as active.
internal sealed class AlphaStorage {
 internal const string Notice="游戏在 exFAT 盘。0.8.2 的单人进度在本机用户目录。请在配套控制台管理和启动，FieldKit 部署模组需要本机 NTFS 游戏盘。";
 internal string Root,Issue;
 internal bool External;
 internal string Solo=>Path.Combine(Root,"BF1BOT_Alpha_Solo");
 internal string State=>Issue==null?Probe.CheckedDirectory(Solo):"STORAGE";
#if FIELDKIT_TEST
 internal static string TestExFat;
#endif
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true,ExactSpelling=true)]
 static extern bool GetVolumeInformationW(string root,IntPtr name,int count,out uint serial,IntPtr max,IntPtr flags,StringBuilder format,int size);
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true,ExactSpelling=true)]
 static extern uint GetLongPathNameW(string path,StringBuilder expanded,uint capacity);
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true,ExactSpelling=true)]
 static extern int LCMapStringEx(string locale,uint flag,string source,int length,StringBuilder target,int capacity,IntPtr version,IntPtr reserved,IntPtr param);
 static string Volume(string path,out uint serial){
   LibraryHub.LocalOnly(path);
   var format=new StringBuilder(48);
   if(!GetVolumeInformationW(Path.GetPathRoot(path),IntPtr.Zero,0,out serial,IntPtr.Zero,IntPtr.Zero,format,format.Capacity))
     throw new IOException("无法确认游戏盘或用户目录所在磁盘。",new Win32Exception());
   return format.ToString();
 }
 internal static AlphaStorage Locate(string game){
   var s=new AlphaStorage{Root=game};
   if(!Directory.Exists(game))return s;
   try{
     var format=Volume(game,out uint serial);
#if FIELDKIT_TEST
     if(Store.Same(game,TestExFat)){format="exFAT";serial=0x12ab34cd;}
#endif
     if(!Store.Same(format,"exFAT"))return s;
     s.External=true;
     string local=UserData.Local;
     if(!Store.Same(Volume(local,out _),"NTFS")){
       s.Issue="游戏在 exFAT 盘。0.8.2 需要本机 NTFS 用户目录，未读取单人数据。";return s;
     }
#if !FIELDKIT_TEST
     if(!Store.Same(Path.GetFullPath(local),Path.GetFullPath(Environment.GetEnvironmentVariable("LOCALAPPDATA")??"."))){
       s.Issue="Windows 用户目录与控制台使用的位置不一致，请先核对本机设置。";return s;
     }
#endif
     string full=Path.GetFullPath(game).TrimEnd('\\');
     var longName=new StringBuilder(32768);
     uint n=GetLongPathNameW(full,longName,(uint)longName.Capacity);
     if(n==0||n>=longName.Capacity)throw new IOException("游戏目录无法确认。",new Win32Exception());
     s.Root=Path.Combine(local,"BF1BOT-AI-Patch","Alpha",DirectoryKey(serial,longName.ToString()));
     var state=Probe.DirectoryState(s.Root);Probe.CheckPause(state);
     if(state!="OK"&&state!="MISSING")s.Issue="0.8.2 用户目录"+Probe.Reason(state)+"，请在配套控制台核对。";
     else if(state=="OK"){
       state=Probe.DirectoryState(s.Solo);Probe.CheckPause(state);
       if(state=="OK"&&!Marked(s.Solo,"solo"))s.Issue="用户目录的单人标记不匹配。保留现有进度，请核对 0.8.2 控制台与游戏位置。";
     }
   }catch(Exception e)when(Locations.Skip(e)){
     Probe.CheckPause(Probe.ErrorCode(e));
     s.Issue="无法确认游戏盘和单人数据位置。请核对本机磁盘、目录权限和链接，勿覆盖原进度。";
   }
   return s;
 }
 internal static bool Marked(string folder,string role){
   if(role!="solo"&&role!="client"&&role!="server")return false;
   var file=Path.Combine(folder,".bf1bot-alpha-"+role);
   var expected=Encoding.ASCII.GetBytes("MSK 5161504 Alpha"+(role=="solo"?"":" v0.5 "+role)+"\n");
   try{
     if((Probe.Attributes(file)&FileAttributes.Directory)!=0)return false;
     using(var f=File.OpenRead(file)){
       if(f.Length!=expected.Length)return false;
       foreach(byte b in expected)if(f.ReadByte()!=b)return false;
       return true;
     }
   }catch(Exception e)when(Locations.Skip(e)){Probe.CheckPause(Probe.ErrorCode(e));return false;}
 }
 internal string ConfirmSolo(string game){
   var now=Locate(game);
   if(Issue!=null||now.Issue!=null||External!=now.External||!Store.Same(Root,now.Root)||now.State!="OK")
     throw new IOException("单人数据位置或标记已变，请重新检查。");
   return now.Solo;
 }
 internal static string DirectoryKey(uint serial,string game){
   var path=game.Replace('/','\\');
   var lower=new StringBuilder(path.Length*2+2);
   if(LCMapStringEx("",0x100,path,-1,lower,lower.Capacity,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero)==0)
     throw new IOException("无法规范化本机路径。",new Win32Exception());
   return Key(Encoding.UTF8.GetBytes(serial.ToString("x8")+":"+lower.ToString()));
 }
 // RFC 7693, unkeyed BLAKE2s with a 10-byte output. For directory naming only.
 // This is NOT the first 10 bytes of a 32-byte digest. No path or volume ID is exported.
 static string Key(byte[] bytes){
   var iv=new uint[]{0x6a09e667,0xbb67ae85,0x3c6ef372,0xa54ff53a,0x510e527f,0x9b05688c,0x1f83d9ab,0x5be0cd19};
   var h=(uint[])iv.Clone();h[0]^=0x0101000a;
   const string schedule="0123456789abcdef"+"ea489fd61c02b753"+"b8c052fdae367194"+"7931dcbe265a40f8"+"905724afe1bc683d"+
     "2c6a0b834d75fe19"+"c51fed4a0763928b"+"db7ec13950f4862a"+"6fe9b308c2d714a5"+"a2847615fb9e3cd0";
   uint R(uint x,int n)=>(x>>n)|(x<<(32-n));
   var v=new uint[16];var m=new uint[16];
   void Mix(int a,int b,int c,int d,int i){
     unchecked{
       v[a]+=v[b]+m["0123456789abcdef".IndexOf(schedule[i])];v[d]=R(v[d]^v[a],16);
       v[c]+=v[d];v[b]=R(v[b]^v[c],12);
       v[a]+=v[b]+m["0123456789abcdef".IndexOf(schedule[i+1])];v[d]=R(v[d]^v[a],8);
       v[c]+=v[d];v[b]=R(v[b]^v[c],7);
     }
   }
   for(int pos=0;pos<bytes.Length;pos+=64){
     Array.Clear(m,0,m.Length);int size=Math.Min(64,bytes.Length-pos);
     for(int j=0;j<size;j++)m[j/4]|=(uint)bytes[pos+j]<<((j%4)*8);
     h.CopyTo(v,0);iv.CopyTo(v,8);v[12]^=(uint)(pos+size);
     if(pos+size==bytes.Length)v[14]=~v[14];
     for(int r=0;r<160;r+=16){
       Mix(0,4,8,12,r);Mix(1,5,9,13,r+2);Mix(2,6,10,14,r+4);Mix(3,7,11,15,r+6);
       Mix(0,5,10,15,r+8);Mix(1,6,11,12,r+10);Mix(2,7,8,13,r+12);Mix(3,4,9,14,r+14);
     }
     for(int j=0;j<8;j++)h[j]^=v[j]^v[j+8];
   }
   var text=new StringBuilder(20);
   for(int j=0;j<10;j++)text.Append(((h[j/4]>>((j%4)*8))&255).ToString("x2"));
   return text.ToString();
 }
}
}
