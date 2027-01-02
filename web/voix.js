'use strict'
// Listening to an answer, and following its text. Two kinds of voices: the natural one, a free program kept on this PC, and those of Windows.
const rates=[1,1.25,1.5,1.75,2,2.5],rateOf=()=>rates.includes(prefs.rate)?prefs.rate:1.25,rateName=r=>String(r).replace('.',',')+'×'
const frenchVoices=()=>speechSynthesis.getVoices().filter(v=>v.localService&&/^fr/i.test(v.lang)),voiceName=v=>v.name.replace(/^Microsoft /,'').replace(/ - .*/,'')
speechSynthesis.getVoices()
const naturals={estelle:'Estelle',paul:'Paul',vera:'Véra'}
// What the host says of the natural voice. step: percentage while it is downloaded.
let nat={ready:false,busy:false,size:0,step:0,error:''}
const natural=()=>nat.ready&&(!prefs.voice||/^nat:/.test(prefs.voice))?(naturals[String(prefs.voice).slice(4)]?prefs.voice.slice(4):'estelle'):''
const speaker={speak:u=>speechSynthesis.speak(u),cancel:()=>{speechSynthesis.cancel();speechSynthesis.resume()},pause:()=>speechSynthesis.pause(),resume:()=>speechSynthesis.resume()}
const sound=new Audio(),player={
 play:(data,end,fail)=>{sound.onended=end;sound.onerror=()=>fail('son illisible');sound.src='data:audio/wav;base64,'+data;sound.playbackRate=rateOf();sound.play().catch(e=>{if(e.name!=='AbortError')fail(e.message)})},
 cancel:()=>{sound.onended=sound.onerror=null;sound.pause()},pause:()=>sound.pause(),resume:()=>sound.play().catch(()=>{}),rate:r=>{sound.playbackRate=r}}

