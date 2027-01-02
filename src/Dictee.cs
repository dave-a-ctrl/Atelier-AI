using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

// The microphone chosen in Windows: 16 kHz, one channel, kept in memory only.
public class Micro:IDisposable {
 [StructLayout(LayoutKind.Sequential)]struct Format {public ushort tag,channels;public uint rate,bytes;public ushort align,bits,extra;}
 [StructLayout(LayoutKind.Sequential)]struct Header {public IntPtr data;public uint length,got;public IntPtr user;public uint flags,loops;public IntPtr next,reserved;}
 [DllImport("winmm.dll")]static extern int waveInOpen(out IntPtr h,IntPtr device,ref Format f,IntPtr call,IntPtr inst,uint flags);
 [DllImport("winmm.dll")]static extern int waveInPrepareHeader(IntPtr h,IntPtr head,int size);
 [DllImport("winmm.dll")]static extern int waveInUnprepareHeader(IntPtr h,IntPtr head,int size);
 [DllImport("winmm.dll")]static extern int waveInAddBuffer(IntPtr h,IntPtr head,int size);
 [DllImport("winmm.dll")]static extern int waveInStart(IntPtr h);
 [DllImport("winmm.dll")]static extern int waveInReset(IntPtr h);
 [DllImport("winmm.dll")]static extern int waveInClose(IntPtr h);
 const int Count=10,Bytes=3200;static readonly int Size=Marshal.SizeOf(typeof(Header));
 IntPtr dev;readonly List<IntPtr> heads=new List<IntPtr>();readonly List<short> heard=new List<short>();Thread pump;volatile bool on;
 public Action<int> Niveau;public volatile bool Coupe;
 public Micro(){
  var f=new Format{tag=1,channels=1,rate=16000,bytes=32000,align=2,bits=16};
  int r=waveInOpen(out dev,new IntPtr(-1),ref f,IntPtr.Zero,IntPtr.Zero,0);
  if(r!=0){dev=IntPtr.Zero;throw new Refus(r==2||r==6?"Aucun micro trouvé. Branche-le ou choisis-le dans Paramètres de Windows > Son.":"Le micro ne répond pas. Vérifie qu’il est autorisé dans Paramètres de Windows > Confidentialité > Microphone. (code "+r+")");}
  for(int i=0;i<Count;i++){var h=Marshal.AllocHGlobal(Size);Marshal.StructureToPtr(new Header{data=Marshal.AllocHGlobal(Bytes),length=Bytes},h,false);waveInPrepareHeader(dev,h,Size);waveInAddBuffer(dev,h,Size);heads.Add(h);}
  on=true;r=waveInStart(dev);if(r!=0){Dispose();throw new Refus("Le micro n’a pas démarré. (code "+r+")");}
  pump=new Thread(Turn){IsBackground=true,Name="micro"};pump.Start();
 }
 void Turn(){
  for(int next=0;on;){
   var head=(Header)Marshal.PtrToStructure(heads[next],typeof(Header));
   if((head.flags&1)==0){Thread.Sleep(15);continue;}
   Take(head);
   // A new turn of the same buffer.
   Marshal.WriteInt32(heads[next],(int)Marshal.OffsetOf(typeof(Header),"got"),0);Marshal.WriteInt32(heads[next],(int)Marshal.OffsetOf(typeof(Header),"flags"),(int)(head.flags&~1u));
   if(waveInAddBuffer(dev,heads[next],Size)!=0){Coupe=true;return;}
   next=(next+1)%Count;
  }
 }
 void Take(Header head){
  var b=new short[head.got/2];if(b.Length==0)return;Marshal.Copy(head.data,b,0,b.Length);lock(heard)heard.AddRange(b);
  var tell=Niveau;if(tell!=null)tell(Dictee.Force(b,0,b.Length));
 }
 public int Longueur{get{lock(heard)return heard.Count;}}
 public short[] Lire(int from){lock(heard)return heard.Skip(from).ToArray();}
 public void Dispose(){
  if(dev==IntPtr.Zero)return;
  // The last tenth of a second is still in a buffer: it is let in before the end.
  if(on&&!Coupe)Thread.Sleep(120);
  on=false;if(pump!=null)pump.Join(2000);waveInReset(dev);
  foreach(var h in heads){waveInUnprepareHeader(dev,h,Size);Marshal.FreeHGlobal(((Header)Marshal.PtrToStructure(h,typeof(Header))).data);Marshal.FreeHGlobal(h);}
  heads.Clear();waveInClose(dev);dev=IntPtr.Zero;
 }
}
// Speech to text on this PC, with Whisper. Nothing is sent, and the sound is erased as soon as it is written down.
public static class Dictee {
 const string Programme="whisper-cli.exe",Modele="ggml-large-v3-turbo-q5_0.bin";
 public const int Hz=16000,Bloc=28*Hz;
 public static readonly Piece[] Pieces={
  new Piece{nom="programme.zip",taille=9168428,url="https://github.com/ggml-org/whisper.cpp/releases/download/b5907/whisper-bin-x64.zip",sha="ecca07b277d943e9b9f4712856a144b857271a6b333104e511e1988e80db582b",dedans=new Dictionary<string,long>{{Programme,500736},{"whisper.dll",1315840},{"ggml.dll",62464},{"ggml-base.dll",730112},{"ggml-cpu-alderlake.dll",1020928},{"ggml-cpu-cannonlake.dll",1064448},{"ggml-cpu-cascadelake.dll",1069056},{"ggml-cpu-haswell.dll",1021952},{"ggml-cpu-icelake.dll",1069056},{"ggml-cpu-sandybridge.dll",1051136},{"ggml-cpu-skylakex.dll",1064448},{"ggml-cpu-sse42.dll",854016},{"ggml-cpu-x64.dll",859136}}},
  new Piece{nom=Modele,taille=574041195,url="https://huggingface.co/ggerganov/whisper.cpp/resolve/5359861c739e955e79d9a303bcbc70fb988958b1/"+Modele,sha="394221709cd5ad1f40c46e6031ca61bce88931e6e088c188294c6d5a55ffa7e2"}};
 public static bool Prete(string dir){return Telechargement.Complet(dir,Pieces);}
 public static int Force(short[] s,int from,int count){double sum=0;int n=Math.Min(count,s.Length-from);if(n<=0)return 0;for(int i=from;i<from+n;i++)sum+=(double)s[i]*s[i];return (int)Math.Sqrt(sum/n);}
 // Only what holds a voice, with a little air around it. Whisper invents sentences when it is given silence.
 public static short[] Parole(short[] s){
  const int step=Hz/33;int n=s.Length/step;if(n<4)return new short[0];
  var level=Enumerable.Range(0,n).Select(i=>Force(s,i*step,step)).ToArray();var order=level.OrderBy(v=>v).ToArray();
  // A weak microphone is accepted; a steady noise is not a voice.
  int floor=order[n/10],high=order[(int)(n*.95)],limit=floor>400?high/3:Math.Max(40,Math.Min(floor*3,Math.Max(high/3,floor*3/2))),first=-1,last=-1,voiced=0;
  for(int i=0;i<n;i++)if(level[i]>limit){if(first<0)first=i;last=i;voiced++;}
  if(voiced<6)return new short[0];
  int a=Math.Max(0,(first-12)*step),b=Math.Min(s.Length,(last+13)*step);return s.Skip(a).Take(b-a).ToArray();
 }
 // Whisper reads 30 seconds at a time: a longer talk is cut at its quietest moment.
 public static int Coupure(short[] s){
  if(s.Length<=Bloc)return s.Length;
  int width=Hz*3/10,best=Bloc,low=Int32.MaxValue;
  for(int i=Hz*14;i+width<=Bloc;i+=width/3){int f=Force(s,i,width);if(f<low){low=f;best=i+width/2;}}
  return best;
 }
 public static byte[] Wav(short[] s){
  using(var m=new MemoryStream())using(var w=new BinaryWriter(m)){
   w.Write(Encoding.ASCII.GetBytes("RIFF"));w.Write(36+s.Length*2);w.Write(Encoding.ASCII.GetBytes("WAVEfmt "));w.Write(16);w.Write((short)1);w.Write((short)1);w.Write(Hz);w.Write(Hz*2);w.Write((short)2);w.Write((short)16);w.Write(Encoding.ASCII.GetBytes("data"));w.Write(s.Length*2);
   foreach(short v in s)w.Write(v);w.Flush();return m.ToArray();
  }
 }
 // What Whisper says of a noise, or the list of words it was given, is not a sentence of the user.
 public static string Propre(string text,string words){
  string t=Regex.Replace(Regex.Replace(text??"",@"\[[^\]]*\]|\((?:musique|rires?|silence|bruit[^)]*|soupir[^)]*)\)|♪","",RegexOptions.IgnoreCase),@"\s+"," ").Trim();
  if(t.Length<90&&Regex.IsMatch(t,@"(?i)sous-titr|amara\.org|merci d.avoir regardé|abonnez-vous"))return "";
  string bare=Regex.Replace(t.ToLowerInvariant(),@"[^\p{L}\p{N}]+"," ").Trim();
  if(bare==""||bare.Length>25&&Regex.Replace((words??"").ToLowerInvariant(),@"[^\p{L}\p{N}]+"," ").Contains(bare))return "";
  return t;
 }
 // A render may use the whole processor: these few seconds go first, or the user would wait three times longer.
 static void Devant(System.Diagnostics.Process p){try{p.PriorityClass=System.Diagnostics.ProcessPriorityClass.AboveNormal;}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}}
 public static string Ecrire(string dir,short[] sound,string words,string before){
  var s=Parole(sound);if(s.Length==0)return "";
  if(!Prete(dir))throw new Refus("La dictée n’est pas installée.");
  // A very short sound is completed with silence.
  if(s.Length<Hz*5/4)s=s.Concat(new short[Hz*5/4-s.Length]).ToArray();
  // Whisper does not open a full path that holds an accent: short names, from its own folder.
  string name="voix-"+Guid.NewGuid().ToString("N")+".wav",file=Path.Combine(dir,name),hint=((words??"")+" "+(before??"")).Trim();
  try{
   File.WriteAllBytes(file,Wav(s));
   var args=new List<string>{"-m",Modele,"-l","fr","-nt","-np","-sns","-t",Math.Max(2,Math.Min(16,Environment.ProcessorCount/2)).ToString(),"-f",name};
   if(hint!="")args.AddRange(new[]{"--prompt",hint});
   var r=Proc.Run(Path.Combine(dir,Programme),args,null,dir,120,null,Devant);
   if(r.code!=0)throw new Refus("La dictée n’a pas répondu. "+(r.error.Length>200?r.error.Substring(0,200):r.error).Trim());
   return Propre(r.output,words);
  }finally{try{File.Delete(file);}catch(IOException){}}
 }
}
partial class App {
 string DicteeDir{get{return Path.Combine(test?dataRoot:Path.GetDirectoryName(dataRoot),"Dictee");}}
 bool dicteeEnCours;Micro micro;int prise;
 void DicteeEtat(string error=""){Post(new{op="micState",ready=Dictee.Prete(DicteeDir),busy=dicteeEnCours,size=Dictee.Pieces.Sum(p=>p.taille),error});}
 bool Dictation(Msg m){
  switch(m.op){
   case "micState":DicteeEtat();return true;
   case "micInstall":if(!dicteeEnCours)DicteeInstalle();return true;
   case "micStart":Dicter(m);return true;
   case "micStop":{var k=micro;if(k!=null)k.Coupe=true;return true;}
   case "micCancel":{prise++;var k=micro;if(k!=null)k.Coupe=true;return true;}
  }
  return false;
 }
 async void DicteeInstalle(){
  dicteeEnCours=true;DicteeEtat();string dir=DicteeDir,error="";
  try{await Task.Run(()=>Telechargement.Installer(dir,Dictee.Pieces,Percent("micStep",Dictee.Pieces.Sum(p=>p.taille),()=>dicteeEnCours)));}
  catch(Exception e){error=e is Refus?e.Message:"Téléchargement interrompu. "+e.Message;}
  dicteeEnCours=false;if(!IsDisposed)DicteeEtat(error);
 }
 // A long talk is written block after block, while the user still speaks.
 async void Dicter(Msg m){
  if(micro!=null){Post(new{op="micDone",m.id,take=m.x,error="La dictée précédente se termine. Réessaie dans quelques secondes."});return;}
  string dir=DicteeDir,error="",words=Words(m.path,m.value);int mine=++prise,id=m.id,take=m.x;Micro k;
  try{k=new Micro();}catch(Exception e){Post(new{op="micDone",id,take,error=e.Message});return;}
  micro=k;long told=0;
  k.Niveau=v=>{long t=Environment.TickCount;if(t-told<90)return;told=t;if(!IsDisposed)BeginInvoke(new Action(()=>{if(!IsDisposed&&micro==k)Post(new{op="micLevel",value=Math.Min(100,(int)(Math.Sqrt(v/6000.0)*100))});}));};
  Post(new{op="micOn",id,take});bool said=false;
  try{
   await Task.Run(()=>{
    int at=0;string before="";var start=DateTime.UtcNow;
    Action<short[]> write=s=>{if(mine!=prise)return;string t=Dictee.Ecrire(dir,s,words,before);if(t==""||mine!=prise)return;said=true;before=t.Length>200?t.Substring(t.Length-200):t;BeginInvoke(new Action(()=>{if(!IsDisposed&&mine==prise)Post(new{op="micText",id,value=t});}));};
    while(!k.Coupe&&(DateTime.UtcNow-start).TotalMinutes<15){
     if(k.Longueur-at>Dictee.Bloc+Dictee.Hz){var s=k.Lire(at);int cut=Dictee.Coupure(s);write(s.Take(cut).ToArray());at+=cut;}else Thread.Sleep(30);
    }
    k.Dispose();if(mine!=prise)return;
    BeginInvoke(new Action(()=>{if(!IsDisposed&&mine==prise)Post(new{op="micOff",id,take});}));
    for(var rest=k.Lire(at);rest.Length>0&&mine==prise;){int cut=Dictee.Coupure(rest);write(rest.Take(cut).ToArray());rest=rest.Skip(cut).ToArray();}
    if(!said&&mine==prise){var all=k.Lire(0);error=all.Length==0||all.All(v=>Math.Abs((int)v)<3)?"Le micro n’envoie aucun son. Vérifie le micro choisi dans Paramètres de Windows > Son, et son autorisation dans Confidentialité > Microphone.":"Je n’ai rien entendu. Parle un peu plus près du micro.";}
   });
  }catch(Exception e){error=e.Message;}
  finally{k.Dispose();if(micro==k)micro=null;}
  if(!IsDisposed)Post(new{op="micDone",id,take,error=mine==prise?error:""});
 }
 // The words Whisper should know: those of the user, the projects and their agents.
 string Words(string path,string own){
  var list=new List<string>{(own??"").Trim().TrimEnd('.',',')};
  try{list.AddRange(projects.Select(p=>p.name));if(!String.IsNullOrEmpty(path))list.AddRange(Agents.Scan(path).Select(a=>a.nom.Length>1?Char.ToUpper(a.nom[0])+a.nom.Substring(1):a.nom));}catch(IOException){}catch(UnauthorizedAccessException){}
  var text=new StringBuilder();foreach(string w in list.Where(w=>w!="").Distinct(StringComparer.OrdinalIgnoreCase)){if(text.Length+w.Length>600)break;text.Append(text.Length==0?"":", ").Append(w);}
  return text.Length==0?"":text+".";
 }
}
