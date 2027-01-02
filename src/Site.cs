using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Diagnostics;
using System.Collections.Generic;
using System.Threading;
using System.Security.Cryptography;

public class Ran {public int code;public string output="",error="";public string All{get{return (output+"\n"+error).Trim();}}}
public static class Proc {
 // A UTF-8 console would put a mark in front of the first word read by every child process.
 public static void Plain(){try{if(Console.InputEncoding.GetPreamble().Length>0)Console.InputEncoding=new UTF8Encoding(false);}catch(IOException){}}
 static Proc(){Plain();}
 public static string Quote(string a){
  if(a.Length>0&&a.IndexOfAny(new[]{' ','\t','"'})<0)return a;
  return "\""+Regex.Replace(Regex.Replace(a,@"(\\*)""","$1$1\\\""),@"(\\+)\z","$1$1")+"\"";
 }
 public static string Find(string name){
  foreach(var d in (Environment.GetEnvironmentVariable("PATH")??"").Split(';').Concat(new[]{Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),@"Git\cmd")})){
   try{if(Path.IsPathRooted(d)&&File.Exists(Path.Combine(d,name)))return Path.Combine(d,name);}catch(ArgumentException){}
  }
  return null;
 }
 public static Ran Run(string exe,IEnumerable<string> args,string stdin=null,string cwd=null,int seconds=60,Dictionary<string,string> env=null,Action<Process> begun=null){
  var si=new ProcessStartInfo(exe,String.Join(" ",args.Select(Quote))){UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8,WorkingDirectory=cwd??Path.GetTempPath()};
  if(env!=null)foreach(var kv in env)si.EnvironmentVariables[kv.Key]=kv.Value;
  using(var p=new Process{StartInfo=si}){
   var o=new StringBuilder();var e=new StringBuilder();
   p.OutputDataReceived+=(s,a)=>{if(a.Data!=null)lock(o)o.Append(a.Data).Append('\n');};
   p.ErrorDataReceived+=(s,a)=>{if(a.Data!=null)lock(e)e.Append(a.Data).Append('\n');};
   p.Start();if(begun!=null)begun(p);p.BeginOutputReadLine();p.BeginErrorReadLine();
   try{if(stdin!=null){var b=new UTF8Encoding(false).GetBytes(stdin);p.StandardInput.BaseStream.Write(b,0,b.Length);p.StandardInput.BaseStream.Flush();}p.StandardInput.BaseStream.Close();}catch(IOException){}
   if(!p.WaitForExit(seconds*1000)){
    try{p.Kill();}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
    return new Ran{code=-1,output=o.ToString(),error="Délai de "+seconds+" s dépassé. "+e};
   }
   p.WaitForExit();return new Ran{code=p.ExitCode,output=o.ToString(),error=e.ToString()};
  }
 }
}

