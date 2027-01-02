'use strict'
let release='0.6.0', updating=false, leaving=[], historyRequest=0, closing=null, progressText='', vaultPath=''
const countFR=n=>Number(n||0).toLocaleString('fr-FR')
const bytesFR=n=>n>1073741824?(n/1073741824).toFixed(2)+' Go':n<104858?Math.ceil(n/1024)+' Ko':(n/1048576).toFixed(1)+' Mo'
const localDate=t=>t&&!isNaN(Date.parse(t))?new Date(t).toLocaleString('fr-FR'):t||''
function usageText(u){
 if(!u||!u.total)return 'Tokens non communiqués'
 return countFR(u.total)+' tokens · '+countFR(u.input)+' en entrée · '+countFR(u.output)+' en sortie · '+countFR(u.cache)+' lus en cache · '+countFR(u.creation)+' écrits en cache'
}
function about(){
 el('h3',body,'Atelier AI  '+release)
 el('p',body,'Espace de travail pour Claude Code et Codex CLI sur Windows 11 x64. Projet indépendant de dave-a-ctrl, sous licence MIT.')
 btn(body,'Rechercher une mise à jour',()=>send('updateCheck'),'primary')
 if(versionNews[release])btn(body,'Nouveautés de cette version',showNews)
 btn(body,'Dépôt GitHub',()=>send('repository'))
 el('div',body).id='updateState'
 el('h3',body,'Données locales')
 el('p',body,'Préférences, mémoire et sauvegardes dans %LOCALAPPDATA%\\AtelierAI. Les échanges et compteurs sont lus dans les journaux locaux des clients. La recherche ne transmet aucune requête au modèle.')
 el('p',body,'Les comptes, droits et opérations des projets reliés sont dans Data\\Partage. Les jetons Google restent dans le coffre d’identifiants Windows.')
 el('p',body,'Les rapports de fermeture sont demandés au client actif. Ils peuvent consommer des tokens. Ne joins pas de secrets.')
 el('h3',body,'Composants')
 el('p',body,'Windows ConPTY · WebView2 SDK 1.0.2903.40 · xterm.js 5.5.0 · addon-fit 0.10.0. Licences dans le dossier d’installation.')
 btn(body,'Retour aux réglages',()=>openPage('Options',target))
}
function updateFound(m){
 const box=$('updateState')
 if(!box)return
 box.replaceChildren()
 if(m.state==='unknown')return el('p',box,m.reason)
 if(m.state!=='new')return el('p',box,'Atelier AI est à jour. Version installée : '+m.release)
 el('p',box,(m.version===m.release?'Correctif de la version '+m.version:'Version '+m.version)+' disponible'+(m.online?', publiée sur GitHub':', compilée sur ce PC')+(m.date?' le '+m.date:'')+'. Version installée : '+m.release)
 btn(box,'Installer et redémarrer',()=>{box.replaceChildren();el('p',box,m.online?'Téléchargement et vérification…':'Préparation…');send('updateGet')},'primary')
 el('small',box,'Les sessions ouvertes peuvent continuer pendant l’installation. La version actuelle est archivée, puis Atelier AI se rouvre et les retrouve.')
}
// Every way out goes through here, for a plain exit or an update.
// keep: the clients go on without the window.
function leave(keep=false){
 if(updating&&!keep)store.resume=leaving.map(tabRecord)
 rememberTabs();persist();copyMemory()
 send(updating?'updateNow':'exitNow',{value:keep?'keep':''})
}
// The window has just been opened again by the installer.
function updated(m){
 const title=m.ok?'Mise à jour installée · Atelier AI '+m.release:'Mise à jour impossible · version '+m.release+' conservée'
 const tabs=store.resume||[];delete store.resume;persist()
 if(!tabs.length){announce({kind:m.ok?'done':'ask',title,text:m.value});return}
 restoreList=tabs;openPage('Retour')
 const box=el('div',body);body.prepend(box);el('h3',box,title);el('small',box,m.value)
}
function dashboard(parent,q){
 const d=meta(q),last=d.records[0],ongoing=[...sessions.values()].filter(s=>!s.ended&&s.path===q.path)
 const board=el('div',parent);board.className='overview'
 const cards=el('div',board);cards.className='stats'
 const tile=(caption,value,sub,page)=>{
  const t=btn(cards,'',()=>openPage(page,q),'tile')
  el('small',t,caption);el('strong',t,String(value));el('small',t,sub)
 }
 tile('Sessions locales',d.records.length,last?.date||'Aucune session','Sessions')
 tile('Rapports',d.reports?.length||0,'Mémoire et archives','Mémoire')
 tile('Dossiers de rendus',renderSources(d).length,'Voir la galerie','Rendus')
 const stats=ongoing.find(s=>s.id===current)?.stats||last?.stats
 tile('Dernière session',stats?.total?countFR(stats.total):'—','Tokens déclarés','Consommation')
 const main=el('div',board);main.className='focusCard'
 el('small',main,'AVANCEMENT')
 el('h3',main,d.progress||'À préciser dans la mémoire')
 const percent=String(d.progress||'').match(/\b(100|[1-9]?\d)\s*%/)
 if(percent){const bar=el('progress',main);bar.max=100;bar.value=Number(percent[1])}
 el('p',main,d.memo||'Ajoute un rapport ou renseigne la mémoire pour préparer la prochaine session.')
 el('small',main,'PROCHAINE ÉTAPE')
 el('p',main,d.next||'Aucune étape définie pour le moment.')
 if(d.sourceName)el('small',main,d.sourceName)
 if(ongoing.length){
  const list=row(board)
  for(const s of ongoing)btn(list,states[s.state]+' · '+s.label.textContent,()=>{panel.close();activate(s.id)})
 }
 const links=row(board)
 for(const page of ['Mémoire','Connexions','Opérations','Rendus','Activité','Sauvegardes'])btn(links,page,()=>openPage(page,q))
}
function consumption(q){
 el('p',body,'Compteurs natifs par conversation, reprises dédupliquées par identifiant. Codex inclut le cache dans les entrées. Claude le compte séparément. Le total ne représente pas le prix facturé.')
 const seen=new Set()
 for(const r of meta(q).records){
  if(r.agent==='cmd'||(r.session&&seen.has(r.session)))continue
  if(r.session)seen.add(r.session)
  const c=el('div',body);c.className='focusCard'
  el('b',c,r.title+' · '+r.date)
  el('p',c,usageText(r.stats))
  if(r.stats?.context)el('small',c,'Dernier contexte · '+countFR(r.stats.context)+(r.stats.window?' / '+countFR(r.stats.window):''))
 }
 btn(body,'Toutes les conversations disponibles',()=>openPage('Historique',q))
}
function archive(q,r=null,filter='',offset=0){
 const h=row()
 const input=el('input',h);input.placeholder='Rechercher dans les messages…';input.value=filter
 const results=el('div',body);results.id='historyResults'
 const run=(x=0)=>{
  results.textContent='Lecture des journaux locaux…'
  send('history',{id:++historyRequest,path:q.path,agent:r?.agent,session:r?.session,value:input.value,x})
 }
 btn(h,'Rechercher',()=>run(),'primary')
 input.onkeydown=e=>{if(e.key==='Enter')run()}
 if(r){
  btn(h,'Reprendre',()=>resume(q,r))
  btn(h,'Toutes les sessions',()=>openPage('Historique',q))
 }
 el('small',h,'Messages visibles conservés par les clients · recherche locale')
 run(offset)
}
function historyResult(m){
 const out=$('historyResults')
 if(!out||!panel.open||target?.path!==m.path||historyRequest!==m.id)return
 out.replaceChildren()
 const q=target
 el('h3',out,m.total+' résultat(s)')
 if(test&&window.probingHistory){
  if(m.op==='history'){
   if(m.rows.length!==1||m.rows[0].stats.total!==41)throw Error('Journal de test')
   openPage('Historique',q,m.rows[0],'aiguille')
  }else{
   if(m.rows.length!==1||!m.rows[0].text.includes('aiguille'))throw Error('Recherche')
   window.probingHistory=false;exerciseServices()
  }
  return
 }
 if(m.op==='history'){
  m.rows.sort((a,b)=>String(b.date).localeCompare(String(a.date)))
  for(const r of m.rows){
   const b=btn(out,'',()=>openPage('Historique',q,r),'file')
   el('b',b,agentName(r.agent)+' · '+localDate(r.date)+(r.previous?' · Ancien emplacement':''))
   el('p',b,r.preview)
   el('small',b,usageText(r.stats))
  }
 }else{
  el('p',out,usageText(m.stats))
  if(m.stats.malformed)el('small',out,m.stats.malformed+' entrée(s) illisible(s)')
  const page=row(out)
  if(m.start)btn(page,'← Précédents',()=>openPage('Historique',q,m,m.value,m.start-20))
  if(m.start+20<m.total)btn(page,'Suivants →',()=>openPage('Historique',q,m,m.value,m.start+20))
  for(const v of m.rows){
   el('small',out,(v.role==='user'?'Vous':agentName(m.agent))+' · '+localDate(v.time))
   el('pre',out,v.text)
  }
 }
}
function vaultScreen(q){
 el('p',body,'Copies incrémentales locales vérifiées. Les contenus identiques ne sont conservés qu’une fois. Évite de modifier le projet pendant la copie.')
 const r=row()
 btn(r,'Créer un point',()=>{
  if(!confirm('Sauvegarder les fichiers du projet, hors exclusions, sur ce PC ? Ils peuvent inclure des données confidentielles.'))return
  vaultPath=q.path;progressText='Préparation…';$('copyState').textContent=progressText
  send('backup',{path:q.path,value:meta(q).excludes})
 },'primary')
 btn(r,'Dossier des copies',()=>send('copies',{path:q.path}))
 btn(r,'Exclusions',()=>openPage('Options',q))
 el('p',body,vaultPath===q.path?progressText:'').id='copyState'
 el('small',body,'Ferme les clients et les éditeurs avant de restaurer. Les fichiers modifiés sont sauvegardés au préalable. Ceux ajoutés après la copie restent en place. Ne supprime pas les objets du stockage partagé.')
 el('div',body).id='pointList'
 send('points',{path:q.path})
}
function points(m){
 const box=$('pointList')
 if(!box||target?.path!==m.path)return
 box.replaceChildren()
 if(!m.points.length)el('p',box,'Aucun point. Les anciennes copies restent accessibles par le dossier des copies.')
 for(const point of m.points){
  const r=row(box)
  el('span',r,point.id.slice(0,19).replace('_',' ').replace(/ (\d\d)-(\d\d)-/,' $1:$2:')+' · '+countFR(point.count)+' fichiers · '+bytesFR(point.bytes)).className='stretch'
  btn(r,'Restaurer',()=>{vaultPath=m.path;send('restore',{path:m.path,value:point.id})})
 }
}
function studioPage(name,q,d,record,query,offset){
 if(missionPage(name,q))return true
 if(name==='File d’attente'){queuePage();return true}
 if(decisionsPage(name,q)||servicePage(name,q))return true
 switch(name){
 case 'À propos':about();return true
 case 'Tableau de bord':dashboard(body,q);return true
 case 'Historique':archive(q,record,query,offset);return true
 case 'Consommation':consumption(q);return true
 case 'Copies de la mémoire':memoryScreen();return true
 case 'Journal d’erreurs':faultScreen();return true
 case 'Sauvegardes':vaultScreen(q);return true
 }
 return false
}
// Copies of the memory, and faults of the application. Both stay on this PC.
function memoryScreen(){
 el('p',body,'Mémoire des projets, notes, raccourcis, réglages et prompts. Une copie se fait toute seule pendant le travail et à la fermeture. Les 14 derniers jours sont gardés sur ce PC.')
 el('div',body).id='copyList';copyMemory();send('memoryCopies')
}
function memoryCopies(rows){
 const box=$('copyList');if(!box)return
 box.replaceChildren()
 if(!rows.length)el('p',box,'Aucune copie pour le moment.')
 for(const c of rows){
  const r=row(box)
  el('span',r,(c.id==='derniere'?'Dernière copie · ':'Copie du jour · ')+c.date+' · '+c.projets+' projet'+(c.projets>1?'s':'')+' · '+Math.max(1,Math.round(c.taille/1024))+' Ko').className='stretch'
  btn(r,'Restaurer',()=>{
   if([...sessions.values()].some(s=>!s.ended))return error('Ferme d’abord les onglets ouverts.')
   if(confirm('Remplacer la mémoire actuelle de tous les projets par la copie du '+c.date+' ?\n\nLes rapports et les fichiers des projets ne changent pas.'))send('memoryRead',{value:c.id})
  })
 }
}
function memoryBack(m){
 let next;try{next=JSON.parse(m.value)}catch{}
 if(!wholeStore(next))return error('Cette copie est illisible. Rien n’a été remplacé.')
 // The page starts again on this memory. What it replaces stays beside it.
 if(!m.sure)localStorage.setItem(storageKey+'-avant',JSON.stringify(store))
 clearTimeout(copyTimer);next.recovered=m.name;localStorage.setItem(storageKey,JSON.stringify(next));location.reload()
}
function faultScreen(){
 el('p',body,'Erreurs d’Atelier AI sur ce PC, les plus récentes en premier. Aucun texte de conversation, aucun envoi.')
 const r=row()
 btn(r,'Copier',()=>send('copy',{value:$('faultList').textContent||'Aucune erreur'}))
 btn(r,'Ouvrir le dossier',()=>send('faultsFolder'))
 btn(r,'Effacer',()=>{if(confirm('Effacer le journal d’erreurs ?'))send('faultsClear')})
 el('pre',body).id='faultList';send('faults')
}
function closingRequest(ids,exit,update=false){
 if(closing){
  if(confirm('Rapport en attente. Abandonner la fermeture automatique et garder les onglets ouverts ?'))closing=null
  return
 }
 updating=update;if(update)leaving=[...sessions.values()].filter(s=>!s.ended)
 const active=ids.map(id=>sessions.get(id)).filter(s=>s&&!s.ended)
 const needed=active.filter(s=>s.agent!=='cmd'&&!s.saved)
 // Leaving the window can always leave the clients at work.
 if(!needed.length&&!(exit&&active.length)){
  if(active.length&&!confirm('Fermer et interrompre les éventuelles tâches en cours ?'))return
  if(exit)leave();else closeTab(ids[0],true)
  return
 }
 const risky=needed.find(s=>s.pending||(!s.waiting&&(s.state==='busy'||s.state==='ask'||s.draft?.trim()||s.pictures?.length)))
 if(needed.length&&!risky&&prefs.autoReport&&active.every(s=>s.agent!=='cmd')){
  beginClosing(ids,exit,needed);return
 }
 if(panel.open)panel.close()
 if(modal.open)modal.close()
 panel.showModal();$('sections').replaceChildren();body.replaceChildren()
 $('panelTitle').textContent=exit?updating?'Avant la mise à jour':'Avant de fermer Atelier AI':'Avant de fermer'
 el('p',body,(exit?active:needed).map(s=>s.label.textContent).join(' · '))
 if(exit){
  btn(body,updating?'Mettre à jour, laisser travailler':'Fermer la fenêtre, laisser travailler',()=>{panel.close();leave(true)},'primary')
  el('p',body,updating?'Les sessions continuent pendant l’installation, puis reviennent dans leurs onglets.':'Les sessions continuent sans fenêtre tant que le PC reste allumé. Elles reviennent dans leurs onglets à la réouverture. Une demande de validation attendra ton retour.')
  el('h3',body,'Ou arrêter les sessions')
 }
 if(needed.length)el('p',body,risky?'Tâche en cours, validation ou texte en attente détecté. Termine-la avant de demander un rapport.':'Le rapport est demandé au client actif. Vérifie que sa saisie est vide. La fermeture attend la création du rapport et la fin de la réponse.')
 const r=row()
 if(needed.length&&!risky)btn(r,'Rapport puis fermeture',()=>{panel.close();beginClosing(ids,exit,needed)},exit?'':'primary')
 btn(r,'Revenir',()=>panel.close())
 btn(r,exit?'Tout arrêter':'Fermer sans attendre',()=>{
  if(!confirm('Interrompre les tâches ouvertes sans attendre de rapport ?'))return
  panel.close();if(exit)leave();else closeTab(ids[0],true)
 })
}
function beginClosing(ids,exit,needed){
 closing={ids,exit,queue:needed.map(s=>s.id)}
 nextClose()
}
function nextClose(){
 if(!closing)return
 while(closing.queue.length){
  const id=closing.queue[0],s=sessions.get(id)
  if(!s||s.ended&&!s.saved){closing=null;error('Session terminée avant le rapport.');return}
  if(s.saved&&(s.ended||s.state==='done')){closing.queue.shift();continue}
  activate(id)
  if(s.saved){say("Rapport enregistré. En attente de la fin de réponse. Pour suspendre, redemande la fermeture.",true);return}
  if(!s.saved&&!s.waiting){
   if(s.state==='busy'||s.state==='ask'){closing=null;error('Le client est occupé. Fermeture suspendue.');return}
   s.waiting=true;markBusy(s);send('finish',{id})
  }
  return
 }
 const x=closing;closing=null
 if(x.exit){
  if([...sessions.keys()].some(id=>!x.ids.includes(id)))return error('Nouvel onglet ouvert. Fermeture suspendue.')
  leave()
 }else closeTab(x.ids[0],true)
}
function studioMessage(m,s){
 if(missionMessage(m)||queueMessage(m)||decisionMessage(m,s)||serviceMessage(m,s))return true
 switch(m.op){
 case 'projects':release=m.release||release;return false
 case 'update':updateFound(m);break
 // Nothing closes if the page has been left meanwhile.
 case 'updateReady':if(panel.open&&$('updateState')){panel.close();closingRequest([...sessions.keys()],true,true)}break
 case 'updated':updated(m);break
 case 'requestClose':closingRequest([...sessions.keys()],true);break
 case 'startCancelled':if(s)closeTab(m.id,true);break
 case 'monitorIssue':if(s)s.monitorIssue=m.value;break
 case 'usage':{
  if(!s||s.ended)break
  const u=m.stats
  s.official=m.sure
  if(u){
   s.stats=u
   if(s.record){s.record.stats=u;s.record.session=s.session=u.session;persist()}
  }
  // The supervisor stopped talking, but its helpers still work.
  s.wait=m.wait||0;if(m.asked)s.asked=m.asked;if(m.want)s.want=m.want;if((m.said||'')!==s.said){s.said=m.said||'';s.gist=null}
  // A resumed conversation starts with its old answers already read.
  const fresh=(m.replies||0)-(s.replies??(s.back?m.replies||0:0));s.replies=m.replies||0
  // Without a word of the client, a question seen on the screen stays until the answer.
  if(states[m.state]&&!(m.state==='busy'&&s.state==='ask'&&!m.sure))setState(s,m.state)
  else if(m.sure&&!m.state&&['ask','busy'].includes(s.state))setState(s,'idle')
  received(s,fresh)
  if(closing&&s.saved&&m.state==='done'&&!s.wait)nextClose()
  break
 }
 case 'history':case 'dialogue':historyResult(m);break
 case 'memoryCopies':memoryCopies(m.rows);break
 case 'memoryBack':memoryBack(m);break
 case 'memoryNone':memoryLost=false;break
 case 'faults':if($('faultList'))$('faultList').textContent=m.rows.join('\n')||'Aucune erreur.';break
 case 'points':points(m);break
 case 'copyProgress':case 'copyCancelled':case 'restored':case 'backup':
  if(test&&m.op==='backup')return false
  vaultPath=m.path
  progressText=m.op==='backup'?'Point créé · '+m.count+' fichiers · '+bytesFR(m.bytes):m.op==='copyProgress'?m.stage+' · '+m.count+' fichiers · '+bytesFR(m.bytes):m.value||''
  if($('copyState')&&target?.path===m.path)$('copyState').textContent=progressText
  if(m.op==='backup'||m.op==='restored'){
   if(panel.open&&$('pointList'))send('points',{path:m.path})
   else announce({title:progressText})
  }
  break
 default:return false
 }
 return true
}
