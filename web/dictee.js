'use strict'
// Everything the user writes goes into the console of the tab, where he reads it again and sends it himself.
function putText(text,id=current){
 const s=sessions.get(id);if(!s||s.ended)return false
 // Typed in a menu, a word could answer a question: it waits for the answer of the user.
 if(s.state==='ask'){s.draft=(s.draft?s.draft+' ':'')+text.trim();news(s.label.textContent+' attend ta réponse : ton texte sera écrit dans sa console juste après.');return true}
 if(s.agent==='cmd')s.term.paste(text.replace(/[\x00-\x1f]+/g,' '))
 else{if(prefs.history){const d=meta(s);d.messages.unshift(text.trim().slice(0,4000));d.messages.splice(50);persist()}send('draft',{id,value:text})}
 return true
}
function releaseText(s){
 if(!s.draft&&!s.pictures?.length||s.releasing)return
 s.releasing=true;setTimeout(()=>{s.releasing=false;if(s.state==='ask'||s.ended||!sessions.has(s.id))return;const t=s.draft,pics=s.pictures||[];s.draft='';s.pictures=[];for(const v of pics)putImage(s,...v);if(t)setTimeout(()=>putText(t+' ',s.id),pics.length?1500:0)},900)
}

// Dictation. mic: what the host says of the program. dict: the one in progress; rec while the microphone is on, write while it is put into words.
let mic={ready:false,busy:false,size:0,step:0,error:''},micWanted=0,dict=null,takes=0,micNote=null
const firstWords='Unreal Engine, path tracing, ray tracing, Lumen, Nanite, bloom, clear coat, mesh, Blender, ComfyUI, GitHub, commit, Claude, Codex, Atelier AI'
const micWords=()=>prefs.words??firstWords
function showDict(){
 const d=dict,rec=d?.state==='rec',sec=d?Math.floor((Date.now()-d.since)/1000):0,b=$('voice')
 b.textContent=!d?'Dictée':rec?'Terminer · '+Math.floor(sec/60)+':'+String(sec%60).padStart(2,'0'):'J’écris…'
 b.disabled=d?.state==='write';b.dataset.on=rec?'1':'';$('micCancel').hidden=!d;$('micLevel').hidden=!rec;if(!rec) $('micLevel').value=0
 if($('inkMic')){$('inkMic').textContent=!d?'Dicter':b.textContent;$('inkMic').disabled=b.disabled}
}
setInterval(()=>{if(dict?.state==='rec')showDict()},500)
// note: the comment on a picture that receives the words, instead of the console.
function startDict(id,note=null){
 const s=sessions.get(id);if(!note&&(!s||s.ended)||dict)return
 $('micBox').hidden=true;dict={id,take:++takes,state:'rec',since:Date.now(),note};showDict();send('micStart',{id,x:takes,path:note?shots?.path:s.path,value:micWords()});if(!note)s.term.focus()
}
function toggleDict(){
 if(dict){if(dict.state==='rec'){dict.state='write';showDict();send('micStop')}return}
 if(ink.edit&&$('inkNote')){stopReading();micNote=ink.edit;micWanted=current||-1;send('micState');return}
 const s=sessions.get(current);if(!s||s.ended)return error('Ouvre d’abord une session pour dicter un message.')
 // The microphone would hear the voice.
 stopReading();if(panel.open)panel.close()
 micWanted=current;send('micState')
}
function dropDict(){if(!dict)return;dict=null;showDict();send('micCancel');if(panel.open)$('inkText')?.focus();else sessions.get(current)?.term.focus()}
$('voice').onclick=toggleDict
$('micCancel').onclick=dropDict
$('micClose').onclick=()=>{$('micBox').hidden=true}
function micOffer(box){
 const key=JSON.stringify(mic);if(box.dataset.key===key)return
 box.dataset.key=key;box.replaceChildren()
 if(mic.ready){el('span',box,'La dictée est installée.');if(box.id==='micAsk')btn(box,'Commencer à parler',()=>startDict(current),'primary');return}
 if(mic.busy){el('span',box,'Téléchargement de la dictée…');const g=el('progress',box);g.max=100;g.value=mic.step;el('b',box,mic.step+' %');return}
 if(mic.error)el('span',box,mic.error).className='bad'
 btn(box,'Installer la dictée ('+Math.round((mic.size||583e6)/1e6)+' Mo)',()=>{mic={...mic,busy:true,step:0,error:''};micOffers();send('micInstall')},'primary')
 if(box.id==='micAsk')btn(box,'Dictée de Windows',()=>{$('micBox').hidden=true;sessions.get(current)?.term.focus();send('voice')},'plain')
}
function micOffers(){micOffer($('micAsk'));if($('micSet'))micOffer($('micSet'))}
function micMessage(m){
 switch(m.op){
 case 'micStep':mic.step=m.value;micOffers();return true
 case 'micState':{
  mic={ready:m.ready,busy:m.busy,size:m.size,step:m.busy?mic.step:0,error:m.error||''};micOffers()
  if(!micWanted)return true
  const id=micWanted,note=micNote;micWanted=0;micNote=null;if(mic.ready)startDict(id,note);else if(note)error('Installe d’abord la dictée dans Réglages > Dictée.');else $('micBox').hidden=false
  return true
 }
 case 'micOn':if(dict?.take===m.take){dict.since=Date.now();showDict()}return true
 case 'micLevel':if(dict?.state==='rec')$('micLevel').value=m.value;return true
 case 'micOff':if(dict?.take===m.take){dict.state='write';showDict()}return true
 case 'micText':
  if(dict?.note){inkSay(dict.note,m.value);return true}
  // The tab may have been closed meanwhile: nothing said is lost.
  if(!putText(m.value+' ',m.id)){send('copy',{value:m.value});error('L’onglet est fermé. Ton texte est copié : colle-le avec Ctrl + V.')}
  return true
 case 'micDone':if(dict?.take===m.take){dict=null;showDict();if(m.error)error(m.error);if(panel.open)$('inkText')?.focus();else sessions.get(current)?.term.focus()}return true
 case 'kept':send('copy',{value:m.value.trim()});error('Le client n’est pas démarré dans cet onglet. Ton texte est copié : colle-le avec Ctrl + V.');return true
 }
 return false
}
function micOptions(){
 el('h3',body,'Dictée')
 el('div',body).id='micSet';send('micState');micOffer($('micSet'))
 const l=el('label',body,'Mots à bien reconnaître, séparés par des virgules'),t=el('textarea',body);t.id='micWords';l.htmlFor=t.id;t.rows=3;t.maxLength=500;t.value=micWords()
 t.onchange=()=>{prefs.words=t.value.replace(/\s+/g,' ').trim();persist()}
 el('small',body,'Les noms de tes projets et de leurs agents sont ajoutés tout seuls. Le bouton Dictée, ou Ctrl + Maj + D, démarre et termine. Le texte s’écrit dans la console, et c’est toi qui l’envoies avec Entrée. Le son reste sur ce PC et il est effacé aussitôt.')
}
function exerciseDict(){
 const fail=t=>{throw Error('Dictée : '+t)},real=send,sent=[],s=sessions.get(current),was=[s.agent,s.state,s.read,s.draft,prefs.history],keep=mic,last=op=>sent.filter(m=>m.op===op).at(-1)
 send=(op,d)=>sent.push({op,...d})
 try{
  s.agent='claude';setState(s,'idle');s.draft=''
  $('voice').click();if(!last('micState')||dict)fail('demande');freshMessage({op:'micState',ready:false,busy:false,size:583209623});if($('micBox').hidden||!$('micAsk').textContent.includes('583'))fail('proposition')
  $('micAsk').querySelector('.primary').click();if(!last('micInstall'))fail('installation');freshMessage({op:'micStep',value:37});if($('micAsk').querySelector('progress')?.value!==37)fail('avancement')
  freshMessage({op:'micState',ready:true,busy:false,size:1});if(dict)fail('départ sans clic');$('micAsk').querySelector('button').click()
  if(last('micStart')?.id!==current||!last('micStart').value.includes('path tracing')||!$('voice').textContent.startsWith('Terminer')||!$('micBox').hidden||$('micLevel').hidden)fail('départ')
  freshMessage({op:'micOn',id:current,take:takes});freshMessage({op:'micLevel',value:60});if($('micLevel').value!==60)fail('niveau')
  $('voice').click();if(!last('micStop')||!$('voice').disabled)fail('fin');freshMessage({op:'micText',id:current,value:'Refais la vue 2.'});if(last('draft')?.value!=='Refais la vue 2. ')fail('texte dans la console')
  freshMessage({op:'micDone',id:current,take:takes-1,error:''});if(!dict)fail('fin d’une autre');freshMessage({op:'micDone',id:current,take:takes,error:''});if(dict||$('voice').textContent!=='Dictée'||$('voice').disabled||!$('micCancel').hidden)fail('repos')
  $('voice').click();freshMessage({op:'micState',ready:true,busy:false,size:1});$('micCancel').click();if(dict||!last('micCancel'))fail('annuler')
  const n=sent.filter(m=>m.op==='draft').length;setState(s,'ask');putText('Oui ');if(sent.filter(m=>m.op==='draft').length!==n||s.draft!=='Oui')fail('question ouverte');s.draft=''
  freshMessage({op:'micText',id:99999,value:'Perdu ?'});if(last('copy')?.value!=='Perdu ?')fail('onglet fermé')
  freshMessage({op:'kept',value:'Gardé '});if(last('copy').value!=='Gardé')fail('client absent')
 }finally{send=real;mic=keep;dict=null;micWanted=0;showDict();$('micBox').hidden=true;s.agent=was[0];setState(s,was[1]);s.read=was[2];s.draft=was[3];prefs.history=was[4];if(was[4]===undefined)delete prefs.history;micOffers()}
}
