using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;

// The state of the card in the window, and the heavy requests sent one by one when it is free.
partial class App {
 [DllImport("kernel32.dll")] static extern uint SetThreadExecutionState(uint flags);
 readonly Timer cardTimer=new Timer{Interval=5000};readonly Queue<int> loads=new Queue<int>(),others=new Queue<int>();
 Carte card=new Carte{etat="",raison="Lecture de la carte…"};DateTime freeSince=DateTime.MaxValue,saved,opened=DateTime.UtcNow;
 readonly Dictionary<string,DateTime> handUse=new Dictionary<string,DateTime>();readonly HashSet<string> touched=new HashSet<string>();readonly HashSet<int> typing=new HashSet<int>();
 bool measuring;uint awake;
 const int Calme=120;
 void SetupCard(){
  if(test)return;
  cardTimer.Tick+=(s,e)=>Measure();cardTimer.Start();
  // Windows keeps the PC awake only as long as this window asks for it.
  FormClosed+=(s,e)=>{cardTimer.Dispose();SetThreadExecutionState(0x80000000);};
 }
 // What is being typed in the terminal must not be mixed with a waiting request.
 void Typed(int id,string text){
  if(text.IndexOfAny(new[]{'\r','\x03','\x15'})>=0||text=="\x1b")typing.Remove(id);
  else if(text.Any(c=>c>=' '&&c!='\x7f')&&!text.StartsWith("\x1b"))typing.Add(id);
 }
 void Measure(){
  if(measuring)return;measuring=true;
  Quietly(async()=>{
   try{
    var r=await Task.Run(()=>Carte.Lire());if(IsDisposed)return;
    var q=await Task.Run(()=>FileAttente.Lire());if(IsDisposed)return;var now=DateTime.UtcNow;
    if(r.charge>=0){loads.Enqueue(r.charge);while(loads.Count>12)loads.Dequeue();}
    if(r.ouverts.Length==0||r.autres<0)others.Clear();else{others.Enqueue(r.autres);while(others.Count>12)others.Dequeue();}
    foreach(var gone in handUse.Keys.Where(k=>!r.ouverts.Contains(k)).ToArray()){handUse.Remove(gone);touched.Remove(gone);}
    // Just opened, or already there when this window opened: nobody knows yet who uses it.
    foreach(var name in r.ouverts)if(!handUse.ContainsKey(name))handUse[name]=now;
    if(r.devant!=""&&r.absent<60){handUse[r.devant]=now;touched.Add(r.devant);}
    var fresh=r.ouverts.Where(p=>handUse[p]>now.AddMinutes(-q.absence)).OrderByDescending(p=>handUse[p]).ToArray();
    string recent=fresh.FirstOrDefault(touched.Contains)??"",hold=fresh.Length>0?fresh[0]+" est ouvert. La file attend "+q.absence+" min sans utilisation.":"";
    var c=Carte.Juger(loads.Count==0?-1:(int)loads.Average(),others.Count==0?-1:(int)others.Average(),r,recent,hold,q.absence);
    // Shown: the last fifteen seconds. The queue keeps the average of a minute.
    if(loads.Count>0)c.charge=(int)loads.Skip(loads.Count-3).Average();
    c.qui=Who(r,c.charge);
    if(c.etat!="libre")freeSince=DateTime.MaxValue;else if(freeSince==DateTime.MaxValue)freeSince=now;
    c.depuis=c.etat=="libre"?(int)(now-freeSince).TotalSeconds:0;
    bool changed=c.etat!=card.etat||c.raison!=card.raison||!c.pour.SequenceEqual(card.pour)||!c.qui.SequenceEqual(card.qui),ready=c.depuis>=Calme!=card.depuis>=Calme;card=c;
    if(changed||saved<now.AddSeconds(-30)){saved=now;Carte.Save(dataRoot,c);}
    if(changed||ready||c.charge!=shown){shown=c.charge;Post(new{op="card",carte=c});}
    // An agent may have asked for the card, or given it back, without this window.
    string seen=String.Join("|",q.taches.Select(t=>t.id+t.etat+t.raison+Tab(t)));if(seen!=listed){listed=seen;ShowQueue();}
    Advance(q,now);Conduct(now);Converse(now);
    uint want=q.veille&&q.taches.Any(t=>t.etat=="attend"||t.etat=="parti")?0x80000001:0x80000000;
    if(want!=awake){awake=want;SetThreadExecutionState(want);}
   }finally{measuring=false;}
  });
 }
 // A program started by an agent belongs to the project of its conversation, even when its files are elsewhere.
 string[] Who(Carte.Releve r,int charge){
  Dictionary<int,int> up=null;
  return Carte.Noms(r.usages,charge,projects.Select(p=>new KeyValuePair<string,string>(p.path,p.name)).ToArray(),pid=>{
   up=up??Pty.Parents();int at=pid;
   for(int i=0;i<15;i++){var tab=terms.Values.FirstOrDefault(t=>t.fiche.shell==at);if(tab!=null)return tab.fiche.projet;int next;if(!up.TryGetValue(at,out next)||next==0||next==at)return "";at=next;}
   return "";
  });
 }
 int shown=-100;string listed;
 int Tab(Attente a){return terms.Where(t=>a.lien!=""?t.Value.fiche.lien==a.lien:t.Value.fiche.cle==a.cle).Select(t=>t.Key).FirstOrDefault();}
 static bool Calm(Follow f){return f.task==null&&f.last!=null&&(f.last!=""||f.spoke)&&f.last!="busy"&&f.last!="ask"&&f.last!="agents";}
 // Why a request still waits. Empty: it can go.
 string Blocked(Attente a,Attentes q,DateTime now,bool force){
  DateTime at;int id=Tab(a);Follow f;
  if(id==0)return now<opened.AddSeconds(30)?"Retour des onglets…":"L’onglet est fermé.";
  if(!live.TryGetValue(id,out f)||!(terms[id].Running("codex.exe")||terms[id].Running("claude.exe")))return "Le client n’est pas ouvert dans cet onglet.";
  if(f.last=="ask")return "L’onglet attend une validation.";
  if(!Calm(f))return "L’onglet travaille encore.";
  if(typing.Contains(id))return "Un texte est commencé dans l’onglet.";
  if(q.taches.Any(t=>t.etat=="parti"))return "Une autre tâche de la file est en cours.";
  if(force)return "";
  if(a.apres!=""&&DateTime.TryParse(a.apres,null,System.Globalization.DateTimeStyles.RoundtripKind,out at)&&at>now)return "À partir de "+at.ToLocalTime().ToString(at.ToLocalTime().Date==DateTime.Today?"HH:mm":"ddd d MMM HH:mm",System.Globalization.CultureInfo.GetCultureInfo("fr-FR"))+".";
  if(card.etat!="libre")return card.raison;
  if(a.seul&&card.ouverts.Length>0)return "Attend la fermeture de "+String.Join(" et ",card.ouverts)+".";
  if((now-freeSince).TotalSeconds<Calme)return "La carte vient de se libérer, vérification pendant deux minutes.";
  return "";
 }
 // When the tab of a waiting request was first seen closed.
 readonly Dictionary<string,DateTime> orphans=new Dictionary<string,DateTime>();
 void Advance(Attentes q,DateTime now){
  var set=new Dictionary<string,Action<Attente>>();var old=FileAttente.Passees(q,now);
  if(old.Count>0){FileAttente.Changer(f=>f.taches.RemoveAll(t=>old.Contains(t.id)&&(t.etat=="fini"||t.etat=="echec")));q.taches.RemoveAll(t=>old.Contains(t.id));ShowQueue();}
  foreach(var x in q.taches.Where(t=>t.etat=="attend"&&t.auto)){
   DateTime since;if(Tab(x)!=0||now<opened.AddSeconds(60)){orphans.Remove(x.id);continue;}
   if(!orphans.TryGetValue(x.id,out since))orphans[x.id]=now;
   // The agent asks again if its conversation is opened later.
   else if(since<now.AddMinutes(-10)){orphans.Remove(x.id);set[x.id]=t=>{if(t.etat!="attend")return;t.etat="echec";t.fin=Store.Now();t.raison="L’onglet de cet agent est fermé : sa demande est retirée de la file.";};}
  }
  foreach(var x in q.taches.Where(t=>t.etat=="parti")){
   var a=x;int id=Tab(a);Follow f=null;if(id!=0)live.TryGetValue(id,out f);DateTime left;DateTime.TryParse(a.depart,null,System.Globalization.DateTimeStyles.RoundtripKind,out left);
   // A very short answer begins and ends between two looks at the client: it is counted instead.
   bool answered=f!=null&&f.log!=null&&f.log.replies>a.reponses;
   if(f!=null&&f.task!=null||answered&&!a.vu){if(!a.vu)set[a.id]=t=>t.vu=true;}
   else if(f==null){if(now>opened.AddSeconds(60)&&now>left.AddSeconds(60))set[a.id]=t=>{t.etat="echec";t.fin=Store.Now();t.raison="L’onglet s’est fermé pendant la tâche.";};}
   else if(a.vu&&Calm(f))set[a.id]=t=>{t.etat="fini";t.fin=Store.Now();t.raison="";};
   else if(!a.vu&&left<now.AddSeconds(-90))set[a.id]=t=>{t.etat="echec";t.fin=Store.Now();t.raison="Le client n’a pas démarré. Regarde son onglet avant de recommencer.";};
  }
  Attente go=null;
  foreach(var x in q.taches.Where(t=>t.etat=="attend")){
   string why=Blocked(x,q,now,false);if(why==""&&go==null)go=x;
   else if(why!=x.raison&&!set.ContainsKey(x.id))set[x.id]=t=>t.raison=why;
  }
  if(set.Count>0){FileAttente.Changer(f=>{foreach(var t in f.taches)if(set.ContainsKey(t.id))set[t.id](t);return 0;});ShowQueue();}
  if(go!=null)Launch(go.id);
 }
 void Launch(string id){
  var due=FileAttente.Lire().taches.Find(v=>v.id==id);int tab=due==null?0:Tab(due);Follow client;if(tab==0||!live.TryGetValue(tab,out client))return;
  int answers=client.log==null?0:client.log.replies;
  // Marked first: a request is never sent twice, even if the window stops here.
  var a=FileAttente.Changer(f=>{var t=f.taches.Find(v=>v.id==id&&v.etat=="attend");if(t==null||f.taches.Any(v=>v.etat=="parti"))return null;t.etat="parti";t.depart=Store.Now();t.raison="";t.reponses=answers;return t;});
  if(a==null)return;
  Submit(terms[tab],a.texte);freeSince=DateTime.MaxValue;
  Post(new{op="queueGone",id=tab,value=a.texte.Length>90?a.texte.Substring(0,90)+"…":a.texte});ShowQueue();
 }
 // Pastes a message and sends it, then makes sure that Claude has taken it. lost: nothing worked, the text may still be in the tab.
 void Submit(Session t,string text,Action lost=null){
  int id=terms.Where(v=>v.Value==t).Select(v=>v.Key).FirstOrDefault();bool claude=t.Running("claude.exe");var before=claude?Etat.Claude(t.Child("claude.exe")):new Etat();
  t.Send("\x1b[200~"+System.Text.RegularExpressions.Regex.Replace(text.Replace("\r\n","\n"),"[\\x00-\\x08\\x0b-\\x1f]"," ")+"\x1b[201~");
  int ms=0,pressed=0;var enter=new Timer{Interval=200};
  enter.Tick+=(s,e)=>{
   ms+=200;if(ms<400)return;string next="entree";
   if(pressed>0){
    if(IsDisposed||before.live==""||typing.Contains(id)||!t.Running("claude.exe"))next="pris";else next=Etat.Envoi(before,Etat.Claude(t.Child("claude.exe")),ms,pressed);
   }
   if(next=="entree"){pressed++;t.Send("\r");}
   if(next!="pris"&&next!="perdu")return;
   enter.Stop();enter.Dispose();if(next!="perdu"||IsDisposed)return;
   Erreurs.Note("envoi","Message non pris par l’onglet "+id);if(lost!=null)lost();else Post(new{op="stuck",id});
  };enter.Start();
 }
 void ShowQueue(){
  var q=test?new Attentes():FileAttente.Lire();
  Post(new{op="queue",carte=card,q.absence,q.veille,rows=q.taches.OrderBy(t=>t.etat=="parti"?0:t.etat=="attend"?1:2).ThenBy(t=>t.etat=="attend"?t.cree:"").ThenByDescending(t=>t.fin).Select(t=>new{t.id,t.nom,t.etat,t.raison,t.texte,t.agent,t.auto,t.seul,t.cle,t.lien,t.cree,name=Label(t.projet),path=t.projet,tab=Tab(t),date=Services.Local(t.etat=="attend"?t.cree:t.etat=="parti"?t.depart:t.fin)}).ToArray()});
 }
 bool Waits(Msg m){
  if(m.op==null||!m.op.StartsWith("queue"))return false;
  if(m.op=="queue"||test){ShowQueue();return true;}
  Session t;
  switch(m.op){
   case "queueAdd":{
    if(!terms.TryGetValue(m.id,out t)||!live.ContainsKey(m.id))throw new Exception("Choisis un onglet Claude ou Codex ouvert.");
    DateTime at;string after="";if(!String.IsNullOrEmpty(m.data)){if(!DateTime.TryParse(m.data,null,System.Globalization.DateTimeStyles.RoundtripKind,out at))throw new Exception("Heure invalide.");after=at.ToUniversalTime().ToString("o");}
    FileAttente.Ajouter(new Attente{projet=t.fiche.projet,cle=t.fiche.cle,lien=t.fiche.lien??"",agent=t.fiche.agent,nom=m.name??"",texte=m.value,apres=after,seul=m.sure});
    Post(new{op="queueAdded"});break;}
   case "queueGo":{
    var q=FileAttente.Lire();var a=q.taches.Find(v=>v.id==m.value&&v.etat=="attend");if(a==null)break;
    string why=Blocked(a,q,DateTime.UtcNow,true);if(why!="")throw new Exception(why);Launch(a.id);return true;}
   case "queueDrop":FileAttente.Retirer(m.value);break;
   // The client may have gone on alone, or stopped: the user frees the place.
   case "queueEnd":FileAttente.Changer(f=>{foreach(var v in f.taches.Where(v=>v.id==m.value&&v.etat=="parti")){v.etat="fini";v.fin=Store.Now();}return 0;});break;
   case "queueTab":{
    if(!terms.TryGetValue(m.id,out t)||!live.ContainsKey(m.id))throw new Exception("Choisis un onglet Claude ou Codex ouvert.");
    FileAttente.Changer(f=>{foreach(var v in f.taches.Where(v=>v.id==m.value&&v.etat=="attend")){v.cle=t.fiche.cle;v.lien=t.fiche.lien??"";v.auto=false;v.projet=t.fiche.projet;v.agent=t.fiche.agent;v.nom=m.name??"";}return 0;});break;}
   case "queueSet":FileAttente.Changer(f=>{f.absence=Math.Max(1,Math.Min(120,m.x));f.veille=m.sure;return 0;});break;
  }
  ShowQueue();Measure();return true;
 }
}
