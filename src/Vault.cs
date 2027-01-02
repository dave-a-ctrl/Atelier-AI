using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

// A point is published only after the last blob has been verified.
// New files are never deleted on restore. Existing files are switched atomically.
public sealed class Vault {
 public sealed class Point {public string id;public long bytes;public int count;}
 class Entry {public string name,hash;public long length,stamp;}
 readonly string root,store,objects;
 readonly Action<string,int,long> progress;
 static readonly StringComparer Same=StringComparer.OrdinalIgnoreCase;
 static void Check(bool ok,string message){if(!ok)throw new IOException(message);}
 static string Digest(Stream stream){using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","");}
 static string Hash(string path){using(var f=File.OpenRead(path))return Digest(f);}
 static void NoLinks(string path){
  for(string p=path;!String.IsNullOrEmpty(p);p=Path.GetDirectoryName(p)){
   try{Check((File.GetAttributes(p)&FileAttributes.ReparsePoint)==0,"Lien refusé : "+p);}
   catch(FileNotFoundException){}catch(DirectoryNotFoundException){}
  }
 }
 public Vault(string dir,string location,Action<string,int,long> report){
  root=Path.GetFullPath(dir).TrimEnd('\\');store=Path.GetFullPath(location).TrimEnd('\\');
  Check(root.Length>2&&Directory.Exists(root)&&!Same.Equals(root,store)&&!Relocation.Inside(store,root)&&!Relocation.Inside(root,store),"Emplacement de sauvegarde incompatible avec le projet.");
  NoLinks(root);NoLinks(store);progress=report;objects=Path.Combine(store,"objects");
 }
 string Target(string relative){
  Check(relative.Length>0&&!Path.IsPathRooted(relative)&&relative.IndexOf(':')<0&&!relative.Split('\\','/').Any(p=>p==""||p=="."||p==".."||p.EndsWith(".")||p.EndsWith(" ")),"Chemin de copie invalide.");
  string dest=Path.GetFullPath(Path.Combine(root,relative));
  Check(Relocation.Inside(dest,root),"Chemin hors projet.");NoLinks(dest);return dest;
 }
 static void Space(string dir,long bytes){
  Check(new DriveInfo(Path.GetPathRoot(dir)).AvailableFreeSpace>bytes+16777216L,"Espace libre insuffisant sur "+Path.GetPathRoot(dir));
 }
 string Blob(string hash){
  Check(Regex.IsMatch(hash,@"\A[0-9A-F]{64}\z"),"Empreinte invalide.");
  string blob=Path.Combine(objects,hash.Substring(0,2),hash);NoLinks(blob);return blob;
 }
 static string Id(){return DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss_fff")+"-"+Guid.NewGuid().ToString("N").Substring(0,8);}
 string Manifest(string id){
  Check(Regex.IsMatch(id,@"\A\d{4}-\d\d-\d\d_\d\d-\d\d-\d\d_\d{3}-[0-9a-f]{8}\z"),"Point inconnu.");
  string file=Path.Combine(store,id+".point");NoLinks(file);return file;
 }
 public Point[] List(){
  if(!Directory.Exists(store))return new Point[0];
  return Directory.EnumerateFiles(store,"*.point").OrderByDescending(x=>x).Select(f=>{
   string id=Path.GetFileNameWithoutExtension(f);
   using(var reader=File.OpenText(Manifest(id))){
    var h=reader.ReadLine().Split('|');return new Point{id=id,count=int.Parse(h[0]),bytes=long.Parse(h[1])};
   }
  }).ToArray();
 }
 static void CopyVerified(string src,string dest,string hash){
  using(var input=File.OpenRead(src))using(var output=new FileStream(dest,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
   input.CopyTo(output,1024*1024);output.Flush(true);
  }
  Check(Hash(dest)==hash,"La vérification de la copie a échoué.");
 }
 public Point Save(IEnumerable<FileInfo> files){
  var rows=new List<string>();var known=new HashSet<string>();
  var info=new Point{id=Id()};Directory.CreateDirectory(store);
  foreach(var f in files){
   var name=f.FullName.Substring(root.Length+1);
   Check(Same.Equals(Target(name),f.FullName),"Source invalide.");
   long length=f.Length,stamp=f.LastWriteTimeUtc.Ticks;
   var hash=Hash(f.FullName);var blob=Blob(hash);
   if(known.Add(hash)){
    if(File.Exists(blob))Check(Hash(blob)==hash,"Objet de sauvegarde altéré : "+hash);
    else{
     Directory.CreateDirectory(Path.GetDirectoryName(blob));Space(store,length);
     string tmp=blob+"."+info.id+".part";
     try{CopyVerified(f.FullName,tmp,hash);File.Move(tmp,blob);}
     finally{if(File.Exists(tmp))File.Delete(tmp);}
    }
   }
   f.Refresh();Check(f.Exists&&f.Length==length&&f.LastWriteTimeUtc.Ticks==stamp,"Fichier modifié pendant la sauvegarde : "+name);
   rows.Add(hash+"|"+length+"|"+stamp+"|"+name);
   info.bytes+=length;info.count++;if(progress!=null)progress("Sauvegarde",info.count,info.bytes);
  }
  Check(info.count>0,"Aucun fichier à sauvegarder.");
  string path=Manifest(info.id);
  rows.Insert(0,info.count+"|"+info.bytes);
  File.WriteAllLines(path+".part",rows,Encoding.UTF8);File.Move(path+".part",path);
  return info;
 }
 public string Restore(string id){
  string[] lines=File.ReadAllLines(Manifest(id));
  Check(lines.Length>1&&lines[0].Split('|')[0]==(lines.Length-1).ToString(),"Manifeste incomplet.");
  var names=new HashSet<string>(Same);var seen=new HashSet<string>();
  var entries=new List<Entry>();var previous=new List<FileInfo>();
  long required=0,total=0;var original=new Dictionary<string,string>(Same);
  foreach(string line in lines.Skip(1)){
   string[] r=line.Split('|');Check(r.Length==4&&names.Add(r[3]),"Manifeste invalide.");
   var e=new Entry{hash=r[0],length=long.Parse(r[1]),stamp=long.Parse(r[2]),name=r[3]};
   string path=Target(e.name),blob=Blob(e.hash);
   Check(!Directory.Exists(path)&&e.length>=0&&e.stamp>=0&&e.stamp<=DateTime.MaxValue.Ticks,"Destination incompatible.");
   Check(new FileInfo(blob).Length==e.length&&(!seen.Add(blob)||Hash(blob)==e.hash),"Copie endommagée : "+e.name);
   if(File.Exists(path)){
    var baseline=Hash(path);if(baseline==e.hash)continue;original[path]=baseline;
    previous.Add(new FileInfo(path));
   }
   entries.Add(e);required=checked(required+e.length);
   if(progress!=null)progress("Vérification",entries.Count,required);
  }
  if(entries.Count==0)return "Déjà à jour.";
  Space(root,required);
  string safety=previous.Count==0?null:Save(previous).id;
  Space(root,required);
  var staged=new List<string>();var done=new List<Tuple<string,string>>();
  try{
   foreach(var e in entries){
    string dest=Target(e.name);Directory.CreateDirectory(Path.GetDirectoryName(dest));
    string tmp=dest+"."+Guid.NewGuid().ToString("N")+".part";staged.Add(tmp);
    CopyVerified(Blob(e.hash),tmp,e.hash);
    File.SetLastWriteTimeUtc(tmp,new DateTime(e.stamp,DateTimeKind.Utc));
    total+=e.length;if(progress!=null)progress("Restauration",staged.Count,total);
   }
   for(int i=0;i<entries.Count;i++){
    string dest=Target(entries[i].name),undo=null;
    Check(File.Exists(dest)==original.ContainsKey(dest)&&(!original.ContainsKey(dest)||Hash(dest)==original[dest]),"Destination modifiée pendant la restauration : "+dest);
    if(File.Exists(dest)){
     undo=staged[i]+".rollback";File.Replace(staged[i],dest,undo);
    }else File.Move(staged[i],dest);
    done.Add(Tuple.Create(dest,undo));
   }
  }catch{
   done.Reverse();
   foreach(var v in done){
    if(v.Item2!=null)File.Replace(v.Item2,v.Item1,null);
    else File.Delete(v.Item1);
   }
   throw;
  }finally{foreach(string temp in staged)if(File.Exists(temp))File.Delete(temp);}
  foreach(var v in done)if(v.Item2!=null)File.Delete(v.Item2);
  return entries.Count+" fichier(s) restauré(s)."+(safety==null?"":" Copie de sécurité : "+safety);
 }
}
