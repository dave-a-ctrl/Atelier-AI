using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Threading;

// One file changed by a task. avant and apres name a verified copy, or are empty when there is none.
public class Change {public string fichier="",genre="",avant="",apres="",precedent="";public long tailleAvant,dateAvant,taille,date;
 // ancien: new in the list, but older than the task. It was probably there already.
 public bool ancien;}
// What an agent asks the user about the pictures it has just made.
public class Demande {public string projet="",cle="",question="",date="";}
public static class Demandes {
 public static List<Demande> Lire(){return Store.Read<List<Demande>>("choix.json");}
 public static void Poser(string projet,string cle,string question){
  question=Regex.Replace(question??"",@"\s+"," ").Trim();if(question=="")throw new Refus("Écris la question posée à l’utilisateur.");if(cle=="")throw new Refus("Cette conversation n’est pas ouverte dans Atelier AI. Pose la question dans ta réponse.");
  string now=Store.Now(),old=DateTime.UtcNow.AddDays(-8).ToString("o");Store.Change<List<Demande>,int>("choix.json",all=>{all.RemoveAll(d=>String.CompareOrdinal(d.date,old)<0);all.Add(new Demande{projet=projet,cle=cle,question=Secrets.Clean(question.Length>400?question.Substring(0,400)+"…":question),date=now});return 0;});
 }
 // The last question asked by this conversation during the task.
 public static string Pour(List<Demande> all,Travail t,string projet){return all.Where(d=>d.cle==t.cle&&Relocation.Same(d.projet,projet)&&Instant(d.date)>=Instant(t.debut)&&Instant(d.date)<=Instant(t.fin).AddSeconds(5)).OrderByDescending(d=>d.date,StringComparer.Ordinal).Select(d=>d.question).FirstOrDefault()??"";}
 static DateTime Instant(string s){DateTime d;return DateTime.TryParse(s,System.Globalization.CultureInfo.InvariantCulture,System.Globalization.DateTimeStyles.RoundtripKind,out d)?d.ToUniversalTime():DateTime.MinValue;}
}
public class Travail {
 public string id="",cle="",agent="",session="",titre="",debut="",fin="",decision="",commentaire="",annule="",origine="";
 // partage: another session worked in the same project meanwhile. trop: too many files to be listed, or undone.
 // tard: its end was only seen when the window came back.
 public bool partage,trop,tard;public List<Change> changements=new List<Change>();
 // What was looked at when it started. The same must be looked at when it ends.
 public string exclus="",rapports="";public string[] rendus=new string[0];
}
// What each task changed in a project, and how to take it back. Copies stay outside the project.
public sealed class Travaux {
 class Vu {public long taille,date;public string copie="";}
 public const long Giga=1073741824;
 const int Keep=30,Days=14,Most=5000;
 // Without full protection: what may be copied in advance, and the whole with what the tasks changed.
 public static long Base=3*Giga,Total=6*Giga,Single=200L<<20,Spare=10*Giga,History=20*Giga;
 static readonly string[] images={".png",".jpg",".jpeg",".bmp",".gif"};
 static readonly Dictionary<string,int> queue=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
 static readonly Dictionary<string,object> gates=new Dictionary<string,object>(StringComparer.OrdinalIgnoreCase);
 static readonly StringComparer Same=StringComparer.OrdinalIgnoreCase;
 readonly string root,store,objects;string excludes,reports;string[] extra;
 public Travaux(string project,string location,string custom="",string reportFolder="",string[] renders=null){
  root=Path.GetFullPath(project).TrimEnd('\\');store=Path.GetFullPath(location).TrimEnd('\\');objects=Path.Combine(store,"objects");excludes=custom;
  if(Relocation.Inside(store,root)||Relocation.Inside(root,store))throw new IOException("Emplacement des copies incompatible avec le projet.");
  reports=String.IsNullOrEmpty(reportFolder)?"":Path.GetFullPath(reportFolder).TrimEnd('\\');
  extra=Places(renders);
 }
 string[] Places(string[] renders){
  return (renders??new string[0]).Where(d=>Path.IsPathRooted(d)&&!d.StartsWith(@"\\")&&Directory.Exists(d)).Select(d=>Path.GetFullPath(d).TrimEnd('\\')).Where(d=>d.Length>3&&!Relocation.Inside(root,d)&&!Relocation.Inside(d,store)).Distinct(Same).ToArray();
 }
 void As(Travail t){excludes=t.exclus;reports=t.rapports;extra=Places(t.rendus);}
 public static bool IsImage(string f){return images.Contains(Path.GetExtension(f).ToLowerInvariant());}
 static bool Hash64(string s){return Regex.IsMatch(s??"",@"\A[0-9A-F]{64}\z");}
 string Blob(string hash){if(!Hash64(hash))throw new IOException("Copie inconnue.");return Path.Combine(objects,hash.Substring(0,2),hash);}
 string Name(string full){return Relocation.Inside(full,root)?full.Substring(root.Length+1):full;}
 public string Full(string name){return Path.IsPathRooted(name)?name:Path.Combine(root,name);}

