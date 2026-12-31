using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using Map=System.Collections.Generic.Dictionary<string,object>;

// Read only user/assistant text and the native lifecycle/usage records.
// No transcript is copied into the WebView's persistent storage.
public class Transcript {
 public string session,agent,cwd,state="",date="",title="",file;
 public long input,output,cache,creation,total,context,window;
 public int malformed;
 public string parent="",root="",answer="";
 // Helpers launched before this tab was opened died with their client.
 public DateTime since=DateTime.MinValue;
 public const int Lost=30;
 // Answers given by the supervisor, one per turn: the comments written while it works are not counted.
 public int replies;
 bool fresh;string replied="";
 readonly Dictionary<string,DateTime> helpers=new Dictionary<string,DateTime>();
 readonly Dictionary<string,Transcript> children=new Dictionary<string,Transcript>();
 bool spawned;
 public class Line {public string role,text,time;}
 public readonly List<Line> lines=new List<Line>();
 readonly JavaScriptSerializer parser=new JavaScriptSerializer{MaxJsonLength=32000000};
 readonly Dictionary<string,long[]> usage=new Dictionary<string,long[]>();
 readonly bool messages;
 public Transcript(string client,bool keep=true){agent=client;messages=keep;}
 static object Get(Map m,string k){object x;return m!=null&&m.TryGetValue(k,out x)?x:null;}
 static string Str(Map m,string k){return Get(m,k) as string??"";}
 static long Num(Map m,string k){long n;return long.TryParse(Convert.ToString(Get(m,k)),out n)?n:0;}
 static string Text(Map m){
  object value=Get(m,"content");var parts=value as object[];
  if(parts==null)return value as string;
  return String.Join("\n",parts.OfType<Map>().Where(v=>new[]{"text","input_text","output_text"}.Contains(Str(v,"type"))).Select(v=>Str(v,"text")));
 }
 // A background helper is awaited from its launch, or its revival by a message, to its notification.
 void Team(Map row,Map msg,string type,string ts){
  var r=Get(row,"toolUseResult") as Map;
  if(r!=null){
   string id=Str(r,"resumedAgentId");
   if(id==""&&Str(r,"status")=="async_launched"){id=Str(r,"agentId");if(id=="")id=Str(r,"taskId");}
   DateTime t;if(!DateTime.TryParse(ts,null,System.Globalization.DateTimeStyles.RoundtripKind,out t))t=DateTime.UtcNow;
   if(id!=""&&t.ToUniversalTime()>=since)helpers[id]=t.ToUniversalTime();
   if(Str(r,"task_type")!="")helpers.Remove(Str(r,"task_id"));
  }
  if(helpers.Count==0)return;
  string text=type=="queue-operation"?Str(row,"content"):type=="user"?Text(msg)??"":"";
  if(!text.Contains("<task-notification>"))return;
  // The supervisor still has to read this answer.
  foreach(Match m in Regex.Matches(text,"<task-id>([^<]+)</task-id>"))if(helpers.Remove(m.Groups[1].Value))state="busy";
 }
 // How many helpers still work. One that stops writing for a long time is lost and no longer awaited.
 public int Busy(DateTime utc,string baseDir=null){
  var limit=utc.AddMinutes(-Lost);
  if(agent=="codex"){
   // Codex writes each helper in its own journal.
   if(!spawned)return 0;
   foreach(string f in Files(baseDir??LogRoot(agent),3).Where(f=>f!=file&&!children.ContainsKey(f)&&File.GetLastWriteTimeUtc(f)>=since).ToArray()){
    try{
     var c=new Transcript(agent,false){file=f};string first;
     using(var reader=new StreamReader(Open(f)))first=reader.ReadLine();
     if(first==null)continue;
     c.Parse(first);children[f]=c.session!=session&&(c.parent==session||c.root==session)?c:null;
    }catch(IOException){}catch(UnauthorizedAccessException){}
   }
   int n=0;
   foreach(var c in children.Values.Where(c=>c!=null)){
    try{c.Tail();}catch(IOException){}catch(UnauthorizedAccessException){}
    if(c.state!="done"&&c.state!="interrupted"&&File.GetLastWriteTimeUtc(c.file)>limit)n++;
   }
   return n;
  }
  if(helpers.Count>0&&helpers.Values.Max()<limit){
   string dir=file==null?"":Path.Combine(Path.GetDirectoryName(file),Path.GetFileNameWithoutExtension(file));
   if(!Files(dir,4).Any(f=>File.GetLastWriteTimeUtc(f)>limit))helpers.Clear();
  }
  return helpers.Count;
 }
 void Reply(string id){
  if(state!="done"||!fresh)return;
  fresh=false;
  // One answer may be written in several rows.
  if(id!=""&&id==replied)return;
  replied=id;replies++;
 }
 void Message(Map m,string ts){
  string role=Str(m,"role");
  if(role!="user"&&role!="assistant")return;
  string text=Text(m);
  if(!String.IsNullOrWhiteSpace(text)){fresh=role=="assistant";answer=role=="user"?"":text.Length>1500?text.Substring(0,1500)+"…":text;}
  if(!messages)return;
  if(String.IsNullOrWhiteSpace(text)||text.StartsWith("<environment_context>")||text.StartsWith("# AGENTS.md instructions"))return;
  lines.Add(new Line{role=role,text=text,time=ts});
  if(role=="user"&&title=="")title=text.Substring(0,Math.Min(100,text.Length));
 }
 public void Parse(string line){
  Map row;
  try{row=parser.DeserializeObject(line) as Map;}catch(Exception){malformed++;return;}
  if(row==null)return;
  string type=Str(row,"type"),ts=Str(row,"timestamp");
  Map p=Get(row,"payload") as Map;
  if(agent=="codex"){
   string kind=Str(p,"type");
   if(type=="session_meta"){session=Str(p,"id");root=Str(p,"session_id");parent=Str(p,"parent_thread_id");if(session=="")session=root;cwd=Str(p,"cwd");}
   if(type=="response_item"&&kind=="function_call"&&Str(p,"name")=="spawn_agent")spawned=true;
   if(type=="response_item"&&kind=="message")Message(p,ts);
   if(type=="event_msg"){
    switch(kind){
     case "task_started":case "turn_started":state="busy";break;
     case "task_complete":case "turn_completed":state="done";break;
     case "turn_aborted":case "error":state="interrupted";break;
     case "exec_approval_request":case "apply_patch_approval_request":case "request_user_input":state="ask";break;
    }
    Reply("");
   }
   Map info=Get(p,"info") as Map;
   Map counts=type=="token_usage_record"?Get(p,"thread_token_usage") as Map:kind=="token_count"?Get(info,"total_token_usage") as Map:null;
   if(counts!=null){
    input=Num(counts,"input_tokens");output=Num(counts,"output_tokens");cache=Num(counts,"cached_input_tokens");
    creation=Num(counts,"cache_write_input_tokens");total=Num(counts,"total_tokens");
    if(total==0)total=input+output;
    if(info!=null){context=Num(Get(info,"last_token_usage") as Map,"total_tokens");window=Num(info,"model_context_window");}
   }
  }else{
   if(Get(row,"isSidechain") is bool&&(bool)Get(row,"isSidechain"))return;
   if(cwd==null&&Str(row,"cwd")!="")cwd=Str(row,"cwd");
   if(session==null&&Str(row,"sessionId")!="")session=Str(row,"sessionId");
   var msg=Get(row,"message") as Map;
   Team(row,msg,type,ts);
   if(type=="user"||type=="assistant"){
    if(!Object.Equals(Get(row,"isMeta"),true))Message(msg,ts);
    state="busy";
   }
   if(type=="system"&&Str(row,"subtype")=="turn_duration"){state="done";Reply("");}
   if(type=="assistant"){
    if(new[]{"end_turn","stop_sequence","max_tokens"}.Contains(Str(msg,"stop_reason"))){state="done";Reply(Str(msg,"id"));}
    var u=Get(msg,"usage") as Map;
    if(u!=null){
     string key=Str(msg,"id");if(key=="")key=Str(row,"requestId");if(key=="")key=Str(row,"uuid");
     if(key=="")return;
     long[] prior;if(!usage.TryGetValue(key,out prior))prior=new long[4];
     var current=new[]{Num(u,"input_tokens"),Num(u,"output_tokens"),Num(u,"cache_read_input_tokens"),Num(u,"cache_creation_input_tokens")};
     usage[key]=current;
     input+=current[0]-prior[0];output+=current[1]-prior[1];cache+=current[2]-prior[2];creation+=current[3]-prior[3];
     total=input+output+cache+creation;context=current.Sum();
    }
   }
  }
  if(ts!="")date=ts;
 }
 public static string LogRoot(string agent){
  string home=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
  return agent=="claude"?Path.Combine(Environment.GetEnvironmentVariable("CLAUDE_CONFIG_DIR")??Path.Combine(home,".claude"),"projects"):
   Path.Combine(Environment.GetEnvironmentVariable("CODEX_HOME")??Path.Combine(home,".codex"),"sessions");
 }
 static IEnumerable<string> Files(string dir,int depth){
  if(depth<0||!Directory.Exists(dir))yield break;
  string[] files,dirs;
  try{files=Directory.GetFiles(dir,"*.jsonl");dirs=Directory.GetDirectories(dir);}catch(IOException){yield break;}catch(UnauthorizedAccessException){yield break;}
  foreach(string f in files)if((File.GetAttributes(f)&FileAttributes.ReparsePoint)==0)yield return f;
  foreach(string sub in dirs)if((File.GetAttributes(sub)&FileAttributes.ReparsePoint)==0)foreach(string f in Files(sub,depth-1))yield return f;
 }
 static bool Matches(string cwd,string[] paths){
  if(String.IsNullOrEmpty(cwd))return false;
  string key=cwd.StartsWith(@"\\?\")?cwd.Substring(4):cwd;
  return paths.Any(p=>String.Equals(p.TrimEnd('\\'),key.TrimEnd('\\'),StringComparison.OrdinalIgnoreCase));
 }
 public static IEnumerable<Transcript> Find(string agent,string[] roots,DateTime since,string wanted,bool full,string baseDir=null){
  var files=Files(baseDir??LogRoot(agent),agent=="claude"?1:3)
   .Where(f=>String.IsNullOrEmpty(wanted)||f.EndsWith(wanted+".jsonl",StringComparison.OrdinalIgnoreCase))
   .Select(f=>new FileInfo(f)).Where(f=>f.LastWriteTimeUtc>=since).OrderByDescending(f=>f.LastWriteTimeUtc);
  foreach(var f in files){
   var log=new Transcript(agent,full){file=f.FullName};
   try{
    using(var reader=new StreamReader(Open(f.FullName))){
     string line;int n=0;
     while((line=reader.ReadLine())!=null){
      log.Parse(line);
      if(!String.IsNullOrEmpty(log.cwd)&&!String.IsNullOrEmpty(log.session)){
       if(!Matches(log.cwd,roots)||!full)break;
      }else if(++n>150)break;
     }
    }
   }catch(IOException){continue;}catch(UnauthorizedAccessException){continue;}
   Guid uuid;
   if(Matches(log.cwd,roots)&&Guid.TryParse(log.session,out uuid)&&(String.IsNullOrEmpty(wanted)||wanted==log.session))yield return log;
  }
 }
 static FileStream Open(string path){return new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete);}
 long offset;
 public bool Tail(){
  using(var stream=Open(file)){
   if(stream.Length<=offset)return false;
   stream.Position=offset;
   using(var pending=new MemoryStream()){
    long before=offset,limit=stream.Length;byte[] buffer=new byte[65536];
    while(stream.Position<limit){
     int got=stream.Read(buffer,0,(int)Math.Min(buffer.Length,limit-stream.Position));
     if(got==0)break;
     int from=0;
     for(int i=0;i<got;i++)if(buffer[i]==10){
      pending.Write(buffer,from,i-from);
      Parse(Encoding.UTF8.GetString(pending.GetBuffer(),0,(int)pending.Length).TrimStart('\ufeff'));
      offset=stream.Position-got+i+1;
      pending.SetLength(0);from=i+1;
     }
     pending.Write(buffer,from,got-from);
    }
    return offset!=before;
   }
  }
 }
 public object Stats(){return new{agent,session,input,output,cache,creation,total,window,context,malformed,state};}
}
