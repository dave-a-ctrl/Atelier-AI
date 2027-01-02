using System;
using System.IO;
using System.Text;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

// Finds where a project and its files are after a move. Reads the disk, never changes it.
public static class Relocation {
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern SafeFileHandle CreateFile(string name,uint access,uint share,IntPtr security,uint mode,uint flags,IntPtr template);
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern uint GetFinalPathNameByHandle(SafeFileHandle file,StringBuilder path,uint size,uint flags);
 public static bool Same(string a,string b){return String.Equals(a.TrimEnd('\\'),b.TrimEnd('\\'),StringComparison.OrdinalIgnoreCase);}
 public static bool Inside(string path,string root){return path.StartsWith(root.TrimEnd('\\')+"\\",StringComparison.OrdinalIgnoreCase);}
 // Where a file or folder really is, junctions followed. Null when nothing is there.
 public static string Real(string path){
  using(var file=CreateFile(path,0,7,IntPtr.Zero,3,0x02000000,IntPtr.Zero)){
   if(file.IsInvalid)return null;
   var text=new StringBuilder(1024);
   uint n=GetFinalPathNameByHandle(file,text,1024,0);
   // The answer reads \\?\D:\Folder. A target without a drive letter keeps the given path.
   return n>6&&n<1024&&text[5]==':'?text.ToString(4,(int)n-4):path;
  }
 }
 // New place of a remembered path once its project is in another folder. The given path when nothing better exists.
 public static string Follow(string[] places,string to,string path){
  string real=Real(path);
  // A junction left behind tells exactly where it went.
  if(real!=null&&!Same(real,path))return real;
  foreach(string from in places){
   if(!Same(path,from)&&!Inside(path,from))continue;
   // Still in place: a copied project takes its files along, a wider or narrower folder moves nothing.
   if(real!=null&&(Inside(from,to)||Inside(to,from)))continue;
   string moved=Path.Combine(to,path.Substring(from.TrimEnd('\\').Length).TrimStart('\\'));
   if(File.Exists(moved)||Directory.Exists(moved))return moved;
  }
  return path;
 }
}
