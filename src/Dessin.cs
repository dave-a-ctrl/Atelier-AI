using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Threading;
using System.Threading.Tasks;
using System.Text.RegularExpressions;

// A drawing over a copy of a render. l: lines, in thousandths of the width of the picture.
// n: the note of a drawing, already laid out by the page.
public class Trait {public string c;public double w;public double[][] l;public Note n;}
public class Note {public double x,y,w,h,s,left,first,line;public string[] t;}
public static class Dessin {
 // Beyond this size the clients reduce the picture themselves.
 public const int Cote=2560;
 public static void Tracer(Graphics g,int width,Trait[] traits){
  g.SmoothingMode=SmoothingMode.AntiAlias;float k=width/1000f;
  foreach(var t in traits){
   if(t==null||t.l==null||!Regex.IsMatch(t.c??"","^#[0-9a-fA-F]{6}$"))continue;
   float w=Math.Max(2,(float)Math.Min(200,Math.Max(0,t.w))*k);
   foreach(bool edge in new[]{true,false})using(var pen=new Pen(edge?Color.FromArgb(128,0,0,0):ColorTranslator.FromHtml(t.c),edge?w*1.6f:w){StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round})
    foreach(var l in t.l){
     if(l==null||l.Length<2)continue;
     var p=Enumerable.Range(0,l.Length/2).Select(i=>new PointF((float)l[i*2]*k,(float)l[i*2+1]*k)).ToArray();
     if(p.Length==1)p=new[]{p[0],new PointF(p[0].X+.1f,p[0].Y)};
     g.DrawLines(pen,p);
    }
  }
  foreach(var t in traits)if(t!=null&&t.n!=null&&t.n.t!=null&&Regex.IsMatch(t.c??"","^#[0-9a-fA-F]{6}$"))Ecriteau(g,k,t.n,ColorTranslator.FromHtml(t.c));
 }
 static void Ecriteau(Graphics g,float k,Note n,Color color){
  float size=(float)Math.Min(60,Math.Max(4,n.s))*k,x=(float)n.x*k,y=(float)n.y*k,w=(float)n.w*k,h=(float)n.h*k,d=Math.Max(1,Math.Min(size*.7f,Math.Min(w,h)));
  using(var path=new GraphicsPath())using(var back=new SolidBrush(Color.FromArgb(235,20,22,27)))using(var pen=new Pen(color,Math.Max(1.5f,size*.12f)))using(var font=new Font("Segoe UI",size,FontStyle.Bold,GraphicsUnit.Pixel))using(var format=new StringFormat(StringFormat.GenericTypographic)){
   path.AddArc(x,y,d,d,180,90);path.AddArc(x+w-d,y,d,d,270,90);path.AddArc(x+w-d,y+h-d,d,d,0,90);path.AddArc(x,y+h-d,d,d,90,90);path.CloseFigure();g.FillPath(back,path);g.DrawPath(pen,path);
   g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAlias;format.FormatFlags|=StringFormatFlags.NoWrap;
   // The page gives the line on which the letters stand.
   float up=size*font.FontFamily.GetCellAscent(FontStyle.Bold)/font.FontFamily.GetEmHeight(FontStyle.Bold);
   for(int i=0;i<Math.Min(n.t.Length,30);i++){
    string text=n.t[i]??"";var at=new PointF(x+(float)n.left*k,y+(float)(n.first+i*n.line)*k-up);float wide=g.MeasureString(text,font,PointF.Empty,format).Width,room=w-2*(float)n.left*k;
    // The bold of Windows is a little wider than the one of the page.
    var keep=g.Save();g.TranslateTransform(at.X,at.Y);if(wide>room&&wide>0)g.ScaleTransform(room/wide,1);g.DrawString(text,font,Brushes.White,PointF.Empty,format);g.Restore(keep);
   }
  }
 }
 public static string Ecrire(string dir,string file,Trait[] traits,DateTime now){
  if(traits==null||traits.Length==0)throw new Refus("Le dessin est vide.");
  byte[] image=App.Jpeg(file,Cote,93,(g,b)=>Tracer(g,b.Width,traits));
  Directory.CreateDirectory(dir);
  // Plain names: no space and no accent, for every client.
  string name=Regex.Replace(Path.GetFileNameWithoutExtension(file).Normalize(System.Text.NormalizationForm.FormD),"[^A-Za-z0-9_-]+",m=>m.Value.All(c=>Char.GetUnicodeCategory(c)==System.Globalization.UnicodeCategory.NonSpacingMark)?"":"_");
  string to=Path.Combine(dir,now.ToString("yyyy-MM-dd_HH'h'mm'm'ss")+"_"+(name.Length>60?name.Substring(0,60):name)+"_annote.jpg");
  File.WriteAllBytes(to,image);
  foreach(var old in new DirectoryInfo(dir).GetFiles("*_annote.jpg").OrderByDescending(f=>f.LastWriteTimeUtc).Skip(60))try{old.Delete();}catch(IOException){}
  return to;
 }
}
partial class App {
 async void Ink(Msg m,Project p){
  string error="",made="",file=Local(m.value),dir=Path.Combine(BackupRoot(p.path),"Dessins");
  try{
   if(!ImageFile(file)||!File.Exists(file))throw new Refus("L’image n’existe plus.");
   var traits=json.Deserialize<Trait[]>(m.data??"");made=await Task.Run(()=>Dessin.Ecrire(dir,file,traits,DateTime.Now));
  }catch(Exception e){error=e is Refus?e.Message:"Le dessin n’a pas pu être préparé. "+e.Message;}
  if(!IsDisposed)Post(new{op="inked",m.id,m.value,file=made,error});
 }
 // Pasted alone, the path of a picture becomes an attached picture in both clients. Nothing is sent: the user presses Enter.
 async void Attach(Msg m,Session t){
  t.Send("\u001b[200~"+m.value+"\u001b[201~");
  await Task.Delay(700);Session now;
  if(!IsDisposed&&terms.TryGetValue(m.id,out now)&&now==t)t.Send("\u001b[200~"+Regex.Replace(m.data??"","[\\x00-\\x1f]"," ")+"\u001b[201~");
 }
}
