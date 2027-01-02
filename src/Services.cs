using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using Map=System.Collections.Generic.Dictionary<string,object>;

public class Profil {public string dossier="",nom="",compte="";public bool claude,codex;}
public static class Chrome {
 public const string ClaudeId="fcoeoabgfenejglbffodgkkbkcdhcgfn";
 public static readonly string[] CodexIds={"hehggadaopoacecdllhhajmbjkdcmajg","odlomjlbamekndcpllcnffbgeohgkmjh"};
 static string Data{get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),@"Google\Chrome\User Data");}}
 static object At(object o,params string[] keys){foreach(var k in keys){object v;var m=o as Map;if(m==null||!m.TryGetValue(k,out v))return null;o=v;}return o;}
 static object Json(string file){
  try{using(var r=new StreamReader(new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete),Encoding.UTF8))return Store.Json().DeserializeObject(r.ReadToEnd());}
  catch(IOException){return null;}catch(ArgumentException){return null;}catch(UnauthorizedAccessException){return null;}
 }
 static bool Has(string profile,params string[] ids){
  foreach(string id in ids){
   if(!Directory.Exists(Path.Combine(Data,profile,"Extensions",id)))continue;
   bool off=false;
   foreach(string f in new[]{"Secure Preferences","Preferences"}){
    var why=At(Json(Path.Combine(Data,profile,f)),"extensions","settings",id,"disable_reasons");
    if(why is object[]&&((object[])why).Length>0||why is int&&(int)why!=0)off=true;
   }
   if(!off)return true;
  }
  return false;
 }
 // Names and extensions of the profiles. Cookies, history and tokens are never opened.
 public static List<Profil> Profiles(){
  var list=new List<Profil>();var all=At(Json(Path.Combine(Data,"Local State")),"profile","info_cache") as Map;
  if(all!=null)foreach(var kv in all)list.Add(new Profil{dossier=kv.Key,nom=Google.Str(kv.Value,"name"),compte=Google.Str(kv.Value,"user_name"),claude=Has(kv.Key,ClaudeId),codex=Has(kv.Key,CodexIds)});
  return list;
 }
 public static bool Running(){var p=Process.GetProcessesByName("chrome");foreach(var x in p)x.Dispose();return p.Length>0;}
 public static bool Bridge(bool codex){
  string name=codex?"com.openai.codexextension":"com.anthropic.claude_code_browser_extension";
  foreach(var hive in new[]{Microsoft.Win32.Registry.CurrentUser,Microsoft.Win32.Registry.LocalMachine})using(var k=hive.OpenSubKey(@"Software\Google\Chrome\NativeMessagingHosts\"+name)){
   string file=k==null?null:k.GetValue("") as string;
   if(file==null||!File.Exists(file))continue;
   string path=Google.Str(Json(file),"path");
   // The Codex path is an application alias, which File.Exists does not follow.
   if(path!=""&&(codex||File.Exists(path)))return true;
  }
  return false;
 }
}

// Notes whether Chrome came to the front or the clipboard changed while an agent worked.
public sealed class Temoin:IDisposable {
 [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")] static extern int GetWindowThreadProcessId(IntPtr h,out int pid);
 [DllImport("user32.dll")] static extern uint GetClipboardSequenceNumber();
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr h,StringBuilder text,int max);
 readonly Timer timer;readonly uint clip=GetClipboardSequenceNumber();public readonly string debut;readonly string first;string last;public bool chrome,autre,neuve;
 delegate bool Each(IntPtr h,IntPtr p);
 [DllImport("user32.dll")] static extern bool EnumWindows(Each fn,IntPtr p);
 readonly HashSet<IntPtr> known=new HashSet<IntPtr>();
 // The window and its title are compared in memory, never written down.
 static string View(){var h=GetForegroundWindow();var b=new StringBuilder(400);GetWindowText(h,b,400);return h+"|"+b;}
 public static string Front(){
  int pid;GetWindowThreadProcessId(GetForegroundWindow(),out pid);
  try{using(var p=Process.GetProcessById(pid))return p.ProcessName;}catch(ArgumentException){return "";}catch(InvalidOperationException){return "";}
 }
 static bool Is(string p){return p.Equals("chrome",StringComparison.OrdinalIgnoreCase);}
 public Temoin(){debut=last=Front();first=View();EnumWindows((h,p)=>{known.Add(h);return true;},IntPtr.Zero);timer=new Timer(s=>{string f=Front();if(f!=""){if(f!=last&&Is(f)){chrome=true;if(!known.Contains(GetForegroundWindow()))neuve=true;}if(Is(debut)&&Is(f)&&View()!=first)autre=true;last=f;}},null,100,100);}
 public bool Clipboard{get{return GetClipboardSequenceNumber()!=clip;}}
 public string Bilan(){return (neuve?"La fenêtre Chrome du test est passée au premier plan":chrome?"Une fenêtre Chrome déjà ouverte est passée au premier plan pendant le test : clic de ta part ou à revérifier":!Is(debut)?"Chrome n’est pas passé au premier plan (« "+debut+" » au départ)":autre?"Chrome était déjà au premier plan et son affichage a changé : focus à revérifier depuis un autre logiciel":"Chrome était déjà au premier plan, fenêtre et onglet visibles inchangés")+(Clipboard?" · presse-papiers modifié pendant le test":" · presse-papiers inchangé");}
 public void Dispose(){timer.Dispose();}
}

