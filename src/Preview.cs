using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

// A separate browser with an empty profile, off screen. It never sees the user's Chrome, accounts or cookies.
public static class Preview {
 public class Vue {public string page="",langue="",format="",theme="",capture="",titre="",erreur="";public int debordement;}
 public class Lien {public string adresse="",page="";public int code;public string erreur="";}
 public class Bilan {public string dossier="",mode="Simulation dans un navigateur isolé";public List<Vue> vues=new List<Vue>();public int liens;public List<Lien> casses=new List<Lien>();}
 class Quiet:Form {
  protected override bool ShowWithoutActivation{get{return true;}}
  protected override CreateParams CreateParams{get{var p=base.CreateParams;p.ExStyle|=0x08000080;return p;}}
 }
 // Runs one piece of work in the isolated browser, then deletes its profile.
 public static void Host(Func<WebView2,string,Task> work,int seconds){
  Exception fail=null;string profile=Path.Combine(Path.GetTempPath(),"atelier-navigateur-"+Guid.NewGuid().ToString("N"));
  var t=new Thread(()=>{
   using(var f=new Quiet{ShowInTaskbar=false,FormBorderStyle=FormBorderStyle.None,StartPosition=FormStartPosition.Manual,Location=new Point(-32000,-32000),Size=new Size(1440,900)}){
    var web=new WebView2{Dock=DockStyle.Fill};f.Controls.Add(web);
    var limit=new System.Windows.Forms.Timer{Interval=seconds*1000};limit.Tick+=(s,e)=>{fail=new Refus("Délai dépassé dans le navigateur isolé.");f.Close();};limit.Start();
    f.Shown+=async(s,e)=>{try{await work(web,profile);}catch(Exception x){fail=x;}finally{limit.Stop();if(!f.IsDisposed)f.Close();}};
    Application.Run(f);web.Dispose();
   }
  });
  t.SetApartmentState(ApartmentState.STA);t.IsBackground=true;t.Start();t.Join();
  for(int n=0;n<12&&Directory.Exists(profile);n++){try{Directory.Delete(profile,true);}catch(IOException){Thread.Sleep(300);}catch(UnauthorizedAccessException){Thread.Sleep(300);}}
  if(fail!=null)throw fail is Refus?fail:new Refus("Navigateur isolé : "+fail.Message);
 }
 public static List<Lien> Broken(Dictionary<string,string> found){
  var bad=new List<Lien>();
  Parallel.ForEach(found.Take(150).ToList(),new ParallelOptions{MaxDegreeOfParallelism=6},kv=>{
   var r=Http.Send("HEAD",kv.Key,null,null,null,15,true);
   if(r.status==0||r.status>=400)r=Http.Send("GET",kv.Key,null,null,null,20,true,3000000);
   // Some sites refuse robots: only a missing page or a dead server counts as broken.
   if(r.status==0||r.status==404||r.status==410||r.status>=500)lock(bad)bad.Add(new Lien{adresse=kv.Key,page=kv.Value,code=r.status,erreur=r.error});
  });
  return bad.OrderBy(v=>v.adresse).ToList();
 }
 public static Bilan Run(string[] pages,string dir,int seconds=150){
  var urls=pages.Select(p=>{Uri u;if(!Uri.TryCreate(p,UriKind.Absolute,out u)||u.Scheme!="http"&&u.Scheme!="https")throw new Refus("Adresse invalide : "+p);return u.ToString();}).Distinct().Take(6).ToArray();
  if(urls.Length==0)throw new Refus("Indique au moins une page, par exemple l’accueil FR et l’accueil EN.");
  var b=new Bilan{dossier=dir};var found=new Dictionary<string,string>();
  Host((web,profile)=>Shoot(web,urls,dir,b,found,profile),seconds);
  b.liens=Math.Min(found.Count,150);b.casses=Broken(found);return b;
 }
 static async Task Shoot(WebView2 web,string[] urls,string dir,Bilan b,Dictionary<string,string> found,string profile){
  Directory.CreateDirectory(dir);
  await web.EnsureCoreWebView2Async(await CoreWebView2Environment.CreateAsync(null,profile));
  var core=web.CoreWebView2;core.Settings.AreDefaultScriptDialogsEnabled=false;core.IsMuted=true;
  core.NewWindowRequested+=(s,e)=>e.Handled=true;core.DownloadStarting+=(s,e)=>e.Cancel=true;core.PermissionRequested+=(s,e)=>e.State=CoreWebView2PermissionState.Deny;
  int n=0;
  foreach(string url in urls)foreach(bool mobile in new[]{false,true})foreach(bool dark in new[]{false,true}){
   var v=new Vue{page=url,format=mobile?"mobile":"ordinateur",theme=dark?"sombre":"clair"};b.vues.Add(v);
   await core.CallDevToolsProtocolMethodAsync("Emulation.setDeviceMetricsOverride",mobile?"{\"width\":390,\"height\":844,\"deviceScaleFactor\":2,\"mobile\":true}":"{\"width\":1440,\"height\":900,\"deviceScaleFactor\":1,\"mobile\":false}");
   await core.CallDevToolsProtocolMethodAsync("Emulation.setEmulatedMedia","{\"features\":[{\"name\":\"prefers-color-scheme\",\"value\":\""+(dark?"dark":"light")+"\"},{\"name\":\"prefers-reduced-motion\",\"value\":\"reduce\"}]}");
   // Each view starts without the choices saved by the previous one.
   await core.CallDevToolsProtocolMethodAsync("Storage.clearDataForOrigin","{\"origin\":\""+new Uri(url).GetLeftPart(UriPartial.Authority)+"\",\"storageTypes\":\"all\"}");
   var done=new TaskCompletionSource<string>();
   EventHandler<CoreWebView2NavigationCompletedEventArgs> end=(s,e)=>done.TrySetResult(e.IsSuccess&&e.HttpStatusCode<400?"":e.HttpStatusCode>0?"HTTP "+e.HttpStatusCode:e.WebErrorStatus.ToString());
   core.NavigationCompleted+=end;core.Navigate(url);
   if(await Task.WhenAny(done.Task,Task.Delay(25000))!=done.Task)v.erreur="Délai dépassé";else v.erreur=done.Task.Result;
   core.NavigationCompleted-=end;
   if(v.erreur!="")continue;
   await Task.Delay(700);
   var o=Store.Json().DeserializeObject(await web.ExecuteScriptAsync("({t:document.title,l:document.documentElement.lang||'',w:Math.max(0,document.documentElement.scrollWidth-innerWidth),a:[...document.querySelectorAll('a[href],img[src],link[rel=stylesheet],script[src]')].map(e=>e.currentSrc||e.href||e.src).filter(u=>/^https?:/.test(u)).map(u=>u.split('#')[0])})"));
   v.titre=Google.Str(o,"t");v.langue=Google.Str(o,"l");int over;int.TryParse(Google.Str(o,"w"),out over);v.debordement=over;
   foreach(string a in Google.List(o,"a").OfType<string>())if(!found.ContainsKey(a))found[a]=url;
   var shot=Store.Json().DeserializeObject(await core.CallDevToolsProtocolMethodAsync("Page.captureScreenshot","{\"format\":\"png\"}"));
   v.capture=Path.Combine(dir,(++n).ToString("00")+"_"+Regex.Replace(new Uri(url).AbsolutePath.Trim('/'),@"[^\w-]+","-").TrimEnd('-')+"_"+v.format+"_"+v.theme+".png");
   File.WriteAllBytes(v.capture,Convert.FromBase64String(Google.Str(shot,"data")));
  }
 }
}

