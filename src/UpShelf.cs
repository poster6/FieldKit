// FieldKit · 第一作者 GPT-6.3 Astra  联合作者 开个玩啸（B 站）
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
namespace FieldKit {
internal static class UpShelf {
 internal static bool Valid(string id)=>Regex.IsMatch(id??"",@"\A[1-9][0-9]{0,19}\z");
 static string PathFor(string home)=>Path.Combine(home,"bili-authors.txt");
 internal static Dictionary<string,string> Read(string home){
   var file=PathFor(home);Store.Regular(file);
   var list=new Dictionary<string,string>();
   if(!File.Exists(file))return list;
   if(new FileInfo(file).Length>65536)throw new IOException("作者列表过大，请先核对本机文件。");
   foreach(string line in File.ReadAllLines(file)){
     var pair=line.Split('\t');
     if(pair.Length!=2||!Valid(pair[0])||list.ContainsKey(pair[0])||list.Count>=100)
       throw new IOException("本机作者列表格式异常，已停止写入。");
     list.Add(pair[0],Net.Clean(pair[1],44));
   }
   return list;
 }
 internal static bool Edit(string home,string uid,string name,bool save){
   if(!Valid(uid))throw new IOException("请输入数字 UID。");
   Store.Regular(home);Directory.CreateDirectory(home);
   string file=PathFor(home),gate=file+".lock";Store.Regular(gate);
   using(var guard=File.Open(gate,FileMode.OpenOrCreate,FileAccess.Write,FileShare.None)){
     var entries=Read(home);
     if(entries.ContainsKey(uid)==save)return false;
     if(save&&entries.Count>=100)throw new IOException("最多收藏 100 位作者。");
     if(save)entries.Add(uid,Net.Clean(name,44));else entries.Remove(uid);
     string tmp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
     try{
       using(var f=new FileStream(tmp,FileMode.CreateNew))using(var sw=new StreamWriter(f))
         foreach(var e in entries)sw.WriteLine(e.Key+"\t"+e.Value);
       if(File.Exists(file))File.Replace(tmp,file,null);else File.Move(tmp,file);
     }finally{if(File.Exists(tmp))File.Delete(tmp);}
     return true;
   }
 }
}
partial class App {
 void MyAuthors(){
   var dlg=new Window{Owner=w,WindowStartupLocation=WindowStartupLocation.CenterOwner,Title="FieldKit · 我的作者",
     Width=640,Height=Math.Min(580,SystemParameters.WorkArea.Height-30),MinWidth=500,MinHeight=400,Background=B("F2F3ED"),FontFamily=w.FontFamily};
   foreach(object key in w.Resources.Keys)dlg.Resources[key]=w.Resources[key];
   var root=GridOf("*","A,A,A,*,A");root.Margin=new Thickness(20);dlg.Content=root;
   Add(root,Label("我的作者  /  B 站",19,"203F38",true));
   Add(root,Para("只收藏到本机。可单独查动态，也可勾选最多 10 位作者，间隔 3 秒逐位查新。未登录时动态可能不完整。",13),1,0,8);
   var actions=GridOf("A,*,A","A");actions.Margin=new Thickness(0,14,0,14);Add(root,actions,2);
   Add(actions,Label("手动添加 UID  ",13,"23473F",true));
   var id=Input("");id.MaxLength=20;id.Margin=new Thickness(0,0,8,0);Add(actions,id,0,1);
   var list=new StackPanel();
   Add(root,new ScrollViewer{Content=list,VerticalScrollBarVisibility=ScrollBarVisibility.Auto},3);
   string query=null;
   var selected=new HashSet<string>();string[] batch=null;
   var picks=new Dictionary<string,CheckBox>();
   var bar=GridOf("A,*,A","A");Add(root,bar,4,0,12);
   var pick=ActionBtn("选前 10 位",()=>{
     foreach(var cb in picks.Values)cb.IsChecked=false;
     foreach(var cb in picks.Values.Take(BiliBatch.Limit))cb.IsChecked=true;
   });
   Add(bar,pick);
   var clear=ActionBtn("清空勾选",()=>{foreach(var cb in picks.Values)cb.IsChecked=false;});
   clear.HorizontalAlignment=HorizontalAlignment.Left;clear.Margin=new Thickness(8,0,0,0);Add(bar,clear,0,1);
   var start=ActionBtn("批量查新",()=>{
     if(busy||openStation!=null){MessageBox.Show(dlg,"请先结束当前查新或带回已打开的 B 站窗口结果。");return;}
     batch=picks.Keys.Where(uid=>selected.Contains(uid)).ToArray();
     if(batch.Length<1||batch.Length>BiliBatch.Limit)return;
     query="batch";dlg.Close();
   },true);
   Add(bar,start,0,2);
   void Update(){
     pick.IsEnabled=picks.Count>0;pick.Content=picks.Count<=BiliBatch.Limit?"全选":"选前 10 位";
     clear.IsEnabled=selected.Count>0;
     start.Content="批量查新  "+selected.Count+" / "+BiliBatch.Limit;
     start.IsEnabled=selected.Count>0&&selected.Count<=BiliBatch.Limit;
     foreach(var pair in picks)pair.Value.IsEnabled=selected.Count<BiliBatch.Limit||selected.Contains(pair.Key);
   }
   void Draw(){
     list.Children.Clear();picks.Clear();selected.Clear();Update();
     try{
       var items=UpShelf.Read(Options.Home);
       if(items.Count==0)Add(list,Para("还没有收藏。可在 B 站结果详情点「收藏作者」，或在上方输入 UID。"));
       foreach(var pair in items){
         var row=GridOf("30,*,A,A","A");row.Margin=new Thickness(0,0,0,7);
         string uid=pair.Key;
         var box=new CheckBox{VerticalAlignment=VerticalAlignment.Center,ToolTip="加入本次查新  ·  UID "+uid};
         picks.Add(uid,box);
         box.Checked+=(s,e)=>{selected.Add(uid);Update();};
         box.Unchecked+=(s,e)=>{selected.Remove(uid);Update();};
         Add(row,box);
         Add(row,Para((pair.Value==""?"":pair.Value+"\n")+"UID "+uid,13),0,1);
         var check=ActionBtn("查动态",()=>{
           if(busy||openStation!=null){MessageBox.Show(dlg,"请先结束当前查新或带回已打开的 B 站窗口结果。");return;}
           query="up/"+uid;dlg.Close();
         });
         check.Margin=new Thickness(6,0,6,0);Add(row,check,0,2);
         Add(row,ActionBtn("移除",()=>Edit(uid,false)),0,3);
         Add(list,Card(row,9));
       }
       Update();
     }catch(Exception e){Add(list,Para("读取失败  ·  "+e.Message));}
   }
   void Edit(string uid,bool save){
     try{
       if(!UpShelf.Edit(Options.Home,uid,"",save)&&save)MessageBox.Show(dlg,"此 UID 已收藏。");
       id.Clear();Draw();
     }catch(Exception e){MessageBox.Show(dlg,e.Message,"FieldKit · 未更改收藏");}
   }
   Add(actions,ActionBtn("添加",()=>Edit(id.Text.Trim(),true)),0,2);
   Draw();dlg.ShowDialog();if(query!=null)Browse(query,batch);
 }
}
}