public class Agent {public string nom="",description="",fichier="",format="",origine="",corps="",sha="",note="";public bool claude,codex;}
public static class Agents {
 static string Field(string text,string key,bool toml){
  var m=Regex.Match(text,toml?@"(?m)^\s*"+key+@"\s*=\s*""((?:[^""\\]|\\.)*)""":@"(?m)^"+key+@":[ \t]*(.+?)[ \t]*$");
  return m.Success?(toml?m.Groups[1].Value.Replace("\\\"","\"").Replace("\\\\","\\"):m.Groups[1].Value.Trim('"','\'')):"";
 }
 static void Add(List<Agent> list,string dir,string origin,bool toml){
  if(!Directory.Exists(dir))return;
  foreach(string f in Directory.GetFiles(dir,toml?"*.toml":"*.md").OrderBy(v=>v)){
   string text;try{if(new FileInfo(f).Length>400000)continue;text=File.ReadAllText(f,Encoding.UTF8).Replace("\r\n","\n");}catch(IOException){continue;}catch(UnauthorizedAccessException){continue;}
   var a=new Agent{fichier=f,origine=origin,format=toml?"codex":"claude",sha=Store.ShaFile(f)};
   if(toml){
    a.nom=Field(text,"name",true);a.description=Field(text,"description",true);
    var b=Regex.Match(text,"developer_instructions\\s*=\\s*(?:\"\"\"\\n?([\\s\\S]*?)\"\"\"|'''\\n?([\\s\\S]*?)''')");
    a.corps=b.Success?b.Groups[1].Value+b.Groups[2].Value:Field(text,"developer_instructions",true);a.codex=a.nom!=""&&a.corps!="";
   }else{
    var h=Regex.Match(text,@"\A---\n([\s\S]*?)\n---\n?([\s\S]*)\z");
    if(h.Success){a.nom=Field(h.Groups[1].Value,"name",false);a.description=Field(h.Groups[1].Value,"description",false);a.corps=h.Groups[2].Value;}
    a.claude=a.nom!=""&&a.description!="";
   }
   if(a.nom==""){a.nom=Path.GetFileNameWithoutExtension(f);a.note="Profil illisible";}
   list.Add(a);
  }
 }
 public static List<Agent> Scan(string project){
  var list=new List<Agent>();string home=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
  Add(list,Path.Combine(project,@".claude\agents"),"projet",false);Add(list,Path.Combine(project,@".codex\agents"),"projet",true);
  if(!Relocation.Same(project,home)){Add(list,Path.Combine(home,@".claude\agents"),"utilisateur",false);Add(list,Path.Combine(home,@".codex\agents"),"utilisateur",true);}
  foreach(var g in list.GroupBy(a=>a.nom.ToLowerInvariant()+"|"+a.format).Where(g=>g.Count()>1))foreach(var a in g)a.note=g.Select(v=>v.sha).Distinct().Count()==1?"Doublon identique":"Doublon : "+g.Count()+" versions différentes, celle du projet est prioritaire";
  return list;
 }
 // Codex profiles of the project that Claude cannot see by itself.
 public static List<Agent> Missing(string project){
  var all=Scan(project);
  return all.Where(a=>a.format=="codex"&&a.codex&&a.origine=="projet"&&Regex.IsMatch(a.nom,@"\A[a-z0-9][a-z0-9-]{0,40}\z")&&!all.Any(v=>v.format=="claude"&&v.nom==a.nom)).ToList();
 }
}

