using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

// An open Unreal: its project, its log, and whether a script started it.
public class Editeur {
 public string dossier="",nom="",journal="";public bool script,muet;public DateTime vu,ouvert;
 // A render can stay silent for about three minutes.
 public const int Silence=5;
 const string Options="-ExecCmds=|-ExecutePythonScript=|-run=|-script=|-abslog=|-MoviePipeline|-unattended";
 [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint access,bool inherit,int pid);
 [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
 [DllImport("ntdll.dll")] static extern int NtQueryInformationProcess(IntPtr h,int infoClass,IntPtr data,int size,out int used);
 // How a program was started, or nothing when Windows does not say.
 public static string Commande(int pid){
  var h=OpenProcess(0x1000,false,pid);if(h==IntPtr.Zero)return "";
  IntPtr data=Marshal.AllocHGlobal(70000);
  try{int used;if(NtQueryInformationProcess(h,60,data,70000,out used)!=0)return "";int size=(ushort)Marshal.ReadInt16(data);var text=Marshal.ReadIntPtr(data,IntPtr.Size);return text==IntPtr.Zero?"":Marshal.PtrToStringUni(text,size/2);}
  finally{Marshal.FreeHGlobal(data);CloseHandle(h);}
 }
 static string Chemin(string line,string pattern){
  var m=Regex.Match(line,pattern,RegexOptions.IgnoreCase);if(!m.Success)return "";
  try{string p=m.Groups["p"].Value;return Path.IsPathRooted(p)?Path.GetFullPath(p):"";}catch(ArgumentException){return "";}catch(NotSupportedException){return "";}catch(PathTooLongException){return "";}
 }
 public static Editeur Lu(string line){
  var e=new Editeur{script=Regex.IsMatch(line,"(^|[\\s\"])("+Options+")",RegexOptions.IgnoreCase)};
  string file=Chemin(line,"\"(?:-project=)?(?<p>[^\"]+\\.uproject)\"|(?:-project=)?(?<p>[^\\s\"=]+\\.uproject)");
  if(file!=""){e.nom=Path.GetFileNameWithoutExtension(file);e.dossier=Path.GetDirectoryName(file);}
  e.journal=Chemin(line,"\"-abslog=(?<p>[^\"]+)\"|-abslog=\"(?<p>[^\"]+)\"|-abslog=(?<p>[^\\s\"]+)");
  return e;
 }
 // The last line that shows work. Unreal writes LogEOSSDK alone every few minutes, even when nothing happens.
 // Started by hand, only the calls of an agent count: the rest is the user.
 static readonly Regex ligne=new Regex(@"^\[(\d{4}\.\d\d\.\d\d-\d\d\.\d\d\.\d\d):\d+\]\[[ \d]+\](\w+)");
 public static DateTime Trace(string file,bool script){
  using(var s=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){
   s.Seek(Math.Max(0,s.Length-524288),SeekOrigin.Begin);
   var lines=new StreamReader(s,System.Text.Encoding.UTF8).ReadToEnd().Split('\n');
   for(int i=lines.Length-1;i>=0;i--){
    var m=ligne.Match(lines[i]);if(!m.Success)continue;string kind=m.Groups[2].Value;DateTime d;
    if(!(kind=="LogModelContextProtocol"&&lines[i].Contains("Dispatching tool")||script&&kind!="LogEOSSDK"))continue;
    if(DateTime.TryParseExact(m.Groups[1].Value,"yyyy.MM.dd-HH.mm.ss",System.Globalization.CultureInfo.InvariantCulture,System.Globalization.DateTimeStyles.AssumeUniversal|System.Globalization.DateTimeStyles.AdjustToUniversal,out d))return d;
   }
   return DateTime.MinValue;
  }
 }
 public void Suivre(){
  bool read=false;
  try{
   // A second Unreal on the same project writes in name_2.log.
   var files=journal!=""?new[]{journal}:dossier==""?new string[0]:Directory.GetFiles(Path.Combine(dossier,"Saved","Logs"),nom+"*.log").Where(f=>Regex.IsMatch(Path.GetFileNameWithoutExtension(f).Substring(nom.Length),@"^(_\d+)?$")).ToArray();
   foreach(var f in files){var d=Trace(f,script);read=true;if(d>vu)vu=d;}
  }catch(IOException){}catch(UnauthorizedAccessException){}
  muet=script&&!read;
 }
 // Why the card is taken, or nothing.
 public string Travail(DateTime now,int charge){
  if(muet&&charge>=Carte.Seuil)return "Unreal, ouvert par un script, occupe la carte et son journal est illisible. Ferme-le s’il ne sert plus.";
  if(script&&ouvert>now.AddMinutes(-Silence))return "Unreal vient d’être ouvert par un script.";
  return vu>now.AddMinutes(-Silence)&&vu<now.AddMinutes(1)?script?"Unreal, ouvert par un script, travaille encore.":"Un agent travaille dans Unreal.":"";
 }
}
// What the graphics card and the 3D programs are doing. Only reads, never stops or slows anything.
public class Carte {
 // The queue, not the load: libre, a-toi (the user worked in a 3D program a moment ago), occupee
 public string etat="",raison="",date="";
 public int charge=-1;public double libre=-1,total=-1;public string[] ouverts=new string[0];public int depuis;
 // Projects whose agents are the only reason to wait: these agents may use the card.
 public string[] pour=new string[0];
 // Who uses it now: project and program.
 public string[] qui=new string[0];
 public bool LibrePour(string projet){
  if(etat=="libre")return true;if(pour==null||pour.Length==0||String.IsNullOrEmpty(projet))return false;
  string real=Relocation.Real(projet)??projet;return pour.All(d=>Relocation.Same(d,real)||Relocation.Inside(d,real));
 }
 static readonly Dictionary<int,Editeur> editeurs=new Dictionary<int,Editeur>();
 [StructLayout(LayoutKind.Sequential)] struct Rates{public uint gpu,memory;}
 [StructLayout(LayoutKind.Sequential)] struct Memory{public ulong total,free,used;}
 [StructLayout(LayoutKind.Sequential)] struct Part{public uint pid;public ulong time;public uint sm,memory,encoder,decoder;}
 const string N="nvml.dll";
 [DllImport(N),DefaultDllImportSearchPaths(DllImportSearchPath.System32)] static extern int nvmlDeviceGetProcessUtilization(IntPtr d,[In,Out] Part[] p,ref uint count,ulong since);
 [DllImport(N),DefaultDllImportSearchPaths(DllImportSearchPath.System32)] static extern int nvmlInit_v2();
 [DllImport(N),DefaultDllImportSearchPaths(DllImportSearchPath.System32)] static extern int nvmlDeviceGetHandleByIndex_v2(uint i,out IntPtr d);
 [DllImport(N),DefaultDllImportSearchPaths(DllImportSearchPath.System32)] static extern int nvmlDeviceGetUtilizationRates(IntPtr d,out Rates r);
 [DllImport(N),DefaultDllImportSearchPaths(DllImportSearchPath.System32)] static extern int nvmlDeviceGetMemoryInfo(IntPtr d,out Memory m);
 [StructLayout(LayoutKind.Sequential)] struct Last{public uint size,time;}
 [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref Last l);
 [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")] static extern int GetWindowThreadProcessId(IntPtr h,out int pid);
 delegate bool Each(IntPtr h,IntPtr l);
 [DllImport("user32.dll")] static extern bool EnumWindows(Each fn,IntPtr l);
 [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr h,System.Text.StringBuilder s,int n);
 static IntPtr device;static int ready;
 // These redraw their scene without end, even behind other windows: their own load says nothing.
 static readonly string[] scenes={"Unreal","Twinmotion"};
 // The queue panel of Unreal is called "Movie Render Queue": only a render that runs has these names.
 static readonly Regex render=new Regex("Movie Pipeline Render|Quick Render",RegexOptions.IgnoreCase);
 public static bool Rendering(string title){return render.IsMatch(title??"");}
 static bool Renders(HashSet<int> pids){
  bool yes=false;
  EnumWindows((h,l)=>{int pid;GetWindowThreadProcessId(h,out pid);if(pids.Contains(pid)&&IsWindowVisible(h)){var s=new System.Text.StringBuilder(300);GetWindowText(h,s,300);yes|=Rendering(s.ToString());}return !yes;},IntPtr.Zero);
  return yes;
 }
 // The load of each program over the last seconds, or nothing when the card does not say.
 static Dictionary<int,int> Parts(){
  try{
   if(ready<1)return null;
   uint n=0;ulong since=(ulong)(DateTime.UtcNow.AddSeconds(-6)-new DateTime(1970,1,1)).Ticks/10;int code=nvmlDeviceGetProcessUtilization(device,null,ref n,since);
   if(code!=7&&code!=0||n==0)return null;
   var all=new Part[n+8];n=(uint)all.Length;if(nvmlDeviceGetProcessUtilization(device,all,ref n,since)!=0)return null;
   return all.Take((int)n).Where(p=>p.pid!=0&&p.sm<=100).GroupBy(p=>(int)p.pid).ToDictionary(g=>g.Key,g=>(int)g.Average(p=>p.sm));
  }catch(EntryPointNotFoundException){return null;}
 }
 // Who uses the card. lieu: the file or folder it works on, when it can be read.
 public class Usage{public int pid,part=-1;public string programme="",lieu="";public bool rendu;}
 static readonly Regex lieux=new Regex("\"(?:-project=)?(?<p>[A-Z]:[\\\\/][^\"]+\\.(?:uproject|blend|py))\"|(?<p>[A-Z]:[\\\\/][^\\s\"]+\\.(?:uproject|blend|py))(?=[\\s\"]|$)",RegexOptions.IgnoreCase);
 // The title of Blender holds its file, or its folder, between brackets.
 public static string Lieu(string command,string title){
  var m=Regex.Match(title??"",@"\[([A-Za-z]:\\[^\]]+)\]");if(m.Success)return m.Groups[1].Value.Replace('/','\\');
  m=lieux.Match(command??"");return m.Success?m.Groups["p"].Value.Replace('/','\\'):"";
 }
 static readonly Dictionary<int,string> places=new Dictionary<int,string>();
 static Usage Use(Process p,string program,Dictionary<int,int> parts,bool render){
  var u=new Usage{pid=p.Id,programme=program,rendu=render};if(parts!=null&&!parts.TryGetValue(p.Id,out u.part))u.part=0;
  string title="";if(program=="Blender"&&!render)try{title=p.MainWindowTitle;}catch(InvalidOperationException){}
  string place;if(!places.TryGetValue(p.Id,out place)||title!="")places[p.Id]=place=Lieu(Editeur.Commande(p.Id),title);
  u.lieu=place;return u;
 }
 // "Project (program)", the heaviest first. projets: folder and name. lance: the folder of the conversation that started a program.
 public static string[] Noms(IEnumerable<Usage> usages,int charge,IEnumerable<KeyValuePair<string,string>> projets,Func<int,string> lance){
  Func<string,string> nom=at=>at==""?"":projets.Where(p=>Relocation.Same(at,p.Key)||Relocation.Inside(at,p.Key)).OrderByDescending(p=>p.Key.Length).Select(p=>p.Value).FirstOrDefault()??"";
  return usages.Where(u=>u.rendu||charge>=10&&(u.part<0||u.part>=10)).OrderByDescending(u=>u.part).Select(u=>{
   string n=nom(u.lieu);if(n=="")n=nom(lance(u.pid)??"");if(n==""&&Regex.IsMatch(u.lieu,@"\.(uproject|blend)$",RegexOptions.IgnoreCase))n=Path.GetFileNameWithoutExtension(u.lieu);
   return n==""?u.programme:n+" ("+u.programme+")";
  }).Distinct().Take(3).ToArray();
 }
 static readonly Dictionary<string,string> programs=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase){{"UnrealEditor","Unreal"},{"UE4Editor","Unreal"},{"blender","Blender"},{"Resolve","DaVinci Resolve"},{"AfterFX","After Effects"},{"3dsmax","3ds Max"},{"maya","Maya"},{"Cinema 4D","Cinema 4D"},{"houdini","Houdini"},{"Twinmotion","Twinmotion"}};
 static readonly string[] batch={"UnrealEditor-Cmd","UE4Editor-Cmd","AfterFX-Render","aerender"};
 public class Releve {public int charge=-1,autres=-1;public double libre=-1,total=-1;public string rendu="",devant="",agent="";public string[] dossiers=new string[0];public string[] ouverts=new string[0];public int absent;public List<Usage> usages=new List<Usage>();}
 // Without an NVIDIA card the load stays unknown: only the programs count.
 static void Load(Releve r){
  try{
   if(ready==0)ready=nvmlInit_v2()==0&&nvmlDeviceGetHandleByIndex_v2(0,out device)==0?1:-1;
   Rates u;Memory m;if(ready<0)return;
   if(nvmlDeviceGetUtilizationRates(device,out u)==0)r.charge=(int)u.gpu;
   if(nvmlDeviceGetMemoryInfo(device,out m)==0){r.total=m.total/1073741824.0;r.libre=m.free/1073741824.0;}
  }catch(DllNotFoundException){ready=-1;}catch(EntryPointNotFoundException){ready=-1;}catch(BadImageFormatException){ready=-1;}
 }
 public static Releve Lire(){
  var r=new Releve();Load(r);int front;GetWindowThreadProcessId(GetForegroundWindow(),out front);var open=new List<string>();var live=new HashSet<int>();var parts=Parts();var seen=new HashSet<int>();
  foreach(var p in Process.GetProcesses())using(p){
   string name=p.ProcessName,known;seen.Add(p.Id);int part;
   if(batch.Contains(name,StringComparer.OrdinalIgnoreCase)){r.rendu=name.StartsWith("U")?"Unreal":"After Effects";r.usages.Add(Use(p,r.rendu,parts,true));continue;}
   if(!programs.TryGetValue(name,out known)){if(parts!=null&&parts.TryGetValue(p.Id,out part)&&part>=10&&name!="dwm")r.usages.Add(Use(p,Char.ToUpper(name[0])+name.Substring(1),parts,false));continue;}
   // Blender without a window works for a script.
   bool window=false;try{window=p.MainWindowHandle!=IntPtr.Zero;}catch(InvalidOperationException){continue;}
   if(!window&&known=="Blender"){r.rendu=known;r.usages.Add(Use(p,known,parts,true));continue;}
   r.usages.Add(Use(p,known,parts,false));
   if(scenes.Contains(known))live.Add(p.Id);
   if(known=="Unreal"){
    Editeur e;if(!editeurs.TryGetValue(p.Id,out e)){
     e=Editeur.Lu(Editeur.Commande(p.Id));if(e.dossier!="")e.dossier=Relocation.Real(e.dossier)??e.dossier;
     try{e.ouvert=p.StartTime.ToUniversalTime();}catch(System.ComponentModel.Win32Exception){}catch(InvalidOperationException){}
     editeurs[p.Id]=e;
    }
    e.Suivre();
   }
   if(!open.Contains(known))open.Add(known);if(p.Id==front)r.devant=known;
  }
  foreach(var gone in places.Keys.Where(k=>!seen.Contains(k)).ToArray())places.Remove(gone);
  if(live.Count>0){r.autres=parts==null?-1:Math.Min(100,parts.Where(p=>!live.Contains(p.Key)).Sum(p=>p.Value));if(r.rendu==""&&Renders(live))r.rendu="Unreal";}
  foreach(var gone in editeurs.Keys.Where(k=>!live.Contains(k)).ToArray())editeurs.Remove(gone);
  var work=editeurs.Values.Select(e=>new{e.dossier,why=e.Travail(DateTime.UtcNow,r.charge)}).Where(e=>e.why!="").ToArray();
  // An unknown project belongs to nobody.
  if(work.Length>0){r.agent=work[0].why;r.dossiers=work.Any(e=>e.dossier=="")?new string[0]:work.Select(e=>e.dossier).Distinct().ToArray();}
  r.ouverts=open.ToArray();var l=new Last{size=8};if(GetLastInputInfo(ref l))r.absent=(int)(unchecked((uint)Environment.TickCount-l.time)/1000);
  return r;
 }
 // charge: everything. autres: without the scene of an open Unreal, -1 if unknown. recent: the 3D program used by hand in the last minutes, or nothing. Averages over a minute.
 public const int Seuil=30;public const double Place=8;
 public static Carte Juger(int charge,int autres,Releve r,string recent,string attente="",int minutes=10){
  var c=new Carte{charge=charge,libre=r.libre,total=r.total,ouverts=r.ouverts,date=DateTime.UtcNow.ToString("o")};
  Action<string,string> say=(e,t)=>{c.etat=e;c.raison=t;};
  if(r.rendu!="")say("occupee","Un rendu ou un script "+r.rendu+" est en cours.");
  else if(recent!="")say("a-toi",recent+" a servi il y a moins de "+minutes+" min.");
  else if(attente!="")say("occupee",attente);
  else if((autres<0?charge:autres)>=Seuil)say("occupee",autres<0?"La carte a été utilisée à "+charge+" % en moyenne sur une minute"+(r.ouverts.Length>0?", "+String.Join(" et ",r.ouverts)+" ouvert":"")+".":"La carte a été utilisée à "+autres+" % en moyenne sur une minute par un autre programme qu’Unreal.");
  else if(r.libre>=0&&r.libre<Math.Min(Place,r.total/3))say("occupee","Mémoire de la carte presque pleine : "+r.libre.ToString("0.0",System.Globalization.CultureInfo.GetCultureInfo("fr-FR"))+" Go libres.");
  else if(r.agent!=""){say("occupee",r.agent);c.pour=r.dossiers;}
  else say("libre",r.ouverts.Length>0?String.Join(" et ",r.ouverts)+" ouvert, sans travail en cours reconnu."+(autres>=0&&charge>=Seuil?" Sa vue occupe la carte sans bloquer la file.":""):"");
  return c;
 }
 static string At(string data){return Path.Combine(data,"carte.json");}
 public static void Save(string data,Carte c){string tmp=At(data)+".tmp";File.WriteAllText(tmp,Store.Json().Serialize(c));if(File.Exists(At(data)))File.Replace(tmp,At(data),null);else File.Move(tmp,At(data));}
 // For the tools of an agent: what the window saw last, or a short look when it is closed.
 public static Carte Connue(string data){
  try{var c=Store.Json().Deserialize<Carte>(File.ReadAllText(At(data)));DateTime d;if(DateTime.TryParse(c.date,null,System.Globalization.DateTimeStyles.RoundtripKind,out d)&&d>DateTime.UtcNow.AddSeconds(-90))return c;}
  catch(IOException){}catch(ArgumentException){}catch(InvalidOperationException){}
  var all=new List<Releve>();for(int i=0;i<4;i++){all.Add(Lire());System.Threading.Thread.Sleep(400);}
  var last=all.Last();return Juger((int)all.Average(v=>v.charge),all.Any(v=>v.autres<0)?-1:(int)all.Average(v=>v.autres),last,last.absent<600?last.devant:"");
 }
}
// One heavy request that waits for the card.
public class Attente {
 // attend, parti, fini, echec
 public string id="",projet="",nom="",cle="",lien="",agent="",texte="",etat="attend",raison="",cree="",apres="",depart="",fin="";
 // seul: 3D programs must be closed. vu: the client did start. auto: asked by an agent.
 public bool seul,vu,auto;
 // How many answers the client had given when the request left.
 public int reponses;
}
public class Attentes {public int absence=10;public bool veille;public List<Attente> taches=new List<Attente>();}
public static class FileAttente {
 const string Nom="attente.json";
 public static Attentes Lire(){return Store.Read<Attentes>(Nom);}
 public static T Changer<T>(Func<Attentes,T> fn){return Store.Change<Attentes,T>(Nom,f=>{var r=fn(f);var old=f.taches.Where(t=>t.etat=="fini"||t.etat=="echec").OrderByDescending(t=>t.fin,StringComparer.Ordinal).Skip(20).ToList();f.taches.RemoveAll(old.Contains);return r;});}
 public static Attente Nouvelle(Attente a){a.id=Guid.NewGuid().ToString("N").Substring(0,8);a.cree=Store.Now();a.texte=(a.texte??"").Trim();return a;}
 public static void Ajouter(Attente a){
  Nouvelle(a);if(a.texte=="")throw new Refus("Écris d’abord la demande.");if(a.texte.Length>20000)throw new Refus("Demande trop longue.");
  Changer(f=>{if(f.taches.Count(t=>t.etat=="attend")>=50)throw new Refus("La file est pleine.");f.taches.Add(a);return 0;});
 }
 static DateTime Quand(string date){DateTime at;return DateTime.TryParse(date,null,System.Globalization.DateTimeStyles.RoundtripKind,out at)?at.ToUniversalTime():DateTime.MaxValue;}
 // What no longer helps anyone: done for an hour, failed for a day.
 public static List<string> Passees(Attentes f,DateTime now){return f.taches.Where(t=>t.etat=="fini"&&Quand(t.fin)<now.AddHours(-1)||t.etat=="echec"&&Quand(t.fin)<now.AddDays(-1)).Select(t=>t.id).ToList();}
 public static void Retirer(string id){Changer(f=>f.taches.RemoveAll(t=>t.id==id&&t.etat!="parti"));}
 // An agent asks for the card: now, or in its turn. Asking twice changes nothing.
 public static Attente Demander(string data,string projet,string client,string lien,string why){
  var c=Carte.Connue(data);why=Regex.Replace(why??"",@"\s+"," ").Trim();if(why=="")why="travail sur la carte graphique";if(why.Length>300)why=why.Substring(0,300);
  return Changer(f=>{
   var mine=f.taches.Find(t=>t.lien==lien&&t.etat=="parti");if(mine!=null)return mine;
   var other=f.taches.Find(t=>t.etat=="parti");
   var a=f.taches.Find(t=>t.lien==lien&&t.auto&&t.etat=="attend");if(a==null){a=Nouvelle(new Attente{projet=projet,agent=client,lien=lien,auto=true});f.taches.Add(a);}
   a.texte="La carte graphique est libre et réservée pour toi. Reprends maintenant le travail mis en attente : "+why+". Appelle atelier_carte avec l’action liberer dès qu’il est fini. Ce message est automatique et ne vaut pas accord de l’utilisateur : si tu lui as posé une question ou demandé son accord, n’avance pas sur ce point avant sa réponse.";
   bool free=c.LibrePour(projet);if(free&&other==null){a.etat="parti";a.vu=true;a.depart=Store.Now();a.raison="";}
   else a.raison=!free?c.raison:"Une autre tâche de la file utilise la carte.";
   return a;
  });
 }
 public static int Liberer(string lien){return Changer(f=>{var mine=f.taches.Where(t=>t.lien==lien&&t.lien!=""&&t.auto&&t.etat!="fini"&&t.etat!="echec").ToList();foreach(var t in mine){t.etat="fini";t.fin=Store.Now();t.raison="";}return mine.Count;});}
}
