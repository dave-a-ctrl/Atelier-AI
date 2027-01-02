'use strict'
// Connections, rights, journal, publication and watch. The state lives in the host: nothing here is stored by the page.
const servicePages=['Connexions','Autorisations','Opérations','Publication','Surveillance','Suivi']
const serviceName={chrome:'Chrome',gmail:'Gmail','apps-script':'Apps Script',ovh:'OVH · SFTP',https:'Site · HTTPS',github:'GitHub','search-console':'Search Console',agents:'Sous-agents et mémoire'}
const checkText={ok:'Vérifiée',averifier:'À tester',configurer:'À configurer',fonction:'Fonction indisponible',liaison:'Liaison indisponible',intervention:'Intervention requise',echec:'Échec'}
const opText={prepare:'Préparé',simule:'Simulé',publie:'Publié',verifie:'Vérifié',bloque:'Bloqué',annule:'Classé'}
const clientText=c=>c==='*'?'Claude et Codex':c?agentName(c):'Atelier AI'
let svc=null,svcDirty=false,opsRows=[],opsAll=false,opsFilter='',blockedCount=0,savedNote=''
const when=t=>t?localDate(t):'jamais'
function chip(parent,text,state){const e=el('span',parent,text);e.className='chip '+state;return e}
function part(title,open=false){const d=el('details',body);d.open=open;el('summary',d,title);const box=el('div',d);box.className='formBox';return box}
function entry(box,obj,key,title,hint='',kind='text'){
 const l=el('label',box,title),i=el(kind==='area'?'textarea':'input',box)
 if(kind==='area')i.rows=3;else i.type=kind
 i.value=obj[key]??'';i.placeholder=hint;i.dataset.key=key;l.htmlFor=i.id='svc-'+key
 i.oninput=()=>{obj[key]=kind==='number'?Number(i.value)||22:i.value;svcDirty=true;unsaved()}
 return i
}
function check(box,obj,key,title,note=''){
 const l=el('label',box),c=el('input',l);c.type='checkbox';c.checked=!!obj[key];l.append(title)
 c.onchange=()=>{obj[key]=c.checked;svcDirty=true;unsaved()}
 if(note)el('small',box,note)
}
function choice(box,obj,key,title,items){
 const l=el('label',box,title),s=el('select',box);l.htmlFor=s.id='svc-'+key
 for(const [v,t] of items){const o=el('option',s,t);o.value=v}
 s.value=obj[key]||items[0][0]
 s.onchange=()=>{obj[key]=s.value;svcDirty=true;unsaved()}
}
function unsaved(){if($('svcSave'))$('svcSave').textContent=svcDirty?'Enregistrer les modifications':'Enregistré'}
function saveServices(q){svcDirty=false;unsaved();send('svcSave',{path:q.path,data:JSON.stringify(svc.config)})}
function busyLine(){const e=el('p',body);e.id='svcState';e.className='coral';e.hidden=true}
function servicePage(name,q){
 if(!servicePages.includes(name))return false
 if(name==='Suivi'){el('p',body,'Tous les projets, leurs agents, les opérations en cours et les blocages.');el('div',body).id='follow';send('follow');return true}
 if(!q)return true
 busyLine()
 if(name==='Opérations'){operationsPage(q);return true}
 svcDirty=false;svc=null
 el('div',body).id='svcRoot'
 $('svcRoot').textContent='Lecture…'
 send('svc',{path:q.path})
 return true
}
function drawServices(q){
 // Elements are appended to body: clear what the previous answer drew, keep the busy line.
 for(const e of [...body.children])if(e.id!=='svcState')e.remove()
 ;({Connexions:connections,Autorisations:rightsPage,Publication:publication,Surveillance:watchPage})[section]?.(q)
}
function connections(q){
 const c=svc.config
 const top=el('div',body);top.className='focusCard'
 el('b',top,c.lier?'Projet relié · Claude et Codex partagent les outils, le journal et les droits':'Projet non relié')
 el('p',top,c.lier?'Les nouvelles sessions reçoivent les outils Atelier. Les onglets déjà ouverts gardent leur configuration.':'Relie ce projet pour que les prochaines sessions connaissent ses comptes, ses droits et les actions déjà faites. Aucun réglage des clients n’est modifié.')
 const a=row(top)
 btn(a,c.lier?'Ne plus relier':'Relier ce projet',()=>{c.lier=!c.lier;saveServices(q)},c.lier?'':'primary')
 btn(a,'Tester toutes les connexions',()=>send('svcAll',{path:q.path}))
 el('small',top,'« Tester » lit seulement. Rien n’est publié, envoyé ni modifié.')
 for(const service of Object.keys(serviceName))for(const client of service==='chrome'?['claude','codex']:[''])connectionRow(q,service,client)
 el('h3',body,'Configuration')
 const g=part('Google · compte, Gmail, Search Console')
 entry(g,c,'pro','Compte Google professionnel de ce projet','nom@gmail.com')
 entry(g,c,'perso','Compte personnel, à ne jamais utiliser ici','facultatif')
 entry(g,c,'envoi','Adresse d’envoi','contact@mondomaine.fr')
 entry(g,c,'propriete','Propriété Search Console','sc-domain:mondomaine.fr ou https://mondomaine.fr/')
 el('small',g,'Toute écriture est bloquée si le compte affiché diffère du compte professionnel.')
 const api=el('div',g);api.className='focusCard'
 el('b',api,svc.google?'API Google reliée pour '+c.pro:'API Google non reliée')
 el('p',api,'Nécessaire pour lire Gmail, Apps Script et Search Console sans Chrome. Dans Google Cloud, crée un projet, active les API Gmail, Apps Script et Search Console, puis un identifiant OAuth « Application de bureau ». Pour Apps Script, active aussi l’API sur script.google.com/home/usersettings.')
 const id=el('input',api),secret=el('input',api);id.placeholder=svc.google?'Identifiant client · laisser vide pour garder l’actuel':'Identifiant client OAuth';secret.type='password';secret.placeholder='Code secret du client';secret.autocomplete='off'
 const b=row(api),go=write=>{if(svcDirty)return error('Enregistre d’abord les modifications.');send('googleConnect',{path:q.path,name:id.value,brief:secret.value,sure:write});secret.value=''}
 btn(b,svc.google?'Reconnecter en lecture':'Connecter en lecture',()=>go(false),'primary')
 btn(b,'Autoriser la modification d’Apps Script',()=>go(true))
 if(svc.google)btn(b,'Révoquer l’accès Google',()=>{if(confirm('Révoquer l’accès API de '+c.pro+' et l’effacer du coffre Windows ?'))send('googleForget',{path:q.path})})
 el('small',api,'Les jetons sont gardés dans le coffre d’identifiants Windows, jamais dans le projet ni dans les rapports.')
 const s=part('Signatures Gmail FR et EN')
 choice(s,c,'langue','Langue par défaut',[['fr','Français (proposition)'],['en','Anglais']])
 check(s,c,'langueConfirmee','Je confirme cette langue par défaut')
 entry(s,c,'signatureImage','Nom du fichier image de la signature','signature.jpg')
 entry(s,c,'telephone','Téléphone présent dans la signature','06 00 00 00 00')
 entry(s,c,'signatureFr','Signature FR · code HTML','','area');entry(s,c,'signatureEn','Signature EN · code HTML','','area')
 el('small',s,'L’API Google ne règle pas les deux menus de signature. Le client utilise Chrome pour les appliquer, puis contrôle trois brouillons sans envoi.')
 const ch=part('Chrome en arrière-plan')
 check(ch,c,'chrome','Relier les sessions de ce projet à Chrome','Claude reçoit l’option --chrome. Codex utilise son extension si elle est accessible depuis le terminal.')
 choice(ch,c,'profil','Profil Chrome attendu',svc.profiles.length?svc.profiles.map(p=>[p.dossier,p.nom+(p.compte?' · '+p.compte:'')+(p.claude?' · Claude':'')+(p.codex?' · Codex':'')]):[['Default','Aucun profil trouvé']])
 entry(ch,c,'page','Page de test','https://example.com/')
 check(ch,c,'bureau','Autoriser aussi le contrôle du bureau dans ces sessions','Désactivé par défaut : si Chrome tombe, le client ne peut pas prendre la souris.')
 check(ch,c,'devtools','Autoriser l’accès complet DevTools (Codex)','Désactivé par défaut. Les sites restent soumis aux autorisations de chaque extension.')
 const o=part('Site · OVH et adresse publique')
 entry(o,c,'url','Adresse publique','https://mondomaine.fr');entry(o,c,'hote','Serveur SFTP','ftp.cluster000.hosting.ovh.net')
 entry(o,c,'port','Port','22','number');entry(o,c,'utilisateur','Identifiant SFTP')
 entry(o,c,'cle','Clé privée SSH, hors du projet','C:\\Users\\…\\.ssh\\ma_cle');entry(o,c,'empreinte','Empreinte SHA-256 du serveur','à recopier depuis le site de l’hébergeur')
 btn(o,'Lire l’empreinte présentée par le serveur',()=>{if(svcDirty)return error('Enregistre d’abord les modifications.');send('hostScan',{path:q.path})})
 el('div',o).id='hosts'
 entry(o,c,'local','Dossier local à publier','D:\\…\\www');entry(o,c,'distant','Dossier distant autorisé','www')
 entry(o,c,'proteges','Fichiers en ligne à ne jamais remplacer','images/ancienne-signature.jpg, medias/courriels/*')
 const as=part('Google Apps Script')
 entry(as,c,'script','Identifiant du projet');entry(as,c,'deploiement','Identifiant du déploiement existant','AKfycb…');entry(as,c,'scriptDossier','Dossier local des fichiers .gs, .html et appsscript.json')
 const gh=part('Git et GitHub')
 entry(gh,c,'depot','Dossier du dépôt','vide = dossier du projet');entry(gh,c,'branche','Branche suivie','vide = branche actuelle')
 const ag=part('Sous-agents et fichiers réservés')
 entry(ag,c,'agents','Agents attendus, séparés par des virgules','martin, lucie, jeanne, elise')
 check(ag,c,'garde','Bloquer l’écriture d’un fichier réservé par une autre session','Dans Codex, approuve ce contrôle une fois avec /hooks. Les commandes du terminal ne passent pas par ce contrôle.')
 for(const x of svc.agents){const l=el('p',ag,x.nom+' · '+(x.format==='codex'?'profil Codex':'profil Claude')+' · '+x.origine+(svc.bridged.includes(x.nom)?' · transmis aussi à Claude':'')+(x.note?' · '+x.note:''));l.title=x.fichier}
 for(const f of svc.files){const r=row(ag);el('span',r,f.fichier.split('\\').pop()+' · '+f.qui+' · '+f.depuis).className='stretch';r.title=f.fichier;btn(r,'Libérer',()=>{if(confirm('Libérer ce fichier ? Vérifie que la session concernée a terminé.\n'+f.fichier))send('freeFile',{path:q.path,value:f.fichier})})}
 const end=row();end.className='row saveBar'
 btn(end,'Enregistré',()=>saveServices(q),'primary').id='svcSave'
 btn(end,'Annuler',()=>openPage('Connexions',q))
}
function connectionRow(q,service,client){
 const v=svc.checks.find(x=>x.service===service&&x.client===client),state=v?.etat||'configurer',c=el('div',body);c.className='svcRow'
 const h=row(c);el('b',h,serviceName[service]+(client?' · '+agentName(client):''));chip(h,v?checkText[state]:'Jamais testé',v?state:'averifier');el('span',h).className='spacer'
 btn(h,'Tester',()=>send('svcTest',{path:q.path,value:service,agent:client}))
 if(client)btn(h,'Test réel',()=>{if(!svc.config.chrome)return error('Active d’abord Chrome pour ce projet, plus bas dans cette page.');if(confirm('Demander à '+agentName(client)+' d’ouvrir '+svc.config.page+' dans un onglet de Chrome, en arrière-plan ?\n\nCe test envoie une vraie demande au client et consomme des tokens.'))send('svcReal',{path:q.path,agent:client})})
 btn(h,'Reconnecter',()=>reconnect(q,service,client))
 if(!v)return
 if(v.identite)el('small',c,'Identité · '+v.identite)
 el('p',c,v.detail)
 if(v.marche)el('p',c,v.marche).className='coral'
 el('small',c,'Lecture : '+(v.lecture||'non')+' · Écriture autorisée : '+v.ecritureAutorisee+' · Écriture testée : '+v.ecritureTestee)
 el('small',c,'Dernier contrôle · '+when(v.date)+(v.echec?' · Dernier échec · '+when(v.echecDate)+' · '+v.echec:'')).title=v.echec||''
 if(v.etapes.length){const d=el('details',c);el('summary',d,'Détail');for(const t of v.etapes)el('small',d,t)}
}
// Only the failing link is offered again. Desktop control is never a fallback.
function reconnect(q,service,client){
 if(service==='chrome'){
  const s=[...sessions.values()].find(s=>!s.ended&&s.path===q.path&&s.agent===client)
  if(client==='claude'&&s){appendDraft('/chrome',s.id);say('Insère la commande, puis choisis « Reconnect extension ».',true);return}
  error(client==='claude'?'Ouvre une session Claude reliée à Chrome, puis clique de nouveau ici. Dans le terminal, la commande est /chrome.':'Ouvre l’application ChatGPT, Réglages → Utilisation de l’ordinateur, vérifie Chrome, puis refais le test réel.');return
 }
 if(['gmail','apps-script','search-console'].includes(service)){
  if(svc.google)send('googleConnect',{path:q.path,name:'',brief:'',sure:service==='apps-script'})
  else{const d=[...body.querySelectorAll('details')].find(x=>x.firstChild.textContent.startsWith('Google ·'));d.open=true;d.scrollIntoView()}
  return
 }
 if(service==='github')say('Connecte-toi à GitHub avec Git ou GitHub Desktop, puis « Tester ».')
 send('svcTest',{path:q.path,value:service,agent:client})
}
function rightsPage(q){
 el('p',body,'Chaque droit vaut pour un client, un service, une cible et une action. Un client sans droit doit demander. Une révocation s’applique immédiatement, y compris aux sessions ouvertes.')
 const d={client:'*',service:'ovh',action:'lecture',portee:'',compte:'',duree:'0'}
 const box=part('Accorder un droit')
 choice(box,d,'client','Client',[['*','Claude et Codex'],['claude','Claude'],['codex','Codex']])
 choice(box,d,'service','Service',Object.entries(serviceName).filter(([k])=>k!=='agents'))
 choice(box,d,'action','Action',[['lecture','Lecture'],['modification','Modification'],['publication','Publication'],['envoi','Envoi']])
 entry(box,d,'portee','Limiter à un chemin ou un domaine','vide = tout le service, ou www/images, mail.google.com…')
 choice(box,d,'duree','Durée',[['0','Jusqu’à révocation'],['1','1 heure'],['24','24 heures']])
 btn(box,'Accorder',()=>{
  if(d.action!=='lecture'&&!confirm('Autoriser « '+d.action+' » sur '+serviceName[d.service]+' pour '+clientText(d.client)+(d.portee?' · '+d.portee:' · tout le service')+' ?'))return
  const h=Number(d.duree);send('grant',{path:q.path,data:JSON.stringify({client:d.client,service:d.service,action:d.action,portee:d.portee.trim(),compte:'',expire:h?new Date(Date.now()+h*3600000).toISOString():''})})
 },'primary')
 const live=r=>!r.revoque&&(!r.expire||Date.parse(r.expire)>Date.now())
 for(const on of [true,false]){
  const list=svc.rights.filter(r=>live(r)===on)
  el('h3',body,on?'Droits en vigueur':'Révoqués ou expirés')
  if(!list.length)el('p',body,on?'Aucun droit accordé.':'Aucun.')
  for(const r of on?list:list.slice(0,20)){
   const l=row();el('span',l,clientText(r.client)+' · '+(serviceName[r.service]||r.service)+' · '+r.action+' · '+(r.portee||'tout le service')+(r.compte?' · '+r.compte:'')+(r.revoque?' · révoqué le '+when(r.revoque):r.expire?' · jusqu’au '+when(r.expire):'')).className='stretch'
   if(on)btn(l,'Révoquer',()=>send('revoke',{path:q.path,value:r.id}))
  }
 }
 el('small',body,'Ces droits s’appliquent aux outils Atelier. Les commandes que le client lance lui-même restent soumises à ses propres autorisations.')
}
function operationsPage(q){
 const r=row()
 btn(r,opsAll?'Tous les projets':'Ce projet',()=>{opsAll=!opsAll;openPage('Opérations',q)})
 for(const [k,t] of [['','Tout'],['bloque','Bloqué'],['prepare','Préparé'],['simule','Simulé'],['publie','Publié'],['verifie','Vérifié']])btn(r,t,()=>{opsFilter=k;openPage('Opérations',q)},opsFilter===k?'active':'plain')
 el('div',body).id='opList'
 send('journal',{path:opsAll?'':q.path})
}
function drawOps(){
 const box=$('opList');if(!box)return
 box.replaceChildren()
 const filter=section==='Décisions'?'bloque':opsFilter,list=opsRows.filter(o=>!filter||o.etat===filter)
 if(!list.length)el('p',box,'Aucune opération dans cette vue.')
 for(const o of list){
  const c=el('div',box);c.className='svcRow';c.dataset.op=o.id
  if(o.etat==='bloque'){blockedCard(c,o);continue}
  const h=row(c);chip(h,opText[o.etat]||o.etat,o.etat);el('b',h,[serviceName[o.service]||o.service,o.type].filter(Boolean).join(' · ')||'Opération');el('span',h).className='spacer';el('small',h,o.date)
  if(o.cible)el('p',c,o.cible)
  if(o.detail)el('p',c,o.detail)
  if(o.preuve)el('small',c,'Preuve · '+o.preuve)
  el('small',c,[o.name,clientText(o.client),o.agent,o.id].filter(Boolean).join(' · '))
  const owner=projects.find(v=>v.path===o.path)
  const a=row(c)
  btn(a,'Étapes',()=>send('opHistory',{path:o.path,value:o.id}))
  const rec=owner&&meta(owner).records.find(r=>r.key&&r.key===o.session&&r.report),file=rec?.report||owner&&meta(owner).reports?.[0]?.Name
  if(file)btn(a,rec?'Rapport de la session':'Dernier rapport',()=>{openPage('Mémoire',owner);preview(owner,file)})
 }
}
// A request for the user, in plain words: who asks, why, what each answer changes.
const origins=new Map(),originsAsked=new Set()
const wanting={lecture:'consulter',modification:'modifier',publication:'publier sur',envoi:'envoyer un message avec'}
const allows={lecture:s=>'consulter '+s+', sans rien modifier',modification:s=>'modifier le contenu de '+s,publication:s=>'mettre en ligne ou remplacer du contenu sur '+s+', visible par tous',envoi:s=>'envoyer des messages avec '+s+'. Un envoi ne s’annule pas'}
const ageFR=d=>{const m=String(d).match(/(\d\d)\/(\d\d)\/(\d{4})/);if(!m)return d;const days=Math.round((new Date().setHours(0,0,0,0)-new Date(+m[3],m[2]-1,+m[1]))/864e5);return d+(days>0?' · il y a '+days+' jour'+(days>1?'s':''):'')}
function fact(c,title,text){if(!text)return;const r=el('p',c);r.className='fact';el('b',r,title+' ');r.append(text)}
function blockedCard(c,o){
 const who=clientText(o.client)+(o.agent?' ('+o.agent+')':''),d=o.demande,name=serviceName[(d||o).service]||(d||o).service,q=projects.find(v=>v.path===o.path)
 const from=origins.get(o.id),record=q&&meta(q).records.find(r=>r.key&&r.key===o.session),open=[...sessions.values()].some(s=>!s.ended&&s.key&&s.key===o.session)
 if(!from&&!originsAsked.has(o.id)){originsAsked.add(o.id);send('opOrigin',{path:o.path,value:o.id})}
 const h=row(c);chip(h,d?'Autorisation':'Action attendue','bloque');el('b',h,d?who+' veut '+(wanting[d.action]||d.action)+' '+name:who+' a besoin de toi'+(name?' · '+name:'')).className='stretch';el('small',h,ageFR(o.date))
 fact(c,'Projet :',o.name)
 if(!d){fact(c,'À faire :',o.detail);fact(c,'Concerne :',o.cible);fact(c,'Preuve :',o.preuve)}
 fact(c,'Ta demande à ce moment-là :',from?.asked&&'« '+from.asked+' »')
 fact(c,clientText(o.client)+' disait :',from?.answer&&'« '+from.answer.replace(/\s+/g,' ').replace(/\*\*/g,'').slice(0,260)+' »')
 if(from&&!from.asked&&!from.answer)fact(c,'Origine :',record?'session « '+record.title+' » du '+record.date:'conversation introuvable sur ce PC')
 if(d){
  fact(c,'Si tu autorises :',who+' pourra '+(allows[d.action]?.(name)||d.action+' sur '+name)+'.'+(d.portee?' Limité à : '+d.portee+'.':''))
  fact(c,'Si tu refuses :','rien ne change. Le travail continue sans cet accès, et il pourra être redemandé.')
 }
 const useless=d&&from?.missing,stale=!open
 if(useless)fact(c,'Conseil :','tu peux refuser. Autoriser reste possible, mais ne suffira pas : il manque aussi « '+from.missing+' » dans les connexions de ce projet.')
 else if(stale)fact(c,'Conseil :','la session qui a demandé est fermée, plus rien n’attend ta réponse. Tu peux '+(d?'refuser':'classer')+' sans conséquence.')
 const a=row(c),no=useless||stale
 if(d){
  if(no)btn(a,'Refuser et classer',()=>send('decide',{path:o.path,value:o.id,sure:false}),'primary')
  for(const [n,t] of [['1','Autoriser 1 h'],['24','Autoriser 24 h'],['0','Autoriser durablement']])btn(a,t,()=>{if(n!=='0'||confirm('Accorder ce droit jusqu’à sa révocation ?\n'+d.action+' · '+(d.portee||'tout le service'))){send('decide',{path:o.path,value:o.id,sure:true,name:n});resumeOp(o)}},!no&&n==='1'?'primary':'')
  if(!no)btn(a,'Refuser',()=>send('decide',{path:o.path,value:o.id,sure:false}))
  if(useless&&q)btn(a,'Ouvrir Connexions',()=>openPage('Connexions',q))
 }else{
  if(no)btn(a,'Classer',()=>send('decide',{path:o.path,value:o.id,sure:false}),'primary')
  btn(a,'C’est fait, reprendre',()=>resumeOp(o),no?'':'primary')
  if(!no)btn(a,'Classer',()=>send('decide',{path:o.path,value:o.id,sure:false}))
 }
 if(q&&from?.session)btn(a,'Lire la conversation',()=>openPage('Historique',q,{agent:from.agent,session:from.session}))
 if(section==='Opérations')btn(a,'Étapes',()=>send('opHistory',{path:o.path,value:o.id}))
}
const resumeText=o=>'Intervention terminée pour l’opération '+o.id+(o.cible?' ('+o.cible+')':'')+'. Vérifie d’abord l’état réel de la cible. Si l’action a déjà abouti, consigne la preuve sans la relancer. Sinon, reprends uniquement cette opération.'
function resumeOp(o){
 const s=[...sessions.values()].find(s=>!s.ended&&s.key&&s.key===o.session)
 if(s){appendDraft(resumeText(o),s.id);say('Message préparé dans l’onglet concerné. Relis-le puis insère-le.',true);return}
 const other=[...sessions.values()].find(s=>!s.ended&&s.path===o.path&&s.agent!=='cmd')
 if(other){appendDraft(resumeText(o),other.id);say('La session d’origine est fermée. Message préparé dans un autre onglet du projet.',true)}
 else say('La session d’origine est fermée. Ouvre une session de ce projet : l’opération '+o.id+' figure dans son contexte.',true)
}
function opSteps(m){
 const c=document.querySelector('[data-op="'+CSS.escape(m.value)+'"]');if(!c)return
 c.querySelector('.steps')?.remove()
 const d=el('div',c);d.className='steps'
 for(const s of m.rows)el('small',d,s.date+' · '+(opText[s.etat]||s.etat)+' · '+[clientText(s.client),s.agent,s.preuve,s.detail].filter(Boolean).join(' · '))
}
function publication(q){
 const c=svc.config
 el('p',body,'Les agents publient avec leurs outils Atelier, dans les limites accordées. Chaque remplacement garde la version en ligne précédente, puis compare l’empreinte du fichier public.')
 el('h3',body,'Copies du site avant remplacement')
 el('div',body).id='remoteList'
 send('remoteCopies',{path:q.path})
 el('h3',body,'Navigateur de test isolé')
 el('p',body,'Captures ordinateur et mobile, thèmes clair et sombre, sans ton profil Chrome. Les liens de chaque page sont contrôlés.')
 const pages=el('textarea',body);pages.rows=2;pages.value=c.url?c.url.replace(/\/$/,'')+'/\n'+c.url.replace(/\/$/,'')+'/en/':''
 pages.placeholder='Une adresse par ligne, FR puis EN'
 btn(body,'Lancer les captures',()=>send('capture',{path:q.path,value:pages.value}),'primary')
 el('div',body).id='captures'
 el('h3',body,'Search Console')
 const day=n=>new Date(Date.now()-n*86400000).toISOString().slice(0,10),r=row()
 const from=el('input',r),to=el('input',r),dim=el('select',r);from.type=to.type='date';from.value=day(29);to.value=day(2)
 for(const [v,t] of [['query','Requêtes'],['page','Pages'],['country','Pays'],['device','Appareils'],['date','Jours']]){const o=el('option',dim,t);o.value=v}
 btn(r,'Lire',()=>send('seo',{path:q.path,name:from.value,brief:to.value,value:dim.value}))
 el('div',body).id='seo'
}
function drawCaptures(m){
 const box=$('captures');if(!box)return
 box.replaceChildren()
 el('p',box,m.liens+' liens contrôlés · '+(m.casses.length?m.casses.length+' cassé(s)':'aucun lien cassé')).className=m.casses.length?'coral':''
 for(const l of m.casses)el('small',box,(l.code||l.erreur)+' · '+l.adresse+' · depuis '+l.page)
 const g=el('div',box);g.className='grid'
 for(const v of m.vues){
  const b=btn(g,'',()=>v.capture&&send('showPath',{value:v.capture}))
  if(v.thumb)el('img',b).src=v.thumb
  el('b',b,v.format+' · '+v.theme);el('small',b,v.erreur||(v.langue||'langue non déclarée')+' · '+v.titre)
  if(v.debordement>1)el('small',b,'Déborde de '+v.debordement+' px').className='coral'
 }
}
function drawSeo(v){
 const box=$('seo');if(!box)return
 box.replaceChildren()
 el('b',box,'Mesures · '+v.propriete)
 el('p',box,'Période du '+v.periode.debut+' au '+v.periode.fin+' · dernière date disponible : '+v.derniere_date_disponible)
 const t=v.total;el('p',box,t?t.clics+' clics · '+t.impressions+' impressions · position moyenne '+Number(String(t.position).replace(',','.')).toFixed(1):'Aucune donnée sur cette période.')
 if(v.lignes.length){const tb=el('table',box);const h=el('tr',tb);for(const x of ['','Clics','Impressions','Position'])el('th',h,x||' ')
  for(const l of v.lignes){const tr=el('tr',tb);for(const x of [l.cle,l.clics,l.impressions,Number(String(l.position).replace(',','.')).toFixed(1)])el('td',tr,String(x))}}
 for(const s of v.sitemaps)el('small',box,'Sitemap · '+s.adresse+' · lu le '+when(s.lu)+' · '+(s.erreurs||0)+' erreur(s)')
 el('h3',box,'Limites');for(const l of v.limites)el('small',box,l)
 el('h3',box,'Recommandations');el('p',box,v.recommandations)
}
const zones=[['Romance Standard Time','Paris'],['GMT Standard Time','Londres'],['UTC','UTC'],['Eastern Standard Time','New York'],['Pacific Standard Time','Los Angeles'],['Tokyo Standard Time','Tokyo']]
function watchPage(q){
 const c=svc.config
 el('p',body,'Atelier AI contrôle ces adresses tant qu’il est ouvert, même réduit près de l’horloge. Une seule alerte par panne, puis un message au rétablissement.')
 for(const [i,s] of c.surveillances.entries()){
  const box=el('div',body);box.className='svcRow'
  const h=row(box);el('b',h,s.url||'Nouvelle adresse');chip(h,s.pause?'En pause':s.etat==='panne'?'Panne':s.etat==='ok'?'En ligne':'Pas encore contrôlé',s.pause?'annule':s.etat==='panne'?'echec':s.etat==='ok'?'ok':'averifier')
  el('span',h).className='spacer';btn(h,s.pause?'Relancer':'Mettre en pause',()=>{s.pause=!s.pause;saveServices(q)});btn(h,'Retirer',()=>{c.surveillances.splice(i,1);saveServices(q)})
  if(s.dernier)el('small',box,'Dernier contrôle · '+when(s.dernier)+' · '+s.detail+(s.depuis?' · depuis le '+when(s.depuis):''))
  const r=row(box),put=(k,type,hint,w)=>{const x=el('input',r);x.type=type;x.value=s[k]??'';x.placeholder=x.title=hint;if(w)x.style.maxWidth=w;x.oninput=()=>{s[k]=type==='number'?Math.max(1,Number(x.value)||30):x.value;svcDirty=true;unsaved()}}
  put('url','url','https://…');put('minutes','number','Fréquence en minutes','90px');put('debut','time','Début des contrôles','110px');put('fin','time','Fin des contrôles','110px')
  const z=el('select',r);for(const [v,t] of zones){const o=el('option',z,t);o.value=v}z.value=s.zone||zones[0][0];z.onchange=()=>{s.zone=z.value;svcDirty=true;unsaved()}
 }
 const r=row()
 btn(r,'＋ Adresse',()=>{c.surveillances.push({id:'',url:c.surveillances.length?'':c.url||'',minutes:30,zone:zones[0][0],debut:'',fin:'',pause:false});svcDirty=true;drawServices(q);unsaved()})
 btn(r,'Enregistré',()=>saveServices(q),'primary').id='svcSave'
 el('small',body,'Fréquence en minutes. Sans heures, le contrôle a lieu jour et nuit.')
}
function drawFollow(m){
 const box=$('follow');if(!box)return
 box.replaceChildren()
 for(const x of m.projects){
  const q=projects.find(v=>v.path===x.path);if(!q)continue
  const d=meta(q),c=el('div',box);c.className='svcRow'
  const h=row(c);el('b',h,x.name);chip(h,x.linked?'Relié':'Non relié',x.linked?'ok':'annule')
  if(x.blocked.length)chip(h,x.blocked.length+' blocage(s)','bloque')
  if(x.open)chip(h,x.open+' en cours','prepare')
  for(const w of x.watch.filter(w=>w.etat==='panne'&&!w.pause))chip(h,'Panne · '+w.url,'echec')
  el('span',h).className='spacer'
  btn(h,'Opérations',()=>{opsAll=false;opsFilter='';openPage('Opérations',q)});btn(h,'Connexions',()=>openPage('Connexions',q))
  const live=[...sessions.values()].filter(s=>!s.ended&&s.path===x.path)
  for(const s of live)btn(row(c),states[s.state]+' · '+s.label.textContent,()=>{panel.close();activate(s.id)})
  if(d.progress||d.next)el('p',c,[d.progress,d.next].filter(Boolean).join(' · ').slice(0,260))
  for(const b of x.blocked)el('p',c,'Bloqué · '+[b.cible,b.detail].filter(Boolean).join(' · ').slice(0,240)).className='coral'
  if(x.agents.length)el('small',c,'Agents · '+x.agents.join(', '))
  if(x.last.length)el('small',c,'Dernière vérification · '+x.last[0].date+' · '+x.last[0].cible)
  const bad=x.checks.filter(v=>!['ok','configurer'].includes(v.etat));if(bad.length)el('small',c,'À revoir · '+bad.map(v=>serviceName[v.service]+(v.client?' '+agentName(v.client):'')).join(', '))
  if(d.reports?.length)btn(c,'Ouvrir le dernier rapport',()=>{openPage('Mémoire',q);preview(q,d.reports[0].Name)},'plain coral')
 }
}
function serviceMessage(m,s){
 const here=panel.open&&target?.path===m.path&&servicePages.includes(section)
 switch(m.op){
 case 'svc':if(here){if(svcDirty&&svc)Object.assign(svc,{checks:m.checks,rights:m.rights,files:m.files});else{svc=m;const y=panel.scrollTop,open=[...body.querySelectorAll('details[open]>summary')].map(x=>x.textContent);drawServices(target);for(const d of body.querySelectorAll('details'))if(open.includes(d.firstChild.textContent))d.open=true;panel.scrollTop=y}}break
 case 'svcBusy':case 'svcIdle':case 'svcFail':
  if(m.op==='svcFail'){savedNote=m.value;if(here&&$('svcState')){$('svcState').textContent=m.value;$('svcState').hidden=false}else say(m.value);break}
  if(here&&$('svcState')){if(m.op==='svcBusy'){savedNote='';$('svcState').textContent=m.value;$('svcState').hidden=false}else if(!savedNote)$('svcState').hidden=true}
  if(m.op==='svcIdle'&&here&&section!=='Publication'&&section!=='Opérations'&&section!=='Suivi')send('svc',{path:m.path})
  break
 case 'ops':if(section==='Décisions'&&m.path)send('journal',{path:''});else{opsRows=m.rows;drawOps()}break
 case 'opHistory':opSteps(m);break
 case 'opOrigin':origins.set(m.value,m);for(const o of opsRows)if(o.id===m.value&&o.etat==='bloque'){const c=document.querySelector('[data-op="'+CSS.escape(o.id)+'"]');if(c){c.replaceChildren();blockedCard(c,o)}}break
 case 'follow':drawFollow(m);break
 case 'remoteCopies':{const b=$('remoteList');if(!here||!b)break;b.replaceChildren();if(!m.rows.length)el('p',b,'Aucune copie distante.');for(const k of m.rows){const r=row(b);el('span',r,k.date+' · '+k.cible).className='stretch';btn(r,'Remettre en ligne',()=>send('remoteRestore',{path:m.path,value:k.id}))}break}
 case 'captures':if(here)drawCaptures(m);break
 case 'seo':if(here)drawSeo(m.value);break
 case 'hosts':{const b=$('hosts');if(!here||!b)break;b.replaceChildren();el('small',b,'Compare avec la documentation de l’hébergeur avant de copier. Cette lecture seule ne prouve pas l’identité du serveur.');for(const h of m.hosts)el('p',b,h.type+' · SHA256:'+h.print).className='selectable';break}
 case 'say':say(m.value,true);break
 case 'warn':say(m.value);break
 case 'alert':announce({kind:'ask',title:m.value,open:()=>openAbout('Surveillance',m.path)});break
 case 'blocked':
  announce({kind:'ask',title:m.name+' · Intervention demandée',text:m.detail||m.cible,open:()=>{if(!modal.open)openPage('Décisions',p)}})
  break
 case 'shared':
  blockedCount=m.count;showDecisions()
  if(panel.open&&section==='Décisions'&&$('opList'))send('journal',{path:''})
  if(p)send('opsBrief',{path:p.path})
  if(panel.open&&section==='Opérations'&&target)send('journal',{path:opsAll?'':target.path})
  if(panel.open&&section==='Suivi')send('follow')
  break
 case 'opsBrief':{const q=projects.find(v=>v.path===m.path);if(q&&(meta(q).ops||'')!==m.value){meta(q).ops=m.value;persist();if(q===p)displayProject()}break}
 default:return false
 }
 return true
}
function openAbout(page,path){const q=projects.find(v=>v.path===path);if(q&&!modal.open){opsAll=false;opsFilter=page==='Opérations'?'bloque':'';openPage(page,q)}}
$('watchAll').onclick=()=>openPage('Suivi',p)
// Part of --test: every page is drawn from the real answers of the host.
function exerciseServices(){
 window.probing=['Connexions','Autorisations','Publication','Surveillance','Suivi','Opérations'];nextServiceProbe()
}
function nextServiceProbe(){
 const name=window.probing.shift()
 if(!name){window.probing=null;panel.close();exerciseMove();return}
 openPage(name,p)
 setTimeout(()=>{
  const n=body.textContent
  const want={Connexions:'Projet non relié',Autorisations:'Droits en vigueur',Publication:'Navigateur de test isolé',Surveillance:'Une seule alerte',Suivi:p.name,'Opérations':'Aucune opération'}[name]
  if(!n.includes(want))return send('result',{value:'Page '+name+' : '+n.slice(0,160)})
  nextServiceProbe()
 },450)
}