public static class Signature {
 static int Count(string s,string v){return v==""?0:Regex.Matches(s,Regex.Escape(v),RegexOptions.IgnoreCase).Count;}
 // Checks the HTML of a draft. Quoted messages below may hold an older signature.
 public static object Check(Config c,string html,string lang,string sender){
  var bad=new List<string>();var good=new List<string>();string s=html??"";
  var quote=Regex.Match(s,@"(?i)<(?:div|blockquote)[^>]*class=""[^""]*gmail_(?:quote|attr)");
  string mine=quote.Success?s.Substring(0,quote.Index):s;
  Action<bool,string,string> t=(ok,yes,no)=>{if(ok)good.Add(yes);else bad.Add(no);};
  t(c.envoi!=""&&String.Equals((sender??"").Trim(),c.envoi,StringComparison.OrdinalIgnoreCase),"Expéditeur "+c.envoi,"Expéditeur « "+sender+" » au lieu de « "+c.envoi+" »");
  int n=c.signatureImage==""?0:Regex.Matches(mine,@"(?i)<img[^>]*"+Regex.Escape(c.signatureImage)).Count;
  if(c.signatureImage=="")bad.Add("Image de signature non configurée");else t(n==1,"Une seule signature dans le nouveau texte",n==0?"Signature absente du nouveau texte":n+" signatures dans le nouveau texte");
  string digits=Regex.Replace(c.telephone,@"\D",""),tel=Regex.Replace(String.Join(" ",Regex.Matches(mine,@"(?i)href=""tel:([^""]*)").Cast<Match>().Select(m=>m.Groups[1].Value)),@"[^\d ]","");
  if(digits=="")bad.Add("Téléphone non configuré");else t(tel.Split(' ').Any(v=>v!=""&&v.EndsWith(digits.TrimStart('0'))),"Lien téléphone présent","Lien téléphone absent ou différent");
  if(c.url!=""){
   string site=Regex.Escape(Regex.Replace(c.url.TrimEnd('/'),@"\Ahttps?://",""));
   var links=Regex.Matches(mine,@"(?i)href=""https?://"+site+@"(/[^""]*)?""").Cast<Match>().Select(m=>m.Groups[1].Value).ToList();
   bool en=lang=="en";int right=links.Count(v=>v.StartsWith("/en")==en);
   t(links.Count>0&&right==links.Count,"Liens du site en "+(en?"anglais":"français"),links.Count==0?"Aucun lien vers le site":"Liens dans la mauvaise langue : "+String.Join(", ",links.Where(v=>v.StartsWith("/en")!=en)));
  }
  return new{conforme=bad.Count==0,valide=good,a_corriger=bad,limite="Contrôle du brouillon uniquement. L’affichage chez le destinataire reste à vérifier dans chaque messagerie."};
 }
}

