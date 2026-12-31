using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Web.Script.Serialization;

// Refused by a rule or by the state of a service, with a sentence the user can act on.
public class Refus:Exception {public Refus(string message):base(message){}}

public class Surveillance {
 public string id="",url="",zone="Romance Standard Time",debut="",fin="",attendu="";
 public int minutes=30;public bool pause;
 // Kept by the scheduler.
 public string etat="",dernier="",detail="",depuis="";
}
// What a project may reach. No secret here: keys stay in their file, tokens in the Windows vault.
public class Config {
 public string path="";
 public bool lier,chrome,bureau,devtools,garde=true;
 public string profil="",page="https://example.com/";
 public string pro="",perso="",envoi="",langue="fr";public bool langueConfirmee;
 public string signatureFr="",signatureEn="",signatureImage="",telephone="";
 public string script="",deploiement="",scriptDossier="";
 public string hote="",utilisateur="",cle="",empreinte="",distant="",local="",proteges="";public int port=22;
 public string url="",depot="",branche="",propriete="",agents="";
 public List<Surveillance> surveillances=new List<Surveillance>();
 public string Compte(string service){
  switch(service){
   case "gmail":case "apps-script":case "search-console":return pro;
   case "ovh":return utilisateur==""?"":utilisateur+"@"+hote;
   case "chrome":return pro;
  }
  return "";
 }
}
public class Droit {
 public string id="",projet="",client="*",service="",compte="",portee="",action="lecture",cree="",expire="",revoque="";
}
// One line of the journal. The lines that share an id tell the story of one operation.
public class Operation {
 public string id="",date="",projet="",client="",agent="",session="",service="",type="",cible="",etat="",preuve="",detail="",rapport="";
 public Droit demande;
}
public class Reservation {public string fichier="",cle="",client="",agent="",projet="",sha="",date="",vu="";}
public class Controle {
 public string projet="",service="",compte="",client="",etat="",identite="",lecture="",ecritureAutorisee="",ecritureTestee="",date="",detail="",marche="",echec="",echecDate="";
 public List<string> etapes=new List<string>();
}

