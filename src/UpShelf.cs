// FieldKit · 第一作者 GPT-6.3 Astra  联合作者 开个玩啸（B 站）
using System;
using System.Collections.Generic;
using System.IO;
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
     Width=596,Height=Math.Min(510,SystemParameters.WorkArea.Height-30),MinWidth=470,MinHeight=330,Background=B("F2F3ED"),FontFamily=w.FontFamily};
   foreach(object key in w.Resources.Keys)dlg.Resources[key]=w.Resources[key];
   var root=GridOf("*","A,A,A,*");root.Margin=new Thickness(20);dlg.Content=root;
   Add(root,Label("我的作者  /  B 站",19,"203F38",true));
   Add(root,Para("只收藏到本机，不会关注账号或后台轮询。「查动态」打开官网，点「带回结果」查看相关线索。",13),1,0,8);
   var actions=GridOf("A,*,A","A");actions.Margin=new Thickness(0,14,0,14);Add(root,actions,2);
   Add(actions,Label("手动添加 UID  ",13,"23473F",true));
   var id=Input("");id.MaxLength=20;id.Margin=new Thickness(0,0,8,0);Add(actions,id,0,1);
   var list=new StackPanel();
   Add(root,new ScrollViewer{Content=list,VerticalScrollBarVisibility=ScrollBarVisibility.Auto},3);
   string query=null;
   void Draw(){
     list.Children.Clear();
     try{
       var items=UpShelf.Read(Options.Home);
       if(items.Count==0)Add(list,Para("还没有收藏。可在 B 站结果详情点「收藏作者」，或在上方输入 UID。"));
       foreach(var pair in items){
         var row=GridOf("*,A,A","A");row.Margin=new Thickness(0,0,0,7);
         string uid=pair.Key;
         Add(row,Para((pair.Value==""?"":pair.Value+"\n")+"UID "+uid,13));
         var check=ActionBtn("查动态",()=>{
           if(busy||openStation!=null){MessageBox.Show(dlg,"请先结束当前查新或带回已打开的 B 站窗口结果。");return;}
           query="up/"+uid;dlg.Close();
         },true);
         check.Margin=new Thickness(6,0,6,0);Add(row,check,0,1);
         Add(row,ActionBtn("移除",()=>Edit(uid,false)),0,2);
         Add(list,Card(row,9));
       }
     }catch(Exception e){Add(list,Para("读取失败  ·  "+e.Message));}
   }
   void Edit(string uid,bool save){
     try{
       if(!UpShelf.Edit(Options.Home,uid,"",save)&&save)MessageBox.Show(dlg,"此 UID 已收藏。");
       id.Clear();Draw();
     }catch(Exception e){MessageBox.Show(dlg,e.Message,"FieldKit · 未更改收藏");}
   }
   Add(actions,ActionBtn("添加",()=>Edit(id.Text.Trim(),true)),0,2);
   Draw();dlg.ShowDialog();if(query!=null)Browse(query);
 }
}
}
