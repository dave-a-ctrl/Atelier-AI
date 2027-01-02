'use strict'
// A goal handed to several agents in turn, and the words found in every report.
let missions=[],missionForm=null,missionRoles=new Map(),missionNotes=new Map(),missionSure=null,known=null,knownAsked=''
const missionState={encours:['En cours','publie'],pause:['En pause','prepare'],finie:['Terminée','verifie'],arretee:['Arrêtée','bloque']}
const stepState={attend:['À venir',''],lance:['Ouverture','publie'],travail:['Au travail','publie'],avalider:['À valider','prepare'],faite:['Faite','verifie'],echec:['Arrêtée','bloque']}
const activeMission=m=>m.etat==='encours'||m.etat==='pause'
const capName=n=>!n?'sans plafond':n>=1e6?(n/1e6).toLocaleString('fr-FR',{maximumFractionDigits:1})+' M':countFR(n)
const overCap=m=>m.etat==='pause'&&m.plafond>0&&m.jetons>=m.plafond
// What only the user can settle: a step to approve, an agent that stopped, the limit reached. A mission paused, or whose tab the user closed, waits for nothing.
const missionCalls=()=>missions.filter(activeMission).filter(m=>{const e=m.etapes[m.courante];return !!e&&!e.ferme&&(e.etat==='avalider'||e.etat==='echec'||e.question||overCap(m))})
// One sound when the user is needed or when all is done, none between two steps.
const missionTab=id=>missions.some(m=>activeMission(m)&&m.etapes.some(e=>[e,e.relecture].some(v=>v&&v.tab===id&&['lance','travail'].includes(v.etat))))
let missionHeard=null
function hearMissions(){
 const now=new Map(missionCalls().map(m=>{const e=m.etapes[m.courante];return [[m.id,m.courante,e.etat,e.question,e.essais,e.date,overCap(m),e.relecture?.etat==='faite'].join(),m]}))
 for(const m of missions)if(m.etat==='finie')now.set(m.id+'finie',m)
 const fresh=missionHeard&&[...now].filter(([k])=>!missionHeard.has(k)).map(([,m])=>m);missionHeard=new Set(now.keys())
 if(!fresh?.length)return
 const m=fresh[0]
 announce({title:m.etat==='finie'?'Mission terminée':'Mission à regarder',text:m.name,open:()=>openPage(m.etat==='finie'?'Missions':'Décisions',projects.find(q=>q.path===m.path)||target)})
}
function showMissions(){
 const n=missions.filter(activeMission).length;$('missions').textContent=n?'Missions · '+n:'Missions'
 showDecisions();if($('missionList')&&!$('missionList').contains(document.activeElement)||document.activeElement?.tagName==='BUTTON')drawMissions()
 if(section==='Décisions'&&$('missionAsks'))drawMissionAsks()
}
const blankStep=(nom='')=>({nom,client:'claude',valider:true,carte:false,consigne:''})
function missionPage(name,q){
 if(name==='Missions'){
  el('p',body,'Donne un objectif : chaque agent fait sa part dans son propre onglet, puis transmet son rapport au suivant. Rien n’est publié, et la chaîne s’arrête aux étapes que tu veux valider.')
  el('div',body).id='missionNew';el('div',body).id='missionList'
  if(q){if(missionForm?.path!==q.path)missionForm={path:q.path,objectif:'',plafond:30,etapes:(meta(q).chain||[]).map(e=>({...blankStep(),...e}))};send('missionAgents',{path:q.path})}
  drawMissionForm();drawMissions();send('missions');return true
 }
 if(name==='Mémoire commune'){
  el('p',body,'Tes réglages retenus, communs à tous tes projets ou propres à un seul. Cherche un sujet pour lire ce qu’en disent tes rapports : la recherche se fait sur ce PC, sans IA.')
  const r=row(),i=el('input',r);i.id='knowText';i.className='stretch';i.type='search';i.maxLength=300;i.placeholder='Un sujet, par exemple : path tracing';i.value=knownAsked
  const go=()=>{knownAsked=i.value.trim();if(!knownAsked)return;known=null;$('sheets').hidden=true;$('knowList').textContent='Recherche…';send('know',{value:knownAsked})}
  i.onkeydown=e=>{if(e.key==='Enter'){e.preventDefault();go()}};btn(r,'Chercher',go,'primary')
  i.oninput=()=>{if(!i.value&&known){known=null;knownAsked='';$('knowList').replaceChildren();drawSheets()}}
  el('div',body).id='sortState';el('div',body).id='knowList';el('div',body).id='sheets';drawKnown();drawSheets();send('fiches');i.focus();return true
 }
 return false
}
function drawMissionForm(){
 const box=$('missionNew');if(!box||!missionForm)return
 box.replaceChildren();const f=missionForm,q=projects.find(v=>v.path===f.path),busy=missions.some(m=>activeMission(m)&&m.path===f.path&&m.etapes.every(e=>!e.genre))
 const d=el('details',box);d.open=f.open??!busy;d.ontoggle=()=>f.open=d.open;el('summary',d,'Nouvelle mission · '+(q?.name||''))
 const t=el('textarea',d);t.id='missionGoal';t.rows=3;t.maxLength=1800;t.placeholder='Objectif. Exemple : prépare cette voiture pour trois vues de nuit';t.value=f.objectif;t.oninput=()=>f.objectif=t.value
 const roles=missionRoles.get(f.path)||[],add=row(d);el('span',add,'Ajouter :')
 for(const r of roles)btn(add,r.nom,()=>{f.etapes.push(blankStep(r.nom));drawMissionForm()},'').title=r.description.slice(0,300)
 btn(add,'Étape libre',()=>{f.etapes.push(blankStep());drawMissionForm()},'plain')
 if(!f.etapes.length)el('p',d,'Ajoute les agents dans l’ordre de travail.')
 f.etapes.forEach((e,i)=>{
  const c=el('div',d),h=row(c);c.className='svcRow step';el('b',h,(i+1)+'. '+(e.nom?e.nom[0].toUpperCase()+e.nom.slice(1):'Étape libre')).className='stretch'
  const s=el('select',h);s.setAttribute('aria-label','Client');for(const a of ['claude','codex']){const o=el('option',s,agentName(a));o.value=a}s.value=e.client;s.onchange=()=>e.client=s.value
  const move=(n,to)=>{const b=btn(h,n,()=>{f.etapes.splice(to,0,...f.etapes.splice(i,1));drawMissionForm()},'plain');b.disabled=to<0||to>=f.etapes.length;b.title=to<i?'Avancer cette étape':'Reculer cette étape'}
  move('↑',i-1);move('↓',i+1);btn(h,'×',()=>{f.etapes.splice(i,1);drawMissionForm()},'plain').title='Retirer cette étape'
  const n=el('input',c);n.maxLength=600;n.placeholder=e.nom?'Consigne particulière (facultatif)':'Consigne de cette étape';n.value=e.consigne;n.oninput=()=>e.consigne=n.value
  const o=row(c);for(const [k,text] of [['valider','Je valide avant la suite'],['carte','Attendre la carte graphique']]){const l=el('label',o),x=el('input',l);x.type='checkbox';x.checked=e[k];x.onchange=()=>e[k]=x.checked;l.append(text)}
 })
 const end=row(d),cap=el('select',end);cap.id='missionCap';cap.setAttribute('aria-label','Plafond de tokens')
 for(const [v,n] of [[10,'1 million de tokens'],[30,'3 millions de tokens'],[60,'6 millions de tokens'],[120,'12 millions de tokens'],[0,'Sans plafond']]){const o=el('option',cap,n);o.value=v}
 cap.value=String(f.plafond);cap.onchange=()=>f.plafond=+cap.value
 btn(end,'Lancer la mission',()=>launchMission(f),'primary').disabled=busy
 el('p',d,busy?'Une mission est déjà ouverte dans ce projet.':'Plafond pour toute la mission, en tokens neufs, sans la relecture du cache. Une fois atteint, le client est interrompu entre deux commandes et la mission se met en pause.')
}
function launchMission(f){
 if(!f.objectif.trim())return error('Écris d’abord l’objectif.')
 if(!f.etapes.length)return error('Ajoute au moins une étape.')
 missionSure={op:'missionNew',path:f.path,value:f.objectif,x:f.plafond,data:JSON.stringify(f.etapes)}
 const q=projects.find(v=>v.path===f.path);if(q){meta(q).chain=f.etapes.map(({nom,client,valider,carte,consigne})=>({nom,client,valider,carte,consigne:nom?'':consigne}));persist()}
 send(missionSure.op,missionSure)
}
// A second look at a task that was not part of a mission, by the other client.
function reviewTask(card,agent){missionSure={op:'missionTask',path:card.path,value:card.id,agent};send('missionTask',missionSure)}
const openStep=e=>()=>{panel.close();activate(e.tab)}
const readReport=file=>{openPage('Mémoire commune',target);$('knowList').textContent='Lecture…';$('sheets').hidden=true;send('knowRead',{value:file})}
function drawStep(box,m,e,i){
 const c=el('div',box),h=row(c),[title,look]=stepState[e.etat]||[e.etat,''];c.className='step line';c.dataset.etat=e.etat
 el('span',h,(i+1)+'. '+e.nom).className='stretch';el('small',h,[agentName(e.agent),e.jetons&&capName(e.jetons)+' tokens',e.etat!=='attend'&&e.date].filter(Boolean).join(' · '))
 chip(h,e.question?'À regarder':title,e.question?'prepare':look)
 if(e.raison)el('small',c,e.raison)
 if(i===m.courante&&activeMission(m))drawCall(c,m)
 else{const r=row(c);if(e.rapport&&e.etat==='faite')btn(r,'Lire le rapport',()=>readReport(e.rapport),'plain');if(e.tab&&e.etat==='faite')btn(r,'Ouvrir l’onglet',openStep(e),'plain');if(!r.childNodes.length)r.remove()}
}
// The same card on the page of missions and on the page of decisions.
function drawCall(box,m){
 const e=m.etapes[m.courante],say=(op,d={})=>()=>{const t=missionNotes.get(m.id)||'';missionNotes.delete(m.id);send(op,{value:m.id,brief:t,...d})};if(!e)return
 const other=e.agent==='claude'?'codex':'claude',note=()=>{const t=el('textarea',box);t.rows=2;t.maxLength=1800;t.placeholder='Correction ou remarque';t.value=missionNotes.get(m.id)||'';t.oninput=()=>missionNotes.set(m.id,t.value)}
 if(e.etat==='avalider'){
  fact(box,'Bilan :',e.bilan||'Le rapport n’a pas de bilan lisible. Ouvre-le.');fact(box,'Pour la suite :',e.suite)
  const v=e.relecture
  if(v){fact(box,'Relecture par '+agentName(v.agent)+' :',v.etat==='faite'?v.bilan||'Ouvre la relecture.':v.etat==='echec'||v.question?v.raison||'Interrompue.':(stepState[v.etat]?.[0]||'')+(v.raison?' · '+v.raison:'…'));if(v.etat==='faite')fact(box,'Corrections proposées :',v.suite)}
  note();const r=row(box),last=m.courante===m.etapes.length-1
  btn(r,last?'Accepter et terminer':'Accepter et continuer',say('missionOk'),'primary')
  btn(r,'Demander la correction',()=>{if(!(missionNotes.get(m.id)||'').trim())return error('Écris d’abord la correction.');say('missionFix')()})
  if(v?.etat==='faite')btn(r,'Faire appliquer la relecture',say('missionApply'))
  const x=row(box);btn(x,'Lire le rapport',()=>readReport(e.rapport),'plain')
  if(v?.etat==='faite')btn(x,'Lire la relecture',()=>readReport(v.rapport),'plain')
  if(!e.genre&&(!v||!['attend','lance','travail'].includes(v.etat)))btn(x,(v?'Faire relire encore par ':'Faire relire par ')+agentName(other),say('missionReview',{agent:other}),'plain')
  if(v?.tab)btn(x,'Onglet de relecture',openStep(v),'plain')
  const q=projects.find(k=>k.path===m.path);if(q)btn(x,'Fichiers changés',()=>openPage('Tâches',q),'plain')
  if(e.tab)btn(x,'Ouvrir l’onglet',openStep(e),'plain')
  if(e.genre&&sessions.size)btn(x,'Mettre dans le message',()=>appendDraft('Lis la relecture '+e.rapport+' et vérifie chaque remarque avant de corriger.'),'plain')
  return
 }
 if(e.question||e.etat==='echec'){
  note();const r=row(box)
  if(e.tab)btn(r,'Ouvrir l’onglet',openStep(e),'primary')
  btn(r,'Recommencer avec '+agentName(e.agent),say('missionRetry',{agent:e.agent}));btn(r,'Continuer avec '+agentName(other),say('missionRetry',{agent:other}))
  btn(r,'Passer à la suite',()=>{if(confirm('Continuer sans le rapport de cette étape ?'))say('missionOk')()},'plain')
 }else if(e.tab)btn(row(box),'Ouvrir l’onglet',openStep(e),'plain')
}
function missionCard(box,m,full){
 const c=el('div',box),h=row(c),e=m.etapes[m.courante],[title,look]=missionState[m.etat]||[m.etat,''];c.className='svcRow';c.dataset.mission=m.id
 chip(h,full||!e?title:'Étape '+(m.courante+1)+' sur '+m.etapes.length+' · '+e.nom,full?look:'prepare');el('b',h,m.name).className='stretch'
 el('small',h,capName(m.jetons)+(m.plafond?' / '+capName(m.plafond):'')+' tokens · '+m.date)
 el('p',c,m.objectif.length>300?m.objectif.slice(0,300)+'…':m.objectif)
 if(full&&m.plafond){const b=el('progress',c);b.max=m.plafond;b.value=Math.min(m.plafond,m.jetons)}
 if(m.raison)fact(c,'Pause :',m.raison)
 if(!full&&e?.raison)fact(c,'',e.raison)
 if(full)m.etapes.forEach((v,i)=>drawStep(c,m,v,i))
 if(activeMission(m)){
  if(!full)drawCall(c,m);const r=row(c)
  if(m.etat==='pause'){const reached=overCap(m);btn(r,reached?'Ajouter 1 million et reprendre':'Reprendre',()=>send('missionGo',{value:m.id,x:reached?10*Math.max(1,Math.ceil((m.jetons-m.plafond+1)/1e6)):0}),'primary')}
  else if(full)btn(r,'Mettre en pause',()=>send('missionPause',{value:m.id}),'plain')
  if(full)btn(r,'Arrêter la mission',()=>{if(confirm('Arrêter la mission ? Aucune autre étape ne partira. L’onglet en cours n’est pas fermé, et les fichiers restent en l’état.'))send('missionStop',{value:m.id})},'plain')
  if(!r.childNodes.length)r.remove()
 }else if(full){
  const r=row(c)
  if(!m.etapes.some(v=>v.genre))btn(r,'Réutiliser',()=>{const q=projects.find(v=>v.path===m.path);if(!q)return;missionForm={path:m.path,objectif:m.objectif,plafond:Math.round(m.plafond/1e5),open:true,etapes:m.etapes.map(v=>({nom:v.role,client:v.agent,valider:v.valider,carte:v.carte,consigne:v.consigne}))};openPage('Missions',q);if(![10,30,60,120,0].includes(missionForm.plafond)){missionForm.plafond=30;drawMissionForm()}},'plain')
  btn(r,'Effacer',()=>send('missionDrop',{value:m.id}),'plain')
 }
}
function drawMissions(){
 const box=$('missionList');if(!box)return
 box.replaceChildren();el('h3',box,'Missions');if(!missions.length)el('p',box,'Aucune mission.')
 for(const m of missions)missionCard(box,m,true)
}
function drawMissionAsks(){
 const box=$('missionAsks'),list=missionCalls();if(!box||box.contains(document.activeElement)&&document.activeElement.tagName==='TEXTAREA')return
 box.replaceChildren();if(!list.length)return
 el('h3',box,'Missions');for(const m of list)missionCard(box,m,false)
}
function drawKnown(){
 const box=$('knowList');if(!box||!known)return
 box.replaceChildren();el('small',box,many(known.fichiers,'rapport')+' lus · '+(known.rows.length?many(known.rows.length,'réponse'):'aucune réponse'))
 if(!known.rows.length)el('p',box,'Rien trouvé. Essaie moins de mots, ou d’autres termes.')
 btn(box,'Revenir aux réglages retenus',()=>{known=null;knownAsked='';openPage('Mémoire commune',target)},'plain');sortBar(box)
 for(const k of known.rows){
  const c=el('div',box),h=row(c);c.className='svcRow';el('b',h,k.projet+(k.titre?' · '+k.titre:'')).className='stretch';el('small',h,k.date)
  el('p',c,k.extrait);const r=row(c);el('small',r,k.nom).className='stretch'
  btn(r,'Lire le rapport',()=>readReport(k.fichier));if(sessions.size)btn(r,'Citer dans le message',()=>appendDraft('D’après le rapport '+k.fichier+' : « '+k.extrait.replace(/\s+/g,' ')+' »'),'plain')
 }
}
function missionMessage(m){
 switch(m.op){
 case 'missions':missions=m.rows;showMissions();hearMissions();break
 case 'missionAgents':missionRoles.set(m.path,m.rows);if(missionForm?.path===m.path&&!$('missionNew')?.contains(document.activeElement))drawMissionForm();break
 case 'missionConflict':if(missionSure&&confirm('Une autre session est ouverte dans ce projet. Deux clients pourraient modifier les mêmes fichiers.\n\nContinuer ?'))send(missionSure.op,{...missionSure,sure:true});break
 case 'missionMade':if(missionSure?.op==='missionNew'&&missionForm){missionForm.objectif='';missionForm.open=false;drawMissionForm()}else if(missionSure)openPage('Missions',projects.find(v=>v.path===missionSure.path)||target);missionSure=null;news('Mission lancée.');break
 case 'missionSent':{const s=sessions.get(m.id);if(s)typed(s);news('Message envoyé à l’onglet de l’étape.');break}
 case 'missionStart':{
  // The new tab opens behind: what the user is typing stays where it is.
  const q=projects.find(v=>v.path===m.path);if(!q)break
  const back=current,was=p,held=document.activeElement,agent=m.client;quiet=true;const s=openTab({path:q.path,name:q.name,agent,session:agent==='claude'?uuid():'',title:m.title,mode:'mission'})
  send('start',{id:s.id,path:q.path,value:'mission',agent,session:s.session,mission:m.value,step:m.x,sure:m.relecture,excludes:meta(q).excludes,files:[],x:s.term.cols,y:s.term.rows,...(({renders})=>({renders}))(scopeOf(q))})
  if(back&&sessions.has(back)){activate(back);held?.focus?.()}else if(fresh()&&was&&was!==q)select(was)
  quiet=false
  news('Mission : '+m.title,()=>activate(s.id));break}
 case 'know':if(m.value===knownAsked){known=m;drawKnown();drawSheets()}break
 case 'knowText':{const box=$('knowList');if(!box)break
  box.replaceChildren();btn(box,known?'Retour aux réponses':'Retour aux réglages',()=>{box.replaceChildren();drawKnown();drawSheets()},'plain');el('h3',box,m.value.split('\\').pop())
  el('pre',box,m.text).className='reading';btn(box,'Montrer le fichier',()=>send('showPath',{value:m.value}),'plain');break}
 default:return false
 }
 return true
}
$('missions').onclick=()=>openPage('Missions',p)
$('know').onclick=()=>openPage('Mémoire commune',p)
