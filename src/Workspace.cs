using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using System.Windows.Forms;
using System.Drawing;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Runtime.InteropServices;

partial class App {
 string dataRoot;
 NotifyIcon tray;
 FormBorderStyle border;
 FormWindowState previous;
 Rectangle bounds;
 Dictionary<int,FileSystemWatcher> watchers=new Dictionary<int,FileSystemWatcher>();
 Dictionary<int,string> agents=new Dictionary<int,string>();
 [DllImport("user32.dll")] static extern void keybd_event(byte key,byte scan,uint flags,UIntPtr extra);
 static string Local(string raw){
  if(String.IsNullOrWhiteSpace(raw)||!System.Text.RegularExpressions.Regex.IsMatch(raw,@"^[A-Za-z]:[\\/]"))throw new Exception("Choisis un chemin sur un lecteur local.");
  return Path.GetFullPath(raw);
 }
 static string FindCli(string engine){
  string file=engine+".exe";
  string homeDir=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
  var dirs=new List<string>{Path.Combine(homeDir,".local","bin"),Path.Combine(homeDir,".cargo","bin")};
  dirs.AddRange((Environment.GetEnvironmentVariable("PATH")??"").Split(';'));
  foreach(var dir in dirs){
   if(!Path.IsPathRooted(dir)||dir.StartsWith(@"\\"))continue;
   try{var candidate=Path.Combine(dir,file);if(File.Exists(candidate))return candidate;}catch(ArgumentException){}
  }
  if(engine=="codex"){
   string apps=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Microsoft","WindowsApps");
   if(Directory.Exists(apps)){
    foreach(var d in Directory.GetDirectories(apps,"OpenAI.Codex*")){
     string candidate=Path.Combine(d,file);if(File.Exists(candidate))return candidate;
    }
   }
   try{
    var psi=new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,@"WindowsPowerShell\v1.0\powershell.exe"),"-NoProfile -NonInteractive -Command \"(Get-AppxPackage OpenAI.Codex).InstallLocation\""){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true};
    using(var proc=Process.Start(psi)){
     if(proc.WaitForExit(5000)){
      string pkg=proc.StandardOutput.ReadToEnd().Trim();
      if(Path.IsPathRooted(pkg)&&File.Exists(Path.Combine(pkg,@"app\resources\codex.exe")))return Path.Combine(pkg,@"app\resources\codex.exe");
     }
    }
   }catch{}
   var root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),"npm","node_modules","@openai","codex");
   if(Directory.Exists(root)){
    var native=Directory.EnumerateFiles(root,file,SearchOption.AllDirectories).FirstOrDefault(f=>f.Contains("x86_64"));
    if(native!=null)return native;
   }
  }
  throw new Exception(file+" introuvable. Installe le client natif ou ajoute son dossier au PATH.");
 }
 void SetupWorkspace(){
  tray=new NotifyIcon{Icon=Icon,Text="Atelier AI",Visible=false};
  EventHandler restore=(a,b)=>{Show();WindowState=FormWindowState.Normal;Activate();};
  tray.DoubleClick+=restore;
  tray.ContextMenu=new ContextMenu(new[]{new MenuItem("Afficher",restore),new MenuItem("Quitter",(a,b)=>Close())});
  FormClosed+=(a,b)=>{tray.Dispose();foreach(var w in watchers.Values)w.Dispose();};
 }
 internal static bool Excluded(string relative,string custom){
  var names=new HashSet<string>(new[]{".git",".svn","node_modules","DerivedDataCache","Intermediate","__pycache__",".cache","Cache","Caches","Binaries","Saved","Temp",".vs",".venv","venv","AtelierAI"}.Concat((custom??"").Split(',').Select(x=>x.Trim())),StringComparer.OrdinalIgnoreCase);
  return relative.Split('\\','/').Any(names.Contains);
 }
 void Track(int id,string root,string excludes){
  var w=new FileSystemWatcher(root){IncludeSubdirectories=true,InternalBufferSize=32768,NotifyFilter=NotifyFilters.FileName|NotifyFilters.DirectoryName|NotifyFilters.LastWrite};
  FileSystemEventHandler changed=(a,e)=>{
   if(Excluded(e.Name,excludes))return;
   Ui(()=>{if(watchers.ContainsKey(id))Post(new{op="change",id,kind=e.ChangeType.ToString(),value=e.Name});});
  };
  w.Changed+=changed;w.Created+=changed;w.Deleted+=changed;
  w.Renamed+=(a,e)=>{if(!Excluded(e.Name,excludes))Ui(()=>Post(new{op="change",id,kind="Renamed",value=e.Name,old=e.OldName}));};
  w.Error+=(a,e)=>Ui(()=>Post(new{op="change",id,kind="Error",value="Surveillance interrompue ou événements manquants"}));
  watchers[id]=w;w.EnableRaisingEvents=true;
 }
 void StopTrack(int id){
  if(watchers.ContainsKey(id)){watchers[id].Dispose();watchers.Remove(id);}
 }
 static IEnumerable<FileInfo> Walk(string dir,string excludes){
  foreach(var entry in new DirectoryInfo(dir).EnumerateFileSystemInfos()){
   if((entry.Attributes&FileAttributes.ReparsePoint)!=0||Excluded(entry.Name,excludes))continue;
   if(entry is DirectoryInfo){foreach(var child in Walk(entry.FullName,excludes))yield return child;}
   else yield return (FileInfo)entry;
  }
 }
 static bool ImageFile(string f){return new[]{".jpg",".jpeg",".png",".bmp",".gif"}.Contains(Path.GetExtension(f).ToLowerInvariant());}
 static string Thumb(string file){
  if(string.IsNullOrEmpty(file)||!ImageFile(file)||!File.Exists(file))return null;
  try{
   using(var stream=File.Open(file,FileMode.Open,FileAccess.Read,FileShare.ReadWrite))
   using(var src=Image.FromStream(stream)){
    int w=Math.Min(src.Width,340),h=Math.Max(1,src.Height*w/src.Width);
    if(h>260){w=Math.Max(1,w*260/h);h=260;}
    using(var dest=new Bitmap(w,h))
    using(var g=Graphics.FromImage(dest))
    using(var ms=new MemoryStream()){
     g.DrawImage(src,0,0,w,h);dest.Save(ms,System.Drawing.Imaging.ImageFormat.Jpeg);
     return "data:image/jpeg;base64,"+Convert.ToBase64String(ms.ToArray());
    }
   }
  }catch{return null;}
 }
 string BackupRoot(string root){
  // A moved project keeps the copies filed under its first path.
  var p=projects.Find(v=>v.path==root);if(p!=null)root=p.copies??root;
  using(var sha=System.Security.Cryptography.SHA256.Create()){
   return Path.Combine(dataRoot,"Copies",BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(root.ToUpperInvariant()))).Replace("-","").Substring(0,20));
  }
 }
 // Names and dates only: each picture is asked for when it is shown.
 public class Cliche {public string file;public long date;}
 public static Cliche[] Images(string folder,string excludes){
  folder=Dir(Local(folder));
  return Walk(folder,excludes).Where(f=>ImageFile(f.Name)).OrderByDescending(f=>f.LastWriteTimeUtc).Take(1501).Select(f=>new Cliche{file=f.FullName.Substring(folder.Length).TrimStart('\\'),date=(long)(f.LastWriteTimeUtc-new DateTime(1970,1,1)).TotalMilliseconds}).ToArray();
 }
 // Deliveries that the agents prepare for the user, one folder each: the newest first, by the date that starts its name.
 public class Livraison {public string name,path;}
 public static Livraison[] Livraisons(string root,string excludes){
  var all=new DirectoryInfo(Path.Combine(root,"Rendus_a_voir"));if(!all.Exists)return new Livraison[0];
  return all.GetDirectories().Where(v=>(v.Attributes&FileAttributes.ReparsePoint)==0&&Walk(v.FullName,excludes).Any()).OrderByDescending(v=>System.Text.RegularExpressions.Regex.IsMatch(v.Name,@"^\d{4}-\d\d-\d\d")).ThenByDescending(v=>v.Name,StringComparer.Ordinal).Take(60).Select(v=>new Livraison{name=v.Name,path=v.FullName}).ToArray();
 }
 // The four pictures to show first: the last delivery in the order of its names, or the newest ones of the folder of renders.
 public static Cliche[] Recents(string root,string folder,string excludes,out string from){
  foreach(var v in Livraisons(root,excludes)){
   var all=Images(v.path,excludes);from=v.path;if(all.Length==0)continue;
   return Whole(v.path,all.OrderBy(i=>i.file.Count(c=>c=='\\')).ThenBy(i=>i.file,StringComparer.OrdinalIgnoreCase));
  }
  from=folder??"";if(from==""||!Directory.Exists(Local(from)))return new Cliche[0];
  return Whole(Dir(Local(from)),Images(from,excludes));
 }
 static Cliche[] Whole(string folder,IEnumerable<Cliche> all){return all.Take(4).Select(i=>new Cliche{file=Path.Combine(folder,i.file),date=i.date}).ToArray();}
 async void Lately(Msg m,Project p){
  string from="";var files=new Cliche[0];
  try{files=await Task.Run(()=>Recents(Work(p),m.value,m.folder,out from));}catch(Exception){}
  if(!IsDisposed)Post(new{op="lately",p.path,from,files});
 }
 async void Deliveries(Msg m,Project p){
  var rows=new Livraison[0];
  try{rows=await Task.Run(()=>Livraisons(Work(p),m.folder));}catch(Exception){}
  if(!IsDisposed)Post(new{op="shotSets",p.path,rows});
 }
 async void Shots(Msg m,Project p){
  try{
   var found=await Task.Run(()=>Images(m.value,m.folder));
   if(!IsDisposed)Post(new{op="shots",p.path,m.value,files=found.Take(1500),more=found.Length>1500});
  }catch(Exception e){if(!IsDisposed)Error(e.Message);}
 }
 // Only the header is read.
 public static int Wide(string file){int high;return Measure(file,out high);}
 static int Measure(string file,out int high){
  high=0;
  try{using(var s=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))using(var i=Image.FromStream(s,false,false)){high=i.Height;return i.Width;}}catch(Exception){return 0;}
 }
 void Shot(Msg m,Project p){
  var file=Local(m.value);if(!ImageFile(file))return;
  Quietly(async()=>{
   await views.WaitAsync();string image;int wide=0;
   try{image=await Task.Run(()=>{wide=Wide(file);return Picture(file,Math.Max(100,Math.Min(8192,m.x)));});}finally{views.Release();}
   if(!IsDisposed)Post(new{op="shot",p.path,m.value,m.x,image,wide});
  });
 }
 async void Background(Msg m,Project p){
  try{
   string root=Work(p);
   var result=await Task.Run<object>(delegate{
    if(m.op=="latest"){
     var ext=m.value=="blend"?".blend":".uproject";
     var newest=Walk(root,m.folder).Where(f=>f.Extension.ToLowerInvariant()==ext).OrderByDescending(f=>f.LastWriteTimeUtc).FirstOrDefault();
     if(newest==null)throw new Exception("Aucun fichier "+ext+" trouvé.");
     return new{op="latest",value=newest.FullName};
    }
    var folder=String.IsNullOrEmpty(m.value)?root:Dir(Local(m.value));
    var files=Walk(folder,m.folder).Where(f=>ImageFile(f.Name)).OrderByDescending(f=>f.LastWriteTimeUtc).Take(24).Select(f=>new{file=f.FullName,thumb=Thumb(f.FullName)}).ToArray();
    return new{op="gallery",p.path,folder,files};
   });
   if(!IsDisposed)Post(result);
  }catch(Exception e){if(!IsDisposed)Error(e.Message);}
 }
 void ClipHistory(int id,string path){
  try{
   using(var img=Clipboard.GetImage()){
    if(img==null)return;
    var dir=Path.Combine(BackupRoot(path),"Screenshots");
    Directory.CreateDirectory(dir);
    string file=Path.Combine(dir,Guid.NewGuid().ToString("N")+".png");
    img.Save(file,System.Drawing.Imaging.ImageFormat.Png);
    foreach(var old in new DirectoryInfo(dir).GetFiles("*.png").OrderByDescending(x=>x.LastWriteTimeUtc).Skip(12))old.Delete();
    Post(new{op="clipSaved",id});
   }
  }catch(Exception e){Error("Historique des captures : "+e.Message);}
 }
 bool Extra(Msg m){
  if(m.op=="tray"){tray.Visible=true;Hide();return true;}
  if(m.op=="sound"){if(!test)Chime.Play(m.value,m.x);return true;}
  if(m.op=="openUrl"){
   string url=WebLink.Clean(m.value);
   if(url==null)throw new Exception("Adresse web non reconnue.");
   if(!test)Process.Start(new ProcessStartInfo(url){UseShellExecute=true});
   return true;
  }
  if(m.op=="full"){
   if(FormBorderStyle==FormBorderStyle.None){FormBorderStyle=border;Bounds=bounds;WindowState=previous;}
   else{previous=WindowState;WindowState=FormWindowState.Normal;bounds=Bounds;border=FormBorderStyle;FormBorderStyle=FormBorderStyle.None;Bounds=Screen.FromControl(this).Bounds;}
   return true;
  }
  if(m.op=="voice"){
   if(Form.ActiveForm==this){keybd_event(91,0,0,UIntPtr.Zero);keybd_event(72,0,0,UIntPtr.Zero);keybd_event(72,0,2,UIntPtr.Zero);keybd_event(91,0,2,UIntPtr.Zero);}
   return true;
  }
  if(m.op=="pickFile"){
   BeginInvoke(new Action(delegate{
    using(var d=new OpenFileDialog{InitialDirectory=m.path,CheckFileExists=true,RestoreDirectory=true}){
     if(d.ShowDialog(this)==DialogResult.OK)Post(new{op="picked",m.value,path=d.FileName});
    }
   }));return true;
  }
  if(m.op=="showPath"){ProjectPath.Show(dataRoot,Local(m.value));return true;}
  if(m.op=="launchFile"){
   string target=Local(m.value);
   if(Directory.Exists(target)){ProjectPath.Show(dataRoot,target);return true;}
   if(!File.Exists(target))throw new Exception("Fichier introuvable : "+target+". Il a peut-être été déplacé ou renommé.");
   if(!new[]{".blend",".uproject",".png",".jpg",".jpeg",".bmp",".pdf",".txt",".md"}.Contains(Path.GetExtension(target).ToLowerInvariant()))throw new Exception("Format non pris en charge. Utilise l’Explorateur.");
   if(MessageBox.Show(this,"Ouvrir avec l’application associée ? Un projet peut contenir du code.\n"+target,"Atelier AI",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.Yes)Process.Start(new ProcessStartInfo(target){UseShellExecute=true});
   return true;
  }
  var p=projects.Find(v=>v.path==m.path);
  if(p==null)return false;
  switch(m.op){
   case "cover":Post(new{op=m.op,m.path,value=Thumb(Local(m.value))});return true;
   case "gallery":case "latest":Background(m,p);return true;
   case "shots":Shots(m,p);return true;
   case "shotSets":Deliveries(m,p);return true;
   case "lately":Lately(m,p);return true;
   case "shot":Shot(m,p);return true;
   case "ink":Ink(m,p);return true;
   case "copies":
    var store=BackupRoot(p.path);
    if(!Directory.Exists(store))throw new Exception("Aucune copie locale pour ce projet.");
    ProjectPath.Show(dataRoot,store);return true;
   case "clips":
    var folder=Path.Combine(BackupRoot(p.path),"Screenshots");
    var files=Directory.Exists(folder)?new DirectoryInfo(folder).GetFiles("*.png").OrderByDescending(f=>f.LastWriteTimeUtc).Take(12).Select(f=>new{file=f.FullName,thumb=Thumb(f.FullName)}).ToArray():null;
    Post(new{op=m.op,m.path,files});return true;
   case "preview":
    var report=Reports(p.folder).FirstOrDefault(f=>f.Name==m.value);
    if(report==null)throw new Exception("Rapport introuvable.");
    var buf=new char[48000];
    using(var reader=report.OpenText()){
     var text=new string(buf,0,reader.ReadBlock(buf,0,buf.Length));
     Post(new{op=m.op,m.path,m.value,text,handoff=Handoff.Read(p.path,report.FullName,Places(p)),truncated=!reader.EndOfStream});
    }return true;
  }
  return false;
 }
}
