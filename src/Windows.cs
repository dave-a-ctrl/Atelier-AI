using System;
using System.IO;
using System.Runtime.InteropServices;

static class ExplorerPicker {
 [ComImport,Guid("DC1C5A9C-E88A-4DDE-A5A1-60F82A20AEF7")]
 class FileOpenDialog {}
 [ComImport,Guid("42f85136-db7e-439c-85f1-e4075d135fc8"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface Dialog {
  [PreserveSig] int Show(IntPtr parent);
  void SetFileTypes();void SetFileTypeIndex();void GetFileTypeIndex();void Advise();void Unadvise();
  void SetOptions(uint flags);void GetOptions(out uint flags);
  void SetDefaultFolder(Item item);void SetFolder(Item item);void GetFolder(out Item item);
  void GetCurrentSelection();void SetFileName();void GetFileName();
  void SetTitle([MarshalAs(UnmanagedType.LPWStr)]string title);
  void SetOkButtonLabel([MarshalAs(UnmanagedType.LPWStr)]string label);
  void SetFileNameLabel();void GetResult(out Item result);
 }
 [ComImport,Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface Item {
  void BindToHandler();void GetParent();
  void GetDisplayName(uint type,[MarshalAs(UnmanagedType.LPWStr)]out string path);
 }
 [DllImport("shell32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
 static extern int SHCreateItemFromParsingName(string path,IntPtr bind,ref Guid iid,out Item item);
 public static string Pick(IntPtr owner,string path,string title,bool check=false){
  Dialog dlg=(Dialog)new FileOpenDialog();Item initial=null,chosen=null;
  try{
   uint flags;dlg.GetOptions(out flags);
   dlg.SetOptions(flags|0x20u|0x40u|0x800u|0x8u);
   dlg.SetTitle(title);dlg.SetOkButtonLabel("Sélectionner ce dossier");
   path=Environment.ExpandEnvironmentVariables((path??"").Trim().Trim('"'));
   // Open where the folder really is, or in the nearest parent that still exists.
   while(path.IndexOf('\\')>0&&Relocation.Real(path+"\\")==null)path=path.Substring(0,path.LastIndexOf('\\'));
   if(path.EndsWith(":"))path+="\\";
   if(Directory.Exists(path)){
    path=Path.GetFullPath(path);
    var iid=typeof(Item).GUID;
    Marshal.ThrowExceptionForHR(SHCreateItemFromParsingName(Relocation.Real(path)??path,IntPtr.Zero,ref iid,out initial));
    dlg.SetFolder(initial);
   }
   if(check){dlg.GetOptions(out flags);if((flags&0x60)!=0x60)throw new Exception("Options");dlg.GetFolder(out chosen);}
   else{
    int hr=dlg.Show(owner);
    if(hr==unchecked((int)0x800704C7))return null;
    Marshal.ThrowExceptionForHR(hr);
    dlg.GetResult(out chosen);
   }
   string result;chosen.GetDisplayName(0x80058000,out result);return Relocation.Real(result)??result;
  }finally{
   if(chosen!=null)Marshal.ReleaseComObject(chosen);
   if(initial!=null)Marshal.ReleaseComObject(initial);
   Marshal.ReleaseComObject(dlg);
  }
 }
}

static class Clip {
 [DllImport("user32.dll")] static extern bool IsClipboardFormatAvailable(uint format);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern uint RegisterClipboardFormat(string name);
 static readonly uint png=RegisterClipboardFormat("PNG");
 public static bool ImageAvailable(){
  return IsClipboardFormatAvailable(8)||IsClipboardFormatAvailable(17)||IsClipboardFormatAvailable(2)||IsClipboardFormatAvailable(png);
 }
 public const string ImageKeys="\u001bv";
}

// Only web pages: any other scheme could start a program.
public static class WebLink {
 public static string Clean(string raw){
  string text=(raw??"").Trim();Uri uri;
  if(text.StartsWith("www.",StringComparison.OrdinalIgnoreCase)&&text.IndexOf('.',4)>4)text="https://"+text;
  if(text.Length>4096||!Uri.TryCreate(text,UriKind.Absolute,out uri)||uri.Scheme!="http"&&uri.Scheme!="https"||uri.Host==""||uri.UserInfo!="")return null;
  return uri.AbsoluteUri;
 }
}

public static class ProjectPath {
 public static string Resolve(string root,string text,bool strict=false,System.Collections.Generic.HashSet<string> tried=null){
  if(String.IsNullOrWhiteSpace(text)||text.Length>4096)return null;
  var raw=System.Text.RegularExpressions.Regex.Replace(text.Trim(),"[ ]*[\\r\\n]+[ ]*","").Trim('"','\u0060','\u00ab','\u00bb','\'',' ');
  raw=System.Text.RegularExpressions.Regex.Replace(raw,@"(?::\d+(?::\d+)?|#L\d+(?:-L?\d+)?)$","");
  if(raw.StartsWith("file:///",StringComparison.OrdinalIgnoreCase)){
   Uri uri;
   if(!Uri.TryCreate(raw,UriKind.Absolute,out uri)||!uri.IsFile||uri.IsUnc)return null;
   raw=uri.LocalPath;
  }
  raw=System.Text.RegularExpressions.Regex.Replace(raw,@"^/(?:mnt/)?([a-zA-Z])/","$1:/");
  raw=System.Text.RegularExpressions.Regex.Replace(raw,@"(?::\d+(?::\d+)?|#L\d+(?:-L?\d+)?)[.,;)\]]*$","");
  raw=raw.Replace('/','\\');
  if(raw.StartsWith("~\\"))raw=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),raw.Substring(2));
  if(raw.StartsWith("\\")||raw.IndexOfAny(Path.GetInvalidPathChars())>=0||raw.IndexOfAny(new[]{'*','?'})>=0)return null;
  if(raw.Contains(":")&&!System.Text.RegularExpressions.Regex.IsMatch(raw,@"^[A-Za-z]:\\[^:]*$"))return null;
  for(int n=0;n<24&&raw.Length>0;n++){
   try{
    string path=Path.GetFullPath(Path.Combine(root,raw));
    if((tried==null||tried.Add(path))&&(File.Exists(path)||Directory.Exists(path)))return path;
   }catch(ArgumentException){}catch(PathTooLongException){}catch(NotSupportedException){}
   if(strict)break;
   if(".,;!)]}’".Contains(raw[raw.Length-1].ToString()))raw=raw.Substring(0,raw.Length-1).TrimEnd();
   else{
    int cut=raw.LastIndexOf(' ');
    if(cut<=raw.LastIndexOf('\\')||cut<1)break;
    raw=raw.Substring(0,cut).TrimEnd();
   }
  }
  return null;
 }
 public static string Find(string root,string[] options){
  string path=null;
  // The readings of a cut path share most of their beginnings: each place is looked at once.
  var tried=new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase);
  foreach(bool strict in new[]{true,false}){
   foreach(var option in options){
    path=Resolve(root,option,strict,tried);
    if(path!=null)break;
   }
   if(path!=null)break;
  }
  return path;
 }
 public static void Show(string root,string text,string[] files=null){
  string path=Find(root,files??new[]{text});
  if(path==null)throw new Exception("Chemin introuvable. Sélectionne le chemin complet puis clique sur « Voir dans l’Explorateur ».");
  bool file=File.Exists(path);
  if(!file&&path.Length>3)path=path.TrimEnd('\\');
  var explorer=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe");
  using(var proc=System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(explorer,(file?"/select,":"")+"\""+path+"\""){UseShellExecute=false})){}
 }
}
