using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Windows.Forms;

// Connections, rights, journal and watch, as seen from the window.
partial class App {
 readonly Dictionary<int,string> keys=new Dictionary<int,string>();
 readonly HashSet<string> told=new HashSet<string>();
 readonly Timer rounds=new Timer{Interval=20000},settle=new Timer{Interval=400};
 FileSystemWatcher shared;bool watching;
 void SetupOperations(){
  Store.Root=Path.Combine(dataRoot,"Partage");Directory.CreateDirectory(Store.Root);
  if(test)Secrets.Prefix="AtelierAI-Tests/";
  try{Bridge.Clean(dataRoot,Session.Alive(dataRoot).Select(f=>f.lien).ToArray());}catch(IOException){}
  foreach(var o in Store.Journal(null))if(o.etat=="bloque")told.Add(o.id);
  settle.Tick+=(s,e)=>{settle.Stop();try{Shared();}catch(IOException){settle.Start();}};
  shared=new FileSystemWatcher(Store.Root){NotifyFilter=NotifyFilters.LastWrite|NotifyFilters.FileName};
  FileSystemEventHandler seen=(s,e)=>{if(!e.Name.EndsWith(".tmp")&&!e.Name.EndsWith(".bak"))Ui(()=>{settle.Stop();settle.Start();});};
  shared.Changed+=seen;shared.Created+=seen;shared.Renamed+=(s,e)=>seen(s,e);shared.EnableRaisingEvents=true;
  rounds.Tick+=(s,e)=>Rounds();if(!test)rounds.Start();
  FormClosed+=(s,e)=>{rounds.Dispose();settle.Dispose();shared.Dispose();if(!staying)foreach(var k in keys.Values)try{Store.Release(k);}catch(IOException){}};
 }
 // Something changed in the shared files. A new request for help is announced once.
 void Shared(){
  if(web.CoreWebView2==null)return;
  var blocked=Store.Journal(null).Where(o=>o.etat=="bloque").ToList();
  foreach(var o in blocked.Where(o=>!told.Contains(o.id)))Post(new{op="blocked",value=o.id,path=o.projet,name=Label(o.projet),detail=o.detail,cible=o.cible,session=o.session});
  told.Clear();foreach(var o in blocked)told.Add(o.id);
  Post(new{op="shared",count=blocked.Count});
 }
 string Label(string path){var p=projects.Find(v=>Relocation.Same(v.path,path));return p==null?Path.GetFileName((path??"").TrimEnd('\\')):p.name;}
 internal static string Shell(string a){return Regex.IsMatch(a,@"\A[\w=.-]+\z")?a:"\""+a+"\"";}
 // Extra options of the client for this tab. Without a linked project the launch is the same as before.
 string Tie(Msg m,string path){
  if(test||m.value=="cmd")return "";
  var c=Store.Project(path);if(!c.lier)return "";
  try{
   if(!File.Exists(Bridge.Helper))throw new Refus("AtelierOutils.exe absent du dossier de l’application.");
   string key=(m.agent=="codex"?"X":"C")+Guid.NewGuid().ToString("N").Substring(0,7);bool codex=m.agent=="codex";
   var args=codex?Bridge.Codex(dataRoot,c,key):Bridge.Claude(dataRoot,c,key);
   string line=" "+String.Join(" ",args.Select(Shell));if(line.IndexOfAny(new[]{'%','\r','\n'})>=0||line.Length>5000)throw new Refus("Chemin de projet non pris en charge.");
   foreach(var kv in Bridge.Env(dataRoot,c,codex?"codex":"claude",key))Environment.SetEnvironmentVariable(kv.Key,kv.Value);
   keys[m.id]=key;return line;
  }catch(Exception e){Post(new{op="warn",value="Session ouverte sans les outils Atelier : "+e.Message});return "";}
 }
 static void Untie(){foreach(string k in new[]{"ATELIER_DONNEES","ATELIER_PROJET","ATELIER_CLIENT","ATELIER_SESSION"})Environment.SetEnvironmentVariable(k,null);}
 void Loosen(int id){string k;if(!keys.TryGetValue(id,out k))return;keys.Remove(id);try{Store.Release(k);}catch(IOException){}}
 void Snapshot(string path){
  var c=Store.Project(path);
  Post(new{op="svc",path,config=c,checks=Store.Checks(path),rights=Store.Rights(path).OrderByDescending(d=>d.cree),profiles=Chrome.Profiles(),google=Google.Connected(c.pro),
   agents=Agents.Scan(path).Select(a=>new{a.nom,a.description,a.fichier,a.format,a.origine,a.note,a.claude,a.codex}),bridged=Agents.Missing(path).Select(a=>a.nom),files=Store.Reservations(path).Select(r=>new{r.fichier,qui=Store.Who(r),depuis=Services.Local(r.date)})});
 }
 void Journal(string path){
  Post(new{op="ops",path=path??"",rows=Store.Journal(path).Take(200).Select(o=>new{o.id,o.etat,o.service,o.type,o.cible,o.preuve,o.detail,o.agent,o.client,o.session,o.demande,o.rapport,path=o.projet,name=Label(o.projet),date=Services.Local(o.date)})});
 }
 // For the short handoff: what is waiting, and what must not be done twice.
 static string Brief(string path){
  try{
   var all=Store.Journal(path);Func<Operation,string> say=o=>(o.id+" "+(o.cible==""?o.type:o.cible)).Trim();
   var open=all.Where(o=>o.etat=="bloque"||o.etat=="publie").Take(3).Select(o=>say(o)+(o.etat=="bloque"?" bloqué":" publié à vérifier"));
   var done=all.Where(o=>o.etat=="verifie"&&o.type!="autorisation"&&o.type!="surveillance").Take(3).Select(o=>say(o)+" déjà vérifié, ne pas refaire");
   return String.Join(" ; ",open.Concat(done));
  }catch(IOException){return "";}
 }
 // Reading is granted when a service is set up. Everything else waits for a decision.
 static void Defaults(Config c){
  var had=Store.Rights(c.path);
  var ready=new Dictionary<string,bool>{{"chrome",c.chrome},{"gmail",c.pro!=""},{"apps-script",c.script!=""},{"ovh",c.hote!=""&&c.utilisateur!=""},{"https",c.url!=""},{"github",c.depot!=""||Directory.Exists(Path.Combine(c.path,".git"))},{"search-console",c.propriete!=""}};
  foreach(var kv in ready)if(kv.Value&&!had.Any(d=>d.service==kv.Key))Store.Grant(new Droit{projet=c.path,service=kv.Key,action="lecture"});
 }
 // Slow work leaves the window free. Its answer comes back as one message.
 async void Later(string path,string what,Func<object> work){
  Post(new{op="svcBusy",path,value=what});
  try{var r=await Task.Run(work);if(!IsDisposed&&r!=null)Post(r);}
  catch(Exception e){if(!IsDisposed)Post(new{op="svcFail",path,value=Secrets.Clean(e.Message)});}
  finally{if(!IsDisposed)Post(new{op="svcIdle",path});}
 }
 static void Https(string url,string label){Uri u;if(url!=""&&(!Uri.TryCreate(url,UriKind.Absolute,out u)||u.Scheme!="https"&&!(u.Scheme=="http"&&u.IsLoopback)))throw new Refus(label+" doit commencer par https://");}
 bool Operations(Msg m){
  switch(m.op){
   case "follow":
    Post(new{op="follow",projects=projects.Select(p=>{
     var ops=Store.Journal(p.path);var c=Store.Project(p.path);
     return new{p.path,p.name,linked=c.lier,agents=Agents.Scan(p.path).Where(a=>a.origine=="projet").Select(a=>a.nom).Distinct(),open=ops.Count(o=>o.etat=="prepare"||o.etat=="publie"),blocked=ops.Where(o=>o.etat=="bloque").Take(5).Select(o=>new{o.id,o.cible,o.detail}),
      last=ops.Where(o=>o.etat=="verifie").Take(1).Select(o=>new{o.cible,date=Services.Local(o.date)}),checks=Store.Checks(p.path).Where(v=>!v.service.EndsWith("-reel")).Select(v=>new{v.service,v.client,v.etat,date=Services.Local(v.date)}),
      watch=c.surveillances.Select(s=>new{s.url,s.etat,s.pause})};
    })});return true;
   case "journal":Journal(String.IsNullOrEmpty(m.path)?null:m.path);return true;
  }
  var p0=projects.Find(v=>v.path==m.path);if(p0==null)return false;
  string path=p0.path;
  switch(m.op){
   case "svc":Snapshot(path);return true;
   case "opsBrief":Post(new{op="opsBrief",path,value=Brief(path)});return true;
   case "svcSave":{
    var c=json.Deserialize<Config>(m.data);var old=Store.Project(path);c.path=path;
    Https(c.url,"L’adresse du site");Https(c.page,"La page de test");foreach(var s in c.surveillances)Https(s.url,"Chaque adresse surveillée");
    if(c.cle!=""&&Relocation.Inside(c.cle,path))throw new Refus("La clé privée doit rester hors du projet.");
    // The scheduler may have written its results while the form was open.
    foreach(var s in c.surveillances){if(String.IsNullOrEmpty(s.id))s.id=Guid.NewGuid().ToString("N").Substring(0,8);var o=old.surveillances.Find(v=>v.id==s.id&&v.url==s.url);if(o!=null){s.etat=o.etat;s.dernier=o.dernier;s.detail=o.detail;s.depuis=o.depuis;}}
    Store.Save(c);Defaults(c);Snapshot(path);return true;}
   case "svcTest":Later(path,"Contrôle en cours…",()=>{Services.Test(Store.Project(path),m.value,m.agent??"",dataRoot);return null;});return true;
   case "svcAll":Later(path,"Contrôle de toutes les connexions…",()=>{
     var c=Store.Project(path);var list=new List<string[]>();
     foreach(string s in new[]{"gmail","apps-script","ovh","https","github","search-console","agents"})list.Add(new[]{s,""});
     if(c.chrome)foreach(string a in new[]{"claude","codex"})list.Add(new[]{"chrome",a});
     foreach(var v in list)Services.Test(c,v[0],v[1],dataRoot);return null;});return true;
   case "svcReal":{
    string client=m.agent=="codex"?"codex":"claude";
    Later(path,"Test réel depuis "+(client=="codex"?"Codex":"Claude")+"… jusqu’à quatre minutes.",()=>{
     var c=Store.Project(path);if(!Store.Allowed(path,client,"chrome",c.pro,"","lecture"))throw new Refus("La lecture par Chrome n’est pas autorisée pour ce client.");
     var e=Bridge.Try(FindCli(client),client,dataRoot,c,t=>Ui(()=>Post(new{op="svcBusy",path,value=t})));Bridge.Save(c,client,e);Services.Test(c,"chrome",client,dataRoot);return null;});return true;}
   case "googleConnect":{
    string id=m.name??"",secret=m.brief??"";bool write=m.sure;var c=Store.Project(path);
    Later(path,"Termine la connexion dans le navigateur…",()=>{Google.Connect(c.pro,id,secret,write,u=>Process.Start(new ProcessStartInfo(u){UseShellExecute=true}));Services.Test(c,"gmail","",dataRoot);return new{op="say",value="Compte Google relié : "+c.pro};});return true;}
   case "googleForget":Later(path,"Déconnexion…",()=>{Google.Forget(Store.Project(path).pro);return new{op="say",value="Accès Google révoqué et effacé du coffre."};});return true;
   case "hostScan":Later(path,"Lecture de l’identité du serveur…",()=>new{op="hosts",path,hosts=new Site(Store.Project(path),Services.Copies(dataRoot,path)).Scan().Select(h=>new{h.type,h.print})});return true;
   case "grant":{var d=json.Deserialize<Droit>(m.data);d.projet=path;Store.Grant(d);Snapshot(path);return true;}
   case "revoke":if(Store.Rights(path).Any(d=>d.id==m.value))Store.Revoke(m.value);Snapshot(path);return true;
   case "decide":{
    var o=Store.Journal(path).Find(v=>v.id==m.value);if(o==null||o.etat!="bloque")throw new Refus("Cette demande est déjà traitée.");
    if(m.sure&&o.demande!=null){
     int hours;int.TryParse(m.name,out hours);var d=o.demande;
     Store.Grant(new Droit{projet=path,client=d.client,service=d.service,compte=d.compte??"",portee=d.portee??"",action=d.action,expire=hours>0?DateTime.UtcNow.AddHours(hours).ToString("o"):""});
     Store.Log(new Operation{id=o.id,projet=path,etat="verifie",preuve="Autorisation accordée dans Atelier AI"+(hours>0?" pour "+hours+" h":", sans échéance")});
    }else Store.Log(new Operation{id=o.id,projet=path,etat="annule",detail=o.type=="autorisation"?"Autorisation refusée":"Classé par l’utilisateur"});
    Journal(path);return true;}
   case "opHistory":Post(new{op="opHistory",path,value=m.value,rows=Store.History(m.value).Where(o=>Relocation.Same(o.projet,path)).Select(o=>new{o.etat,o.preuve,o.detail,o.agent,o.client,date=Services.Local(o.date)})});return true;
   case "freeFile":Store.Free(m.value);Snapshot(path);return true;
   case "remoteCopies":Later(path,"Lecture des copies…",()=>new{op="remoteCopies",path,rows=new Site(Store.Project(path),Services.Copies(dataRoot,path)).Copies().Select(k=>new{k.id,k.fichier,k.cible,date=Services.Local(k.date)})});return true;
   case "remoteRestore":{
    var c=Store.Project(path);var site=new Site(c,Services.Copies(dataRoot,path));var k=site.Known(m.value);
    if(MessageBox.Show(this,"Remettre en ligne cette copie ?\n\n"+k.cible+"\nVersion du "+Services.Local(k.date)+"\n\nLa version actuelle du serveur sera d’abord sauvegardée.","Restaurer sur le site",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return true;
    Later(path,"Restauration en ligne…",()=>{
     var o=Store.Log(new Operation{projet=path,service="ovh",type="restauration",cible=k.cible,etat="prepare",detail="Demandé dans Atelier AI"});
     try{var r=site.Restore(k.id,(s,v)=>Store.Log(new Operation{id=o.id,projet=path,service="ovh",type="restauration",cible=k.cible,etat=s,preuve=v}));return new{op="say",value=r.fichier+" · "+r.etat+" · "+r.https};}
     catch(Exception e){Store.Log(new Operation{id=o.id,projet=path,etat="bloque",detail=e.Message});throw;}
    });return true;}
   case "capture":{
    var pages=(m.value??"").Split(new[]{'\r','\n',' ',','},StringSplitOptions.RemoveEmptyEntries);
    Later(path,"Captures et contrôle des liens dans le navigateur isolé…",()=>{
     var r=Preview.Run(pages,Path.Combine(Services.Copies(dataRoot,path),"Apercus",DateTime.Now.ToString("yyyy-MM-dd_HHmmss")));
     Store.Log(new Operation{projet=path,service="https",type="apercu",cible=String.Join(" ",pages),etat="simule",preuve=r.vues.Count(v=>v.erreur=="")+"/"+r.vues.Count+" captures · "+r.casses.Count+" lien(s) cassé(s) sur "+r.liens,detail=r.dossier});
     return new{op="captures",path,r.dossier,r.liens,r.casses,vues=r.vues.Select(v=>new{v.page,v.langue,v.format,v.theme,v.titre,v.erreur,v.debordement,v.capture,thumb=Thumb(v.capture)})};});return true;}
   case "seo":Later(path,"Lecture de Search Console…",()=>new{op="seo",path,value=Seo.Read(Store.Project(path),m.name,m.brief,m.value,"")});return true;
  }
  return false;
 }
 async void Rounds(){
  if(watching)return;watching=true;
  try{
   var due=await Task.Run(()=>Store.Projects().SelectMany(c=>c.surveillances.Where(s=>Services.Due(s,DateTime.UtcNow)).Select(s=>new{c.path,s})).ToArray());
   foreach(var d in due){
    if(!projects.Any(p=>Relocation.Same(p.path,d.path)))continue;
    var s=d.s;string news=await Task.Run(()=>Services.Watch(s,DateTime.UtcNow));if(IsDisposed)return;
    Store.Change<List<Config>,bool>("services.json",all=>{
     var c=all.Find(v=>Relocation.Same(v.path,d.path));var t=c==null||c.surveillances==null?null:c.surveillances.Find(v=>v.id==s.id&&v.url==s.url);
     if(t==null)return false;t.etat=s.etat;t.dernier=s.dernier;t.detail=s.detail;t.depuis=s.depuis;return true;
    });
    if(news==null)continue;
    Store.Log(new Operation{projet=d.path,service="https",type="surveillance",cible=s.url,etat="verifie",preuve=news});
    Post(new{op="alert",path=d.path,value=Label(d.path)+" · "+news});
   }
  }catch(Exception e){if(!IsDisposed)Post(new{op="warn",value="Surveillance : "+e.Message});}
  finally{watching=false;}
 }
}