// Runs the local form script with imitated Google services: the messages are read, never sent.
public static class Courriels {
 const string Fake=@"const sent=[];const fixed={getLastRow:1,getValues:[],getDisplayValues:[],getValue:'',tryLock:true,hasLock:true,getProperty:'simulation',getProperties:{},getEmail:ACCOUNT,getRemainingDailyQuota:100,getScriptTimeZone:'Europe/Paris'};
const any=()=>new Proxy(function(){},{get:(t,k)=>k===Symbol.toPrimitive?()=>'':k==='then'?undefined:k in fixed?()=>fixed[k]:any(),apply:()=>any()});
const SpreadsheetApp=any(),PropertiesService=any(),LockService=any(),CacheService=any(),Session=any(),ScriptApp=any(),DriveApp=any(),Logger=any();
const utf=b=>new TextDecoder().decode(Uint8Array.from(atob(b.replace(/-/g,'+').replace(/_/g,'/').replace(/\s/g,'')),c=>c.charCodeAt(0)));
const b64=v=>{let s='';for(const c of typeof v==='string'?new TextEncoder().encode(v):v)s+=String.fromCharCode(c&255);return btoa(s)};
const Utilities={Charset:{UTF_8:'UTF-8'},base64Encode:b64,base64EncodeWebSafe:v=>b64(v).replace(/\+/g,'-').replace(/\//g,'_'),base64Decode:v=>[...atob(v)].map(c=>c.charCodeAt(0)),getUuid:()=>'10000000-1000-4000-8000-100000000000'.replace(/[018]/g,c=>(c^crypto.getRandomValues(new Uint8Array(1))[0]&15>>c/4).toString(16)),sleep(){},formatDate:d=>new Date(d).toISOString(),newBlob:v=>({getDataAsString:()=>String(v),getBytes:()=>[...new TextEncoder().encode(String(v))],setName(){return this}})};
const mail=(to,subject,body,o)=>{const m=typeof to==='object'?to:Object.assign({to,subject,body},o);sent.push({to:String(m.to||''),from:String(m.from||''),replyTo:String(m.replyTo||''),subject:String(m.subject||''),text:String(m.body||''),html:String(m.htmlBody||'')})};
const MailApp={sendEmail:mail,getRemainingDailyQuota:()=>100},GmailApp={sendEmail:mail,createDraft:mail,getAliases:()=>[]};
const word=s=>s.replace(/=\?utf-8\?b\?([^?]*)\?=/gi,(m,b)=>utf(b));
const read=raw=>{const m={text:'',html:''},cut=t=>{const i=t.search(/\r?\n\r?\n/);return i<0?[t,'']:[t.slice(0,i),t.slice(i).trim()]},one=t=>{const [h,b]=cut(t),v=n=>((h.replace(/\r?\n[ \t]+/g,' ').match(new RegExp('^'+n+':\s*(.*)$','im'))||[])[1]||'').trim(),type=v('Content-Type'),edge=(type.match(/boundary=\W?([^\s;\x22]+)/i)||[])[1];if(edge)for(const p of b.split('--'+edge).slice(1,-1))one(p.trim());else{const s=/base64/i.test(v('Content-Transfer-Encoding'))?utf(b):b;if(/html/i.test(type))m.html=s;else m.text=s}return v},v=one(raw);
 sent.push(Object.assign(m,{to:v('To'),from:v('From'),replyTo:v('Reply-To'),subject:word(v('Subject'))}))};
const Gmail={Users:{Messages:{send:m=>{read(utf(m.raw));return{id:'simulation'}}},Drafts:{create:m=>{read(utf(m.message.raw));return{id:'simulation'}}}}};
const text=s=>({getContent:()=>String(s),setMimeType(){return this},setTitle(){return this},append(v){s+=v;return this}});
const ContentService={MimeType:{JSON:'JSON',TEXT:'TEXT'},createTextOutput:(s='')=>text(s)},HtmlService={createHtmlOutput:(s='')=>text(s),createHtmlOutputFromFile:n=>text(PAGES[n]||'')};
const UrlFetchApp={fetch(){throw Error('Réseau refusé pendant la simulation')}};
";
 public class Envoi {public string langue="",reponse="",erreur="";public List<object> courriels=new List<object>();public List<string> valide=new List<string>(),a_corriger=new List<string>();}
 public static object Run(Config c,Dictionary<string,string> scripts,Dictionary<string,string> pages,Dictionary<string,object> fields){
  var json=Store.Json();var all=new List<Envoi>();string seen=null;string visitor="visiteur@example.com";
  var forms=new[]{"fr","en"}.Select(l=>{
   var f=new Dictionary<string,object>{{"id",Guid.NewGuid().ToString()},{"email",visitor},{"objet","Autre"},{"demande","Message de simulation"},{"lang",l}};
   foreach(var kv in fields)if(kv.Key!="lang")f[kv.Key]=kv.Value;return f;}).ToArray();
  visitor=Convert.ToString(forms[0]["email"]);
  string code="(()=>{const ACCOUNT="+json.Serialize(c.pro)+",PAGES="+json.Serialize(pages)+";\n"+Fake+String.Join("\n;\n",scripts.OrderBy(v=>v.Key,StringComparer.Ordinal).Select(v=>v.Value))
   +"\n;return JSON.stringify("+json.Serialize(forms)+".map(f=>{sent.length=0;let r='',e='';try{const o=doPost({parameter:f,parameters:Object.fromEntries(Object.entries(f).map(([k,v])=>[k,[v]])),postData:{contents:JSON.stringify(f),type:'application/json'}});r=o&&o.getContent?String(o.getContent()):''}catch(x){e=String(x&&x.message||x)}return{r,e,sent:sent.slice()}}))})()";
  Preview.Host(async(web,profile)=>{
   await web.EnsureCoreWebView2Async(await CoreWebView2Environment.CreateAsync(null,profile));var core=web.CoreWebView2;core.Settings.AreDefaultScriptDialogsEnabled=false;
   await core.CallDevToolsProtocolMethodAsync("Network.enable","{}");await core.CallDevToolsProtocolMethodAsync("Network.emulateNetworkConditions","{\"offline\":true,\"latency\":0,\"downloadThroughput\":0,\"uploadThroughput\":0}");
   seen=await core.CallDevToolsProtocolMethodAsync("Runtime.evaluate",json.Serialize(new{expression=code,returnByValue=true,timeout=15000}));
  },45);
  var o=(Dictionary<string,object>)json.DeserializeObject(seen);object bad;
  if(o.TryGetValue("exceptionDetails",out bad)){object x;string why=Google.Str(bad,"text");if(((Dictionary<string,object>)bad).TryGetValue("exception",out x))why=Google.Str(x,"description").Split('\n')[0];throw new Refus("Le script local ne peut pas être simulé : "+why);}
  var rows=(object[])json.DeserializeObject(Google.Str(o["result"],"value"));
  for(int i=0;i<rows.Length;i++){
   var e=new Envoi{langue=Convert.ToString(forms[i]["lang"]),reponse=Google.Str(rows[i],"r"),erreur=Google.Str(rows[i],"e")};all.Add(e);bool en=e.langue=="en";
   Action<bool,string,string> t=(ok,yes,no)=>{if(ok)e.valide.Add(yes);else e.a_corriger.Add(no);};
   foreach(var m in Google.List(rows[i],"sent"))e.courriels.Add(new{a=Google.Str(m,"to")==visitor?"visiteur":"studio",objet=Google.Str(m,"subject"),reponse_a=Google.Str(m,"replyTo"),texte=Google.Str(m,"text").Length,html=Google.Str(m,"html").Length});
   var mine=Google.List(rows[i],"sent").Where(m=>Google.Str(m,"to")==visitor).ToList();
   t(mine.Count==1,"Une confirmation au visiteur",mine.Count+" confirmation(s) au visiteur"+(e.erreur!=""?" · "+e.erreur:e.reponse!=""?" · réponse "+e.reponse:""));
   if(mine.Count==0)continue;
   string html=Google.Str(mine[0],"html"),plain=Google.Str(mine[0],"text");
   t(plain.Trim().Length>20,"Texte de secours présent","Texte de secours absent");t(html!="","Version HTML présente","Version HTML absente");
   Func<string,string,List<string>> pick=(tag,attr)=>Regex.Matches(html,"(?i)<"+tag+@"\b[^>]*\b"+attr+@"=[""']([^""']+)").Cast<Match>().Select(v=>System.Net.WebUtility.HtmlDecode(v.Groups[1].Value)).ToList();
   var images=pick("img","src");var links=pick("a","href").Where(v=>v.StartsWith("http")).ToList();
   t(images.Count>0&&(c.signatureImage==""||images.Any(v=>v.Contains(c.signatureImage))),"Image de signature présente","Image de signature absente");
   if(c.url!=""){
    string site=Regex.Replace(c.url.TrimEnd('/'),@"\Ahttps?://","");var own=links.Concat(Regex.Matches(plain,@"https?://\S+").Cast<Match>().Select(v=>v.Value)).Where(v=>Regex.Replace(v,@"\Ahttps?://","").StartsWith(site)).ToList();
    var wrong=own.Where(v=>Regex.IsMatch(Regex.Replace(v,@"\Ahttps?://","").Substring(site.Length),@"\A/en(/|\z)")!=en).ToList();
    t(own.Count>0&&wrong.Count==0,"Liens du site en "+(en?"anglais":"français"),own.Count==0?"Aucun lien vers le site":"Liens dans la mauvaise langue : "+String.Join(", ",wrong));
   }
   var dead=Preview.Broken(links.Concat(images).Distinct().ToDictionary(v=>v,v=>e.langue));
   t(dead.Count==0,"Liens et image accessibles en ligne","Inaccessibles : "+String.Join(", ",dead.Select(v=>v.adresse+" ("+v.code+")")));
  }
  return new{conforme=all.All(v=>v.a_corriger.Count==0),mode="Simulation du fichier local, aucun courriel envoyé",resultats=all,limite="La réception et l’affichage dans les messageries restent à vérifier avec un envoi réel sur un compte de test."};
 }
}
