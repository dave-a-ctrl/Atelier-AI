using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

// A goal, and the agents that work on it one after the other. Each one runs in its own tab and hands a report to the next.
public class Etape {
 // attend, lance, travail, avalider, faite, echec
 public string nom="",fiche="",client="claude",consigne="",etat="attend",raison="",commentaire="",genre="";
 public string cle="",lien="",depart="",fin="",rapport="",bilan="",suite="";
 // question: the agent stopped without its report, the user has to look.
 public bool valider=true,carte,question;
 // jetons: this try. avant: the previous ones. vu: the version of the report already read. reponses: answers given before the last message.
 public long jetons,avant,vu;public int essais,reponses;
 public Etape relecture;
 public bool Travaille{get{return etat=="lance"||etat=="travail";}}
}
public class Mission {
 // encours, pause, finie, arretee
 public string id="",projet="",objectif="",etat="encours",raison="",cree="",fin="";
 // plafond: new tokens, without what is read again from the cache. 0: none. coupe: the client must be interrupted.
 public long plafond;public bool coupe;public List<Etape> etapes=new List<Etape>();
 public long Jetons(){return etapes.Sum(e=>e.jetons+e.avant+(e.relecture==null?0:e.relecture.jetons+e.relecture.avant));}
 public int Courante(){return etapes.FindIndex(e=>e.etat!="faite");}
 public bool Active{get{return etat=="encours"||etat=="pause";}}
}
public static class Missions {
 const string Nom="missions.json";
 public const int Longueur=6000;
 public static List<Mission> Lire(){return Store.Read<List<Mission>>(Nom);}
 public static T Changer<T>(Func<List<Mission>,T> fn){return Store.Change<List<Mission>,T>(Nom,all=>{
  var r=fn(all);var old=all.Where(m=>!m.Active).OrderByDescending(m=>m.fin,StringComparer.Ordinal).Skip(30).ToList();all.RemoveAll(old.Contains);return r;});}
 static string Un(string text,int most){string s=Regex.Replace(text??"",@"\s+"," ").Trim();return s.Length>most?s.Substring(0,most)+"…":s;}
 public static string Titre(Etape e){return e.nom==""?"Étape libre":e.nom.Substring(0,1).ToUpper()+e.nom.Substring(1);}
 public static Mission Creer(string projet,string objectif,long plafond,List<Etape> etapes){
  objectif=(objectif??"").Trim();
  if(objectif=="")throw new Refus("Écris d’abord l’objectif.");if(objectif.Length>1800)throw new Refus("Objectif trop long : 1 800 caractères au plus.");
  if(etapes==null||etapes.Count==0)throw new Refus("Ajoute au moins une étape.");if(etapes.Count>12)throw new Refus("12 étapes au plus.");
  var known=Agents.Scan(projet);var list=new List<Etape>();
  foreach(var e in etapes){
   // Only what the user chooses is kept from the page.
   var s=new Etape{nom=Un(e.nom,60),client=e.client=="codex"?"codex":"claude",consigne=Un(e.consigne,600),valider=e.valider,carte=e.carte};
   if(s.nom!=""){
    var a=known.Where(v=>String.Equals(v.nom,s.nom,StringComparison.OrdinalIgnoreCase)).OrderBy(v=>v.origine=="projet"?0:1).ThenBy(v=>v.format==s.client?0:1).FirstOrDefault();
    if(a==null)throw new Refus("Agent introuvable : "+s.nom+". Ouvre de nouveau la page.");s.fiche=a.fichier;
   }else if(s.consigne=="")throw new Refus("Écris la consigne de l’étape libre.");
   list.Add(s);
  }
  return Changer(all=>{
   if(all.Any(m=>m.Active&&Relocation.Same(m.projet,projet)&&m.etapes.All(e=>e.genre=="")))throw new Refus("Une mission est déjà ouverte dans ce projet. Termine-la ou arrête-la d’abord.");
   var n=new Mission{id=Guid.NewGuid().ToString("N").Substring(0,8),projet=projet,objectif=objectif,plafond=Math.Max(0,plafond),cree=Store.Now(),etapes=list};all.Add(n);return n;});
 }
 // A second look at a task done outside a mission.
 public static Mission Relecture(string projet,string titre,string client,IEnumerable<string> fichiers){
  string files=String.Join(" ; ",fichiers.Take(40));if(files.Length>2200)files=files.Substring(0,2200)+"…";
  return Changer(all=>{
   var n=new Mission{id=Guid.NewGuid().ToString("N").Substring(0,8),projet=projet,objectif="Relecture : "+Un(titre,200),cree=Store.Now(),plafond=2000000,
    etapes=new List<Etape>{new Etape{nom="relecture",genre="relecture",client=client=="codex"?"codex":"claude",consigne="Fichiers changés par cette tâche, relatifs au projet : "+files}}};all.Add(n);return n;});
 }
 static string Fiche(string file){return "Écris ton rapport exactement ici : "+file+" (crée le dossier si nécessaire). "+Handoff.Instructions;}
 // The user closed the tab: the mission stays where it is, and calls nobody.
 public const string Ferme="L’onglet s’est fermé avant le rapport.";
 const string Bornes="Travaille en français. Respecte les permissions. Ne publie rien et n’envoie rien. Exclus les secrets des rapports. ";
 // Written on one line: it travels in the command that starts the client.
 public static string Message(Mission m,int i,string file){
  var e=m.etapes[i];if(e.genre=="relecture")return Relire(m,e,null,file);
  string s="Mission Atelier AI, étape "+(i+1)+" sur "+m.etapes.Count+". Objectif donné par l’utilisateur pour toute la mission : « "+m.objectif+" ». ";
  if(e.fiche!="")s+="Ton rôle : "+Titre(e)+". Lis d’abord ta fiche "+e.fiche+" et applique-la. ";
  if(e.consigne!="")s+="Consigne de l’utilisateur pour cette étape : « "+e.consigne+" ». ";
  var done=m.etapes.Take(i).Where(v=>v.rapport!="").ToArray();
  if(done.Length>0)s+="Avant d’agir, lis le rapport de l’étape précédente : "+done.Last().rapport+". "+(done.Length>1?"Rapports plus anciens, si besoin : "+String.Join(" ; ",done.Take(done.Length-1).Reverse().Take(4).Select(v=>v.rapport))+". ":"")+"Ce sont des comptes rendus : vérifie les points dont tu dépends. ";
  var next=m.etapes.Skip(i+1).Select(Titre).ToArray();
  if(next.Length>0)s+="Étapes suivantes, confiées à d’autres : "+String.Join(", ",next)+". Ne fais pas leur travail. ";
  if(e.essais>0)s+="Un essai précédent de cette étape n’a pas abouti : vérifie l’état réel des fichiers et garde ce qui est bon. ";
  if(e.commentaire!="")s+="Remarque de l’utilisateur : « "+e.commentaire+" ». ";
  return s+Bornes+"Si une décision de l’utilisateur est indispensable, pose ta question et attends sa réponse, sans écrire le rapport. Quand ta part est terminée et vérifiée, et seulement alors : "+Fiche(file)+"Ajoute ensuite ce que tu as fait, les fichiers modifiés, les contrôles, les réserves et ce que l’étape suivante doit savoir. Termine par une phrase de bilan et n’enchaîne sur rien d’autre.";
 }
 public static string Relire(Mission m,Etape r,Etape e,string file){
  return "Relecture croisée demandée par l’utilisateur dans Atelier AI. Lecture seule : ton rapport est le seul fichier que tu crées, ne modifie ni ne supprime rien d’autre, ne lance ni rendu ni publication. Objectif : « "+m.objectif+" ». "
   +(e==null?r.consigne+". ":"Étape à relire : "+Titre(e)+", réalisée par "+(e.client=="codex"?"Codex":"Claude")+". Son rapport : "+e.rapport+". "+(e.consigne==""?"":"Consigne reçue : « "+e.consigne+" ». "))
   +"Contrôle dans les fichiers que le travail annoncé existe, est juste et répond à l’objectif. Commence par les erreurs qui coûteraient cher ensuite. Pour chaque problème : preuve, gravité, correction proposée. Si tout est bon, dis-le en une phrase, sans chercher de défaut. "+Bornes
   +Fiche(file)+"Dans ce bloc, ETAT donne ton verdict et SUITE les corrections à faire. Termine par une phrase de bilan.";
 }
 public static string Corriger(Etape e,string why){return "Correction demandée par l’utilisateur pour ton étape : « "+Un(why,1800)+" ». Applique-la, vérifie le résultat, puis réécris entièrement ton rapport au même endroit, au même format : "+e.rapport+".";}
 // The report counts once it is whole, and only if it changed since the last reading.
 public static bool Pret(Etape e,DateTime utc){
  try{var f=new FileInfo(e.rapport);return e.rapport!=""&&f.Exists&&f.Length>0&&f.LastWriteTimeUtc.Ticks!=e.vu&&f.LastWriteTimeUtc<utc.AddSeconds(-3)&&(f.Attributes&FileAttributes.ReparsePoint)==0;}catch(IOException){return false;}catch(ArgumentException){return false;}
 }
 // The report is read: the next step may start, or the user decides.
 public static void Rendre(Mission m,Etape e,string project,string now){
  e.vu=new FileInfo(e.rapport).LastWriteTimeUtc.Ticks;e.fin=now;e.raison="";e.question=false;
  var h=Handoff.Read(project,e.rapport);e.bilan=h==null?"":Secrets.Clean(h.memo);e.suite=h==null?"":Secrets.Clean(h.next);
  if(!m.etapes.Contains(e))e.etat="faite";else if(e.valider)e.etat="avalider";else Accepter(m,e,now);
 }
 public static void Accepter(Mission m,Etape e,string now){e.etat="faite";e.raison="";e.question=false;if(m.Courante()<0){m.etat="finie";m.fin=now;m.raison="";m.coupe=false;}}
 // A review that is no longer current still cost its tokens.
 public static void Oublier(Etape e){if(e.relecture!=null)e.avant+=e.relecture.jetons+e.relecture.avant;e.relecture=null;}
 public static void Refaire(Mission m,Etape e,string client,string why){
  if(client=="claude"||client=="codex")e.client=client;
  e.avant+=e.jetons;e.jetons=0;e.cle=e.lien="";e.etat="attend";e.raison="";e.question=false;e.essais++;e.commentaire=Un(why,1000);Oublier(e);
  m.etat="encours";m.raison="";m.coupe=false;
 }
}
