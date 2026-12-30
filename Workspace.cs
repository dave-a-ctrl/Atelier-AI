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
  tray.DoubleClick+=restore;tray.BalloonTipClicked+=restore;
  tray.ContextMenu=new ContextMenu(new[]{new MenuItem("Afficher",restore),new MenuItem("Quitter",(a,b)=>Close())});
  FormClosed+=(a,b)=>{tray.Dispose();foreach(var w in watchers.Values)w.Dispose();};
 }
 static bool Excluded(string relative,string custom){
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
 async void Background(Msg m,Project p){
  try{
   string root=Work(p),store=BackupRoot(p.path);
   var result=await Task.Run<object>(delegate{
    if(m.op=="backup"){
     if(store.StartsWith(root.TrimEnd('\\')+"\\",StringComparison.OrdinalIgnoreCase))throw new Exception("Le dossier des copies se trouve dans le projet.");
     string dest=Path.Combine(store,DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss_fff"));
     long total=0;int count=0;
     foreach(var f in Walk(root,m.value)){
      if(f.Length>100L*1024*1024||total+f.Length>2L*1024*1024*1024||count>=20000)throw new Exception("Copie incomplète. Limite de 100 Mo par fichier, 2 Go ou 20 000 fichiers. Exclure les dossiers volumineux.");
      var target=Path.Combine(dest+".part",f.FullName.Substring(root.TrimEnd('\\').Length+1));
      Directory.CreateDirectory(Path.GetDirectoryName(target));f.CopyTo(target,false);
      count++;total+=f.Length;
     }
     if(count==0)throw new Exception("Aucun fichier à sauvegarder.");
     Directory.Move(dest+".part",dest);
     return new{op="backup",p.path,value=dest,count};
    }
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
  if(m.op=="notify"||m.op=="tray"){
   tray.Visible=true;
   if(m.op=="tray")Hide();else tray.ShowBalloonTip(4500,"Atelier AI",m.value,ToolTipIcon.Info);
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
   case "gallery":case "backup":case "latest":Background(m,p);return true;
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
