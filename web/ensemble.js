'use strict'
// Every open conversation on one page: its state, the end of its terminal, its latest pictures, and what happened.
const overName='Vue d’ensemble',overOn=()=>panel.open&&section===overName
let overPast=[],overPics=new Map(),overAsked=0,overKey='',shotWanted=''
// What was announced since the window opened. Kept in memory only.
function remember(text,open,call=false,id=0){
 overPast.unshift({text:String(text).replace(/\s+/g,' ').trim(),open,call,id,time:Date.now()});overPast.length=Math.min(60,overPast.length)
 if(overOn())drawOverSide()
}
const overTab=id=>()=>sessions.has(id)?activate(id):error('Cet onglet est fermé.')
function overState(s){
 if(s.state==='ask')return 'Attend ta réponse'
 if(s.state==='busy')return 'Travaille'+minutes(s)
 if(s.state==='agents')return 'A répondu, '+many(s.wait||1,'agent')+' en cours'
 if(s.state==='done'&&!s.read)return 'Réponse à lire'
 return s.state==='done'?'Disponible':states[s.state]
}
const overDot=s=>s.state==='done'&&s.read?'idle':s.state

// The end of a terminal, with its colours: the rulers and the empty lines are left out.
const overInk=['#2e3436','#cc0000','#4e9a06','#c4a000','#3465a4','#75507b','#06989a','#d3d7cf','#555753','#ef2929','#8ae234','#fce94f','#729fcf','#ad7fa8','#34e2e2','#eeeeec']
function overColor(c){
 if(c.isFgDefault())return ''
 const n=c.getFgColor();if(c.isFgRGB())return '#'+n.toString(16).padStart(6,'0')
 if(n<16)return overInk[n]
 if(n>231){const g=8+10*(n-232);return 'rgb('+g+','+g+','+g+')'}
 const v=n-16,one=i=>i?55+40*i:0;return 'rgb('+[v/36|0,(v/6|0)%6,v%6].map(one)+')'
}
function overLines(term,most=14){
 const b=term.buffer.active,end=b.baseY+term.rows-1,out=[]
 for(let y=end;y>=0&&y>end-200&&out.length<most;y--){
  const line=b.getLine(y),text=line?.translateToString(true)||''
  if(/^[\s─━═╌╭╮╰╯│]*$/.test(text)){if(!text.trim()&&out.length&&out.at(-1).length)out.push([]);continue}
  const runs=[]
  for(let x=0;x<text.length;x++){
   const c=line.getCell(x);if(!c||!c.getWidth())continue
   const ink=overColor(c),look=(c.isBold()?'b':'')+(c.isDim()?'d':''),t=c.getChars()||' ',last=runs.at(-1)
   if(last&&last.ink===ink&&last.look===look)last.t+=t;else runs.push({t,ink,look})
  }
  out.push(runs)
 }
 while(out.length&&!out.at(-1).length)out.pop()
 return out.reverse()
}
// The console keeps its own width when the card allows it, and shows as many lines as it has room for.
function drawOverTerm(box,s){
 const wide=box.clientWidth-24,font=Math.max(11,Math.min(14,wide/(s.term.cols*.6)));box.style.fontSize=font.toFixed(1)+'px'
 const lines=overLines(s.term,Math.max(3,Math.ceil(box.clientHeight/(font*1.4)))),key=JSON.stringify(lines);if(box.dataset.key===key)return
 box.dataset.key=key;box.replaceChildren();if(!lines.length)return el('small',box,'Rien à l’écran pour l’instant.')
 for(const runs of lines){const d=el('div',box);if(!runs.length)d.textContent='\u00a0';for(const r of runs){const e=el('span',d,r.t);if(r.ink)e.style.color=r.ink;if(r.look)e.className=r.look}}
}

