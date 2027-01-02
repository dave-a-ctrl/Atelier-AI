using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using Map=System.Collections.Generic.Dictionary<string,object>;

// Gives a new session its tools, its agents and its limits, for this session only. No client setting is changed.
public static class Bridge {
 public const string Rules="Atelier AI relie cette session au projet. Travaille en arrière-plan : ne prends ni le focus, ni le clavier, ni la souris, ni le presse-papiers de l’utilisateur, et ne touche pas à ses onglets. "
  +"Appelle atelier_contexte avant toute action sur un service externe, un fichier partagé ou une publication, et ne refais pas une opération déjà vérifiée. "
  +"Avant une écriture par Chrome ou un connecteur, appelle atelier_acces avec le compte réellement affiché à l’écran. Un refus suspend uniquement cette action. Changer un menu d’affichage sans enregistrer reste une lecture. "
  +"Si la liaison Chrome tombe, signale-le avec atelier_operation (etat bloque) et propose une reconnexion. Ne bascule jamais vers le contrôle du bureau ou un autre navigateur. "
  +"Connexion, mot de passe ou double validation : etat bloque, puis continue le reste. À la reprise, vérifie d’abord l’état réel de la cible. "
  +"Pour un choix déjà fait, un réglage ou une méthode, cherche d’abord avec atelier_memoire : les réglages retenus par l’utilisateur passent avant les rapports, mais si une décision écrite de ce projet dit le contraire, demande-lui avant d’appliquer. Avant un rendu, un calcul d’image ou un script qui charge la carte graphique, appelle atelier_carte avec demander, et liberer à la fin. "
  +"S’il te manque un fichier ou une information d’un autre projet de l’utilisateur, demande-les à ce projet avec atelier_projets plutôt qu’à l’utilisateur. "
  +"Tes images d’essai ne dérangent pas l’utilisateur. Quand il doit vraiment juger ou choisir une image pour que tu continues, appelle atelier_choix. "
  +"Consigne prepare, simule, publie, verifie ou bloque avec une preuve sans secret. Une simulation ne prouve jamais une réception.";
 public static string Helper{get{return Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"AtelierOutils.exe");}}
 // The tools live as long as the client, so they run from the copy beside the engine. The guard keeps its address: Codex trusts it by its exact text.
 public static string Engine;
 static string Lasting{get{return Engine==null?Helper:Path.Combine(Engine,"AtelierOutils.exe");}}
 static void Put(string file,string text){Directory.CreateDirectory(Path.GetDirectoryName(file));if(!File.Exists(file)||File.ReadAllText(file,Encoding.UTF8)!=text)File.WriteAllText(file,text,new UTF8Encoding(false));}
 static string[] Args(string data,string project,string client,string session){return new[]{"mcp","--donnees",data,"--projet",project,"--client",client,"--session",session};}
 // A plugin folder that Claude loads for one session: tools, file guard, and the Codex agents of the project translated.
 public static string Plugin(string data,Config c,string session,bool real=true){
  string dir=Path.Combine(data,"Sessions",session);var json=Store.Json();
  Put(Path.Combine(dir,@".claude-plugin\plugin.json"),json.Serialize(new{name="atelier",version=App.Release,description="Outils Atelier AI de cette session",author=new{name="Atelier AI"}}));
  Put(Path.Combine(dir,".mcp.json"),json.Serialize(new{mcpServers=new{atelier=new{command=Lasting,args=Args(data,c.path,"claude",session)}}}));
  if(c.garde){
   Func<string,string,object> hook=(match,verb)=>new[]{new{matcher=match,hooks=new[]{new{type="command",command=Helper,args=new[]{verb,"--donnees",data,"--projet",c.path,"--client","claude","--session",session},timeout=20}}}};
   Put(Path.Combine(dir,@"hooks\hooks.json"),json.Serialize(new{hooks=new{PreToolUse=hook("Edit|Write|MultiEdit|NotebookEdit","garde"),SubagentStop=hook("","fin-agent")}}));
  }
  foreach(var a in Agents.Missing(c.path))
   Put(Path.Combine(dir,"agents",a.nom+".md"),"---\nname: "+a.nom+"\ndescription: "+json.Serialize(a.description==""?a.nom:a.description)+"\n---\n\n"+a.corps.Trim()+"\n");
  return dir;
 }
 public static void Clean(string data,IEnumerable<string> alive){
  string root=Path.Combine(data,"Sessions");if(!Directory.Exists(root))return;
  foreach(var d in new DirectoryInfo(root).GetDirectories())if(!alive.Contains(d.Name)&&d.LastWriteTimeUtc<DateTime.UtcNow.AddDays(-3))try{d.Delete(true);}catch(IOException){}catch(UnauthorizedAccessException){}
 }
 static string Toml(string v){if(v.IndexOfAny(new[]{'\'','\r','\n','"'})>=0)throw new Refus("Chemin non pris en charge : "+v);return "'"+v+"'";}
 // Codex receives the same tools and guard through its own settings, for this launch only.
 public static List<string> Codex(string data,Config c,string session){
  var a=new List<string>{"-c","mcp_servers.atelier.command="+Toml(Lasting),"-c","mcp_servers.atelier.args=["+String.Join(",",Args(data,c.path,"codex",session).Select(Toml))+"]"};
  // Codex trusts a hook by its exact text: the session travels in the environment.
  // A path with a space would need quotes that the three shells in between read differently.
  if(c.garde&&!Helper.Contains(" "))a.AddRange(new[]{"-c","hooks.PreToolUse=[{matcher='^(apply_patch|Edit|Write)$',hooks=[{type='command',command="+Toml(Helper+" garde")+",timeout=20}]}]"});
  if(c.chrome&&!c.devtools)a.AddRange(new[]{"--disable","browser_use_full_cdp_access"});
  if(c.chrome&&!c.bureau)a.AddRange(new[]{"--disable","computer_use"});
  return a;
 }
 public static List<string> Claude(string data,Config c,string session){
  var a=new List<string>();
  if(c.chrome){a.Add("--chrome");if(!c.bureau)a.Add("--disallowedTools=mcp__computer-use");}
  a.Add("--plugin-dir");a.Add(Plugin(data,c,session));return a;
 }
 public static Dictionary<string,string> Env(string data,Config c,string client,string session){
  return new Dictionary<string,string>{{"ATELIER_DONNEES",data},{"ATELIER_PROJET",c.path},{"ATELIER_CLIENT",client},{"ATELIER_SESSION",session}};
 }

 // ---- A real, short and paid request: the client opens the test page by itself.
 public class Essai {public bool ok;public string titre="",erreur="",temoin="";public List<string> agents=new List<string>();public bool outils;public string brut="";}
 public static Essai Try(string exe,string client,string data,Config c,Action<string> say){
  string session="test-"+Guid.NewGuid().ToString("N").Substring(0,8);var e=new Essai();bool codex=client=="codex";
  string ask="Test de liaison Atelier AI, lecture seule. Avec "+(codex?"l’extension Chrome (navigateur externe de l’utilisateur)":"les outils Claude in Chrome")+" uniquement, crée un nouvel onglet en arrière-plan, ouvre "+c.page+", lis le titre de la page, puis ferme seulement cet onglet. "
   +"N’utilise ni le bureau, ni un autre navigateur, ni une recherche web, ni une requête HTTP directe. Si Chrome est inaccessible, n’essaie rien d’autre. "
   +"Réponds uniquement par un objet JSON sur une ligne : {\"titre\":\"titre lu ou vide\",\"erreur\":\"cause exacte ou vide\"}";
  var args=new List<string>();
  if(codex){
   args.AddRange(Codex(data,c,session));args.AddRange(new[]{"exec","--json","--skip-git-repo-check","-s","read-only","-C",c.path,ask});
  }else{
   args.AddRange(new[]{"-p",ask,"--output-format","stream-json","--verbose","--no-session-persistence","--chrome","--plugin-dir",Plugin(data,c,session),
    "--allowedTools=ToolSearch,mcp__claude-in-chrome__tabs_context_mcp,mcp__claude-in-chrome__tabs_create_mcp,mcp__claude-in-chrome__navigate,mcp__claude-in-chrome__get_page_text,mcp__claude-in-chrome__read_page,mcp__claude-in-chrome__tabs_close_mcp","--disallowedTools=mcp__computer-use,Bash,PowerShell,Edit,Write,WebFetch,WebSearch"});
  }
  say("Demande envoyée à "+(codex?"Codex":"Claude")+"…");
  Ran r;using(var seen=new Temoin()){r=Proc.Run(exe,args,null,c.path,240,Env(data,c,client,session));e.temoin=seen.Bilan();}
  try{Directory.Delete(Path.Combine(data,"Sessions",session),true);}catch(IOException){}
  return Judge(e,client,r);
 }
 public static Essai Judge(Essai e,string client,Ran r){
  string last="";e.brut=Secrets.Clean(r.All);
  foreach(string line in r.output.Split('\n')){
   Map m;try{m=Store.Json().DeserializeObject(line) as Map;}catch(ArgumentException){continue;}catch(InvalidOperationException){continue;}
   if(m==null)continue;string type=Google.Str(m,"type");
   if(type=="system"&&Google.Str(m,"subtype")=="init"){
    e.agents=Google.List(m,"agents").Select(v=>v as string??Google.Str(v,"name")).Where(v=>v!="").ToList();
    e.outils=Google.List(m,"mcp_servers").Any(v=>Google.Str(v,"name").Contains("atelier")&&!new[]{"failed","disabled"}.Contains(Google.Str(v,"status")));
   }
   if(type=="result")last=Google.Str(m,"result");
   if(type=="item.completed"){object i;if(m.TryGetValue("item",out i)&&Google.Str(i,"type")=="agent_message")last=Google.Str(i,"text");}
   if(type=="error"||type=="turn.failed"){object x;e.erreur=m.TryGetValue("error",out x)&&x is Map?Google.Str(x,"message"):Google.Str(m,"message");}
  }
  var j=Regex.Matches(last,@"\{[^{}]*""titre""[^{}]*\}").Cast<Match>().LastOrDefault();
  if(j!=null)try{var o=Store.Json().DeserializeObject(j.Value);e.titre=Google.Str(o,"titre").Trim();if(Google.Str(o,"erreur")!="")e.erreur=Google.Str(o,"erreur");}catch(ArgumentException){}
  if(e.titre==""&&e.erreur=="")e.erreur=last!=""?last:r.error.Trim()!=""?r.error.Trim():"Aucune réponse exploitable du client (code "+r.code+").";
  e.erreur=Secrets.Clean(e.erreur);if(e.erreur.Length>400)e.erreur=e.erreur.Substring(0,400)+"…";
  e.ok=e.titre!=""&&e.erreur=="";return e;
 }
 // The page title is read again without the client: an invented answer is not a success.
 public static Controle Save(Config c,string client,Essai e){
  var page=Http.Send("GET",c.page,null,null,null,20,true);var t=Regex.Match(page.Text,@"(?is)<title[^>]*>(.*?)</title>");
  string real=t.Success?System.Net.WebUtility.HtmlDecode(t.Groups[1].Value).Trim():"";
  var r=new Controle{projet=c.path,service="chrome-reel",client=client,compte=c.pro,etapes=new List<string>{e.temoin}};
  if(e.ok&&real!=""&&!String.Equals(real,e.titre,StringComparison.OrdinalIgnoreCase)){r.etat="echec";r.detail="Titre annoncé « "+e.titre+" », titre réel « "+real+" ».";}
  else if(e.ok){r.etat="ok";r.lecture="vérifiée";r.detail="Page de test lue depuis "+(client=="codex"?"Codex":"Claude")+" : « "+e.titre+" »";}
  else{r.etat="liaison";r.detail="Liaison indisponible depuis "+(client=="codex"?"Codex":"Claude")+" : "+e.erreur;
   r.marche=client=="codex"&&e.erreur.IndexOf("host is unavailable",StringComparison.OrdinalIgnoreCase)>=0?"Cette version de Codex en terminal n’atteint pas l’extension Chrome, même avec l’application ChatGPT ouverte. Utilise Claude ou l’application ChatGPT pour les tâches Chrome, puis reteste après une mise à jour de Codex.":client=="codex"?"Ouvre l’application ChatGPT, Réglages → Utilisation de l’ordinateur, vérifie Chrome, puis reteste. Si l’échec persiste, utilise Claude pour les tâches Chrome.":"Dans une session Claude, tape /chrome puis « Reconnect extension ». Si besoin, redémarre Chrome avec le bon profil.";}
  Store.Record(r);
  if(e.agents.Count>0){
   var want=Agents.Scan(c.path).Select(a=>a.nom).Concat(c.agents.Split(',',';').Select(v=>v.Trim())).Where(v=>v!="").Distinct(StringComparer.OrdinalIgnoreCase).ToList();
   var there=want.Where(n=>e.agents.Any(a=>a.Equals(n,StringComparison.OrdinalIgnoreCase)||a.EndsWith(":"+n,StringComparison.OrdinalIgnoreCase))).ToList();
   Store.Record(new Controle{projet=c.path,service="agents-reel",client=client,etat="ok",detail=(there.Count==0?"aucun profil du projet":String.Join(", ",there))+(there.Count<want.Count?" · non chargés : "+String.Join(", ",want.Except(there)):"")});
  }
  return r;
 }
}