public static class Services {
 public static string Copies(string data,string project){
  // Same place as the restore points of the project.
  string key=project,list=Path.Combine(data,"projets.json");
  try{
   var all=Store.Json().DeserializeObject(File.ReadAllText(list,Encoding.UTF8)) as object[];
   var p=(all??new object[0]).FirstOrDefault(v=>Relocation.Same(Google.Str(v,"path"),project));string old=Google.Str(p,"copies");if(old!="")key=old;else if(p!=null)key=Google.Str(p,"path");
  }catch(IOException){}catch(ArgumentException){}
  return Path.Combine(data,"Copies",Store.Sha(Encoding.UTF8.GetBytes(key.ToUpperInvariant())).ToUpperInvariant().Substring(0,20));
 }
 static string Bool(bool v){return v?"oui":"non";}
 static bool Granted(Config c,string client,string service,string action){
  return Store.Rights(c.path).Any(d=>d.service==service&&d.action==action&&(client==""||d.client=="*"||d.client==client)&&Store.Allowed(c.path,d.client=="*"?"claude":d.client,service,d.compte,d.portee,action));
 }
 // Reads only. A check never publishes, sends or changes anything.
 public static Controle Test(Config c,string service,string client,string data){
  var r=new Controle{projet=c.path,service=service,client=client,compte=c.Compte(service),lecture="non"};
  try{
   if(client!=""&&service!="agents")Need(c,client,service);
   switch(service){
    case "chrome":Browser(c,client,r);break;
    case "gmail":{
     var g=new Google(c.pro);var all=g.SendAs();r.identite=g.Identity();r.lecture="vérifiée";
     r.etapes=all.Select(v=>Google.Str(v,"sendAsEmail")+(Google.Str(v,"isPrimary")=="True"?" · compte principal":" · alias")+" · signature "+(Google.Str(v,"signature")==""?"absente":"présente (nouveaux messages)")).ToList();
     if(c.envoi!=""&&!all.Any(v=>String.Equals(Google.Str(v,"sendAsEmail"),c.envoi,StringComparison.OrdinalIgnoreCase)))throw new Refus("L’adresse d’envoi "+c.envoi+" n’existe pas dans "+g.account+".");
     r.detail=all.Length+" adresse(s). L’API ne montre que la signature des nouveaux messages.";r.marche="Pour les deux menus (nouveaux messages, réponses), contrôler les paramètres Gmail dans Chrome.";break;}
    case "apps-script":{
     var s=new AppsScript(c,Copies(data,c.path));var state=s.State();r.identite=c.pro;r.lecture="vérifiée";
     var m=Store.Json().DeserializeObject(Store.Json().Serialize(state)) as Map;object d;m.TryGetValue("deploiement",out d);
     r.detail=Google.Str(m,"titre")+" · "+Google.List(m,"versions").Length+" version(s) récente(s)"+(d==null?" · déploiement non configuré":" · déploiement en V"+Google.Str(d,"version"));
     if(d!=null)r.etapes.Add("Adresse /exec : "+Google.Str(d,"url"));
     if(Google.Str(m,"modifiable")!="True")r.marche="Accès Google en lecture. Pour modifier : Connexions → Google → « Autoriser la modification d’Apps Script ».";
     break;}
    case "ovh":{
     var s=new Site(c,Copies(data,c.path));string type=s.Trust();r.etapes.Add("Empreinte "+type+" conforme");
     int n=s.List().Length;r.identite=c.utilisateur+"@"+c.hote;r.lecture="vérifiée";r.detail="Dossier « "+c.distant+" » lu · "+n+" élément(s)";break;}
    case "https":{
     if(c.url=="")throw new Refus("À configurer : adresse publique du site.");
     var h=Http.Send("GET",c.url,null,null,null,20,true);if(h.status!=200)throw new Refus(h.status==0?"Site injoignable : "+h.error:"HTTP "+h.status+" sur "+c.url);
     r.identite=new Uri(h.url).Host;r.lecture="vérifiée";r.detail="HTTP 200 · "+h.type+" · "+h.data.Length+" octets";r.etapes.Add("sha256:"+Store.Sha(h.data));break;}
    case "github":{
     var g=new Git(c);if(g.Remote=="")throw new Refus("À configurer : ce dépôt n’a pas d’adresse distante « origin ».");
     string branch=c.branche!=""?c.branche:g.Branch,head=branch==""?"":g.Head(branch);r.lecture="vérifiée";r.identite=g.Accounts();
     bool may=g.MayWrite();r.detail=g.Remote+" · branche "+(branch==""?"détachée":branch)+(head==""?" absente en ligne":" · "+head.Substring(0,7));
     r.etapes.Add(may?"Droit d’écriture confirmé par GitHub, sans envoi":"Écriture refusée ou compte non connecté");break;}
    case "search-console":{
     if(c.propriete=="")throw new Refus("À configurer : propriété Search Console.");
     var g=new Google(c.pro);var o=g.Call("GET",Google.Search+"/sites/"+Uri.EscapeDataString(c.propriete));r.identite=g.account;r.lecture="vérifiée";r.detail=Google.Str(o,"siteUrl")+" · "+Google.Str(o,"permissionLevel");break;}
    case "agents":AgentsCheck(c,data,r);break;
    default:throw new Refus("Service inconnu : "+service);
   }
   if(r.etat=="")r.etat="ok";
  }catch(Refus e){
   r.detail=e.Message;r.etat=e.Message.StartsWith("À configurer")?"configurer":e.Message.StartsWith("Fonction indisponible")?"fonction":e.Message.StartsWith("Liaison indisponible")?"liaison":e.Message.StartsWith("Intervention requise")?"intervention":"echec";
  }catch(Exception e){r.etat="echec";r.detail=e.Message;}
  string write=service=="ovh"||service=="github"?"publication":"modification";
  bool writable=service!="https"&&service!="search-console"&&service!="agents";
  r.ecritureAutorisee=!writable?"sans objet":Bool(Granted(c,client,service,write)||service=="apps-script"&&Granted(c,client,service,"publication"));
  var proof=writable?Store.Journal(c.path).Find(o=>o.service==service&&o.etat=="verifie"&&(client==""||o.client==client)&&new[]{"publication","modification","restauration"}.Contains(o.type)):null;
  r.ecritureTestee=!writable?"sans objet":proof==null?"non":"oui, "+proof.date.Substring(0,10)+" · "+proof.id;
  return Store.Record(r);
 }
 static void Need(Config c,string client,string service){
  if(service=="chrome"&&!c.chrome)throw new Refus("À configurer : dans Connexions, ouvre « Chrome en arrière-plan », coche « Relier les sessions de ce projet à Chrome », puis Enregistrer.");
  if(!Granted(c,client,service,"lecture"))throw new Refus("Lecture de « "+service+" » non autorisée pour "+(client=="codex"?"Codex":"Claude")+". À accorder dans Atelier AI → Autorisations.");
 }
 // What this PC shows without asking the model. The client itself gives the last word.
 static void Browser(Config c,string client,Controle r){
  if(client=="")throw new Refus("Choisis Claude ou Codex pour ce contrôle.");
  bool codex=client=="codex";var all=Chrome.Profiles();
  if(all.Count==0)throw new Refus("Fonction indisponible : Chrome n’est pas installé ou n’a jamais été ouvert.");
  var p=all.Find(v=>v.dossier==(c.profil==""?"Default":c.profil))??all[0];bool ext=codex?p.codex:p.claude,bridge=Chrome.Bridge(codex),on=Chrome.Running();
  r.identite=p.nom+(p.compte==""?"":" · "+p.compte);
  r.etapes.Add("Extension "+(ext?"installée":"absente ou désactivée")+" dans le profil « "+p.nom+" »");r.etapes.Add("Liaison Windows "+(bridge?"déclarée":"absente"));r.etapes.Add("Chrome "+(on?"ouvert":"fermé"));
  string name=codex?"ChatGPT (Codex)":"Claude in Chrome";
  if(!ext)throw new Refus("Fonction indisponible : installe ou active l’extension "+name+" dans ce profil Chrome.");
  if(!bridge)throw new Refus("Liaison indisponible : l’extension est installée, mais Windows ne connaît pas la liaison. "+(codex?"Réinstalle le module Navigateur depuis l’application ChatGPT.":"Lance « claude --chrome » une fois, puis redémarre Chrome."));
  if(!on)throw new Refus("Liaison indisponible : Chrome est fermé. Ouvre-le avec le profil « "+p.nom+" », puis reteste.");
  var last=Store.Checks(c.path).Find(v=>v.service=="chrome-reel"&&v.client==client);
  if(last==null){r.etat="averifier";r.detail="Extension et liaison présentes. Accès depuis "+(codex?"Codex":"Claude")+" jamais testé.";r.marche="« Test réel » ouvre une page de test depuis le client. Il consomme quelques tokens."+(codex?" L’éditeur documente cette extension pour l’application de bureau : l’accès depuis Codex CLI reste à confirmer ici.":"");return;}
  r.etapes.AddRange(last.etapes);r.etat=last.etat;r.detail=last.detail+" (test réel du "+Local(last.date)+")";r.marche=last.marche;if(last.etat=="ok")r.lecture="vérifiée";
 }
 public static string Local(string date){DateTime d;return DateTime.TryParse(date,null,System.Globalization.DateTimeStyles.RoundtripKind,out d)?d.ToLocalTime().ToString("dd/MM/yyyy HH:mm"):date;}
 static void AgentsCheck(Config c,string data,Controle r){
  var all=Agents.Scan(c.path);var bridge=Agents.Missing(c.path);
  var want=c.agents.Split(',',';').Select(v=>v.Trim().ToLowerInvariant()).Where(v=>v!="").ToList();
  foreach(string n in all.Select(a=>a.nom.ToLowerInvariant()).Concat(want).Distinct()){
   bool cl=all.Any(a=>a.claude&&a.nom.ToLowerInvariant()==n)||bridge.Any(a=>a.nom==n),co=all.Any(a=>a.codex&&a.nom.ToLowerInvariant()==n);var note=all.Where(a=>a.nom.ToLowerInvariant()==n&&a.note!="").Select(a=>a.note).FirstOrDefault();
   r.etapes.Add(n+(cl||co?" · profil prêt pour "+(cl&&co?"Claude et Codex":cl?"Claude":"Codex"):" · introuvable")+(note==null?"":" · "+note));
  }
  foreach(var l in Store.Checks(c.path).Where(v=>v.service=="agents-reel"))r.etapes.Add("Chargés par "+(l.client=="codex"?"Codex":"Claude")+" le "+Local(l.date)+" : "+l.detail);
  string ok="";
  try{
   var list=Store.Json().DeserializeObject(File.ReadAllText(Path.Combine(data,"projets.json"),Encoding.UTF8)) as object[];
   string folder=Google.Str((list??new object[0]).FirstOrDefault(v=>Relocation.Same(Google.Str(v,"path"),c.path)),"folder");
   if(folder!=""&&Directory.Exists(folder)){var f=new DirectoryInfo(folder).GetFiles("*.md").OrderByDescending(v=>v.LastWriteTimeUtc).FirstOrDefault();if(f!=null)ok="Dernière reprise : "+f.Name+" ("+f.LastWriteTime.ToString("dd/MM/yyyy HH:mm")+")";}
  }catch(IOException){}catch(ArgumentException){}
  r.lecture="vérifiée";r.detail=all.Select(a=>a.nom).Distinct().Count()+" profil(s) trouvé(s). "+(ok==""?"Aucun rapport de reprise.":ok);
  var lost=want.Where(n=>!all.Any(a=>a.nom.ToLowerInvariant()==n)).ToList();
  if(lost.Count>0)throw new Refus("Agents attendus introuvables : "+String.Join(", ",lost)+". "+r.detail);
 }