 // ---- One operation at a time in a project. A long copy gives way to what comes next.
 T Turn<T>(Func<Func<bool>,T> work){
  object gate;lock(gates){if(!gates.TryGetValue(store,out gate))gates[store]=gate=new object();int n;queue.TryGetValue(store,out n);queue[store]=n+1;}
  lock(gate)try{return work(()=>{lock(gates)return queue[store]>1;});}finally{lock(gates)queue[store]--;}
 }

 // ---- What is in the project now
 IEnumerable<FileInfo> Walk(DirectoryInfo dir,bool all,int depth=0){
  FileSystemInfo[] list;
  try{list=dir.GetFileSystemInfos();}catch(IOException){yield break;}catch(UnauthorizedAccessException){yield break;}
  foreach(var e in list){
   if((e.Attributes&FileAttributes.ReparsePoint)!=0||depth>40)continue;
   var sub=e as DirectoryInfo;
   if(sub==null){if(all||IsImage(e.Name))yield return (FileInfo)e;continue;}
   if(Same.Equals(sub.FullName,reports))continue;
   if(!App.Excluded(e.Name,excludes)){foreach(var f in Walk(sub,all,depth+1))yield return f;continue;}
   // Unreal writes its renders in a folder that is otherwise full of temporary files.
   if(all&&Same.Equals(e.Name,"Saved"))foreach(string k in new[]{"MovieRenders","Screenshots"}){
    var made=new DirectoryInfo(Path.Combine(sub.FullName,k));
    if(made.Exists&&(made.Attributes&FileAttributes.ReparsePoint)==0)foreach(var f in Walk(made,false,depth+1))yield return f;
   }
  }
 }
 Dictionary<string,Vu> Scan(){
  if(!Directory.Exists(root))throw new IOException("Dossier du projet absent : "+root);
  var now=new Dictionary<string,Vu>(Same);
  foreach(var f in new[]{root}.SelectMany(d=>Walk(new DirectoryInfo(d),true)).Concat(extra.SelectMany(d=>Walk(new DirectoryInfo(d),false).Take(20000))))
   try{now[Name(f.FullName)]=new Vu{taille=f.Length,date=f.LastWriteTimeUtc.Ticks};}catch(IOException){}
  return now;
 }
 static bool Equal(Vu a,Vu b){return a!=null&&b!=null&&a.taille==b.taille&&a.date==b.date;}
 static Vu Find(Dictionary<string,Vu> d,string k){Vu v;return d.TryGetValue(k,out v)?v:null;}

