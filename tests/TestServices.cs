using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Collections.Generic;
using System.Diagnostics;
using Map=System.Collections.Generic.Dictionary<string,object>;

// Everything here is local: imitated Google and web servers, a temporary repository, a local SFTP server. No account, no model.
class TestServices {
 static void Check(bool ok,string name){if(!ok)throw new Exception(name);}
 static string Refused(Action fn,string contains){
  try{fn();}catch(Refus e){Check(e.Message.IndexOf(contains,StringComparison.OrdinalIgnoreCase)>=0,"motif : "+e.Message+" / "+contains);return e.Message;}
  throw new Exception("Aurait dû être refusé : "+contains);
 }
 static HttpListener web;static string origin;
 static readonly Dictionary<string,Func<string,string,object[]>> routes=new Dictionary<string,Func<string,string,object[]>>();
 static readonly List<string> calls=new List<string>();
 static void Serve(){
  for(int port=48211;;port++){web=new HttpListener();web.Prefixes.Add("http://localhost:"+port+"/");try{web.Start();origin="http://localhost:"+port;break;}catch(HttpListenerException){if(port>48260)throw;}}
  new Thread(()=>{while(web.IsListening)try{
   var x=web.GetContext();ThreadPool.QueueUserWorkItem(o=>{try{
    string body=new StreamReader(x.Request.InputStream,Encoding.UTF8).ReadToEnd(),key=x.Request.HttpMethod+" "+Uri.UnescapeDataString(x.Request.Url.AbsolutePath);lock(calls)calls.Add(key);
    if(x.Request.HttpMethod=="HEAD")key="GET"+key.Substring(4);
    Func<string,string,object[]> f;var r=routes.TryGetValue(key,out f)?f(body,x.Request.Url.Query):new object[]{404,"text/plain","absent"};
    x.Response.StatusCode=(int)r[0];x.Response.ContentType=(string)r[1];var b=r[2] as byte[]??Encoding.UTF8.GetBytes(r[2] as string??Store.Json().Serialize(r[2]));
    x.Response.ContentLength64=b.Length;if(x.Request.HttpMethod!="HEAD")x.Response.OutputStream.Write(b,0,b.Length);x.Response.Close();}catch(Exception){}});
  }catch(Exception){}}){IsBackground=true}.Start();
 }
 static object[] J(object v){return new object[]{200,"application/json",v};}
 static object[] H(string v){return new object[]{200,"text/html; charset=utf-8",v};}
 static string root,project,data;
 static Ran Tool(string verb,string client,string session,string input){
  return Proc.Run(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"AtelierOutils.exe"),new[]{verb,"--donnees",data,"--projet",project,"--client",client,"--session",session},input,null,40);
 }
 static object Ask(string client,string session,string name,object args,out bool bad){
  var json=Store.Json();
  var r=Tool("mcp",client,session,"{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"initialize\",\"params\":{\"protocolVersion\":\"2025-06-18\"}}\n{\"jsonrpc\":\"2.0\",\"method\":\"notifications/initialized\"}\n"+json.Serialize(new{jsonrpc="2.0",id=2,method="tools/call",@params=new{name,arguments=args}})+"\n");
  var lines=r.output.Trim().Split('\n');Check(lines.Length==2,"mcp "+r.All);
  var m=(Map)((Map)json.DeserializeObject(lines[1]))["result"];bad=(bool)m["isError"];string text=Google.Str(Google.List(m,"content")[0],"text");
  return bad?text:json.DeserializeObject(text);
 }
 // The release of GitHub is imitated: nothing leaves this PC.
 static void Update_(){
  string pack=Environment.GetEnvironmentVariable("ATELIER_TEST_PAQUET"),folder=Path.Combine(root,"recu"),name="Atelier-AI-v"+App.Release+"-win-x64.zip";
  if(String.IsNullOrEmpty(pack)){Console.WriteLine("Ignoré : paquet de publication absent");return;}
  byte[] zip=File.ReadAllBytes(pack);string sha;using(var h=System.Security.Cryptography.SHA256.Create())sha=BitConverter.ToString(h.ComputeHash(zip)).Replace("-","").ToLowerInvariant();
  Updater.Api=origin+"/latest";Updater.Assets=origin+"/download/";
  string digest="sha256:"+sha,url=origin+"/download/"+name,tag="v"+App.Release;
  routes["GET /latest"]=(b,q)=>J(new{tag_name=tag,published_at="2027-01-02T10:00:00Z",assets=new object[]{new{name="autre.zip"},new{name,browser_download_url=url,digest}}});
  routes["GET /download/"+name]=(b,q)=>new object[]{200,"application/zip",zip};
  var f=Updater.Online("0.4.0");Check(f.state=="new"&&f.version==App.Release&&f.sha==sha&&f.date=="02/01/2027","publiée "+f.state+f.reason+f.date);
  Check(Updater.Online(App.Release).state=="none"&&Updater.Online("99.0.0").state=="none","déjà à jour");
  string home=Directory.CreateDirectory(Path.Combine(root,"Programme")).FullName+"\\";Check(Updater.Find(home,"0.4.0").url==url,"sans dossier Source");
  Check(Updater.Download(f,folder)==folder&&Updater.Strangers(folder).Length==0&&File.Exists(Path.Combine(folder,@"lib\package\lib\xterm.js")),"archive complète : "+String.Join(",",Updater.Strangers(folder)));
  File.WriteAllText(Path.Combine(folder,"photo.jpg"),"x");Check(Updater.Strangers(folder).Single()=="photo.jpg","autre fichier dans le dossier");
  Action<string> bad=text=>{string said="";try{Updater.Download(f,folder);}catch(Exception e){said=e.Message;}Check(said.Contains(text),"refus attendu "+text+" : "+said);};
  f.version="9.9.9";bad("incomplète");f.version=App.Release;
  zip=zip.Take(zip.Length-1).ToArray();bad("empreinte");
  f.url=origin+"/download/absent.zip";bad("404");
  url="https://example.com/"+name;Check(Updater.Online("0.4.0").state=="unknown","autre adresse");
  url=origin+"/download/"+name;digest="";Check(Updater.Online("0.4.0").state=="unknown","sans empreinte");
  tag="essai";Check(Updater.Online("0.4.0").state=="unknown","numéro illisible");
  routes["GET /latest"]=(b,q)=>new object[]{403,"text/plain",""};Check(Updater.Online("0.4.0").reason.Contains("limite"),"limite");
  Updater.Api="http://localhost:9/";Check(Updater.Online("0.4.0").state=="unknown","hors ligne");
  Console.WriteLine("OK GitHub simulé : version, empreinte, adresse, archive incomplète, hors ligne, dossier partagé");
 }
 // Groups run in separate processes at the same time: each has its own folder, port and vault name.
 static void Main(string[] args){
  string group=args.Length>0?args[0]:"";Proc.Plain();Secrets.Prefix="AtelierAI-Tests/";
  var tmp=Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),"atelier-services-"+Guid.NewGuid().ToString("N")));root=tmp.FullName;
  data=Path.Combine(root,"Tests");project=Path.Combine(root,"Projet été");Directory.CreateDirectory(project);Directory.CreateDirectory(data);Store.Root=Path.Combine(data,"Partage");
  Site.Waits=new[]{1,1,1};Services.Retry=50;
  try{
   Serve();
   if(group!="donnees"&&group!="google"&&group!="site")Store.Save(new Config{path=project,lier=true,pro="pro@test.fr",envoi="contact@test.fr"});
   if(group==""||group=="donnees"){Rights();Vault_();Journal();Files();Profiles();}
   if(group==""||group=="google"){Secrets.Delete("google/pro@test.fr");Store.Save(new Config{path=project,pro="pro@test.fr",envoi="contact@test.fr"});GoogleApi();Pages();}
   if(group==""||group=="depot")GitRepo();
   if(group==""||group=="apercu"){Isolated();Mails();}
   if(group==""||group=="maj")Update_();
   if(group==""||group=="site"){Store.Save(new Config{path=project});Sftp();}
  }finally{
   web.Stop();if(group==""||group=="google")Secrets.Delete("google/pro@test.fr");if(group==""||group=="donnees")Secrets.Delete("essai");
   for(int n=0;n<10;n++)try{foreach(var f in tmp.GetFiles("*",SearchOption.AllDirectories))f.Attributes=FileAttributes.Normal;tmp.Delete(true);break;}catch(IOException){Thread.Sleep(300);}catch(UnauthorizedAccessException){Thread.Sleep(300);}
  }
 }
 static void Rights(){
  Check(Store.Covers("www","www/en/a.html")&&!Store.Covers("www","www2/a")&&Store.Covers("google.com","https://mail.google.com/mail/u/0")&&!Store.Covers("google.com","https://google.com.pirate.fr/")&&!Store.Covers("www",""),"portée");
  Refused(()=>Store.Covers("www","www/../prive"),"refusé");Refused(()=>Store.Covers("www","www/%2e%2e/prive"),"refusé");
  Store.Save(new Config{path=project,lier=true,pro="pro@test.fr",envoi="contact@test.fr"});
  bool bad;var no=Ask("codex","X1","atelier_acces",new{service="ovh",action="lecture",cible="www"},out bad);Check(bad&&((string)no).Contains("absente"),"sans droit");
  Ask("codex","X1","atelier_acces",new{service="ovh",action="lecture",cible="www"},out bad);
  Check(Store.Journal(project).Count(o=>o.type=="autorisation"&&o.etat=="bloque")==1,"une seule demande");
  var d=Store.Grant(new Droit{projet=project,client="codex",service="ovh",action="lecture",portee="www"});
  Ask("codex","X2","atelier_acces",new{service="ovh",action="lecture",cible="www/a.jpg"},out bad);Check(!bad,"accordé");
  Ask("claude","C2","atelier_acces",new{service="ovh",action="lecture",cible="www/a.jpg"},out bad);Check(bad,"autre client");
  Ask("codex","X2","atelier_acces",new{service="ovh",action="publication",cible="www/a.jpg"},out bad);Check(bad,"autre action");
  int asked=Store.Journal(project).Count;var vain=Ask("claude","C2","atelier_search_console",new{},out bad);Check(bad&&((string)vain).Contains("À configurer")&&Store.Journal(project).Count==asked,"aucun droit demandé pour un service non configuré");
  Store.Revoke(d.id);Ask("codex","X3","atelier_acces",new{service="ovh",action="lecture",cible="www/a.jpg"},out bad);Check(bad,"révoqué dans une nouvelle session");
  Store.Grant(new Droit{projet=project,service="github",action="lecture",expire=DateTime.UtcNow.AddMinutes(-1).ToString("o")});Check(!Store.Allowed(project,"claude","github","","x","lecture"),"expiré");
  Store.Grant(new Droit{projet=project,service="gmail",action="modification"});
  var wrong=Ask("claude","C3","atelier_acces",new{service="gmail",action="modification",cible="signature",compte_observe="perso@test.fr"},out bad);Check(bad&&((string)wrong).Contains("Mauvais compte"),"mauvais compte");
  Ask("claude","C3","atelier_acces",new{service="gmail",action="modification",cible="signature"},out bad);Check(bad,"compte non lu");
  Ask("claude","C3","atelier_acces",new{service="gmail",action="modification",cible="signature",compte_observe="Pro@test.fr"},out bad);Check(!bad,"bon compte");
  Console.WriteLine("OK droits, portée, révocation en nouvelle session, expiration, mauvais compte");
 }
 static void Vault_(){
  Secrets.Set("essai","u","valeur-secrète-é");Check(Secrets.Get("essai")=="valeur-secrète-é","coffre");Secrets.Delete("essai");Check(Secrets.Get("essai")==null,"effacement");
  string token="ghp_"+new string('a',36),refresh="1//0"+new string('b',40);
  Store.Log(new Operation{projet=project,service="github",type="controle",etat="bloque",detail="jeton "+token+" mot de passe : Azerty123!",preuve=refresh});
  Store.Record(new Controle{projet=project,service="github",etat="echec",detail="Authorization: Bearer "+token});
  foreach(var f in Directory.GetFiles(Store.Root,"*",SearchOption.AllDirectories)){string t=File.ReadAllText(f);Check(!t.Contains(token)&&!t.Contains("Azerty123")&&!t.Contains(refresh),"secret dans "+f);}
  Console.WriteLine("OK coffre Windows, aucun secret dans le journal ni les contrôles");
 }
 static void Journal(){
  var o=Store.Log(new Operation{projet=project,service="gmail",type="courriel",cible="Accusé FR",etat="simule"});
  Refused(()=>Store.Log(new Operation{id=o.id,projet=project,etat="verifie",preuve="simulation réussie"}),"simulation");
  Store.Log(new Operation{id=o.id,projet=project,etat="publie",preuve="envoyé"});Refused(()=>Store.Log(new Operation{id=o.id,projet=project,etat="verifie"}),"preuve");
  Store.Log(new Operation{id=o.id,projet=project,etat="verifie",preuve="reçu dans la boîte de test"});
  Refused(()=>Store.Log(new Operation{projet=project,type="publication",etat="verifie",preuve="x"}),"déjà consigné");
  Refused(()=>Store.Log(new Operation{id=o.id,projet=root,etat="annule"}),"inconnue");
  var f=Store.Journal(project).Find(v=>v.id==o.id);Check(f.etat=="verifie"&&f.cible=="Accusé FR"&&Store.History(o.id).Count==3,"historique");
  File.AppendAllText(Path.Combine(Store.Root,"operations.jsonl"),"{\"id\":\"coup");Store.Log(new Operation{projet=project,etat="prepare",cible="après coupure"});
  Check(Store.Journal(project).Any(v=>v.cible=="après coupure")&&Store.Journal(project).Any(v=>v.id==o.id),"ligne coupée");
  bool bad;var c=(Map)Ask("codex","X9","atelier_contexte",new{},out bad);
  Check(!bad&&Google.List(c,"deja_faites").Any(v=>Google.Str(v,"id")==o.id)&&Google.List(c,"ouvertes").Any(v=>Google.Str(v,"cible")=="après coupure"),"reprise par l’autre client");
  Console.WriteLine("OK journal, simulation jamais « vérifiée », coupure, reprise de Claude vers Codex");
 }
 static void Files(){
  string f=Path.Combine(project,"index.html");File.WriteAllText(f,"v1");string sha=Store.ShaFile(f);
  Func<string,string,string,string> claude=(session,agent,file)=>Tool("garde","claude",session,Store.Json().Serialize(new{cwd=project,tool_name="Edit",agent_type=agent,agent_id=agent==""?"":agent+"123456",tool_input=new{file_path=file}})).output;
  Check(claude("C1","",f)=="","premier");
  string patch="*** Begin Patch\n*** Update File: index.html\n@@\n-v1\n+v2\n*** End Patch";
  string denied=Tool("garde","codex","X1",Store.Json().Serialize(new{cwd=project,tool_name="apply_patch",tool_input=new{command=patch}})).output;
  Check(denied.Contains("\"deny\"")&&denied.Contains("Claude")&&File.ReadAllText(f)=="v1","écrasement simultané : "+denied);
  Check(Store.Release("C1")==1&&Tool("garde","codex","X1",Store.Json().Serialize(new{cwd=project,tool_name="apply_patch",tool_input=new{command=patch}})).output=="","après libération");Store.Release("X1");
  Check(claude("C1","martin",f)==""&&claude("C1","jeanne",f).Contains("martin")&&claude("C1","",f)=="","sous-agents");Store.Release("C1");
  File.WriteAllText(f,"changé ailleurs");Refused(()=>Store.Reserve(f,"C1","claude","","p",sha),"changé depuis");
  Check(claude("C1","",Path.Combine(Store.Root,"droits.json")).Contains("deny"),"droits protégés");
  int won=0,lost=0;var all=Enumerable.Range(0,12).Select(i=>new Thread(()=>{try{Store.Reserve(f,"S"+i,"claude","",project);Interlocked.Increment(ref won);}catch(Refus){Interlocked.Increment(ref lost);}})).ToArray();
  foreach(var t in all)t.Start();foreach(var t in all)t.Join();Check(won==1&&lost==11,"concurrence "+won);Store.Free(f);
  Console.WriteLine("OK réservation entre Claude, Codex et sous-agents, deux écritures simultanées, version périmée");
 }
 static void Profiles(){
  string dir=Directory.CreateDirectory(Path.Combine(project,@".codex\agents")).FullName;
  File.WriteAllText(Path.Combine(dir,"martin.toml"),"name = \"martin\"\ndescription = \"Site — \\\"Dev\\\"\"\ndeveloper_instructions = \"\"\"\nTu es Martin.\n\"\"\"\n");
  File.WriteAllText(Path.Combine(dir,"copie.toml"),"name = \"martin\"\ndescription = \"autre\"\ndeveloper_instructions = \"\"\"\nAutre.\n\"\"\"\n");
  Check(Agents.Scan(project).Count(a=>a.nom=="martin"&&a.note.StartsWith("Doublon"))==2,"doublon");File.Delete(Path.Combine(dir,"copie.toml"));
  var c=Store.Project(project);c.agents="martin, elise";c.chrome=true;string plugin=Bridge.Plugin(data,c,"C1");string md=File.ReadAllText(Path.Combine(plugin,@"agents\martin.md"));
  Check(md.Contains("name: martin")&&md.Contains("Tu es Martin."),"traduction");
  var r=Services.Test(c,"agents","",data);Check(r.etat=="echec"&&r.detail.Contains("elise")&&!r.detail.Contains("introuvables : martin"),"attendus "+r.detail);
  string line=String.Join(" ",Bridge.Claude(data,c,"C1")),cx=String.Join(" ",Bridge.Codex(data,c,"X1"));
  Check(line.Contains("--chrome")&&line.Contains("mcp__computer-use")&&cx.Contains("--disable computer_use")&&cx.Contains("--disable browser_use_full_cdp_access"),"bureau et DevTools fermés");
  // The same line as the app, through a real command prompt: every option must arrive whole.
  string odd=Directory.CreateDirectory(Path.Combine(root,"Été & rendus (v2)")).FullName;var far=new Config{path=odd,lier=true,chrome=true,garde=true};
  foreach(var sent in new[]{Bridge.Codex(data,far,"X1"),Bridge.Claude(data,far,"C1")}){
   var info=new ProcessStartInfo("cmd.exe","/d /s /c \"\""+Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Probe.exe")+"\" --test-args "+String.Join(" ",sent.Select(App.Shell))+" \"Suite du travail\"\""){UseShellExecute=false,RedirectStandardOutput=true,CreateNoWindow=true,StandardOutputEncoding=new UTF8Encoding(false)};
   using(var run=Process.Start(info)){var got=run.StandardOutput.ReadToEnd().Replace("\r","").TrimEnd('\n').Split('\n');Check(got.SequenceEqual(sent.Concat(new[]{"Suite du travail"})),"ligne de lancement "+String.Join("\n",got));}
  }
  // The verdict comes from what the client answered, and a made-up title is not a success.
  routes["GET /essai"]=(b,q)=>H("<title>Page d&#39;essai</title>");c.page=origin+"/essai";
  Func<string,Bridge.Essai> judge=t=>Bridge.Judge(new Bridge.Essai{temoin="t"},"claude",new Ran{output="{\"type\":\"system\",\"subtype\":\"init\",\"agents\":[\"atelier:martin\"],\"mcp_servers\":[]}\n"+Store.Json().Serialize(new{type="result",result=t})});
  Check(Bridge.Save(c,"claude",judge("{\"titre\":\"Page d'essai\",\"erreur\":\"\"}")).etat=="ok"&&Bridge.Save(c,"claude",judge("{\"titre\":\"Inventé\",\"erreur\":\"\"}")).etat=="echec","titre");
  var down=Bridge.Save(c,"claude",judge("{\"titre\":\"\",\"erreur\":\"Browser extension is not connected\"}"));Check(down.etat=="liaison"&&down.detail.StartsWith("Liaison indisponible")&&down.marche!=""&&down.echec!="","liaison");
  Check(Store.Checks(project).Any(v=>v.service=="agents-reel"&&v.detail.StartsWith("martin")&&v.detail.Contains("elise")),"agents réels");
  c.url="https://test.fr";c.signatureImage="v1.jpg";c.telephone="06 12 34 56 78";
  string sig="<img src=\"https://test.fr/v1.jpg\"><a href=\"tel:+33612345678\">t</a><a href=\"https://test.fr/{0}\">s</a>",old="<div class=\"gmail_quote\">"+sig+"</div>";
  Func<string,string,string,bool> good=(h,l,s)=>(bool)((Map)Store.Json().DeserializeObject(Store.Json().Serialize(Signature.Check(c,h,l,s))))["conforme"];
  Check(good(String.Format(sig,"")+old,"fr","contact@test.fr")&&good(String.Format(sig,"en/"),"en","contact@test.fr")&&!good(String.Format(sig,"en/"),"fr","contact@test.fr")&&!good(String.Format(sig,"")+String.Format(sig,""),"fr","contact@test.fr")&&!good(old,"fr","contact@test.fr")&&!good(String.Format(sig,""),"fr","pro@test.fr"),"signature");
  Console.WriteLine("OK agents trouvés, doublons, transmission à Claude, lancement relié des deux clients, verdict Chrome, contrôle des trois types de brouillon");
 }
 static void GoogleApi(){
  Google.Auth=origin+"/auth";Google.Token=origin+"/token";Google.User=origin+"/user";Google.Script=origin+"/v1";Google.Mail=origin+"/gmail";Google.Search=origin+"/wm";Google.Inspect=origin+"/insp";
  string who="autre@test.fr",id="script_"+new string('x',30);bool revoked=false;
  routes["POST /token"]=(b,q)=>revoked?new object[]{400,"application/json",new{error="invalid_grant"}}:J(new{access_token="acces-test",refresh_token="rafraichir-test",scope=Google.Writing});
  routes["GET /user"]=(b,q)=>J(new{email=who});
  Action<string> browser=u=>ThreadPool.QueueUserWorkItem(o=>{string back=Uri.UnescapeDataString(Regex.Match(u,"redirect_uri=([^&]+)").Groups[1].Value),state=Regex.Match(u,"[?&]state=([^&]+)").Groups[1].Value;Http.Send("GET",back+"/?state=faux&code=vol");Http.Send("GET",back+"/?state="+state+"&code=ok");});
  Refused(()=>Google.Connect("pro@test.fr","client","secret",true,browser,20),"Mauvais compte");Check(!Google.Connected("pro@test.fr"),"rien enregistré");
  who="pro@test.fr";Google.Connect("pro@test.fr","client","secret",true,browser,20);Check(Google.Connected("pro@test.fr"),"relié");
  routes["GET /gmail/users/me/settings/sendAs"]=(b,q)=>J(new{sendAs=new object[]{new{sendAsEmail="pro@test.fr",isPrimary=true,signature="x"},new{sendAsEmail="contact@test.fr",signature=""}}});
  var c=Store.Project(project);var r=Services.Test(c,"gmail","",data);Check(r.etat=="ok"&&r.etapes.Any(v=>v.Contains("contact@test.fr")&&v.Contains("absente")),"gmail "+r.detail);
  c.script=id;c.deploiement="DEP";c.scriptDossier=Directory.CreateDirectory(Path.Combine(project,"google")).FullName;File.WriteAllText(Path.Combine(c.scriptDossier,"Code.gs"),"function doPost(){return 2}\r\n");
  object files=new object[]{new{name="Code",type="SERVER_JS",source="function doPost(){return 1}\n"},new{name="appsscript",type="JSON",source="{}"},new{name="EnLigne",type="HTML",source="garder"}};int live=4,last=4;
  string v1="/v1/projects/"+id;Func<object> dep=()=>new{deploymentId="DEP",deploymentConfig=new{versionNumber=live},entryPoints=new[]{new{webApp=new{url="https://script.google.com/macros/s/DEP/exec"}}}};
  routes["GET "+v1]=(b,q)=>J(new{title="Contact"});routes["GET "+v1+"/content"]=(b,q)=>J(new{files});routes["PUT "+v1+"/content"]=(b,q)=>{files=((Map)Store.Json().DeserializeObject(b))["files"];return J(new{files});};
  routes["GET "+v1+"/versions"]=(b,q)=>J(new{versions=Enumerable.Range(1,last).Select(n=>new{versionNumber=n}).ToArray()});routes["POST "+v1+"/versions"]=(b,q)=>J(new{versionNumber=++last});
  routes["GET "+v1+"/deployments/DEP"]=(b,q)=>J(dep());routes["PUT "+v1+"/deployments/DEP"]=(b,q)=>{live=Convert.ToInt32(((Map)((Map)Store.Json().DeserializeObject(b))["deploymentConfig"])["versionNumber"]);return J(dep());};
  Func<object,Map> view=o=>(Map)Store.Json().DeserializeObject(Store.Json().Serialize(o));
  var s=new AppsScript(c,Path.Combine(root,"copies"));var cmp=view(s.Compare());string print=Google.Str(cmp,"empreinte_distante");Check(!(bool)cmp["identique"]&&Google.List(cmp,"distants_seulement").Contains("EnLigne"),"comparaison");
  Refused(()=>s.Update(null,"x"),"Compare d’abord");
  var kept=files;files=new object[]{new{name="Code",type="SERVER_JS",source="modifié par quelqu’un"},new{name="appsscript",type="JSON",source="{}"}};Refused(()=>s.Update(print,"x"),"concurrente");Check(live==4&&last==4,"rien publié");files=kept;
  var up=view(s.Update(print,"V5"));Check(live==5&&(bool)up["url_inchangee"]&&File.Exists(Google.Str(up,"copie"))&&Store.Json().Serialize(files).Contains("garder")&&(bool)view(s.Compare())["identique"],"mise à jour");
  Check(Google.Str(view(s.Restore("4")),"version")=="4"&&live==4,"retour");Refused(()=>s.Restore("99"),"introuvable");
  c.propriete="sc-domain:test.fr";routes["GET /wm/sites/sc-domain:test.fr"]=(b,q)=>J(new{siteUrl=c.propriete,permissionLevel="siteOwner"});routes["GET /wm/sites/sc-domain:test.fr/sitemaps"]=(b,q)=>J(new{});
  routes["POST /wm/sites/sc-domain:test.fr/searchAnalytics/query"]=(b,q)=>J(new{rows=new[]{new{keys=new[]{b.Contains("\"date\"")?"2026-12-26":"voiture 3d"},clicks=3,impressions=40,ctr=0.075,position=8.2}}});
  var seo=view(Seo.Read(c,"2026-12-01","2026-12-28","query",""));Check(Google.Str(seo,"derniere_date_disponible")=="2026-12-26"&&Google.List(seo,"limites").Length==3&&Google.Str(seo,"nature")=="mesures","seo");
  Check(Services.Test(c,"search-console","",data).etat=="ok"&&Services.Test(c,"apps-script","",data).etat=="ok","contrôles");
  who="intrus@test.fr";Refused(()=>new Google("pro@test.fr").SendAs(),"Identité différente");who="pro@test.fr";
  revoked=true;Check(Services.Test(c,"gmail","",data).etat=="intervention","expiré");revoked=false;
  foreach(var f in Directory.GetFiles(root,"*",SearchOption.AllDirectories)){string t=File.ReadAllText(f);Check(!t.Contains("rafraichir-test")&&!t.Contains("acces-test"),"jeton dans "+f);}
  Console.WriteLine("OK Google simulé : mauvais compte, alias, Apps Script concurrent, URL conservée, retour V4, Search Console");
 }
 static void Pages(){
  int n=0;routes["GET /tard.jpg"]=(b,q)=>++n<3?new object[]{404,"text/html","pas encore"}:new object[]{200,"image/jpeg","image"};
  string sha=Store.Sha(Encoding.UTF8.GetBytes("image"));var h=Site.Verify(origin+"/tard.jpg",sha);Check(h.ok&&h.tries==3&&h.type=="image/jpeg","404 temporaire");
  Check(!Site.Verify(origin+"/tard.jpg",new string('0',64)).ok,"empreinte HTTPS");
  bool up=true;routes["GET /veille"]=(b,q)=>up?H("ok"):new object[]{503,"text/plain","panne"};var s=new Surveillance{url=origin+"/veille",minutes=30};var now=new DateTime(2026,12,30,12,0,0,DateTimeKind.Utc);
  var news=new List<string>();Action<bool> tick=v=>{up=v;Check(Services.Due(s,now),"échéance");var x=Services.Watch(s,now);if(x!=null)news.Add(x);Check(!Services.Due(s,now.AddMinutes(5)),"fréquence");now=now.AddMinutes(30);};
  foreach(bool v in new[]{true,false,false,false,true,true})tick(v);Check(news.Count==2&&news[0].StartsWith("Panne")&&news[1].StartsWith("Rétabli"),"alertes "+String.Join("|",news));
  s.dernier="";s.debut="09:00";s.fin="18:00";Func<int,int,bool> at=(mo,ho)=>Services.Due(s,new DateTime(2026,mo,15,ho,30,0,DateTimeKind.Utc));
  Check(!at(1,7)&&at(1,8)&&at(7,7)&&!at(7,16)&&at(1,16),"fuseau de Paris, été et hiver");s.pause=true;Check(!at(1,10),"pause");
  Console.WriteLine("OK HTTPS, 404 temporaire sans nouveau transfert, une alerte puis un rétablissement, fuseau, pause");
 }
 static void GitRepo(){
  string exe=Proc.Find("git.exe");if(exe==null){Console.WriteLine("Ignoré : Git absent");return;}
  string repo=Path.Combine(root,"depot"),far=Path.Combine(root,"distant.git");Directory.CreateDirectory(repo);
  Func<string[],string> git=a=>{var r=Proc.Run(exe,new[]{"-c","user.name=Essai","-c","user.email=essai@test.fr"}.Concat(a),null,repo,40);if(r.code!=0)throw new Exception(r.All);return r.output.Trim();};
  Proc.Run(exe,new[]{"init","--bare","-q",far},null,root,40);git(new[]{"init","-q","-b","main"});git(new[]{"config","user.name","Essai"});git(new[]{"config","user.email","essai@test.fr"});
  File.WriteAllText(Path.Combine(repo,"a.txt"),"1\n");File.WriteAllText(Path.Combine(repo,"b.txt"),"1\n");git(new[]{"add","."});git(new[]{"commit","-qm","un"});git(new[]{"remote","add","origin",far});git(new[]{"push","-q","origin","main"});
  File.WriteAllText(Path.Combine(repo,"a.txt"),"2\n");File.WriteAllText(Path.Combine(repo,"b.txt"),"travail en cours\n");File.WriteAllText(Path.Combine(repo,"c.txt"),"indexé\n");git(new[]{"add","c.txt"});
  string before=git(new[]{"status","--porcelain"}),head=git(new[]{"rev-parse","HEAD"});var g=new Git(new Config{path=repo});
  Refused(()=>g.Publish("main",new[]{"a.txt"},"x",true),"branche dédiée");Refused(()=>g.Publish("essai",new[]{@"..\hors.txt"},"x",true),"hors du dépôt");
  File.WriteAllText(Path.Combine(repo,"cle.txt"),"ghp_"+new string('z',36));Refused(()=>g.Publish("essai",new[]{"cle.txt"},"x",true),"Secret");File.Delete(Path.Combine(repo,"cle.txt"));
  g.Publish("essai",new[]{"a.txt"},"x",false);Check(g.Head("essai")=="","simulation sans envoi");
  g.Publish("essai",new[]{"a.txt"},"Publie a",true);
  Check(git(new[]{"show","--name-only","--format=","essai"})=="a.txt"&&git(new[]{"status","--porcelain"})==before&&git(new[]{"rev-parse","HEAD"})==head&&g.Branch=="main"&&File.ReadAllText(Path.Combine(repo,"b.txt"))=="travail en cours\n","travail local préservé");
  Check(g.MayWrite()&&g.Head("atelier-controle-des-droits")=="","droit contrôlé sans écriture");Refused(()=>g.Publish("essai",new[]{"a.txt"},"x",true),"Aucune différence");
  Console.WriteLine("OK Git : branche dédiée, travail et index locaux intacts, secret refusé, droits sans écriture");
 }
 static void Isolated(){
  string css="<meta name=viewport content='width=device-width'><style>body{background:#fff}@media(prefers-color-scheme:dark){body{background:#000}}</style>";
  routes["GET /fr/"]=(b,q)=>H("<html lang=fr><title>Accueil</title>"+css+"<a href='/en/'>EN</a><a href='/perdu'>x</a>");routes["GET /en/"]=(b,q)=>H("<html lang=en><title>Home</title>"+css+"<a href='/fr/'>FR</a>");
  string front=Temoin.Front();var r=Preview.Run(new[]{origin+"/fr/",origin+"/en/"},Path.Combine(root,"vues"));
  Check(r.vues.Count==8&&r.vues.All(v=>v.erreur==""&&File.Exists(v.capture))&&r.vues.Select(v=>v.langue).Distinct().Count()==2,"captures "+String.Join(",",r.vues.Select(v=>v.erreur)));
  foreach(var v in r.vues)using(var i=new System.Drawing.Bitmap(v.capture)){Check(i.Width==(v.format=="mobile"?780:1440),"taille "+i.Width);Check((i.GetPixel(i.Width-5,i.Height-5).R<40)==(v.theme=="sombre"),"thème "+v.theme);}
  Check(r.casses.Count==1&&r.casses[0].adresse.EndsWith("/perdu")&&r.casses[0].code==404,"liens "+r.casses.Count);
  Console.WriteLine("OK navigateur isolé : 8 captures FR/EN, mobile et ordinateur, clair et sombre, lien cassé trouvé · premier plan "+(Temoin.Front()==front?"inchangé":"changé"));
 }
 static void Mails(){
  routes["GET /v1.jpg"]=(b,q)=>new object[]{200,"image/jpeg","x"};
  var c=Store.Project(project);c.url=origin;c.signatureImage="v1.jpg";c.scriptDossier=Directory.CreateDirectory(Path.Combine(project,"courriels")).FullName;
  // Same shape as a real form: register, lock, plain notice, then a raw MIME confirmation.
  Func<string,string> script=home=>"const S='pro@test.fr';\nfunction doPost(e){const p=e.parameter,l=LockService.getScriptLock();if(!l.tryLock(9))return ContentService.createTextOutput('busy');const s=SpreadsheetApp.openById(PropertiesService.getScriptProperties().getProperty('r')).getSheetByName('D');const n=s.getLastRow();const rows=n>1?s.getRange(1,1).getValues():[];if(rows.length)return;s.appendRow([1]);MailApp.sendEmail({to:S,subject:'Avis',body:p.demande});"
   +"const en=p.lang==='en',home='"+home+"',enc=t=>Utilities.base64Encode(t,Utilities.Charset.UTF_8),id='x'+Utilities.getUuid(),part=(t,b)=>['--'+id,'Content-Type: text/'+t+'; charset=UTF-8','Content-Transfer-Encoding: base64','',enc(b).match(/.{1,76}/g).join('\\r\\n')].join('\\r\\n');"
   +"const raw=['From: V <contact@test.fr>','To: '+p.email,'Subject: =?UTF-8?B?'+enc(en?'Received':'Reçu, été')+'?=','Content-Type: multipart/alternative; boundary=\"'+id+'\"','',part('plain','Bonjour, merci pour votre demande. '+home),part('html','<a href=\"'+home+'\">s</a><img src=\""+origin+"/v1.jpg\">'),'--'+id+'--',''].join('\\r\\n');"
   +"Gmail.Users.Messages.send({raw:Utilities.base64EncodeWebSafe(raw)},'me');return ContentService.createTextOutput('{}').setMimeType(ContentService.MimeType.JSON)}";
  Func<Map> run=()=>(Map)Store.Json().DeserializeObject(Store.Json().Serialize(AppsScript.Simulate(c,new Map())));string gs=Path.Combine(c.scriptDossier,"Code.gs");
  File.WriteAllText(gs,script("'+(\""+origin+"/\"+(en?'en/':'fr/'))+'"));var good=run();string text=Store.Json().Serialize(good);
  Check((bool)good["conforme"]&&text.Contains("Reçu, été")&&text.Contains("Liens du site en anglais")&&text.Contains("aucun courriel envoyé"),"simulation "+text);
  File.WriteAllText(gs,script(origin+"/fr/"));var bad=run();Check(!(bool)bad["conforme"]&&Store.Json().Serialize(bad).Contains("mauvaise langue"),"mauvaise langue "+Store.Json().Serialize(bad));
  File.WriteAllText(gs,"function doPost(e){UrlFetchApp.fetch('http://x');}");Check(Store.Json().Serialize(run()).Contains("Réseau refusé"),"réseau");
  File.WriteAllText(gs,"function doPost(");Refused(()=>run(),"ne peut pas être simulé");
  Console.WriteLine("OK confirmations FR et EN simulées sans envoi : liens, image, texte de secours, réseau coupé");
 }
 static void Sftp(){
  string info=Environment.GetEnvironmentVariable("ATELIER_TEST_SFTP");if(String.IsNullOrEmpty(info)){Console.WriteLine("Ignoré : serveur SFTP de test absent (tests.ps1 -Ssh2 dossier)");return;}
  var p=info.Split('|');string far=p[3],log=p[4],www=Path.Combine(root,"www"),copies=Path.Combine(root,"copies");Directory.CreateDirectory(Path.Combine(www,"img"));Directory.CreateDirectory(Path.Combine(far,"www"));Directory.CreateDirectory(Path.Combine(far,"prive"));
  string key=Path.Combine(root,"cle"),me=System.Security.Principal.WindowsIdentity.GetCurrent().Name;File.Copy(p[2],key);
  Proc.Run(Path.Combine(Environment.SystemDirectory,"icacls.exe"),new[]{key,"/inheritance:r","/grant:r",me+":F"});
  var c=Store.Project(project);c.hote="127.0.0.1";c.port=int.Parse(p[0]);c.utilisateur="essai";c.cle=key;c.empreinte=new string('A',43);c.distant="www";c.local=www;c.url=origin+"/site";c.proteges="img/exemple*";
  Refused(()=>new Site(c,copies).List(),"Empreinte du serveur incorrecte");Check(!File.Exists(log),"rien envoyé à un serveur inconnu");
  c.empreinte="SHA256:"+p[1];var s=new Site(c,copies);string online=Path.Combine(far,"www"),one=Path.Combine(www,"img","été v1.jpg");
  File.WriteAllText(Path.Combine(online,"index.html"),"accueil");Check(s.List().Contains("index.html"),"lecture");
  Func<string,object[]> get=f=>File.Exists(Path.Combine(online,f))?new object[]{200,"image/jpeg",File.ReadAllBytes(Path.Combine(online,f))}:new object[]{404,"text/plain","absent"};
  int misses=2;routes["GET /site/img/été v1.jpg"]=(b,q)=>misses-->0?new object[]{404,"text/plain","tard"}:get(@"img\été v1.jpg");
  File.WriteAllText(one,"version 1");Store.Save(c);bool bad;
  Ask("claude","C5","atelier_site",new{action="publier",fichiers=new[]{"img/été v1.jpg"}},out bad);Check(bad&&!Directory.Exists(Path.Combine(online,"img")),"publication sans droit");
  Store.Grant(new Droit{projet=project,service="ovh",action="publication",portee="www/img"});Store.Grant(new Droit{projet=project,service="ovh",action="lecture"});
  var pub=Ask("claude","C5","atelier_site",new{action="publier",fichiers=new[]{"img/été v1.jpg"}},out bad);Check(!bad,"publier "+pub);
  Check(File.ReadAllText(Path.Combine(online,@"img\été v1.jpg"))=="version 1"&&File.ReadAllLines(log).Count(l=>l.StartsWith("ecriture"))==1,"un seul transfert malgré le 404");
  string sha=Store.ShaFile(one);Check(Store.Done(project,"ovh","www/img/été v1.jpg",sha)!=null,"vérifié au journal");
  Ask("codex","X5","atelier_site",new{action="publier",fichiers=new[]{"img/été v1.jpg"}},out bad);Check(!bad&&File.ReadAllLines(log).Count(l=>l.StartsWith("ecriture"))==1,"aucune republication depuis l’autre client");
  Ask("claude","C5","atelier_site",new{action="publier",fichiers=new[]{"index.html"}},out bad);Check(bad,"hors portée");
  File.WriteAllText(one,"version 2");var r=s.Publish("img/été v1.jpg",(a,b)=>{});Check(r.sauvegarde!=""&&File.ReadAllText(Path.Combine(online,@"img\été v1.jpg"))=="version 2"&&Directory.GetFiles(Path.Combine(online,"img")).Length==1,"remplacement sans reste");
  var back=s.Restore(r.sauvegarde,(a,b)=>{});Check(File.ReadAllText(Path.Combine(online,@"img\été v1.jpg"))=="version 1"&&back.etat.Contains("vérifié")&&back.sha==sha,"restauration");
  File.WriteAllText(Path.Combine(www,"img","exemple.jpg"),"nouveau");File.WriteAllText(Path.Combine(online,"img","exemple.jpg"),"ancien");Refused(()=>s.Publish("img/exemple.jpg",(a,b)=>{}),"protégé");Check(File.ReadAllText(Path.Combine(online,"img","exemple.jpg"))=="ancien","image des anciens courriels");
  File.WriteAllText(Path.Combine(www,"AGENTS.md"),"x");Refused(()=>s.Resolve("AGENTS.md"),"jamais");Refused(()=>s.Resolve(@"..\cle"),"hors du dossier");File.WriteAllText(Path.Combine(www,"a.js"),"k='ghp_"+new string('q',36)+"'");Refused(()=>s.Resolve("a.js"),"Secret");
  c.empreinte=new string('B',43);Refused(()=>new Site(c,copies).Publish("img/été v1.jpg",(a,b)=>{}),"incorrecte");
  c.empreinte=p[1];c.cle=Path.Combine(project,"cle");File.Copy(key,c.cle);Refused(()=>new Site(c,copies).List(),"dossier du projet");File.Delete(c.cle);
  Console.WriteLine("OK SFTP réel local : empreinte, droits, copie, remplacement, relecture, restauration, fichiers protégés, aucune republication");
 }
}
