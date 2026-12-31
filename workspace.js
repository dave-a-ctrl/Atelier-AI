// UI state is local to this WebView2 profile. Never write terminal output to disk.
const panel=$('panel'),body=$('body'),storageKey='atelier-workspace-1'
const store=JSON.parse(localStorage.getItem(storageKey)||'{"projects":{},"prefs":{"notify":true,"writer":false},"prompts":[],"tabs":[]}')
const prefs=store.prefs
const meta=q=>store.projects[q.path]??={records:[],messages:[],links:[]}
const agentName=a=>({cmd:'CMD',claude:'Claude',codex:'Codex'})[a]
let section='',target,restored=false,splitPair=[],previewWanted,restoreList=[...store.tabs]
function uuid(){return crypto.randomUUID?.()||'xxxxxxxx-xxxx-4xxx-yxxx-xxxxxxxxxxxx'.replace(/[xy]/g,c=>((crypto.getRandomValues(new Uint8Array(1))[0]&(c==='x'?15:3))|(c==='x'?0:8)).toString(16))}
function persist(){
 if(test)return
 try{localStorage.setItem(storageKey,JSON.stringify(store));return true}catch{error('Stockage local plein. Réduis les historiques.')}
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
 const cards=$('homeCards');cards.replaceChildren()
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
const tabRecord=s=>({path:s.path,agent:s.agent,title:s.label.textContent,session:s.session,active:s.id===current})
function rememberTabs(){
 if(test||!restored)return
 store.tabs=[...sessions.values()].filter(s=>!s.ended).map(tabRecord)
 persist()
}
function restoreWorkspace(){
 if(restored||test)return
 restored=true
 if(prefs.reopen&&restoreList.length)openPage('Retour')
}
function layoutTabs(focus=true){
 if(!splitPair.includes(current)||splitPair.some(id=>!sessions.has(id)))splitPair=[]
 $('split').classList.toggle('active',!!splitPair.length)
 for(const [id,s] of sessions){
  const active=current===id
  s.box.hidden=!active&&!splitPair.includes(id)
  s.box.className=splitPair.length?(splitPair[0]===id?'left':'right')+(active?' focused':''):''
  s.tab.className=active?'active':''
  if(!s.box.hidden)s.fit.fit()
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
 s.record={session:s.session,title:s.label.textContent,date:new Date().toLocaleString('fr-FR'),agent:s.agent,key:s.key,changes:s.changes}
 d.records.unshift(s.record);d.records.length=Math.min(32,d.records.length)
 setState(s,'idle');rememberTabs()
}
const states={interrupted:'Interrompu',idle:'Disponible',busy:'En cours',agents:'Sous-agents en cours',ask:'Validation requise',done:'Terminé',ended:'Fermé'}
const running=state=>state==='busy'||state==='agents'
function setState(s,state,answer=''){
 if(s.state!==state){
  if(running(state)){if(!running(s.state))s.since=Date.now()}
  else if(running(s.state))s.duration=Date.now()-s.since
  // Reading the journal of a resumed conversation is not a new result.
  if(!test&&(state==='ask'||state==='done')&&!(s.back&&s.state==='idle'))announce({id:s.id,kind:state,title:s.label.textContent+' · '+states[state],text:answer})
  s.read=onScreen(s.id)||!!s.back&&s.state==='idle'
 }
 s.state=state;nameTab(s)
}
// A finished tab is blue until its result has been on screen, then green.
function nameTab(s){
 const ready=s.state==='done'&&s.read
 s.tab.dataset.state=ready?'idle':s.state
 s.tab.title=(s.unread?s.unread+(s.unread>1?' nouveaux messages':' nouveau message')+' · ':'')+states[ready?'idle':s.state]+(s.state==='agents'?' ('+s.wait+')':'')+' · Double-clic pour renommer, glisser pour déplacer'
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
},1000)
function openPage(name,q=p,record=null,query='',offset=0){
 target=q;section=name
 if(!panel.open)panel.showModal()
 body.replaceChildren();$('sections').replaceChildren()
 $('panelTitle').textContent=(q?q.name+'  /  ':'')+name
 if(q)for(const page of ['Tableau de bord','Mémoire','Sessions','Historique','Raccourcis','Rendus','Activité','Sauvegardes','Consommation','Prompts','Options',...servicePages])btn($('sections'),page,()=>openPage(page,q),name===page?'active':'plain')
 const d=q?meta(q):null
 if(studioPage(name,q,d,record,query,offset))return
 if(name==='Options'){
  btn(body,'À propos · Atelier AI '+release,()=>openPage('À propos',q),'primary')
  toggle('Demander automatiquement le rapport à la fermeture des sessions disponibles',prefs,'autoReport')
  el('small',body,'Une requête peut consommer des tokens. Laisse la saisie du client vide avant de fermer.')
  soundOptions()
  toggle('Proposer les onglets précédents au démarrage',prefs,'reopen')
  toggle('Garder les 12 dernières images collées par projet sur ce PC',prefs,'retain')
  toggle('Retenir les messages insérés via Rédiger (50 par projet)',prefs,'history')
  el('p',body,'Les historiques enregistrés restent sur ce PC. Aucun envoi automatique au redémarrage. Les événements des clients alimentent les états et les compteurs. Sans journal compatible, seuls les indices visibles du terminal sont disponibles.')
  if(q){
   field('excludes','Dossiers supplémentaires à ignorer, séparés par des virgules',d,2)
   btn(body,'Effacer les messages mémorisés',()=>{d.messages=[];persist();openPage(name,q)})
  }
  if(restoreList.length)btn(body,'Retrouver les onglets précédents',()=>openPage('Retour'))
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
  field('private','Notes privées · jamais transmises',d,3,4000)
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
  btn(body,'Sauvegardes et restauration',()=>openPage('Sauvegardes',q))
  const changes=s?.path===q.path?s.changes:d.records[0]?.changes
  renderChanges(q,changes)
 }
 if(name==='Raccourcis')shortcuts(q,d)
 if(name==='Rendus'||name==='Captures'){
  const clips=name==='Captures'
  if(clips)toggle('Conserver les prochaines captures collées avec Ctrl + V',prefs,'retain')
  else btn(body,'Choisir le dossier des rendus',()=>pick(q,'gallery',false))
  el('p',body,clips?'Clique sur une image pour insérer son chemin dans le brouillon.':'Dernières images du projet. Clique pour les situer dans l’Explorateur.')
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
function appendDraft(text,id=current){
 if(!sessions.has(id))return error('Ouvre une session pour rédiger un message.')
 if(panel.open)panel.close()
 if(current!==id)activate(id)
 $('writer').hidden=false
 const box=$('draft')
 box.value+=(box.value?' ':'')+text
 box.focus()
}
function extraMessage(m,s){
 if(studioMessage(m,s))return true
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
 case 'inserted':
  if(m.id===current&&$('draft').value===m.value)$('draft').value=''
  if(s?.draft===m.value)s.draft=''
  break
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
  }else d.activeRender=d.gallery=m.path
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
$('library').onclick=()=>openPage('Prompts',activeProject())
$('clips').onclick=()=>openPage('Captures',activeProject())
$('voice').onclick=()=>{$('draft').focus();send('voice')}
$('compose').onclick=()=>{
 if(!current)return error('Ouvre un terminal pour rédiger un message.')
 prefs.writer=$('writer').hidden;$('writer').hidden=!prefs.writer;persist()
 layoutTabs(false)
 if(prefs.writer)$('draft').focus()
}
$('insert').onclick=()=>{
 const s=sessions.get(current),text=$('draft').value
 if(!s||s.ended||!text.trim())return
 if(s.agent==='cmd'&&/[\r\n]/.test(text))return error('Une commande à la fois dans CMD.')
 if(prefs.history&&s.agent!=='cmd'){
  const d=meta(s);d.messages.unshift(text.slice(0,4000));d.messages.splice(50);persist()
 }
 if(s.agent==='cmd'){s.term.paste(text.replace(/[\x00-\x1f]/g,''));$('draft').value=''}
 else send('draft',{id:current,value:text})
 s.term.focus()
}
$('draft').onkeydown=e=>{if(e.ctrlKey&&e.key==='Enter')$('insert').click()}
$('draft').onpaste=e=>{
 if([...e.clipboardData.items].some(item=>item.type.startsWith('image/'))){
  e.preventDefault();send('paste',{id:current,retain:prefs.retain})
 }
}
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
 if(panel.open||modal.open)return
 if(e.key==='F11'){e.preventDefault();$('full').click()}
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
 appendDraft('texte')
 if($('draft').value!=='texte')throw Error('Brouillon')
 $('agent').value='claude'
 start('smart')
 $('split').click()
 if(splitPair.length!==2||sessions.get(1).box.hidden||sessions.get(2).box.hidden)throw Error('Division')
 if(sessions.get(1).draft!=='texte')throw Error('Brouillon perdu')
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
 const one=sessions.get(1),say=(state,replies,wait=0)=>studioMessage({op:'usage',wait,replies,answer:'',stats:{state,session:one.session}},one)
 const shows=(text,state)=>{if(one.badge.textContent!==text||one.tab.dataset.state!==state)throw Error('Pastille '+text+' '+state+' : '+one.badge.textContent+' '+one.tab.dataset.state)}
 say('busy',0);shows('','busy');say('done',1,2);shows('1','agents');say('busy',1);say('done',3);shows('3','done')
 activate(1);shows('','idle');activate(2);say('done',3);shows('','idle');say('busy',3);say('done',4);shows('1','done')
 activate(1);activate(2);$('split').click()
 // The result of a tab stays until the tab is opened.
 announce({id:1,title:'Essai · Terminé',text:'**Résultat** <b>'})
 if(!$('notices').textContent.includes('Résultat <b>'))throw Error('Résultat non affiché')
 activate(1);if($('notices').children.length)throw Error('Résultat déjà lu')
 activate(2)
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
