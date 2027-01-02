using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using System.Web.Script.Serialization;

// The memory of the projects lives in the browser profile of the window. This keeps a second copy, and one per day.
public class Memoire {
 const int Days=14;
 readonly string dir;
 public Memoire(string data){dir=Path.Combine(data,"Memoire");}
 public class Copie {public string id,date;public int projets;public long taille;}
 static int Count(string text){
  try{var m=new JavaScriptSerializer{MaxJsonLength=64000000,RecursionLimit=200}.DeserializeObject(text) as Dictionary<string,object>;object p;return m!=null&&m.TryGetValue("projects",out p)&&p is Dictionary<string,object>?((Dictionary<string,object>)p).Count:-1;}
  catch(ArgumentException){return -1;}catch(InvalidOperationException){return -1;}
 }
 static void Put(string file,string text){
  string tmp=file+".tmp";File.WriteAllText(tmp,text,new UTF8Encoding(false));
  if(File.Exists(file))File.Replace(tmp,file,null);else File.Move(tmp,file);
 }
 public void Save(string text,DateTime now){
  int n=Count(text);if(n<0)throw new Exception("Copie de la mémoire refusée : contenu illisible.");
  Directory.CreateDirectory(dir);string last=Path.Combine(dir,"derniere.json");
  // An emptied memory must not take the place of the day's copy.
  if(n==0&&File.Exists(last)&&Count(File.ReadAllText(last,Encoding.UTF8))>0)return;
  Put(last,text);Put(Path.Combine(dir,now.ToString("yyyy-MM-dd")+".json"),text);
  foreach(string f in Directory.GetFiles(dir,"????-??-??.json").OrderByDescending(f=>f,StringComparer.Ordinal).Skip(Days))File.Delete(f);
 }
 public Copie[] List(){
  if(!Directory.Exists(dir))return new Copie[0];
  return Directory.GetFiles(dir,"*.json").Select(f=>new Copie{id=Path.GetFileNameWithoutExtension(f),date=File.GetLastWriteTime(f).ToString("dd/MM/yyyy HH:mm"),projets=Count(File.ReadAllText(f,Encoding.UTF8)),taille=new FileInfo(f).Length})
   .Where(c=>c.projets>0).OrderByDescending(c=>c.id=="derniere").ThenByDescending(c=>c.id,StringComparer.Ordinal).ToArray();
 }
 public string Read(string id){
  string f=Path.Combine(dir,id+".json");
  if(!System.Text.RegularExpressions.Regex.IsMatch(id??"",@"\A(derniere|\d{4}-\d\d-\d\d)\z")||!File.Exists(f))throw new Exception("Copie de la mémoire introuvable.");
  return File.ReadAllText(f,Encoding.UTF8);
 }
}
// Faults of the application itself, on this PC only. Messages and places in the code, never the text of a conversation.
public static class Erreurs {
 const int Max=300000;
 public static string Folder;static readonly object gate=new object();
 static string Log{get{return Path.Combine(Folder,"erreurs.log");}}
 public static void Note(string source,string text){
  if(Folder==null)return;
  text=Secrets.Clean(System.Text.RegularExpressions.Regex.Replace(text??"",@"\s*[\r\n]+\s*"," | "));if(text.Length>1200)text=text.Substring(0,1200)+"…";
  lock(gate)try{
   Directory.CreateDirectory(Folder);
   if(File.Exists(Log)&&new FileInfo(Log).Length>Max){File.Delete(Log+".1");File.Move(Log,Log+".1");}
   File.AppendAllText(Log,DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")+"  "+App.Release+"  "+source+"  "+text+"\n",new UTF8Encoding(false));
  }catch(IOException){}catch(UnauthorizedAccessException){}
 }
 public static string[] Last(int n){lock(gate)try{return File.Exists(Log)?File.ReadAllLines(Log,Encoding.UTF8).Reverse().Take(n).ToArray():new string[0];}catch(IOException){return new string[0];}}
 public static void Clear(){lock(gate)foreach(string f in new[]{Log,Log+".1"})if(File.Exists(f))File.Delete(f);}
}
