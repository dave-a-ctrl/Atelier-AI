using System;
using System.IO;
using System.Media;
using System.Text;

// The two sounds of the app, computed here: no audio file, no Windows notification.
public static class Chime {
 const int Rate=44100;
 static SoundPlayer player;
 // done rises, ask knocks twice then falls: they can be told apart without looking.
 static double[] Notes(string kind){return kind=="ask"?new[]{0,880.0,.17,880.0,.34,659.26}:new[]{0,783.99,.12,1174.66,.24,1567.98};}
 public static byte[] Wav(string kind,int volume){
  var notes=Notes(kind);var wave=new double[(int)(Rate*1.3)];double peak=0;
  for(int i=0;i<wave.Length;i++){
   for(int k=0;k<notes.Length;k+=2){
    double t=(double)i/Rate-notes[k],w=2*Math.PI*notes[k+1]*t;
    if(t<0)continue;
    wave[i]+=Math.Min(1,t/.006)*(Math.Sin(w)*Math.Exp(-5*t)+.3*Math.Sin(2*w)*Math.Exp(-8*t)+.1*Math.Sin(3*w)*Math.Exp(-12*t));
   }
   // No click at the end.
   wave[i]*=Math.Min(1,(wave.Length-1-i)/(Rate*.1));
   peak=Math.Max(peak,Math.Abs(wave[i]));
  }
  double v=Math.Max(0,Math.Min(100,volume))/100.0,gain=.7*v*v*Int16.MaxValue/peak;
  using(var ms=new MemoryStream())
  using(var w=new BinaryWriter(ms)){
   int size=wave.Length*2;
   w.Write(Encoding.ASCII.GetBytes("RIFF"));w.Write(36+size);w.Write(Encoding.ASCII.GetBytes("WAVEfmt "));w.Write(16);
   w.Write((short)1);w.Write((short)1);w.Write(Rate);w.Write(Rate*2);w.Write((short)2);w.Write((short)16);
   w.Write(Encoding.ASCII.GetBytes("data"));w.Write(size);
   foreach(double s in wave)w.Write((short)(s*gain));
   w.Flush();return ms.ToArray();
  }
 }
 public static void Play(string kind,int volume){
  if(volume<1)return;
  player=new SoundPlayer(new MemoryStream(Wav(kind,volume)));player.Play();
 }
}
