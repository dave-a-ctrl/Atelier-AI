using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using System.Windows.Forms;

// Windows exposes the set of PIDs holding an exact directory handle. This
// does not read other processes' memory or their command lines.
public static class Occupants {
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
 static extern SafeFileHandle CreateFile(string path,uint access,uint share,IntPtr security,int mode,uint flags,IntPtr template);
 [DllImport("ntdll.dll")]
 static extern int NtQueryInformationFile(SafeFileHandle h,out Status status,IntPtr data,int size,int infoClass);
 [StructLayout(LayoutKind.Sequential)] struct Status {public IntPtr code,size;}
 public static int[] Pids(string path){
  using(var h=CreateFile(path,128,7,IntPtr.Zero,3,0x02000000,IntPtr.Zero)){
   if(h.IsInvalid)return new int[0];
   var ptr=Marshal.AllocHGlobal(65536);
   try{
    Status status;
    if(NtQueryInformationFile(h,out status,ptr,65536,47)!=0)return new int[0];
    int count=Marshal.ReadInt32(ptr);
    if(count<0||count>=65536/IntPtr.Size)return new int[0];
    return Enumerable.Range(1,count).Select(i=>(int)Marshal.ReadIntPtr(ptr,i*IntPtr.Size).ToInt64()).Distinct().ToArray();
   }finally{Marshal.FreeHGlobal(ptr);}
  }
 }
 public static string[] Clients(string path){
  var clients=new List<string>();
  foreach(int pid in Pids(path)){
   try{using(var proc=Process.GetProcessById(pid)){
    string name=proc.ProcessName.ToLowerInvariant();
    if(name=="claude"||name=="codex"||name=="atelierai")clients.Add(name+" #"+pid);
   }}catch(ArgumentException){}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
  }
  using(var self=Process.GetCurrentProcess())return clients.Where(x=>x!="atelierai #"+self.Id).ToArray();
 }
}
partial class App {
 class Follow {
  public string[] roots;public string agent,session;public DateTime start;public Transcript log;
  public bool reading; public int attempts,wait,hold;
 }
 readonly Dictionary<int,Follow> live=new Dictionary<int,Follow>();
 readonly Timer telemetry=new Timer{Interval=1400};
 bool copying,approvedClose;
 string lockedProject;
 void StartMonitor(Msg m,Project project){
  if(test||m.value=="cmd")return;
  live[m.id]=new Follow{agent=m.agent,session=m.session,start=DateTime.UtcNow.AddSeconds(-4),roots=new[]{project.path,Relocation.Real(project.path)??project.path}};
  telemetry.Start();
 }
 void Unfollow(int id){
  live.Remove(id);if(live.Count==0)telemetry.Stop();
 }
 async void Poll(int id,Follow f){
  if(f.reading)return;
  f.reading=true;
  try{
   if(f.log==null){
    if(f.attempts++>10&&f.attempts%4!=0)return;
    var known=live.Values.Where(v=>v!=f&&v.log!=null).Select(x=>x.log.session).ToArray();
    var candidates=await Task.Run(()=>Transcript.Find(f.agent,f.roots,String.IsNullOrEmpty(f.session)?f.start:DateTime.MinValue,f.session,false)
       .Where(v=>!known.Contains(v.session)&&(v.parent==""||v.session==f.session)).Take(2).ToArray());
    if(!live.ContainsKey(id)||candidates.Length!=1||live.Values.Any(v=>v!=f&&v.log!=null&&v.log.session==candidates[0].session))return;
    f.log=candidates[0];f.log.since=f.start;
   }
   bool more=false;int wait=0;
   await Task.Run(()=>{more=f.log.Tail();wait=f.log.Busy(DateTime.UtcNow);});
   if(!live.ContainsKey(id)||IsDisposed||!more&&wait==f.wait)return;
   bool over=f.log.state=="done"&&wait==0;
   // Codex may wake its supervisor just after the last helper.
   if(f.agent=="codex"&&f.wait>0&&over&&f.hold++<2)return;
   f.hold=0;f.wait=wait;
   Post(new{op="usage",id,stats=f.log.Stats(),wait,replies=f.log.replies,answer=over?f.log.answer:""});
  }catch(Exception e){
   if(!IsDisposed&&live.ContainsKey(id))Post(new{op="monitorIssue",id,value=e.Message});
  }finally{f.reading=false;}
 }
 void ClosingStudio(object sender,FormClosingEventArgs e){
  if(test||approvedClose||e.CloseReason==CloseReason.WindowsShutDown)return;
  if(copying){e.Cancel=true;MessageBox.Show(this,"Une opération de sauvegarde ou de restauration est en cours.");return;}
  if(terms.Count==0)return;
  e.Cancel=true;
  if(!Visible){Show();Activate();}
  Post(new{op="requestClose"});
 }
 async void ReadHistory(Project project,Msg m){
  try{
   string fixture=null;
   if(test){
    fixture=Directory.CreateDirectory(Path.Combine(dataRoot,"history-"+Guid.NewGuid().ToString("N"))).FullName;

    Guid fake;string id=Guid.TryParse(m.session,out fake)?fake.ToString():Guid.NewGuid().ToString();
    var rows=new[]{
     json.Serialize(new{type="session_meta",payload=new{id,cwd=project.path}}),
     json.Serialize(new{type="response_item",payload=new{type="message",role="user",content="première demande"}}),
     json.Serialize(new{type="response_item",payload=new{type="message",role="assistant",content="première réponse"}}),
     json.Serialize(new{type="response_item",payload=new{type="message",role="user",content="autre demande"}}),
     json.Serialize(new{type="response_item",payload=new{type="message",role="assistant",content="une aiguille"}}),
     json.Serialize(new{type="token_usage_record",payload=new{thread_token_usage=new{total_tokens=41}}})
    };
    File.WriteAllLines(Path.Combine(fixture,id+".jsonl"),rows);
   }
   var roots=Places(project).Concat(new[]{project.path,Relocation.Real(project.path)??project.path}).ToArray();
   var result=await Task.Run<object>(delegate{
    string wanted=m.session??"";
    Guid sid;if(wanted!=""&&!Guid.TryParse(wanted,out sid))throw new Exception("Session inconnue.");
    string filter=(m.value??"").Trim();
    var results=new List<object>();int count=0,start=Math.Max(0,m.x);
    foreach(var agent in new[]{"claude","codex"}){
     if(test&&agent!="codex")continue;
     if(m.agent!=null&&m.agent!=""&&agent!=m.agent)continue;
     foreach(var t in Transcript.Find(agent,roots,DateTime.MinValue,wanted,true,fixture)){
      if(wanted!=""){
       var rows=t.lines.Where(v=>filter==""||v.text.IndexOf(filter,StringComparison.OrdinalIgnoreCase)>=0).ToArray();
       return new{op="dialogue",m.path,m.session,m.agent,m.value,start,total=rows.Length,stats=t.Stats(),rows=rows.Skip(start).Take(20).ToArray(),m.id};
      }
      var match=t.lines.FirstOrDefault(v=>filter==""||v.text.IndexOf(filter,StringComparison.OrdinalIgnoreCase)>=0);
      if(match==null)continue;
      int ix=Math.Max(0,match.text.IndexOf(filter,StringComparison.OrdinalIgnoreCase)-40);
      results.Add(new{t.agent,t.session,t.title,t.date,stats=t.Stats(),preview=match.text.Substring(ix,Math.Min(180,match.text.Length-ix)),previous=!Relocation.Same(t.cwd,project.path)});
      count++;
     }
    }
    if(wanted!="")throw new Exception("Conversation absente du journal local.");
    return new{op="history",m.path,m.id,m.value,total=count,rows=results};
   });
   if(!IsDisposed)Post(result);
  }catch(Exception e){if(!IsDisposed)Error(e.Message);}
 }
 async void Storage(Project project,Msg m){
  if(copying){Error("Une opération est déjà en cours.");return;}
  try{
   string root=Work(project),location=BackupRoot(project.path);
   var sw=Stopwatch.StartNew();
   var vault=new Vault(root,location,(stage,count,bytes)=>{
    if(sw.ElapsedMilliseconds<250)return;sw.Restart();
    Ui(()=>Post(new{op="copyProgress",project.path,stage,count,bytes}));
   });
   if(m.op=="points"){Post(new{op="points",project.path,points=vault.List()});return;}
   if(m.op=="restore"){
    if(terms.Keys.Any(id=>paths.ContainsKey(id)&&Relocation.Same(paths[id],project.path))||Occupants.Clients(root).Length>0)
     throw new Exception("Ferme les clients actifs dans ce projet avant de restaurer.");
    if(MessageBox.Show(this,"Restaurer le point "+m.value+" dans\n"+root+" ?\nFerme les logiciels qui écrivent dans ce dossier. Les fichiers remplacés seront sauvegardés et les fichiers ajoutés seront conservés.","Restaurer le projet",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes){
     Post(new{op="copyCancelled",project.path});return;
    }
   }
   lockedProject=project.path;copying=true;
   if(m.op=="restore"){
    var result=await Task.Run(()=>vault.Restore(m.value));
    if(!IsDisposed)Post(new{op="restored",project.path,value=result});
   }else{
    var snap=await Task.Run(()=>vault.Save(Walk(root,m.value)));
    if(!IsDisposed)Post(new{op="backup",project.path,value=snap.id,snap.count,snap.bytes});
   }
  }catch(Exception e){if(!IsDisposed){Post(new{op="copyCancelled",project.path});Error(e.Message);}}
  finally{copying=false;lockedProject=null;}
 }
 string UpdateNote{get{return Path.Combine(dataRoot,"mise-a-jour.txt");}}
 Updater.Found offer;string prepared;
 async void LookForUpdate(){
  try{
   offer=null;var found=await Task.Run(()=>Updater.Find(home,Release));offer=found;
   if(!IsDisposed)Post(new{op="update",found.state,found.version,found.date,found.reason,online=found.url!="",release=Release});
  }catch(Exception e){if(!IsDisposed)Post(new{op="update",state="unknown",reason=e.Message,release=Release});}
 }
 // Downloaded and checked before any tab is closed.
 async void PrepareUpdate(){
  try{
   prepared=null;var found=offer;
   if(found==null||found.state!="new")throw new Exception("Relance la recherche.");
   var others=Updater.Strangers(home);
   if(others.Length>0)throw new Exception("Le dossier d’Atelier AI contient aussi : "+String.Join(", ",others.Take(5))+(others.Length>5?"…":"")+". Garde l’application seule dans son dossier ("+home+"), puis recommence.");
   string ready=await Task.Run(()=>found.url==""?found.source:Updater.Download(found,Path.Combine(dataRoot,"Mise-a-jour")));
   prepared=ready;if(!IsDisposed)Post(new{op="updateReady"});
  }catch(Exception e){if(!IsDisposed)Post(new{op="update",state="unknown",reason=e.Message,release=Release});}
 }
 // Result left by install.ps1 before it opened this window. Shown once.
 void TellUpdate(){
  if(test||!File.Exists(UpdateNote))return;
  try{
   var said=File.ReadAllText(UpdateNote).Split(new[]{'\n'},2);File.Delete(UpdateNote);
   Post(new{op="updated",ok=said[0]=="OK",value=said.Length>1?said[1]:"",release=Release});
  }catch(IOException){}catch(UnauthorizedAccessException){}
 }
 bool Studio(Msg m){
  if(m.op=="exitNow"){
   if(!copying){approvedClose=true;BeginInvoke(new Action(Close));}
   else Error("Attends la fin de la copie.");return true;
  }
  if(m.op=="updateCheck"){
   LookForUpdate();return true;
  }
  if(m.op=="updateGet"){
   PrepareUpdate();return true;
  }
  if(m.op=="updateNow"){
   if(copying)throw new Exception("Attends la fin de la copie.");
   if(test||prepared==null||!Directory.Exists(prepared))throw new Exception("Aucune mise à jour à installer.");
   Updater.Start(home,UpdateNote,prepared);
   approvedClose=true;BeginInvoke(new Action(Close));return true;
  }
  if(m.op=="repository"){
   Process.Start(new ProcessStartInfo("https://github.com/dave-a-ctrl/Atelier-AI"){UseShellExecute=true});return true;
  }
  if(m.op=="start"&&lockedProject==m.path)throw new Exception("Une copie de ce projet est en cours.");
  if(copying&&(m.op=="save"||m.op=="remove"))throw new Exception("Attends la fin de la copie.");
  var p=projects.Find(v=>v.path==m.path);
  if(p==null)return false;
  switch(m.op){
   case "history":ReadHistory(p,m);return true;
   case "restore":case "points":case "backup":Storage(p,m);return true;
   case "start":
    if(!test){
     var clients=Occupants.Clients(Work(p));
     bool same=terms.Keys.Any(id=>paths.ContainsKey(id)&&Relocation.Same(Relocation.Real(paths[id])??paths[id],Relocation.Real(p.path)??p.path));
     if((clients.Length>0||same)&&MessageBox.Show(this,"Projet déjà utilisé par "+(clients.Length>0?String.Join(", ",clients):"un autre onglet")+".\n"+p.path+"\nDeux clients pourraient modifier les mêmes fichiers. Continuer ?","Conflit de projet",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes){
      Post(new{op="startCancelled",m.id});return true;
     }
    }
    break;
  }
  return false;
 }
}
