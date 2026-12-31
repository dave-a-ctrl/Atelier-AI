using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.Security.Cryptography;
using Map=System.Collections.Generic.Dictionary<string,object>;

public class Reply {public int status;public string type="",error="",url="";public byte[] data=new byte[0];public string Text{get{return Encoding.UTF8.GetString(data);}}}

public static class Http {
 static Http(){ServicePointManager.SecurityProtocol|=(SecurityProtocolType)3072;ServicePointManager.Expect100Continue=false;ServicePointManager.DefaultConnectionLimit=16;}
 public static Reply Send(string method,string url,string bearer=null,string body=null,string mime="application/json",int seconds=25,bool follow=false,int limit=60000000){
  var r=new Reply{url=url};
  try{
   var q=(HttpWebRequest)WebRequest.Create(url);
   q.Method=method;q.Timeout=q.ReadWriteTimeout=seconds*1000;q.AllowAutoRedirect=follow;q.UserAgent="AtelierAI";
   q.CachePolicy=new System.Net.Cache.RequestCachePolicy(System.Net.Cache.RequestCacheLevel.NoCacheNoStore);
   q.AutomaticDecompression=DecompressionMethods.GZip|DecompressionMethods.Deflate;
   if(bearer!=null)q.Headers["Authorization"]="Bearer "+bearer;
   if(body!=null){var b=Encoding.UTF8.GetBytes(body);q.ContentType=mime;using(var s=q.GetRequestStream())s.Write(b,0,b.Length);}
   else if(method=="POST"||method=="PUT")q.ContentLength=0;
   using(var p=(HttpWebResponse)q.GetResponse())Fill(r,p,limit);
  }catch(WebException e){
   var p=e.Response as HttpWebResponse;
   if(p!=null)using(p)Fill(r,p,limit);else r.error=e.Status==WebExceptionStatus.Timeout?"Délai dépassé":e.Message;
  }catch(UriFormatException){r.error="Adresse invalide";}
  catch(IOException e){r.error=e.Message;}
  return r;
 }
 static void Fill(Reply r,HttpWebResponse p,int limit){
  r.status=(int)p.StatusCode;r.type=(p.ContentType??"").Split(';')[0].Trim().ToLowerInvariant();r.url=p.ResponseUri.ToString();
  using(var s=p.GetResponseStream())using(var m=new MemoryStream()){
   var b=new byte[65536];int n;
   while(s!=null&&(n=s.Read(b,0,b.Length))>0){m.Write(b,0,n);if(m.Length>limit){r.error="Réponse trop volumineuse";break;}}
   r.data=m.ToArray();
  }
 }
}

