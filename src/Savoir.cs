using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Globalization;
using System.Collections.Generic;
using System.Text.RegularExpressions;

// Words searched in the reports of every project. Only reads, keeps no index, sends nothing.
public static class Savoir {
 public class Trouve {public string projet,fichier,nom,date,titre,extrait;[System.Web.Script.Serialization.ScriptIgnore]public double note;}
 public class Reponse {public int fichiers;public List<Trouve> trouves=new List<Trouve>();}
 const int Gros=2000000;
 static readonly string[] vides="les des une aux par pour dans sur avec sans que qui quoi quel quelle quels quelles est etait ete sont ont avait avons pas plus son ses mon mes ton tes notre nos leur leurs cette ces cet comment pourquoi the and for".Split(' ');
 public static string Plat(string s){
  var b=new StringBuilder();foreach(char c in (s??"").Normalize(NormalizationForm.FormD))if(CharUnicodeInfo.GetUnicodeCategory(c)!=UnicodeCategory.NonSpacingMark)b.Append(c=='’'?'\'':Char.ToLowerInvariant(c));
  return b.ToString().Replace("œ","oe").Replace("æ","ae");
 }
 public static string[] Mots(string q){return Regex.Matches(Plat(q),@"[\p{L}\p{N}][\p{L}\p{N}._]*").Cast<Match>().Select(m=>m.Value.Trim('.','_')).Where(w=>(w.Length>2||Regex.IsMatch(w,@"\d"))&&!vides.Contains(w)).Select(w=>w.Length>4?Regex.Replace(w,"(s|x)$",""):w).Distinct().Take(10).ToArray();}
 // Name, folder of the project, folder of reports.
 public static List<KeyValuePair<string,string>> Dossiers(IEnumerable<string[]> projects){
  var list=new List<KeyValuePair<string,string>>();
  foreach(var p in projects)foreach(string d in new[]{p[2],String.IsNullOrEmpty(p[1])?"":Path.Combine(p[1],"Rapports")})
   if(!String.IsNullOrEmpty(d)&&Directory.Exists(d)&&!list.Any(v=>Relocation.Same(v.Value,d)))list.Add(new KeyValuePair<string,string>(p[0],Path.GetFullPath(d)));
  return list;
 }
 // The folders added by the user come after those of the projects. They are deeper and hold more than reports.
 const string Ajoute="Dossier ";
 public static List<KeyValuePair<string,string>> Tous(IEnumerable<string[]> projects){
  var list=Dossiers(projects);foreach(string d in Fiches.Lire().dossiers)if(Directory.Exists(d)&&!list.Any(v=>Relocation.Same(v.Value,d)))list.Add(new KeyValuePair<string,string>(Ajoute+Path.GetFileName(d),Path.GetFullPath(d)));return list;
 }
 // In an added folder, the place of the report says which project it speaks of.
 static string Lieu(KeyValuePair<string,string> d,FileInfo f){
  if(!d.Key.StartsWith(Ajoute))return d.Key;string s=f.DirectoryName.Length>d.Value.TrimEnd('\\').Length?f.DirectoryName.Substring(d.Value.TrimEnd('\\').Length+1):"";var parts=s.Split('\\').Where(x=>x!=""&&x.ToLowerInvariant()!="projets").Take(2).ToArray();
  return parts.Length==0?d.Key:String.Join(" · ",parts);
 }
 static readonly string[] hors={"_archive","archive","archives","sauvegardes","_sauvegardes","node_modules",".git"};
 static IEnumerable<FileInfo> Dans(KeyValuePair<string,string> d){return d.Key.StartsWith(Ajoute)?Fichiers(d.Value,6,true):Fichiers(d.Value,2);}
 static IEnumerable<FileInfo> Fichiers(string dir,int depth,bool added=false){
  FileInfo[] files;DirectoryInfo[] dirs;
  try{var d=new DirectoryInfo(dir);files=d.GetFiles();dirs=d.GetDirectories();}catch(IOException){yield break;}catch(UnauthorizedAccessException){yield break;}
  foreach(var f in files)if((!added||f.Extension.ToLowerInvariant()==".md")&&new[]{".md",".txt",".markdown"}.Contains(f.Extension.ToLowerInvariant())&&f.Length<Gros&&(f.Attributes&(FileAttributes.Hidden|FileAttributes.ReparsePoint))==0)yield return f;
  if(depth>0)foreach(var d in dirs)if(d.Name!=Fiches.Dossier&&!(added&&hors.Contains(d.Name.ToLowerInvariant()))&&(d.Attributes&(FileAttributes.Hidden|FileAttributes.ReparsePoint))==0)foreach(var f in Fichiers(d.FullName,depth-1,added))yield return f;
 }
 public static Reponse Chercher(List<KeyValuePair<string,string>> dossiers,string question,int most){
  var r=new Reponse();var words=Mots(question);if(words.Length==0)return r;
  // A word starts where it is written: "ombre" is not in "nombre".
  var all=words.Select(w=>new Regex(@"(?<![\p{L}\p{N}])"+Regex.Escape(w),RegexOptions.CultureInvariant)).ToArray();
  var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);var read=new List<Lu>();
  foreach(var d in dossiers)foreach(var f in Dans(d).Take(4000)){
   if(!seen.Add(f.FullName))continue;r.fichiers++;
   string text;try{text=File.ReadAllText(f.FullName,Encoding.UTF8).Replace("\r","");}catch(IOException){continue;}catch(UnauthorizedAccessException){continue;}
   string flat=Plat(text);var hit=all.Select(w=>w.IsMatch(flat)).ToArray();if(hit.Any(v=>v))read.Add(new Lu{projet=Lieu(d,f),f=f,text=text,hit=hit});
  }
  // A rare word says more than a common one.
  var poids=words.Select((w,i)=>{int n=read.Count(v=>v.hit[i]);return n==0?0:Math.Log(1+(double)r.fichiers/n);}).ToArray();double whole=poids.Sum();
  Func<string,double> weigh=s=>{double n=0;for(int i=0;i<all.Length;i++)if(all[i].IsMatch(s))n+=poids[i];return n;};
  foreach(var v in read){
   double doc=poids.Where((p,i)=>v.hit[i]).Sum();if(doc<whole*.6||v.hit.Count(h=>h)<Math.Ceiling(words.Length*.5))continue;
   Trouve best=null;string title="";
   foreach(string raw in Regex.Split(v.text,@"\n(?=[ \t]*(?:\n|#|[-*] |\|))")){
    string part=raw.Trim();if(part=="")continue;
    if(part.StartsWith("#"))title=part.Split('\n')[0].TrimStart('#',' ');
    double n=weigh(Plat(part)),with=part.StartsWith("#")?n:weigh(Plat(title+" "+part));if(n==0)continue;
    double note=(n+with)/(2*whole)*100-Math.Min(6,part.Length/400.0)-(part.StartsWith("#")&&!part.Contains("\n")?15:0);
    if(best==null||note>best.note)best=new Trouve{titre=title,extrait=part,note=note};
   }
   if(best==null)continue;
   best.projet=v.projet;best.fichier=v.f.FullName;best.nom=v.f.Name;best.date=v.f.LastWriteTime.ToString("dd/MM/yyyy");
   best.note+=doc/whole*20-Math.Min(5,(DateTime.UtcNow-v.f.LastWriteTimeUtc).TotalDays/60);
   best.extrait=Secrets.Clean(Couper(best.extrait,all));best.titre=Secrets.Clean(best.titre.Replace("**",""));r.trouves.Add(best);
  }
  r.trouves=r.trouves.OrderByDescending(x=>x.note).Take(most).ToList();return r;
 }
 // Every passage on a subject, the most recent first, for the agent that sorts them. « path tracing » also finds « path tracer » and « r.PathTracing ».
 public static List<Trouve> Passages(List<KeyValuePair<string,string>> dossiers,string sujet){
  var words=Mots(sujet).Select(w=>w.Length>5?Regex.Replace(w,"(ing|er)$",""):w).ToArray();var list=new List<KeyValuePair<DateTime,Trouve>>();if(words.Length==0)return new List<Trouve>();
  var all=words.Select(w=>new Regex(@"(?<![\p{L}\p{N}])"+Regex.Escape(w),RegexOptions.CultureInvariant)).ToArray();string joined=String.Concat(words);int need=(int)Math.Ceiling(words.Length*.6);
  Func<string,bool> about=s=>words.Length>1&&s.Contains(joined)||all.Count(w=>w.IsMatch(s))>=need;
  var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);var said=new HashSet<string>();
  foreach(var d in dossiers)foreach(var f in Dans(d).Take(4000)){
   if(!seen.Add(f.FullName))continue;string text;try{text=File.ReadAllText(f.FullName,Encoding.UTF8).Replace("\r","");}catch(IOException){continue;}catch(UnauthorizedAccessException){continue;}
   if(!about(Plat(text)))continue;string title="";
   foreach(string raw in Regex.Split(text,@"\n(?=[ \t]*(?:\n|#|[-*] |\|))")){
    string part=raw.Trim();if(part=="")continue;bool head=part.StartsWith("#");if(head)title=part.Split('\n')[0].TrimStart('#',' ');
    if(head)part=part.Contains("\n")?part.Substring(part.IndexOf('\n')).Trim():"";
    // Under a heading on the subject, every line counts, except the rows of a wide table: these are measures, not settings.
    if(part==""||part[0]=='|'&&part.Count(x=>x=='|')>5&&!about(Plat(part))||Regex.IsMatch(part,@"^[|\s:-]+$")||!about(Plat(part))&&!about(Plat(title)))continue;
    string clean=Secrets.Clean(part.Length>Fiches.Passage?Couper(part,all):Regex.Replace(part,@"[ \t]+"," "));if(!said.Add(Regex.Replace(Plat(clean),@"\W+"," ")))continue;
    list.Add(new KeyValuePair<DateTime,Trouve>(f.LastWriteTimeUtc,new Trouve{projet=Lieu(d,f),fichier=f.FullName,nom=f.Name,date=f.LastWriteTime.ToString("dd/MM/yyyy"),titre=Secrets.Clean(title.Replace("**","")),extrait=clean}));
   }
  }
  return list.OrderByDescending(v=>v.Key).Select(v=>v.Value).ToList();
 }
 class Lu {public string projet,text;public FileInfo f;public bool[] hit;}
 // Around the first word found.
 static string Couper(string part,Regex[] words){
  part=Regex.Replace(part.Replace("**",""),@"[ \t]+"," ").Trim();if(part.Length<=420)return part;
  string flat=Plat(part);int at=words.Select(w=>w.Match(flat)).Where(m=>m.Success).Select(m=>m.Index).DefaultIfEmpty(0).Min();int from=Math.Max(0,Math.Min(at-120,part.Length-420));
  return (from>0?"…":"")+part.Substring(from,Math.Min(420,part.Length-from)).Trim()+"…";
 }
 // Only a report of these folders is ever opened.
 public static string Lire(List<KeyValuePair<string,string>> dossiers,string file){
  string full=Path.GetFullPath(file??"");if(!dossiers.Any(d=>Relocation.Inside(full,d.Value))||!File.Exists(full)||new FileInfo(full).Length>=Gros||(File.GetAttributes(full)&FileAttributes.ReparsePoint)!=0||!new[]{".md",".txt",".markdown"}.Contains(Path.GetExtension(full).ToLowerInvariant()))throw new IOException("Rapport introuvable.");
  string text=File.ReadAllText(full,Encoding.UTF8);return Secrets.Clean(text.Length>300000?text.Substring(0,300000)+"\n… aperçu tronqué":text);
 }
}
