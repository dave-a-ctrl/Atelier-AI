// UI state is local to this WebView2 profile. Never write terminal output to disk.
const panel=$('panel'),body=$('body'),storageKey='atelier-workspace-1'
// Damaged or missing: start empty, keep what was there, and ask the host for its latest copy before anything is written.
let memoryLost=false
function readStore(){
 const raw=localStorage.getItem(storageKey),blank={projects:{},prefs:{notify:true},prompts:[],tabs:[]}
 try{const v=JSON.parse(raw);if(wholeStore(v))return v}catch{}
 memoryLost=true;if(raw)localStorage.setItem(storageKey+'-abime',raw)
 return blank
}
const store=readStore()
const prefs=store.prefs
const meta=q=>store.projects[q.path]??={records:[],messages:[],links:[]}
const agentName=a=>({cmd:'CMD',claude:'Claude',codex:'Codex'})[a]
let section='',target,restored=false,splitPair=[],previewWanted,restoreList=[...store.tabs]
function uuid(){return crypto.randomUUID?.()||'xxxxxxxx-xxxx-4xxx-yxxx-xxxxxxxxxxxx'.replace(/[xy]/g,c=>((crypto.getRandomValues(new Uint8Array(1))[0]&(c==='x'?15:3))|(c==='x'?0:8)).toString(16))}
// The host keeps a second copy, at most every 30 seconds, and when the window closes.
let copyTimer=0
function copyMemory(){clearTimeout(copyTimer);copyTimer=0;if(!test&&!memoryLost)send('memory',{value:JSON.stringify(store)})}
function persist(){
 if(test||memoryLost)return
 try{localStorage.setItem(storageKey,JSON.stringify(store));copyTimer||=setTimeout(copyMemory,30000);return true}catch{error('Stockage local plein. Réduis les historiques.')}
}
function btn(parent,title,fn,cls=''){
 const e=el('button',parent,title);e.className=cls;e.onclick=fn;return e
}
function row(parent=body){const r=el('div',parent);r.className='row';return r}
function field(key,title,obj,rows=3,max=1800){
 const l=el('label',body,title),a=el('textarea',body)
 a.id='field-'+key;l.htmlFor=a.id;a.rows=rows;a.value=obj[key]||'';a.maxLength=max
 a.oninput=()=>{obj[key]=a.value;persist();displayProject()}
 return a
}
function toggle(title,obj,key){
 const l=el('label',body),c=el('input',l);c.type='checkbox';c.checked=!!obj[key]
 l.append(title);c.onchange=()=>{obj[key]=c.checked;persist()}
}
function summary(q){return memoryText(meta(q))}
const latest=new Map(),syncRequests=new Map()
function syncProject(q,force=false){
 syncRequests.set(q.path,force)
 send('files',{path:q.path})
}
function receiveReports(q,m){
 const d=meta(q)
 const requested=syncRequests.has(q.path),force=syncRequests.get(q.path)===true
 syncRequests.delete(q.path)
 latest.set(q.path,m.handoff)
 q.folder=m.folder
 d.ops=m.ops||''
 d.reports=m.files
 d.issue=m.issue||m.handoff?.warning||''
 const updated=importHandoff(d,m.handoff,force)
 persist()
 if(panel.open&&target?.path===q.path&&section==='Mémoire'&&(requested||updated)){
  if(!panel.querySelector('textarea:focus'))openPage('Mémoire',q)
 }
 if(p===q)displayProject()
}
function memoryField(key,title,d,rows,max){
 const a=field(key,title,d,rows,max)
 const hint=el('small',body)
 const mark=()=>{hint.textContent=d.locks?.[key]?'Modification manuelle conservée · cliquer pour reprendre les mises à jour':'Actualisé par les rapports'}
 mark()
 a.addEventListener('input',()=>{d.locks??={};d.locks[key]=true;mark();persist()})
 hint.style.cursor='pointer'
 hint.onclick=()=>{
  if(!d.locks?.[key])return
  delete d.locks[key]
  const h=latest.get(target.path)
  if(h?.[key])d[key]=a.value=h[key]
  mark();persist();displayProject()
 }
}
function loadProject(q){
 const d=meta(q)
 latest.delete(q.path)
 $('agent').value=d.agent||'claude'
 send('files',{path:q.path})
}
function displayProject(){
 const short=mode.value==='smart'
 for(const k of ['dash','pin','brief'])$(k).disabled=!p
 $('brief').hidden=!short||!p
 $('launch').textContent=(short?'Reprendre avec ':'Démarrer ')+agentName($('agent').value)+'  ↗'
 const cards=$('homeCards');cards.replaceChildren();showHome();showHead()
 if(!p)return
 const d=meta(p),n=summary(p).length
 $('pin').textContent=d.pin?'★':'☆'
 $('brief').textContent=n?'Aperçu · '+n+' caractères':'Préparer la mémoire'
 if(short&&!n)$('launch').textContent=d.reports?.length?'Préparer la reprise':'Nouvelle session · '+agentName($('agent').value)
 if(d.sourceName)el('small',cards,d.sourceType+' · '+d.sourceName).title=d.sourceName
 const last=d.records[0]
 if(last)el('small',cards,'Dernière session · '+last.date+' · '+last.title)
 if(d.next)el('p',cards,d.next.slice(0,200))
 for(const name of ['Tableau de bord','Mémoire','Historique','Sauvegardes'])btn(cards,name,()=>openPage(name))
 if(restoreList.length)btn(cards,'Projets précédents ('+restoreList.length+')',()=>openPage('Retour'))
}
const tabRecord=s=>({path:s.path,agent:s.agent,title:s.label.textContent,session:s.session,active:s.id===current,cle:s.cle,state:s.state,replies:s.replies})
function rememberTabs(){
 if(test||!restored)return
 store.tabs=[...sessions.values()].filter(s=>!s.ended).map(tabRecord)
 persist()
}
// Clients that went on without the window get their tab back, with its name, its place and what it had shown.
function attachAll(sheets){
 const known=[...restoreList],place=f=>{const i=known.findIndex(t=>t.cle===f.cle);return i<0?known.length:i}
 let front=0
 for(const f of [...sheets].sort((a,b)=>place(a)-place(b))){
  const item=known.find(t=>t.cle===f.cle),name=projects.find(v=>v.path===f.projet)?.name||f.projet.split('\\').pop()
  const s=openTab({path:f.projet,name,agent:f.agent,session:item?.session||f.session,title:item?.title||agentName(f.agent)+' · '+name})
  // What ended while the window was closed is news. What was already finished is not.
  s.back=!item||['idle','done'].includes(item.state);s.replies=item?.replies;s.attached=s.replay=true
  if(item?.active)front=s.id
  send('attach',{id:s.id,value:f.cle,session:s.session,excludes:meta(s).excludes})
 }
 restoreList=restoreList.filter(t=>!sheets.some(f=>f.cle===t.cle))
 if(front)activate(front)
 if(sheets.length)news(sheets.length>1?sheets.length+' sessions retrouvées':'Session retrouvée')
}
function restoreWorkspace(sheets){
 if(restored||test)return
 restored=true
 if(store.recovered){news('Mémoire des projets reprise de la copie du '+store.recovered,null,true);delete store.recovered;persist()}
 if(sheets?.length)attachAll(sheets)
 if(prefs.reopen&&restoreList.length)openPage('Retour')
 offerNews()
}
function layoutTabs(focus=true){
 if(!splitPair.includes(current)||splitPair.some(id=>!sessions.has(id)))splitPair=[]
 $('split').classList.toggle('active',!!splitPair.length)
 for(const [id,s] of sessions){
  const active=current===id
  s.box.hidden=!active&&!splitPair.includes(id)
  s.box.className=splitPair.length?(splitPair[0]===id?'left':'right')+(active?' focused':''):''
  s.tab.className=active?'active':''
  if(!s.box.hidden&&!s.replay)s.fit.fit()
  if(active&&focus){s.term.focus();s.tab.scrollIntoView({block:'nearest'})}
 }
}
function installTab(s){
 s.badge=el('em',s.tab);s.tab.insertBefore(s.badge,s.tab.lastElementChild.previousElementSibling)
 s.box.addEventListener('mousedown',()=>{if(current!==s.id)activate(s.id)},true)
 s.tab.ondblclick=()=>{
  const title=prompt('Nom de cet onglet',s.label.textContent)?.trim()
  if(title){s.label.textContent=title;if(s.record)s.record.title=title;rememberTabs()}
 }
 s.tab.onpointerdown=e=>{if(!e.button&&e.target.tagName!=='I')dragTab(s,e)}
}
// Pointer events: file drops on the window keep their own drag and drop.
function dragTab(s,down){
 const nav=$('tabs');let moved=false
 const move=e=>{
  if(!moved&&Math.abs(e.clientX-down.clientX)<7)return
  if(!moved){moved=true;s.tab.classList.add('moving');try{nav.setPointerCapture(down.pointerId)}catch{}}
  const edge=nav.getBoundingClientRect()
  if(e.clientX>edge.right-30)nav.scrollLeft+=12
  else if(e.clientX<edge.left+30)nav.scrollLeft-=12
  const next=[...nav.children].find(t=>{const r=t.getBoundingClientRect();return t!==s.tab&&e.clientX<r.left+r.width/2})||null
  if(next!==s.tab.nextElementSibling)nav.insertBefore(s.tab,next)
 }
 const end=()=>{
  document.removeEventListener('pointermove',move);document.removeEventListener('pointerup',end);document.removeEventListener('pointercancel',end)
  if(!moved)return
  s.tab.classList.remove('moving')
  const order=[...nav.children],all=[...sessions.values()].sort((a,b)=>order.indexOf(a.tab)-order.indexOf(b.tab))
  sessions.clear();for(const v of all)sessions.set(v.id,v)
  rememberTabs()
 }
 document.addEventListener('pointermove',move);document.addEventListener('pointerup',end);document.addEventListener('pointercancel',end)
}
function registerSession(s){
 const d=meta(s)
 if(s.attached){
  s.record=d.records.find(r=>r.cle===s.cle)||d.records.find(r=>s.session&&r.session===s.session)
  if(s.record){s.changes=s.record.changes||s.changes;setState(s,'idle');rememberTabs();return}
 }
 s.record={session:s.session,title:s.label.textContent,date:new Date().toLocaleString('fr-FR'),agent:s.agent,key:s.key,cle:s.cle,changes:s.changes}
 d.records.unshift(s.record);d.records.length=Math.min(32,d.records.length)
 setState(s,'idle');rememberTabs()
}
const states={interrupted:'Interrompu',idle:'Disponible',busy:'En cours',agents:'A répondu, agents en cours',ask:'Validation requise',done:'Terminé',ended:'Fermé'}
const running=state=>state==='busy'||state==='agents'
function setState(s,state){
 if(s.state!==state){
  if(running(state)){if(!running(s.state))s.since=Date.now()}
  else if(running(s.state))s.duration=Date.now()-s.since
  // Reading the journal of a resumed conversation is not a new result.
  if((state==='ask'||state==='done')&&!(s.back&&s.state==='idle')&&!(state==='done'&&(missionTab(s.id)||talkTab(s.id)))){if(!test)chime(state);remember(s.label.textContent+(state==='ask'?' attend ta réponse':' a répondu'),overTab(s.id),state==='ask',s.id)}
  // The end of its helpers is not a new answer: what has been read stays read.
  s.read=onScreen(s.id)||!!s.back&&s.state==='idle'||state==='done'&&s.replies>0&&s.seenReplies===s.replies
 }
 const change=s.state!==state;s.state=state;nameTab(s);if(change&&state!=='ask')releaseText(s);if(change)showDecisions();else paintProjects()
}
// A finished tab is blue until its result has been on screen, then green.
function nameTab(s){
 const ready=s.state==='done'&&s.read
 s.tab.dataset.state=ready?'idle':s.state
 s.tab.title=(s.unread?s.unread+(s.unread>1?' nouveaux messages':' nouveau message')+' · ':'')+states[ready?'idle':s.state]+(s.state==='agents'?' ('+s.wait+')':'')+' · Double-clic pour renommer, glisser pour déplacer'
}
// Enter in a client that gives its own state proves nothing: it may only close a menu.
function typed(s){
 if(!s||s.ended)return
 if(!s.official)return markBusy(s)
 s.saved=null;s.last=Date.now();showFinish()
}
function markBusy(s){
 if(!s||s.ended)return
 s.saved=null;s.last=Date.now();s.sawOutput=false;setState(s,'busy');showFinish()
}
function observe(s,text){
 const plain=text.replace(/\x1b\][^\x07]*\x07/g,'').replace(/\x1b\[[0-?]*[ -/]*[@-~]/g,'').trim()
 if(!plain)return
 s.last=Date.now();s.sawOutput=true
 const context=plain.match(/(\d{1,3}%)[^\n]{0,15}context(?: left)?|context[^\n]{0,15}?(\d{1,3}%)/i)
 if(context)s.context=context[0]
 const sid=plain.match(/(?:codex resume|claude --resume)\s+([0-9a-f-]{36})/i)
 if(sid&&s.record){s.record.session=s.session=sid[1];persist()}
 if(s.resumed&&/No conversation found/.test(plain)){s.resumed=false;error('Claude ne retrouve pas cette conversation dans ce dossier. Choisis « Reprise courte » pour continuer avec la mémoire du projet.')}
 // The words on the screen are only a guess: they no longer count once the client has spoken for itself.
 if(s.official)return
 if(/do you want to (?:allow|proceed)|would you like to (?:run|make|allow)|yes,? and don.t ask|autoriser cette|allow once|approve this|waiting for approval/i.test(plain))setState(s,'ask')
 else if(!s.stats&&/esc to interrupt|esc to cancel|working…|thinking…/i.test(plain))setState(s,'busy')
 else if(!s.stats&&s.state==='busy'&&/worked for \d|baked for \d|cooked for \d|crunched for \d|✻ .* for \d/i.test(plain)){setState(s,'done');received(s,1)}
}
setInterval(()=>{
 for(const s of sessions.values()){
  if(s.id===current){
   const seconds=Math.floor((running(s.state)?Date.now()-s.since:s.duration||0)/1000)
   $('status').textContent=states[s.state]+(s.state==='agents'?' : '+s.wait:'')+' · '+Math.floor(seconds/60)+' min '+seconds%60+' s · '+(s.stats?.total?countFR(s.stats.total)+' tokens · ':'')+(s.context?s.context+' · ':'')+s.path
   $('status').title=(s.monitorIssue||usageText(s.stats))+' · '+s.path
   $('activity').textContent='Activité · '+s.changes.length
  }
 }
 paintProjects()
},1000)
function openPage(name,q=p,record=null,query='',offset=0){
 if(!panel.open||section!==name||target!==q)countPage(name)
 target=q;section=name
 if(!panel.open)showPanel()
 body.dataset.page=name;panel.scrollTop=0;body.replaceChildren();$('sections').replaceChildren()
 $('panelTitle').textContent=(q&&!['Décisions','File d’attente','Missions','Mémoire commune','Échanges'].includes(name)&&!fresh()?q.name+'  /  ':'')+(fresh()&&pageNames[name]||name)
 showHead()
 if(q&&!fresh())for(const page of ['Décisions','Missions','Échanges','File d’attente','Mémoire commune','Tableau de bord','Mémoire','Tâches','Sessions','Historique','Raccourcis','Rendus','Activité','Sauvegardes','Consommation','Prompts','Options',...servicePages])btn($('sections'),page,()=>openPage(page,q),name===page?'active':'plain')
 const d=q?meta(q):null
 if(freshPage(name,q,d)||studioPage(name,q,d,record,query,offset))return
 if(name==='Options'){
  btn(body,'À propos · Atelier AI '+release,()=>openPage('À propos',q),'primary')
  lookOptions(q);el('h3',body,'Fermeture et sons')
  toggle('Demander automatiquement le rapport à la fermeture des sessions disponibles',prefs,'autoReport')
  el('small',body,'Une requête peut consommer des tokens. Laisse la saisie du client vide avant de fermer.')
  soundOptions();voiceOptions();micOptions()
  toggle('Proposer les onglets précédents au démarrage',prefs,'reopen')
  el('small',body,'Une session laissée au travail revient toujours d’elle-même.')
  toggle('Garder les 12 dernières images collées par projet sur ce PC',prefs,'retain')
  toggle('Retenir les messages dictés et les prompts utilisés (50 par projet)',prefs,'history')
  el('p',body,'Les historiques enregistrés restent sur ce PC. Aucun envoi automatique au redémarrage. Les événements des clients alimentent les états et les compteurs. Sans journal compatible, seuls les indices visibles du terminal sont disponibles.')
  if(q){
   field('excludes','Dossiers supplémentaires à ignorer, séparés par des virgules',d,2)
   btn(body,'Effacer les messages mémorisés',()=>{d.messages=[];persist();openPage(name,q)})
  }
  if(restoreList.length)btn(body,'Retrouver les onglets précédents',()=>openPage('Retour'))
  const safe=row()
  btn(safe,'Copies de la mémoire',()=>openPage('Copies de la mémoire',q));btn(safe,'Journal d’erreurs',()=>openPage('Journal d’erreurs',q))
  return
 }
 if(name==='Retour'){
  const all=restoreList.filter(t=>projects.some(v=>v.path===t.path))
  if(all.length)btn(body,all.length>1?'Reprendre les '+all.length+' onglets':'Reprendre l’onglet',()=>resumeAll(all),'primary')
  el('p',body,'Tu peux aussi choisir une seule session. Chaque ouverture lance le client correspondant, sans envoyer de message.')
  for(const item of restoreList){
   const proj=projects.find(v=>v.path===item.path)
   if(proj)btn(body,item.title+' · '+item.path,()=>resume(proj,item),'file')
  }
  return
 }
 if(!q)return
 if(name==='Mémoire'){
  el('p',body,'La reprise courte partage les deux premiers niveaux avec Claude ou Codex. Les archives restent sur le disque. Les notes privées ne sont jamais incluses.')
  if(d.sourceName)el('small',body,d.sourceType+' · '+d.sourceName).title=d.sourceName
  if(d.sourceName&&d.automatic===false)el('small',body,'Actualisation suspendue. La fiche choisie est conservée.')
  if(d.issue)el('p',body,d.issue).className='coral'
  const auto=el('label',body),c=el('input',auto);c.type='checkbox';c.checked=d.automatic!==false
  auto.append('Actualiser la mémoire et les accès depuis le dernier rapport')
  c.onchange=()=>{d.automatic=c.checked;persist();if(c.checked)syncProject(q)}
  const action=row()
  btn(action,'Voir le texte transmis',()=>openPage('Aperçu',q))
  btn(action,'Dernier rapport',()=>{if(d.reports?.length)preview(q,d.reports[0].Name);else error('Aucun rapport détecté.')})
  btn(action,'Actualiser',()=>syncProject(q))
  if(latest.get(q.path))btn(action,'Réimporter',()=>{
   if(confirm('Remplacer les champs de la fiche, même modifiés manuellement ? Les consignes personnelles et notes privées seront conservées.'))syncProject(q,true)
  })
  el('h3',body,'1 · Mémoire permanente')
  field('rules','Consignes personnelles conservées',d,2,650)
  memoryField('permanent','Objectif et décisions durables',d,4,700)
  el('h3',body,'2 · Mémoire immédiate')
  memoryField('memo','État du travail et précautions',d,5,1700)
  memoryField('next','Prochaine étape et validations',d,3,500)
  memoryField('progress','Avancement',d,1,160)
  if(fresh())btn(body,'Ouvrir les notes privées',()=>openNotes(true));else field('private','Notes privées · jamais transmises',d,3,12000)
  el('h3',body,'3 · Archives à la demande')
  if(!d.reports?.length)el('small',body,'Pas encore de rapport. Utilise Fin de session ou configure le dossier des rapports.')
  if(d.reports?.length){
   for(const f of d.reports)btn(body,f.date+' · '+f.Name,()=>preview(q,f.Name),'file')
  }
 }
 if(name==='Aperçu'){
  const text=summary(q)
  el('p',body,text.length+' caractères de mémoire · plafond 3 200. La consommation réelle dépend du client et des fichiers qu’il lit.')
  el('pre',body,text||'Fiche vide. Prépare la mémoire à partir du dernier rapport.')
  btn(body,'Modifier',()=>openPage('Mémoire',q))
 }
 if(name==='Sessions'){
  btn(body,'Rechercher dans les conversations',()=>openPage('Historique',q),'primary')
  btn(body,'Parcourir les conversations de '+agentName($('agent').value),()=>{panel.close();select(q);start('history')})
  if(!d.records.length)el('p',body,'Les sessions ouvertes ici apparaîtront dans cette liste.')
  for(const r of d.records){
   const line=row()
   btn(line,r.date+' · '+r.title,()=>resume(q,r),'stretch')
   if(r.session)btn(line,'Lire',()=>openPage('Historique',q,r))
   if(r.report)btn(line,'Rapport',()=>preview(q,r.report))
   btn(line,'Fichiers',()=>showChanges(q,r.changes))
  }
 }
 if(name==='Activité'){
  const s=sessions.get(current)
  el('p',body,'Suivi des fichiers du dossier pendant la session, y compris les changements faits par d’autres logiciels. Les caches et les exclusions des options sont ignorés.')
  const ways=row();btn(ways,'Annuler une tâche',()=>openPage('Tâches',q),'primary');btn(ways,'Sauvegardes et restauration',()=>openPage('Sauvegardes',q))
  const changes=s?.path===q.path?s.changes:d.records[0]?.changes
  renderChanges(q,changes)
 }
 if(name==='Raccourcis')shortcuts(q,d)
 if(name==='Rendus'||name==='Captures'){
  const clips=name==='Captures'
  if(clips)toggle('Conserver les prochaines captures collées avec Ctrl + V',prefs,'retain')
  else btn(body,'Choisir le dossier des rendus',()=>pick(q,'gallery',false))
  el('p',body,clips?'Clique sur une image pour écrire son chemin dans la console.':'Dernières images du projet. Clique pour les situer dans l’Explorateur.')
  const sources=renderSources(d)
  const folder=sources.find(l=>l.path===d.activeRender)?.path||sources[0]?.path
  if(!clips&&sources.length){
   const choices=row()
   for(const l of sources)btn(choices,l.name,()=>{d.activeRender=l.path;persist();openPage('Rendus',q)},l.path===folder?'active':'').title=l.path
   el('small',body,folder).title=folder
   btn(body,'Ouvrir dans l’Explorateur',()=>send('showPath',{value:folder}),'plain coral')
  }
  if(!clips&&!folder){el('p',body,'Choisis un dossier pour charger les miniatures.');return}
  send(clips?'clips':'gallery',{path:q.path,value:folder,folder:d.excludes})
 }
 if(name==='Prompts'){
  const s=sessions.get(current)
  const templates=['Résume les décisions et les tâches restantes en cinq lignes.','Vérifie les modifications et indique les tests effectués.','Propose un plan court et attends mon accord.']
  const add=el('textarea',body);add.placeholder='Nouveau prompt réutilisable'
  btn(body,'Enregistrer le prompt',()=>{if(add.value.trim()){store.prompts.unshift(add.value.trim());persist();openPage(name,q)}})
  for(const [i,t] of [...store.prompts,...templates].entries()){
   const r=row()
   btn(r,t,()=>appendDraft(t),'stretch')
   if(i<store.prompts.length)btn(r,'×',()=>{store.prompts.splice(i,1);persist();openPage(name,q)})
  }
  el('h3',body,'Messages mémorisés')
  if(!prefs.history)toggle('Mémoriser les prochaines insertions',prefs,'history')
  for(const text of d.messages)btn(body,text,()=>appendDraft(text),'file')
 }
}
function renderChanges(q,changes=[]){
 if(!changes.length)el('p',body,'Aucun changement enregistré.')
 for(const c of changes){
  const label=({Changed:'Modifié',Created:'Créé',Deleted:'Supprimé',Renamed:'Renommé',Error:'Alerte'})[c.kind]
  btn(body,c.time+' · '+label+' · '+(c.old?c.old+' → ':'')+c.value,()=>send('showPath',{value:c.kind==='Deleted'?q.path:q.path+'\\'+c.value}),'file')
 }
}
function showChanges(q,changes){body.replaceChildren();renderChanges(q,changes)}
function resume(q,r){
 panel.close();select(q)
 if(r.agent==='cmd'){start('cmd');return}
 $('agent').value=r.agent
 start(r.session?'resume':'history',r.session)
}
// The tabs come back in their order, with their names, on the one that was open.
function resumeAll(list){
 let front=0
 for(const item of list){
  const before=serial;resume(projects.find(v=>v.path===item.path),item)
  if(serial===before)continue
  sessions.get(serial).label.textContent=item.title
  if(item.active)front=serial
 }
 restoreList=[];displayProject()
 if(front)activate(front);else rememberTabs()
}
function preview(q,file){previewWanted={path:q.path,file};send('preview',{path:q.path,value:file})}
function pick(q,key,file){
 send(file?'pickFile':'browse',{path:q.path,value:key})
}
function shortcuts(q,d){
 const actions=row()
 btn(actions,'Dossier du projet',()=>send('showPath',{value:q.path}))
 if(q.folder)btn(actions,'Rapports',()=>send('showPath',{value:q.folder}))
 btn(actions,'Dernier .blend',()=>send('latest',{path:q.path,value:'blend',folder:d.excludes}))
 btn(actions,'Dernier .uproject',()=>send('latest',{path:q.path,value:'ue',folder:d.excludes}))
 const imports=[...(d.autoLinks||[]),...(d.autoRenders||[])]
 if(imports.length)el('h3',body,'Accès détectés dans le rapport')
 for(const l of imports){
  const a=row()
  btn(a,l.name,()=>send('launchFile',{value:l.path}),'stretch').title=l.path
  btn(a,'Explorer',()=>send('showPath',{value:l.path}))
  if(!d.links.some(v=>v.path===l.path))btn(a,'Conserver',()=>{d.links.push(l);persist();openPage('Raccourcis',q)})
 }
 el('h3',body,'Accès personnalisés')
 const r=row()
 btn(r,'+ Dossier',()=>pick(q,'link',false))
 btn(r,'+ Fichier',()=>pick(q,'link',true))
 btn(r,'Miniature du projet',()=>pick(q,'cover',true))
 for(const [i,l] of d.links.entries()){
  const a=row()
  btn(a,l.name,()=>send('launchFile',{value:l.path}),'stretch').title=l.path
  btn(a,'Explorer',()=>send('showPath',{value:l.path}))
  btn(a,'×',()=>{d.links.splice(i,1);persist();openPage('Raccourcis',q)})
 }
}
// A text chosen in a page goes into the console, without being sent.
function appendDraft(text,id=current){
 if(!sessions.has(id))return error('Ouvre une session pour rédiger un message.')
 if(panel.open)panel.close()
 if(current!==id)activate(id)
 putText(text+' ',id);sessions.get(id).term.focus()
}
function extraMessage(m,s){
 if(freshMessage(m)||studioMessage(m,s))return true
 const q=projects.find(v=>v.path===m.path)
 switch(m.op){
 case 'cover':{
  if(!m.value)return true
  const b=[...$('projects').children].find(x=>x.dataset.path===m.path)
  if(b&&!b.querySelector('img')){const i=document.createElement('img');i.src=m.value;i.alt='';b.prepend(i)}
  break
 }
 case 'startError':
  if(s)closeTab(m.id,true)
  error(m.value);break
 case 'change':
  if(!s)return true
  if(s.changes[0]?.value===m.value&&m.kind==='Changed')return true
  s.changes.unshift({kind:m.kind,time:new Date().toLocaleTimeString(),value:m.value,old:m.old})
  s.changes.splice(150)
  clearTimeout(s.persistTimer);s.persistTimer=setTimeout(persist,700);break
 case 'drop':
  if(s&&m.files.length)appendDraft(m.files.map(f=>'"'+f+'"').join(' '),m.id)
  else error('Le dépôt de ce dossier est indisponible. Ajoute-le via les raccourcis.')
  break
 case 'latest':send('launchFile',{value:m.value});break
 case 'backup':
  if(test){if(m.count>0){window.probingHistory=true;openPage('Historique',p)}else send('result',{value:'Erreur copie'});break}
  if(panel.open)el('p',body,'Copie terminée · '+m.count+' fichiers · '+m.value)
  else announce({title:'Copie terminée · '+m.count+' fichiers'})
  break
 case 'picked':{
  if(['work','folder'].includes(m.value))return false
  if(!target)return true
  const d=meta(target)
  if(m.value==='link'){
   const name=prompt('Nom du raccourci',m.path.split('\\').pop())
   if(name)d.links.push({name,path:m.path})
  }else if(m.value==='cover'){
   if(!/\.(png|jpe?g|bmp|gif)$/i.test(m.path)){error('Choisis une image PNG, JPEG, BMP ou GIF.');return true}
   d.cover=m.path
   select(p)
  }else{d.activeRender=d.gallery=m.path;d.renderSeen=setsOf(target)[0]?.name}
  persist();openPage(section,target);break
 }
 case 'preview':{
  if(!q)return true
  const d=meta(q)
  if(previewWanted?.path===m.path&&previewWanted.file===m.value){
   previewWanted=null;body.replaceChildren();el('h3',body,m.value)
   el('pre',body,m.text+(m.truncated?'\n… aperçu tronqué':'')).className='reading'
   btn(body,'Charger la fiche de cette archive',()=>{
    if(!confirm('Reprendre cette archive ? Les consignes personnelles, notes et raccourcis manuels seront conservés.'))return
    if(!m.handoff||!importHandoff(d,m.handoff,true)){error('Pas de fiche exploitable. Sélectionne le texte utile et colle-le dans la mémoire.');return}
    if(m.value!==d.reports?.[0]?.Name)d.automatic=false
    persist();displayProject();openPage('Mémoire',q)
   },'primary')
   btn(body,'Explorer',()=>send('showPath',{value:q.folder+'\\'+m.value}))
  }
  break
 }
 case 'gallery':case 'clips':{
  if(!panel.open||target?.path!==m.path||section!==(m.op==='clips'?'Captures':'Rendus'))return true
  if(m.op==='gallery'&&m.folder!==(meta(q).activeRender&&renderSources(meta(q)).some(l=>l.path===meta(q).activeRender)?meta(q).activeRender:renderSources(meta(q))[0]?.path))return true
  const grid=el('div',body);grid.className='grid'
  if(!m.files?.length)el('p',body,'Aucune image disponible.')
  for(const f of m.files||[]){
   const b=btn(grid,'',()=>m.op==='clips'?appendDraft('"'+f.file+'"'):send('showPath',{value:f.file}))
   if(f.thumb)el('img',b).src=f.thumb
   el('small',b,f.file.split('\\').pop());b.title=f.file
  }
  break
 }
 default:return false
 }
 return true
}
$('agent').onchange=()=>{if(p){meta(p).agent=$('agent').value;persist()}update()}
$('panelClose').onclick=()=>panel.close()
$('pin').onclick=()=>{meta(p).pin=!meta(p).pin;persist();select(p)}
$('dash').onclick=()=>openPage('Tableau de bord')
$('brief').onclick=()=>openPage(summary(p)?'Aperçu':'Mémoire')
$('settings').onclick=()=>openPage('Options')
const activeProject=()=>projects.find(q=>q.path===sessions.get(current)?.path)||p
$('activity').onclick=()=>openPage('Activité',activeProject())
$('clips').onclick=()=>openPage('Captures',activeProject())
for(const type of ['dragover','drop','dragleave'])document.addEventListener(type,e=>{
 e.preventDefault()
 $('screen').classList.toggle('drop',type==='dragover')
 if(type!=='drop'||!current||panel.open||modal.open)return
 const files=Array.from(e.dataTransfer.files)
 if(files.length)chrome.webview.postMessageWithAdditionalObjects({op:'drop',id:current},files)
 else if(e.dataTransfer.getData('text/plain'))appendDraft(e.dataTransfer.getData('text/plain'))
})
$('fold').onclick=()=>{const a=document.querySelector('aside');a.hidden=!a.hidden;layoutTabs()}
$('split').onclick=()=>{
 if(!splitPair.length&&sessions.size<2)return error('Ouvre deux onglets avant de diviser la vue.')
 splitPair=splitPair.length?[]:[current,[...sessions.keys()].reverse().find(k=>k!==current)]
 layoutTabs();look()
}
$('full').onclick=()=>send('full')
$('tray').onclick=()=>send('tray')
let hits=[],hitIndex=-1
function search(offset=0){
 const term=sessions.get(current)?.term
 if(!term)return
 if(!offset){
  hits=[];hitIndex=-1
  const query=$('query').value.toLowerCase(),buffer=term.buffer.active
  if(query)for(let y=0;y<buffer.length;y++){
   const line=buffer.getLine(y).translateToString(true).toLowerCase()
   let i=-1
   while((i=line.indexOf(query,i+1))>=0)hits.push([i,y,query.length])
  }
 }
 if(!hits.length){$('matches').textContent='0';term.clearSelection();return}
 hitIndex=(hitIndex+(offset||1)+hits.length)%hits.length
 const [x,y,n]=hits[hits.length-1-hitIndex]
 term.scrollToLine(Math.max(0,y-3));term.select(x,y,n);$('matches').textContent=(hitIndex+1)+' / '+hits.length
}
$('query').oninput=()=>search()
$('prev').onclick=()=>search(-1)
$('next').onclick=()=>search(1)
$('dismiss').onclick=()=>{$('searchbar').hidden=true;layoutTabs()}
document.addEventListener('keydown',e=>{
 if(panel.matches(':modal')||modal.open||$('starterBox').open)return
 if(e.ctrlKey&&e.key==='Tab'){e.preventDefault();e.stopImmediatePropagation();if(!e.repeat&&sessions.size>1){count('Clavier · Ctrl + Tab');stepTab(e.shiftKey?-1:1)}return}
 if(e.key==='F11'){e.preventDefault();$('full').click()}
 if(panel.open){if(shotKey(e))e.preventDefault();else if(e.key==='Escape'&&$('menu').hidden){e.preventDefault();panel.close()}return}
 if(e.ctrlKey&&e.shiftKey&&!e.altKey&&e.key.toLowerCase()==='d'){e.preventDefault();e.stopImmediatePropagation();if(!e.repeat)toggleDict();return}
 if(e.ctrlKey&&e.key.toLowerCase()==='f'&&current){
  e.preventDefault();e.stopImmediatePropagation();$('searchbar').hidden=false;$('query').focus();$('query').select();search()
 }
 if(!$('searchbar').hidden&&e.key==='Escape')$('dismiss').click()
 if(e.target===$('query')&&e.key==='Enter')search(e.shiftKey?-1:1)
},true)
new ResizeObserver(()=>layoutTabs(false)).observe($('screen'))