public static class Store {
 public static string Root;
 public static JavaScriptSerializer Json(){return new JavaScriptSerializer{MaxJsonLength=64000000,RecursionLimit=200};}
 public static string Now(){return DateTime.UtcNow.ToString("o");}
 public static string Sha(byte[] data){using(var s=SHA256.Create())return Hex(s.ComputeHash(data));}
 public static string ShaFile(string path){using(var s=SHA256.Create())using(var f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))return Hex(s.ComputeHash(f));}
 static string Hex(byte[] b){return BitConverter.ToString(b).Replace("-","").ToLowerInvariant();}
 // The window and every tool process share these files.
 static T Locked<T>(Func<T> fn){
  using(var gate=new Mutex(false,@"Local\AtelierAI-"+Sha(Encoding.UTF8.GetBytes(Root.ToUpperInvariant())).Substring(0,16))){
   bool held=false;
   try{
    try{held=gate.WaitOne(10000);}catch(AbandonedMutexException){held=true;}
    if(!held)throw new IOException("Données partagées occupées. Réessaie.");
    Directory.CreateDirectory(Root);return fn();
   }finally{if(held)gate.ReleaseMutex();}
  }
 }
 static T Load<T>(string name) where T:class,new(){
  string file=Path.Combine(Root,name);
  foreach(string f in new[]{file,file+".bak"}){
   if(!File.Exists(f))continue;
   try{var v=Json().Deserialize<T>(File.ReadAllText(f,Encoding.UTF8));if(v!=null)return v;}catch(ArgumentException){}catch(InvalidOperationException){}
  }
  return new T();
 }
 static void Put(string name,object value){
  string file=Path.Combine(Root,name),tmp=file+".tmp";
  File.WriteAllText(tmp,Json().Serialize(value),new UTF8Encoding(false));
  if(File.Exists(file))File.Replace(tmp,file,file+".bak");else File.Move(tmp,file);
 }
 public static T Read<T>(string name) where T:class,new(){return Locked(()=>Load<T>(name));}
 public static R Change<T,R>(string name,Func<T,R> fn) where T:class,new(){return Locked(()=>{var v=Load<T>(name);var r=fn(v);Put(name,v);return r;});}

 // ---- Project settings
 public static Config Project(string path){
  var found=Read<List<Config>>("services.json").Find(c=>Relocation.Same(c.path,path));
  return Clean(found??new Config{path=path});
 }
 static Config Clean(Config c){
  foreach(var f in typeof(Config).GetFields())if(f.FieldType==typeof(string)&&f.GetValue(c)==null)f.SetValue(c,"");
  if(c.surveillances==null)c.surveillances=new List<Surveillance>();
  if(c.port<1||c.port>65535)c.port=22;
  return c;
 }
 public static void Save(Config c){
  Clean(c);
  Change<List<Config>,bool>("services.json",all=>{all.RemoveAll(v=>Relocation.Same(v.path,c.path));all.Add(c);return true;});
 }
 public static List<Config> Projects(){return Read<List<Config>>("services.json").Select(Clean).ToList();}
 // The settings, rights and journal follow a project whose folder was moved.
 public static void Move(string from,string to){
  Change<List<Config>,bool>("services.json",all=>{
   var c=all.Find(v=>Relocation.Same(v.path,from));if(c==null)return false;
   all.RemoveAll(v=>Relocation.Same(v.path,to));c.path=to;
   foreach(string k in new[]{"scriptDossier","local","depot"}){
    var f=typeof(Config).GetField(k);string old=f.GetValue(c) as string;
    if(!String.IsNullOrEmpty(old))f.SetValue(c,Relocation.Follow(new[]{from},to,old));
   }
   return true;
  });
  Change<List<Droit>,bool>("droits.json",all=>{foreach(var d in all)if(Relocation.Same(d.projet,from))d.projet=to;return true;});
  Change<List<Controle>,bool>("controles.json",all=>{foreach(var d in all)if(Relocation.Same(d.projet,from))d.projet=to;return true;});
  Locked(()=>{
   var rows=Lines();if(rows.Count==0)return true;
   foreach(var o in rows)if(Relocation.Same(o.projet,from))o.projet=to;
   Rewrite(rows);return true;
  });
 }

 // ---- Rights
 public static readonly string[] Actions={"lecture","modification","publication","envoi"};
 public static readonly string[] Services={"chrome","gmail","apps-script","ovh","https","github","search-console"};
 static string Plain(string target){
  string t=Uri.UnescapeDataString((target??"").Trim()).Replace('\\','/');
  if(t.Split('/').Any(p=>p==".."))throw new Refus("Chemin refusé : "+target);
  Uri uri;
  if(t.Contains("://")&&Uri.TryCreate(t,UriKind.Absolute,out uri))t=uri.Host+uri.AbsolutePath;
  return Regex.Replace(t,"/{2,}","/").TrimEnd('/').ToLowerInvariant();
 }
 // A right on www covers www/en, never www2. A right on a domain covers its subdomains.
 public static bool Covers(string scope,string target){
  if(String.IsNullOrWhiteSpace(scope))return true;
  string s=Plain(scope),t=Plain(target);
  if(t==""||s=="")return s==""&&t!="";
  if(t==s||t.StartsWith(s+"/"))return true;
  return !s.Contains("/")&&s.Contains(".")&&t.Split('/')[0].EndsWith("."+s);
 }
 static bool Alive(Droit d){
  DateTime end;
  if(!String.IsNullOrEmpty(d.revoque))return false;
  return String.IsNullOrEmpty(d.expire)||DateTime.TryParse(d.expire,null,System.Globalization.DateTimeStyles.RoundtripKind,out end)&&end>DateTime.UtcNow;
 }
 public static List<Droit> Rights(string project){return Read<List<Droit>>("droits.json").Where(d=>Relocation.Same(d.projet,project)).ToList();}
 public static bool Allowed(string project,string client,string service,string account,string target,string action){
  return Rights(project).Any(d=>Alive(d)&&(d.client=="*"||d.client==client)&&d.service==service&&d.action==action
   &&(String.IsNullOrEmpty(d.compte)||String.Equals(d.compte,account??"",StringComparison.OrdinalIgnoreCase))&&Covers(d.portee,target));
 }
 public static Droit Grant(Droit d){
  if(!Services.Contains(d.service)||!Actions.Contains(d.action)||!new[]{"*","claude","codex"}.Contains(d.client))throw new Refus("Autorisation invalide.");
  Plain(d.portee);d.id=Guid.NewGuid().ToString("N").Substring(0,10);d.cree=Now();d.revoque="";
  Change<List<Droit>,bool>("droits.json",all=>{
   all.RemoveAll(v=>!Alive(v)&&String.Compare(v.cree,DateTime.UtcNow.AddDays(-90).ToString("o"),StringComparison.Ordinal)<0);
   all.Add(d);return true;
  });
  return d;
 }
 public static void Revoke(string id){Change<List<Droit>,bool>("droits.json",all=>{foreach(var d in all)if(d.id==id&&String.IsNullOrEmpty(d.revoque))d.revoque=Now();return true;});}
 // Refuses, and leaves one request for the user instead of one per attempt.
 public static void Require(string project,string client,string session,string agent,string service,string account,string target,string action){
  if(Allowed(project,client,service,account,target,action))return;
  var ask=new Droit{projet=project,client=client,service=service,compte=account??"",portee=target??"",action=action};
  var open=Journal(project).Find(o=>o.type=="autorisation"&&o.etat=="bloque"&&o.demande!=null&&o.client==client&&o.demande.service==service&&o.demande.portee==ask.portee&&o.demande.action==action);
  string id=open!=null?open.id:Log(new Operation{projet=project,client=client,session=session,agent=agent,service=service,type="autorisation",cible=target,etat="bloque",
   detail="Autorisation « "+action+" » demandée",demande=ask}).id;
  throw new Refus("Autorisation « "+action+" » absente pour "+service+(String.IsNullOrEmpty(target)?"":" sur "+target)+". Demande "+id+" transmise à l’utilisateur dans Atelier AI. Suspends uniquement cette action, continue le reste et ne contourne pas ce refus.");
 }

 // ---- Journal
 public static readonly string[] States={"prepare","simule","publie","verifie","bloque","annule"};
 static string LogFile{get{return Path.Combine(Root,"operations.jsonl");}}
 static List<Operation> Lines(){
  var rows=new List<Operation>();if(!File.Exists(LogFile))return rows;
  var json=Json();
  foreach(string line in File.ReadAllLines(LogFile,Encoding.UTF8)){
   if(line.Trim()=="")continue;
   // A line cut by a power failure hides nothing else.
   try{var o=json.Deserialize<Operation>(line);if(o!=null&&!String.IsNullOrEmpty(o.id))rows.Add(o);}catch(ArgumentException){}catch(InvalidOperationException){}
  }
  return rows;
 }
 static void Rewrite(List<Operation> rows){
  var json=Json();string tmp=LogFile+".tmp";
  File.WriteAllLines(tmp,rows.Select(o=>json.Serialize(o)),new UTF8Encoding(false));
  if(File.Exists(LogFile))File.Replace(tmp,LogFile,LogFile+".bak");else File.Move(tmp,LogFile);
 }
 public static List<Operation> History(string id){return Locked(()=>Lines().Where(o=>o.id==id).ToList());}
 // Latest state of each operation, most recent first.
 public static List<Operation> Journal(string project){
  return Locked(()=>Lines()).Where(o=>project==null||Relocation.Same(o.projet,project)).GroupBy(o=>o.id).Select(Fold).OrderByDescending(o=>o.date,StringComparer.Ordinal).ToList();
 }
 static Operation Fold(IEnumerable<Operation> steps){
  var r=new Operation();
  foreach(var o in steps){
   foreach(var f in typeof(Operation).GetFields())if(f.FieldType==typeof(string)){string v=f.GetValue(o) as string;if(!String.IsNullOrEmpty(v))f.SetValue(r,v);}
   if(o.demande!=null)r.demande=o.demande;
   // A proof belongs to its own state.
   r.preuve=o.preuve??"";
  }
  return r;
 }
 public static Operation Log(Operation o){
  if(!States.Contains(o.etat))throw new Refus("État inconnu. Utilise "+String.Join(", ",States)+".");
  foreach(var f in typeof(Operation).GetFields())if(f.FieldType==typeof(string)&&f.Name!="projet"){
   string v=Secrets.Clean((f.GetValue(o) as string)??"");f.SetValue(o,v.Length>2000?v.Substring(0,2000)+"…":v);
  }
  o.date=Now();
  return Locked(()=>{
   var rows=Lines();
   if(o.id==""){
    if(o.etat=="verifie"&&(o.preuve==""||new[]{"courriel","envoi","publication"}.Contains(o.type)))throw new Refus("« Vérifié » exige une preuve et une publication ou un envoi déjà consigné.");
    o.id=DateTime.Now.ToString("yyMMdd")+"-"+Guid.NewGuid().ToString("N").Substring(0,6);
   }else{
    var steps=rows.Where(v=>v.id==o.id).ToList();
    if(steps.Count==0||!Relocation.Same(steps[0].projet,o.projet))throw new Refus("Opération inconnue dans ce projet : "+o.id);
    if(o.etat=="verifie"){
     if(o.preuve=="")throw new Refus("« Vérifié » exige une preuve observée.");
     // A simulation never proves that something was published or received.
     string type=o.type!=""?o.type:steps.Select(v=>v.type).LastOrDefault(v=>!String.IsNullOrEmpty(v));
     bool real=steps.Any(v=>v.etat=="publie");
     if(!real&&(steps.Any(v=>v.etat=="simule")||new[]{"courriel","envoi","publication"}.Contains(type)))throw new Refus("Une simulation ne valide ni une publication ni la réception d’un courriel. Consigne d’abord l’état « publie ».");
    }
   }
   if(rows.Count>6000){
    var keep=new HashSet<string>(rows.GroupBy(v=>v.id).Where(g=>g.Last().etat=="bloque").Select(g=>g.Key));
    rows=rows.Where((v,i)=>i>rows.Count-4000||keep.Contains(v.id)).ToList();rows.Add(o);Rewrite(rows);
   }else File.AppendAllText(LogFile,(File.Exists(LogFile)&&!EndsLine()?"\n":"")+Json().Serialize(o)+"\n",new UTF8Encoding(false));
   return o;
  });
 }
 static bool EndsLine(){using(var f=File.OpenRead(LogFile)){if(f.Length==0)return true;f.Seek(-1,SeekOrigin.End);return f.ReadByte()==10;}}
 // Already published and checked with the same content: nothing to send again.
 public static Operation Done(string project,string service,string target,string sha){
  return Journal(project).Find(o=>o.service==service&&o.etat=="verifie"&&String.Equals(o.cible,target,StringComparison.OrdinalIgnoreCase)&&(o.preuve??"").Contains(sha));
 }

 // ---- File reservations
 const int Hold=30;
 static bool Fresh(Reservation r){DateTime t;return DateTime.TryParse(r.vu,null,System.Globalization.DateTimeStyles.RoundtripKind,out t)&&t>DateTime.UtcNow.AddMinutes(-Hold);}
 static bool Foreign(Reservation r,string key,string agent){
  // Inside one session, only two different sub-agents compete. The main conversation coordinates them.
  return r.cle!=key||(!String.IsNullOrEmpty(r.agent)&&!String.IsNullOrEmpty(agent)&&r.agent!=agent);
 }
 public static Reservation Reserve(string file,string key,string client,string agent,string project,string expected=null){
  file=Path.GetFullPath(file);file=Relocation.Real(file)??file;
  return Change<List<Reservation>,Reservation>("reservations.json",all=>{
   all.RemoveAll(r=>!Fresh(r));
   var held=all.Find(r=>Relocation.Same(r.fichier,file));
   if(held!=null&&Foreign(held,key,agent))throw new Refus("Fichier réservé par "+Who(held)+" : "+file+". Aucune écriture effectuée. Coordonne-toi avec ce responsable ou attends la libération.");
   string now=File.Exists(file)?ShaFile(file):"absent";
   if(!String.IsNullOrEmpty(expected)&&!String.Equals(expected,now,StringComparison.OrdinalIgnoreCase))throw new Refus("Le fichier a changé depuis ta lecture : "+file+". Relis-le avant de le modifier.");
   if(held==null){held=new Reservation{fichier=file,cle=key,client=client,projet=project,date=Now()};all.Add(held);}
   held.agent=agent??"";held.sha=now;held.vu=Now();return held;
  });
 }
 public static string Who(Reservation r){return (String.IsNullOrEmpty(r.agent)?"":r.agent+" · ")+(r.client=="codex"?"Codex":"Claude")+" (session "+r.cle+")";}
 public static int Release(string key,string agent=null,string file=null){
  if(file!=null){file=Path.GetFullPath(file);file=Relocation.Real(file)??file;}
  return Change<List<Reservation>,int>("reservations.json",all=>all.RemoveAll(r=>r.cle==key&&(agent==null||r.agent==agent)&&(file==null||Relocation.Same(r.fichier,file))));
 }
 public static void Free(string file){Change<List<Reservation>,int>("reservations.json",all=>all.RemoveAll(r=>Relocation.Same(r.fichier,file)));}
 public static List<Reservation> Reservations(string project){return Read<List<Reservation>>("reservations.json").Where(r=>Fresh(r)&&(project==null||Relocation.Same(r.projet,project))).ToList();}

 // ---- Last checks
 public static List<Controle> Checks(string project){return Read<List<Controle>>("controles.json").Where(c=>project==null||Relocation.Same(c.projet,project)).ToList();}
 public static Controle Record(Controle c){
  c.date=Now();c.detail=Secrets.Clean(c.detail??"");c.identite=Secrets.Clean(c.identite??"");
  c.etapes=(c.etapes??new List<string>()).Select(Secrets.Clean).ToList();
  return Change<List<Controle>,Controle>("controles.json",all=>{
   var old=all.Find(v=>Relocation.Same(v.projet,c.projet)&&v.service==c.service&&v.client==c.client);
   if(c.etat!="ok"){c.echec=c.detail;c.echecDate=c.date;}
   else if(old!=null){c.echec=old.echec;c.echecDate=old.echecDate;}
   if(old!=null)all.Remove(old);
   all.Add(c);return c;
  });
 }
}

