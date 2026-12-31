'use strict'
// The app plays its own sound and shows the result in its window. Windows notifications are not used.
const volume=()=>prefs.volume??60
const onScreen=id=>(id===current||splitPair.includes(id))&&document.hasFocus()&&!panel.open&&!modal.open
// Red badge: answers of the supervisor that have not been on screen yet.
function badge(s,n){
 s.unread=n
 s.badge.textContent=n>99?'99+':n||''
 nameTab(s)
}
function received(s,n){
 if(n<1||onScreen(s.id))return
 s.read=false;badge(s,(s.unread||0)+n)
}
// The tab is on screen: its result has been read.
function seen(id){
 if(!id)return
 const s=sessions.get(id)
 if(s){s.read=true;badge(s,0)}
 for(const card of [...$('notices').children])if(card.dataset.id===String(id))card.remove()
}
function announce({id=0,kind='done',title,text='',open}){
 if(!prefs.notify)return false
 send('sound',{value:kind,x:volume()})
 const s=sessions.get(id)
 // Nothing to add when the terminal already shows it.
 if(s&&!test&&onScreen(id))return true
 for(const old of [...$('notices').children])if(s&&old.dataset.id===String(id))old.remove()
 const card=el('div',$('notices'));card.className='notice '+kind;card.dataset.id=id
 const top=row(card);el('b',top,title).title=title
 btn(top,'×',()=>card.remove(),'plain').title='Fermer'
 const short=text.replace(/\*\*|^#+\s/gm,'').trim()
 if(short)el('p',card,short)
 const show=s?()=>{panel.close();activate(id)}:open
 if(show)btn(card,s?'Ouvrir l’onglet':'Ouvrir',()=>{card.remove();show()},'plain coral')
 while($('notices').children.length>4)$('notices').firstChild.remove()
 return true
}
function look(){for(const id of new Set([current,...splitPair]))if(onScreen(id))seen(id)}
window.addEventListener('focus',look)
for(const box of [panel,modal])box.addEventListener('close',look)
function soundOptions(){
 toggle('Son et résumé quand une tâche est terminée ou attend une validation',prefs,'notify')
 const line=el('div',body);line.className='volume'
 const l=el('label',line,'Volume'),i=el('input',line);i.type='range';i.min=0;i.max=100;i.step=5;i.value=volume();i.id='volume';l.htmlFor=i.id
 i.onchange=()=>{prefs.volume=Number(i.value);persist();send('sound',{value:'done',x:volume()})}
 btn(line,'Écouter : terminé',()=>send('sound',{value:'done',x:volume()}))
 btn(line,'Écouter : validation',()=>send('sound',{value:'ask',x:volume()}))
 el('small',body,'Le son vient d’Atelier AI, sans notification Windows. Avec des sous-agents, il attend la fin de toute l’équipe.')
}
