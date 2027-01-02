'use strict'
// The app plays its own sound. No card, no Windows notification: a tab shows its state and its badge, the rest is one line at the bottom of the window.
const volume=()=>prefs.volume??60
const onScreen=id=>(id===current||splitPair.includes(id))&&document.hasFocus()&&!panel.open&&!modal.open
// Red badge: answers of the supervisor that have not been on screen yet.
function unread(s,n){
 s.unread=n
 s.badge.textContent=n>99?'99+':n||''
 nameTab(s)
}
function received(s,n){
 if(n<1||onScreen(s.id))return
 s.read=false;unread(s,(s.unread||0)+n)
}
// The tab is on screen: its result has been read.
function seen(id){
 if(!id)return
 const s=sessions.get(id)
 if(s){s.read=true;s.seenReplies=s.replies;unread(s,0);overPast=overPast.filter(v=>v.id!==id)}
}
const chime=kind=>{if(prefs.notify)send('sound',{value:kind,x:volume()})}
// An event without a tab of its own. What needs the user stays until it is clicked.
function announce({kind='done',title,text='',open}){
 chime(kind);news(title+(text?' · '+text:''),open,kind==='ask')
}
function look(){for(const id of new Set([current,...splitPair]))if(onScreen(id))seen(id)}
window.addEventListener('focus',look)
for(const box of [panel,modal])box.addEventListener('close',look)
function soundOptions(){
 toggle('Son quand une tâche est terminée ou attend une validation',prefs,'notify')
 const line=el('div',body);line.className='volume'
 const l=el('label',line,'Volume'),i=el('input',line);i.type='range';i.min=0;i.max=100;i.step=5;i.value=volume();i.id='volume';l.htmlFor=i.id
 i.onchange=()=>{prefs.volume=Number(i.value);persist();send('sound',{value:'done',x:volume()})}
 btn(line,'Écouter : terminé',()=>send('sound',{value:'done',x:volume()}))
 btn(line,'Écouter : validation',()=>send('sound',{value:'ask',x:volume()}))
 el('small',body,'Aucune fenêtre ne s’affiche : l’onglet change de couleur et son badge compte les réponses. Avec des sous-agents, il attend la fin de toute l’équipe.')
}