function exerciseUI(){
 for(const page of ['Mémoire','Sessions','Raccourcis','Rendus','Activité','Prompts','Options','À propos','Tableau de bord','Consommation'])openPage(page,p)
 panel.close()
 const d=meta(p);d.memo='UNIQUE';d.private='ABSENT'
 if(!summary(p).includes('UNIQUE')||summary(p).includes('ABSENT'))throw Error('Mémoire privée')
 $('agent').value='claude'
 start('smart')
 $('split').click()
 if(splitPair.length!==2||sessions.get(1).box.hidden||sessions.get(2).box.hidden)throw Error('Division')
 exerciseTabs()
 openPage('À propos',p)
 updateFound({state:'new',version:'9.9.9',release,date:'',path:''})
 if(!$('updateState').textContent.includes('9.9.9')||!$('updateState').querySelector('button'))throw Error('Mise à jour')
 updateFound({state:'unknown',reason:'Hors ligne',release});if(!$('updateState').textContent.includes('Hors ligne'))throw Error('Recherche impossible')
 updateFound({state:'none',release});if($('updateState').querySelector('button'))throw Error('Déjà à jour')
 const real=start,asked=[];start=(...a)=>asked.push(a.join())
 store.resume=[{path:p.path,agent:'claude',title:'Un',session:'abc'},{path:p.path,agent:'codex',title:'Deux',session:''},{path:p.path,agent:'cmd',title:'Trois'},{path:'Z:\\absent',agent:'cmd',title:'Quatre'}]
 updated({ok:true,release,value:''})
 const again=[...body.querySelectorAll('button')].find(b=>b.textContent==='Reprendre les 3 onglets')
 if(!again||!body.textContent.includes('Mise à jour installée'))throw Error('Reprise après mise à jour')
 again.click();start=real
 if(asked.join('|')!=='resume,abc|history,|cmd'||restoreList.length||store.resume)throw Error('Onglets repris '+asked.join('|'))
 $('agent').value='claude'
 panel.close()
}
function exerciseTabs(){
 const order=()=>[...sessions.keys()].join()+[...$('tabs').children].map(t=>[...sessions.values()].find(s=>s.tab===t).id).join()
 const drag=(id,x)=>{
  const tab=sessions.get(id).tab,r=tab.getBoundingClientRect(),fire=(on,type,clientX)=>on.dispatchEvent(new PointerEvent(type,{clientX,bubbles:true,button:0}))
  fire(tab,'pointerdown',r.left+20);fire(document,'pointermove',x);fire(document,'pointerup',x)
 }
 const first=sessions.get(1).tab.getBoundingClientRect(),last=sessions.get(2).tab.getBoundingClientRect()
 drag(1,last.right-3);if(order()!=='2,12,1')throw Error('Onglet vers la droite '+order())
 drag(1,first.left+3);if(order()!=='1,21,2')throw Error('Onglet vers la gauche '+order())
 // Answers received while the tab is hidden are counted until it is opened.
 $('split').click()
 const one=sessions.get(1),say=(state,replies,wait=0,sure=false)=>studioMessage({op:'usage',state,sure,wait,replies,stats:{session:one.session}},one)
 const shows=(text,state)=>{if(one.badge.textContent!==text||one.tab.dataset.state!==state)throw Error('Pastille '+text+' '+state+' : '+one.badge.textContent+' '+one.tab.dataset.state)}
 say('busy',0);shows('','busy');say('agents',1,2);shows('1','agents');say('busy',1);say('done',3);shows('3','done')
 activate(1);shows('','idle');activate(2);say('done',3);shows('','idle');say('busy',3);say('done',4);shows('1','done')
 // A validation answered without Enter: only the word of the client ends it.
 say('ask',4);say('busy',4);shows('1','ask');say('busy',4,0,true);shows('1','busy')
 observe(one,'Do you want to proceed?');shows('1','busy');typed(one);say('done',4,0,true);typed(one);shows('1','done')
 say('ask',4,0,true);say('',4,0,true);shows('1','idle');one.official=false
 activate(1);activate(2);$('split').click()
 // Nothing covers the terminal: an event without a tab is one line of the footer, what needs the user stays there.
 let opened=0
 announce({kind:'ask',title:'Essai',text:'**Suite**\n<b>',open:()=>opened++})
 if($('news').textContent!=='Essai · **Suite** <b>'||$('news').hidden||!$('toast').hidden)throw Error('Ligne d’information')
 $('news').click();if(!opened||!$('news').hidden)throw Error('Ligne d’information ouverte')
 extraMessage({op:'shared',count:2});if($('decide').textContent!=='Décisions · 2')throw Error('Compteur du suivi')
 extraMessage({op:'shared',count:0});if($('decide').textContent!=='Décisions')throw Error('Compteur du suivi vide')
 exerciseDecisions()
 exerciseQueue()
 exerciseMissions()
 exerciseMenu()
 exerciseTalks()
 exerciseSheets()
 exerciseLook()
 exerciseVoice()
 exerciseDict()
 exerciseInk()
 exerciseOver()
}
// --test-retour: the page is loaded again under a working terminal, as after a fault of the display.
function exerciseReturn(sheets){
 const seen=text=>testOutput.replace(/\x1b\[[0-9;?]*[A-Za-z]/g,'').includes(text)
 if(!sheets.length){
  start('cmd');let sent=false
  window.returning=()=>{
   if(!sent&&testOutput.includes('>')){sent=true;send('input',{id:1,value:'echo AVANT_%OS%\r'})}
   if(seen('AVANT_Windows')){window.returning=()=>{};send('reload')}
  }
  return
 }
 attachAll(sheets)
 const s=sessions.get(1),screen=()=>{const b=s.term.buffer.active;let t='';for(let y=0;y<b.length;y++)t+=b.getLine(y).translateToString(true)+'\n';return t}
 draw(s,done=>{done();setTimeout(()=>draw(s,next=>{
  next()
  if(s.replay||s.label.textContent!=='CMD · '+p.name||screen().split('AVANT_Windows_NT').length!==2)throw Error('Retour '+s.replay+' '+screen())
  // The host answers a drawing without closing the tab, here without a client to receive it.
  const answer=micMessage;micMessage=m=>{if(m.op!=='kept')return answer(m);micMessage=answer;if(s.ended||!m.value.includes('dessin.jpg'))throw Error('Dessin '+m.value);closeTab(1,true);send('result',{value:'OK retour : terminal, écran et saisie retrouvés après rechargement'});return true}
  window.returning=()=>{if(seen('APRES_Windows')){window.returning=()=>{};send('inkPaste',{id:1,value:'C:\\dessin.jpg',data:'texte'})}}
  send('input',{id:1,value:'echo APRES_%OS%\r'})
 }),700)})
}
function exerciseMissions(){
 const sent=[],real=send,sure=window.confirm,q=projects[0],chain=meta(q).chain,press=n=>{const b=[...body.querySelectorAll('button')].find(b=>b.textContent===n);if(!b)throw Error('Bouton absent : '+n);b.click()};send=(op,d)=>sent.push({op,...d});window.confirm=()=>true
 const step=(nom,etat,d={})=>({nom,role:nom,genre:'',agent:'claude',consigne:'',etat,raison:'',question:false,valider:true,carte:false,bilan:'',suite:'',essais:0,rapport:'R.md',jetons:5000,tab:0,date:'',relecture:null,...d})
 const mission=(d,...etapes)=>extraMessage({op:'missions',rows:[{id:'m1',path:q.path,name:q.name,objectif:'<b>But</b>',etat:'encours',raison:'',plafond:3e6,jetons:12e5,date:'',courante:1,etapes,...d}]}),last=op=>sent.filter(m=>m.op===op).pop()
 try{
  delete meta(q).chain;missionForm=null;openPage('Missions',q);extraMessage({op:'missionAgents',path:q.path,rows:[{nom:'lumiere',description:'Éclairage'}]})
  press('lumiere');press('Étape libre');$('missionGoal').value='But';$('missionGoal').oninput()
  const free=[...$('missionNew').querySelectorAll('.step')][1].querySelector('input');free.value='Vérifie';free.oninput();press('Lancer la mission')
  let m=last('missionNew'),steps=JSON.parse(m.data);if(m.value!=='But'||m.x!==30||steps.length!==2||steps[0].nom!=='lumiere'||!steps[0].valider||steps[1].consigne!=='Vérifie')throw Error('Nouvelle mission '+JSON.stringify(m))
  extraMessage({op:'missionConflict',value:'missionNew'});if(!last('missionNew').sure)throw Error('Mission en conflit')
  mission({},step('Un','faite'),step('Deux','avalider',{bilan:'Tout est <i>prêt</i>'}));if(missionCalls().length!==1||!/Missions · 1/.test($('missions').textContent)||!/Décisions · /.test($('decide').textContent))throw Error('Mission à valider')
  openPage('Décisions',q);if(!$('missionAsks').textContent.includes('Tout est <i>prêt</i>')||$('missionAsks').querySelector('i'))throw Error('Bilan de mission')
  const note=$('missionAsks').querySelector('textarea');note.value='Plus sombre';note.oninput();press('Demander la correction');if(last('missionFix')?.brief!=='Plus sombre')throw Error('Correction de mission')
  press('Faire relire par Codex');if(last('missionReview')?.agent!=='codex')throw Error('Relecture');press('Accepter et terminer');if(last('missionOk')?.value!=='m1')throw Error('Étape acceptée')
  mission({},step('Un','faite'),step('Deux','travail',{tab:7}));if(missionCalls().length||!missionTab(7)||missionTab(8))throw Error('Étape au travail')
  mission({etat:'pause'},step('Un','faite'),step('Deux','attend'));if(missionCalls().length)throw Error('Pause voulue')
  mission({etat:'pause',raison:'Plafond atteint',jetons:42e5},step('Un','faite'),step('Deux','echec',{raison:'Fermé'}));openPage('Missions',q);press('Ajouter 1 million et reprendre');if(last('missionGo')?.x!==20)throw Error('Plafond '+last('missionGo')?.x)
  mission({},step('Un','echec',{ferme:true}),step('Deux','attend'));extraMessage({op:'missions',rows:missions.map(m=>({...m,courante:0}))});if(missionCalls().length)throw Error('Onglet fermé');mission({etat:'pause',raison:'Plafond atteint',jetons:42e5},step('Un','faite'),step('Deux','echec',{raison:'Fermé'}))
  press('Continuer avec Codex');if(last('missionRetry')?.agent!=='codex')throw Error('Autre client')
  openPage('Mémoire commune',q);$('knowText').value='lumen';press('Chercher');extraMessage({op:'know',value:'lumen',fichiers:3,rows:[{projet:'P',fichier:'C:\\R.md',nom:'R.md',date:'',titre:'T',extrait:'<u>x</u>'}]})
  if(!$('knowList').textContent.includes('<u>x</u>'))throw Error('Mémoire commune');press('Lire le rapport');if(last('knowRead')?.value!=='C:\\R.md')throw Error('Source')
 }finally{send=real;window.confirm=sure;missions=[];missionForm=null;known=null;knownAsked='';missionNotes.clear();missionRoles.clear();if(chain)meta(q).chain=chain;else delete meta(q).chain;panel.close();showMissions()}
}
function exerciseQueue(){
 const sent=[],real=send,one=sessions.get(1),agent=one.agent,c={etat:'a-toi',raison:'Unreal a servi il y a moins de 10 min.',depuis:0,charge:4,libre:14.2,total:32,ouverts:['Unreal']};send=(op,d)=>sent.push({op,...d});one.agent='claude'
 try{
  if(new Date(nextTime('23:00',new Date(2030,0,1,22))).getDate()!==1||new Date(nextTime('23:00',new Date(2030,0,1,23,30))).getDate()!==2)throw Error('Heure de la file')
  activate(1);queueTab=1;openPage('File d’attente',p);$('queueText').value='Lance les rendus';$('queueText').oninput?.()
  if($('queueText').value!=='Lance les rendus')throw Error('Texte de la file')
  $('queueWhen').value='h';$('queueWhen').onchange();[...body.querySelectorAll('button')].find(b=>b.textContent==='Mettre en attente').click()
  const a=sent.find(m=>m.op==='queueAdd');if(a?.id!==1||a.value!=='Lance les rendus'||!/Z$/.test(a.data)||a.sure)throw Error('Mise en attente '+JSON.stringify(a))
  extraMessage({op:'queue',carte:c,absence:10,veille:false,rows:[{id:'a',etat:'attend',nom:'Un',texte:'<b>x</b>',raison:c.raison,agent:'claude',name:'P',tab:1,date:''},{id:'b',etat:'fini',nom:'Deux',texte:'y',raison:'',agent:'codex',name:'P',tab:0,date:''}]})
  if($('queue').textContent!=='File d’attente · 1'||$('card').textContent!=='Carte graphique · 4 % · au repos'||!$('cardQueue').textContent.startsWith('File : attend · Unreal')||!$('queueList').textContent.includes('<b>x</b>')||!$('cardBox').textContent.includes('Unreal'))throw Error('File '+$('queue').textContent+$('queueList').textContent)
  if(waitText('2027-01-02T11:31:00Z',Date.parse('2027-01-02T12:45:30Z'))!==', attend son tour depuis 1 h 14'||waitText('')!=='')throw Error('Durée d’attente')
  // An idle Unreal redraws its scene: the card is busy, and the queue may still go.
  extraMessage({op:'card',carte:{...c,etat:'libre',raison:'Unreal ouvert.',charge:74,depuis:130}})
  if($('card').dataset.load!=='forte'||$('cardQueue').textContent!=='File : une demande peut partir'||!$('cardBox').textContent.includes('74 % · très utilisée'))throw Error('Carte et file '+$('card').textContent+$('cardQueue').textContent)
  extraMessage({op:'card',carte:{...c,qui:['<b>Un</b> (Unreal)','Deux (Blender)']}});if($('cardWho').hidden||$('cardWho').textContent!=='Utilisée par <b>Un</b> (Unreal), Deux (Blender)'||!$('cardBox').textContent.includes('Deux (Blender)'))throw Error('Projet sur la carte')
  extraMessage({op:'card',carte:{...c,etat:'libre',raison:'',charge:-1,depuis:5}});if(!$('cardWho').hidden)throw Error('Personne sur la carte')
  if($('card').textContent!=='Carte graphique · utilisation inconnue'||!$('cardQueue').textContent.includes('deux minutes'))throw Error('Carte inconnue')
 }finally{send=real;one.agent=agent;queue=null;queueText='';cardNow={etat:'',raison:''};panel.close();showCard()}
}
function exerciseDecisions(){
 const one=sessions.get(1),sent=[],real=send,card={path:p.path,name:p.name,id:'20300101-101010-abcdef01',cle:one.cle||'k',agent:'claude',titre:'Essai',date:'',total:2,crees:1,modifies:1,nbImages:2,images:[{fichier:'vue_02.png',genre:'cree',precedent:'vue_01.png'},{fichier:'b.png',genre:'modifie',precedent:''}]}
 send=(op,d)=>sent.push({op,...d})
 try{
  setState(one,'ask');studioMessage({op:'decisions',rows:[{...card,id:'essai'}]});if($('decide').textContent!=='Décisions · 1'||judged.length!==1)throw Error('Une image d’essai ne demande rien '+$('decide').textContent)
  studioMessage({op:'decisions',rows:[card],questions:['Laquelle <b>garder</b> ?']})
  if($('decide').textContent!=='Décisions · 2'||panel.open)throw Error('Compteur des décisions '+$('decide').textContent)
  openPage('Décisions',p);drawRenders()
  let box=$('renders');const click=t=>[...box.querySelectorAll('button')].find(b=>b.textContent===t).click()
  if(!box.textContent.includes('Laquelle <b>garder</b> ?')||!$('asks').querySelector('[data-ask="1"]')||box.querySelectorAll('.shot').length!==4)throw Error('Page des décisions')
  click('Envoyer le commentaire');if(renders.length!==1)throw Error('Commentaire vide')
  // Zoom in the large view: kept inside, the originals asked once.
  box.querySelector('.pair').click();const pane=body.querySelector('.zoomPane'),r0=pane.getBoundingClientRect(),z=()=>+pane.style.getPropertyValue('--z'),big=()=>sent.filter(m=>m.op==='taskView'&&m.x===fullSize).length,wheel=d=>pane.dispatchEvent(new WheelEvent('wheel',{deltaY:d,clientX:r0.right,clientY:r0.bottom,bubbles:true,cancelable:true}))
  if(pane.querySelectorAll('.shot').length!==2||r0.height<300||z()!==1||big())throw Error('Grande image')
  for(let i=0;i<5;i++)wheel(-120);if(!(z()>2)||big()!==2||Math.abs(parseFloat(pane.style.getPropertyValue('--x'))-pane.clientWidth*(1-z()))>1)throw Error('Zoom des décisions '+z()+' '+big())
  const pic='data:image/gif;base64,R0lGODlhAQABAAAAACwAAAAAAQABAAA=',side={path:p.path,value:card.id,name:'vue_02.png',side:'apres',image:pic};studioMessage({op:'taskView',...side,x:1800});studioMessage({op:'taskView',...side,x:fullSize,image:pic+'#2'})
  if(pane.querySelector('img')?.getAttribute('src')!==pic+'#2'||[...pictures.values()].includes(pic+'#2'))throw Error('Image originale')
  for(let i=0;i<9;i++)wheel(120);if(z()!==1||parseFloat(pane.style.getPropertyValue('--x')))throw Error('Image entière');[...body.querySelectorAll('button')].find(b=>b.textContent==='← Retour').click();drawRenders()
  box=$('renders');const t=box.querySelector('textarea');t.value='Trop sombre';t.oninput();click('Refuser')
  const d=sent.find(m=>m.op==='taskDecide');if(d?.name!=='refuse'||d.brief!=='Trop sombre'||renders.length)throw Error('Refus')
  setState(one,'done');chosen=null;openPage('Tâches',p);chosen=card.id
  studioMessage({op:'task',path:p.path,value:card.id,card,retires:1,remis:1,rows:[{fichier:'vue_02.png',genre:'cree',etat:'pret',taille:9},{fichier:'b.png',genre:'modifie',etat:'pret',taille:9},{fichier:'c.txt',genre:'modifie',etat:'change',taille:9},{fichier:'d.txt',genre:'modifie',etat:'copie',taille:9}]})
  const boxes=[...$('tasks').querySelectorAll('.changed input')]
  if(!$('tasks').textContent.includes('Tout annuler · 2 fichiers')||boxes.map(b=>+b.checked+''+ +b.disabled).join()!=='10,10,00,01')throw Error('Annulation '+boxes.map(b=>+b.checked+''+ +b.disabled))
  studioMessage({op:'undone',path:p.path,value:card.id,cle:'',retour:false,remis:['b.png'],retires:['vue_02.png']})
  if(!$('tasks').textContent.includes('1 fichier remis, 1 fichier retiré'))throw Error('Tâche annulée')
  // A request says who, why, and what each answer changes. A right that opens nothing is not offered.
  const o={id:'op-essai',etat:'bloque',path:p.path,name:p.name,client:'claude',agent:'',session:'Cfini',service:'search-console',type:'autorisation',date:'30/12/2026 23:54',demande:{client:'claude',service:'search-console',action:'lecture',portee:''}}
  sent.length=0;openPage('Décisions',p);extraMessage({op:'ops',path:'',rows:[o]});const ops=$('opList')
  if(!sent.some(m=>m.op==='opOrigin')||!/Claude veut consulter Search Console/.test(ops.textContent)||!/plus rien n’attend/.test(ops.textContent)||!/Autoriser 1 h/.test(ops.textContent))throw Error('Demande expliquée '+ops.textContent)
  extraMessage({op:'opOrigin',value:o.id,asked:'Pourquoi cette alerte ?',answer:'Je **cherche**.',session:'s',agent:'claude',missing:'propriété Search Console'})
  if(!/Pourquoi cette alerte/.test(ops.textContent)||!/Je cherche\./.test(ops.textContent)||!/Autoriser 1 h/.test(ops.textContent)||!/Ouvrir Connexions/.test(ops.textContent))throw Error('Origine de la demande '+ops.textContent)
 }finally{send=real;opsRows=[];origins.clear();originsAsked.clear();comments.clear();renders=[];judged=[];chosen=null;panel.close();showDecisions()}
}
function exerciseMenu(){
 const owner=$('projects').firstChild,menu=$('menu'),titles=()=>[...menu.querySelectorAll('button')].map(b=>b.textContent)
 const open=(x,y)=>owner.dispatchEvent(new MouseEvent('contextmenu',{clientX:x,clientY:y,bubbles:true,cancelable:true}))
 const key=k=>menu.dispatchEvent(new KeyboardEvent('keydown',{key:k,bubbles:true}))
 open(40,innerHeight-5)
 const r=menu.getBoundingClientRect()
 if(menu.hidden||r.bottom>innerHeight||r.height<100||!['Reprendre avec Claude','Ouvrir le dossier','Retirer de la liste'].every(t=>titles().includes(t)))throw Error('Menu du projet '+titles())
 key('ArrowUp');if(document.activeElement.textContent!=='Retirer de la liste')throw Error('Menu au clavier')
 key('Escape');if(!menu.hidden||document.activeElement!==owner)throw Error('Menu fermé')
 open(40,60);document.body.dispatchEvent(new PointerEvent('pointerdown',{bubbles:true}));if(!menu.hidden)throw Error('Menu fermé par un clic')
 open(40,60);[...menu.children].find(b=>b.textContent==='Ajouter aux favoris').click()
 if(!meta(p).pin||!$('projects').textContent.includes('★'))throw Error('Favori')
 $('pin').click()
 // A project with open tabs stays in the list.
 removeProject(p);if($('toast').hidden||!$('toast').textContent.includes('onglets'))throw Error('Retrait avec onglets ouverts')
 $('toast').hidden=true
}
// Last step of --test, messages only. Nothing is written to disk in this mode.
function exerciseMove(){
 for(const id of [...sessions.keys()])closeTab(id,true)
 meta(p).links=[{name:'Dedans',path:p.path+'\\Rapports'},{name:'Voisin',path:p.path+' 3\\a.md'}]
 window.moving=p.path
 edit(p);$('work').value+=' 2';$('save').click()
}
function checkMove(m){
 const d=meta(p),from=window.moving
 window.moving=''
 return p.path===from+' 2'&&p.copies===from&&m.files[0]?.Name==='moved.md'&&d.memo==='UNIQUE'&&d.links[0].path===p.path+'\\Rapports'&&d.links[1].path===from+' 3\\a.md'&&!store.projects[from]?'OK interface, mémoire, division, reprise, copie, historique, recherche, emplacement':'Erreur emplacement'
}
