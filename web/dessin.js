'use strict'
// Comments on a render: a zone, an arrow or a free line, each with its note. Kept in thousandths of the width of the picture: the original file never changes.
const inkColors=[['#ff3b30','Rouge'],['#ffd60a','Jaune'],['#32d5ff','Bleu'],['#ffffff','Blanc']],inkTools=[['round','Entourer'],['arrow','Flèche'],['pen','Crayon']]
const ink={on:false,tool:'round',edit:null,color:0,thick:false,to:0,files:new Map(),now:null,wait:''}
const inkOf=file=>ink.files.get(file.toLowerCase())||[]
const inkFile=()=>shots?.groups.length?shotFile(shots.groups[shots.at].items[shots.n]):''
function inkTabs(){
 const all=[...sessions.values()].filter(s=>!s.ended&&s.agent!=='cmd'),mine=s=>s.path===shots?.path
 return [...all.filter(mine),...all.filter(s=>!mine(s))]
}
function inkTo(tabs){return tabs.find(s=>s.id===ink.to)||tabs.find(s=>s.id===current&&s.path===shots.path)||tabs[0]}
function inkLines(tool,p){
 if(tool==='pen')return [p]
 const [a,b]=p,c=p.at(-2),d=p.at(-1)
 if(tool==='round'){const out=[],x=(a+c)/2,y=(b+d)/2;for(let i=0;i<=72;i++)out.push(x+(c-a)/2*Math.cos(i*Math.PI/36),y+(d-b)/2*Math.sin(i*Math.PI/36));return [out]}
 const far=Math.hypot(c-a,d-b),head=Math.min(far*.5,Math.max(far*.16,ink.now?.w*4||8)),turn=Math.atan2(d-b,c-a),tip=k=>[c-head*Math.cos(turn+k),d-head*Math.sin(turn+k)]
 return [[a,b,c,d],[...tip(.5),c,d,...tip(-.5)]]
}
// The size of the picture on the page, before the zoom.
function inkPlace(){
 const box=$('shotBig'),img=box?.querySelector('img'),r=img?.naturalWidth/img?.naturalHeight;if(!r)return null
 const w=Math.min(box.clientWidth,box.clientHeight*r);return {w,h:w/r,left:(box.clientWidth-w)/2,top:(box.clientHeight-w/r)/2,high:1000/r}
}
function inkPoint(e){
 const at=inkPlace(),r=$('shotBig').getBoundingClientRect(),z=shots.zoom,put=(v,most)=>Math.round(Math.min(most,Math.max(0,v))*100)/100
 return [put(((e.clientX-r.left-z.x)/z.z-at.left)/at.w*1000,1000),put(((e.clientY-r.top-z.y)/z.z-at.top)/at.w*1000,at.high)]
}
// The place of each note: under its zone, or wherever it hides no other note.
const inkPen=document.createElement('canvas').getContext('2d')
function inkBox(s){
 const all=s.t==='arrow'?s.l[0].slice(0,4):s.l.flat(),x=all.filter((v,i)=>!(i%2)),y=all.filter((v,i)=>i%2);return {x:Math.min(...x),y:Math.min(...y),r:Math.max(...x),b:Math.max(...y)}
}
function inkLabels(list,high){
 const out=[];let n=0
 for(const s of list){
  const text=(s.note||'').trim();if(!text)continue
  const size=s.s||16,pad=size*.55,line=size*1.3,rows=[''];inkPen.font='600 100px "Segoe UI"';const wide=t=>inkPen.measureText(t).width*size/100
  for(const w of (++n+'. '+text).split(/\s+/)){const more=rows.at(-1)?rows.at(-1)+' '+w:w;if(rows.at(-1)&&wide(more)>size*17)rows.push(w);else rows[rows.length-1]=more}
  const w=Math.min(1000,Math.max(...rows.map(wide))+pad*2),h=rows.length*line+pad*1.2,b=inkBox(s),gap=size*.6,mid=(b.x+b.r)/2,tail=s.t==='arrow'
  // An arrow carries its note at its start, away from what it shows.
  const from=tail?{x:s.l[0][0],y:s.l[0][1]}:null,up=tail&&s.l[0][1]<s.l[0][3]
  const places=tail?[[from.x-w/2,up?from.y-h-gap:from.y+gap],[from.x-w/2,up?from.y+gap:from.y-h-gap],[from.x-w-gap,from.y-h/2],[from.x+gap,from.y-h/2]]:[[mid-w/2,b.b+gap],[mid-w/2,b.y-h-gap],[b.r+gap,(b.y+b.b-h)/2],[b.x-w-gap,(b.y+b.b-h)/2]]
  const keep=([x,y])=>({x:Math.max(0,Math.min(1000-w,x)),y:Math.max(0,Math.min(high-h,y))}),moved=([x,y])=>{const k=keep([x,y]);return Math.abs(k.x-x)*.3+Math.abs(k.y-y)*3},hit=p=>out.some(o=>p.x<o.x+o.w&&p.x+w>o.x&&p.y<o.y+o.h&&p.y+h>o.y)
  const best=places.map(p=>({at:keep(p),bad:moved(p)+(hit(keep(p))?1e4:0)})).sort((a,b)=>a.bad-b.bad)[0].at
  out.push({...best,w,h,s:size,pad,line,t:rows,c:s.c,of:s,n})
 }
 return out
}
function inkSvg(tag,parent,o){const e=document.createElementNS('http://www.w3.org/2000/svg',tag);for(const k in o)e.setAttribute(k,o[k]);parent.append(e);return e}
// The field of a note, beside its zone. What is typed is kept at once.
function inkNote(s){
 $('inkNote')?.remove();ink.edit=s;if(!s||!$('inkOver'))return inkShow()
 const box=el('div',$('shotBig')),t=el('input',box);box.id='inkNote';t.id='inkText';t.maxLength=200;t.placeholder='Ta note, par exemple : arbre ici';t.setAttribute('aria-label','Note de cette zone');t.value=s.note||''
 t.oninput=()=>{s.note=t.value;inkShow()};t.onkeydown=e=>{if(e.key==='Enter'){e.preventDefault();e.stopPropagation();inkNote(null)}}
 btn(box,'Dicter',()=>toggleDict()).id='inkMic'
 btn(box,'OK',()=>inkNote(null),'primary');btn(box,'Supprimer',()=>{const f=inkFile().toLowerCase(),l=inkOf(f).filter(v=>v!==s);if(l.length)ink.files.set(f,l);else ink.files.delete(f);inkNote(null)},'plain').title='Retirer ce dessin et sa note'
 for(const k of ['pointerdown','dblclick','wheel'])box.addEventListener(k,e=>e.stopPropagation())
 showDict();inkShow();t.focus()
}
function inkMove(){
 const box=$('inkNote'),at=inkPlace(),s=ink.edit;if(!box||!at||!s)return
 const b=inkBox(s),z=shots.zoom,k=at.w/1000,sx=v=>z.x+(at.left+v*k)*z.z,sy=v=>z.y+(at.top+v*k)*z.z,pane=$('shotBig'),w=box.offsetWidth,h=box.offsetHeight
 let top=sy(b.b)+10;if(top+h>pane.clientHeight-8)top=sy(b.y)-h-10
 box.style.left=Math.max(8,Math.min(pane.clientWidth-w-8,sx((b.x+b.r)/2)-w/2))+'px';box.style.top=Math.max(8,Math.min(pane.clientHeight-h-8,top))+'px'
}
// What has been dictated goes to its note, even if another one is open now.
function inkSay(s,text){
 s.note=((s.note||'').trim()+' '+text.trim().replace(/\.$/,'')).trim().slice(0,200);if(ink.edit===s&&$('inkText'))$('inkText').value=s.note;inkShow()
}
// The same notes in words, with the place of each zone in the picture.
function inkWords(list,high){
 const pc=(v,m)=>Math.round(v/m*100)
 return inkLabels(list,high).map(({of:s,n})=>{
  const b=inkBox(s),where=s.t==='arrow'?'flèche vers x '+pc(s.l[0][2],1000)+' %, y '+pc(s.l[0][3],high)+' %':'zone x '+pc(b.x,1000)+'-'+pc(b.r,1000)+' %, y '+pc(b.y,high)+'-'+pc(b.b,high)+' %'
  return n+'. '+s.note.trim().replace(/\s+/g,' ')+' ['+where+']'
 }).join(' ; ')
}
function inkShow(){
 const svg=$('inkOver'),at=inkPlace();if(!svg||!at)return
 svg.setAttribute('viewBox','0 0 1000 '+at.high);svg.replaceChildren()
 // A dark edge keeps each color visible on any picture.
 for(const s of [...inkOf(inkFile()),...(ink.now?[ink.now]:[])])for(const edge of [1,0])for(const l of s.l){
  const pts=l.length<4?[...l,l[0]+.01,l[1]]:l;inkSvg('polyline',svg,{points:pts.join(' '),stroke:edge?'#000':s.c,'stroke-opacity':edge?.5:1,'stroke-width':edge?s.w*1.6:s.w})
 }
 for(const n of inkLabels(inkOf(inkFile()),at.high)){
  if(n.of===ink.edit)continue
  inkSvg('rect',svg,{x:n.x,y:n.y,width:n.w,height:n.h,rx:n.s*.35,fill:'#14161b','fill-opacity':.92,stroke:n.c,'stroke-width':n.s*.12})
  n.t.forEach((t,i)=>inkSvg('text',svg,{x:n.x+n.pad,y:n.y+n.pad*.6+n.line*i+n.s,'font-size':n.s}).textContent=t)
 }
 inkMove();inkButtons()
}
function inkButtons(){
 if(!$('inkBar'))return
 const some=inkOf(inkFile()).length>0;$('inkUndo').disabled=$('inkClear').disabled=!some
 $('inkSend').disabled=!some||!!ink.wait||!inkTabs().length;$('inkSend').textContent=ink.wait?'Préparation…':'Envoyer dans la discussion'
}
function inkPage(top,big,file){
 $('shots').classList.toggle('drawing',ink.on);ink.edit=null
 if(!ink.on){
  const b=btn(top,inkOf(file).length?'Reprendre les notes':'Annoter',()=>{ink.on=true;shots.both=false;drawShots()});b.id='inkOn';b.title='Entourer une zone, écrire une note, puis envoyer l’image dans la discussion';top.children[0].after(b);return
 }
 for(const b of top.querySelectorAll('button'))b.hidden=true
 btn(top,'Quitter',()=>{ink.on=false;drawShots()}).id='inkOff'
 const bar=document.createElement('div');bar.id='inkBar';bar.className='row';top.after(bar)
 const pick=(name,on,use)=>{const b=btn(bar,name,()=>{use();drawBar()},on()?'active':'');b.inkOn=on;b.setAttribute('aria-pressed',on());return b},drawBar=()=>{for(const b of bar.children)if(b.inkOn){b.classList.toggle('active',b.inkOn());b.setAttribute('aria-pressed',b.inkOn())}}
 for(const [id,name] of inkTools)pick(name,()=>ink.tool===id,()=>ink.tool=id)
 inkColors.forEach(([c,name],i)=>{const b=pick('',()=>ink.color===i,()=>ink.color=i);b.className+=' inkColor';b.style.setProperty('--ink',c);b.title=name;b.setAttribute('aria-label',name)})
 pick('Trait épais',()=>ink.thick,()=>ink.thick=!ink.thick)
 const undo=btn(bar,'Annuler',inkUndo,'plain');undo.id='inkUndo';undo.title='Retirer la dernière zone et sa note • Ctrl + Z'
 btn(bar,'Tout effacer',()=>{ink.files.delete(file.toLowerCase());inkShow()},'plain').id='inkClear'
 el('span',bar).className='spacer'
 const tabs=inkTabs(),to=tabs.length?inkTo(tabs):null
 if(tabs.length>1){const s=el('select',bar);s.id='inkTo';s.setAttribute('aria-label','Discussion qui reçoit l’image');for(const t of tabs)el('option',s,t.label.textContent).value=t.id;s.value=to.id;s.onchange=()=>ink.to=+s.value}
 else el('small',bar,to?to.label.textContent:'Ouvre une session pour envoyer l’image.')
 btn(bar,'Envoyer dans la discussion',inkSend,'primary').id='inkSend'
 const svg=document.createElementNS('http://www.w3.org/2000/svg','svg');svg.id='inkOver';big.append(svg)
 svg.onpointerdown=e=>{
  if(e.button||!inkPlace())return
  e.preventDefault();e.stopPropagation();const p=inkPoint(e),on=inkLabels(inkOf(file),inkPlace().high).find(n=>p[0]>=n.x&&p[0]<=n.x+n.w&&p[1]>=n.y&&p[1]<=n.y+n.h);if(on)return inkNote(on.of)
  if(ink.edit)inkNote(null);svg.setPointerCapture(e.pointerId);ink.now={c:inkColors[ink.color][0],w:Math.max(1.4,(ink.thick?9:4)/(inkPlace().w*shots.zoom.z)*1000),tool:ink.tool,p,l:[p]}
  inkShow()
 }
 svg.onpointermove=e=>{
  const n=ink.now;if(!n)return
  e.stopPropagation();const all=e.getCoalescedEvents?.()||[];for(const one of all.length?all:[e]){const q=inkPoint(one);if(n.tool!=='pen')n.p=[n.p[0],n.p[1],...q];else if(Math.hypot(q[0]-n.p.at(-2),q[1]-n.p.at(-1))>.4)n.p.push(...q)}
  n.l=inkLines(n.tool,n.p);inkShow()
 }
 svg.onpointerup=e=>{
  const n=ink.now;if(!n)return
  e.stopPropagation();ink.now=null
  const b=inkBox({l:n.l}),moved=Math.hypot(b.r-b.x,b.b-b.y)>2
  // A click in a zone opens its note again. Elsewhere it does nothing.
  if(!moved){const [x,y]=n.p,old=inkOf(file).filter(s=>{const k=inkBox(s);return x>=k.x&&x<=k.r&&y>=k.y&&y<=k.b}).at(-1);return old?inkNote(old):inkShow()}
  const s={t:n.tool,c:n.c,w:Math.round(n.w*100)/100,s:Math.max(13,Math.min(24,16/(inkPlace().w*shots.zoom.z)*1000)),note:'',l:n.l.map(l=>l.map(v=>Math.round(v*100)/100))}
  ink.files.set(file.toLowerCase(),[...inkOf(file),s]);inkNote(s)
 }
 svg.onpointercancel=()=>{ink.now=null;inkShow()};svg.ondblclick=e=>e.stopPropagation();svg.oncontextmenu=e=>e.preventDefault()
 big.addEventListener('load',inkShow,true);inkShow();inkButtons()
}
function inkUndo(){const f=inkFile().toLowerCase(),l=ink.files.get(f);if(l){l.pop();if(!l.length)ink.files.delete(f);inkNote(null)}}
function inkKey(e){
 if(!ink.on||!inPage()||section!=='Rendus')return false
 if(e.key==='Escape'&&$('menu').hidden&&ink.edit){inkNote(null);return true}
 if(e.key==='Escape'&&$('menu').hidden){ink.on=false;ink.now=null;drawShots();return true}
 if(e.ctrlKey&&!e.altKey&&!e.shiftKey&&e.key.toLowerCase()==='z'&&!/INPUT|TEXTAREA/.test(document.activeElement?.tagName)){inkUndo();return true}
 return false
}
function inkSend(){
 const file=inkFile(),l=inkOf(file),tabs=inkTabs();if(!l.length||ink.wait||!tabs.length)return
 const high=inkPlace()?.high;if(!high)return error('L’image n’est pas encore affichée. Réessaie dans un instant.')
 if(ink.edit)inkNote(null);if(dict?.note)return error('La dictée n’est pas finie. Attends que la note soit écrite.')
 const notes=inkLabels(l,high),num=v=>Math.round(v*100)/100;ink.words=inkWords(l,high);ink.wait=file;inkButtons()
 send('ink',{path:shots.path,value:file,id:inkTo(tabs).id,data:JSON.stringify(l.map(s=>{const n=notes.find(n=>n.of===s);return {c:s.c,w:s.w,l:s.l,n:n?{x:num(n.x),y:num(n.y),w:num(n.w),h:num(n.h),s:num(n.s),left:num(n.pad),first:num(n.pad*.6+n.s),line:num(n.line),t:n.t}:null}}))})
}
function inked(m){
 ink.wait='';inkButtons()
 if(m.error)return error(m.error)
 const s=sessions.get(m.id);if(!s||s.ended){send('copy',{value:m.file});return error('La discussion est fermée. Le chemin de ton dessin est copié : colle-le avec Ctrl + V.')}
 // The page opens again on the same picture.
 ink.files.delete(m.value.toLowerCase());ink.on=false;shotWanted=m.value
 if(panel.open)panel.close()
 if(current!==s.id)activate(s.id)
 putImage(s,m.file,'Mes annotations sur `'+m.value+'` : '+(ink.words?ink.words+'. ':''));s.term.focus()
}
// The picture goes in alone, so that the client attaches it; the text comes after.
function putImage(s,file,text){
 if(s.state==='ask'){(s.pictures||=[]).push([file,text]);news(s.label.textContent+' attend ta réponse : ton image sera ajoutée dans sa console juste après.');return}
 send('inkPaste',{id:s.id,value:file,data:text})
}
function exerciseInk(){
 const fail=t=>{throw Error('Dessin : '+t)},real=send,sent=[],s=sessions.get(current),was=[s.agent,s.state,s.read],last=op=>sent.filter(m=>m.op===op).at(-1),d=meta(p),kept=[d.gallery,d.activeRender,d.renderSeen],sets=shotSets.get(p.path)
 send=(op,x)=>sent.push({op,...x})
 try{
  s.agent='claude';setState(s,'idle');const folder=p.path+'\\Images',file=folder+'\\Vue.png';d.gallery=folder;delete d.activeRender;shotSets.set(p.path,[])
  openPage('Rendus',p);freshMessage({op:'shots',path:p.path,value:folder,files:[{file:'Vue.png',date:2},{file:'Autre.png',date:1}]});showFile(file)
  $('inkOn').click();if(!$('inkBar')||!$('inkSend').disabled||!$('shotBig').contains($('inkOver')))fail('outils')
  // A picture twice as wide as high.
  const img=document.createElement('img');Object.defineProperties(img,{naturalWidth:{value:800},naturalHeight:{value:400}});$('shotBig').firstChild.replaceChildren(img);inkShow()
  const svg=$('inkOver'),at=inkPlace(),box=$('shotBig').getBoundingClientRect();svg.setPointerCapture=()=>{}
  const go=(type,x,y)=>{const z=shots.zoom;svg.dispatchEvent(new PointerEvent(type,{bubbles:true,cancelable:true,pointerId:1,clientX:box.left+z.x+(at.left+x*at.w)*z.z,clientY:box.top+z.y+(at.top+y*at.h)*z.z}))},line=(...p)=>{go('pointerdown',p[0],p[1]);for(let i=2;i<p.length;i+=2)go('pointermove',p[i],p[i+1]);go('pointerup',p.at(-2),p.at(-1))},near=(a,b)=>Math.abs(a-b)<2
  const tool=n=>[...$('inkBar').children].find(b=>b.textContent===n).click(),note=t=>{$('inkText').value=t;$('inkText').oninput()};tool('Crayon');line(.1,.1,.5,.5,.9,.1);let l=inkOf(file);if(!$('inkText')||document.activeElement!==$('inkText'))fail('champ de note');if(l.length!==1||!near(l[0].l[0][2],500)||!near(l[0].l[0][3],250)||$('inkSend').disabled)fail('crayon '+JSON.stringify(l))
  zoomTo(3,0,0);tool('Flèche');line(.1,.1,.2,.2);l=inkOf(file);if(l.length!==2||l[1].l.length!==2||!near(l[1].l[0][2],200)||!near(l[1].l[0][3],100)||!(l[1].w<l[0].w))fail('flèche sous le zoom '+JSON.stringify(l))
  line(.97,.95,.97,.95);if(inkOf(file).length!==2||ink.edit)fail('clic sans mouvement')
  zoomTo(1);tool('Entourer');line(.4,.2,.6,.6);if(inkOf(file)[2]?.l[0].length!==146)fail('zone');note('<b>arbre</b> ici')
  const texts=()=>[...svg.querySelectorAll('text')].map(t=>t.textContent).join('|');if(texts())fail('note sous le champ');$('inkText').dispatchEvent(new KeyboardEvent('keydown',{key:'Enter',bubbles:true,cancelable:true}));if($('inkNote')||ink.edit||texts()!=='1. <b>arbre</b> ici')fail('note sur l’image '+texts())
  const tag=inkLabels(inkOf(file),500)[0];if(tag.y<300||tag.x<0||tag.x+tag.w>1000||inkWords(inkOf(file),500)!=='1. <b>arbre</b> ici [zone x 40-60 %, y 20-60 %]')fail('place de la note '+JSON.stringify([tag.x,tag.y,inkWords(inkOf(file),500)]))
  // Opened again by its label, then by its zone; dictated; two notes never cover each other.
  line((tag.x+5)/1000,(tag.y+5)/500,(tag.x+5)/1000,(tag.y+5)/500);if(ink.edit!==inkOf(file)[2]||$('inkText').value!=='<b>arbre</b> ici')fail('note rouverte');shotKey({key:'Escape'});if(ink.edit||!ink.on)fail('Échap ferme la note');line(.5,.4,.5,.4);if(ink.edit!==inkOf(file)[2])fail('zone rouverte')
  $('inkMic').click();freshMessage({op:'micState',ready:true,busy:false,size:1});if(!panel.open||!last('micStart')||!$('inkMic').textContent.startsWith('Terminer'))fail('dicter une note');$('inkMic').click();const before=sent.filter(m=>m.op==='draft').length;freshMessage({op:'micText',id:s.id,value:'Plus grand.'});freshMessage({op:'micDone',id:s.id,take:takes,error:''});if($('inkText').value!=='<b>arbre</b> ici Plus grand'||dict||sent.filter(m=>m.op==='draft').length!==before)fail('note dictée '+$('inkText').value)
  line(.4,.25,.6,.6);note('banc '.repeat(30));const two=inkLabels(inkOf(file),500);if(two.length!==2||two[1].t.length<3||two[0].x<two[1].x+two[1].w&&two[0].x+two[0].w>two[1].x&&two[0].y<two[1].y+two[1].h&&two[0].y+two[0].h>two[1].y)fail('notes superposées')
  shotKey({key:'z',ctrlKey:true});if(inkOf(file).length!==3)document.activeElement.blur(),shotKey({key:'z',ctrlKey:true});if(inkOf(file).length!==3)fail('annuler la dernière');inkNote(inkOf(file)[2]);note('arbre ici');inkNote(null);inkOf(file).splice(0,1)
  line(.05,.7,.1,.8);document.activeElement.blur();shotKey({key:'z',ctrlKey:true});if(inkOf(file).length!==2)fail('annuler')
  shotKey({key:'ArrowDown'});if(inkOf(inkFile()).length||!ink.on)fail('autre image');showFile(file);if(inkOf(inkFile()).length!==2)fail('dessin gardé')
  shotKey({key:'Escape'});if(ink.on||!panel.open||$('inkOn').textContent!=='Reprendre les notes')fail('quitter');$('inkOn').click();$('inkSend').click();if(last('ink'))fail('envoi sans image');$('shotBig').firstChild.replaceChildren(img)
  $('inkSend').click();const m=last('ink');if(m?.value!==file||m.id!==s.id||JSON.parse(m.data).length!==2||JSON.parse(m.data)[0].n||JSON.parse(m.data)[1].n?.t.join()!=='1. arbre ici'||!$('inkSend').disabled)fail('envoi')
  freshMessage({op:'inked',id:s.id,value:file,error:'Refusé'});if(!panel.open||inkOf(file).length!==2)fail('refus')
  freshMessage({op:'inked',id:s.id,value:file,file:'C:\\d.jpg',error:''});if(panel.open||inkOf(file).length||last('inkPaste')?.value!=='C:\\d.jpg'||!last('inkPaste').data.includes(file)||!last('inkPaste').data.includes('1. arbre ici [zone x 40-60 %'))fail('dans la console')
  const n=sent.length;setState(s,'ask');putImage(s,'C:\\e.jpg','x');if(sent.slice(n).some(m=>m.op==='inkPaste')||s.pictures.length!==1)fail('question ouverte')
 }finally{send=real;s.pictures=[];ink.files.clear();ink.on=false;ink.now=null;ink.wait='';ink.tool='round';ink.edit=null;ink.words='';dict=null;micWanted=0;micNote=null;showDict();shotWanted='';shots=null;if(panel.open)panel.close();s.agent=was[0];setState(s,was[1]);s.read=was[2];[d.gallery,d.activeRender,d.renderSeen]=kept;if(sets)shotSets.set(p.path,sets);else shotSets.delete(p.path)}
}
