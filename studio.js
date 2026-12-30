'use strict'
let release='0.3.0', historyRequest=0, closing=null, progressText='', vaultPath=''
const countFR=n=>Number(n||0).toLocaleString('fr-FR')
const bytesFR=n=>n>1073741824?(n/1073741824).toFixed(2)+' Go':(n/1048576).toFixed(1)+' Mo'
const localDate=t=>t&&!isNaN(Date.parse(t))?new Date(t).toLocaleString('fr-FR'):t||''
function usageText(u){
 if(!u||!u.total)return 'Tokens non communiqués'
 return countFR(u.total)+' tokens · '+countFR(u.input)+' en entrée · '+countFR(u.output)+' en sortie · '+countFR(u.cache)+' lus en cache · '+countFR(u.creation)+' écrits en cache'
}
function about(){
 el('h3',body,'Atelier AI  '+release)
 el('p',body,'Espace de travail pour Claude Code et Codex CLI sur Windows 11 x64. Projet indépendant de dave-a-ctrl, sous licence MIT.')
 btn(body,'Dépôt GitHub et mises à jour',()=>send('repository'),'primary')
 el('h3',body,'Données locales')
 el('p',body,'Préférences, mémoire et sauvegardes dans %LOCALAPPDATA%\\AtelierAI. Les échanges et compteurs sont lus dans les journaux locaux des clients. La recherche ne transmet aucune requête au modèle.')
 el('p',body,'Les rapports de fermeture sont demandés au client actif. Ils peuvent consommer des tokens. Ne joins pas de secrets.')
 el('h3',body,'Composants')
 el('p',body,'Windows ConPTY · WebView2 SDK 1.0.2903.40 · xterm.js 5.5.0 · addon-fit 0.10.0. Licences dans le dossier d’installation.')
 btn(body,'Retour aux réglages',()=>openPage('Options',target))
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
 for(const page of ['Mémoire','Raccourcis','Rendus','Activité','Sauvegardes'])btn(links,page,()=>openPage(page,q))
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
   window.probingHistory=false;panel.close();exerciseMove()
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
 switch(name){
 case 'À propos':about();return true
 case 'Tableau de bord':dashboard(body,q);return true
 case 'Historique':archive(q,record,query,offset);return true
 case 'Consommation':consumption(q);return true
 case 'Sauvegardes':vaultScreen(q);return true
 }
 return false
}
function closingRequest(ids,exit){
 if(closing){
  if(confirm('Rapport en attente. Abandonner la fermeture automatique et garder les onglets ouverts ?'))closing=null
  return
 }
 const active=ids.map(id=>sessions.get(id)).filter(s=>s&&!s.ended)
 const needed=active.filter(s=>s.agent!=='cmd'&&!s.saved)
 if(!needed.length){
  if(active.length&&!confirm('Fermer et interrompre les éventuelles tâches en cours ?'))return
  if(exit)send('exitNow');else closeTab(ids[0],true)
  return
 }
 const risky=needed.find(s=>s.pending||(!s.waiting&&(s.state==='busy'||s.state==='ask'||s.draft?.trim()||s.id===current&&$('draft').value.trim())))
 if(!risky&&prefs.autoReport&&active.every(s=>s.agent!=='cmd')){
  beginClosing(ids,exit,needed);return
 }
 if(panel.open)panel.close()
 if(modal.open)modal.close()
 panel.showModal();$('sections').replaceChildren();body.replaceChildren()
 $('panelTitle').textContent='Avant de fermer'
 el('p',body,needed.map(s=>s.label.textContent).join(' · '))
 el('p',body,risky?'Tâche en cours, validation ou brouillon détecté. Termine-la avant de demander un rapport.':'Le rapport est demandé au client actif. Vérifie que sa saisie est vide. La fermeture attend la création du rapport et la fin de la réponse.')
 const r=row()
 if(!risky)btn(r,'Rapport puis fermeture',()=>{panel.close();beginClosing(ids,exit,needed)},'primary')
 btn(r,'Revenir',()=>panel.close())
 btn(r,'Fermer sans attendre',()=>{
  if(!confirm('Interrompre les tâches ouvertes sans attendre de rapport ?'))return
  panel.close();if(exit)send('exitNow');else closeTab(ids[0],true)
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
  if(s.saved){say("Rapport enregistré. En attente de la fin de réponse. Pour suspendre, redemande la fermeture.");return}
  if(!s.saved&&!s.waiting){
   if(s.state==='busy'||s.state==='ask'){closing=null;error('Le client est occupé. Fermeture suspendue.');return}
   s.waiting=true;markBusy(s);send('finish',{id})
  }
  return
 }
 const x=closing;closing=null
 if(x.exit){
  if([...sessions.keys()].some(id=>!x.ids.includes(id)))return error('Nouvel onglet ouvert. Fermeture suspendue.')
  send('exitNow')
 }else closeTab(x.ids[0],true)
}
function studioMessage(m,s){
 switch(m.op){
 case 'projects':release=m.release||release;return false
 case 'requestClose':closingRequest([...sessions.keys()],true);break
 case 'startCancelled':if(s)closeTab(m.id,true);break
 case 'monitorIssue':if(s)s.monitorIssue=m.value;break
 case 'usage':{
  if(!s||s.ended)break
  const u=m.stats;s.stats=u
  if(s.record){
   s.record.stats=u;s.record.session=s.session=u.session
   persist()
  }
  if(u.state==='busy'&&s.state!=='ask'){if(!s.waiting&&!s.saved)s.reportDirty=true;setState(s,'busy')}
  if(['done','ask','interrupted'].includes(u.state))setState(s,u.state)
  if(closing&&s.saved&&u.state==='done')nextClose()
  break
 }
 case 'history':case 'dialogue':historyResult(m);break
 case 'points':points(m);break
 case 'copyProgress':case 'copyCancelled':case 'restored':case 'backup':
  if(test&&m.op==='backup')return false
  vaultPath=m.path
  progressText=m.op==='backup'?'Point créé · '+m.count+' fichiers · '+bytesFR(m.bytes):m.op==='copyProgress'?m.stage+' · '+m.count+' fichiers · '+bytesFR(m.bytes):m.value||''
  if($('copyState')&&target?.path===m.path)$('copyState').textContent=progressText
  if(m.op==='backup'||m.op==='restored'){
   if(panel.open&&$('pointList'))send('points',{path:m.path})
   else if(prefs.notify)send('notify',{value:progressText})
  }
  break
 default:return false
 }
 return true
}
