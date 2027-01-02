using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows.Forms;

// Terminals that outlive the window, copies of the memory, and the faults of the application.
partial class App {
 // True when the clients must go on after this window.
 bool staying;
 string engine;Memoire memory;
 string Engine{get{if(engine==null||!Directory.Exists(engine))Bridge.Engine=engine=Session.Install(home,dataRoot);return engine;}}
 void SetupFoundations(){
  Erreurs.Folder=Path.Combine(dataRoot,"Journaux");memory=new Memoire(dataRoot);
  Application.ThreadException+=(s,e)=>{Erreurs.Note("fenêtre",e.Exception.ToString());if(test)Finish(e.Exception.ToString());else if(web.CoreWebView2!=null)Post(new{op="error",value="Erreur imprévue, notée dans le journal d’Atelier AI : "+e.Exception.Message});};
  AppDomain.CurrentDomain.UnhandledException+=(s,e)=>Erreurs.Note("arrêt",Convert.ToString(e.ExceptionObject));
  TaskScheduler.UnobservedTaskException+=(s,e)=>{Erreurs.Note("tâche",e.Exception.ToString());e.SetObserved();};
  try{Session.Clean(dataRoot,Engine);}catch(Exception e){Erreurs.Note("moteur",e.Message);}
 }
 // The page has just been loaded, at the start or after a fault of the display: every terminal that still works comes back.
 void Ready(){
  foreach(int id in terms.Keys.ToArray()){terms[id].Leave();Follow f;if(live.TryGetValue(id,out f))f.task=null;Unfollow(id);StopTrack(id);}
  terms.Clear();paths.Clear();agents.Clear();keys.Clear();waiting.Clear();
  var alive=Session.Alive(dataRoot).ToArray();ListProjects(alive);Settle(alive.Select(f=>f.cle).ToArray());
 }
 void Bind(Msg m,Session t){
  int id=m.id;terms[id]=t;paths[id]=t.fiche.projet;agents[id]=m.agent=t.fiche.agent;
  if(String.IsNullOrEmpty(m.session))m.session=t.fiche.session;
  Func<bool> mine=()=>{Session now;return terms.TryGetValue(id,out now)&&now==t;};
  t.data=(b,past)=>{string text=Convert.ToBase64String(b);Ui(()=>{if(mine())Post(new{op=past?"past":"data",id,b=text});});};
  t.size=(x,y)=>Ui(()=>{if(mine())Post(new{op="pastSize",id,x,y});});
  t.drawn=()=>Ui(()=>{if(mine())Post(new{op="pastEnd",id});});
  t.end=()=>Ui(()=>{if(mine())Ended(id);});
  // The engine is still there when only the link broke.
  t.lost=()=>Ui(()=>{if(!mine())return;terms.Remove(id);Follow f;if(live.TryGetValue(id,out f))f.task=null;Unfollow(id);StopTrack(id);Post(new{op="again",id});Attach(new Msg{id=id,value=t.fiche.cle,session=m.session,excludes=m.excludes});});
  DateTime since;if(!DateTime.TryParse(t.fiche.debut,null,System.Globalization.DateTimeStyles.RoundtripKind,out since))since=DateTime.UtcNow;
  Scope(m,t.fiche.projet);StartMonitor(m,t.fiche.projet,since);Resume(id,t.fiche);
  try{Track(id,t.fiche.projet,m.excludes);}catch(Exception ex){Post(new{op="change",id,kind="Error",value=ex.Message});}
  Post(new{op="started",id,key=keys.ContainsKey(id)?keys[id]:"",cle=t.fiche.cle});
  t.Listen();
 }
 void Ended(int id){Unfollow(id);StopTrack(id);Loosen(id);terms.Remove(id);Post(new{op="end",id});}
 async void Attach(Msg m){
  try{
   var t=await Task.Run(()=>{var f=Session.Alive(dataRoot).Find(v=>v.cle==m.value);if(f==null)throw new IOException("Cette session s’est arrêtée.");return new Session(f);});
   if(IsDisposed){t.Leave();return;}
   if(t.fiche.lien!="")keys[m.id]=t.fiche.lien;
   Bind(m,t);
  }catch(Exception e){Erreurs.Note("moteur",e.Message);if(!IsDisposed)Ended(m.id);}
 }
 void Copies(){Post(new{op="memoryCopies",rows=memory.List()});}
 bool Foundations(Msg m){
  switch(m.op){
   case "reload":if(test)web.CoreWebView2.Reload();return true;
   case "attach":Attach(m);return true;
   case "fault":Erreurs.Note("interface",m.value);return true;
   case "faults":Post(new{op="faults",rows=Erreurs.Last(60)});return true;
   case "faultsClear":Erreurs.Clear();Post(new{op="faults",rows=Erreurs.Last(60)});return true;
   case "faultsFolder":Directory.CreateDirectory(Erreurs.Folder);ProjectPath.Show(dataRoot,Erreurs.Folder);return true;
   case "memory":if(!test)memory.Save(m.value,DateTime.Now);return true;
   case "memoryCopies":Copies();return true;
   case "memoryRead":{
    // Asked at the start when the memory of the window is missing or damaged: the latest copy, if there is one.
    string id=m.value;if(id==""){var last=memory.List().FirstOrDefault();if(last==null){Post(new{op="memoryNone"});return true;}id=last.id;}
    Post(new{op="memoryBack",value=memory.Read(id),name=memory.List().First(c=>c.id==id).date,sure=m.value==""});return true;}
  }
  return false;
 }
}