// The request, then what the client is doing or what it answered, in a few plain sentences.
function overSaid(s){
 if(s.agent==='cmd')return ['','']
 if(s.state==='ask')return ['Attend ta réponse',question(s).text.replace(/[│╭╮╰╯─━]+/g,' ').replace(/\s+/g,' ').trim()]
 s.gist??=spokenParts(s.said||'').map(v=>v.t).join(' ').slice(0,700)
 if(s.state==='busy')return ['En train de faire',s.gist||'Il réfléchit ou lance un outil, à suivre dans la console.']
 return [s.state==='agents'?'Ce qui a été fait, ses agents continuent':'Ce qui a été fait',s.gist]
}
// As large as the window allows: the number of columns follows the number of conversations.
function fitOver(){
 const box=$('overCards');if(!box)return
 const n=[...box.children].filter(c=>c.className==='overCard').length;if(!n){box.style.gridTemplateColumns=box.style.gridAutoRows='';return}
 const gap=16,page=$('panel'),W=box.clientWidth,H=page.clientHeight-(box.getBoundingClientRect().top-page.getBoundingClientRect().top+page.scrollTop)-24
 let best=null
 for(let c=1;c<=n;c++){
  const rows=Math.ceil(n/c),w=(W-gap*(c-1))/c,h=(H-gap*(rows-1))/rows;if(c>1&&w<380)break
  const size=Math.min(w,h*1.35);if(!best||size>best.size+1)best={c,h,size}
 }
 box.style.gridTemplateColumns='repeat('+best.c+',minmax(0,1fr))';box.style.gridAutoRows=Math.floor(Math.max(410,best.h))+'px'
}
// The latest pictures of each project that has an open conversation.
function askOverPics(now=false){
 if(!now&&Date.now()-overAsked<6e4)return
 overAsked=Date.now()
 for(const path of new Set([...sessions.values()].map(s=>s.path))){
  const q=projects.find(v=>v.path===path);if(!q)continue
  const d=meta(q),list=renderSources(d),from=list.find(l=>samePath(l.path,d.activeRender))||list[0]
  send('lately',{path,value:from?.path||'',folder:d.excludes})
 }
}
function gotOverPics(m){
 const same=JSON.stringify(overPics.get(m.path))===JSON.stringify(m);overPics.set(m.path,m)
 if(!same&&overOn())for(const c of $('overCards')?.children||[])if(c.dataset.path===m.path)drawOverPics(c.querySelector('.overPics'),m.path)
}
function drawOverPics(box,path){
 const m=overPics.get(path),q=projects.find(v=>v.path===path);box.replaceChildren();box.hidden=!m?.files?.length;if(box.hidden||!q)return
 for(const f of m.files){
  const b=btn(box,'',e=>{e.stopPropagation();const d=meta(q);d.activeRender=m.from;d.renderSeen=setsOf(q)[0]?.name;shotWanted=f.file;openPage('Rendus',q)})
  b.title=f.file.split('\\').pop()+'\nVoir dans Rendus';b.setAttribute('aria-label',b.title)
  const i=el('div',b),key=f.file+'|480',had=shotPics.get(key);i.className='shot';i.dataset.pic=key
  if(had&&!had.wait&&had.date===f.date){fillShot(i,had.image);continue}
  if(!shotAsked.has(key)){shotAsked.add(key);shotPics.set(key,{date:f.date,image:null,wait:true});send('shot',{path,value:f.file,x:480})}
 }
}

