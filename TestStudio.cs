using System;
using System.IO;
using System.Linq;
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
 static void Main(){
  Proc.Plain();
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
   Sounds();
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
