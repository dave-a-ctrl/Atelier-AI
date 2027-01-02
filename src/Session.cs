using System;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Text;
using System.Threading;
using System.Diagnostics;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Web.Script.Serialization;

// The window's side of a terminal. The engine behind it goes on when the window leaves.
public class Session {
 public Action<byte[],bool> data=(b,past)=>{};public Action<int,int> size=(x,y)=>{};public Action drawn=()=>{},end=()=>{};
 // Closed without an end: the window was too slow, or the engine has been stopped from outside.
 public Action lost=()=>{};
 public Fiche fiche;public volatile string live="";
 NamedPipeClientStream pipe;volatile bool left;readonly object writing=new object();
 public static string Pipe(string key){return "AtelierAI-"+key;}
 static JavaScriptSerializer Json(){return new JavaScriptSerializer{MaxJsonLength=2000000};}
 static string Root(string data){return Path.Combine(data,"Moteur");}
 static string Sheets(string data){return Directory.CreateDirectory(Path.Combine(Root(data),"sessions")).FullName;}
 static readonly string[] parts={"AtelierMoteur.exe","AtelierOutils.exe"};
 // Long-lived programs run from their own copy: the folder of the application stays free for an update.
 public static string Install(string home,string data){
  string id;using(var h=SHA256.Create())id=BitConverter.ToString(h.ComputeHash(parts.SelectMany(p=>File.ReadAllBytes(Path.Combine(home,p))).ToArray())).Replace("-","").Substring(0,12).ToLowerInvariant();
  string dir=Path.Combine(Root(data),id);
  if(!parts.All(p=>File.Exists(Path.Combine(dir,p)))){
   string tmp=dir+"-"+Guid.NewGuid().ToString("N").Substring(0,6);Directory.CreateDirectory(tmp);
   foreach(string p in parts)File.Copy(Path.Combine(home,p),Path.Combine(tmp,p));
   if(Directory.Exists(dir))Directory.Delete(dir,true);
   Directory.Move(tmp,dir);
  }
  return dir;
 }
 // keep: the copy of this version. A folder that cannot be renamed still runs something.
 public static void Clean(string data,string keep){
  if(!Directory.Exists(Root(data)))return;
  var used=Alive(data).Select(f=>f.dossier).ToArray();
  foreach(string d in Directory.GetDirectories(Root(data)))if(Path.GetFileName(d)!="sessions"&&!(keep!=null&&Relocation.Same(d,keep))&&!used.Contains(d,StringComparer.OrdinalIgnoreCase))try{string old=d.EndsWith("-old")?d:d+"-old";if(old!=d)Directory.Move(d,old);Directory.Delete(old,true);}catch(IOException){}catch(UnauthorizedAccessException){}
 }
 public static List<Fiche> Alive(string data){
  var list=new List<Fiche>();
  foreach(string f in Directory.GetFiles(Sheets(data),"*.json")){
   Fiche s=null;try{s=Json().Deserialize<Fiche>(File.ReadAllText(f,Encoding.UTF8));}catch(IOException){continue;}catch(ArgumentException){}catch(InvalidOperationException){}
   bool on=false;
   if(s!=null)try{using(var p=Process.GetProcessById(s.moteur))on=p.ProcessName=="AtelierMoteur"&&p.StartTime.ToUniversalTime()<=File.GetLastWriteTimeUtc(f).AddSeconds(2);}catch(ArgumentException){}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
   if(on){if(s.version==1)list.Add(s);}else try{File.Delete(f);}catch(IOException){}
  }
  return list.OrderBy(s=>s.debut,StringComparer.Ordinal).ToList();
 }
 // The environment of the window is inherited: it carries the client and its options, as before.
 public static Session Start(string engine,string data,Fiche f,string cwd,string args){
  f.cle=Guid.NewGuid().ToString("N");f.debut=DateTime.UtcNow.ToString("o");f.dossier=engine;
  var psi=new ProcessStartInfo(Path.Combine(engine,parts[0]),"\""+Sheets(data)+"\""){UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=engine};
  psi.EnvironmentVariables["ATELIER_MOTEUR"]=Json().Serialize(new Dictionary<string,string>{{"fiche",Json().Serialize(f)},{"dossier",cwd},{"args",args}});
  using(var p=Process.Start(psi)){}
  return new Session(f);
 }
 public Session(Fiche f){
  fiche=f;pipe=new NamedPipeClientStream(".",Pipe(f.cle),PipeDirection.InOut,PipeOptions.Asynchronous);
  try{
   pipe.Connect(10000);char kind;var b=Trame.Read(pipe,out kind);
   if(b==null)throw new IOException("Le terminal s’est fermé au démarrage.");
   if(kind=='X')throw new IOException(Encoding.UTF8.GetString(b));
   fiche=Json().Deserialize<Fiche>(Encoding.UTF8.GetString(b));
  }catch(TimeoutException){pipe.Dispose();throw new IOException("Le terminal ne répond pas.");}catch{pipe.Dispose();throw;}
 }
 // Started once the window knows where to send the output.
 public void Listen(){
  new Thread(()=>{
   bool over=false;
   try{
    char kind;byte[] b;
    while(!left&&(b=Trame.Read(pipe,out kind))!=null){
     if(kind=='R'||kind=='D')data(b,kind=='R');
     else if(kind=='S')size(BitConverter.ToInt32(b,0),BitConverter.ToInt32(b,4));
     else if(kind=='F')drawn();
     else if(kind=='T')live=Encoding.UTF8.GetString(b);
     else if(kind=='E'){over=true;break;}
    }
   }catch(IOException){}catch(ObjectDisposedException){}catch(InvalidOperationException){}
   if(left)return;
   if(over){Leave();end();}else{left=true;pipe.Dispose();lost();}
  }){IsBackground=true}.Start();
 }
 void Write(char kind,byte[] b){lock(writing)if(!left)try{Trame.Write(pipe,kind,b);}catch(IOException){}catch(ObjectDisposedException){}catch(InvalidOperationException){}}
 public void Send(string s){Write('I',Encoding.UTF8.GetBytes(s));}
 public void Resize(int x,int y){if(x>0&&y>0)Write('Z',BitConverter.GetBytes(x).Concat(BitConverter.GetBytes(y)).ToArray());}
 public void Stop(){Write('K',new byte[0]);Leave();}
 public void Leave(){if(left)return;left=true;try{pipe.Dispose();}catch(IOException){}}
 public int Child(string exe){return Pty.Child(fiche.shell,exe);}
 public bool Running(string exe){return Child(exe)!=0;}
}
