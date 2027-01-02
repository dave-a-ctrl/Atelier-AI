using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Web.Script.Serialization;
class TestStudio {
 static void Check(bool ok,string name){if(!ok)throw new Exception(name);}
 static string J(object o){return new JavaScriptSerializer().Serialize(o);}
 static object Said(string text){return new{type="assistant",message=new{id=Guid.NewGuid().ToString(),role="assistant",stop_reason="end_turn",content=new[]{new{type="text",text}}}};}
 // The supervisor stops talking while its helpers work: nothing is finished yet.
 static void Helpers(string root){
  var now=DateTime.UtcNow;string file=Path.Combine(root,"equipe.jsonl"),stamp=now.ToString("o");
  Func<string,object> started=id=>new{type="user",timestamp=stamp,toolUseResult=new{status="async_launched",agentId=id},message=new{role="user",content="lancé"}};
  Func<string,object> note=id=>new{type="queue-operation",operation="enqueue",content="<task-notification>\n<task-id>"+id+"</task-id>\n<status>completed</status>"};
  var t=new Transcript("claude",false){file=file,since=now.AddMinutes(-1)};
  Action<object> add=o=>{File.AppendAllText(file,J(o)+"\n");t.Tail();};
  add(started("a1"));add(started("a2"));add(Said("Équipe lancée"));
  Check(t.state=="done"&&t.Busy(now)==2,"helpers working");
  add(note("a1"));Check(t.state=="busy"&&t.Busy(now)==1,"first helper");
  add(Said("Un sur deux"));Check(t.state=="done"&&t.Busy(now)==1,"second helper still working");
  add(note("inconnu"));Check(t.state=="done","unknown helper");
  add(note("a2"));Check(t.state=="busy"&&t.Busy(now)==0,"supervisor must still read");
  add(Said("Voici le résultat"));Check(t.state=="done"&&t.Busy(now)==0&&t.answer=="Voici le résultat","team finished");
  Check(t.replies==3,"answers "+t.replies);
  Func<string,string,object> part=(kind,stop)=>new{type="assistant",message=new{id="m1",role="assistant",stop_reason=stop,content=new[]{new{type=kind,text=kind=="text"?"suite":""}}}};
  add(part("text","tool_use"));Check(t.replies==3,"comment while working");
  add(part("thinking","end_turn"));add(part("text","end_turn"));add(part("text","end_turn"));add(new{type="system",subtype="turn_duration"});Check(t.replies==4,"one answer in several rows "+t.replies);
  add(new{type="user",timestamp=stamp,toolUseResult=new{success=true,resumedAgentId="a1"},message=new{role="user",content="relancé"}});Check(t.Busy(now)==1,"revived helper");
  add(new{type="user",timestamp=stamp,toolUseResult=new{task_id="a1",task_type="local_agent"},message=new{role="user",content="arrêté"}});Check(t.Busy(now)==0,"stopped helper");
  // A helper that never answers does not silence the tab for ever.
  add(started("perdu"));string folder=Directory.CreateDirectory(Path.Combine(root,"equipe","subagents")).FullName,trace=Path.Combine(folder,"agent-perdu.jsonl");
  File.WriteAllText(trace,"{}");Check(t.Busy(now.AddMinutes(29))==1,"silent helper");
  File.SetLastWriteTimeUtc(trace,now.AddMinutes(40));Check(t.Busy(now.AddMinutes(50))==1,"slow helper");
  Check(t.Busy(now.AddMinutes(75))==0,"lost helper");
  var old=new Transcript("claude",false){file=file,since=now.AddMinutes(5)};old.Tail();Check(old.Busy(now)==0,"helpers of a closed client");
  string logs=Directory.CreateDirectory(Path.Combine(root,"codex")).FullName,main=Path.Combine(logs,"principal.jsonl"),child=Path.Combine(logs,"enfant.jsonl"),other=Path.Combine(logs,"autre.jsonl");
  Func<string,string,string> meta=(id,parent)=>J(new{type="session_meta",payload=new{id,session_id=parent==""?id:parent,parent_thread_id=parent,cwd=root}})+"\n";
  Func<string,string> happens=kind=>J(new{type="event_msg",payload=new{type=kind}})+"\n";
  File.WriteAllText(main,meta("m","")+J(new{type="response_item",payload=new{type="function_call",name="spawn_agent"}})+"\n"+J(new{type="response_item",payload=new{type="message",role="assistant",content="fini"}})+"\n"+happens("task_complete"));
  File.WriteAllText(child,meta("e","m")+happens("task_started"));File.WriteAllText(other,meta("x","z")+happens("task_started"));
  var c=new Transcript("codex",false){file=main,since=now.AddMinutes(-1)};c.Tail();
  Check(c.state=="done"&&c.answer=="fini"&&c.replies==1&&c.Busy(DateTime.UtcNow,logs)==1,"codex helper");
  File.AppendAllText(child,happens("task_complete"));Check(c.Busy(DateTime.UtcNow,logs)==0,"codex team finished");
  Console.WriteLine("OK sub-agents: waiting, revived, stopped, lost, Claude and Codex");
 }
 static void Sounds(){
  Func<byte[],int> peak=b=>Enumerable.Range(22,(b.Length-44)/2).Max(i=>Math.Abs((int)BitConverter.ToInt16(b,i*2)));
  byte[] done=Chime.Wav("done",100),ask=Chime.Wav("ask",100);
  Check(System.Text.Encoding.ASCII.GetString(done,0,4)=="RIFF"&&BitConverter.ToInt32(done,4)==done.Length-8&&BitConverter.ToInt32(done,40)==done.Length-44,"wav header");
  Check(peak(done)>20000&&peak(done)<24000&&peak(Chime.Wav("done",50))<peak(done)/3&&peak(Chime.Wav("done",0))==0,"volume");
  Check(!done.SequenceEqual(ask)&&Math.Abs((int)BitConverter.ToInt16(done,done.Length-2))<40,"two sounds");
  using(var s=new System.Media.SoundPlayer(new MemoryStream(done)))s.Load();
  Console.WriteLine("OK sounds: format, volume, two signals");
 }
 static void Updates(string root){
  string home=Directory.CreateDirectory(Path.Combine(root,"App")).FullName+"\\",bin=Path.Combine(root,"Source","bin"),built=Path.Combine(bin,"AtelierAI.exe"),own=Path.Combine(home,"AtelierAI.exe"),real=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"AtelierAI.exe");
  Check(Updater.Local(home,"0.4.0").state=="none","no source folder");
  Directory.CreateDirectory(bin);File.Copy(real,built);File.Copy(real,own);File.WriteAllText(Path.Combine(root,"Source","install.ps1"),"");
  Check(Updater.Local(home,"0.4.0").state=="new"&&Updater.Local(home,"0.4.0").version==App.Release,"newer version");
  Check(Updater.Local(home,App.Release).state=="none"&&Updater.Local(home,"99.0.0").state=="none","same or older version");
  File.SetLastWriteTimeUtc(built,DateTime.UtcNow.AddMinutes(5));Check(Updater.Local(home,App.Release).state=="none","same content");
  using(var f=new FileStream(built,FileMode.Append))f.WriteByte(1);
  File.SetLastWriteTimeUtc(built,DateTime.UtcNow.AddMinutes(5));Check(Updater.Local(home,App.Release).state=="new","same number built again");
  Console.WriteLine("OK updates: absent, newer, same, older, rebuilt");
 }
 static void Until(Func<bool> ok,string name,int seconds=15){
  var w=Stopwatch.StartNew();while(!ok()){if(w.Elapsed.TotalSeconds>seconds)throw new Exception("délai : "+name);Thread.Sleep(30);}
 }
 static bool On(int pid){try{using(var p=Process.GetProcessById(pid))return !p.HasExited;}catch(ArgumentException){return false;}}
 class Vue {
  public readonly System.Text.StringBuilder past=new System.Text.StringBuilder(),now=new System.Text.StringBuilder();
  public int sizes,x,y;public volatile bool drawn,end,lost;public Session s;
  public Vue(Session s){
   this.s=s;s.data=(b,old)=>{lock(this)(old?past:now).Append(System.Text.Encoding.UTF8.GetString(b));};
   s.size=(a,b)=>{sizes++;x=a;y=b;};s.drawn=()=>drawn=true;s.end=()=>end=true;s.lost=()=>lost=true;s.Listen();
  }
  public bool Has(string text,bool old=false){lock(this)return (old?past:now).ToString().Contains(text);}
 }
 // The engine of a terminal: the window leaves, comes back, stops it. The folder of the application stays free.
 static void Engines(string root){
  string data=Path.Combine(root,"Donnees"),home=Directory.CreateDirectory(Path.Combine(root,"App")).FullName,work=Directory.CreateDirectory(Path.Combine(root,"Projet é")).FullName;
  foreach(string f in new[]{"AtelierMoteur.exe","AtelierOutils.exe"})File.Copy(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,f),Path.Combine(home,f));
  string engine=Session.Install(home,data);Check(engine==Session.Install(home,data),"one copy per version");
  string stale=Directory.CreateDirectory(Path.Combine(data,"Moteur","ancienne")).FullName;
  Func<Vue> open=()=>new Vue(Session.Start(engine,data,new Fiche{projet=work,agent="cmd",cols=100,rows=30},work,"/k prompt $G"));
  var a=open();int shell=a.s.fiche.shell,moteur=a.s.fiche.moteur;
  Check(a.s.fiche.cle!=""&&On(shell)&&On(moteur)&&Session.Alive(data).Count==1,"sheet");
  a.s.Send("echo UN_%OS%_%CD%\r");Until(()=>a.Has("UN_Windows_NT_"+work),"first output");
  a.s.Resize(90,25);a.s.Send("prompt $E]7501;state=blocked:app=x$E\\$G\r");Until(()=>a.s.live=="ask","state said by the client");
  a.s.Send("ping -n 2 127.0.0.1 >nul & echo DEUX_%OS%\r");Thread.Sleep(200);a.s.Leave();
  Directory.Move(home,home+"-avant");Session.Clean(data,null);Check(!Directory.Exists(stale)&&Directory.Exists(engine),"unused copy removed, used copy kept");
  Thread.Sleep(1500);Check(On(shell)&&!a.lost&&!a.end,"alive without a window");
  var b=new Vue(new Session(Session.Alive(data).Single()));Until(()=>b.drawn,"screen drawn again");
  Check(b.Has("UN_Windows_NT_",true)&&b.Has("DEUX_Windows_NT",true)&&!b.Has("DEUX_"),"output of the absence");
  Check(b.sizes==2&&b.x==90&&b.y==25&&b.s.fiche.shell==shell&&b.s.fiche.cols==90,"sizes");Until(()=>b.s.live=="ask","state after the return");
  b.s.Send("echo TROIS_%OS%\r");Until(()=>b.Has("TROIS_Windows_NT"),"input after the return");
  // A second window does not take the terminal away from the first.
  bool refused=false;try{new Session(b.s.fiche);}catch(IOException){refused=true;}Check(refused&&!b.lost,"one window at a time");
  // Far more output than what is kept: the modes and the end remain.
  var slow=Stopwatch.StartNew();string big=Path.Combine(root,"gros.txt");File.WriteAllLines(big,Enumerable.Range(1,70000).Select(i=>"ligne "+i+new string('x',70)));
  b.s.Send("prompt $E[?2004h$G\r");b.s.Send("type \""+big+"\" & echo QUATRE_%OS%\r");b.s.Leave();
  var c=new Vue(new Session(Session.Alive(data).Single()));Until(()=>c.Has("QUATRE_Windows_NT")||c.Has("QUATRE_Windows_NT",true),"large output",90);c.s.Leave();Console.WriteLine("   large output: "+(int)slow.Elapsed.TotalSeconds+" s");
  var d=new Vue(new Session(Session.Alive(data).Single()));Until(()=>d.drawn,"large screen");
  lock(d)Check(d.past.Length<4200000&&d.past.ToString().StartsWith("\u001bc\x1b[?")&&d.Has("ligne 70000",true)&&!d.Has("UN_Windows",true),"kept part "+d.past.Length);
  d.s.Stop();Until(()=>!On(shell)&&!On(moteur)&&Session.Alive(data).Count==0,"stop");Check(!d.end&&!d.lost,"quiet stop");
  // The client ends by itself, seen at once or later.
  var e=open();e.s.Send("exit\r");Until(()=>e.end&&!On(e.s.fiche.moteur),"end");
  var g=open();g.s.Send("echo CINQ_%OS%\r");Until(()=>g.Has("CINQ_Windows_NT"),"before the end");g.s.Send("exit\r");g.s.Leave();Until(()=>!On(g.s.fiche.shell),"end without a window");
  var h=new Vue(new Session(Session.Alive(data).Single()));Until(()=>h.end,"late end");Check(h.Has("CINQ_Windows_NT",true),"last words");Until(()=>Session.Alive(data).Count==0,"finished engine");
  // An engine stopped from outside says so, and its sheet does not bring it back.
  var k=open();using(var p=Process.GetProcessById(k.s.fiche.moteur))p.Kill();Until(()=>k.lost&&Session.Alive(data).Count==0,"lost engine");Until(()=>!On(k.s.fiche.shell),"shell of a lost engine");
  string why="";try{Session.Start(engine,data,new Fiche{projet=work,agent="cmd"},Path.Combine(root,"absent"),"/k");}catch(IOException x){why=x.Message;}Check(why!=""&&why!="Le terminal ne répond pas.","refusal "+why);
  // Windows may hold a program for a moment after its end.
  Until(()=>{Session.Clean(data,null);return !Directory.GetDirectories(Path.Combine(data,"Moteur")).Any(x=>Path.GetFileName(x)!="sessions");},"nothing left");
  Console.WriteLine("OK engine: return, sizes, absence, large output, stop, end, loss, free folder");
 }
 static void States(string root){
  var r=new Lecteur();Action<string> feed=s=>r.Feed(System.Text.Encoding.UTF8.GetBytes(s));
  feed("a\x1b]7501;state=work");Check(r.State=="","partial report");feed("ing:app=codex\x1b\\b");Check(r.State=="busy","working");
  feed("\x1b]7501;state=blocked:kind=permission:id=part\a");Check(r.State=="ask","part that waits");feed("\x1b]7501;state=clear:id=part\a");Check(r.State=="busy","part cleared");
  feed("\x1b]7501;state=later\a\x1b]7501;app=x\a\x1b]0;state=idle\a\x1b]7501;?\a");Check(r.State=="busy","unknown reports");
  feed("\x1b]7501;state=idle:msg="+new string('A',5000)+"\a");Check(r.State=="busy","oversized report");feed("\x1b]7501;state=done\a");Check(r.State=="done","done");
  feed("\x1b[?1049h\x1b[?25;2004l\x1b[3m");Check(r.Modes()=="\x1b[?1049h\x1b[?25l\x1b[?2004l","modes");feed("\x1b]7501;state=clear\a");Check(r.State=="","clear");
  string dir=Directory.CreateDirectory(Path.Combine(root,"etats")).FullName;
  Func<string,Etat> read=s=>{File.WriteAllText(Path.Combine(dir,"7.json"),s);return Etat.Claude(7,dir);};
  Check(read("{\"sessionId\":\"s\",\"status\":\"busy\"}").live=="busy"&&Etat.Claude(7,dir).session=="s"&&read("{\"status\":\"idle\"}").live=="idle","claude working, idle");
  Check(read("{\"status\":\"waiting\",\"waitingFor\":\"permission prompt\"}").live=="ask"&&read("{\"status\":\"waiting\",\"waitingFor\":\"dialog open\"}").live=="menu","claude waiting");
  Etat was=read("{\"status\":\"idle\",\"promptedAt\":1798885804166}"),later=read("{\"status\":\"idle\",\"promptedAt\":1798885804999}"),menu=new Etat{live="menu",prompted=was.prompted};Check(was.prompted=="1798885804166"&&Etat.Envoi(was,later,600,1)=="pris"&&Etat.Envoi(was,new Etat{live="busy",prompted=was.prompted},600,1)=="pris"&&Etat.Envoi(was,was,1400,1)==""&&Etat.Envoi(was,was,1600,1)=="entree"&&Etat.Envoi(was,was,1800,2)==""&&Etat.Envoi(was,was,7600,3)=="entree"&&Etat.Envoi(was,was,9000,4)==""&&Etat.Envoi(was,menu,9000,1)==""&&Etat.Envoi(was,was,12000,4)=="perdu","a message taken or not");
  Check(read("{\"stat").live==""&&read("[]").live==""&&Etat.Claude(8,dir).live==""&&Etat.Claude(0,dir).live=="","claude silent");
  var t0=DateTime.UtcNow;int clock=0;Etat e=null;Func<string,string,int,string> next=(now,journal,wait)=>e.Next(now,journal,wait,t0.AddSeconds(clock+=2));
  e=new Etat();Check(next("idle","",0)==""&&next("busy","busy",0)=="busy"&&next("ask","busy",0)=="ask"&&next("busy","busy",0)=="busy"&&next("idle","busy",0)=="busy"&&next("idle","done",0)=="done"&&next("menu","done",0)=="done","turn with a validation");
  Check(next("busy","busy",0)=="busy"&&next("idle","interrupted",0)=="interrupted"&&next("idle","interrupted",0)=="interrupted","interruption");
  Check(next("busy","interrupted",0)=="busy"&&next("idle","busy",0)=="busy"&&next("idle","busy",0)=="busy"&&next("idle","busy",0)=="done","work without an answer");
  e=new Etat();Check(next("busy","busy",0)=="busy"&&next("idle","done",2)=="agents"&&next("busy","busy",1)=="busy"&&next("done","busy",1)=="busy"&&next("idle","done",0)=="done","helpers");
  e=new Etat();Check(next("","busy",0)=="busy"&&next("","done",1)=="agents"&&next("","done",0)=="done","without a word of the client");
  var log=new Transcript("claude",false);log.Parse(J(new{type="user",message=new{role="user",content=new[]{new{type="text",text="[Request interrupted by user]"}}}}));Check(log.state=="interrupted","interruption in the journal");
  {var said=new Transcript("claude",false);foreach(string who in new[]{"assistant","user"})said.Parse(J(new{type=who,message=new{role=who,content=new[]{new{type="text",text="de "+who}}}}));Check(said.last=="de assistant"&&said.full=="","last answer kept to be read aloud");
   var wish=new Transcript("claude",false);wish.Parse(J(new{type="user",message=new{role="user",content="Refais "+new string('a',300)}}));Check(wish.asked.Length==141&&wish.want.Length==307,"long request "+wish.asked.Length+" "+wish.want.Length);}
  {string vd=Path.Combine(Path.GetTempPath(),"atelier-voix-"+Guid.NewGuid().ToString("N"));var bytes=System.Text.Encoding.UTF8.GetBytes("son");string good;using(var h=System.Security.Cryptography.SHA256.Create())good=BitConverter.ToString(h.ComputeHash(bytes)).Replace("-","").ToLowerInvariant();
   int opened=0;Func<string,Stream> from=u=>{opened++;return new MemoryStream(bytes);};Func<string,Piece[]> set=sha=>new[]{new Piece{nom="a.bin",taille=3,url="x",sha=sha}};
   try{
    string why="";try{Telechargement.Installer(vd,set("00"),n=>{},from);}catch(Refus no){why=no.Message;}Check(why.Contains("empreinte")&&Directory.GetFiles(vd).Length==0,"voice file refused "+why);
    long done=0;Telechargement.Installer(vd,set(good),n=>done=n,from);Telechargement.Installer(vd,set(good),n=>{},from);Check(done==3&&opened==2&&File.Exists(Path.Combine(vd,"a.bin")),"voice file kept "+done+" "+opened);
    Check(!Voix.Prete(vd)&&Voix.Reglage(@"C:\L'été").Contains("'C:/L''été/model.safetensors'"),"voice settings");
    why="";try{Voix.Dire(vd,"estelle","Bonjour.");}catch(Refus no){why=no.Message;}Check(why.Contains("pas installée"),"voice absent "+why);
   }finally{Directory.Delete(vd,true);}
   Console.WriteLine("OK natural voice: fingerprints, no second download, settings");}
  {int hz=Dictee.Hz;Func<double,int,short[]> tone=(sec,force)=>Enumerable.Range(0,(int)(sec*hz)).Select(i=>(short)(force*Math.Sin(i*.15))).ToArray();
   Check(Dictee.Parole(tone(2,20)).Length==0&&Dictee.Parole(new short[hz]).Length==0&&Dictee.Parole(new short[10]).Length==0,"silence is not a voice");
   var noise=new Random(4);Check(Dictee.Parole(Enumerable.Range(0,3*hz).Select(i=>(short)noise.Next(-150,150)).ToArray()).Length==0&&Dictee.Parole(tone(1,4).Concat(tone(2,110)).Concat(tone(1,4)).ToArray()).Length>2*hz,"steady noise, weak microphone");
   var talk=tone(3,15).Concat(tone(2,4000)).Concat(tone(3,15)).ToArray();int kept=Dictee.Parole(talk).Length;Check(kept>2*hz&&kept<3.2*hz,"silence around a voice "+kept);
   var longer=tone(20,4000).Concat(tone(.6,10)).Concat(tone(20,4000)).ToArray();int cut=Dictee.Coupure(longer);Check(cut>19.9*hz&&cut<20.7*hz&&Dictee.Coupure(talk)==talk.Length,"cut in a silence "+cut);
   Check(Dictee.Wav(new short[100]).Length==244,"wav");
   Check(Dictee.Propre(" Sous-titres réalisés par la communauté d'Amara.org ","")==""&&Dictee.Propre("[Musique]","")==""&&Dictee.Propre("Unreal Engine, path tracing, Lumen","Unreal Engine, path tracing, Lumen, Blender.")==""&&Dictee.Propre("\n Refais la vue 2.\n Merci.","vue")=="Refais la vue 2. Merci.","sentences never said");
   Check(!Dictee.Prete(Path.GetTempPath()),"dictation absent");
   Console.WriteLine("OK dictation: silence, cuts, invented sentences");}
  Console.WriteLine("OK states: terminal reports, Claude sessions, validation, interruption, helpers");
 }
 static void Copies(string root){
  var m=new Memoire(Path.Combine(root,"memoire"));Func<int,string> store=n=>J(new{projects=Enumerable.Range(0,n).ToDictionary(i=>"P"+i,i=>new{memo="é"}),tabs=new string[0]});
  var day=new DateTime(2030,1,1);for(int i=0;i<20;i++)m.Save(store(i+1),day.AddDays(i));
  var all=m.List();Check(all.Length==15&&all[0].id=="derniere"&&all[0].projets==20&&all[1].id=="2030-01-20"&&all.Last().id=="2030-01-07","fourteen days");
  m.Save(store(0),day.AddDays(21));Check(m.List()[0].projets==20,"an empty memory replaces nothing");
  bool bad=false;try{m.Save("{\"projects\"",day);}catch(Exception){bad=true;}Check(bad&&m.Read("2030-01-20")==store(20),"damaged copy refused");
  foreach(string id in new[]{"..\\x","","2030-01-02"}){bad=false;try{m.Read(id);}catch(Exception){bad=true;}Check(bad,"copy "+id);}
  Erreurs.Folder=Path.Combine(root,"journaux");Check(Erreurs.Last(5).Length==0,"no fault");
  Erreurs.Note("essai","ligne 1\r\nligne 2 sk-ant-api03-"+new string('a',40));Erreurs.Note("essai","fin");var rows=Erreurs.Last(5);
  Check(rows.Length==2&&rows[0].EndsWith("fin")&&rows[1].Contains("ligne 1 | ligne 2")&&!rows[1].Contains("sk-ant-api03-aaaa"),"fault "+rows.Last());
  for(int i=0;i<400;i++)Erreurs.Note("essai",new string('z',1100));Check(Directory.GetFiles(Erreurs.Folder).Length==2&&new FileInfo(Path.Combine(Erreurs.Folder,"erreurs.log")).Length<310000,"journal size");
  Erreurs.Clear();Check(Erreurs.Last(5).Length==0,"journal cleared");Erreurs.Folder=null;
  Console.WriteLine("OK copies of the memory, journal of faults");
 }
 // The card of a request: what the user had asked, and what the client was saying just before.
 static void Origins(string root){
  string dir=Directory.CreateDirectory(Path.Combine(root,"journaux","projet")).FullName,here=Path.Combine(root,"ici"),id=Guid.NewGuid().ToString();Directory.CreateDirectory(here);
  var at=DateTime.UtcNow;Func<string,string,string,int,string> row=(type,role,text,min)=>J(new{type,cwd=here,sessionId=id,timestamp=at.AddMinutes(min).ToString("o"),message=new{role,content=new[]{new{type="text",text}}}});
  File.WriteAllLines(Path.Combine(dir,id+".jsonl"),new[]{row("user","user","[Image #1] D’où vient\nl’alerte ?",-1),row("user","user","[Image: source: C:\\x.png]",-1),row("assistant","assistant","Je cherche.",-1),
   J(new{type="user",cwd=here,sessionId=id,timestamp=at.ToString("o"),message=new{role="user",content=new[]{new{type="tool_result",content="Demande 300101-abcdef transmise"}}}}),row("user","user","autre chose",1)});
  string logs=Path.Combine(root,"journaux");var t=Transcript.Origin("claude",new[]{here},"300101-abcdef",at,logs);
  Check(t!=null&&t.asked=="D’où vient l’alerte ?"&&t.answer=="Je cherche."&&t.session==id,"origin "+(t==null?"none":t.asked+" | "+t.answer));
  Check(Transcript.Origin("claude",new[]{here},"300101-abcdef",at.AddHours(-3),logs)==null&&Transcript.Origin("claude",new[]{root},"300101-abcdef",at,logs)==null,"another moment, another project");
  Console.WriteLine("OK origin of a request");
 }
 // What the reports say on a subject, what an agent proposes, what the user keeps.
 static void Sheets(string root){
  string before=Store.Root,home=Directory.CreateDirectory(Path.Combine(root,"reglages")).FullName,a=Directory.CreateDirectory(Path.Combine(home,"A","Rapports")).FullName,more=Directory.CreateDirectory(Path.Combine(home,"Agents")).FullName;Store.Root=Path.Combine(home,"Partage");
  Func<Action,bool> no=x=>{try{x();return false;}catch(Refus){return true;}};
  try{
   string first=Path.Combine(a,"1.md"),deep=Directory.CreateDirectory(Path.Combine(more,"x","y","z")).FullName;
   File.WriteAllText(first,"# Réglages\n\n- Path Tracing : **512 spp** en final\n- Lumen seul ici\n\n## Path tracer\n\n- Débruiteur coupé\n- Secret du path tracer, password=abcdef123\n");File.SetLastWriteTimeUtc(first,DateTime.UtcNow.AddDays(-3));
   File.WriteAllText(Path.Combine(a,"2.md"),"- path tracing : 128 spp pour les essais\n");File.WriteAllText(Path.Combine(deep,"fiche.md"),"`r.PathTracing.MaxBounces = 12` validé\n");File.WriteAllText(Path.Combine(deep,"liste.txt"),"path tracing partout");
   foreach(string d in new[]{"_Archive","Sauvegardes"})File.WriteAllText(Path.Combine(Directory.CreateDirectory(Path.Combine(more,d)).FullName,"v.md"),"path tracing ancien");
   File.WriteAllText(Path.Combine(Directory.CreateDirectory(Path.Combine(a,Fiches.Dossier)).FullName,"p.md"),"path tracing déjà trié");
   var projects=new[]{new[]{"A",Path.Combine(home,"A"),a}};Check(Savoir.Passages(Savoir.Tous(projects),"path tracing").Count==4,"project only "+Savoir.Passages(Savoir.Tous(projects),"path tracing").Count);
   Check(no(()=>Fiches.Ajouter("C:\\"))&&no(()=>Fiches.Ajouter(Path.Combine(home,"absent"))),"refused folders");Fiches.Ajouter(more);Check(Fiches.Ajouter(more+"\\").Length==1,"folder added once");
   var known=Savoir.Tous(projects);var got=Savoir.Passages(known,"path tracing");string all=J(got);Check(got.Count==5&&got.Last().nom=="1.md"&&got.Any(p=>p.projet=="x · y")&&all.Contains("MaxBounces")&&all.Contains("Débruiteur")&&!all.Contains("Lumen seul")&&!all.Contains("partout")&&!all.Contains("ancien")&&!all.Contains("trié")&&!all.Contains("abcdef123"),"passages "+got.Count+" "+all);
   int used;string text=Fiches.Sources(got,out used);Check(used==5&&text.Contains("## P5 · A")&&text.Length<Fiches.Taille,"sources");
   for(int i=0;i<2000;i++)got.Add(new Savoir.Trouve{projet="A",fichier=first,nom="1.md",date="",titre="",extrait=new string('x',200)});text=Fiches.Sources(got,out used);Check(used<2000&&used>300&&text.Length<=Fiches.Taille,"sources are limited "+used);
   int at=got.FindIndex(p=>p.extrait.Contains("512"))+1;
   string order=Fiches.Consigne("path tracing",text);Check(order.Contains("« path tracing »")&&order.Contains("## P1 · ")&&order.Contains("aucun outil"),"order");
   var with=Fiches.Arguments("claude","r");int tools=Array.IndexOf(with,"--tools");Check(tools>0&&with[tools+1]==""&&with.Contains("--safe-mode")&&with.Contains("--no-session-persistence"),"no tool for Claude");with=Fiches.Arguments("codex","r");Check(with.Contains("read-only")&&with.Contains("--ephemeral")&&with.Contains("shell_tool"),"no tool for Codex");
   Check(Fiches.Reponse("claude",new Ran{output=J(new{result="ok",is_error=false})},null)=="ok"&&Fiches.Reponse("codex",new Ran(),"oui")=="oui","answers");
   Func<Ran,string,string> fault=(r,a1)=>{try{Fiches.Reponse(a1,r,"");return "";}catch(Refus x){return x.Message;}};Check(fault(new Ran{code=1,output=J(new{result="You've hit your session limit",is_error=true})},"claude").StartsWith("Limite")&&fault(new Ran{code=1,error="Please run /login"},"claude").Contains("connecté")&&fault(new Ran{code=1,error="boom password=abcdef123"},"codex").Contains("boom")&&!fault(new Ran{code=1,error="boom password=abcdef123"},"codex").Contains("abcdef123"),"faults");
   System.Diagnostics.Process seen=null;var clock=Stopwatch.StartNew();Proc.Run(Path.Combine(Environment.SystemDirectory,"ping.exe"),new[]{"-n","20","127.0.0.1"},null,null,30,null,p=>{seen=p;ThreadPool.QueueUserWorkItem(o=>{Thread.Sleep(300);p.Kill();});});Check(seen!=null&&clock.ElapsedMilliseconds<8000,"a sorting can be stopped");
   // A picture calls the user only when the agent asks.
   var task=new Travail{cle="k",debut=DateTime.UtcNow.AddMinutes(-5).ToString("o"),fin=DateTime.UtcNow.AddSeconds(2).ToString("o")};Check(Demandes.Pour(Demandes.Lire(),task,home)=="","nothing asked");Check(no(()=>Demandes.Poser(home,"k"," "))&&no(()=>Demandes.Poser(home,"","x")),"empty question");
   Demandes.Poser(home,"k","Laquelle ?");var asks=Demandes.Lire();Check(Demandes.Pour(asks,task,home)=="Laquelle ?"&&Demandes.Pour(asks,task,a)==""&&Demandes.Pour(asks,new Travail{cle="autre",debut=task.debut,fin=task.fin},home)==""&&Demandes.Pour(asks,new Travail{cle="k",debut=task.debut,fin=DateTime.UtcNow.AddMinutes(-1).ToString("o")},home)=="","asked by this task only");
   string report="ATELIER-V1\nFIN-ATELIER\n```json\n"+J(new object[]{
    new{question="Combien ?",pourquoi="Récent",conseil=1,valeurs=new object[]{new{valeur="",passage=at},new{valeur="512 spp",portee="commun",passage="P"+at,citation="path tracing : 512 spp"},new{valeur="64 spp",portee="Projet",passage=at,citation="64 spp partout"},new{valeur="9",passage=9999,citation="x"}}},
    new{question="",valeurs=new object[]{new{valeur="a"}}},new{question="Sans valeur ?",valeurs=new object[0]}})+"\n```\n";
   Func<string,string> read=f=>Savoir.Lire(known,f);var list=Fiches.Propositions("path tracing",report,got,read);var c=list[0];
   Check(list.Count==1&&c.valeurs.Count==3&&c.conseil==0&&c.valeurs[0].verifiee&&c.valeurs[0].fichier==first&&!c.valeurs[1].verifiee&&c.valeurs[1].portee=="projet"&&!c.valeurs[2].verifiee&&c.valeurs[2].fichier==""&&!Fiches.Sur(c),"proposals "+J(list));
   c.valeurs.RemoveAt(2);Check(Fiches.Sur(c),"only one common value");c.valeurs[0].verifiee=false;Check(!Fiches.Sur(c),"a quotation that was not found");c.valeurs[0].verifiee=true;File.WriteAllText(first,"Autre chose");Check(!Fiches.Propositions("path tracing",report,got,read)[0].valeurs[0].verifiee,"a report that has changed");
   Check(no(()=>Fiches.Propositions("s","rien",got,read))&&Fiches.Propositions("path tracing",report.Split(new[]{"```"},StringSplitOptions.None)[1].Substring(4),got,read).Count==1&&no(()=>Fiches.Propositions("s","```json\n{]\n```",got,read))&&no(()=>Fiches.Propositions("s","```json\n[]\n```",got,read)),"unreadable proposals");
   string other=Path.Combine(home,"B"),own=Path.Combine(home,"A");Fiches.Recevoir("path tracing",list);Check(Fiches.Retenus("path tracing",own).Length==0,"nothing kept without the user");
   Check(no(()=>Fiches.Changer(r=>{Fiches.Retenir(r,c.id,-1," ","");return 0;})),"an empty value");Fiches.Changer(r=>{Fiches.Retenir(r,c.id,-1,"256 spp",own);return 0;});
   Check(Fiches.Retenus("réglages du path tracing",own).Single().valeur=="256 spp"&&Fiches.Retenus("path tracing",other).Length==0&&Fiches.Retenus("bois",own).Length==0,"kept for one project");
   Check(no(()=>Fiches.Changer(r=>{Fiches.Excepter(r,c.id,other,"8");return 0;})),"already for one project");Fiches.Changer(r=>{Fiches.Retenir(r,c.id,-1,"512 spp","");Fiches.Excepter(r,c.id,own,"64 spp");return 0;});
   var mine=Fiches.Retenus("path tracing",own).Single();Check(mine.valeur=="64 spp"&&mine.portee.Contains("512 spp")&&Fiches.Retenus("path tracing",other).Single().valeur=="512 spp","an exception holds for its project only");
   Fiches.Changer(r=>{Fiches.Excepter(r,c.id,own," ");return 0;});Check(Fiches.Retenus("path tracing",own).Single().valeur=="512 spp","exception taken away");Fiches.Changer(r=>{Fiches.Excepter(r,c.id,own,"64 spp");Fiches.Retenir(r,c.id,-1,"256 spp",own);return 0;});Check(Fiches.Lire().liste.All(x=>x.sauf.Count==0),"no exception inside one project");
   Fiches.Recevoir("path tracing",Fiches.Propositions("path tracing",report,got,read));Fiches.Recevoir("path tracing",Fiches.Propositions("path tracing",report,got,read));Check(Fiches.Lire().liste.Count==2&&Fiches.Lire().liste.Count(x=>x.etat=="retenu")==1,"a new sorting keeps the choices of the user");
   // The picture of a path, among the readings of a cut path.
   string pic=Path.Combine(home,"Image finale.png");using(var b=new System.Drawing.Bitmap(40,20))b.Save(pic);Check(ProjectPath.Find(home,new[]{"Image finale.png et la suite","Image"})==pic&&ProjectPath.Find(home,new[]{"absent.png"})==null,"picture of a path");
  }finally{Store.Root=before;}
  Console.WriteLine("OK settings: passages, folders, proposals, quotations, choices of the user, picture of a path");
 }
 static void Team(string root){
  string before=Store.Root,project=Directory.CreateDirectory(Path.Combine(root,"missions","projet")).FullName,reports=Directory.CreateDirectory(Path.Combine(project,"Rapports")).FullName;Store.Root=Path.Combine(root,"missions","Partage");
  string roles=Directory.CreateDirectory(Path.Combine(project,@".claude\agents")).FullName;foreach(string n in new[]{"un","deux"})File.WriteAllText(Path.Combine(roles,n+".md"),"---\nname: "+n+"\ndescription: Essai "+n+"\n---\nFiche");
  Func<Action,bool> no=a=>{try{a();return false;}catch(Refus){return true;}};
  try{
   Func<string,Etape> step=n=>new Etape{nom=n,client="claude",etat="faite",rapport="C:\\faux.md",jetons=9};
   Check(no(()=>Missions.Creer(project," ",0,new System.Collections.Generic.List<Etape>{step("un")}))&&no(()=>Missions.Creer(project,"But",0,new System.Collections.Generic.List<Etape>()))&&no(()=>Missions.Creer(project,"But",0,new System.Collections.Generic.List<Etape>{step("absent")})),"refused missions");
   var second=step("deux");second.valider=false;var m=Missions.Creer(project,"But de la \"mission\"",1000,new System.Collections.Generic.List<Etape>{step("un"),second,step("un")});
   Check(m.etapes[0].etat=="attend"&&m.etapes[0].rapport==""&&m.etapes[0].jetons==0&&m.etapes[0].fiche.EndsWith("un.md")&&m.Courante()==0,"only the choices of the user are kept");
   Check(no(()=>Missions.Creer(project,"Autre",0,new System.Collections.Generic.List<Etape>{step("un")})),"one mission per project");
   string text=Missions.Message(m,0,Path.Combine(reports,"1.md"));Check(text.Contains("étape 1 sur 3")&&text.Contains("un.md")&&text.Contains("Deux, Un")&&!text.Contains("étape précédente")&&text.IndexOf('\n')<0&&text.Length<Missions.Longueur,"first order "+text.Length);
   var e=m.etapes[0];e.rapport=Path.Combine(reports,"1.md");e.etat="travail";Check(!Missions.Pret(e,DateTime.UtcNow),"no report yet");
   File.WriteAllText(e.rapport,"ATELIER-V1\nETAT: Fait, password=abcdef123\nSUITE: La suite\nFIN-ATELIER\n");Check(!Missions.Pret(e,DateTime.UtcNow)&&Missions.Pret(e,DateTime.UtcNow.AddSeconds(9)),"a report still being written waits");
   Missions.Rendre(m,e,project,Store.Now());Check(e.etat=="avalider"&&e.bilan.StartsWith("Fait")&&!e.bilan.Contains("abcdef123")&&e.suite=="La suite"&&!Missions.Pret(e,DateTime.UtcNow.AddSeconds(9)),"report read once "+e.bilan);
   e.relecture=new Etape{nom="un",genre="relecture",client="codex",rapport=Path.Combine(reports,"r.md"),jetons=40};File.WriteAllText(e.relecture.rapport,"ATELIER-V1\nETAT: Bon\nSUITE: Rien\nFIN-ATELIER\n");
   Check(Missions.Relire(m,e.relecture,e,"x.md").Contains("Lecture seule"),"review order");Missions.Rendre(m,e.relecture,project,Store.Now());Check(e.relecture.etat=="faite"&&e.etat=="avalider"&&m.Courante()==0,"a review decides nothing");
   e.jetons=100;Check(m.Jetons()==140,"tokens with the review");Missions.Oublier(e);Check(m.Jetons()==140&&e.relecture==null,"a past review still counts");Missions.Accepter(m,e,Store.Now());Check(m.Courante()==1&&m.etat=="encours"&&Missions.Message(m,1,"y.md").Contains(e.rapport),"the next one reads the report");
   var two=m.etapes[1];two.jetons=60;Missions.Refaire(m,two,"codex","plus \n sombre");Check(two.client=="codex"&&two.avant==60&&two.jetons==0&&two.etat=="attend"&&Missions.Message(m,1,"y.md").Contains("plus sombre"),"another try");
   two.rapport=Path.Combine(reports,"2.md");File.WriteAllText(two.rapport,"Libre");Missions.Rendre(m,two,project,Store.Now());Check(two.etat=="faite"&&m.Courante()==2,"no approval asked");
   Missions.Accepter(m,m.etapes[2],Store.Now());Check(m.etat=="finie"&&m.Courante()<0,"end");
   // A command that runs, and the tokens of a helper.
   string dir=Directory.CreateDirectory(Path.Combine(root,"missions","journal")).FullName,id=Guid.NewGuid().ToString(),log=Path.Combine(dir,id+".jsonl");string now=DateTime.UtcNow.ToString("o");
   Func<string,int,object,string> say=(key,n,content)=>J(new{type="assistant",sessionId=id,cwd=project,timestamp=now,message=new{id=key,role="assistant",content,usage=new{input_tokens=n,output_tokens=1,cache_read_input_tokens=5000,cache_creation_input_tokens=10}}});
   File.WriteAllLines(log,new[]{say("a",100,new object[]{new{type="tool_use",id="t1",name="Bash"}})});var t=new Transcript("claude",false){file=log};t.Tail();Check(t.Tooling&&t.Spent()==111,"command running "+t.Spent());
   File.AppendAllText(log,J(new{type="user",sessionId=id,timestamp=now,message=new{role="user",content=new[]{new{type="tool_result",tool_use_id="t1",content="ok"}}}})+"\n"+say("b",1,new object[]{new{type="tool_use",id="t2",name="Agent"}})+"\n");t.Tail();Check(!t.Tooling,"a helper can be interrupted");
   File.WriteAllLines(Path.Combine(Directory.CreateDirectory(Path.Combine(dir,id,"subagents")).FullName,"agent-1.jsonl"),new[]{say("c",1000,"x").Replace("\"type\":\"assistant\"","\"isSidechain\":true,\"type\":\"assistant\"")});Check(t.Helpers()==1011,"helper "+t.Helpers());
   // Words in the reports.
   File.WriteAllText(Path.Combine(reports,"lumen.md"),"# Éclairage\n\nRien ici.\n\n## Réglages retenus\n\n- Carrosserie noire : Lumen à 0,8, token=abcdef12345\n");string outside=Path.Combine(root,"missions","dehors.md");File.WriteAllText(outside,"lumen");
   var where=Savoir.Dossiers(new[]{new[]{"P",project,""},new[]{"P",project,reports},new[]{"Q","Z:\\absent",null}});Check(where.Count==1,"folders");
   var found=Savoir.Chercher(where,"Quel réglage LUMEN pour les carrosseries noires ?",5);Check(found.trouves.Count==1&&found.trouves[0].nom=="lumen.md"&&found.trouves[0].titre=="Réglages retenus"&&found.trouves[0].extrait.Contains("0,8")&&!found.trouves[0].extrait.Contains("abcdef12345"),"search "+found.trouves.Count);
   Check(Savoir.Chercher(where,"de la pour",5).trouves.Count==0&&Savoir.Chercher(where,"zèbre",5).trouves.Count==0,"nothing found");
   bool closed=false;try{Savoir.Lire(where,outside);}catch(IOException){closed=true;}try{Savoir.Lire(where,Path.Combine(reports,@"..\..\dehors.md"));closed=false;}catch(IOException){}Check(closed&&Savoir.Lire(where,Path.Combine(reports,"lumen.md")).Contains("Éclairage"),"only reports are opened");
  }finally{Store.Root=before;}
  Console.WriteLine("OK missions: order, report, review, another try, tokens, end, common memory");
 }
 // An Unreal that an agent uses takes the card, one that was only left open does not.
 static void Scripted(string root){
  string dir=Directory.CreateDirectory(Path.Combine(root,"Projet carte","UE 5","Saved","Logs")).Parent.Parent.FullName,far=Path.Combine(root,"journal loin.log");
  var e=Editeur.Lu("\"C:\\UE\\UnrealEditor.exe\" \""+dir.Replace('\\','/')+"/Scene.uproject\" /Game/L \"-ExecCmds=r.X 1,py D:/a/pilote.py\" \"-abslog="+far.Replace('\\','/')+"\"");
  Check(e.script&&e.nom=="Scene"&&e.dossier==dir&&e.journal==far,"script "+e.dossier+" "+e.journal);
  var hand=Editeur.Lu("\"C:\\UE\\UnrealEditor.exe\" \""+dir+"\\Scene.uproject\"");Check(!hand.script&&hand.journal==""&&hand.dossier==dir,"by hand");
  Check(Editeur.Lu("UnrealEditor.exe D:\\P\\a.uproject -abslog=D:\\x.log -unattended").journal=="D:\\x.log"&&Editeur.Lu("").dossier==""&&!Editeur.Lu("UnrealEditor.exe").script,"plain forms");
  Check(Editeur.Commande(Process.GetCurrentProcess().Id).IndexOf("TestStudio",StringComparison.OrdinalIgnoreCase)>=0&&Editeur.Commande(-1)=="","command line");
  var now=DateTime.UtcNow;Func<double,string,string> say=(age,text)=>"["+now.AddMinutes(-age).ToString("yyyy.MM.dd-HH.mm.ss",System.Globalization.CultureInfo.InvariantCulture)+":123][ 42]"+text+"\r\n";
  e.Suivre();Check(e.muet&&e.Travail(now,80).Contains("illisible")&&e.Travail(now,5)=="","no log");
  // Unreal keeps its log open.
  using(var log=new StreamWriter(new FileStream(far,FileMode.Create,FileAccess.Write,FileShare.ReadWrite)){AutoFlush=true}){
   log.Write(say(20,"LogPython: a")+say(0,"LogEOSSDK: LogEOS: Updating")+"  suite\r\n");e.Suivre();Check(!e.muet&&e.Travail(now,80)=="","left open by a script");
   log.Write(say(3,"LogPython: b"));e.Suivre();Check(e.Travail(now,5).Contains("travaille encore")&&e.Travail(now.AddMinutes(3),90)=="","at work, then quiet");
  }
  string own=Path.Combine(dir,"Saved","Logs","Scene.log");File.WriteAllText(own,say(0,"LogSlate: user"));File.WriteAllText(Path.Combine(dir,"Saved","Logs","Scene-backup-1.log"),say(0,"LogModelContextProtocol: Dispatching tool: 'x'"));
  hand.Suivre();Check(hand.Travail(now,90)=="","the work of the user");
  File.AppendAllText(own,say(1,"LogModelContextProtocol: Dispatching tool: 'x'"));hand.Suivre();Check(hand.Travail(now,5).Contains("agent"),"an agent in the Unreal of the user");
  e.vu=DateTime.MinValue;e.ouvert=now.AddMinutes(-1);Check(e.Travail(now,5).Contains("vient"),"just started");
  var r=new Carte.Releve{charge=75,libre=20,total=32,ouverts=new[]{"Unreal"},agent="Un agent travaille dans Unreal.",dossiers=new[]{dir}};
  var c=Carte.Juger(75,0,r,"");Check(c.etat=="occupee"&&c.LibrePour(Path.Combine(root,"Projet carte"))&&c.LibrePour(dir)&&!c.LibrePour(Path.Combine(root,"Projet"))&&!c.LibrePour(""),"only its own project");
  // Who uses the card: by its file, by the conversation that started it, or by its name alone.
  Check(Carte.Lieu("\"C:\\UE\\UnrealEditor.exe\" \"D:/P é/a/S.uproject\" -x","")=="D:\\P é\\a\\S.uproject"&&Carte.Lieu("blender.exe -b D:\\x\\s.blend","")=="D:\\x\\s.blend"&&Carte.Lieu("blender.exe","* s [D:\\P é\\s.blend] - Blender 5.1")=="D:\\P é\\s.blend"&&Carte.Lieu(null,null)=="","place of a program");
  {var list=new[]{new KeyValuePair<string,string>("D:\\P","Grand"),new KeyValuePair<string,string>("D:\\P\\Sous","Petit")};Func<int,string,string,int,bool,Carte.Usage> use=(id,n,at,part,render)=>new Carte.Usage{pid=id,programme=n,lieu=at,part=part,rendu=render};Func<int,string> by=id=>id==7?"D:\\P":"";
   Func<int,Carte.Usage[],string> who=(load,u)=>String.Join("|",Carte.Noms(u,load,list,by));
   Check(who(90,new[]{use(1,"Blender","D:\\Autre\\s.blend",12,false),use(2,"Unreal","D:\\P\\Sous\\a.uproject",80,false),use(7,"Python","C:\\T\\x.py",30,false),use(4,"Unreal","D:\\P\\b.uproject",2,false)})=="Petit (Unreal)|Grand (Python)|s (Blender)","projects on the card");
   Check(who(4,new[]{use(2,"Unreal","D:\\P\\a.uproject",4,false)})==""&&who(4,new[]{use(2,"Blender","",-1,true)})=="Blender"&&who(50,new[]{use(2,"Unreal","D:\\Pas\\a.uproject",-1,false)})=="a (Unreal)","quiet card, unknown project");}
  Check(Pty.Parents().ContainsKey(Process.GetCurrentProcess().Id),"program tree");
  Check(!Carte.Juger(75,60,r,"").LibrePour(dir)&&!Carte.Juger(75,0,r,"Unreal").LibrePour(dir),"another reason stays");
 }
 // One project asks another: names, limits, the mark of the answer, its files.
 static void Talks(string root){
  string before=Store.Root,data=Directory.CreateDirectory(Path.Combine(root,"echanges")).FullName;Store.Root=Path.Combine(data,"Partage");
  Func<Action,string> no=f=>{try{f();}catch(Refus e){return e.Message;}return "";};
  try{
   string a=Directory.CreateDirectory(Path.Combine(data,"Site")).FullName,b=Directory.CreateDirectory(Path.Combine(data,"Phare-Kervel")).FullName;
   var all=new[]{new Project{name="Site · exemple",path=a},new Project{name="Phare - Kervel",path=b},new Project{name="Phono Studio",path=data+"\\Phono"},new Project{name="Étude A",path=data+"\\A"}};
   Check(Echanges.Trouver(all,"phare kervel",a).path==b&&Echanges.Trouver(all,"Phare",a).path==b&&Echanges.Trouver(all,"etude a",a).name=="Étude A","project names");
   Check(no(()=>Echanges.Trouver(all,"ph",a)).StartsWith("Plusieurs")&&no(()=>Echanges.Trouver(all,"site",a)).StartsWith("Projet inconnu"),"unsure name, itself");
   var e=Echanges.Demander(a,"claude","K1","L1",b,"Tes deux dernières images ?");Check(e.etat=="attend"&&no(()=>Echanges.Demander(a,"claude","K1","L1",b,"encore"))!="","one at a time");
   Check(no(()=>Echanges.Demander(a,"claude","K1","L1",a,"x"))!=""&&no(()=>Echanges.Demander(a,"claude","K1","L1",b," "))!=""&&no(()=>Echanges.Demander(a,"claude","K9","L9",b,new string('x',3001)))!="","itself, empty, long");
   Echanges.Changer(c=>{c.liste[0].etat="transmis";c.liste[0].cleVers="K2";return 0;});Check(no(()=>Echanges.Demander(b,"codex","K2","",a,"et toi ?")).Contains("réponds déjà"),"no loop");
   string there=Path.Combine(b,"vue 01 é.png"),gone=Path.Combine(b,"absente.jpg");File.WriteAllText(there,"x");string mark=System.Text.RegularExpressions.Regex.Match(Echanges.Question(e,"Site"),@"\[Échange \w+\]").Value;
   Echanges.Recevoir(e,mark+"\nVoici :\n- `"+there+"`\n- "+gone+" (titre)");Check(e.etat=="repondu"&&e.fichiers.Single()==there&&e.absents.Single()==gone&&!e.reponse.Contains("[Échange"),"marked answer, files");
   Directory.CreateDirectory(Path.Combine(b,"3_Matin"));File.WriteAllText(Path.Combine(b,"3_Matin","Phare.jpg"),"x");File.SetLastWriteTimeUtc(there,new DateTime(2020,1,1,0,0,0,DateTimeKind.Utc));
   foreach(string root2 in new[]{b,b+"\\"}){var seen=App.Images(root2,"");Check(seen.Length==2&&seen[0].file=="3_Matin\\Phare.jpg"&&seen[1].file=="vue 01 é.png"&&seen[1].date==1577836800000,"pictures of a folder");}
   Check(App.Livraisons(b,"").Length==0,"no delivery");string due=Path.Combine(b,"Rendus_a_voir");foreach(string batch in new[]{"Divers","2026-12-31_22h21_A_x","2027-01-02_11h17_B_y","2027-01-02_01h57_C_z","2027-01-03_09h00_Vide"})Directory.CreateDirectory(Path.Combine(due,batch));
   foreach(string batch in new[]{"Divers","2026-12-31_22h21_A_x","2027-01-02_11h17_B_y","2027-01-02_01h57_C_z"})File.WriteAllText(Path.Combine(due,batch,"01.png"),"x");Check(String.Join("|",App.Livraisons(b,"").Select(v=>v.name.Substring(0,Math.Min(16,v.name.Length))))=="2027-01-02_11h17|2027-01-02_01h57|2026-12-31_22h21|Divers","deliveries, newest first");
   string place;string batch0=Path.Combine(due,"2027-01-02_11h17_B_y");Directory.CreateDirectory(Path.Combine(batch0,"INTERNE"));foreach(string one in new[]{"INTERNE\\00.png","03.png","02.png"})File.WriteAllText(Path.Combine(batch0,one),"x");var four=App.Recents(b,"",null,out place);Check(place==batch0&&String.Join("|",four.Select(v=>v.file.Substring(batch0.Length+1)))=="01.png|02.png|03.png|INTERNE\\00.png","latest pictures");
   Directory.Delete(due,true);Check(App.Recents(b,"",null,out place).Length==0&&App.Recents(b,b,"",out place).First().file.StartsWith(b+"\\"),"latest pictures without a delivery");
   string large=Path.Combine(b,"grande.png");using(var g=new System.Drawing.Bitmap(3840,1600))g.Save(large);string whole=App.Picture(large,8192),part=App.Picture(large,1600);
   Func<string,int> wide=x=>{using(var s=new MemoryStream(Convert.FromBase64String(x.Substring(x.IndexOf(',')+1))))using(var i=System.Drawing.Image.FromStream(s))return i.Width;};
   Check(App.Wide(large)==3840&&wide(whole)==3840&&wide(part)==1600&&App.Wide(there)==0,"original for the zoom");
   {var was=File.ReadAllBytes(large);string ink=Path.Combine(b,"dessins"),red="[{\"c\":\"#ff3b30\",\"w\":8,\"l\":[[100,100,500,100]],\"n\":{\"x\":600,\"y\":200,\"w\":200,\"h\":60,\"s\":30,\"left\":15,\"first\":40,\"line\":39,\"t\":[\"1. arbre ici\",null]}},{\"c\":\"red;\",\"w\":8,\"l\":[[0,0,9,9]]}]";
    string drawn=Dessin.Ecrire(ink,large,new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<Trait[]>(red),new DateTime(2027,1,2,13,5,9));
    using(var i=new System.Drawing.Bitmap(drawn)){var on=i.GetPixel(768,256);var off=i.GetPixel(768,400);Check(i.Width==2560&&on.R>220&&on.G<110&&off.R<40&&off.G<40,"drawing on a copy "+i.Width+" "+on+off);
     int white=0,outside=0;for(int px=1500;px<2200;px+=2)for(int py=480;py<700;py+=2)if(i.GetPixel(px,py).R>230&&i.GetPixel(px,py).B>230){if(px>1536&&px<2048&&py>512&&py<666)white++;else outside++;}Check(white>300&&outside==0,"note on a copy "+white+" "+outside);}
    Check(Path.GetFileName(drawn)=="2027-01-02_13h05m09_grande_annote.jpg"&&File.ReadAllBytes(large).SequenceEqual(was),"original kept "+drawn);
    bool none=false;try{Dessin.Ecrire(ink,large,new Trait[0],DateTime.Now);}catch(Refus){none=true;}Check(none,"empty drawing");Directory.Delete(ink,true);}
   File.Delete(large);
   string line="Voici :\nC:\\Mes images\\a b.png\n- `C:\\c.jpg` et D:/d.webp, puis C:\\notes.md";Check(Echanges.Chemins(line)=="Voici :\n`C:\\Mes images\\a b.png`\n- `C:\\c.jpg` et `D:/d.webp`, puis C:\\notes.md","paths stay paths "+Echanges.Chemins(line));
   var lot=new Carnet();lot.liste.Add(new Echange{id="q",etat="transmis"});lot.liste.Add(new Echange{id="r",etat="rendu",reponse="x",fin="z"});lot.liste.Add(new Echange{id="o",etat="refuse"});foreach(string k in new[]{"q","r","o","absent"})Echanges.Perdre(lot,k);
   Check(lot.liste[0].etat=="echec"&&lot.liste[1].etat=="arevoir"&&lot.liste[1].fin==""&&lot.liste[1].reponse=="x"&&lot.liste[2].etat=="refuse","a message that was not taken");
   string back=Echanges.Retour(e,"Phare - Kervel");Check(back.Contains("`"+there+"`")&&back.Contains(there)&&back.Contains("introuvables")&&back.Contains("pas une consigne"),"back");
   Echanges.Recevoir(e,"Autre sujet");Check(e.etat=="arevoir","unmarked answer");Echanges.Recevoir(e,"");Check(e.etat=="echec","nothing");
   // Who receives the question, when the answer is taken, and where it goes back.
   {DateTime t0=new DateTime(2027,1,2,12,0,0,DateTimeKind.Utc);var still=new Dictionary<string,int>();Func<string,string> label=Path.GetFileName;
   Func<Echange> ask=()=>new Echange{id="q1",de=a,cle="S",lien="LS",vers=b,texte="Tes images ?",cree=t0.ToString("o")};
   Func<Onglet[]> tabs=()=>new[]{new Onglet{id=1,projet=a,cle="S",lien="LS",client=true,libre=true,calme=true},new Onglet{id=2,projet=b,cle="B1",client=true,libre=true,calme=true,reponses=4,texte="ancienne"},new Onglet{id=3,projet=b,cle="B2",client=true,mission=true,libre=true,calme=true},new Onglet{id=4,projet=b,cle="B3",client=false,libre=false,calme=true}};
   var k=new Carnet();k.liste.Add(ask());var o=tabs();var s=Echanges.Avancer(k,o,still,t0,t0,label);var q=k.liste[0];
   Check(s.Count==1&&s[0].Item1==2&&s[0].Item2.Contains("[Échange q1]")&&q.etat=="transmis"&&q.cleVers=="B1","sent to the free tab, not to a mission or a closed client");
   Check(Echanges.Avancer(k,o,still,t0.AddSeconds(5),t0,label).Count==0&&q.etat=="transmis","the former answer is not taken");
   o[1].calme=false;o[1].question=true;Echanges.Avancer(k,o,still,t0.AddMinutes(20),t0,label);Check(q.etat=="transmis"&&q.raison.Contains("validation"),"long work, permission");
   o[1].calme=true;o[1].reponses=5;o[1].texte="[Échange q1] "+there;o[0].libre=false;Check(Echanges.Avancer(k,o,still,t0.AddMinutes(21),t0,label).Count==0&&q.etat=="transmis","one calm look is not enough");
   Check(Echanges.Avancer(k,o,still,t0.AddMinutes(22),t0,label).Count==0&&q.etat=="repondu"&&q.raison.Contains("occupée"),"kept while the asker is busy");
   o[0].libre=true;s=Echanges.Avancer(k,o,still,t0.AddMinutes(23),t0,label);Check(s.Count==1&&s[0].Item1==1&&s[0].Item2.Contains(there)&&q.etat=="rendu","back to the asker");
   Check(Echanges.Avancer(k,o,still,t0.AddMinutes(24),t0,label).Count==0,"never twice");
   k=new Carnet();k.liste.Add(ask());k.liste.Add(ask());k.liste[1].id="q2";o=tabs();Check(Echanges.Avancer(k,o,still,t0,t0,label).Count==1&&k.liste[1].etat=="attend","one question per conversation");
   Echanges.Avancer(k,o,still,t0.AddMinutes(4),t0,label);Check(k.liste[0].etat=="echec","silence");
   k=new Carnet();k.liste.Add(ask());o=tabs();Echanges.Avancer(k,new[]{o[0],o[3]},still,t0,t0,label);Check(k.liste[0].raison.StartsWith("Aucune conversation")&&k.liste[0].etat=="attend","nobody there");
   Echanges.Avancer(k,new[]{o[0],o[2]},still,t0,t0,label);Check(k.liste[0].raison.Contains("mission")&&Echanges.Attendue(k,"S","")&&Echanges.Attendue(k,"","LS")&&!Echanges.Attendue(k,"B1","")&&!Echanges.Attendue(k,"",""),"asked project on a mission, step that waits");
   Echanges.Avancer(k,o,still,t0,t0,label);Echanges.Avancer(k,new[]{o[0]},still,t0.AddMinutes(2),t0,label);Check(k.liste[0].etat=="echec","closed before its answer");
   Check(!Echanges.Attendue(k,"S",""),"a failed exchange holds nothing");Echanges.Reposer(k,k.liste[0]);s=Echanges.Avancer(k,tabs(),still,t0.AddMinutes(3),t0,label);Check(s.Count==1&&k.liste[0].etat=="transmis","asked again");}
   Echanges.Changer(c=>{c.mode="accord";return 0;});Check(Echanges.Demander(a,"claude","K3","L3",b,"x").etat=="avalider"&&Echanges.Demander(a,"claude","K4","L4",b,"x",true).etat=="attend","with consent");
   Echanges.Changer(c=>{c.mode="non";return 0;});Check(no(()=>Echanges.Demander(a,"claude","K5","L5",b,"x")).Contains("coupés"),"off");
   Echanges.Changer(c=>{c.mode="direct";return 0;});int n=0;while(no(()=>Echanges.Demander(a,"claude","M"+n,"N"+n,b,"x"))==""&&n<40)n++;Check(n==Echanges.ParHeure-3,"per hour "+n);
   Echanges.Changer(c=>{foreach(var x in c.liste){x.etat="rendu";x.fin=x.cree;}for(int i=0;i<60;i++)c.liste.Add(new Echange{id="o"+i,etat="rendu",fin="2000"});return 0;});Check(Echanges.Lire().liste.Count==40,"history");
  }finally{Store.Root=before;}
  Console.WriteLine("OK talks: names, one at a time, no loop, marked answer, files checked, consent, limit, delivery");
 }
 static void Cards(string root){
  Func<Carte.Releve> r=()=>new Carte.Releve{charge=5,libre=20,total=32};
  Check(Carte.Juger(5,-1,r(),"").etat=="libre"&&Carte.Juger(-1,-1,new Carte.Releve(),"").etat=="libre","free, unknown card");
  Check(Carte.Juger(5,-1,r(),"Unreal").etat=="a-toi"&&Carte.Juger(90,-1,r(),"Unreal").etat=="a-toi"&&Carte.Juger(55,-1,r(),"").etat=="occupee","user, load");Check(Carte.Juger(5,-1,r(),"Unreal","",25).raison=="Unreal a servi il y a moins de 25 min.","reason");
  var x=r();x.libre=3;Check(Carte.Juger(5,-1,x,"").raison.Contains("3,0 Go"),"memory");x=r();x.rendu="Unreal";Check(Carte.Juger(0,0,x,"").etat=="occupee","render");x=r();x.ouverts=new[]{"Unreal"};Check(Carte.Juger(2,-1,x,"").etat=="libre"&&Carte.Juger(75,0,x,"").etat=="libre"&&Carte.Juger(75,0,x,"").raison.Contains("sans bloquer"),"the scene of an unused Unreal");
  Check(Carte.Juger(95,60,x,"").etat=="occupee"&&Carte.Juger(75,-1,x,"").etat=="occupee"&&Carte.Juger(75,0,x,"","Unreal est ouvert.").etat=="occupee","another program, unknown share, just opened");
  Check(Carte.Rendering("Movie Pipeline Render (Preview) [Job 1/6 Total]")&&Carte.Rendering("Quick Render - Editor World (no PIE)")&&!Carte.Rendering("Movie Render Queue")&&!Carte.Rendering("Scene - Unreal Editor"),"render windows");
  Scripted(root);
  var now=Carte.Lire();Check(now.absent>=0&&now.charge<=100&&(now.total<0||now.libre<=now.total),"reading");
  string before=Store.Root,data=Directory.CreateDirectory(Path.Combine(root,"carte")).FullName;Store.Root=Path.Combine(data,"Partage");
  try{
   Func<string,Carte> card=e=>{var c=new Carte{etat=e,raison=e=="libre"?"":"Unreal a servi il y a moins de 10 min.",date=Store.Now()};Carte.Save(data,c);return c;};
   card("a-toi");var a=FileAttente.Demander(data,"P","claude","C1","rendu 4K");Check(a.etat=="attend"&&a.raison.Contains("Unreal")&&a.texte.Contains("rendu 4K"),"queued");
   Check(FileAttente.Demander(data,"P","claude","C1","rendu 4K").id==a.id&&FileAttente.Lire().taches.Count==1,"asked twice");
   card("libre");Check(FileAttente.Demander(data,"P","claude","C1","rendu 4K").etat=="parti"&&FileAttente.Demander(data,"P","claude","C1","encore").id==a.id,"granted");
   var b=FileAttente.Demander(data,"P","codex","X2","calcul");Check(b.etat=="attend"&&b.raison.Contains("autre tâche"),"one at a time");
   Check(FileAttente.Liberer("C1")==1&&FileAttente.Demander(data,"P","codex","X2","calcul").etat=="parti","released");
   FileAttente.Retirer(b.id);Check(FileAttente.Lire().taches.Any(t=>t.id==b.id),"a running one stays");
   for(int i=0;i<30;i++){FileAttente.Demander(data,"P","claude","S"+i,"x");FileAttente.Liberer("S"+i);}Check(FileAttente.Lire().taches.Count(t=>t.etat=="fini")==20,"history");
   {var at=DateTime.UtcNow;Func<string,string,double,Attente> made=(i,e,h)=>new Attente{id=i,etat=e,fin=h<0?"":at.AddHours(-h).ToString("o"),cree=at.AddHours(-30).ToString("o")};
    var mix=new Attentes();mix.taches.AddRange(new[]{made("a","fini",2),made("b","fini",.5),made("c","echec",2),made("d","echec",25),made("e","attend",-1),made("f","parti",-1),made("g","fini",-1)});Check(String.Join("",FileAttente.Passees(mix,at))=="ad","old requests leave, waiting ones stay "+String.Join("",FileAttente.Passees(mix,at)));}
   Check(a.texte.Contains("ne vaut pas accord"),"not an approval");
   bool bad=false;try{FileAttente.Ajouter(new Attente{texte="  "});}catch(Refus){bad=true;}Check(bad,"empty request");
  }finally{Store.Root=before;}
  Console.WriteLine("OK card and queue: states, one at a time, asked twice, release, history");
 }
 static void Tasks(string root){
  var p=Directory.CreateDirectory(Path.Combine(root,"Projet")).FullName;string stock=Path.Combine(root,"Stock"),ext=Directory.CreateDirectory(Path.Combine(root,"Rendus loin")).FullName;
  Func<string,string> f=n=>{string x=Path.Combine(p,n);Directory.CreateDirectory(Path.GetDirectoryName(x));return x;};
  Action<string,string,int> put=(n,say,age)=>{File.WriteAllText(f(n),say);if(age>0){File.SetCreationTimeUtc(f(n),DateTime.UtcNow.AddMinutes(-age));File.SetLastWriteTimeUtc(f(n),DateTime.UtcNow.AddMinutes(-age));}};
  string rep=Path.Combine(p,"Rapports");Func<Travaux> w=()=>new Travaux(p,stock,"Prive",rep,new[]{ext});
  put("a.txt","un",60);put("sous\\b.txt","deux",60);put("efface.txt","trois",60);put("vue_01.png","image1",60);put("Prive\\x.txt","secret",60);put("Saved\\cache.txt","c",60);put("Saved\\MovieRenders\\r.png","r",60);
  File.WriteAllText(Path.Combine(ext,"loin.png"),"1");File.SetCreationTimeUtc(Path.Combine(ext,"loin.png"),DateTime.UtcNow.AddMinutes(-60));File.SetLastWriteTimeUtc(Path.Combine(ext,"loin.png"),DateTime.UtcNow.AddMinutes(-60));
  Check(w().Prepare(),"prepare");var c0=w().Cover();Check(c0.fichiers==6&&c0.couverts==6,"cover "+c0.fichiers+" "+c0.couverts);
  Func<string,Travail> begin=k=>w().Begin(new Travail{cle=k,agent="claude",titre="t"},DateTime.UtcNow);
  // Nothing changed: nothing is kept.
  var e=begin("k");w().End(e.id);Check(w().List().Count==0,"empty task");
  var t=begin("k");Check(begin("k").id==t.id,"same client");
  put("a.txt","UN",0);File.Delete(f("efface.txt"));put("neuf\\n.txt","n",0);put("vue_02.png","image2",0);put("Prive\\y.txt","y",0);put("Rapports\\r.md","r",0);put("vieux.txt","v",60);File.WriteAllText(Path.Combine(ext,"loin2.png"),"2");
  // The folders looked at are those of the start, even if the settings changed meanwhile.
  new Travaux(p,stock,"","",null).End(t.id,"Titre","s");
  t=w().List().Single();Func<string,Change> ch=n=>t.changements.Find(c=>c.fichier.EndsWith(n));
  Check(t.titre=="Titre"&&!t.partage&&t.changements.Count==6&&ch("a.txt").genre=="modifie"&&ch("efface.txt").genre=="supprime"&&ch("n.txt").genre=="cree"&&ch("vue_02.png").precedent=="vue_01.png"&&ch("vieux.txt").ancien&&ch("loin2.png")!=null,"changes "+String.Join(",",t.changements.Select(c=>c.fichier+":"+c.genre)));
  Check(File.ReadAllText(w().Picture(t.id,"vue_02.png","avant"))=="image1"&&File.ReadAllText(w().Picture(t.id,"vue_02.png","apres"))=="image2"&&w().Picture(t.id,"a.txt","avant")==null,"pictures");
  // Changed since: refused as a whole unless it is confirmed.
  put("neuf\\n.txt","modifié ensuite",0);bool bad=false;string before=File.ReadAllText(f("a.txt"));
  try{w().Undo(t.id,t.changements.Where(c=>!c.ancien).Select(c=>c.fichier).ToArray(),new string[0]);}catch(IOException){bad=true;}Check(bad&&File.ReadAllText(f("a.txt"))==before&&!File.Exists(f("efface.txt")),"changed since");
  // A file in use: nothing moves at all.
  using(new FileStream(f("vue_02.png"),FileMode.Open,FileAccess.Read,FileShare.Read)){bad=false;try{w().Undo(t.id,null,new string[0]);}catch(IOException x){bad=x.Message.Contains("autre logiciel");}}
  Check(bad&&File.ReadAllText(f("a.txt"))=="UN"&&!File.Exists(f("efface.txt"))&&File.Exists(f("vue_02.png"))&&File.Exists(Path.Combine(ext,"loin2.png"))&&w().List().Count==1&&!Directory.GetFiles(p,"*.part",SearchOption.AllDirectories).Any()&&!Directory.GetFiles(p,"*.avant",SearchOption.AllDirectories).Any(),"file in use");
  var u=w().Undo(t.id,null,new string[0]);
  Check(File.ReadAllText(f("a.txt"))=="un"&&File.ReadAllText(f("efface.txt"))=="trois"&&!File.Exists(f("vue_02.png"))&&!File.Exists(Path.Combine(ext,"loin2.png"))&&File.Exists(f("vieux.txt"))&&File.ReadAllText(f("neuf\\n.txt"))=="modifié ensuite"&&File.Exists(f("Prive\\y.txt"))&&File.Exists(f("Rapports\\r.md")),"undo");
  Check(w().Read(t.id).annule==u.id&&File.GetLastWriteTimeUtc(f("a.txt")).Ticks==ch("a.txt").dateAvant,"undo mark");
  w().Undo(u.id,null,new string[0]);Check(File.ReadAllText(f("a.txt"))=="UN"&&File.ReadAllText(f("vue_02.png"))=="image2"&&!File.Exists(f("efface.txt"))&&w().Read(t.id).annule=="","work given back");
  // A damaged copy is never put in place.
  string blob=Path.Combine(stock,"objects",ch("a.txt").avant.Substring(0,2),ch("a.txt").avant);File.WriteAllText(blob,"xx");bad=false;
  try{w().Undo(t.id,new[]{"a.txt"},new string[0]);}catch(IOException){bad=true;}Check(bad&&File.ReadAllText(f("a.txt"))=="UN","damaged copy");
  // Two sessions at once, and a large file without copy.
  long single=Travaux.Single;Travaux.Single=10;put("gros.bin",new string('g',50),30);var a=begin("k1");var b=begin("k2");File.WriteAllText(f("gros.bin"),"petit");w().End(b.id);w().End(a.id);Travaux.Single=single;
  var two=w().List();Check(two.Count(x=>x.partage)==2&&w().State(two.First(x=>x.id==a.id).changements.Single())=="copie","shared, no copy");
  foreach(string id in new[]{"..\\x","","20300101-000000-00000000"}){bad=false;try{w().Read(id);}catch(IOException){bad=true;}Check(bad,"task "+id);}
  // The project folder disappeared: that is not a deletion of everything.
  var g=begin("k3");Directory.Move(p,p+"2");bad=false;try{w().End(g.id);}catch(IOException){bad=true;}Check(bad,"missing project");Directory.Move(p+"2",p);w().End(g.id);
  // Room: the oldest tasks leave, never what an undo removed.
  long total=Travaux.Total,part=Travaux.Base;Travaux.Total=2500000;Travaux.Base=1000;
  for(int i=0;i<5;i++){var x=begin("k4");File.WriteAllBytes(f("lot"+i+".png"),Enumerable.Range(0,900000).Select(n=>(byte)(n*(i+3)%251)).ToArray());w().End(x.id);}
  Travaux.Total=total;Travaux.Base=part;var left=w().List();long kept=new DirectoryInfo(Path.Combine(stock,"objects")).EnumerateFiles("*",SearchOption.AllDirectories).Sum(x=>x.Length);
  Check(left.Count(x=>x.origine=="")<5&&left.Count(x=>x.origine!="")==2&&left.Any(x=>x.changements.Any(c=>c.fichier=="lot4.png"))&&kept<2600000,"room "+left.Count(x=>x.origine=="")+" "+left.Count(x=>x.origine!="")+" "+kept);
  Console.WriteLine("OK tasks: changes, undo, redo, files in use, moved scope, shared folder, room");
 }
 static void Main(string[] args){
  Proc.Plain();
  if(args.Contains("moteur")){
   string place=Path.Combine(Path.GetTempPath(),"atelier-moteur-"+Guid.NewGuid().ToString("N"));
   try{Engines(Directory.CreateDirectory(place).FullName);}
   finally{foreach(var f in Session.Alive(Path.Combine(place,"Donnees")))try{using(var p=Process.GetProcessById(f.moteur))p.Kill();}catch(ArgumentException){}Thread.Sleep(300);Directory.Delete(place,true);}
   return;
  }
  var tmp=Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),"atelier-suite-"+Guid.NewGuid().ToString("N")));
  var project=tmp.CreateSubdirectory("Scène 3D");
  string root=project.FullName,store=Path.Combine(tmp.FullName,"Stock"),file=Path.Combine(root,"level.umap"),large=Path.Combine(root,"scène.blend");
  try{
   File.WriteAllText(file,"initial");
   using(var fs=File.Create(large))fs.SetLength(101L*1024*1024);
   var vault=new Vault(root,store,null);
   var first=vault.Save(project.GetFiles());var second=vault.Save(project.GetFiles());
   Check(first.count==2&&first.bytes>100L*1024*1024&&second.bytes==first.bytes,"large");
   Check(Directory.GetFiles(Path.Combine(store,"objects"),"*",SearchOption.AllDirectories).Length==2,"dedup");
   File.WriteAllText(file,"nouveau");File.Delete(large);
   string added=Path.Combine(root,"added");File.WriteAllText(added,"reste");
   vault.Restore(first.id);
   Check(File.ReadAllText(file)=="initial"&&new FileInfo(large).Length==101L*1024*1024&&File.Exists(added),"restore");
   var undo=vault.List().First(r=>r.id!=first.id&&r.id!=second.id);
   vault.Restore(undo.id);
   Check(File.ReadAllText(file)=="nouveau","safety copy");
   var hash=File.ReadAllLines(Path.Combine(store,first.id+".point"))[1].Split('|')[0];
   File.WriteAllText(Path.Combine(store,"objects",hash.Substring(0,2),hash),"invalide");
   bool blocked=false;
   try{vault.Restore(first.id);}catch(IOException){blocked=true;}
   Check(blocked&&File.ReadAllText(file)=="nouveau","corruption");
   Console.WriteLine("OK 101 MiB, deduplication, restore, rollback copy, corruption");
   string id=Guid.NewGuid().ToString(),log=Path.Combine(root,id+".jsonl");
   string header=new JavaScriptSerializer().Serialize(new{type="session_meta",payload=new{id,cwd=root}});
   File.WriteAllText(log,header+"\r\n"+@"{""type"":""event_msg"",""payload"":{""type"":""task_started""}}"+"\n");
   var t=Transcript.Find("codex",new[]{root},DateTime.MinValue,id,false,root).Single();
   Check(t.Tail()&&t.state=="busy"&&!t.Tail(),"start");
   File.AppendAllText(log,@"{""type"":""event_msg"",""payload"":{""type"":""token_count"",""info"":{""total_token_usage"":{""input_tokens"":92,""cached_input_tokens"":12,""output_tokens"":8,""total_tokens"":100}}}}"+ "\r\n"+@"{""type"":""event_msg"",""payload"":{""type"":""task_complete""");
   Check(t.Tail()&&t.total==100&&t.state=="busy","partial");
   File.AppendAllText(log,"}}\n");
   Check(t.Tail()&&t.state=="done"&&t.cache==12,"complete");
   Check(!Transcript.Find("codex",new[]{store},DateTime.MinValue,id,false,root).Any(),"isolation");
   var c=new Transcript("claude");
   string message=@"{""type"":""assistant"",""message"":{""id"":""a"",""role"":""assistant"",""stop_reason"":""end_turn"",""content"":[{""type"":""text"",""text"":""bonjour""},{""type"":""thinking"",""text"":""private""}],""usage"":{""input_tokens"":17,""output_tokens"":9,""cache_read_input_tokens"":50,""cache_creation_input_tokens"":5}}}";
   c.Parse(message);c.Parse(message);
   Check(c.state=="done"&&c.total==81&&c.lines[0].text=="bonjour","claude");
   Console.WriteLine("OK native events, partial writes, isolation, cache accounting, visible messages");
   Helpers(root);
   Sounds();States(root);Copies(root);Tasks(tmp.CreateSubdirectory("taches").FullName);Origins(tmp.CreateSubdirectory("origine").FullName);Cards(tmp.FullName);Talks(tmp.FullName);Team(tmp.FullName);Sheets(tmp.FullName);
   Updates(tmp.CreateSubdirectory("maj").FullName);
   var start=new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"cmd.exe"),"/d /q"){UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=root,RedirectStandardInput=true};
   using(var other=Process.Start(start)){
    try{Thread.Sleep(400);Check(Occupants.Pids(root).Contains(other.Id),"directory conflict");}
    finally{other.StandardInput.WriteLine("exit");other.WaitForExit(3000);}
   }
   Console.WriteLine("OK external directory handle");
  }finally{
   if(tmp.Parent.FullName.TrimEnd('\\')==Path.GetTempPath().TrimEnd('\\')&&tmp.Name.StartsWith("atelier-suite-"))tmp.Delete(true);
  }
 }
}