// Official Google APIs, one consent per account. The access token stays in memory.
public class Google {
 public static string Auth="https://accounts.google.com/o/oauth2/v2/auth",Token="https://oauth2.googleapis.com/token",User="https://openidconnect.googleapis.com/v1/userinfo",
  Script="https://script.googleapis.com/v1",Mail="https://gmail.googleapis.com/gmail/v1",Search="https://www.googleapis.com/webmasters/v3",Inspect="https://searchconsole.googleapis.com/v1";
 const string Base="openid email https://www.googleapis.com/auth/gmail.settings.basic https://www.googleapis.com/auth/webmasters.readonly";
 public const string Reading=Base+" https://www.googleapis.com/auth/script.projects.readonly https://www.googleapis.com/auth/script.deployments.readonly";
 public const string Writing=Base+" https://www.googleapis.com/auth/script.projects https://www.googleapis.com/auth/script.deployments";
 public readonly string account;string access;public string scopes="";
 public Google(string mail){account=(mail??"").Trim().ToLowerInvariant();}
 static string Name(string mail){return "google/"+mail;}
 static object Get(object m,string k){object v;var d=m as Map;return d!=null&&d.TryGetValue(k,out v)?v:null;}
 public static string Str(object m,string k){return Convert.ToString(Get(m,k)??"");}
 public static object[] List(object m,string k){return Get(m,k) as object[]??new object[0];}
 static object Parse(string text){try{return Store.Json().DeserializeObject(text);}catch(ArgumentException){return null;}catch(InvalidOperationException){return null;}}
 static string Form(params string[] kv){return String.Join("&",Enumerable.Range(0,kv.Length/2).Select(i=>kv[2*i]+"="+Uri.EscapeDataString(kv[2*i+1])));}
 public static bool Connected(string mail){return !String.IsNullOrEmpty(mail)&&Secrets.Get(Name(mail.Trim().ToLowerInvariant()))!=null;}
 public static void Forget(string mail){
  mail=mail.Trim().ToLowerInvariant();var saved=Parse(Secrets.Get(Name(mail))??"");
  if(saved!=null)Http.Send("POST","https://oauth2.googleapis.com/revoke",null,Form("token",Str(saved,"refresh")),"application/x-www-form-urlencoded",10);
  Secrets.Delete(Name(mail));
 }
 static string Url(byte[] b){return Convert.ToBase64String(b).TrimEnd('=').Replace('+','-').Replace('/','_');}
 static string Random(){var b=new byte[32];using(var g=RandomNumberGenerator.Create())g.GetBytes(b);return Url(b);}
 // Consent in the browser, answer on a local port. The account given by Google must be the expected one.
 public static string Connect(string mail,string client,string secret,bool write,Action<string> open,int seconds=300){
  mail=(mail??"").Trim().ToLowerInvariant();client=(client??"").Trim();secret=(secret??"").Trim();
  if(!mail.Contains("@"))throw new Refus("Renseigne d’abord l’adresse du compte Google professionnel.");
  if(client==""){
   var saved=Parse(Secrets.Get(Name(mail))??"");client=Str(saved,"client");secret=Str(saved,"secret");
   if(client=="")throw new Refus("Indique l’identifiant client OAuth créé dans Google Cloud (type « Application de bureau »).");
  }
  var listener=new TcpListener(IPAddress.Loopback,0);listener.Start();
  try{
   string back="http://127.0.0.1:"+((IPEndPoint)listener.LocalEndpoint).Port,state=Random(),verifier=Random(),code=null;
   using(var sha=SHA256.Create())open(Auth+"?"+Form("client_id",client,"redirect_uri",back,"response_type","code","scope",write?Writing:Reading,"state",state,"code_challenge",Url(sha.ComputeHash(Encoding.ASCII.GetBytes(verifier))),
    "code_challenge_method","S256","access_type","offline","prompt","consent","login_hint",mail));
   var end=DateTime.UtcNow.AddSeconds(seconds);
   while(code==null){
    if(DateTime.UtcNow>end)throw new Refus("Connexion Google non terminée. Relance « Connecter ».");
    if(!listener.Pending()){System.Threading.Thread.Sleep(120);continue;}
    using(var socket=listener.AcceptTcpClient())using(var stream=socket.GetStream()){
     stream.ReadTimeout=3000;string line="";
     try{line=new StreamReader(stream,Encoding.ASCII,false,1024,true).ReadLine()??"";}catch(IOException){continue;}
     var m=Regex.Match(line,@"^GET /\?(\S*) ");
     var args=m.Success?m.Groups[1].Value.Split('&').Select(v=>v.Split(new[]{'='},2)).Where(v=>v.Length==2).GroupBy(v=>v[0]).ToDictionary(g=>g.Key,g=>Uri.UnescapeDataString(g.First()[1])):new Dictionary<string,string>();
     // Another page may call this port: only the answer to this request counts.
     bool mine=args.ContainsKey("state")&&args["state"]==state;
     var html=Encoding.UTF8.GetBytes("<!doctype html><meta charset=utf-8><p style='font:18px Segoe UI;margin:3em'>"+(mine?"Réponse reçue. Tu peux fermer cet onglet et revenir dans Atelier AI.":"Requête ignorée.")+"</p>");
     var head=Encoding.ASCII.GetBytes("HTTP/1.1 "+(mine?"200 OK":"404 Not Found")+"\r\nContent-Type: text/html; charset=utf-8\r\nContent-Length: "+html.Length+"\r\nConnection: close\r\n\r\n");
     try{stream.Write(head,0,head.Length);stream.Write(html,0,html.Length);}catch(IOException){}
     if(!mine)continue;
     if(!args.ContainsKey("code"))throw new Refus("Google a refusé la connexion"+(args.ContainsKey("error")?" ("+args["error"]+")":"")+".");
     code=args["code"];
    }
   }
   var r=Http.Send("POST",Token,null,Form("code",code,"client_id",client,"client_secret",secret,"redirect_uri",back,"grant_type","authorization_code","code_verifier",verifier),"application/x-www-form-urlencoded");
   var t=Parse(r.Text);string refresh=Str(t,"refresh_token");
   if(r.status!=200||refresh=="")throw new Refus("Échange OAuth refusé par Google"+Why(r)+".");
   string seen=Str(Parse(Http.Send("GET",User,Str(t,"access_token")).Text),"email").ToLowerInvariant();
   if(seen!=mail)throw new Refus("Mauvais compte : "+(seen==""?"identité illisible":seen)+" au lieu de "+mail+". Rien n’a été enregistré.");
   Secrets.Set(Name(mail),mail,Store.Json().Serialize(new{client,secret,refresh,scopes=Str(t,"scope")}));
   return seen;
  }finally{listener.Stop();}
 }
 static string Why(Reply r){
  if(r.error!="")return " ("+r.error+")";
  var o=Parse(r.Text);var e=Get(o,"error");string m=e is Map?Str(e,"message"):Str(o,"error_description");
  if(m=="")m=e as string??"";
  return " (HTTP "+r.status+(m==""?"":" · "+Secrets.Clean(m.Length>220?m.Substring(0,220):m))+")";
 }
 string Bearer(){
  if(access!=null)return access;
  if(account=="")throw new Refus("À configurer : aucun compte Google professionnel choisi pour ce projet.");
  var saved=Parse(Secrets.Get(Name(account))??"");
  if(saved==null)throw new Refus("Fonction indisponible : l’API Google n’est pas connectée pour "+account+". Dans Connexions → Google, saisis l’identifiant OAuth puis « Connecter ». Sinon, passe par Chrome.");
  var r=Http.Send("POST",Token,null,Form("client_id",Str(saved,"client"),"client_secret",Str(saved,"secret"),"refresh_token",Str(saved,"refresh"),"grant_type","refresh_token"),"application/x-www-form-urlencoded");
  var t=Parse(r.Text);
  if(r.status!=200)throw new Refus((r.Text.Contains("invalid_grant")?"Intervention requise : l’accès Google a expiré ou a été révoqué. Reconnecte "+account:"Google ne répond pas correctement")+Why(r)+".");
  scopes=Str(t,"scope");if(scopes=="")scopes=Str(saved,"scopes");
  string token=Str(t,"access_token"),seen=Str(Parse(Http.Send("GET",User,token).Text),"email").ToLowerInvariant();
  if(seen!=account)throw new Refus("Identité différente : "+(seen==""?"illisible":seen)+" au lieu de "+account+". Action bloquée.");
  return access=token;
 }
 public object Call(string method,string url,object body=null){
  var r=Http.Send(method,url,Bearer(),body==null?null:Store.Json().Serialize(body));
  if(r.status<200||r.status>299)throw new Refus((r.status==403?"Accès refusé par Google. Vérifie que l’API est activée et que le compte a les droits":r.status==404?"Introuvable chez Google. Vérifie l’identifiant":"Échec Google")+Why(r)+".");
  return Parse(r.Text)??new Map();
 }
 public string Identity(){Bearer();return account;}
 public bool CanWriteScript{get{Bearer();return scopes.Split(' ').Contains("https://www.googleapis.com/auth/script.projects");}}
 public object[] SendAs(){return List(Call("GET",Mail+"/users/me/settings/sendAs"),"sendAs");}
}

