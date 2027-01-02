using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Drawing.Imaging;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows.Forms;

// What waits for the user, and what each task changed.
partial class App {
 class Portee {public string excludes="";public string[] renders=new string[0];}
 readonly Dictionary<string,Portee> scopes=new Dictionary<string,Portee>(StringComparer.OrdinalIgnoreCase);
 readonly System.Threading.SemaphoreSlim views=new System.Threading.SemaphoreSlim(2);
 // The window knows the folders to ignore and those that hold renders.
 void Scope(Msg m,string path){if(m.renders!=null)scopes[path]=new Portee{excludes=m.excludes??"",renders=m.renders};}
 Travaux Of(string path){
  Portee s;if(!scopes.TryGetValue(path,out s))s=new Portee();var p=projects.Find(v=>v.path==path);
  string real=Relocation.Real(path)??path;
  return new Travaux(real,Path.Combine(BackupRoot(path),"Taches"),s.excludes,p==null?"":p.folder,s.renders);
 }
 async void Quietly(Func<Task> work){try{await work();}catch(Exception e){Erreurs.Note("tâches",e.Message);}}
 // A tab has just been opened: copies are made before the first request, and go on after each pause.
 void Resume(int id,Fiche sheet){
  Follow f;if(!live.TryGetValue(id,out f))return;
  Quietly(async()=>{
   var w=Of(sheet.projet);
   var open=await Task.Run(()=>w.List().Find(t=>t.fin==""&&t.cle==sheet.cle));
   if(open!=null&&f.task==null)f.task=Task.FromResult(open);
   while(!IsDisposed&&live.ContainsKey(id)&&!await Task.Run(()=>w.Prepare()))await Task.Delay(8000);
  });
 }
 // A task starts when the client starts to work, and ends when it has nothing left to do, helpers included.
 void Tasks(int id,Follow f,string state,Transcript log){
  f.last=state;if(state=="busy")typing.Remove(id);
  if(state=="busy"||state=="ask"||state=="agents"){
   f.calm=0;if(f.task!=null)return;
   Session t;if(!terms.TryGetValue(id,out t))return;
   var w=Of(t.fiche.projet);var start=DateTime.UtcNow.AddSeconds(-3);var card=new Travail{cle=t.fiche.cle,agent=f.agent,session=f.session??"",titre=log==null?"":log.asked};
   f.task=Task.Run(()=>w.Begin(card,start));f.shared=false;
   // Two projects may hold the same files, one inside the other.
   foreach(var o in live.Values.Where(o=>o!=f&&o.task!=null&&Overlap(o.roots[1],f.roots[1])))o.shared=f.shared=true;
  // Without a word from the client nothing has ended. A short pause is not an end.
  }else if(f.task!=null&&(state!=""||f.spoke)&&++f.calm>1)Close(f,log);
 }
 static bool Overlap(string a,string b){return Relocation.Same(a,b)||Relocation.Inside(a,b)||Relocation.Inside(b,a);}
 void Close(Follow f,Transcript log){
  var begun=f.task;if(begun==null)return;f.task=null;log=log??f.log;string path=f.roots[0];bool shared=f.shared;f.calm=0;
  string title=log==null?"":log.asked,session=log==null?"":log.session??"";
  Quietly(async()=>{
   var w=Of(path);await Task.Run(async()=>{var t=await begun;w.End(t.id,title,session,shared);});
   if(!IsDisposed){Waiting();Post(new{op="tasksChanged",path});}
  });
 }
 // Tasks whose client stopped while no window was open.
 void Settle(string[] alive){
  if(test)return;
  Quietly(async()=>{
   foreach(var p in projects.ToArray()){
    if(!Directory.Exists(p.path))continue;
    var w=Of(p.path);await Task.Run(()=>{foreach(var t in w.List().Where(t=>t.fin==""&&!alive.Contains(t.cle)))w.End(t.id,"","",false,true);});
   }
   Waiting();
  });
 }
 static object Brief(Travail t,string path,string name,int most){
  var seen=t.changements.Where(c=>c.genre!="supprime"&&Travaux.IsImage(c.fichier)).OrderByDescending(c=>c.date).ToArray();
  return new{path,name,t.id,t.cle,t.agent,t.titre,t.decision,t.commentaire,t.partage,t.trop,t.tard,annule=t.annule!="",retour=t.origine!="",ouvert=t.fin=="",date=Services.Local(t.fin==""?t.debut:t.fin),
   total=t.changements.Count,crees=t.changements.Count(c=>c.genre=="cree"),modifies=t.changements.Count(c=>c.genre=="modifie"),supprimes=t.changements.Count(c=>c.genre=="supprime"),
   nbImages=seen.Length,images=seen.Take(most).Select(c=>new{c.fichier,c.genre,c.precedent})};
 }
 // Renders of the last seven days that have not been judged.
 void Waiting(){
  if(test||web.CoreWebView2==null)return;
  Quietly(async()=>{
   var all=projects.Where(p=>Directory.Exists(p.path)).Select(p=>new{p.path,p.name,work=Of(p.path)}).ToArray();string since=DateTime.UtcNow.AddDays(-7).ToString("o");var asked=Demandes.Lire();
   var rows=await Task.Run(()=>all.SelectMany(p=>p.work.List().Where(t=>t.fin!=""&&t.decision==""&&t.origine==""&&t.annule==""&&String.CompareOrdinal(t.fin,since)>0&&t.changements.Any(c=>c.genre!="supprime"&&Travaux.IsImage(c.fichier)))
    .Select(t=>new{t.fin,ask=Demandes.Pour(asked,t,p.path),card=Brief(t,p.path,p.name,6)})).OrderByDescending(v=>v.ask!="").ThenByDescending(v=>v.fin,StringComparer.Ordinal).Take(40).ToArray());
   if(!IsDisposed)Post(new{op="decisions",rows=rows.Select(v=>v.card).ToArray(),questions=rows.Select(v=>v.ask).ToArray()});
  });
 }
 public static string Picture(string file,int most){
  if(file==null)return null;
  try{return "data:image/jpeg;base64,"+Convert.ToBase64String(Jpeg(file,most,most>2400?95L:88L));
  }catch(IOException){return null;}catch(ArgumentException){return null;}catch(OutOfMemoryException){return null;}catch(System.Runtime.InteropServices.ExternalException){return null;}
 }
 // A copy no larger than asked. over: what is drawn on it.
 public static byte[] Jpeg(string file,int most,long quality,Action<Graphics,Bitmap> over=null){
   using(var stream=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))using(var src=Image.FromStream(stream,false,false)){
    double k=Math.Min(1,(double)most/Math.Max(src.Width,src.Height));
    using(var dest=new Bitmap(Math.Max(1,(int)(src.Width*k)),Math.Max(1,(int)(src.Height*k))))using(var g=Graphics.FromImage(dest))using(var ms=new MemoryStream()){
     g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;g.Clear(Color.FromArgb(18,20,26));g.DrawImage(src,0,0,dest.Width,dest.Height);if(over!=null)over(g,dest);
     var codec=ImageCodecInfo.GetImageEncoders().First(c=>c.MimeType=="image/jpeg");
     using(var p=new EncoderParameters(1)){p.Param[0]=new EncoderParameter(Encoder.Quality,quality);dest.Save(ms,codec,p);}
     return ms.ToArray();
    }
   }
 }
 async void ShowTask(Project p,string id){
  try{
   var w=Of(p.path);
   var r=await Task.Run(()=>{var t=w.Read(id);var all=t.changements.Select(c=>new{c.fichier,c.genre,c.taille,c.tailleAvant,etat=t.fin==""?"ouvert":w.State(c)}).ToArray();
    return new{card=Brief(t,p.path,p.name,24),undo=t.annule,retires=all.Count(c=>c.etat=="pret"&&c.genre=="cree"),remis=all.Count(c=>c.etat=="pret"&&c.genre!="cree"),rows=all.OrderBy(c=>c.etat=="pret").Take(600).ToArray()};});
   if(!IsDisposed)Post(new{op="task",p.path,value=id,r.card,r.undo,r.retires,r.remis,r.rows});
  }catch(Exception e){if(!IsDisposed)Error(e.Message);}
 }
 async void TakeBack(Project p,Msg m){
  try{
   // Nothing is put back under a client that is writing.
   if(live.Any(v=>v.Value.task!=null&&Overlap(v.Value.roots[1],Relocation.Real(p.path)??p.path)))throw new IOException("Une session travaille encore dans ce dossier. Attends la fin de sa tâche.");
   if(copying)throw new IOException("Attends la fin de la copie.");
   copying=true;lockedProject=p.path;
   var w=Of(p.path);
   var u=await Task.Run(()=>w.Undo(m.value,m.files,m.sureFiles??new string[0],(what,n,all)=>{if(n==all||n%20==1)Ui(()=>Post(new{op="undoStep",p.path,value=what+" · "+n+" / "+all}));}));
   copying=false;lockedProject=null;
   if(!IsDisposed){Post(new{op="undone",p.path,value=m.value,u.cle,retour=u.titre.StartsWith("Remise"),remis=u.changements.Where(c=>c.genre!="supprime").Select(c=>c.fichier),retires=u.changements.Where(c=>c.genre=="supprime").Select(c=>c.fichier)});Waiting();}
  }catch(Exception e){if(!IsDisposed)Post(new{op="undoFail",p.path,value=e.Message});}
  finally{if(copying&&lockedProject==p.path){copying=false;lockedProject=null;}}
 }
 // Types a message of the user in the client and sends it, only when the client waits for one.
 void Reply(Msg m){
  Session t;Follow f;if(!terms.TryGetValue(m.id,out t)||!(t.Running("codex.exe")||t.Running("claude.exe"))){Post(new{op="replyFail",m.id,m.value,why="La session est fermée"});return;}
  if(live.TryGetValue(m.id,out f)&&f.task!=null){Post(new{op="replyFail",m.id,m.value,why="Le client travaille encore"});return;}
  Submit(t,m.value);
  Post(new{op="replied",m.id});
 }
 // Where a request comes from, in the words of the conversation itself. Read when the card is shown, never stored.
 void Origin(Msg m){
  var p=projects.Find(v=>v.path==m.path);if(p==null||test)return;
  Quietly(async()=>{
   var roots=Places(p).Concat(new[]{p.path,Relocation.Real(p.path)??p.path}).ToArray();
   var r=await Task.Run(()=>{
    var o=Store.Journal(p.path).Find(v=>v.id==m.value);if(o==null)return null;
    DateTime when;Transcript t=null;
    if((o.client=="claude"||o.client=="codex")&&DateTime.TryParse(o.date,null,System.Globalization.DateTimeStyles.RoundtripKind,out when))t=Transcript.Origin(o.client,roots,o.id,when);
    return new{op="opOrigin",p.path,value=o.id,asked=t==null?"":t.asked,answer=t==null?"":t.answer,session=t==null?"":t.session,agent=o.client,missing=o.demande==null?"":Tools.Missing(Store.Project(p.path),o.demande.service)};
   });
   if(!IsDisposed&&r!=null)Post(r);
  });
 }
 bool Decisions(Msg m){
  if(m.op=="decisions"){Waiting();return true;}
  if(m.op=="reply"){Reply(m);return true;}
  if(m.op=="opOrigin"){Origin(m);return true;}
  var p=projects.Find(v=>v.path==m.path);if(p==null||m.op==null||!m.op.StartsWith("task"))return false;
  if(test){if(m.op=="tasks")Post(new{op="tasks",p.path,rows=new object[0],cover=new Travaux.Bilan()});return true;}
  Scope(m,p.path);
  switch(m.op){
   case "tasks":Quietly(async()=>{
     var w=Of(p.path);var rows=await Task.Run(()=>w.List().Select(t=>Brief(t,p.path,p.name,0)).ToArray());Post(new{op="tasks",p.path,rows});
     var cover=await Task.Run(()=>w.Cover());if(!IsDisposed)Post(new{op="taskCover",p.path,cover});});return true;
   case "taskShow":ShowTask(p,m.value);return true;
   case "taskDecide":Quietly(async()=>{var w=Of(p.path);await Task.Run(()=>w.Decide(m.value,m.name,m.brief??""));Waiting();});return true;
   case "taskUndo":TakeBack(p,m);return true;
   case "taskFull":Quietly(async()=>{
     var w=Of(p.path);w.Complete=m.sure;Post(new{op="tasksChanged",p.path});
     if(m.sure)while(!IsDisposed&&w.Complete&&!await Task.Run(()=>w.Prepare()))await Task.Delay(3000);
     if(!IsDisposed)Post(new{op="tasksChanged",p.path});});return true;
   case "taskView":Quietly(async()=>{
     await views.WaitAsync();string image;
     try{var w=Of(p.path);image=await Task.Run(()=>Picture(w.Picture(m.value,m.name,m.folder),Math.Max(200,Math.Min(8192,m.x))));}finally{views.Release();}
     if(!IsDisposed)Post(new{op="taskView",p.path,value=m.value,m.name,side=m.folder,m.x,image});});return true;
  }
  return false;
 }
}
