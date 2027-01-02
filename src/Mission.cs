using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;

// Starts each step of a mission, watches it, and stops where the user decides.
partial class App {
 static string Millions(long n){return n>=1000000?(n/1000000.0).ToString("0.#",CultureInfo.GetCultureInfo("fr-FR"))+" million"+(n>=2000000?"s":""):(n/1000)+" 000";}
 int TabOf(Etape e){return e==null||e.cle==""?0:terms.Where(t=>t.Value.fiche.cle==e.cle).Select(t=>t.Key).FirstOrDefault();}
 static DateTime Utc(string t){DateTime d;return DateTime.TryParse(t,null,DateTimeStyles.RoundtripKind,out d)?d:DateTime.MinValue;}
 // The user's own folder of reports. Second opinions go beside: they are not the state of the project.
 string ReportFor(Mission m,Etape e){
  var p=projects.Find(v=>Relocation.Same(v.path,m.projet));if(p==null)throw new Refus("Ce projet n’est plus dans la liste.");
  string folder=String.IsNullOrEmpty(p.folder)?Path.Combine(Work(p),"Rapports"):Dir(p.folder);if(!m.etapes.Contains(e)||e.genre!="")folder=Path.Combine(folder,"Relectures");
  string name=String.Concat((p.name+" - "+(m.etapes.Contains(e)?Missions.Titre(e):"Relecture "+Missions.Titre(m.etapes[m.Courante()]))).Select(c=>Path.GetInvalidFileNameChars().Contains(c)||c=='%'?'-':c)).Trim();if(name.Length>90)name=name.Substring(0,90);
  string file=Path.Combine(folder,DateTime.Now.ToString("yyyy-MM-dd_HHmmss_fff_")+name+".md");
  if(file.Length>255)throw new Refus("Chemin trop long. Choisis un dossier de rapports plus court.");return file;
 }
 void Conduct(DateTime now){
  var all=Missions.Lire();if(!all.Any(m=>m.Active))return;
  string before=Store.Json().Serialize(all);var after=new List<object>();
  foreach(var m in all.Where(v=>v.Active)){
   int i=m.Courante();if(i<0)continue;var e=m.etapes[i];
   // The sortings of 0.11.0 were missions.
   if(e.genre=="fiche"){m.etat="arretee";m.fin=Store.Now();m.raison="Le tri des réglages se fait maintenant sans mission.";continue;}
   try{
    Drive(m,e,i,now,after);if(e.relecture!=null)Drive(m,e.relecture,i,now,after);
    if(m.plafond>0&&m.etat=="encours"&&m.Jetons()>=m.plafond){m.etat="pause";m.raison="Plafond de "+Millions(m.plafond)+" de tokens atteint.";m.coupe=true;}
    if(m.coupe)Cut(m,e);
   }catch(Refus x){e.etat="echec";e.raison=x.Message;}catch(IOException x){e.raison=x.Message;}catch(Exception x){e.etat="echec";e.raison=x.Message;Erreurs.Note("mission",x.ToString());}
  }
  string done=Store.Json().Serialize(all);
  if(done!=before){Missions.Changer(list=>{list.Clear();list.AddRange(all);return 0;});ShowMissions();}
  foreach(var x in after)Post(x);
 }
 // Interrupts a client that thinks, never a command that runs: a render or a save must not be cut.
 void Cut(Mission m,Etape e){
  bool rest=true;
  foreach(var s in new[]{e,e.relecture}){
   int id=TabOf(s);Follow f;if(id==0||!live.TryGetValue(id,out f)||Calm(f))continue;rest=false;
   if(f.last=="busy"&&f.log!=null&&!f.log.Tooling)terms[id].Send("\x1b");
  }
  if(rest)m.coupe=false;
 }
 void Drive(Mission m,Etape e,int i,DateTime now,List<object> after){
  bool main=m.etapes.Contains(e);
  if(e.etat=="attend"){
   // The page that opens the tabs must be there first.
   if(m.etat!="encours"||copying||now<opened.AddSeconds(10))return;
   if(e.carte){
    string why=card.etat!="libre"?card.raison:(now-freeSince).TotalSeconds<Calme?"La carte vient de se libérer, vérification pendant deux minutes.":FileAttente.Lire().taches.Any(t=>t.etat=="parti")?"Une tâche de la file utilise la carte.":"";
    if(why!=""){e.raison=why;return;}
   }
   e.rapport=ReportFor(m,e);e.vu=0;e.etat="lance";e.depart=Store.Now();e.raison="";e.bilan=e.suite="";
   after.Add(new{op="missionStart",path=m.projet,e.client,title=(main?Missions.Titre(e):"Relecture "+Missions.Titre(m.etapes[i]))+" · "+Label(m.projet),value=m.id,x=i,relecture=!main});return;
  }
  if(e.etat=="lance"){if(Utc(e.depart)<now.AddSeconds(-90)){e.etat="echec";e.raison="Le client n’a pas pu s’ouvrir.";}return;}
  if(e.etat!="travail")return;
  int id=TabOf(e);Follow f=null;if(id!=0)live.TryGetValue(id,out f);
  if(f==null){
   if(now<opened.AddSeconds(60)||Utc(e.depart)>now.AddSeconds(-60))return;
   if(Missions.Pret(e,now))Finish(m,e);else{e.etat="echec";e.raison=Missions.Ferme;e.question=false;}
   return;
  }
  if(f.log!=null)e.jetons=Math.Max(e.jetons,f.log.Spent()+f.helpers);
  if(!Calm(f)){f.rest=0;e.question=false;e.raison=f.last=="ask"?"Attend ta validation dans l’onglet.":"";return;}
  if(Missions.Pret(e,now)){Finish(m,e);return;}
  if(++f.rest<3)return;
  bool answered=f.log!=null&&f.log.replies>e.reponses;
  if(f.last=="interrupted"){e.question=m.etat=="encours";e.raison="Interrompu avant son rapport.";}
  else if(!answered){if(Utc(e.depart)<now.AddMinutes(-3)){e.question=true;e.raison="Le client n’a pas commencé. Regarde son onglet.";}}
  else if(e.lien!=""&&FileAttente.Lire().taches.Any(t=>t.lien==e.lien&&t.etat=="attend")){e.question=false;e.raison="Attend la carte graphique.";}
  else if(Echanges.Attendue(Echanges.Lire(),e.cle,e.lien)){e.question=false;e.raison="Attend la réponse d’un autre projet.";}
  else{e.question=true;e.raison=System.Text.RegularExpressions.Regex.IsMatch(f.log==null?"":f.log.answer??"",@"(?i)hit your .{0,30}limit|usage limit|limit reached")?"Limite d’utilisation atteinte. L’autre client peut reprendre l’étape.":"S’est arrêté sans rendre son rapport. Lis sa réponse dans l’onglet.";}
 }
 void Finish(Mission m,Etape e){
  Missions.Rendre(m,e,m.projet,Store.Now());
  var p=projects.Find(v=>Relocation.Same(v.path,m.projet));
  if(p!=null&&String.IsNullOrEmpty(p.folder)&&m.etapes.Contains(e)&&e.genre==""){p.folder=Path.GetDirectoryName(e.rapport);Save();ListProjects();}
 }
 // The tab asked by a mission: what its client receives.
 string Ordered(Msg m){
  var s=Missions.Lire().Find(v=>v.id==m.mission);if(s==null||m.step<0||m.step>=s.etapes.Count)throw new Exception("Mission introuvable.");
  var e=s.etapes[m.step];if(m.sure){if(e.relecture==null)throw new Exception("Relecture introuvable.");if(e.relecture.etat!="lance")throw new Exception("Relecture déjà lancée.");return Missions.Relire(s,e.relecture,e,e.relecture.rapport);}
  if(e.etat!="lance")throw new Exception("Étape déjà lancée.");return Missions.Message(s,m.step,e.rapport);
 }
 void Bound(Msg m,Session t){
  var e=Missions.Changer(all=>{var s=all.Find(v=>v.id==m.mission);if(s==null)return null;var x=s.etapes[m.step];if(m.sure)x=x.relecture;x.cle=t.fiche.cle;x.lien=t.fiche.lien??"";x.etat="travail";x.depart=Store.Now();x.reponses=0;x.raison="";return x;});
  // The card is held for the whole step: the other requests wait.
  if(e!=null&&e.carte)FileAttente.Changer(f=>{var a=FileAttente.Nouvelle(new Attente{projet=t.fiche.projet,nom="Mission",cle=e.cle,lien=e.lien,agent=e.client,auto=true,texte="Étape de mission : "+Missions.Titre(e),etat="parti",depart=Store.Now()});f.taches.Add(a);return 0;});
  ShowMissions();
 }
 // The client could not be opened: said on the step, not only in a passing message.
 void Unbound(Msg m,string why){Missions.Changer(all=>{var s=all.Find(v=>v.id==m.mission);if(s==null||m.step<0||m.step>=s.etapes.Count)return 0;var x=m.sure?s.etapes[m.step].relecture:s.etapes[m.step];if(x!=null&&x.etat=="lance"){x.etat="echec";x.raison=why;}return 0;});ShowMissions();}
 object Row(Etape e){return e==null?null:new{nom=Missions.Titre(e),role=e.nom,e.genre,agent=e.client,e.consigne,e.etat,e.raison,question=e.question&&e.raison!=Missions.Ferme,ferme=e.etat=="echec"&&e.raison==Missions.Ferme,e.valider,e.carte,e.bilan,e.suite,e.essais,e.rapport,jetons=e.jetons+e.avant,tab=TabOf(e),date=Services.Local(e.fin!=""?e.fin:e.depart),relecture=Row(e.relecture)};}
 void ShowMissions(){
  var all=test?new List<Mission>():Missions.Lire();
  Post(new{op="missions",rows=all.OrderBy(m=>m.Active?0:1).ThenByDescending(m=>m.cree,StringComparer.Ordinal).Select(m=>new{m.id,path=m.projet,name=Label(m.projet),m.objectif,m.etat,m.raison,plafond=m.plafond,jetons=m.Jetons(),date=Services.Local(m.cree),courante=m.Courante(),etapes=m.etapes.Select(Row).ToArray()}).ToArray()});
 }
 // Sends a message of the mission to the client of a step, when it waits for one.
 bool Tell(Etape e,string text){
  int id=TabOf(e);Follow f;if(id==0||!live.TryGetValue(id,out f)||!(terms[id].Running("codex.exe")||terms[id].Running("claude.exe")))return false;
  if(!Calm(f))throw new Exception("L’onglet travaille encore ou attend une validation.");
  if(typing.Contains(id))throw new Exception("Un texte est commencé dans l’onglet. Envoie-le ou efface-le d’abord.");
  e.reponses=f.log==null?0:f.log.replies;e.etat="travail";e.question=false;e.raison="";e.depart=Store.Now();f.rest=0;Submit(terms[id],text);Post(new{op="missionSent",id});return true;
 }
 bool MissionsPage(Msg m){
  if(m.op==null||!m.op.StartsWith("mission")&&!m.op.StartsWith("know"))return false;
  if(m.op=="know"){var roots=Known();string q=m.value;Quietly(async()=>{var r=await Task.Run(()=>Savoir.Chercher(roots,q,30));int used=0,size=0;var all=await Task.Run(()=>{var v=Savoir.Passages(roots,q);size=Fiches.Sources(v,out used).Length;return v.Count;});if(!IsDisposed)Post(new{op="know",value=q,r.fichiers,rows=r.trouves,passages=used,taille=size,coupe=used<all});});return true;}
  if(m.op=="knowRead"){var roots=Known();string file=m.value;Quietly(async()=>{var text=await Task.Run(()=>Savoir.Lire(roots,file));if(!IsDisposed)Post(new{op="knowText",value=file,text});});return true;}
  if(m.op=="missions"||test){ShowMissions();return true;}
  if(m.op=="missionAgents"){
   var found=projects.Find(v=>v.path==m.path);if(found==null)return true;
   Post(new{op="missionAgents",found.path,rows=Agents.Scan(found.path).Where(a=>a.note!="Profil illisible").GroupBy(a=>a.nom.ToLowerInvariant()).Select(g=>new{g.First().nom,g.First().description}).ToArray()});return true;
  }
  if(m.op=="missionNew"||m.op=="missionTask"){
   var p=projects.Find(v=>v.path==m.path);if(p==null)throw new Exception("Projet introuvable.");
   if(!m.sure){
    var clients=Occupants.Clients(Work(p));bool same=paths.Any(v=>terms.ContainsKey(v.Key)&&Relocation.Same(v.Value,p.path));
    if(clients.Length>0||same){Post(new{op="missionConflict",value=m.op});return true;}
   }
   if(m.op=="missionTask"){var w=Of(p.path);string task=m.value,by=m.agent;var t=w.Read(task);Missions.Relecture(p.path,t.titre==""?"tâche sans titre":t.titre,by,t.changements.Select(c=>c.fichier));}
   else Missions.Creer(p.path,m.value,(long)m.x*100000,Store.Json().Deserialize<List<Etape>>(m.data));
   Post(new{op="missionMade"});Conduct(DateTime.UtcNow);ShowMissions();return true;
  }
  Missions.Changer(all=>{
   var s=all.Find(v=>v.id==m.value);if(s==null)throw new Exception("Mission introuvable.");
   int i=s.Courante();var e=i<0?null:s.etapes[i];Action must=()=>{if(e==null||!s.Active)throw new Exception("Cette mission est terminée.");};
   Action still=()=>{int id=TabOf(e);Follow f;if(id!=0&&live.TryGetValue(id,out f)&&!Calm(f))throw new Exception("L’onglet de cette étape travaille encore. Arrête-le ou attends.");};
   switch(m.op){
    case "missionOk":must();if(e.etat!="avalider"&&!e.question&&e.etat!="echec")throw new Exception("Cette étape n’est pas terminée.");still();Missions.Accepter(s,e,Store.Now());break;
    case "missionFix":{
     must();still();string why=(m.brief??"").Trim();if(why=="")throw new Exception("Écris d’abord la correction.");
     if(e.etat!="avalider"&&!e.question)throw new Exception("Cette étape n’est pas terminée.");
     if(Tell(e,Missions.Corriger(e,why)))Missions.Oublier(e);else Missions.Refaire(s,e,"",why);break;}
    case "missionRetry":must();still();Missions.Refaire(s,e,m.agent,m.brief);break;
    case "missionReview":must();if(e.etat!="avalider")throw new Exception("Attends le rapport de l’étape.");if(e.relecture!=null&&e.relecture.Travaille)throw new Exception("Une relecture est en cours.");
     Missions.Oublier(e);e.relecture=new Etape{nom=e.nom,genre="relecture",client=m.agent=="codex"?"codex":"claude"};if(s.etat=="pause"){s.etat="encours";s.raison="";}break;
    case "missionApply":{
     must();still();if(e.relecture==null||e.relecture.etat!="faite")throw new Exception("La relecture n’est pas terminée.");
     string why="lis la relecture "+e.relecture.rapport+", vérifie chaque remarque, corrige celles qui sont fondées et explique dans ton rapport celles que tu écartes"+(String.IsNullOrWhiteSpace(m.brief)?"":". "+m.brief.Trim());
     if(Tell(e,Missions.Corriger(e,why)))Missions.Oublier(e);else Missions.Refaire(s,e,"",why);break;}
    case "missionPause":must();s.etat="pause";s.raison="Mise en pause. L’étape en cours va jusqu’à son rapport.";break;
    case "missionGo":must();
     if(m.x>0)s.plafond+=(long)m.x*100000;if(s.plafond>0&&s.Jetons()>=s.plafond)throw new Exception("Le plafond est atteint. Ajoute des tokens pour continuer.");
     s.etat="encours";s.raison="";s.coupe=false;
     {int id=TabOf(e);Follow f;if(e.etat=="travail"&&id!=0&&live.TryGetValue(id,out f)&&f.last=="interrupted")Tell(e,"Reprends ton étape là où elle s’est arrêtée, puis écris ton rapport à l’endroit prévu : "+e.rapport+".");}break;
    case "missionStop":must();s.etat="arretee";s.fin=Store.Now();s.raison="";s.coupe=false;break;
    case "missionDrop":if(s.Active)throw new Exception("Arrête d’abord la mission.");all.Remove(s);break;
   }
   return 0;
  });
  Conduct(DateTime.UtcNow);ShowMissions();return true;
 }
}
