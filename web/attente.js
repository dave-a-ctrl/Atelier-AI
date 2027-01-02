'use strict'
// The card, and the heavy requests that wait for it.
let cardNow={etat:'',raison:''},queue=null,queueText='',queueTab=0
const loadName={repos:'au repos',utilisee:'utilisée',forte:'très utilisée'}
// Two separate things: what the card really does, and what the queue may do.
const cardLoad=c=>!(c.charge>=0)?'':c.charge<10?'repos':c.charge<50?'utilisee':'forte'
const cardText=c=>cardLoad(c)?'Carte graphique · '+c.charge+' % · '+loadName[cardLoad(c)]:c.etat?'Carte graphique · utilisation inconnue':'Carte graphique…'
const cardWho=c=>c.qui?.length?'Utilisée par '+c.qui.join(', '):''
function cardQueue(c){
 if(queue?.rows.some(t=>t.etat==='parti'))return ['attend','une tâche est en cours','']
 if(c.etat==='libre')return c.depuis>=120?['libre','une demande peut partir',c.raison]:['attend','vérification pendant deux minutes',c.raison]
 return c.etat?['attend','attend',c.raison]:['','lecture…','']
}
const clients=()=>[...sessions.values()].filter(s=>!s.ended&&s.agent!=='cmd')
function showCard(){
 const [state,says,why]=cardQueue(cardNow)
 $('card').style.setProperty('--load',Math.max(0,cardNow.charge||0)+'%');$('card').dataset.load=cardLoad(cardNow);$('card').textContent=cardText(cardNow);$('card').title='Utilisation réelle, moyenne sur 15 secondes'
 const who=cardWho(cardNow);$('cardWho').hidden=!who;$('cardWho').textContent=$('cardWho').title=who
 $('cardQueue').dataset.state=state;$('cardQueue').textContent='File : '+says+(state==='attend'&&why?' · '+why:'');$('cardQueue').title=why||'Ouvrir la file d’attente'
 const n=queue?queue.rows.filter(t=>t.etat==='attend'||t.etat==='parti').length:0
 $('queue').textContent=n?'File d’attente · '+n:'File d’attente'
 $('queue').classList.toggle('none',!n)
 if($('cardBox'))drawCard()
}
function drawCard(){
 const box=$('cardBox'),c=cardNow,GB=n=>n.toLocaleString('fr-FR',{maximumFractionDigits:0})+' Go'
 box.replaceChildren();box.className='svcRow cardState';box.dataset.load=cardLoad(c)
 const [state,says,why]=cardQueue(c);el('b',box,cardText(c));if(cardWho(c))el('p',box,cardWho(c)).className='cardWho';el('p',box,'File : '+says+(why?'. '+why:'')).dataset.state=state
 el('small',box,[c.charge>=0?'Moyenne sur 15 secondes':'Pas de carte NVIDIA reconnue',c.total>0&&GB(c.libre)+' libres sur '+GB(c.total),c.ouverts?.length&&'Ouvert : '+c.ouverts.join(', ')].filter(Boolean).join(' · '))
}
// 23:00 is tonight, or tomorrow once it has passed.
function nextTime(text,now=new Date()){const m=/^(\d\d):(\d\d)$/.exec(text);if(!m)return '';const d=new Date(now);d.setHours(+m[1],+m[2],0,0);if(d<=now)d.setDate(d.getDate()+1);return d.toISOString()}
function queuePage(){
 el('p',body,'Écris une demande lourde maintenant. Atelier AI l’envoie à l’onglet choisi quand la carte graphique est libre, une seule à la fois. Ce qui tourne déjà n’est jamais arrêté.')
 el('div',body).id='cardBox';drawCard()
 const c=el('div',body),all=clients();c.className='svcRow';el('h3',c,'Nouvelle demande')
 if(!all.length)el('p',c,'Ouvre d’abord un onglet Claude ou Codex : la demande partira dans cet onglet.')
 else{
  const t=el('textarea',c);t.id='queueText';t.rows=3;t.maxLength=20000;t.placeholder='Exemple : lance les rendus finaux des six vues en 4K';t.value=queueText;t.oninput=()=>queueText=t.value
  const r=row(c),s=el('select',r);s.id='queueTab';s.setAttribute('aria-label','Onglet')
  for(const v of all){const o=el('option',s,v.label.textContent);o.value=v.id}
  s.value=String(all.some(v=>v.id===queueTab)?queueTab:all.some(v=>v.id===current)?current:all[0].id);s.onchange=()=>queueTab=+s.value
  const w=el('select',r);w.id='queueWhen';w.setAttribute('aria-label','Moment');for(const [k,n] of [['','Dès que la carte est libre'],['h','Pas avant une heure']]){const o=el('option',w,n);o.value=k}
  const h=el('input',r);h.type='time';h.value='23:00';h.id='queueHour';h.hidden=true;w.onchange=()=>h.hidden=!w.value
  const l=el('label',c),k=el('input',l);k.type='checkbox';k.id='queueAlone';l.append('Attendre aussi que les logiciels 3D soient fermés (Unreal, Blender…)')
  btn(row(c),'Mettre en attente',()=>{
   const v=sessions.get(+s.value);if(!queueText.trim())return error('Écris d’abord la demande.')
   if(!v||v.ended)return error('Cet onglet est fermé.')
   send('queueAdd',{id:v.id,name:v.label.textContent,value:queueText,data:w.value?nextTime(h.value):'',sure:k.checked})
  },'primary')
 }
 el('div',body).id='queueList';drawQueue();send('queue')
}
const queueState={attend:['En attente','prepare'],parti:['En cours','publie'],fini:['Terminée','verifie'],echec:['À revoir','bloque']}
// A request that waits for long is still wanted: its agent has not been served.
function waitText(date,now=Date.now()){const n=Math.floor((now-new Date(date))/60000);return n>=1?', attend son tour depuis '+(n<60?n+' min':Math.floor(n/60)+' h '+String(n%60).padStart(2,'0')):''}
function drawQueue(){
 const box=$('queueList');if(!box)return
 box.replaceChildren();el('h3',box,'File')
 if(!queue){el('p',box,'Lecture…');return}
 if(!queue.rows.length)el('p',box,'Rien en attente.')
 for(const t of queue.rows){
  const c=el('div',box),h=row(c),go=s=>()=>{panel.close();activate(s.id)};c.className='svcRow';c.dataset.queue=t.id
  const [title,look]=queueState[t.etat]||[t.etat,''];chip(h,title,look);el('b',h,[t.name,t.nom||agentName(t.agent)].filter(Boolean).join(' · ')).className='stretch';el('small',h,t.date)
  el('p',c,t.texte.length>280?t.texte.slice(0,280)+'…':t.texte)
  if(t.auto)el('small',c,'Demandé par l’agent'+(t.etat==='attend'?waitText(t.cree):''))
  if(t.raison)fact(c,t.etat==='attend'?'Attend :':'',t.raison)
  const r=row(c),s=sessions.get(t.tab)
  if(t.etat==='attend'){
   if(s)btn(r,'Lancer maintenant',()=>{if(confirm('Lancer sans attendre ?\n\n'+(cardNow.raison||'Rien ne retient la file.')))send('queueGo',{value:t.id})})
   else if(clients().length){const to=el('select',r);to.setAttribute('aria-label','Autre onglet');for(const v of clients()){const o=el('option',to,v.label.textContent);o.value=v.id}btn(r,'Envoyer plutôt à cet onglet',()=>send('queueTab',{value:t.id,id:+to.value,name:sessions.get(+to.value)?.label.textContent}))}
   btn(r,'Retirer',()=>{queueText||=t.auto?'':t.texte;send('queueDrop',{value:t.id});openPage('File d’attente',target)})
  }
  if(s)btn(r,'Ouvrir l’onglet',go(s),'plain')
  if(t.etat==='parti')btn(r,'Libérer la place',()=>{if(confirm('Laisser passer la tâche suivante ? Celle-ci n’est pas arrêtée.'))send('queueEnd',{value:t.id})},'plain')
  if(t.etat==='fini'||t.etat==='echec')btn(r,'Effacer',()=>send('queueDrop',{value:t.id}),'plain')
 }
 const d=el('details',box);d.open=!!drawQueue.open;d.ontoggle=()=>drawQueue.open=d.open;el('summary',d,'Réglages')
 const l=el('label',d,'Je ne travaille plus dans un logiciel 3D après '),i=el('input',l);i.type='number';i.min=1;i.max=120;i.value=queue.absence;l.append(' minutes sans l’utiliser')
 const v=el('label',d),k=el('input',v);k.type='checkbox';k.checked=queue.veille;v.append('Empêcher la mise en veille du PC tant qu’une tâche attend ou travaille')
 i.onchange=k.onchange=()=>send('queueSet',{x:+i.value||10,sure:k.checked})
 el('small',d,'Une demande terminée disparaît au bout d’une heure. Une demande d’agent est retirée si son onglet reste fermé dix minutes. La fenêtre doit rester ouverte, même réduite dans la zone de notification. Une demande de validation attend ton retour et retient la suite de la file.')
}
function queueMessage(m){
 switch(m.op){
 case 'card':cardNow=m.carte;showCard();break
 case 'queue':queue=m;cardNow=m.carte;showCard();if(!$('queueList')?.contains(document.activeElement)||document.activeElement.tagName==='BUTTON')drawQueue();break
 case 'queueAdded':queueText='';if($('queueText'))$('queueText').value='';news('Demande mise en attente.');break
 case 'queueGone':{const s=sessions.get(m.id);if(s)typed(s);news('La carte est libre, demande envoyée à '+(s?s.label.textContent:'l’onglet')+'.',()=>s&&activate(s.id),true);break}
 default:return false
 }
 return true
}
$('calls').onclick=()=>openPage('Décisions',p)
$('queue').onclick=$('cardWho').onclick=$('card').onclick=$('cardQueue').onclick=()=>openPage('File d’attente',p)
showCard()
