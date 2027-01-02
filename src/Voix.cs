using System;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Security.Cryptography;

// One file of a tool added on a click. dedans: what is taken out of an archive, with its size.
public class Piece {public string nom,url,sha;public long taille;public Dictionary<string,long> dedans;}
public static class Telechargement {
 static bool La(string dir,string nom,long taille){var f=new FileInfo(Path.Combine(dir,nom));return f.Exists&&f.Length==taille;}
 static bool La(string dir,Piece p){return p.dedans==null?La(dir,p.nom,p.taille):p.dedans.All(d=>La(dir,d.Key,d.Value));}
 public static bool Complet(string dir,Piece[] pieces){return pieces.All(p=>La(dir,p));}
 // Each file is checked before it takes its place. What is already there is not downloaded again.
 public static void Installer(string dir,Piece[] pieces,Action<long> avance,Func<string,Stream> ouvrir=null){
  Directory.CreateDirectory(dir);long fait=0;string recu=Path.Combine(dir,"en-cours.tmp");
  foreach(var p in pieces){
   if(La(dir,p)){fait+=p.taille;avance(fait);continue;}
   try{
    string sha;
    using(var from=(ouvrir??Ouvrir)(p.url))using(var to=File.Create(recu))using(var h=SHA256.Create()){
     var b=new byte[1<<17];int n;
     while((n=from.Read(b,0,b.Length))>0){to.Write(b,0,n);h.TransformBlock(b,0,n,null,0);fait+=n;avance(fait);}
     h.TransformFinalBlock(b,0,0);sha=BitConverter.ToString(h.Hash).Replace("-","").ToLowerInvariant();
    }
    if(sha!=p.sha)throw new Refus("Le fichier reçu ne correspond pas à l’empreinte attendue. Rien n’a été installé, réessaie plus tard.");
    if(p.dedans!=null)using(var zip=ZipFile.OpenRead(recu))foreach(string nom in p.dedans.Keys){
     var e=zip.Entries.FirstOrDefault(x=>x.Name==nom);if(e==null)throw new Refus("Un fichier est absent de l’archive : "+nom);
     e.ExtractToFile(Path.Combine(dir,nom),true);
    }else File.Copy(recu,Path.Combine(dir,p.nom),true);
   }finally{try{File.Delete(recu);}catch(IOException){}}
  }
 }
 static Stream Ouvrir(string url){
  ServicePointManager.SecurityProtocol|=(SecurityProtocolType)3072;
  var q=(HttpWebRequest)WebRequest.Create(url);q.Timeout=q.ReadWriteTimeout=30000;q.UserAgent="AtelierAI";return q.GetResponse().GetResponseStream();
 }
}
// The natural voice: a free program and its French model, downloaded once on a click. Nothing leaves this PC when it speaks.
public static class Voix {
 const string Modele="https://huggingface.co/kyutai/pocket-tts-without-voice-cloning/resolve/0fc18535ef60b43603130f82832a2b6dbbe6b04b/languages/french/";
 const string Programme="pocket-tts.exe";
 public static readonly string[] Noms={"estelle","paul","vera"};
 public static readonly Piece[] Pieces={
  new Piece{nom="programme.zip",taille=7915949,dedans=new Dictionary<string,long>{{Programme,22132224}},url="https://github.com/kyutai-labs/pocket-tts/releases/download/v4.0.2/pocket-tts-4.0.1-x86_64-pc-windows-msvc.zip",sha="db301fa2fc146f9e7c05a2e14338ff7080cd0a6fd0611a7e80d3915f33726623"},
  new Piece{nom="tokenizer.json",taille=246403,url=Modele+"tokenizer.json",sha="6211acffe9cb95172f71f0051f18e26ea305b2b32ea00b331ee976551c70887f"},
  new Piece{nom="estelle.safetensors",taille=7571256,url=Modele+"embeddings/estelle.safetensors",sha="d9efd55657f74ba9483caec23f9fd1d155e121b058feef86af3760d54ea8aa15"},
  new Piece{nom="paul.safetensors",taille=6833976,url=Modele+"embeddings/paul.safetensors",sha="85d2f623d5de93dbc33b56f7cbdb90bfaf100c1a7a0958848326223bc7cda5ed"},
  new Piece{nom="vera.safetensors",taille=6686520,url=Modele+"embeddings/vera.safetensors",sha="dca0db2aa7d5e63dab39a1826f7a4833b6852057eebb1ce21f4cd0945dce9870"},
  new Piece{nom="model.safetensors",taille=219029196,url=Modele+"model.safetensors",sha="56366cfed6c25bfcd3bf4c61e66e06efaf52e78a5d06e1dcade1c588495bc699"}};
 public static bool Prete(string dir){return Telechargement.Complet(dir,Pieces);}
 // The model as its authors describe it, with the files of this folder in place of the addresses.
 public static string Reglage(string dir){
  Func<string,string> at=n=>"'"+Path.Combine(dir,n).Replace('\\','/').Replace("'","''")+"'";
  return "weights_path: "+at("model.safetensors")+"\nremove_semicolons: true\nreplace_characters:\n  '\"': ''\n  '“': ''\n  '”': ''\n  '„': ''\n  '«': ''\n  '»': ''\n  '’': \"'\"\n  '‘': \"'\"\n  ':': ','\n  '(': ''\n  ')': ''\n  '[': ''\n  ']': ''\n  '–': ','\n"
   +"flow_lm:\n  insert_bos_before_voice: true\n  dtype: float32\n  flow:\n    depth: 6\n    dim: 512\n  transformer:\n    d_model: 1024\n    hidden_scale: 4\n    max_period: 10000\n    num_heads: 16\n    num_layers: 6\n  lookup_table:\n    dim: 1024\n    n_bins: 4000\n    tokenizer: tokenizers\n    tokenizer_path: "+at("tokenizer.json")+"\n"
   +"mimi:\n  dtype: float32\n  sample_rate: 24000\n  inner_dim: 32\n  outer_dim: 512\n  channels: 1\n  frame_rate: 12.5\n  seanet:\n    dimension: 512\n    channels: 1\n    n_filters: 64\n    n_residual_layers: 1\n    ratios:\n    - 6\n    - 5\n    - 4\n    kernel_size: 7\n    residual_kernel_size: 3\n    last_kernel_size: 3\n    dilation_base: 2\n    pad_mode: constant\n    compress: 2\n"
   +"  transformer:\n    d_model: 512\n    num_heads: 8\n    num_layers: 2\n    layer_scale: 0.01\n    context: 250\n    dim_feedforward: 2048\n    input_dimension: 512\n    output_dimensions:\n    - 512\n  quantizer:\n    dimension: 32\n    output_dimension: 512\n";
 }
 static readonly SemaphoreSlim deux=new SemaphoreSlim(2);
 // One passage, as a WAV. The program ends with it: no server, no memory kept.
 public static byte[] Dire(string dir,string nom,string texte){
  if(!Noms.Contains(nom))throw new Refus("Voix inconnue.");
  if(String.IsNullOrWhiteSpace(texte)||texte.Length>4000)throw new Refus("Passage impossible à lire.");
  if(!Prete(dir))throw new Refus("La voix naturelle n’est pas installée.");
  string conf=Path.Combine(dir,"reglage.yaml"),son=Path.Combine(dir,"son-"+Guid.NewGuid().ToString("N")+".wav"),want=Reglage(dir);
  deux.Wait();
  try{
   lock(deux)if(!File.Exists(conf)||File.ReadAllText(conf)!=want)File.WriteAllText(conf,want,new UTF8Encoding(false));
   var r=Proc.Run(Path.Combine(dir,Programme),new[]{"generate","--text="+texte,"--voice",Path.Combine(dir,nom+".safetensors"),"--config",conf,"--output-path",son,"--quiet"},null,dir,60,
    new Dictionary<string,string>{{"RAYON_NUM_THREADS","4"},{"HF_HOME",Path.Combine(dir,"hf")},{"HTTPS_PROXY","http://127.0.0.1:9"},{"HTTP_PROXY","http://127.0.0.1:9"}});
   if(r.code!=0||!File.Exists(son))throw new Refus("La voix naturelle n’a pas répondu. "+(r.error.Length>200?r.error.Substring(0,200):r.error).Trim());
   return File.ReadAllBytes(son);
  }finally{deux.Release();try{File.Delete(son);}catch(IOException){}}
 }
}
partial class App {
 string VoixDir{get{return Path.Combine(test?dataRoot:Path.GetDirectoryName(dataRoot),"Voix");}}
 bool voixEnCours;
 void VoixEtat(string error=""){Post(new{op="natState",ready=Voix.Prete(VoixDir),busy=voixEnCours,size=Voix.Pieces.Sum(p=>p.taille),error});}
 bool Voices(Msg m){
  if(m.op=="natState"){VoixEtat();return true;}
  if(m.op=="natInstall"){if(!voixEnCours)VoixInstalle();return true;}
  if(m.op=="natSay"){VoixDit(m);return true;}
  return false;
 }
 // One message per percent.
 Action<long> Percent(string op,long total,Func<bool> still){int seen=-1;return n=>{int value=(int)Math.Min(99,n*100/total);if(value==seen)return;seen=value;if(!IsDisposed)BeginInvoke(new Action(()=>{if(!IsDisposed&&still())Post(new{op,value});}));};}
 async void VoixInstalle(){
  voixEnCours=true;VoixEtat();string dir=VoixDir,error="";
  try{await Task.Run(()=>Telechargement.Installer(dir,Voix.Pieces,Percent("natStep",Voix.Pieces.Sum(p=>p.taille),()=>voixEnCours)));}
  catch(Exception e){error=e is Refus?e.Message:"Téléchargement interrompu. "+e.Message;}
  voixEnCours=false;if(!IsDisposed)VoixEtat(error);
 }
 async void VoixDit(Msg m){
  string dir=VoixDir,sound="",error="";
  try{sound=await Task.Run(()=>Convert.ToBase64String(Voix.Dire(dir,m.name,m.value)));}catch(Exception e){error=e.Message;}
  if(!IsDisposed)Post(new{op="natSound",m.id,m.x,sound,error});
 }
}