 // ---- Small files of this store
 static void Put(string file,Action<string> write){
  Directory.CreateDirectory(Path.GetDirectoryName(file));string tmp=file+".tmp";write(tmp);
  if(File.Exists(file))File.Replace(tmp,file,null);else File.Move(tmp,file);
 }
 Dictionary<string,Vu> Load(string file){
  var d=new Dictionary<string,Vu>(Same);if(!File.Exists(file))return d;
  foreach(string line in File.ReadLines(file,Encoding.UTF8)){
   var p=line.Split(new[]{'|'},4);long n,t;
   if(p.Length==4&&long.TryParse(p[1],out n)&&long.TryParse(p[2],out t))d[p[3]]=new Vu{copie=Hash64(p[0])?p[0]:"",taille=n,date=t};
  }
  return d;
 }
 void Record(string file,Dictionary<string,Vu> d){Put(file,tmp=>File.WriteAllLines(tmp,d.Select(v=>v.Value.copie+"|"+v.Value.taille+"|"+v.Value.date+"|"+v.Key),new UTF8Encoding(false)));}
 string Index{get{return Path.Combine(store,"index.txt");}}
 string Start(string id){return Path.Combine(store,id+".depart");}
 string Sheet(string id){if(!Regex.IsMatch(id??"",@"\A\d{8}-\d{6}-[0-9a-f]{8}\z"))throw new IOException("Tâche inconnue.");return Path.Combine(store,id+".json");}
 static string NewId(){return DateTime.Now.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N").Substring(0,8);}
 void Write(Travail t){Put(Sheet(t.id),tmp=>File.WriteAllText(tmp,Store.Json().Serialize(t),new UTF8Encoding(false)));}
 public Travail Read(string id){
  string f=Sheet(id);if(!File.Exists(f))throw new IOException("Cette tâche n’est plus conservée.");
  return Store.Json().Deserialize<Travail>(File.ReadAllText(f,Encoding.UTF8));
 }
 public List<Travail> List(){
  var all=new List<Travail>();if(!Directory.Exists(store))return all;
  foreach(string f in Directory.GetFiles(store,"????????-??????-????????.json"))try{all.Add(Read(Path.GetFileNameWithoutExtension(f)));}catch(IOException){}catch(ArgumentException){}catch(InvalidOperationException){}
  return all.OrderByDescending(t=>t.debut,StringComparer.Ordinal).ToList();
 }

 // ---- Copies
 public bool Complete{get{return File.Exists(Path.Combine(store,"complete"));}set{string f=Path.Combine(store,"complete");if(value){Directory.CreateDirectory(store);File.WriteAllText(f,"");}else File.Delete(f);}}
 long Used(){return Directory.Exists(objects)?new DirectoryInfo(objects).EnumerateFiles("*",SearchOption.AllDirectories).Sum(f=>f.Length):0;}
 long Free(string dir){return new DriveInfo(Path.GetPathRoot(dir)).AvailableFreeSpace;}
 static string Digest(string file){using(var h=new SHA256Cng())using(var f=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete,1<<20))return BitConverter.ToString(h.ComputeHash(f)).Replace("-","");}
 // Returns an empty name when the file cannot be read, or changes meanwhile.
 string Copy(string full,Vu v){
  string tmp=Path.Combine(objects,Guid.NewGuid().ToString("N")+".part");
  try{
   Directory.CreateDirectory(objects);string hash;
   using(var h=new SHA256Cng())using(var input=new FileStream(full,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete,1<<20))using(var output=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None,1<<20)){
    var b=new byte[1<<20];int n;
    while((n=input.Read(b,0,b.Length))>0){h.TransformBlock(b,0,n,b,0);output.Write(b,0,n);}
    h.TransformFinalBlock(b,0,0);hash=BitConverter.ToString(h.Hash).Replace("-","");
   }
   var f=new FileInfo(full);if(!f.Exists||f.Length!=v.taille||f.LastWriteTimeUtc.Ticks!=v.date)return "";
   string blob=Blob(hash);if(File.Exists(blob)&&new FileInfo(blob).Length==v.taille)return hash;
   Directory.CreateDirectory(Path.GetDirectoryName(blob));if(File.Exists(blob))File.Delete(blob);File.Move(tmp,blob);return hash;
  }catch(IOException){return "";}catch(UnauthorizedAccessException){return "";}
  finally{try{if(File.Exists(tmp))File.Delete(tmp);}catch(IOException){}}
 }
 // Small files first, then the latest: those are what a task changes. The limit counts these files only: Purge makes room among old tasks.
 void Fill(IEnumerable<KeyValuePair<string,Vu>> files,long limit,Func<bool> stop,Action mark=null){
  bool full=Complete;long used=files.Where(v=>v.Value.copie!="").Sum(v=>v.Value.taille);var clock=System.Diagnostics.Stopwatch.StartNew();
  foreach(var v in files.Where(v=>v.Value.copie=="").OrderBy(v=>v.Value.taille>1<<20).ThenByDescending(v=>v.Value.date).ToArray()){
   if(stop())return;
   if(!full&&(v.Value.taille>Single||used+v.Value.taille>limit)||Free(store)<Spare+v.Value.taille)continue;
   v.Value.copie=Copy(Full(v.Key),v.Value);if(v.Value.copie!="")used+=v.Value.taille;
   // The window may close during a long first copy.
   if(mark!=null&&clock.ElapsedMilliseconds>5000){mark();clock.Restart();}
  }
 }
 static void Quiet(Action work){
  // Unreal and the client keep the disk and the processor.
  var t=Thread.CurrentThread;var before=t.Priority;t.Priority=ThreadPriority.Lowest;try{work();}finally{t.Priority=before;}
 }

 // ---- A task
 // Before the first task: the copies are made while the user writes the request.
 public bool Prepare(){
  return Turn(stop=>{bool done=false;Quiet(()=>{
   var old=Load(Index);var now=Scan();foreach(var v in now)if(Equal(Find(old,v.Key),v.Value))v.Value.copie=old[v.Key].copie;
   Fill(now,Base,stop,()=>Record(Index,now));Record(Index,now);done=!stop();
  });return done;});
 }
 // since: a file written after it already belongs to the task.
 public Travail Begin(Travail t,DateTime since){
  return Turn(stop=>{
   // The same client goes on after the window came back.
   var same=List().Find(o=>o.fin==""&&o.cle==t.cle);if(same!=null)return same;
   t.exclus=excludes;t.rapports=reports;t.rendus=extra;
   var old=Load(Index);var now=Scan();var start=new Dictionary<string,Vu>(Same);long from=since.ToUniversalTime().Ticks;
   foreach(var v in now){
    var was=Find(old,v.Key);
    if(Equal(was,v.Value))v.Value.copie=was.copie;
    else if(old.Count>0&&v.Value.date>=from){if(was!=null)start[v.Key]=was;continue;}
    start[v.Key]=v.Value;
   }
   t.id=NewId();t.debut=since.ToUniversalTime().ToString("o");t.partage=List().Any(o=>o.fin=="");
   Record(Start(t.id),start);Write(t);
   Quiet(()=>{
    // First what changed since the last task, then the rest within the limit.
    Fill(start.Where(v=>old.Count>0&&!Equal(Find(old,v.Key),v.Value)),Total-Base,stop,()=>Record(Start(t.id),start));Fill(start,Base,stop,()=>Record(Start(t.id),start));
   });
   Record(Start(t.id),start);Record(Index,start);
   return t;
  });
 }
 public Travail End(string id,string title="",string session="",bool shared=false,bool late=false){
  return Turn(stop=>{
   var t=Read(id);if(t.fin!="")return t;As(t);
   long from=DateTime.Parse(t.debut,null,System.Globalization.DateTimeStyles.RoundtripKind).AddSeconds(-10).Ticks;
   var start=Load(Start(id));var index=Load(Index);var now=Scan();var list=new List<Change>();
   foreach(var v in now){var a=Find(start,v.Key);var b=Find(index,v.Key);if(Equal(a,v.Value))v.Value.copie=a.copie;else if(Equal(b,v.Value))v.Value.copie=b.copie;}
   var touched=now.Where(v=>!Equal(Find(start,v.Key),v.Value)).ToArray();
   Quiet(()=>{
    Fill(touched.Where(v=>Find(start,v.Key)!=null),Total-Base,()=>false);
    Fill(touched.Where(v=>IsImage(v.Key)).OrderByDescending(v=>v.Value.date).Take(24),Total-Base,()=>false);
    Fill(touched.Where(v=>v.Value.taille<=1<<20),Total-Base,stop);
   });
   foreach(var v in touched){
    var a=Find(start,v.Key);if(a!=null&&a.copie!=""&&a.copie==v.Value.copie)continue;
    var c=new Change{fichier=v.Key,genre=a==null?"cree":"modifie",apres=v.Value.copie,taille=v.Value.taille,date=v.Value.date};
    if(a!=null){c.avant=a.copie;c.tailleAvant=a.taille;c.dateAvant=a.date;}
    else{c.ancien=File.GetCreationTimeUtc(Full(v.Key)).Ticks<from;if(IsImage(v.Key))c.precedent=Earlier(v.Key,start);}
    list.Add(c);
   }
   foreach(var v in start.Where(v=>!now.ContainsKey(v.Key)&&(!Path.IsPathRooted(v.Key)||extra.Any(d=>Relocation.Inside(v.Key,d)))))list.Add(new Change{fichier=v.Key,genre="supprime",avant=v.Value.copie,tailleAvant=v.Value.taille,dateAvant=v.Value.date});
   t.fin=DateTime.UtcNow.ToString("o");if(title!="")t.titre=title;if(session!="")t.session=session;
   t.tard=late;t.partage|=shared||List().Any(o=>o.id!=id&&o.origine==""&&(o.fin==""||String.CompareOrdinal(o.fin,t.debut)>0));
   t.trop=list.Count>Most;t.changements=list.OrderByDescending(c=>IsImage(c.fichier)).ThenBy(c=>c.fichier,Same).Take(Most).ToList();
   Record(Index,now);File.Delete(Start(id));
   // A question or a reading leaves nothing to take back.
   if(list.Count==0)File.Delete(Sheet(id));else Write(t);
   Purge();return t;
  });
 }
 // The image that a new one most likely replaces: nearly the same name, or else the latest one of its folder.
 static string Earlier(string name,Dictionary<string,Vu> start){
  string dir=Path.GetDirectoryName(name);Func<string,string> stem=f=>Regex.Replace(Path.GetFileNameWithoutExtension(f).ToLowerInvariant(),@"[\d_\-. ()]+|v(?=\d)","");
  var near=start.Where(v=>IsImage(v.Key)&&Same.Equals(Path.GetDirectoryName(v.Key),dir)).OrderByDescending(v=>v.Value.date).ToArray();
  return near.Where(v=>stem(v.Key)==stem(name)).Concat(near).Select(v=>v.Key).FirstOrDefault()??"";
 }
 public void Decide(string id,string decision,string comment){Turn(stop=>{var t=Read(id);t.decision=decision;t.commentaire=comment;Write(t);return true;});}

 // ---- Taking a task back
 // pret: as the task left it. change: touched since. ancien: see above. copie: no earlier copy. fait: already as it was.
 public string State(Change c){
  var f=new FileInfo(Full(c.fichier));bool there=f.Exists;
  Func<long,long,bool> has=(n,d)=>there&&f.Length==n&&f.LastWriteTimeUtc.Ticks==d;
  if(c.genre=="cree")return !there?"fait":!has(c.taille,c.date)?"change":c.ancien?"ancien":"pret";
  if(has(c.tailleAvant,c.dateAvant))return "fait";
  if(c.avant==""||!File.Exists(Blob(c.avant)))return "copie";
  return c.genre=="supprime"?there?"change":"pret":has(c.taille,c.date)?"pret":"change";
 }
 string Target(string name){
  string full=Path.GetFullPath(Full(name));
  string top=(Path.IsPathRooted(name)?extra:new[]{root}).FirstOrDefault(d=>Relocation.Inside(full,d));if(full.IndexOf(':',2)>=0||top==null)throw new IOException("Chemin hors projet : "+name);
  // The project itself may sit behind a junction, never a file inside it.
  for(string p=full;p.Length>top.Length;p=Path.GetDirectoryName(p))
   try{if((File.GetAttributes(p)&FileAttributes.ReparsePoint)!=0)throw new IOException("Lien refusé : "+p);}catch(FileNotFoundException){}catch(DirectoryNotFoundException){}
  return full;
 }
 class Step {public Change c;public string dest,tmp="",back="";public Vu now;public string copie="";public bool added;}
 // All the chosen files, or none. What is replaced or removed is copied first, as a task that can be taken back too.
 // names: null takes every file that is still as the task left it.
 public Travail Undo(string id,string[] names,string[] sure,Action<string,int,int> say=null){
  return Turn(stop=>{
   var t=Read(id);if(t.fin=="")throw new IOException("Cette tâche n’est pas terminée.");if(t.trop)throw new IOException("Trop de fichiers pour une annulation.");As(t);
   var wanted=new HashSet<string>(names??t.changements.Where(c=>State(c)=="pret").Select(c=>c.fichier).ToArray(),Same);var steps=new List<Step>();
   foreach(var c in t.changements.Where(c=>wanted.Contains(c.fichier))){
    string state=State(c);if(state=="fait")continue;
    if(state=="copie")throw new IOException("Pas de copie d’avant la tâche : "+c.fichier);
    if((state=="change"||state=="ancien")&&!sure.Contains(c.fichier,Same))throw new IOException((state=="ancien"?"Peut-être antérieur à la tâche : ":"Modifié depuis la tâche : ")+c.fichier+". Relis la liste avant de recommencer.");
    var s=new Step{c=c,dest=Target(c.fichier)};if(Directory.Exists(s.dest))throw new IOException("Un dossier porte maintenant ce nom : "+c.fichier);
    var f=new FileInfo(s.dest);if(f.Exists)s.now=new Vu{taille=f.Length,date=f.LastWriteTimeUtc.Ticks};steps.Add(s);
   }
   if(steps.Count==0)throw new IOException("Rien à remettre : ces fichiers sont déjà dans leur état d’avant.");
   long room=steps.Sum(s=>s.now==null?0:s.now.taille);if(Free(store)<room+(Giga>>2))throw new IOException("Espace libre insuffisant sur "+Path.GetPathRoot(store)+" pour la copie de sécurité.");
   foreach(var g in steps.Where(s=>s.c.genre!="cree").GroupBy(s=>Path.GetPathRoot(s.dest)))if(Free(g.Key)<g.Sum(s=>s.c.tailleAvant)+(Giga>>4))throw new IOException("Espace libre insuffisant sur "+g.Key);
   int n=0;
   foreach(var s in steps.Where(s=>s.now!=null)){
    if(say!=null)say("Copie de sécurité",++n,steps.Count);
    s.copie=Copy(s.dest,s.now);if(s.copie==""||Digest(Blob(s.copie))!=s.copie)throw new IOException("Impossible de copier "+s.c.fichier+". Il est peut-être ouvert dans un autre logiciel. Rien n’a changé.");
   }
   var undo=new Travail{id=NewId(),origine=id,agent=t.agent,session=t.session,cle=t.cle,titre=(t.origine==""?"Annulation · "+t.titre:"Remise en place · "+Regex.Replace(t.titre,"^(Annulation|Remise en place) · ","")),debut=DateTime.UtcNow.ToString("o"),exclus=t.exclus,rapports=t.rapports,rendus=t.rendus};
   foreach(var s in steps){
    var c=new Change{fichier=s.c.fichier,genre=s.c.genre=="cree"?"supprime":s.now==null?"cree":"modifie"};
    if(s.now!=null){c.avant=s.copie;c.tailleAvant=s.now.taille;c.dateAvant=s.now.date;}
    if(s.c.genre!="cree"){c.apres=s.c.avant;c.taille=s.c.tailleAvant;c.date=s.c.dateAvant;}
    undo.changements.Add(c);
   }
   // Written first: if the PC stops in the middle, the safety copies are still named and everything can be taken back.
   undo.fin=DateTime.UtcNow.ToString("o");Write(undo);
   try{
    foreach(var s in steps.Where(s=>s.c.genre!="cree")){
     Directory.CreateDirectory(Path.GetDirectoryName(s.dest));string tmp=s.dest+"."+Guid.NewGuid().ToString("N")+".part";s.tmp=tmp;
     File.Copy(Blob(s.c.avant),tmp);if(Digest(tmp)!=s.c.avant)throw new IOException("Copie endommagée : "+s.c.fichier+". Rien n’a changé.");
     File.SetLastWriteTimeUtc(tmp,new DateTime(s.c.dateAvant,DateTimeKind.Utc));
    }
    n=0;
    foreach(var s in steps){
     if(say!=null)say("Remise en place",++n,steps.Count);
     var f=new FileInfo(s.dest);if(f.Exists!=(s.now!=null)||f.Exists&&(f.Length!=s.now.taille||f.LastWriteTimeUtc.Ticks!=s.now.date))throw new IOException("Modifié pendant l’annulation : "+s.c.fichier+".");
     string back=s.dest+"."+Guid.NewGuid().ToString("N")+".avant";
     if(s.now!=null&&s.tmp!=""){File.Replace(s.tmp,s.dest,back);s.back=back;File.SetLastWriteTimeUtc(s.dest,new DateTime(s.c.dateAvant,DateTimeKind.Utc));}
     else if(s.now!=null){File.Move(s.dest,back);s.back=back;}
     else{File.Move(s.tmp,s.dest);s.added=true;}
    }
   }catch(Exception e){
    foreach(var s in Enumerable.Reverse(steps))if(s.back!="")if(File.Exists(s.dest))File.Replace(s.back,s.dest,null);else File.Move(s.back,s.dest);else if(s.added)File.Delete(s.dest);
    foreach(var s in steps)if(s.tmp!=""&&File.Exists(s.tmp))File.Delete(s.tmp);
    File.Delete(Sheet(undo.id));
    if(e is UnauthorizedAccessException||e is IOException&&!(e.Message.EndsWith("Rien n’a changé.")||e.Message.StartsWith("Modifié")))throw new IOException("Un fichier est utilisé par un autre logiciel. Ferme-le, puis recommence. Rien n’a changé. ("+e.Message+")");
    throw;
   }
   foreach(var s in steps.Where(s=>s.back!=""))try{File.SetAttributes(s.back,FileAttributes.Normal);File.Delete(s.back);}catch(IOException){}catch(UnauthorizedAccessException){}
   t.annule=undo.id;Write(t);
   // Taking back an undo gives the first task its work again.
   if(t.origine!="")try{var first=Read(t.origine);first.annule="";Write(first);}catch(IOException){}
   return undo;
  });
 }
 // The copy of an image, or the image itself when it is still as the task left it.
 public string Picture(string id,string name,string side){
  var c=Read(id).changements.Find(v=>Same.Equals(v.fichier,name));if(c==null||!IsImage(name))return null;
  if(side=="avant"&&c.genre=="cree"){string p=c.precedent==""?null:Full(c.precedent);return p!=null&&IsImage(p)&&File.Exists(p)?p:null;}
  string hash=side=="avant"?c.avant:c.apres;
  if(hash!=""&&File.Exists(Blob(hash)))return Blob(hash);
  var f=new FileInfo(Full(name));return side!="avant"&&f.Exists&&f.Length==c.taille&&f.LastWriteTimeUtc.Ticks==c.date?f.FullName:null;
 }

 // ---- Room
 void Purge(){
  var all=List();string limitDay=DateTime.UtcNow.AddDays(-Days).ToString("o");
  // What an undo removed exists nowhere else: only time takes it away.
  var old=all.Where(t=>t.fin!=""&&String.CompareOrdinal(t.debut,limitDay)<0).Concat(all.Where(t=>t.fin!=""&&t.origine=="").Skip(Keep)).Distinct().ToList();
  foreach(var t in old)File.Delete(Sheet(t.id));
  var index=Load(Index);all=all.Except(old).ToList();
  // The copies made in advance have their own share: the largest and oldest are given up first.
  long ahead=index.Values.Where(v=>v.copie!="").Sum(v=>v.taille);
  if(!Complete&&ahead>Base){
   foreach(var v in index.Values.Where(v=>v.copie!="").OrderBy(v=>v.taille<=1<<20).ThenBy(v=>v.date)){if(ahead<=Base)break;ahead-=v.taille;v.copie="";}
   Record(Index,index);
  }
  Sweep(all,index);
  long used=Used(),limit=Complete?index.Values.Where(v=>v.copie!="").Sum(v=>v.taille)+History:Total;
  // The oldest tasks leave first, never the latest one.
  while(used>limit&&all.Count(t=>t.fin!=""&&t.origine=="")>1){var t=all.Last(v=>v.fin!=""&&v.origine=="");all.Remove(t);File.Delete(Sheet(t.id));Sweep(all,index);used=Used();}
 }
 // Removes the copies that nothing names any more. Only files of this store that carry the name of a copy.
 void Sweep(List<Travail> all,Dictionary<string,Vu> index){
  if(!Directory.Exists(objects))return;
  var used=new HashSet<string>(index.Values.Select(v=>v.copie).Concat(all.SelectMany(t=>t.changements).SelectMany(c=>new[]{c.avant,c.apres})));
  foreach(string f in Directory.GetFiles(store,"*.depart"))used.UnionWith(Load(f).Values.Select(v=>v.copie));
  foreach(string f in Directory.GetFiles(objects,"*",SearchOption.AllDirectories)){
   string n=Path.GetFileName(f);if(!(Hash64(n)?!used.Contains(n):n.EndsWith(".part")))continue;
   try{File.Delete(f);}catch(IOException){}catch(UnauthorizedAccessException){}
  }
 }
 public class Bilan {public bool complete;public int fichiers,couverts;public long taille,couverte,place,libre;}
 public Bilan Cover(){
  return Turn(stop=>{
   var index=Load(Index);var now=Scan();var b=new Bilan{complete=Complete,fichiers=now.Count,place=Used(),libre=Free(store)};
   foreach(var v in now){b.taille+=v.Value.taille;var i=Find(index,v.Key);if(Equal(i,v.Value)&&i.copie!=""){b.couverts++;b.couverte+=v.Value.taille;}}
   return b;
  });
 }
}