// SFTP with a key and a pinned server, a copy of what was online, then a check over HTTPS.
public class Site {
 readonly Config c;readonly string home,known;
 public static int[] Waits={3,8,20,40};
 static string Ssh(string name){
  string f=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System),"OpenSSH",name);
  if(!File.Exists(f))throw new Refus("Fonction indisponible : "+name+" absent. Active « Client OpenSSH » dans les fonctionnalités facultatives de Windows.");
  return f;
 }
 public Site(Config config,string copies){c=config;home=Path.Combine(copies,"Distant");known=Path.Combine(copies,"serveur.known_hosts");}
 void Ready(){
  if(!Regex.IsMatch(c.hote,@"\A[A-Za-z0-9][A-Za-z0-9.-]*\z")||!Regex.IsMatch(c.utilisateur,@"\A[A-Za-z0-9_][A-Za-z0-9._-]*\z"))throw new Refus("À configurer : serveur et identifiant SFTP.");
  if(c.distant.Trim('/',' ')=="")throw new Refus("À configurer : dossier distant autorisé, par exemple www.");
 }
 static string Bare(string print){return Regex.Replace((print??"").Trim(),@"\A(?i:sha256:)","").TrimEnd('=');}
 public class Host {public string type="",print="",line="";}
 public List<Host> Scan(){
  if(!Regex.IsMatch(c.hote,@"\A[A-Za-z0-9][A-Za-z0-9.-]*\z"))throw new Refus("À configurer : serveur SFTP.");
  var r=Proc.Run(Ssh("ssh-keyscan.exe"),new[]{"-T","10","-p",c.port.ToString(),c.hote},null,null,30);
  var found=new List<Host>();
  foreach(string line in r.output.Split('\n')){
   var p=line.Trim().Split(' ');if(p.Length!=3||line.StartsWith("#"))continue;
   try{using(var s=SHA256.Create())found.Add(new Host{type=p[1],line=line.Trim(),print=Convert.ToBase64String(s.ComputeHash(Convert.FromBase64String(p[2]))).TrimEnd('=')});}catch(FormatException){}
  }
  if(found.Count==0)throw new Refus("Serveur "+c.hote+" injoignable sur le port "+c.port+".");
  return found;
 }
 // Nothing is sent, not even the user name, before the server has proved who it is.
 public string Trust(){
  Ready();if(Bare(c.empreinte)=="")throw new Refus("À configurer : empreinte SHA-256 du serveur, à recopier depuis la documentation de l’hébergeur.");
  var hosts=Scan();var h=hosts.Find(v=>v.print==Bare(c.empreinte));
  if(h==null)throw new Refus("Empreinte du serveur incorrecte. Attendue : "+Bare(c.empreinte)+". Reçue : "+String.Join(", ",hosts.Select(v=>v.type+" "+v.print))+". Connexion refusée.");
  Directory.CreateDirectory(Path.GetDirectoryName(known));File.WriteAllText(known,h.line+"\n",new UTF8Encoding(false));
  return h.type;
 }
 static string Q(string path){
  if(path.IndexOfAny(new[]{'"','\r','\n','*','?','[',']','\\'})>=0)throw new Refus("Nom de fichier non pris en charge : "+path);
  return "\""+path+"\"";
 }
 static string L(string path){return Q(path.Replace('\\','/'));}
 Ran Batch(string type,int seconds,params string[] commands){
  if(!File.Exists(c.cle))throw new Refus("À configurer : clé privée SSH. Fichier introuvable.");
  if(Relocation.Inside(c.cle,c.path)||(c.local!=""&&Relocation.Inside(c.cle,c.local)))throw new Refus("La clé privée est dans le dossier du projet. Déplace-la, par exemple dans "+Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),".ssh")+".");
  return Proc.Run(Ssh("sftp.exe"),new[]{"-q","-F","none","-P",c.port.ToString(),"-i",c.cle,"-o","BatchMode=yes","-o","IdentitiesOnly=yes","-o","PasswordAuthentication=no","-o","StrictHostKeyChecking=yes","-o","ConnectTimeout=15",
   "-o","HostKeyAlgorithms="+(type=="ssh-rsa"?"rsa-sha2-512,rsa-sha2-256":type),"-o","GlobalKnownHostsFile=none","-o","UserKnownHostsFile=\""+known.Replace('\\','/')+"\"","-b","-",c.utilisateur+"@"+c.hote},String.Join("\n",commands)+"\n",null,seconds);
 }
 static string Fail(Ran r){
  string e=Secrets.Clean(r.error.Trim());if(e.Length>300)e=e.Substring(0,300);
  if(e.Contains("Permission denied (")||e.Contains("Too many authentication"))return "Clé refusée par le serveur pour cet identifiant. "+e;
  if(e.Contains("Host key verification failed"))return "Identité du serveur refusée. "+e;
  return e==""?"Échec SFTP (code "+r.code+").":e;
 }
 static bool Missing(Ran r){return Regex.IsMatch(r.error,@"(?i)not found|no such file");}
 public string[] List(){
  string t=Trust();var r=Batch(t,40,"cd "+Q(c.distant.Trim('/',' ')=="."?".":c.distant.TrimEnd('/')),"ls -1");
  if(r.code!=0)throw new Refus(Fail(r));
  return r.output.Split('\n').Select(v=>v.Trim()).Where(v=>v!=""&&!v.StartsWith("sftp>")).ToArray();
 }
 static readonly Regex never=new Regex(@"(?i)(^|/)(\.git|\.codex|\.claude|\.ssh|\.env[^/]*|node_modules|agents\.md|claude\.md|contexte[^/]*\.md|id_[a-z0-9]+|[^/]*\.(pem|key|ppk|pfx|p12|bak|tmp))(/|$)");
 public class Item {public string local,relative,remote,sha,url;}
 public Item Resolve(string file){
  if(!Directory.Exists(c.local))throw new Refus("À configurer : dossier local à publier.");
  string full=Path.GetFullPath(Path.Combine(c.local,file.Replace('/','\\')));
  if(!Relocation.Inside(full,c.local))throw new Refus("Fichier hors du dossier autorisé : "+file);
  if(!File.Exists(full))throw new Refus("Fichier local introuvable : "+full);
  string real=Relocation.Real(full);
  if(real==null||!Relocation.Inside(real,Relocation.Real(c.local)??c.local))throw new Refus("Lien vers l’extérieur refusé : "+file);
  string rel=full.Substring(Path.GetFullPath(c.local).TrimEnd('\\').Length+1).Replace('\\','/');
  if(never.IsMatch(rel))throw new Refus("Ce fichier ne doit jamais être publié : "+rel);
  var data=File.ReadAllBytes(full);
  if(data.Length<4000000&&Array.IndexOf(data,(byte)0)<0&&Secrets.Found(Encoding.UTF8.GetString(data)))throw new Refus("Secret détecté dans "+rel+". Publication refusée.");
  return new Item{local=full,relative=rel,remote=c.distant.TrimEnd('/')+"/"+rel,sha=Store.Sha(data),url=c.url==""?"":c.url.TrimEnd('/')+"/"+String.Join("/",rel.Split('/').Select(Uri.EscapeDataString))};
 }
 bool Protected(string rel){return c.proteges.Split(',',';','\n').Select(v=>v.Trim().Replace('\\','/')).Where(v=>v!="").Any(v=>Regex.IsMatch(rel,"\\A"+Regex.Escape(v).Replace("\\*",".*")+"\\z",RegexOptions.IgnoreCase));}
 // Reads what is online into dest. False when the file does not exist there.
 bool Fetch(string type,string remote,string dest){
  Directory.CreateDirectory(Path.GetDirectoryName(dest));
  var r=Batch(type,600,"get "+Q(remote)+" "+L(dest));
  if(r.code==0&&File.Exists(dest))return true;
  if(Missing(r))return false;
  throw new Refus(Fail(r));
 }
 static string Temp(){return Path.Combine(Path.GetTempPath(),"atelier-"+Guid.NewGuid().ToString("N"),"distant");}
 static void Drop(string temp){try{Directory.Delete(Path.GetDirectoryName(temp),true);}catch(IOException){}catch(UnauthorizedAccessException){}}
 public object Compare(string file){
  var i=Resolve(file);string type=Trust(),tmp=Temp();
  try{
   bool there=Fetch(type,i.remote,tmp);string sha=there?Store.ShaFile(tmp):"absent";
   return new{fichier=i.relative,cible=i.remote,sha_local=i.sha,sha_distant=sha,etat=!there?"nouveau":sha==i.sha?"identique":"différent",protege=Protected(i.relative),adresse=i.url};
  }finally{Drop(tmp);}
 }
 public class Result {public string fichier,cible,etat,sha,sauvegarde="",https="",adresse="",detail="";public bool transfere;}
 public Result Publish(string file,Action<string,string> log){
  var i=Resolve(file);string type=Trust();
  string id=DateTime.Now.ToString("yyyy-MM-dd_HHmmss_fff"),copy=Path.Combine(home,id,i.relative.Replace('/','\\'));
  var r=new Result{fichier=i.relative,cible=i.remote,sha=i.sha,adresse=i.url};
  bool there=Fetch(type,i.remote,copy);
  if(there&&Store.ShaFile(copy)==i.sha){
   Directory.Delete(Path.Combine(home,id),true);r.etat="déjà en ligne";log("publie","SFTP identique sha256:"+i.sha+", aucun transfert");
  }else{
   if(!there)Directory.Delete(Path.Combine(home,id),true);
   if(there&&Protected(i.relative)){Directory.Delete(Path.Combine(home,id),true);throw new Refus("Fichier protégé, utilisé par d’anciens courriels : "+i.relative+". Publie sous un nouveau nom ou retire la protection dans Connexions.");}
   if(there){r.sauvegarde=id;Manifest(id,i,Store.ShaFile(copy));}
   Send(type,i.local,i.remote,i.sha);r.transfere=true;r.etat="publié";log("publie","SFTP relu sha256:"+i.sha+(there?", copie "+id:", nouveau fichier"));
  }
  if(i.url=="")r.https="Adresse publique non configurée : contrôle HTTPS non effectué";
  else{
   var h=Verify(i.url,i.sha);r.https=h.message;
   if(h.ok){log("verifie","HTTPS 200 "+h.type+" sha256:"+i.sha);r.etat+=" et vérifié";}
   else{r.etat+=", vérification HTTPS en échec";r.detail="Le fichier est bien sur le serveur. Ne retransfère pas : revérifie en HTTPS plus tard.";}
  }
  return r;
 }
 void Manifest(string id,Item i,string sha){File.WriteAllText(Path.Combine(home,id+".json"),Store.Json().Serialize(new Copy{id=id,fichier=i.relative,cible=i.remote,sha=sha,date=Store.Now()}),new UTF8Encoding(false));}
 // The answer may be lost although the work was done: look before saying anything.
 bool Online(string type,string remote,string sha){string tmp=Temp();try{return Fetch(type,remote,tmp)&&Store.ShaFile(tmp)==sha;}finally{Drop(tmp);}}
 // Older servers refuse to rename over an existing file: step aside, take the place, put back on failure.
 bool Swap(string type,string stage,string remote,string sha){
  string aside=stage+".old";
  if(!Online(type,stage,sha)||Batch(type,40,"rename "+Q(remote)+" "+Q(aside)).code!=0)return false;
  Batch(type,40,"rename "+Q(stage)+" "+Q(remote));
  if(Online(type,remote,sha)){Batch(type,40,"rm "+Q(aside));return true;}
  Batch(type,40,"rename "+Q(aside)+" "+Q(remote));return false;
 }
 // Temporary name, rename, then read back. The visitor never sees half a file.
 void Send(string type,string local,string remote,string sha){
  string stage=remote+".atelier-"+Guid.NewGuid().ToString("N").Substring(0,8);
  var steps=new List<string>();var parts=remote.Split('/');
  for(int n=1;n<parts.Length;n++)if(parts[n-1]!=""&&parts[n-1]!=".")steps.Add("-mkdir "+Q(String.Join("/",parts.Take(n))));
  steps.Add("put "+L(local)+" "+Q(stage));steps.Add("rename "+Q(stage)+" "+Q(remote));
  var r=Batch(type,900,steps.ToArray());
  if(r.code!=0&&!Online(type,remote,sha)&&!Swap(type,stage,remote,sha)){
   var clean=Batch(type,40,"rm "+Q(stage));
   throw new Refus("Transfert non abouti, ancienne version conservée en ligne"+(clean.code==0||Missing(clean)?"":" ; fichier temporaire à supprimer : "+stage)+". "+Fail(r));
  }
  if(!Online(type,remote,sha))throw new Refus("Le fichier relu sur le serveur diffère du fichier local : "+remote);
 }
 public class Seen {public bool ok;public string message="",type="",sha="";public int status,tries;}
 // A new file may answer 404 for a while: check again, never send again.
 public static Seen Verify(string url,string sha){
  var s=new Seen();
  for(int n=0;;n++){
   var r=Http.Send("GET",url+(url.Contains("?")?"&":"?")+"atelier="+Guid.NewGuid().ToString("N").Substring(0,8),null,null,null,30,false);
   s.tries=n+1;s.status=r.status;s.type=r.type;s.sha=r.data.Length>0?Store.Sha(r.data):"";
   s.ok=r.status==200&&r.error==""&&(String.IsNullOrEmpty(sha)||s.sha==sha.ToLowerInvariant());
   s.message=r.status==0?"Site injoignable : "+r.error:"HTTP "+r.status+" · "+(r.type==""?"type inconnu":r.type)+" · "+r.data.Length+" octets"+(r.status==200&&!s.ok?" · empreinte différente "+s.sha:"")+(n>0?" · "+(n+1)+" contrôles":"");
   if(s.ok||n>=Waits.Length||!(r.status==0||r.status==404||r.status>=500||r.status==200))return s;
   Thread.Sleep(Waits[n]*1000);
  }
 }
 public class Copy {public string id="",fichier="",cible="",sha="",date="";}
 public List<Copy> Copies(){
  if(!Directory.Exists(home))return new List<Copy>();
  return Directory.GetFiles(home,"*.json").OrderByDescending(f=>f).Take(200).Select(f=>Store.Json().Deserialize<Copy>(File.ReadAllText(f,Encoding.UTF8))).ToList();
 }
 public Copy Known(string id){var k=Copies().Find(v=>v.id==id);if(k==null)throw new Refus("Copie distante inconnue : "+id);return k;}
 public Result Restore(string id,Action<string,string> log){
  var k=Known(id);string file=Path.Combine(home,id,k.fichier.Replace('/','\\'));
  if(!File.Exists(file)||Store.ShaFile(file)!=k.sha)throw new Refus("Copie locale absente ou altérée. Restauration refusée.");
  if(k.cible!=c.distant.TrimEnd('/')+"/"+k.fichier)throw new Refus("Cette copie vient d’un autre dossier distant : "+k.cible);
  string type=Trust(),now=DateTime.Now.ToString("yyyy-MM-dd_HHmmss_fff"),copy=Path.Combine(home,now,k.fichier.Replace('/','\\'));
  var i=new Item{relative=k.fichier,remote=k.cible};string saved="";
  if(Fetch(type,k.cible,copy)){Manifest(now,i,Store.ShaFile(copy));saved=now;}else Directory.Delete(Path.Combine(home,now),true);
  Send(type,file,k.cible,k.sha);log("publie","Copie "+id+" restaurée, SFTP relu sha256:"+k.sha);
  var r=new Result{fichier=k.fichier,cible=k.cible,sha=k.sha,sauvegarde=saved,transfere=true,etat="restauré"};
  if(c.url!=""){
   r.adresse=c.url.TrimEnd('/')+"/"+String.Join("/",k.fichier.Split('/').Select(Uri.EscapeDataString));var h=Verify(r.adresse,k.sha);r.https=h.message;
   if(h.ok){log("verifie","HTTPS 200 "+h.type+" sha256:"+k.sha);r.etat+=" et vérifié";}
  }
  return r;
 }
}