// Tokens live in the Windows credential vault, encrypted for this Windows account.
public static class Secrets {
 [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
 struct Credential {public int flags,type;public string target,comment;public long written;public int size;public IntPtr blob;public int persist,count;public IntPtr attributes;public string alias,user;}
 [DllImport("advapi32.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern bool CredWrite(ref Credential c,int flags);
 [DllImport("advapi32.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern bool CredRead(string target,int type,int flags,out IntPtr c);
 [DllImport("advapi32.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern bool CredDelete(string target,int type,int flags);
 [DllImport("advapi32.dll")] static extern void CredFree(IntPtr c);
 public static string Prefix="AtelierAI/";
 public static void Set(string name,string user,string value){
  var data=Encoding.UTF8.GetBytes(value);
  if(data.Length>2560)throw new Refus("Identifiant trop long pour le coffre Windows.");
  var ptr=Marshal.AllocHGlobal(data.Length);
  try{
   Marshal.Copy(data,0,ptr,data.Length);
   var c=new Credential{type=1,target=Prefix+name,user=user,size=data.Length,blob=ptr,persist=2,comment="Atelier AI"};
   if(!CredWrite(ref c,0))throw new Refus("Coffre Windows indisponible (code "+Marshal.GetLastWin32Error()+").");
  }finally{for(int i=0;i<data.Length;i++)Marshal.WriteByte(ptr,i,0);Marshal.FreeHGlobal(ptr);Array.Clear(data,0,data.Length);}
 }
 public static string Get(string name){
  IntPtr ptr;if(!CredRead(Prefix+name,1,0,out ptr))return null;
  try{var c=(Credential)Marshal.PtrToStructure(ptr,typeof(Credential));var b=new byte[c.size];Marshal.Copy(c.blob,b,0,b.Length);return Encoding.UTF8.GetString(b);}finally{CredFree(ptr);}
 }
 public static void Delete(string name){CredDelete(Prefix+name,1,0);}
 static readonly Regex known=new Regex(@"-----BEGIN [A-Z ]*PRIVATE KEY-----[\s\S]*?(?:-----END [A-Z ]*PRIVATE KEY-----|\z)|ya29\.[\w.-]{10,}|\b1//0[\w-]{20,}|GOCSPX-[\w-]{10,}|AIza[\w-]{30,}|\bgh[pousr]_\w{20,}|github_pat_\w{20,}|\bsk-[\w-]{20,}|\bxox[abprs]-[\w-]{10,}|\bAKIA[0-9A-Z]{16}|\beyJ[\w-]{8,}\.[\w-]{8,}\.[\w-]{8,}");
 static readonly Regex named=new Regex(@"(?i)\b((?:mot de passe|password|passwd|pwd|client[_ ]?secret|secret|api[_ -]?key|access[_ ]?token|refresh[_ ]?token|token|authorization|bearer)[""']?\s*[:=]\s*[""']?)(?:bearer\s+)?([^\s""',;<>]{6,})");
 public static string Clean(string text){
  if(String.IsNullOrEmpty(text))return text;
  return named.Replace(known.Replace(text,"[secret masqué]"),"$1[secret masqué]");
 }
 // Only recognisable formats: a page about passwords must stay publishable.
 public static bool Found(string text){return known.IsMatch(text);}
}
