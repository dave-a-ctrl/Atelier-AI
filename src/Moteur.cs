using System;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Text;
using System.Threading;
using System.Diagnostics;
using System.Collections.Generic;
using System.Collections.Concurrent;
using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Web.Script.Serialization;

// AtelierMoteur.exe keeps one terminal alive. The window connects to it, and may be closed, updated or crash without stopping the client.

// What the window needs to find a session again. No prompt and no output here.
public class Fiche {
 public int version=1,moteur,shell,cols=80,rows=24;
 public string cle="",projet="",agent="",session="",lien="",debut="",dossier="";
}
// One message on the pipe: a letter, a length, the bytes.
// To the engine: I input, Z size, K stop. To the window: H sheet, then S and R (sizes and output already shown) up to F, D new output, T state of the client, E end, X failure.
public static class Trame {
 const int Max=64000000;
 public static void Write(Stream s,char kind,byte[] data){
  var all=new byte[5+data.Length];all[0]=(byte)kind;BitConverter.GetBytes(data.Length).CopyTo(all,1);data.CopyTo(all,5);s.Write(all,0,all.Length);s.Flush();
 }
 static byte[] Take(Stream s,int n){
  var b=new byte[n];int got=0;
  while(got<n){int k=s.Read(b,got,n-got);if(k<=0)return null;got+=k;}
  return b;
 }
 public static byte[] Read(Stream s,out char kind){
  kind='\0';var head=Take(s,5);if(head==null)return null;
  int n=BitConverter.ToInt32(head,1);if(n<0||n>Max)return null;
  kind=(char)head[0];return Take(s,n);
 }
}
// Follows the output to know which terminal modes are on and what the client says about itself (OSC 7501, Program Status Protocol).
public class Lecteur {
 readonly Dictionary<string,bool> modes=new Dictionary<string,bool>();
 readonly Dictionary<string,string> records=new Dictionary<string,string>();
 readonly StringBuilder text=new StringBuilder();
 int step;bool over;
 public void Feed(byte[] data){foreach(byte b in data)Next((char)b);}
 void Next(char c){
  switch(step){
   case 0:if(c=='\x1b')step=1;return;
   case 1:
    text.Clear();over=false;
    if(c=='[')step=2;else if(c==']')step=3;
    else{if(c=='c'){modes.Clear();records.Clear();}step=c=='\x1b'?1:0;}
    return;
   case 2:
    if(c=='\x1b'){step=1;return;}
    if(c>='@'&&c<='~'){if((c=='h'||c=='l')&&text.Length>1&&text[0]=='?')foreach(string m in text.ToString(1,text.Length-1).Split(';'))modes[m]=c=='h';step=0;}
    else if(text.Length<64)text.Append(c);
    return;
   case 3:
    if(c=='\a'){End();step=0;}else if(c=='\x1b')step=4;
    else if(text.Length<4096)text.Append(c);else over=true;
    return;
   default:
    if(c=='\\'){End();step=0;}else{step=1;Next(c);}
    return;
  }
 }
 void End(){
  string s=text.ToString();if(over||!s.StartsWith("7501;"))return;
  s=s.Substring(5);
  var v=new Dictionary<string,string>();
  foreach(string pair in s.Split(':')){int i=pair.IndexOf('=');if(i>0)v[pair.Substring(0,i).Trim()]=pair.Substring(i+1).Trim();}
  string state,id;if(!v.TryGetValue("state",out state))return;if(!v.TryGetValue("id",out id))id="";
  if(id.Length>128)return;
  if(state=="clear"){foreach(string k in records.Keys.Where(k=>id==""||k==id||k.StartsWith(id+"/")).ToArray())records.Remove(k);}
  else if(new[]{"idle","working","done","blocked","error"}.Contains(state)&&(records.ContainsKey(id)||records.Count<64))records[id]=state;
 }
 // One word for the tab. A part that waits for the user comes first.
 public string State{get{
  if(records.ContainsValue("blocked"))return "ask";
  string root;if(!records.TryGetValue("",out root))return records.ContainsValue("working")?"busy":"";
  return root=="working"?"busy":root;
 }}
 public string Modes(){return String.Concat(modes.Select(m=>"\x1b[?"+m.Key+(m.Value?"h":"l")));}
}
class Moteur {
 const int Keep=4000000,Late=24000000;
 class Lien {
  public readonly BlockingCollection<KeyValuePair<char,byte[]>> queue=new BlockingCollection<KeyValuePair<char,byte[]>>();
  public long size;
 }
 readonly object gate=new object();
 // Output and sizes, in their order: the screen is drawn again exactly.
 readonly Queue<KeyValuePair<char,byte[]>> past=new Queue<KeyValuePair<char,byte[]>>();
 readonly Lecteur reader=new Lecteur();
 readonly ManualResetEvent ended=new ManualResetEvent(false);
 readonly string sheet;readonly Fiche info;
 long kept;bool cut;string state="",failure;byte[] first;DateTime over=DateTime.MaxValue;
 Lien link;Pty pty;NamedPipeServerStream pipe;
 static JavaScriptSerializer Json(){return new JavaScriptSerializer{MaxJsonLength=2000000};}
 [STAThread] static int Main(string[] args){
  string raw=Environment.GetEnvironmentVariable("ATELIER_MOTEUR");Environment.SetEnvironmentVariable("ATELIER_MOTEUR",null);
  if(args.Length!=1||String.IsNullOrEmpty(raw))return 2;
  var d=Json().Deserialize<Dictionary<string,string>>(raw);
  new Moteur(args[0],Json().Deserialize<Fiche>(d["fiche"])).Run(d["dossier"],d["args"]);return 0;
 }
 Moteur(string folder,Fiche f){info=f;sheet=Path.Combine(folder,f.cle+".json");}
 void Post(char kind,byte[] data){
  if(link==null)return;
  // A window that no longer reads must not stop the client: it will connect again.
  if(Interlocked.Add(ref link.size,data.Length)>Late){link.queue.CompleteAdding();link=null;return;}
  link.queue.Add(new KeyValuePair<char,byte[]>(kind,data));
 }
 void Output(byte[] b){
  lock(gate){
   past.Enqueue(new KeyValuePair<char,byte[]>('R',b));kept+=b.Length;
   while(kept>Keep){var old=past.Dequeue();if(old.Key=='S')first=old.Value;else{kept-=old.Value.Length;cut=true;}}
   reader.Feed(b);Post('D',b);
   if(reader.State!=state){state=reader.State;Post('T',Encoding.UTF8.GetBytes(state));}
  }
 }
 static byte[] Size(int x,int y){return BitConverter.GetBytes(x).Concat(BitConverter.GetBytes(y)).ToArray();}
 // What a new window needs to look the same. When the beginning has been dropped: the modes, then whole lines.
 void Replay(){
  Post('S',first);bool skip=cut;if(cut)Post('R',Encoding.ASCII.GetBytes("\u001bc"+reader.Modes()));
  var part=new MemoryStream();Action flush=()=>{if(part.Length>0)Post('R',part.ToArray());part.SetLength(0);};
  foreach(var f in past){
   if(f.Key=='S'){flush();Post('S',f.Value);continue;}
   int from=0;if(skip){from=Array.IndexOf(f.Value,(byte)10)+1;if(from==0)continue;skip=false;}
   part.Write(f.Value,from,f.Value.Length-from);if(part.Length>400000)flush();
  }
  flush();Post('F',new byte[0]);
 }
 void Run(string cwd,string args){
  var rights=new PipeSecurity();
  rights.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.NetworkSid,null),PipeAccessRights.FullControl,AccessControlType.Deny));
  rights.AddAccessRule(new PipeAccessRule(WindowsIdentity.GetCurrent().User,PipeAccessRights.FullControl,AccessControlType.Allow));
  pipe=new NamedPipeServerStream(Session.Pipe(info.cle),PipeDirection.InOut,1,PipeTransmissionMode.Byte,PipeOptions.Asynchronous,65536,65536,rights);
  var ready=new ManualResetEvent(false);first=Size(info.cols,info.rows);
  try{
   pty=new Pty(cwd,args,info.cols,info.rows,b=>{ready.WaitOne();Output(b);},()=>{ready.WaitOne();lock(gate){over=DateTime.UtcNow;ended.Set();Post('E',new byte[0]);}});
   using(var me=Process.GetCurrentProcess())info.moteur=me.Id;
   info.shell=pty.Shell;File.WriteAllText(sheet,Json().Serialize(info),new UTF8Encoding(false));
  }catch(Exception e){failure=e.Message;ended.Set();}
  ready.Set();
  try{while(Serve()){}}
  finally{
   if(pty!=null){pty.Dispose();ended.WaitOne(6000);}
   try{File.Delete(sheet);}catch(IOException){}catch(UnauthorizedAccessException){}
  }
 }
 // One window at a time. False when this engine has nothing left to do.
 bool Serve(){
  var wait=pipe.BeginWaitForConnection(null,null);
  // Nobody came for a finished session: a day is enough.
  while(!wait.AsyncWaitHandle.WaitOne(60000))if(ended.WaitOne(0)){bool late;lock(gate)late=DateTime.UtcNow>over.AddHours(24);if(late)return false;}
  var mine=new Lien();bool stop=false;Thread writer=null;
  try{
   pipe.EndWaitForConnection(wait);
   lock(gate){
    link=mine;
    if(failure!=null)Post('X',Encoding.UTF8.GetBytes(failure));
    else{Post('H',Encoding.UTF8.GetBytes(Json().Serialize(info)));Replay();Post('T',Encoding.UTF8.GetBytes(state));if(ended.WaitOne(0))Post('E',new byte[0]);}
    mine.size=0;
   }
   writer=new Thread(()=>{
    try{foreach(var f in mine.queue.GetConsumingEnumerable()){Trame.Write(pipe,f.Key,f.Value);Interlocked.Add(ref mine.size,-f.Value.Length);}}catch(IOException){}catch(ObjectDisposedException){}catch(InvalidOperationException){}
    try{pipe.Disconnect();}catch(IOException){}catch(ObjectDisposedException){}catch(InvalidOperationException){}
   }){IsBackground=true};writer.Start();
   char kind;byte[] data;
   while(!stop&&(data=Trame.Read(pipe,out kind))!=null){
    if(kind=='K')stop=true;
    else if(pty==null)continue;
    else if(kind=='I')pty.Send(Encoding.UTF8.GetString(data));
    else if(kind=='Z'&&data.Length==8)lock(gate){info.cols=BitConverter.ToInt32(data,0);info.rows=BitConverter.ToInt32(data,4);past.Enqueue(new KeyValuePair<char,byte[]>('S',data));pty.Resize(info.cols,info.rows);}
   }
  }catch(IOException){}catch(ObjectDisposedException){}catch(InvalidOperationException){}
  bool seen=ended.WaitOne(0);
  lock(gate){if(link==mine)link=null;if(!mine.queue.IsAddingCompleted)mine.queue.CompleteAdding();}
  // A broken pipe must be disconnected too before it can wait again. The writer ends before the next window comes.
  try{pipe.Disconnect();}catch(IOException){}catch(InvalidOperationException){}
  if(writer!=null)writer.Join();
  return !stop&&!seen;
 }
}