public class Git {
 readonly string dir,exe;readonly Config c;
 static readonly Dictionary<string,string> quiet=new Dictionary<string,string>{{"GIT_TERMINAL_PROMPT","0"},{"GCM_INTERACTIVE","never"},{"GIT_OPTIONAL_LOCKS","0"}};
 public Git(Config config){
  c=config;dir=c.depot==""?c.path:c.depot;exe=Proc.Find("git.exe");
  if(exe==null)throw new Refus("Fonction indisponible : Git n’est pas installé.");
  if(!Directory.Exists(dir)||Run(20,"rev-parse","--is-inside-work-tree").output.Trim()!="true")throw new Refus("À configurer : "+dir+" n’est pas un dépôt Git.");
 }
 Ran Run(int seconds,params string[] a){return Proc.Run(exe,new[]{"-c","core.quotepath=false"}.Concat(a),null,dir,seconds,quiet);}
 string Must(int seconds,params string[] a){var r=Run(seconds,a);if(r.code!=0)throw new Refus("Git : "+Secrets.Clean(Regex.Replace(r.error.Trim(),@"://[^/@\s]+@","://")));return r.output.TrimEnd('\n');}
 public string Remote{get{return Regex.Replace(Run(10,"remote","get-url","origin").output.Trim(),@"://[^/@]+@","://");}}
 public string Branch{get{return Run(10,"symbolic-ref","--short","-q","HEAD").output.Trim();}}
 public string Head(string branch){var r=Run(30,"ls-remote","--heads","origin","refs/heads/"+branch);if(r.code!=0)throw new Refus("Dépôt distant inaccessible. "+Secrets.Clean(r.error.Trim()));return r.output.Split('\t')[0].Trim();}
 // Asks GitHub whether this account may write, without writing anything.
 public bool MayWrite(){return Run(40,"push","--dry-run","--no-verify","origin","HEAD:refs/heads/atelier-controle-des-droits").code==0;}
 public string Accounts(){
  if(!Remote.Contains("github.com"))return "";
  var r=Run(15,"credential-manager","github","list");return r.code==0?String.Join(", ",r.output.Split('\n').Select(v=>v.Trim()).Where(v=>v!="")):"";
 }
 public object State(){
  var rows=Must(30,"status","--porcelain=v1","--untracked-files=normal").Split('\n').Where(v=>v.Length>3).ToArray();
  string diff=Must(30,"diff","--stat","HEAD");
  return new{depot=dir,distant=Remote,branche=Branch,commit=Run(10,"rev-parse","--short","HEAD").output.Trim(),modifications=rows.Take(200).Select(v=>new{etat=v.Substring(0,2).Trim(),fichier=v.Substring(3)}).ToArray(),differences=diff.Length>6000?diff.Substring(0,6000)+"…":diff};
 }
 // Commits the named files only, on a dedicated branch, through a separate index: the working copy, its branch and its staged files stay as they are.
 public object Publish(string branch,string[] files,string message,bool push){
  if(!Regex.IsMatch(branch??"",@"\A[A-Za-z0-9][A-Za-z0-9._/-]{1,80}\z")||Run(10,"check-ref-format","--branch",branch).code!=0)throw new Refus("Nom de branche invalide.");
  string current=Branch,main=Regex.Replace(Run(10,"symbolic-ref","-q","refs/remotes/origin/HEAD").output.Trim(),@"\Arefs/remotes/origin/","");
  if(new[]{"main","master",main,current}.Contains(branch))throw new Refus("Publie sur une branche dédiée, différente de « "+branch+" ».");
  if(files==null||files.Length==0)throw new Refus("Indique les fichiers à publier.");
  if(String.IsNullOrWhiteSpace(message))throw new Refus("Indique le message du commit.");
  string top=Path.GetFullPath(Must(10,"rev-parse","--show-toplevel").Trim());
  foreach(string f in files){
   string full=Path.GetFullPath(Path.Combine(dir,f));
   if(!Relocation.Inside(full,top))throw new Refus("Fichier hors du dépôt : "+f);
   if(File.Exists(full)&&new FileInfo(full).Length<4000000&&Secrets.Found(File.ReadAllText(full)))throw new Refus("Secret détecté dans "+f+". Publication refusée.");
   if(Directory.Exists(full))throw new Refus("Indique des fichiers, pas un dossier : "+f);
  }
  string index=Path.Combine(Path.GetTempPath(),"atelier-index-"+Guid.NewGuid().ToString("N"));
  var env=new Dictionary<string,string>(quiet);env["GIT_INDEX_FILE"]=index;
  Func<string[],string> with=a=>{var r=Proc.Run(exe,a,null,dir,60,env);if(r.code!=0)throw new Refus("Git : "+Secrets.Clean(r.error.Trim()));return r.output.Trim();};
  try{
   // The branch online may have moved on another machine: start from it.
   string far=Head(branch);if(far!="")Must(60,"fetch","--no-tags","origin","refs/heads/"+branch);
   string mine=Run(10,"rev-parse","-q","--verify","refs/heads/"+branch).output.Trim();
   if(far!=""&&mine!=""&&mine!=far&&Run(10,"merge-base","--is-ancestor",far,mine).code!=0&&Run(10,"merge-base","--is-ancestor",mine,far).code!=0)throw new Refus("La branche « "+branch+" » a divergé en ligne. Aucune publication.");
   string parent=mine!=""&&(far==""||Run(10,"merge-base","--is-ancestor",far,mine).code==0)?mine:far!=""?far:Must(10,"rev-parse","HEAD").Trim();
   with(new[]{"read-tree",parent});with(new[]{"add","--"}.Concat(files).ToArray());
   string tree=with(new[]{"write-tree"}),diff=with(new[]{"-c","core.quotepath=false","diff","--cached","--stat",parent});
   if(diff=="")throw new Refus("Aucune différence à publier pour ces fichiers.");
   if(!push)return new{simulation=true,depot=Remote,branche=branch,differences=diff};
   string commit=with(new[]{"commit-tree",tree,"-p",parent,"-m",message});
   Must(120,"push","origin",commit+":refs/heads/"+branch);
   if(Head(branch)!=commit)throw new Refus("La branche en ligne ne pointe pas sur le commit envoyé.");
   if(branch!=current)Run(10,"update-ref","refs/heads/"+branch,commit);
   return new{simulation=false,depot=Remote,branche=branch,commit,differences=diff};
  }finally{try{File.Delete(index);}catch(IOException){}}
 }
}
