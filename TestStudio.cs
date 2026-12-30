using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Threading;
using System.Web.Script.Serialization;
class TestStudio {
 static void Check(bool ok,string name){if(!ok)throw new Exception(name);}
 static void Main(){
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