// The natural voice cannot read digits, signs or units: they are written in full before it gets the text.
const ones='zéro un deux trois quatre cinq six sept huit neuf dix onze douze treize quatorze quinze seize dix-sept dix-huit dix-neuf'.split(' '),tens=['','','vingt','trente','quarante','cinquante','soixante','soixante','quatre-vingt','quatre-vingt']
function inFull(n,end=true){
 if(n<20)return ones[n]
 if(n<100){const t=n/10|0,u=n%10+(t===7||t===9?10:0);return tens[t]+(!u?(t===8&&end?'s':''):(u===1||u===11)&&t!==8&&t!==9?' et '+ones[u]:'-'+ones[u])}
 if(n<1000){const h=n/100|0,r=n%100;return (h>1?ones[h]+' ':'')+'cent'+(h>1&&!r&&end?'s':'')+(r?' '+inFull(r,end):'')}
 if(n<1e6){const k=Math.floor(n/1000),r=n%1000;return (k>1?inFull(k,false)+' ':'')+'mille'+(r?' '+inFull(r,end):'')}
 for(const [size,name] of [[1e9,'milliard'],[1e6,'million']])if(n>=size){const k=Math.floor(n/size),r=n%size;return inFull(k)+' '+name+(k>1?'s':'')+(r?' '+inFull(r,end):'')}
}
const digits=t=>t.length>12||/^0\d/.test(t)?[...t].map(c=>ones[c]).join(' '):inFull(Number(t))
const months='janvier février mars avril mai juin juillet août septembre octobre novembre décembre'.split(' ')
const units={'%':'pour cent','go':'gigas','mo':'mégas','ko':'kilos','to':'téras','ms':'millisecondes','s':'secondes','min':'minutes','h':'heures','km':'kilomètres','m':'mètres','cm':'centimètres','mm':'millimètres','px':'pixels','°c':'degrés','°':'degrés','€':'euros','fps':'images par seconde','w':'watts'}
const herWords=/^(?:images?|vues?|versions?|erreurs?|minutes?|secondes?|heures?|étapes?|réponses?|questions?|missions?|conversations?|sessions?|lignes?|pages?|fois|voitures?|voix|phrases?|cartes?|décisions?|alertes?|lumières?|caméras?|mises?|nouvelles?|variantes?|demandes?|tâches?|équipes?|photos?|roues?)$/i
function sayNumbers(text){
 const date=(y,m,d)=>(Number(d)===1?'premier':inFull(Number(d)))+' '+months[m-1]+' '+inFull(Number(y)),hour=(h,m)=>inFull(Number(h)).replace(/un$/,'une')+' heure'+(h>1?'s':'')+(Number(m)?' '+inFull(Number(m)):'')
 return text.replace(/[\u00a0\u202f]/g,' ')
  .replace(/\b(\d{4})-(0[1-9]|1[0-2])-(0[1-9]|[12]\d|3[01])(?!\d)/g,(_,y,m,d)=>date(y,m,d)).replace(/\b(0?[1-9]|[12]\d|3[01])\/(0?[1-9]|1[0-2])\/(\d{4})\b/g,(_,d,m,y)=>date(y,m,d))
  .replace(/\b([01]?\d|2[0-3])(?:\s?h\s?|:)([0-5]\d)(?::[0-5]\d)?(?![\d:])/g,(_,h,m)=>hour(h,m))
  .replace(/\b\d{1,3}(?: \d{3})+(?!\d)/g,t=>t.replace(/ /g,''))
  .replace(/\bv(?=\d)/gi,'version ').replace(/\b1er\b/g,'premier').replace(/\b1re\b/g,'première').replace(/\b(\d+)(?:e|ème)\b/g,(_,n)=>inFull(Number(n)).replace(/e$/,'').replace(/cinq$/,'cinqu').replace(/neuf$/,'neuv')+'ième')
  .replace(/(\d)\s?[x×]\s?(?=\d)/g,'$1 par ').replace(/(\d)\s?×/g,'$1 fois').replace(/×\s?(?=\d)/g,'fois ').replace(/(\d)\s?[-–]\s?(?=\d)/g,'$1 à ').replace(/(\d)\s?\/\s?(?=\d)/g,'$1 sur ').replace(/(^|\s)[-−](?=\d)/g,'$1moins ')
  .replace(/(\d)\s?(%|°C|°|€|(?:Go|Mo|Ko|To|ms|min|fps|km|cm|mm|px|[smhW])(?![\p{L}\p{N}]))/giu,(_,n,u)=>n+' '+units[u.toLowerCase()])
  .replace(/\d+(?:\.\d+)+/g,t=>t.split('.').map(digits).join(' point ')).replace(/(\d+),(\d+)/g,(_,a,b)=>digits(a)+' virgule '+digits(b))
  .replace(/(\p{L})?(\d+)(?:(\p{L})|( )(\p{L}+))?/gu,(_,before,n,stuck,gap,word)=>{let t=digits(n);if(word&&herWords.test(word))t=t.replace(/un$/,'une');return (before?before+' ':'')+t+(stuck?' '+stuck:word?gap+word:'')})
  .replace(/\+/g,' plus ').replace(/=/g,' égale ').replace(/&/g,' et ').replace(/[~≈]/g,' environ ').replace(/%/g,' pour cent').replace(/[\/\\]/g,' ').replace(/[#*_<>^`]/g,' ')
  .replace(/\bIA\b/g,'I A').replace(/\bOK\b/g,'okay').replace(/\bK\b/g,'ka').replace(/\s+([,.])/g,'$1').replace(/\s+/g,' ').trim()
}

// A path is said by its last name, without its separators.
const sayPath=p=>p.replace(/[\\/]+$/,'').split(/[\\/]/).pop().replace(/\.(\w{1,6})$/,' $1').replace(/_/g,' ')
const plainText=t=>t.replace(/`([A-Za-z]:[\\/][^`]*)`/g,(_,p)=>sayPath(p)).replace(/`([^`]*)`/g,(_,c)=>/^[^\\]*\\[^\\]/.test(c)&&!/[{}()=;]/.test(c)?sayPath(c):c).replace(/!?\[([^\]]*)\]\([^)]*\)/g,'$1').replace(/https?:\/\/(?:www\.)?([^\s/)]+)\S*/g,'lien vers $1')
 .replace(/[A-Za-z]:[\\/][^\s"|*<>]+/g,sayPath).replace(/[^\s\\"«(]+\\[^\s"»)]+/g,sayPath).replace(/<\/?[a-z][^>]*>/gi,'').replace(/\*\*|__|~~/g,'').replace(/([\p{L}\p{N}])_(?=[\p{L}\p{N}])/gu,'$1 ').replace(/(^|\s)\*(\S[^*]*)\*/g,'$1$2').replace(/\p{Extended_Pictographic}|\uFE0F/gu,'').replace(/\s*(→|·|—|\|)\s*/g,', ').replace(/\s+/g,' ').trim()
// What is heard, one sentence per passage: no Markdown, no code, tables row by row. look: title, item or text; block: the paragraph it belongs to.
function spokenParts(text){
 const out=[];let block=0
 const put=(t,look)=>out.push({t,look,block}),add=(t,look)=>{
  t=plainText(t);if(!/[\p{L}\p{N}]/u.test(t))return
  if(!/[.!?…:;]$/.test(t))t+='.'
  // A very short sentence goes with the next one.
  block++;let part='';for(const one of t.match(/[^.!?…]+(?:[.!?…]+(?=\s|$)|[.!?…]+|$)\s*/g)||[t]){if(part&&/\s$/.test(part)&&part.length>=24){put(part.trim(),look);part=''}part+=one}
  if(part.trim())put(part.trim(),look)
 }
 const hidden=()=>{block++;put('Bloc de code, à voir à l’écran.','item')}
 let code=null
 for(const line of text.split(/\r?\n/)){
  if(/^\s*(```|~~~)/.test(line)){if(code){if(code.length===1&&/^\s*[A-Za-z]:[\\/]/.test(code[0]))add('`'+code[0].trim()+'`','item');else if(code.some(l=>l.trim()))hidden();code=null}else code=[];continue}
  if(code){code.push(line);continue}
  if(/^\s*\|/.test(line)){if(!/^[\s|:-]+$/.test(line)){const cells=line.trim().replace(/^\||\|$/g,'').split('|').map(c=>c.trim()).filter(Boolean);add(cells.length===2?cells.join(' : '):cells.join(', '),'item')}continue}
  if(/^\s*([-*_])(\s*\1){2,}\s*$/.test(line))continue
  add(line.replace(/^\s*(?:>\s*)*(?:#{1,6}\s+|[-*+]\s+(?:\[[ x]\]\s+)?)?/i,''),/^\s*#{1,6}\s/.test(line)?'title':/^\s*(?:[-*+]|\d+[.)])\s/.test(line)?'item':'text')
 }
 if(code?.some(l=>l.trim()))hidden()
 return out
}

// key: the answers of the host that belong to this reading. wait: the sound of the current passage is being made.
let reading=null,readKey=0
function showReading(){
 const r=reading;$('listen').textContent=r?'Arrêter':'Écouter';$('reader').hidden=!r;if(!r)return
 $('readTitle').textContent=r.title;$('readAbout').textContent=r.about
 $('playPause').textContent=r.paused?'Reprendre':'Pause';$('playBack').disabled=!r.at;$('playNext').disabled=r.at>=r.parts.length-1;$('playRate').textContent=rateName(rateOf());$('readAt').textContent=(Math.min(r.at,r.parts.length-1)+1)+' / '+r.parts.length
 const box=$('readText')
 if(box.dataset.key!==String(r.key)){
  box.dataset.key=r.key;box.replaceChildren();let p=null,block=-1
  r.parts.forEach((v,i)=>{if(v.block!==block){block=v.block;p=el('p',box);p.className=v.look}const b=el('span',p,v.t+' ');b.tabIndex=0;b.setAttribute('role','button');b.title='Lire à partir d’ici';b.onclick=()=>readFrom(i);b.onkeydown=e=>{if(e.key==='Enter'||e.key===' '){e.preventDefault();readFrom(i)}}})
  box.scrollTop=0
 }
 box.querySelectorAll('span').forEach((b,i)=>{b.className=i===r.at?'now':i<r.at?'past':'';if(i===r.at)b.setAttribute('aria-current','true');else b.removeAttribute('aria-current')})
 const now=box.querySelector('.now');if(now&&r.seen!==r.at){r.seen=r.at;box.scrollTo({top:now.offsetTop-box.clientHeight*.35,behavior:matchMedia('(prefers-reduced-motion: reduce)').matches?'auto':'smooth'})}
 showOffer($('readOffer'))
}
// The natural voice is only downloaded on a click.
function showOffer(box){
 const key=JSON.stringify([nat.ready,nat.busy,nat.step,nat.error]);if(box.dataset.key===key)return
 box.dataset.key=key;box.replaceChildren();box.hidden=nat.ready;if(nat.ready)return
 if(nat.busy){el('span',box,'Téléchargement de la voix naturelle…');const g=el('progress',box);g.max=100;g.value=nat.step;el('b',box,nat.step+' %');return}
 el('span',box,nat.error||'Tu entends une voix de Windows.').className=nat.error?'bad':''
 btn(box,'Installer la voix naturelle ('+Math.round((nat.size||248e6)/1e6)+' Mo)',()=>{nat={...nat,busy:true,step:0,error:''};offers();send('natInstall')},'primary')
}
function offers(){showOffer($('readOffer'));if($('voiceOffer'))showOffer($('voiceOffer'))}
function voiceMessage(m){
 if(m.op==='natStep'){nat.step=m.value;offers();return true}
 if(m.op==='natState'){
  const came=nat.busy&&m.ready&&!m.busy;nat={ready:m.ready,busy:m.busy,size:m.size,step:m.busy?nat.step:0,error:m.error||''}
  if(came){prefs.voice='nat:estelle';persist();$('status').textContent='La voix naturelle est installée.';if(reading)changeVoice()}
  offers();if(panel.open&&section==='Réglages'&&$('readVoix')&&came)fillVoices();return true
 }
 if(m.op==='natSound'){
  const r=reading;if(!r||m.id!==r.key)return true
  delete r.asked[m.x]
  if(m.error){if(m.x===r.at){stopReading();error('La lecture s’est arrêtée. '+m.error)}return true}
  r.sounds[m.x]=m.sound;if(m.x===r.at&&r.wait&&!r.paused)readPart();return true
 }
 return false
}
function stopReading(){if(!reading)return;reading=null;speaker.cancel();player.cancel();showReading()}
function readPart(){
 const r=reading;if(!r)return
 if(r.at>=r.parts.length)return stopReading()
 const n=++r.n,mine=()=>reading===r&&r.n===n,next=()=>{if(mine()){r.at++;readPart()}},fail=why=>{if(mine()){stopReading();error('La lecture s’est arrêtée ('+why+').')}}
 r.paused=false;r.nat=natural()
 if(r.nat){
  // The next passages are made while this one is heard.
  for(const i of [r.at,r.at+1,r.at+2])if(i<r.parts.length&&!r.sounds[i]&&!r.asked[i]){r.asked[i]=true;send('natSay',{id:r.key,x:i,name:r.nat,value:sayNumbers(r.parts[i].t)})}
  r.wait=!r.sounds[r.at];if(!r.wait)player.play(r.sounds[r.at],next,fail)
  return showReading()
 }
 const voices=frenchVoices(),u=new SpeechSynthesisUtterance(r.parts[r.at].t)
 u.voice=voices.find(v=>v.name===prefs.voice)||voices[0]||null;u.lang='fr-FR';u.rate=rateOf();r.u=u;u.onend=next;u.onerror=e=>fail(e.error)
 speaker.speak(u);showReading()
}
function readAloud(id,text,title,about){
 const parts=spokenParts(text||'');stopReading()
 if(!parts.length)return error('Aucune réponse à écouter dans cet onglet pour l’instant.')
 if(!natural()&&!frenchVoices().length)return error('Aucune voix française sur ce PC. Installe la voix naturelle dans Réglages > Écouter les réponses.')
 reading={id,key:++readKey,title:title||'Lecture',about:about||'',parts,at:0,n:0,paused:false,wait:false,sounds:{},asked:{}};readPart()
}
// Only the last message of this tab, never the ones before.
function readAnswer(m){
 const s=sessions.get(m.id),when=m.date?new Date(m.date):null
 readAloud(m.id,m.value,s?.label.textContent,(s?.state==='busy'?'Son dernier message, il travaille encore':'Sa dernière réponse, seule')+(when&&!isNaN(when)?' · '+when.toLocaleTimeString('fr-FR',{hour:'2-digit',minute:'2-digit'}):''))
}
// Another passage, or another voice: the current one is cut.
function readFrom(at){const r=reading;if(!r)return;r.n++;speaker.cancel();player.cancel();r.at=Math.max(0,at);readPart()}
function changeVoice(){const r=reading;if(!r)return;r.key=++readKey;r.sounds={};r.asked={};r.seen=-1;readFrom(r.at)}
function setRate(v){prefs.rate=v;persist();if(reading){if(reading.nat){player.rate(v);showReading()}else readFrom(reading.at)}}
$('listen').onclick=()=>{
 if(reading)return stopReading()
 const s=sessions.get(current);if(!s||s.agent==='cmd')return error('Ouvre un onglet Claude ou Codex pour écouter sa réponse.')
 send('natState');send('listen',{id:current})
}
$('readClose').onclick=()=>stopReading()
$('playPause').onclick=()=>{
 const r=reading;if(!r)return
 r.paused=!r.paused
 if(!r.nat)speaker[r.paused?'pause':'resume']();else if(r.paused)player.pause();else if(r.wait)return readPart();else player.resume()
 showReading()
}
$('playBack').onclick=()=>readFrom(reading?.at-1)
$('playNext').onclick=()=>readFrom(reading?.at+1)
$('playRate').onclick=()=>setRate(rates[(rates.indexOf(rateOf())+1)%rates.length])
function fillVoices(){
 const s=$('readVoix');s.replaceChildren();const add=(v,t)=>{el('option',s,t).value=v},list=frenchVoices()
 if(nat.ready)for(const [v,t] of Object.entries(naturals))add('nat:'+v,t+', naturelle')
 for(const v of list)add(v.name,voiceName(v)+', Windows')
 s.value=natural()?'nat:'+natural():(list.find(v=>v.name===prefs.voice)||list[0])?.name||''
}
function voiceOptions(){
 el('h3',body,'Écouter les réponses')
 const line=row(),pick=name=>{const l=el('label',line,name),s=el('select',line);s.id='read'+name;l.htmlFor=s.id;return s}
 const voices=pick('Voix');fillVoices();voices.onchange=()=>{prefs.voice=voices.value;persist();if(reading)changeVoice()}
 const speed=pick('Vitesse');for(const r of rates)el('option',speed,rateName(r)).value=r;speed.value=rateOf();speed.onchange=()=>setRate(Number(speed.value))
 btn(line,'Essayer',()=>readAloud(0,'Les deux rendus sont prêts. Il te reste 1 image à valider, celle du phare vu de près.','Essai de la voix'))
 el('div',body).id='voiceOffer';showOffer($('voiceOffer'));send('natState')
 el('small',body,'Le bouton Écouter, en bas d’une session, lit la dernière réponse de l’onglet et affiche le texte à suivre. Tout se fait sur ce PC, le texte n’est envoyé nulle part. Les blocs de code sont annoncés sans être lus.')
}
function exerciseVoice(){
 const fail=t=>{throw Error('Lecture : '+t)}
 const got=spokenParts('## Résultat ✅\n\nLe rendu est **prêt** : `D:\\Projets\\Phare\\01_Vue_large.png`\n- [Voir](https://exemple.fr/a) la version 0.11.6\n\n| Vue | État |\n|---|---|\n| Soir | à valider |\nDans `Essais\\Soir B\\vue_02.jpg`, voir Rendus\\Final_gris.\n```js\nlet x=1\n```\n---\nFin → suite').map(v=>v.t).join('|')
 if(got!=='Résultat.|Le rendu est prêt : 01 Vue large png.|Voir la version 0.11.6.|Vue : État.|Soir : à valider.|Dans vue 02 jpg, voir Final gris.|Bloc de code, à voir à l’écran.|Fin, suite.')fail(got)
 const long=spokenParts('Une phrase assez longue pour compter dans le total. '.repeat(20));if(long.length!==20||new Set(long.map(v=>v.block)).size!==1)fail('découpage '+long.length)
 if(spokenParts('\n---\n').length)fail('vide')
 for(const [from,to] of [['Version 0.13.0, le 2027-01-02 à 12:16.','Version zéro point treize point zéro, le deux janvier deux mille vingt-sept à douze heures seize.'],['41 s, 4 096 échantillons, 85 %, 21,5 Go.','quarante et une secondes, quatre mille quatre-vingt-seize échantillons, quatre-vingt-cinq pour cent, vingt et un virgule cinq gigas.'],['3840×2160 en 4K, 1 image, la 2e sur 80.','trois mille huit cent quarante par deux mille cent soixante en quatre ka, une image, la deuxième sur quatre-vingts.']])if(sayNumbers(from)!==to)fail(sayNumbers(from))
 const keep={...speaker},keepPlayer={...player},was=nat,rate=prefs.rate,voice=prefs.voice,said=[],real=send,sent=[];send=(op,d)=>sent.push({op,...d})
 Object.assign(speaker,{speak:u=>said.push(u),cancel:()=>{},pause:()=>said.push('pause'),resume:()=>said.push('reprise')});Object.assign(player,{play:(data,end)=>said.push({data,end}),cancel:()=>{},pause:()=>said.push('pause'),resume:()=>said.push('reprise'),rate:v=>said.push(v)})
 const one=sessions.get(current),agent=one.agent,lit=()=>$('readText').querySelector('.now')?.textContent.trim()
 const three='Voici la première phrase du texte. Voici la deuxième phrase du texte.\n- Voici la troisième phrase du texte.',listen=()=>freshMessage({op:'listen',id:current,value:three,date:'2027-01-02T11:16:00Z'})
 try{
  delete prefs.rate;delete prefs.voice;one.agent='claude';$('listen').click();if(sent.at(-1)?.op!=='listen')fail('demande')
  if(frenchVoices().length){
   nat={ready:false,busy:false,size:248300000,step:0,error:''};listen()
   if(!said[0]?.text.includes('première')||said[0].rate!==1.25||$('reader').hidden||$('listen').textContent!=='Arrêter'||!lit().includes('première')||$('readText').querySelectorAll('p').length!==2)fail('départ')
   said[0].onend();if(!said[1].text.includes('deuxième')||!lit().includes('deuxième'))fail('suite');$('playPause').click();if(said[2]!=='pause'||$('playPause').textContent!=='Reprendre')fail('pause')
   $('playRate').click();if(!said[3].text.includes('deuxième')||said[3].rate!==1.5)fail('vitesse');said[1].onend();if(said.length!==4)fail('ancien passage')
   const offer=$('readOffer').querySelector('button');if(!offer||!offer.textContent.includes('248'))fail('proposition');offer.click();if(sent.at(-1).op!=='natInstall')fail('installation')
   freshMessage({op:'natStep',value:42});if($('readOffer').querySelector('progress')?.value!==42)fail('avancement')
   freshMessage({op:'natState',ready:true,busy:false,size:1});if(prefs.voice!=='nat:estelle'||!$('readOffer').hidden||sent.at(-1).op!=='natSay')fail('voix installée')
   stopReading()
  }
  nat={ready:true,busy:false,size:1,step:0,error:''};prefs.voice='nat:paul';said.length=sent.length=0;listen()
  const key=sent[0]?.id,asked=sent.filter(m=>m.op==='natSay');if(asked.length!==3||asked[0].name!=='paul'||said.length)fail('sons demandés');freshMessage({op:'natSound',id:key,x:1,sound:'B'});if(said.length)fail('ordre')
  freshMessage({op:'natSound',id:key,x:0,sound:'A'});if(said[0]?.data!=='A')fail('premier son');said[0].end();if(said[1]?.data!=='B'||!lit().includes('deuxième'))fail('enchaînement')
  $('playPause').click();$('playPause').click();if(said[2]!=='pause'||said[3]!=='reprise')fail('pause naturelle');$('playRate').click();if(typeof said[4]!=='number')fail('vitesse en direct')
  $('playNext').click();if(!lit().includes('troisième')||said.length!==5)fail('attente du son');$('playPause').click();freshMessage({op:'natSound',id:key,x:2,sound:'C'});if(said.at(-1)?.data==='C')fail('pause respectée');$('playPause').click();if(said.at(-1)?.data!=='C')fail('reprise')
  $('readText').querySelector('span').click();if(!lit().includes('première')||said.at(-1)?.data!=='A')fail('clic sur une phrase');said.at(-1).end();said.at(-1).end();said.at(-1).end();if(reading||!$('reader').hidden)fail('fin')
  listen();freshMessage({op:'natSound',id:key,x:0,sound:'vieux'});if(said.at(-1).data==='vieux')fail('ancienne lecture');$('voice').click();if(reading)fail('dictée');micWanted=0
 }finally{stopReading();Object.assign(speaker,keep);Object.assign(player,keepPlayer);nat=was;prefs.rate=rate;prefs.voice=voice;if(rate===undefined)delete prefs.rate;if(voice===undefined)delete prefs.voice;one.agent=agent;send=real;offers()}
}