function overCard(s){
 const c=el('div',$('overCards'));c.className='overCard';c.dataset.id=s.id;c.dataset.path=s.path;c.tabIndex=0;c.setAttribute('role','button')
 c.onclick=()=>activate(s.id);c.onkeydown=e=>{if(e.target===c&&(e.key==='Enter'||e.key===' ')){e.preventDefault();activate(s.id)}}
 const h=el('div',c);h.className='overHead';el('i',h);el('b',h);el('em',h);el('small',h)
 for(const k of ['overAsk','overSaid']){const d=el('div',c);d.className=k;el('b',d);el('p',d)}
 el('div',c).className='overTerm'
 const g=el('div',c);g.className='overGo';el('progress',g).max=100;el('small',g)
 el('div',c).className='overPics';drawOverPics(c.lastChild,s.path)
 return c
}
function paintOver(c,s){
 const put=(e,t)=>{if(e.textContent!==t)e.textContent=t;e.hidden=!t},h=c.firstChild,state=overState(s);c.dataset.state=overDot(s)
 put(h.children[1],s.label.textContent);put(h.children[2],s.unread?String(s.unread):'');put(h.children[3],state);c.setAttribute('aria-label',s.label.textContent+', '+state);c.title=s.path
 const tell=(k,title,text)=>{const d=c.querySelector(k);d.hidden=!text;put(d.firstChild,title);put(d.lastChild,text);d.title=text};tell('.overAsk','Ta demande',s.want||s.asked||'');tell('.overSaid',...overSaid(s))
 drawOverTerm(c.querySelector('.overTerm'),s)
 const q=projects.find(v=>v.path===s.path),said=String(q&&meta(q).progress||'').replace(/\s+/g,' ').trim(),n=/\b(100|[1-9]?\d)\s*%/.exec(said),m=missions.find(m=>activeMission(m)&&m.etapes.some(e=>e.tab===s.id))
 const g=c.querySelector('.overGo'),text=[m&&'Mission, étape '+(m.courante+1)+' sur '+m.etapes.length,said&&'Projet : '+said].filter(Boolean).join(' · ')
 g.hidden=!text;g.firstChild.hidden=!n;if(n)g.firstChild.value=Number(n[1]);put(g.lastChild,text);g.lastChild.title=text
}
function drawOver(){
 const box=$('overCards');if(!box)return
 const all=[...sessions.values()],key=all.map(s=>s.id).join()
 if(overKey!==key||box.children.length!==Math.max(1,all.length)){
  overKey=key;box.replaceChildren();for(const s of all)overCard(s);askOverPics(true)
  if(!all.length){const d=el('div',box);d.className='overNone';el('p',d,'Aucune conversation ouverte.');btn(d,'Revenir au projet',()=>panel.close(),'primary')}
 }
 fitOver();if(all.length)all.forEach((s,i)=>paintOver(box.children[i],s))
 const live=all.filter(s=>!s.ended&&s.agent!=='cmd'),n=f=>live.filter(f).length,ask=n(s=>s.state==='ask'),busy=n(s=>s.state==='busy'),team=n(s=>s.state==='agents'),read=n(s=>s.state==='done'&&!s.read)
 $('overSum').textContent=[many(all.length,'conversation ouverte','conversations ouvertes'),ask&&ask+(ask>1?' attendent':' attend')+' ta réponse',busy&&busy+(busy>1?' travaillent':' travaille'),team&&many(team,'équipe')+' en cours',read&&many(read,'réponse')+' à lire'].filter(Boolean).join(' · ')
 drawOverSide();askOverPics()
}
// What waits for the user first, then the answers to read, then what happened.
function overWaits(){
 const at=path=>projects.find(q=>q.path===path)||p,go=name=>()=>openPage(name,p)
 return [
  ...asking().map(s=>[s.label.textContent+' attend ta réponse',overTab(s.id)]),
  ...missionCalls().map(m=>['Mission à regarder : '+m.name,()=>openPage('Décisions',at(m.path))]),
  ...talkCalls().map(t=>['Échange : '+t.fromName+' → '+t.name,go('Échanges')]),
  ...renders.map(r=>[many(r.nbImages||1,'rendu')+' à juger, '+r.name,()=>openPage('Décisions',at(r.path))]),
  ...sheetWaits().map(t=>['Réglages à choisir : '+t,go('Mémoire commune')]),
  ...(blockedCount?[[many(blockedCount,'opération bloquée','opérations bloquées'),go('Décisions')]]:[])
 ]
}
function drawOverSide(){
 const box=$('overSide');if(!box)return
 const waits=overWaits(),read=[...sessions.values()].filter(s=>s.state==='done'&&!s.read&&!s.ended),key=JSON.stringify([waits.map(w=>w[0]),read.map(s=>[s.id,s.label.textContent]),overPast.length,overPast.at(-1)?.time,overPast[0]?.time])
 if(box.dataset.key===key)return
 const top=box.scrollTop;box.dataset.key=key;box.replaceChildren()
 const line=(text,open,kind,time,to=box)=>{const b=btn(to,'',open||(()=>{}),kind);el('i',b);const t=el('span',b);el('b',t,text);if(time)el('small',t,new Date(time).toLocaleTimeString('fr-FR',{hour:'2-digit',minute:'2-digit'}));b.disabled=!open;b.title=text}
 el('h3',box,'À traiter');if(waits.length)for(const [t,open] of waits)line(t,open,'call');else el('p',box,'Rien à décider.')
 if(read.length){el('h3',box,'À lire');for(const s of read){const r=el('div',box);r.className='overRead';line('Réponse de '+s.label.textContent,overTab(s.id),'read',0,r);btn(r,'Lu',()=>{seen(s.id);showDecisions();drawOver()},'plain').title='Marquer comme lue'}}
 const h=el('div',box);h.className='row';el('h3',h,'Récent').className='stretch'
 if(overPast.length)btn(h,'Effacer',()=>{overPast=[];drawOverSide()},'plain')
 for(const v of overPast)line(v.text,v.open,v.call?'past call':'past',v.time)
 if(!overPast.length)el('p',box,'Les réponses et les alertes s’ajoutent ici depuis l’ouverture de l’app.')
 box.scrollTop=top
}
function overPage(){
 overKey='';el('p',body).id='overSum';const o=el('div',body);o.id='over';el('div',o).id='overCards';el('div',o).id='overSide';drawOver()
}
$('overview').onclick=()=>overOn()?panel.close():openPage(overName,p)
setInterval(()=>{if(overOn()&&!document.hidden)drawOver()},1500)
addEventListener('resize',()=>{if(overOn())drawOver()})
function exerciseOver(){
 const fail=t=>{throw Error('Vue d’ensemble : '+t)},real=send,sent=[],s=sessions.get(current),was=[s.state,s.read,s.agent,s.asked,s.want,s.said],past=overPast,d=meta(p),held=[d.progress,d.activeRender,d.renderSeen]
 send=(op,d)=>sent.push({op,...d});overPast=[]
 try{
  const cards=()=>[...$('overCards').children]
  s.agent='claude';s.asked=s.want='Refais la vue 2';s.said='Je **relance** la vue 2.';s.gist=null;d.progress='Étape 3, 60 %';setState(s,'busy');$('overview').click()
  if(!overOn()||cards().length!==sessions.size||$('overview').getAttribute('aria-pressed')!=='true')fail('ouverture')
  const c=()=>cards().find(c=>c.dataset.id===String(s.id));if(!c().textContent.includes('Travaille')||!c().textContent.includes('Refais la vue 2')||c().querySelector('progress').value!==60||!c().textContent.includes('En train de faire')||!c().textContent.includes('Je relance la vue 2.'))fail('carte '+c().textContent)
  setState(s,'done');drawOver();if(c().querySelector('.overSaid b').textContent!=='Ce qui a été fait')fail('ce qui a été fait')
  if(innerWidth>1100&&sessions.size===1&&c().offsetWidth<$('overCards').clientWidth-4)fail('taille '+c().offsetWidth);setState(s,'busy')
  const ask=sent.find(m=>m.op==='lately'&&m.path===p.path);if(!ask)fail('derniers rendus')
  const file=p.path+'\\Rendus\\a.png';freshMessage({op:'lately',path:p.path,from:p.path+'\\Rendus',files:[{file,date:5}]});if(!sent.some(m=>m.op==='shot'&&m.value===file)||c().querySelectorAll('.overPics button').length!==1)fail('miniature')
  freshMessage({op:'shot',value:file,x:480,image:'data:image/gif;base64,R0lGODlhAQABAAAAACwAAAAAAQABAAA='});if(!c().querySelector('.overPics img'))fail('image')
  setState(s,'ask');drawOver();if(!$('overSide').querySelector('.call')||overPast[0]?.call!==true)fail('alerte');$('overSide').querySelector('.call').click();if(panel.open||current!==s.id)fail('ouvrir depuis une alerte')
  $('overview').click();c().click();if(panel.open||current!==s.id)fail('ouvrir la conversation')
  $('overview').click();$('overview').click();if(panel.open||$('overview').getAttribute('aria-pressed')!=='false')fail('retour aux onglets')
  $('overview').click();c().querySelector('.overPics button').click();if(section!=='Rendus'||shotWanted!==file)fail('voir le rendu');panel.close();shotWanted=''
  {const two=[s.replies,s.seenReplies];s.replies=3;setState(s,'agents');seen(s.id);$('overview').click();setState(s,'done');if(!s.read)fail('réponse déjà lue');setState(s,'busy');s.replies=4;setState(s,'done');drawOver();const lu=$('overSide').querySelector('.overRead .plain');if(s.read||!lu)fail('nouvelle réponse');lu.click();if(!s.read||$('overSide').querySelector('.overRead')||overPast.some(v=>v.id===s.id))fail('marquer comme lue');[s.replies,s.seenReplies]=two;panel.close()}
  const t=new Terminal({cols:60,rows:8});t.write('\x1b[31mRouge\x1b[0m puis \x1b[1mgras\x1b[0m\r\n\r\n\r\n'+'─'.repeat(60)+'Fin\r\n',()=>{const l=overLines(t);if(l.length!==3||l[0][0].ink!=='#cc0000'||l[0].at(-1).look!=='b'||l[1].length)fault('Vue d’ensemble : texte '+JSON.stringify(l));t.dispose()})
 }finally{send=real;if(panel.open)panel.close();[s.agent,s.asked,s.want,s.said,s.gist]=[was[2],was[3],was[4],was[5],null];setState(s,was[0]);s.read=was[1];overPast=past;[d.progress,d.activeRender,d.renderSeen]=held;overPics.clear();shotAsked.clear()}
}
