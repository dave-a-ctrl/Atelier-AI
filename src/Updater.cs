using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.RegularExpressions;

// Two sources, read only when the button is clicked: the latest release on GitHub, and a build in the Source folder beside the application.
public static class Updater {
 public class Found {public string state,version="",date="",source="",url="",sha="",reason="";}
 public static string Api="https://api.github.com/repos/dave-a-ctrl/Atelier-AI/releases/latest",Assets="https://github.com/dave-a-ctrl/Atelier-AI/releases/download/";
 // Everything a version may have put in its folder. The folder is archived whole: it must hold nothing else.
 static readonly string[] known={"AtelierAI.exe","AtelierOutils.exe","AtelierMoteur.exe","Microsoft.Web.WebView2.Core.dll","Microsoft.Web.WebView2.WinForms.dll","WebView2Loader.dll","LICENSE","LICENSE.txt","LICENSE-fit.txt","README.md","atelier.ico","index.html","paths.js","memory.js","ui.js","workspace.js","workspace.css","studio.js","studio.css","services.js","services.css","decisions.js","attente.js","missions.js","notices.js","vue.js","vue.css","echanges.js","fiches.js","ensemble.js","voix.js","dictee.js","dessin.js","lib","install.ps1","test.log"};
 static string Parent(string home){return Path.GetDirectoryName(home.TrimEnd('\\'));}
 public static string[] Strangers(string home){
  return Directory.GetFileSystemEntries(home).Select(Path.GetFileName).Where(n=>!known.Contains(n,StringComparer.OrdinalIgnoreCase)).ToArray();
 }
 public static Found Local(string home,string current){
  var none=new Found{state="none"};if(Parent(home)==null)return none;
  string source=Path.Combine(Parent(home),"Source"),exe=Path.Combine(source,@"bin\AtelierAI.exe"),own=Path.Combine(home,"AtelierAI.exe");Version next,now;
  if(!File.Exists(exe)||!File.Exists(Path.Combine(source,"install.ps1")))return none;
  string version=FileVersionInfo.GetVersionInfo(exe).FileVersion;
  if(!Version.TryParse(version,out next)||!Version.TryParse(current,out now))return none;
  var date=File.GetLastWriteTime(exe);
  // The same number may be built again with a correction.
  bool rebuilt=next==now&&File.Exists(own)&&date>File.GetLastWriteTime(own)&&!File.ReadAllBytes(exe).SequenceEqual(File.ReadAllBytes(own));
  return new Found{state=next>now||rebuilt?"new":"none",version=version,date=date.ToString("dd/MM/yyyy HH:mm"),source=source};
 }
 public static Found Online(string current){
  var r=Http.Send("GET",Api,null,null,null,20,true,3000000);
  if(r.status!=200||r.error!="")return new Found{state="unknown",reason=r.status==403||r.status==429?"GitHub limite les demandes pour l’instant. Réessaie dans une heure.":r.status>0?"GitHub a répondu "+r.status+".":"GitHub ne répond pas. Vérifie la connexion."};
  object m;try{m=Store.Json().DeserializeObject(r.Text);}catch(ArgumentException){m=null;}
  string version=Google.Str(m,"tag_name").TrimStart('v');Version next,now;DateTime date;
  if(!Version.TryParse(version,out next)||!Version.TryParse(current,out now))return new Found{state="unknown",reason="La version publiée sur GitHub est illisible."};
  if(next<=now)return new Found{state="none",version=version};
  var file=Google.List(m,"assets").FirstOrDefault(a=>Google.Str(a,"name")=="Atelier-AI-v"+version+"-win-x64.zip");
  string url=Google.Str(file,"browser_download_url"),sha=Regex.Match(Google.Str(file,"digest"),"^sha256:([0-9a-f]{64})$").Groups[1].Value;
  if(sha==""||!url.StartsWith(Assets,StringComparison.Ordinal))return new Found{state="unknown",reason="La version "+version+" est publiée sans archive vérifiable."};
  return new Found{state="new",version=version,date=DateTime.TryParse(Google.Str(m,"published_at"),out date)?date.ToString("dd/MM/yyyy"):"",url=url,sha=sha};
 }
 // A local build wins over the same number on GitHub.
 public static Found Find(string home,string current){
  var here=Local(home,current);var there=Online(current);
  if(here.state=="new"&&(there.state!="new"||new Version(here.version)>=new Version(there.version)))return here;
  return there;
 }
 // Returns the folder that holds the checked files of the new version.
 public static string Download(Found f,string folder){
  var r=Http.Send("GET",f.url,null,null,null,120,true);
  if(r.status!=200||r.error!="")throw new Exception("Téléchargement interrompu. "+(r.error!=""?r.error:"GitHub a répondu "+r.status+"."));
  using(var h=SHA256.Create())if(BitConverter.ToString(h.ComputeHash(r.data)).Replace("-","").ToLowerInvariant()!=f.sha)throw new Exception("Le fichier reçu ne correspond pas à l’empreinte publiée. Rien n’a été installé.");
  if(Directory.Exists(folder))Directory.Delete(folder,true);
  using(var zip=new ZipArchive(new MemoryStream(r.data)))zip.ExtractToDirectory(folder);
  string exe=Path.Combine(folder,"AtelierAI.exe");
  if(!File.Exists(exe)||!File.Exists(Path.Combine(folder,"install.ps1"))||FileVersionInfo.GetVersionInfo(exe).FileVersion!=f.version)throw new Exception("L’archive de la version "+f.version+" est incomplète. Rien n’a été installé.");
  return folder;
 }
 // install.ps1 waits for this process to end, installs, writes its result in note, then opens the application again.
 public static void Start(string home,string note,string source){
  var psi=new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,@"WindowsPowerShell\v1.0\powershell.exe"),
   String.Format("-NoProfile -NonInteractive -ExecutionPolicy Bypass -File \"{0}\" -App \"{1}\" -Archives \"{2}\" -After {3} -Note \"{4}\" -Open",Path.Combine(source,"install.ps1"),home.TrimEnd('\\'),Path.Combine(Parent(home),"Anciennes-versions"),Process.GetCurrentProcess().Id,note));
  psi.UseShellExecute=true;psi.WindowStyle=ProcessWindowStyle.Hidden;psi.WorkingDirectory=Path.GetDirectoryName(note);
  using(var p=Process.Start(psi)){}
 }
}