// Apps Script: always the existing deployment, so that its /exec address never changes.
public class AppsScript {
 readonly Config c;readonly Google g;readonly string home;
 public AppsScript(Config config,string copies){
  c=config;g=new Google(c.pro);home=Path.Combine(copies,"AppsScript");
  if(!Regex.IsMatch(c.script,@"\A[\w-]{20,}\z"))throw new Refus("À configurer : identifiant du projet Apps Script.");
 }
 string Url{get{return Google.Script+"/projects/"+c.script;}}
 class Part {public string name="",type="",source="";}
 List<Part> Remote(string version=null){
  return Google.List(g.Call("GET",Url+"/content"+(version==null?"":"?versionNumber="+version)),"files").Select(f=>new Part{name=Google.Str(f,"name"),type=Google.Str(f,"type"),source=Google.Str(f,"source")}).ToList();
 }
 static string Line(string s){return (s??"").Replace("\r\n","\n").TrimEnd('\n');}
 static string Print(List<Part> parts){return Store.Sha(Encoding.UTF8.GetBytes(String.Join("\0",parts.OrderBy(p=>p.name,StringComparer.Ordinal).Select(p=>p.name+"\0"+p.type+"\0"+Line(p.source)))));}
 // Works without any Google account: only the local files are read.
 public static object Simulate(Config c,Dictionary<string,object> fields){
  var s=new AppsScript(c);var parts=s.Local();
  return Courriels.Run(c,parts.Where(p=>p.type=="SERVER_JS").ToDictionary(p=>p.name,p=>p.source),parts.Where(p=>p.type=="HTML").ToDictionary(p=>p.name,p=>p.source),fields);
 }
 AppsScript(Config config){c=config;}
 List<Part> Local(){
  if(!Directory.Exists(c.scriptDossier))throw new Refus("À configurer : dossier local des fichiers Apps Script.");
  var parts=new List<Part>();
  foreach(var f in new DirectoryInfo(c.scriptDossier).GetFiles()){
   string e=f.Extension.ToLowerInvariant(),n=Path.GetFileNameWithoutExtension(f.Name);
   string type=e==".gs"||e==".js"?"SERVER_JS":e==".html"?"HTML":f.Name.ToLowerInvariant()=="appsscript.json"?"JSON":null;
   if(type!=null)parts.Add(new Part{name=n,type=type,source=File.ReadAllText(f.FullName,Encoding.UTF8)});
  }
  if(parts.Count==0)throw new Refus("Aucun fichier .gs, .html ou appsscript.json dans "+c.scriptDossier);
  return parts;
 }
 object Deployment(){if(c.deploiement=="")throw new Refus("À configurer : identifiant du déploiement existant.");return g.Call("GET",Url+"/deployments/"+Uri.EscapeDataString(c.deploiement));}
 static string Exec(object d){foreach(var e in Google.List(d,"entryPoints")){object w;if(((Map)e).TryGetValue("webApp",out w)&&Google.Str(w,"url")!="")return Google.Str(w,"url");}return "";}
 static string Number(object d){object k;return ((Map)d).TryGetValue("deploymentConfig",out k)?Google.Str(k,"versionNumber"):"";}
 public object State(){
  var meta=g.Call("GET",Url);var versions=Google.List(g.Call("GET",Url+"/versions?pageSize=50"),"versions");var d=c.deploiement==""?null:Deployment();
  return new{compte=g.account,titre=Google.Str(meta,"title"),modifiable=g.CanWriteScript,versions=versions.OrderByDescending(v=>Num(v)).Take(12).Select(v=>new{version=Num(v),description=Google.Str(v,"description"),date=Google.Str(v,"createTime")}).ToArray(),
   deploiement=d==null?null:new{id=c.deploiement,version=Number(d),url=Exec(d)}};
 }
 static int Num(object v){int n;return int.TryParse(Google.Str(v,"versionNumber"),out n)?n:0;}
 public object Compare(){
  var far=Remote();var near=Local();
  return new{empreinte_distante=Print(far),identique=near.All(p=>far.Any(q=>q.name==p.name&&q.type==p.type&&Line(q.source)==Line(p.source))),
   fichiers=near.Select(p=>{var q=far.Find(v=>v.name==p.name&&v.type==p.type);return new{p.name,p.type,etat=q==null?"nouveau":Line(q.source)==Line(p.source)?"identique":"différent",difference=q==null?"":First(Line(q.source),Line(p.source))};}).ToArray(),
   distants_seulement=far.Where(q=>!near.Any(p=>p.name==q.name&&p.type==q.type)).Select(q=>q.name).ToArray()};
 }
 static string First(string a,string b){
  var x=a.Split('\n');var y=b.Split('\n');
  for(int i=0;i<Math.Max(x.Length,y.Length);i++){string u=i<x.Length?x[i]:"",v=i<y.Length?y[i]:"";if(u!=v)return "ligne "+(i+1)+" · actif : "+Cut(u)+" · local : "+Cut(v);}
  return "";
 }
 static string Cut(string s){s=Secrets.Clean(s.Trim());return s.Length>140?s.Substring(0,140)+"…":s;}
 // expected is the print given by Compare: another change made in the meantime stops the update.
 public object Update(string expected,string description){
  var far=Remote();string print=Print(far);
  if(String.IsNullOrEmpty(expected))throw new Refus("Compare d’abord le code actif au fichier local, puis transmets empreinte_distante.");
  if(!String.Equals(print,expected,StringComparison.OrdinalIgnoreCase))throw new Refus("Modification concurrente : le code actif a changé depuis la comparaison. Compare de nouveau avant d’écrire.");
  var before=Deployment();string url=Exec(before),old=Number(before);
  if(url==""||old=="")throw new Refus("Le déploiement ciblé n’est pas une application web versionnée. Aucune modification.");
  var near=Local();
  // The API replaces the whole project: files that exist only online are kept.
  var next=near.Concat(far.Where(q=>!near.Any(p=>p.name==q.name&&p.type==q.type))).ToList();
  if(!next.Any(p=>p.type=="JSON"&&p.name=="appsscript"))throw new Refus("Manifeste appsscript.json absent.");
  Directory.CreateDirectory(home);
  string saved=Path.Combine(home,DateTime.Now.ToString("yyyy-MM-dd_HHmmss_fff")+"_avant-V"+old+".json");
  File.WriteAllText(saved,Store.Json().Serialize(new{script=c.script,deploiement=c.deploiement,version=old,empreinte=print,files=far}),new UTF8Encoding(false));
  g.Call("PUT",Url+"/content",new{files=next});
  if(Print(Remote())!=Print(next))throw new Refus("Le code relu diffère du code envoyé. Déploiement laissé en version "+old+". Copie : "+saved);
  string version=Google.Str(g.Call("POST",Url+"/versions",new{description=description??"Atelier AI"}),"versionNumber");
  if(version=="")throw new Refus("Version non créée. Déploiement laissé en version "+old+".");
  return Point(version,old,url,saved);
 }
 object Point(string version,string old,string url,string saved){
  g.Call("PUT",Url+"/deployments/"+Uri.EscapeDataString(c.deploiement),new{deploymentConfig=new{scriptId=c.script,versionNumber=int.Parse(version),manifestFileName="appsscript",description="Atelier AI · V"+version}});
  var after=Deployment();
  if(Exec(after)!=url||Number(after)!=version)throw new Refus("Contrôle après déploiement en échec : version "+Number(after)+", adresse "+Exec(after)+". Version précédente : "+old+".");
  return new{version,version_precedente=old,url,url_inchangee=true,copie=saved};
 }
 public object Restore(string version){
  int n;var before=Deployment();string old=Number(before),url=Exec(before);
  if(!int.TryParse(version,out n)||n<1)throw new Refus("Indique le numéro de la version à remettre en service.");
  if(!Google.List(g.Call("GET",Url+"/versions?pageSize=200"),"versions").Any(v=>Num(v)==n))throw new Refus("Version "+n+" introuvable.");
  if(url=="")throw new Refus("Le déploiement ciblé n’est pas une application web.");
  if(old==n.ToString())return new{version=old,url,inchange=true};
  return Point(n.ToString(),old,url,null);
 }
}