 // ---- Watch over HTTPS
 static DateTime When(string s){DateTime d;return DateTime.TryParse(s,null,System.Globalization.DateTimeStyles.RoundtripKind,out d)?d:DateTime.MinValue;}
 public static bool Due(Surveillance s,DateTime utc){
  if(s.pause||String.IsNullOrEmpty(s.url)||When(s.dernier)>utc.AddMinutes(-Math.Max(1,s.minutes)))return false;
  TimeSpan a,b;
  if(!TimeSpan.TryParse(s.debut,out a)||!TimeSpan.TryParse(s.fin,out b)||a==b)return true;
  TimeZoneInfo z;try{z=TimeZoneInfo.FindSystemTimeZoneById(s.zone);}catch(TimeZoneNotFoundException){z=TimeZoneInfo.Local;}
  var t=TimeZoneInfo.ConvertTimeFromUtc(utc,z).TimeOfDay;return a<b?t>=a&&t<b:t>=a||t<b;
 }
 // One alert when it falls, one when it comes back. Null in between.
 public static string Watch(Surveillance s,DateTime utc){
  Func<string> look=()=>{
   var r=Http.Send("GET",s.url,null,null,null,20,true);
   if(r.status!=200)return r.status==0?"injoignable : "+r.error:"HTTP "+r.status;
   return String.IsNullOrEmpty(s.attendu)||Store.Sha(r.data)==s.attendu.ToLowerInvariant()?"":"contenu différent de l’empreinte attendue";
  };
  string bad=look();if(bad!=""&&s.etat!="panne"){Thread.Sleep(Retry);bad=look();}
  string old=s.etat;s.dernier=utc.ToString("o");s.detail=bad==""?"HTTP 200":bad;s.etat=bad==""?"ok":"panne";
  if(s.etat==old)return null;
  s.depuis=s.dernier;
  return s.etat=="panne"?"Panne · "+s.url+" · "+bad:old=="panne"?"Rétabli · "+s.url:null;
 }
 public static int Retry=4000;
}
