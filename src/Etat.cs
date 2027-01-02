using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using System.Web.Script.Serialization;

// What a client says about itself, before any guess from its text.
public class Etat {
 // prompted: when the client last took a message, empty if it does not say.
 public string live="",session="",prompted="";
 // Claude Code keeps one small file per running process. Only its state and the number of the conversation are read.
 public static Etat Claude(int pid,string folder=null){
  var e=new Etat();if(pid==0)return e;
  string file=Path.Combine(folder??Path.Combine(Environment.GetEnvironmentVariable("CLAUDE_CONFIG_DIR")??Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),".claude"),"sessions"),pid+".json");
  try{
   string text;using(var r=new StreamReader(new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete),Encoding.UTF8))text=r.ReadToEnd();
   var m=new JavaScriptSerializer().DeserializeObject(text) as Dictionary<string,object>;if(m==null)return e;
   object v;Func<string,string> get=k=>m.TryGetValue(k,out v)?v as string??"":"";
   string status=get("status"),why=get("waitingFor");e.session=get("sessionId");if(m.TryGetValue("promptedAt",out v)&&v!=null)e.prompted=Convert.ToString(v,System.Globalization.CultureInfo.InvariantCulture);
   // A menu that the user has just opened is not a request.
   e.live=status=="busy"?"busy":status=="idle"?"idle":status=="waiting"?why=="dialog open"?"menu":"ask":"";
  }catch(IOException){}catch(UnauthorizedAccessException){}catch(ArgumentException){}catch(InvalidOperationException){}
  return e;
 }
 // While it reads the pictures named in a message, Claude Code ignores the Enter key. What to do next, this long after the first one.
 public static string Envoi(Etat before,Etat now,int ms,int pressed){
  if(now.prompted!=before.prompted||now.live=="busy"||now.live=="ask")return "pris";
  if(ms>=12000)return "perdu";
  return now.live=="idle"&&ms>=(pressed==1?1600:pressed==2?3600:pressed==3?7600:int.MaxValue)?"entree":"";
 }
 string shown="";bool worked;DateTime quiet=DateTime.MaxValue;
 // live: the word of the client. journal: its last recorded event. wait: helpers still working. Empty result: nothing to say yet.
 public string Next(string now,string journal,int wait,DateTime utc){
  bool team=wait>0&&journal=="done";
  if(now=="")return shown=team?"agents":journal;
  if(now=="menu")return shown;
  if(now=="busy"||now=="ask"){worked=true;quiet=DateTime.MaxValue;return shown=now=="ask"?"ask":team?"agents":"busy";}
  if(team)return shown="agents";
  if(journal=="done"){worked=false;return shown="done";}
  if(now=="done"&&wait==0){worked=false;return shown="done";}
  if(!worked)return shown=journal=="interrupted"?journal:shown=="busy"?"idle":shown;
  // The journal is written just after the state: leave it a moment to say how the work ended.
  if(quiet==DateTime.MaxValue)quiet=utc;
  if(journal=="interrupted"||now=="error"){worked=false;return shown="interrupted";}
  if(wait>0||utc<quiet.AddSeconds(3))return shown;
  worked=false;return shown="done";
 }
}
