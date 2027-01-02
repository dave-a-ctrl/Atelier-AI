'use strict'
// Everything that waits for the user on one page, and the way back for each task.
// judged: every task with pictures. renders: those an agent asks the user about, the only ones that call.
let renders=[],judged=[],comments=new Map(),pictures=new Map(),picturesAsked=new Set(),chosen=null,undoBusy=false
const many=(n,one,more=one+'s')=>n+' '+(n>1?more:one)
const scopeOf=q=>({path:q.path,excludes:meta(q).excludes||'',renders:renderSources(meta(q)).map(r=>r.path)})
const asking=()=>[...sessions.values()].filter(s=>s.state==='ask'&&!s.ended)
function showDecisions(){
 const n=asking().length+blockedCount+renders.length+missionCalls().length+talkCalls().length+sheetWaits().length
 $('decide').textContent=n?'Décisions · '+n:'Décisions'
 $('decide').title=n?n+' à traiter':'Validations, autorisations et rendus à juger'
 $('decide').classList.toggle('coral',n>0)
 if(panel.open&&section==='Décisions'&&$('asks'))drawAsks()
 showCalls(n)
}
// The question as the client shows it, and whether its first answer is a plain yes.
function question(s){
 const b=s.term.buffer.active,all=[]
 for(let y=b.baseY;y<b.baseY+s.term.rows;y++)all.push(b.getLine(y)?.translateToString(true)||'')
 while(all.length&&!all[all.length-1].trim())all.pop()
 const from=all.reduce((n,l,i)=>/^\s*[─━]{20,}\s*$/.test(l)||/^\s*Would you like to/.test(l)&&n<0?i:n,-1)
 const text=(from>=0&&all.length-from<40?all.slice(from+(/[─━]/.test(all[from])?1:0)):all.slice(-18)).join('\n').replace(/\n{3,}/g,'\n\n').trim()
 return {text,yes:/^\s*[>❯›]\s*1\.\s*Yes(, proceed \(y\))?\s*$/m.test(text)&&/\besc\b/i.test(text)}
}
function decisionsPage(name,q){
 if(name==='Décisions'){
  el('p',body,'Ce qui attend ta réponse, tous projets confondus. Rien ne s’affiche tout seul : le bouton « Décisions » compte.')
  el('div',body).id='missionAsks';el('div',body).id='talkAsks';el('div',body).id='sheetAsks';el('div',body).id='asks';el('h3',body,'Opérations bloquées').id='opsTitle'
  opsRows=[];el('div',body).id='opList'
  el('h3',body,'Rendus à juger');el('div',body).id='renders'
  drawMissionAsks();drawAsks();drawRenders();drawTalks($('talkAsks'),talkCalls());drawSheetAsks();send('talks');send('fiches');send('missions');send('journal',{path:''});send('decisions')
  return true
 }
 if(name==='Tâches'){
  chosen=null;if(!q)return true
  el('p',body,'Ce que chaque tâche a changé dans le dossier du projet, y compris par d’autres logiciels pendant qu’elle travaillait. Une annulation garde d’abord une copie : elle se reprend pendant 14 jours.')
  el('div',body).id='cover';el('div',body).id='tasks';$('tasks').textContent='Lecture…'
  send('tasks',scopeOf(q))
  return true
 }
 return false
}
function drawAsks(){
 const box=$('asks'),list=asking();box.replaceChildren()
 el('h3',box,'Demandes des clients')
 if(!list.length)el('p',box,'Aucune demande.')
 for(const s of list){
  const c=el('div',box),h=row(c),asked=question(s);c.className='svcRow';c.dataset.ask=s.id
  if(fresh()){el('b',h,agentName(s.agent)+' demande ton accord');el('small',h,s.label.textContent)}else{chip(h,'Validation','bloque');el('b',h,s.label.textContent)}
  el('pre',c,asked.text||'Ouvre l’onglet pour lire la demande.').className='asked'
  const r=row(c)
  // The answer is only sent to the very question that was read.
  const answer=key=>()=>{
   const now=question(s)
   if(s.state!=='ask'||s.ended||now.text!==asked.text){drawAsks();return error('La demande a changé. Relis-la avant de répondre.')}
   send('input',{id:s.id,value:key});typed(s);c.remove()
   if(key!=='\r'){panel.close();activate(s.id);say('Demande refusée. Dis à '+agentName(s.agent)+' quoi faire à la place.',true)}
  }
  if(asked.yes){btn(r,'Accepter une fois',answer('\r'),'primary');btn(r,'Refuser',answer('\x1b'))}
  btn(r,'Ouvrir l’onglet',()=>{panel.close();activate(s.id)},asked.yes?'':'primary')
 }
}
// A picture is asked once per size, and comes when the host has it.
function picture(parent,card,name,side,x,title){
 const key=[card.id,name,side,x].join('|'),f=el('figure',parent),box=el('div',f);box.className='shot';box.dataset.shot=key
 el('figcaption',f,title).title=name
 if(pictures.has(key))fillShot(box,pictures.get(key))
 else if(!picturesAsked.has(key)){picturesAsked.add(key);send('taskView',{path:card.path,value:card.id,name,folder:side,x})}
 return box
}
function fillShot(box,image){
 box.replaceChildren()
 if(image){const i=el('img',box);i.src=image;i.alt=''}else el('small',box,'Image indisponible')
}
function gotPicture(m){
 const key=[m.value,m.name,m.side,m.x].join('|');picturesAsked.delete(key);if(m.x===fullSize)return sharpen(m);pictures.set(key,m.image)
 while(pictures.size>80)pictures.delete(pictures.keys().next().value)
 for(const b of body.querySelectorAll('.shot'))if(b.dataset.shot===key)fillShot(b,m.image)
}
const short=f=>f.split('\\').pop()
function pair(parent,card,i,x=480){
 const d=el('div',parent);d.className='pair'
 const before=i.genre==='modifie'||i.precedent
 if(before)picture(d,card,i.fichier,'avant',x,'Avant · '+(i.genre==='modifie'?short(i.fichier):short(i.precedent)+' (image précédente du dossier)'))
 picture(d,card,i.fichier,'apres',x,(before?'Après · ':'Nouvelle image · ')+short(i.fichier))
 if(x<1000){d.tabIndex=0;d.title='Agrandir et zoomer';d.onclick=()=>compare(card,i);d.onkeydown=e=>{if(e.key==='Enter')compare(card,i)}}
 if(!before)d.classList.add('alone')
}
// Zoom in the large view: the wheel around the pointer, then the original pictures, kept only on screen.
function sharpen(m){const key=[m.value,m.name,m.side].join('|');if(m.image)for(const b of body.querySelectorAll('.zoomPane .shot'))if(b.dataset.full===key&&b.firstChild?.tagName==='IMG')b.firstChild.src=m.image}
function zoomPane(d,card){
 d.classList.add('zoomPane');let z=1,x=0,y=0,from=null,asked=false
 for(const b of d.querySelectorAll('.shot')){const [id,name,side]=b.dataset.shot.split('|');b.dataset.full=[id,name,side].join('|')}
 const draw=()=>{
  x=Math.min(0,Math.max(d.clientWidth*(1-z),x));y=Math.min(0,Math.max(d.clientHeight*(1-z),y))
  d.style.setProperty('--z',z);d.style.setProperty('--x',x+'px');d.style.setProperty('--y',y+'px');d.classList.toggle('zoomed',z>1.01);fit.textContent=z>1.01?'× '+z.toLocaleString('fr-FR',{maximumFractionDigits:1}):'Entière'
  if(z>1.01&&!asked){asked=true;for(const b of d.querySelectorAll('.shot')){const [id,name,side]=b.dataset.shot.split('|');send('taskView',{path:card.path,value:id,name,folder:side,x:fullSize})}}
 }
 const to=(n,cx=d.clientWidth/2,cy=d.clientHeight/2)=>{n=Math.min(16,Math.max(1,n));x=cx-(cx-x)*n/z;y=cy-(cy-y)*n/z;z=n;draw()},at=e=>{const r=d.getBoundingClientRect();return [e.clientX-r.left,e.clientY-r.top]}
 const bar=el('div',d);bar.className='paneBar';btn(bar,'−',()=>to(z/1.5)).title='Zoom arrière';const fit=btn(bar,'',()=>to(1));fit.title='Voir l’image entière';btn(bar,'+',()=>to(z*1.5)).title='Zoom avant'
 const on=e=>!bar.contains(e.target)
 d.addEventListener('wheel',e=>{if(e.ctrlKey||!e.deltaY)return;e.preventDefault();to(z*Math.exp(-Math.sign(e.deltaY)*Math.min(Math.abs(e.deltaY),120)*.002),...at(e))},{passive:false})
 d.ondblclick=e=>{if(on(e))to(z>1.01?1:3,...at(e))}
 d.onpointerdown=e=>{if(e.button||!on(e)||z<=1.01)return;e.preventDefault();from=[e.clientX-x,e.clientY-y];d.setPointerCapture(e.pointerId)}
 d.onpointermove=e=>{if(from){x=e.clientX-from[0];y=e.clientY-from[1];draw()}};d.onpointerup=d.onpointercancel=()=>from=null
 draw()
}
// The same picture in the page of the renders, where it can be drawn on.
function inRenders(card,file){
 const q=projects.find(v=>v.path===card.path);if(!q)return
 const full=file.includes(':')?file:card.path+'\\'+file,d=meta(q),set=setsOf(q).find(s=>full.toLowerCase().startsWith(s.path.toLowerCase()+'\\'));d.activeRender=set?.path||full.slice(0,full.lastIndexOf('\\'));d.renderSeen=setsOf(q)[0]?.name
 if(!set&&!renderSources(d).some(l=>samePath(l.path,d.activeRender)))d.gallery=d.activeRender
 persist();shotWanted=full;openPage('Rendus',q)
}
// Large view: one picture over the other, with a cursor between them.
function compare(card,i){
 const from=section,q=target,id=chosen;body.replaceChildren()
 const r=row();btn(r,'← Retour',()=>{openPage(from,q);if(from==='Tâches'&&id){chosen=id;send('taskShow',{...scopeOf(q),value:id})}});el('b',r,short(i.fichier)).className='stretch'
 btn(r,'Voir dans l’Explorateur',()=>send('showPath',{value:i.fichier.includes(':')?i.fichier:card.path+'\\'+i.fichier}))
 if(fresh()&&i.genre!=='supprime')btn(r,'Annoter dans Rendus',()=>inRenders(card,i.fichier))
 if(i.genre!=='modifie'&&!i.precedent){const one=el('div',body);picture(one,card,i.fichier,'apres',1800,'');zoomPane(one,card);return}
 const d=el('div',body);d.className='over'
 picture(d,card,i.fichier,'apres',1800,'');picture(d,card,i.fichier,'avant',1800,'').parentElement.className='under';zoomPane(d,card)
 const bar=row();el('span',bar,'Avant');const c=el('input',bar);c.type='range';c.min=0;c.max=100;c.value=50;c.className='stretch';c.setAttribute('aria-label','Avant ou après');el('span',bar,'Après')
 const move=()=>d.style.setProperty('--cut',(100-c.value)+'%');c.oninput=move;move()
 if(i.genre!=='modifie')el('small',body,'Avant : '+i.precedent+', l’image précédente du dossier.')
}
const owner=card=>[...sessions.values()].find(s=>!s.ended&&s.cle&&s.cle===card.cle&&s.agent!=='cmd')
function tell(card,text){
 const s=owner(card)
 if(!s)return 'La session est fermée : rien n’a été envoyé. La décision reste avec la tâche.'
 if(s.state==='ask'||running(s.state)){const ask=s.state==='ask';putText(text+' ',s.id);return agentName(s.agent)+(ask?' attend ta réponse : le message sera écrit dans sa console juste après.':' est occupé : le message est écrit dans sa console, à toi de l’envoyer.')}
 send('reply',{id:s.id,value:text});return ''
}
function judge(card,decision){
 const text=(comments.get(card.id)||'').trim()
 if(decision==='commente'&&!text)return error('Écris d’abord ton commentaire.')
 send('taskDecide',{path:card.path,value:card.id,name:decision,brief:text});comments.delete(card.id)
 judged=judged.filter(v=>v.id!==card.id);renders=renders.filter(v=>v.id!==card.id);showDecisions();drawRenders()
 const names=card.images.map(i=>i.fichier).slice(0,6).join(', ')+(card.nbImages>6?' et '+(card.nbImages-6)+' autres':'')
 const head={accepte:'Rendu accepté',refuse:'Rendu refusé',commente:'Commentaire sur le rendu'}[decision]
 const said=decision==='accepte'&&!text?'':tell(card,head+' : '+names+'.'+(text?'\n'+text:'')+(decision==='refuse'&&!text?' Attends mes consignes avant de recommencer.':''))
 news(head+(said?' · '+said:''),null,!!said)
 if(decision==='refuse'&&panel.open&&$('renders')){
  const c=el('div',$('renders'));c.className='svcRow';$('renders').prepend(c)
  el('p',c,'Rendu refusé. '+(said||'Le message est parti.')+' Les fichiers de la tâche sont toujours là.')
  btn(row(c),'Voir la tâche et l’annuler',()=>openTask(card))
 }
}
function openTask(card){const q=projects.find(v=>v.path===card.path);if(q){openPage('Tâches',q);chosen=card.id;send('taskShow',{...scopeOf(q),value:card.id})}}
const agentChip=c=>[c.name,agentName(c.agent),c.date].filter(Boolean).join(' · ')
function drawRenders(){
 const box=$('renders');if(!box||section!=='Décisions')return
 box.replaceChildren()
 if(!renders.length)el('p',box,'Aucune question sur un rendu. Une image n’arrive ici que si un agent te demande de la juger. Les essais restent dans la page Rendus de chaque projet, où tu peux les accepter ou les refuser.')
 for(const card of renders){
  const c=el('div',box),h=row(c);c.className='svcRow';c.dataset.task=card.id
  el('b',h,fresh()?card.nbImages>1?'Garder ces '+card.nbImages+' rendus ?':'Garder ce rendu ?':card.titre||'Tâche sans titre').className='stretch';el('small',h,(fresh()&&card.titre?card.titre+' · ':'')+agentChip(card))
  if(card.question)el('p',c,card.question).className='asks'
  for(const i of card.images.slice(0,3))pair(c,card,i,fresh()?900:480)
  el('small',c,'Clique sur une image pour l’agrandir, puis zoome avec la molette.')
  if(card.nbImages>3)btn(c,'Voir les '+card.nbImages+' images',()=>openTask(card),'plain coral')
  const t=el('textarea',c);t.rows=2;t.maxLength=2000;t.placeholder='Commentaire (facultatif)';t.value=comments.get(card.id)||'';t.oninput=()=>comments.set(card.id,t.value)
  const r=row(c)
  btn(r,'Accepter',()=>judge(card,'accepte'),'primary');btn(r,'Refuser',()=>judge(card,'refuse'));btn(r,'Envoyer le commentaire',()=>judge(card,'commente'))
  el('span',r).className='spacer';btn(r,'Voir la tâche',()=>openTask(card),'plain')
 }
}
const verdicts={accepte:'Accepté',refuse:'Refusé',commente:'Commenté'}
const countsOf=c=>[c.crees&&many(c.crees,'créé'),c.modifies&&many(c.modifies,'modifié'),c.supprimes&&many(c.supprimes,'supprimé')].filter(Boolean).join(', ')
function drawTasks(m){
 const box=$('tasks');if(!box||target?.path!==m.path||chosen)return
 box.replaceChildren()
 if(!m.rows.length)el('p',box,'Aucune tâche enregistrée. Les prochaines apparaîtront ici dès qu’elles changent un fichier.')
 for(const t of m.rows){
  const b=btn(box,'',()=>{chosen=t.id;send('taskShow',{...scopeOf(target),value:t.id})},'file'),h=row(b)
  el('b',h,t.titre||'Tâche sans titre').className='stretch'
  if(t.ouvert)chip(h,'En cours','simule');if(t.annule)chip(h,t.retour?'Repris':'Annulée','bloque');if(t.decision)chip(h,verdicts[t.decision]||t.decision,t.decision==='accepte'?'ok':'')
  el('small',b,[t.date,agentName(t.agent),countsOf(t)].filter(Boolean).join(' · '))
 }
}
function drawCover(m){
 const box=$('cover');if(!box||target?.path!==m.path)return
 const c=m.cover,q=target;box.replaceChildren()
 const d=el('details',box);el('summary',d,c.fichiers?'Protection · '+countFR(c.couverts)+' fichiers sur '+countFR(c.fichiers)+' ont une copie':'Protection')
 el('p',d,'Les copies se font pendant que tu écris ta demande : d’abord les petits fichiers et les plus récents. Sans la protection complète, les fichiers de plus de 200 Mo et ce qui dépasse 3 Go restent sans copie : une tâche peut alors les modifier sans retour possible.')
 el('small',d,bytesFR(c.couverte)+' protégés sur '+bytesFR(c.taille)+' · copies : '+bytesFR(c.place)+' · espace libre : '+bytesFR(c.libre))
 const l=el('label',d),i=el('input',l);i.type='checkbox';i.checked=c.complete;l.append('Protection complète de ce projet')
 i.onchange=()=>{
  if(i.checked&&!confirm('Copier tout le projet, soit environ '+bytesFR(Math.max(0,c.taille-c.couverte))+' de plus sur le disque des copies ?\n\nLa copie se fait en arrière-plan.')){i.checked=false;return}
  send('taskFull',{...scopeOf(q),sure:i.checked})
 }
}
const whyNot={change:'modifié depuis',ancien:'peut-être déjà là avant',copie:'pas de copie d’avant',fait:'déjà comme avant'}
function drawTask(m){
 const box=$('tasks');if(!box||target?.path!==m.path||chosen!==m.value)return
 const t=m.card,q=target,back=()=>{chosen=null;send('tasks',scopeOf(q))};undoBusy=false
 box.replaceChildren()
 btn(row(box),'← Toutes les tâches',back)
 el('h3',box,t.titre||'Tâche sans titre');el('small',box,[t.date,agentName(t.agent),countsOf(t)].filter(Boolean).join(' · '))
 if(t.decision)el('p',box,(verdicts[t.decision]||t.decision)+(t.commentaire?' · '+t.commentaire:''))
 if(t.partage)el('p',box,'Une autre session travaillait dans le même dossier : la liste contient aussi ses changements.').className='coral'
 if(t.tard)el('p',box,'La fin de cette tâche a été relevée à la réouverture : des changements plus tardifs peuvent figurer dans la liste.').className='coral'
 if(t.ouvert){el('p',box,'Tâche en cours. L’annulation sera possible à la fin.');return}
 if(!t.retour&&!t.annule&&t.total){const by=row(box);el('span',by,'Un autre regard :');for(const a of ['claude','codex'])btn(by,'Faire relire par '+agentName(a),()=>reviewTask(t,a),a===t.agent?'plain':'')}
 const state=el('p',box);state.id='undoState';state.className='coral'
 const r=row(box),picked=new Set(m.rows.filter(f=>f.etat==='pret').map(f=>f.fichier)),extras=new Set()
 // Beyond the shown list the host takes every file that is still as the task left it.
 const cut=t.total>m.rows.length,ready=m.retires+m.remis
 const go=btn(r,'',()=>{
  const files=m.rows.filter(f=>picked.has(f.fichier)),gone=cut?m.retires:files.filter(f=>f.genre==='cree').length,put=cut?m.remis:files.length-gone
  if(!confirm((t.retour?'Remettre le travail annulé ?':'Annuler cette tâche ?')+'\n\n'+[put&&many(put,'fichier remis','fichiers remis')+' dans leur état d’avant',gone&&many(gone,'fichier créé retiré','fichiers créés retirés')].filter(Boolean).join('\n')+'\n\nFerme Unreal, Blender et les logiciels qui ont ces fichiers ouverts. Une copie de tout est gardée 14 jours.'))return
  undoBusy=true;go.disabled=true;state.textContent='Préparation…'
  send('taskUndo',{...scopeOf(q),value:t.id,files:cut?null:[...picked],sureFiles:[...extras]})
 },'primary')
 const label=()=>{const n=cut?ready:picked.size;go.textContent=(t.retour?'Remettre ce travail':'Tout annuler')+(n?' · '+many(n,'fichier'):'');go.disabled=!n||undoBusy||t.trop}
 label()
 if(t.trop)el('p',box,'Cette tâche a changé plus de 5 000 fichiers : elle ne peut pas être annulée d’un bloc.').className='coral'
 const lost=m.rows.filter(f=>f.etat==='copie').length
 if(lost)el('p',box,many(lost,'fichier')+' sans copie d’avant : impossible à remettre.').className='coral'
 if(cut)el('small',box,many(t.total,'fichier')+' en tout, '+m.rows.length+' affichés.')
 if(t.images.length)el('h3',box,'Fichiers')
 const list=el('div',box);list.className='changed'
 for(const f of m.rows){
  const l=el('label',list),c=el('input',l);c.type='checkbox';c.checked=picked.has(f.fichier);c.disabled=cut||['copie','fait'].includes(f.etat)||t.trop
  const kind={cree:'créé',modifie:'modifié',supprime:'supprimé'}[f.genre]
  el('span',l,f.fichier).className='stretch';el('small',l,[kind,whyNot[f.etat],bytesFR(f.taille||f.tailleAvant)].filter(Boolean).join(' · '))
  l.title=f.fichier;if(whyNot[f.etat])l.classList.add('odd')
  c.onchange=()=>{
   if(c.checked){picked.add(f.fichier);if(f.etat!=='pret')extras.add(f.fichier)}else{picked.delete(f.fichier);extras.delete(f.fichier)}
   label()
  }
 }
 if(t.images.length){el('h3',box,'Images');for(const i of t.images.slice(0,6))pair(box,t,i)}
}
function undone(m){
 undoBusy=false
 if(!panel.open||section!=='Tâches'||target?.path!==m.path)return news((m.retour?'Travail remis · ':'Tâche annulée · ')+many(m.remis.length+m.retires.length,'fichier'))
 const box=$('tasks');box.replaceChildren();const c=el('div',box);c.className='svcRow'
 el('h3',c,m.retour?'Travail remis en place':'Tâche annulée')
 el('p',c,[m.remis.length&&many(m.remis.length,'fichier remis','fichiers remis'),m.retires.length&&many(m.retires.length,'fichier retiré','fichiers retirés')].filter(Boolean).join(', ')+'.')
 const r=row(c),s=[...sessions.values()].find(s=>!s.ended&&s.cle===m.cle&&s.agent!=='cmd')
 btn(r,'Toutes les tâches',()=>{chosen=null;send('tasks',scopeOf(target))},'primary')
 // The client still believes in its work: it has to be told, when the user wants it.
 if(s)btn(r,'Prévenir '+agentName(s.agent),e=>{e.target.disabled=true;const said=tell({cle:m.cle},(m.retour?'J’ai remis le travail que j’avais annulé. ':'J’ai annulé ta tâche depuis Atelier AI. ')+'Fichiers remis : '+(m.remis.slice(0,12).join(', ')||'aucun')+'. Fichiers retirés : '+(m.retires.slice(0,12).join(', ')||'aucun')+'.'+(m.remis.length>12||m.retires.length>12?' Liste abrégée.':'')+' Relis l’état réel du dossier avant toute modification et attends ma prochaine consigne.');el('p',c,said||'Message envoyé.')})
}
function decisionMessage(m,s){
 switch(m.op){
 case 'decisions':{
  const old=JSON.stringify(renders.map(r=>[r.id,r.question]));judged=m.rows;judged.forEach((r,i)=>r.question=m.questions?.[i]||'');renders=judged.filter(r=>r.question)
  const same=old===JSON.stringify(renders.map(r=>[r.id,r.question]));showDecisions()
  if(panel.open&&section==='Décisions'&&(!same||!$('renders')?.children.length))drawRenders()
  break
 }
 case 'tasks':drawTasks(m);break
 case 'taskCover':drawCover(m);break
 case 'task':drawTask(m);break
 case 'taskView':gotPicture(m);break
 case 'tasksChanged':if(panel.open&&section==='Tâches'&&target?.path===m.path&&!chosen)send('tasks',scopeOf(target));break
 case 'undoStep':if($('undoState'))$('undoState').textContent=m.value;break
 case 'undoFail':undoBusy=false;if($('undoState')&&target?.path===m.path&&chosen){send('taskShow',{...scopeOf(target),value:chosen});say(m.value);setTimeout(()=>{if($('undoState'))$('undoState').textContent=m.value},400)}else say(m.value);break
 case 'undone':undone(m);break
 case 'replied':if(s)typed(s);news('Message envoyé à '+(s?s.label.textContent:'la session'));break
 case 'replyFail':if(s)putText(m.value+' ',s.id);news(m.why+' : le message est gardé pour la console de l’onglet, à toi de l’envoyer.',()=>s&&activate(s.id),true);break
 default:return false
 }
 return true
}
$('decide').onclick=()=>openPage('Décisions',p)