public static class Seo {
 public static object Read(Config c,string from,string to,string dimension,string page){
  if(c.propriete=="")throw new Refus("À configurer : propriété Search Console.");
  var g=new Google(c.pro);string site=Google.Search+"/sites/"+Uri.EscapeDataString(c.propriete);
  DateTime a,b;var style=System.Globalization.CultureInfo.InvariantCulture;
  if(!DateTime.TryParseExact(to,"yyyy-MM-dd",style,System.Globalization.DateTimeStyles.None,out b))b=DateTime.UtcNow.Date.AddDays(-2);
  if(!DateTime.TryParseExact(from,"yyyy-MM-dd",style,System.Globalization.DateTimeStyles.None,out a))a=b.AddDays(-27);
  if(a>b)throw new Refus("La date de début suit la date de fin.");
  if(!new[]{"query","page","country","device","date"}.Contains(dimension))dimension="query";
  string start=a.ToString("yyyy-MM-dd"),end=b.ToString("yyyy-MM-dd");
  Func<string[],int,object[]> ask=(dims,n)=>Google.List(g.Call("POST",site+"/searchAnalytics/query",new{startDate=start,endDate=end,dimensions=dims,rowLimit=n,dataState="final"}),"rows");
  var total=ask(new string[0],1).FirstOrDefault();var days=ask(new[]{"date"},500);var rows=ask(new[]{dimension},50);
  string last=days.Select(Key).OrderBy(v=>v).LastOrDefault();
  var maps=Google.List(g.Call("GET",site+"/sitemaps"),"sitemap").Select(s=>new{adresse=Google.Str(s,"path"),lu=Google.Str(s,"lastDownloaded"),erreurs=Google.Str(s,"errors"),avertissements=Google.Str(s,"warnings")}).ToArray();
  object index=null;
  if(!String.IsNullOrEmpty(page)){
   object r;var x=g.Call("POST",Google.Inspect+"/urlInspection/index:inspect",new{inspectionUrl=page,siteUrl=c.propriete,languageCode="fr"}) as Map;
   object s=null;if(x!=null&&x.TryGetValue("inspectionResult",out r)&&((Map)r).TryGetValue("indexStatusResult",out s)){}
   index=new{page,verdict=Google.Str(s,"verdict"),couverture=Google.Str(s,"coverageState"),derniere_exploration=Google.Str(s,"lastCrawlTime"),canonique=Google.Str(s,"googleCanonical")};
  }
  return new{propriete=c.propriete,compte=g.account,nature="mesures",periode=new{debut=start,fin=end},derniere_date_disponible=last??"aucune donnée",
   total=total==null?null:Row(total,false),dimension,lignes=rows.Select(r=>Row(r,true)).ToArray(),sitemaps=maps,indexation=index,
   limites=new[]{"Données définitives uniquement, publiées par Google avec deux à trois jours de décalage.","Les requêtes rares sont masquées : la somme des lignes peut être inférieure au total.","50 premières lignes. L’absence de données ne prouve pas l’absence d’indexation."},
   recommandations="À formuler séparément et à présenter comme des hypothèses, pas comme des mesures."};
 }
 static string Key(object r){return Convert.ToString(Google.List(r,"keys").FirstOrDefault()??"");}
 static object Row(object r,bool key){return new{cle=key?Key(r):"",clics=Google.Str(r,"clicks"),impressions=Google.Str(r,"impressions"),ctr=Google.Str(r,"ctr"),position=Google.Str(r,"position")};}
}
