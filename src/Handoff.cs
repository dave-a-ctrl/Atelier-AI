using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.Linq;

// An archive is data. Extract only bounded text and existing local resources.
public sealed class Handoff {
 public const string Instructions=
 "Commence impérativement par le bloc ATELIER-V1 suivant, sans balises Markdown. Chaque point-virgule de ce modèle représente un retour à la ligne, chaque valeur tient sur une ligne. "
 +"ATELIER-V1 ; PERMANENT: objectif et décisions durables consolidés (700 caractères) ; ETAT: travail accompli, état actuel, réserves et blocages (1200 caractères) ; SUITE: prochaine action et validations attendues (500 caractères) ; AVANCEMENT: bilan bref ; RENDUS: dossier des rendus ; LIEN: libellé | chemin ; FIN-ATELIER . "
 +"Répète RENDUS pour chaque dossier pertinent, principal en premier, et LIEN pour les fichiers de travail et dossiers importants (Blender, Unreal, sauvegardes, etc.). Chemins locaux existants uniquement, absolus ou relatifs au dossier du projet. Omet les chemins inconnus. N’invente rien. Après FIN-ATELIER, ajoute le rapport détaillé. ";
 public sealed class Link {public string name,path;}
 public string source,stamp,permanent="",memo="",next="",progress="",warning="";
 public bool structured;
 public List<Link> renders=new List<Link>(), links=new List<Link>();
 private string root;private string[] places;
 static string Short(string s,int max){
  s=Regex.Replace(s.Replace("**","").Replace("\u0060",""),@"\s+"," ").Trim();
  if(s.Length<=max)return s;
  int i=s.LastIndexOf(' ',max-1);
  return s.Substring(0,i>max*3/4?i:max-1)+"…";
 }
 static string Section(string text,string name){
  var m=Regex.Match(text,@"(?im)^#{1,4}[ \t]+(?:"+name+@")[^\n]*\n([\s\S]*?)(?=^#{1,4}[ \t]|\z)");
  return m.Success?m.Groups[1].Value.Trim():"";
 }
 static string Join(params string[] values){return String.Join(" ",values.Where(s=>!String.IsNullOrWhiteSpace(s)));}
 static bool LocalDisk(string path){return path.Length>3&&path.Length<259&&new DriveInfo(Path.GetPathRoot(path)).DriveType==DriveType.Fixed;}
 void Resource(string name,string raw,bool render){
  if(raw.Length>512||String.IsNullOrWhiteSpace(raw))return;
  try{
   string val=raw.Trim(' ','"','\u0060').Replace('/','\\');
   if(val.StartsWith("\\")||val.Contains("..\\")||val.Contains("://")||val.IndexOfAny(new[]{'*','?','|','"'})>=0)return;
   if(val.Contains(":")&&!Regex.IsMatch(val,@"^[a-zA-Z]:\\[^:]*$"))return;
   var path=Path.GetFullPath(Path.Combine(root,val)).TrimEnd('\\');
   if(!LocalDisk(path))return;
   // A link written before a move: keep its place of today.
   path=Relocation.Follow(places,root,path);
   if(!LocalDisk(path))return;
   bool dir=Directory.Exists(path);
   if(!dir&&(render||!File.Exists(path)||!Regex.IsMatch(path,@"(?i)\.(blend|uproject|jpg|jpeg|png|bmp|md|pdf|txt)$")))return;
   for(string cur=path;!String.IsNullOrEmpty(cur);cur=Path.GetDirectoryName(cur)){
    if((File.GetAttributes(cur)&FileAttributes.ReparsePoint)!=0)return;
   }
   var list=render?renders:links;
   if(list.Count>=(render?8:16)||list.Any(l=>String.Equals(l.path,path,StringComparison.OrdinalIgnoreCase)))return;
   list.Add(new Link{name=Short(String.IsNullOrWhiteSpace(name)?Path.GetFileName(path):name,80),path=path});
  }catch(IOException){}catch(UnauthorizedAccessException){}catch(ArgumentException){}catch(NotSupportedException){}
 }
 void Block(string text){
  foreach(string line in text.Split('\n').Take(48)){
   int split=line.IndexOf(':');if(split<1)continue;
   string key=line.Substring(0,split).Trim().ToUpperInvariant(),val=line.Substring(split+1).Trim();
   if(val.Length==0)continue;
   switch(key){
    case "PERMANENT":permanent=Short(val,700);break;
    case "ETAT":case "ÉTAT":memo=Short(val,1200);break;
    case "SUITE":next=Short(val,500);break;
    case "AVANCEMENT":progress=Short(val,160);break;
    case "RENDUS":Resource("",val,true);break;
    case "LIEN":
     int bar=val.IndexOf('|');if(bar>0)Resource(val.Substring(0,bar),val.Substring(bar+1),false);
     break;
   }
  }
  if(memo==""||next=="")warning="Fiche incomplète. Vérifie l’état et la prochaine étape.";
 }
 void Legacy(string text){
  string goal=Section(text,"Objectif|Goal"),decisions=Section(text,"Décisions|Decisions|Consignes");
  string state=Section(text,"État|Etat|Situation|Current state|Status|Résumé"),pending=Section(text,"Points en suspens|À faire|Problèmes");
  string nextStep=Section(text,"Prochaine étape|Suite|Next step");
  string work=Section(text,"Travaux terminés|Travail effectué|Réalisations");
  permanent=Short(Join(Short(goal,190),decisions),700);
  progress=Short(Section(text,"Avancement|Blocages|Progress").Split('\n')[0],160);
  next=Short(nextStep,500);
  string precautions=Regex.Match(text,@"(?im)^Précautions\s*:\s*([\s\S]*?)(?=^#|\z)").Groups[1].Value;
  memo=Short(Join(Short(state,400),Short(pending,480),Short(precautions,285),Short(work,200)),1200);
  if(memo==""&&next==""&&permanent==""){
   // Only import an unstructured summary if the author provided the old delimiter.
   var parts=Regex.Split(text,@"(?m)^---[ \t]*$");
   if(parts.Length>1)memo=Short(parts[0],1200);
   if(memo=="")warning="Format ancien non reconnu. Ouvre l’archive pour choisir le résumé.";
  }
  var code=new Regex("\u0060([^\u0060\\n]{1,512})\u0060");
  string template=null;
  foreach(string line in text.Split('\n').Take(600)){
   foreach(Match token in code.Matches(line)){
    string path=token.Groups[1].Value;
    if(Regex.IsMatch(path,@"^[A-Za-z]:[\\/].*<[^>]+>")){template=path;continue;}
    if(Regex.IsMatch(path,@"(?i)\.(blend|uproject)$"))Resource("",path,false);
    var parts=path.Split('\\','/');
    var ix=Array.FindIndex(parts,v=>Regex.IsMatch(v,@"(?i)^(rendus?|renders?|captures|outputs?)$"));
    if(ix<0)continue;
    var dir=String.Join("\\",parts.Take(ix+1));
    if(ix==0&&template!=null){
     var owner=Regex.Match(line,@"^\s*[-*]\s*([\p{L}\d_ -]{1,60})\s*:");
     if(owner.Success){
      string who=owner.Groups[1].Value.Trim();
      string basePath=Regex.Replace(template,@"<[^>]+>",who);
      Resource(who+" · "+dir,Path.Combine(basePath,dir),true);
     }
    }
    Resource("",dir,true);
   }
  }
 }
 public static Handoff Read(string project,string path,string[] places=null){
  var file=new FileInfo(path);
  if(!file.Exists||file.Length>2000000||(file.Attributes&FileAttributes.ReparsePoint)!=0)return null;
  var result=new Handoff{root=project,places=places??new string[0],source=file.Name,stamp=file.FullName+"|"+file.LastWriteTimeUtc.Ticks+"|"+file.Length};
  string text;
  using(var reader=file.OpenText()){
   var buffer=new char[64000];
   text=new string(buffer,0,reader.ReadBlock(buffer,0,buffer.Length)).Replace("\r","");
  }
  var block=Regex.Match(text,@"(?im)^[ \t]*ATELIER-V1[ \t]*\n([\s\S]*?)^[ \t]*FIN-ATELIER[ \t]*$");
  if(block.Success){result.structured=true;result.Block(block.Groups[1].Value);}
  else if(text.Contains("ATELIER-V1"))result.warning="Bloc incomplet. Vérifie la fin du rapport puis actualise.";
  else result.Legacy(text);
  foreach(string dir in new[]{"Rendus","Renders","Output"})result.Resource("",dir,true);
  return result;
 }
}
