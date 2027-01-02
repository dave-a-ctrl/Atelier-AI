'use strict'
// The new presentation: the same elements and the same pages, placed otherwise. The former one comes back in one click.
const fresh=()=>prefs.look!=='ancienne'
const inPage=()=>panel.open&&!panel.matches(':modal')
const homes=new Map(),lastTab=new Map(),hushed=new Set()
let quiet=false,allProjects=false
function move(node,to,before=null){
 if(!homes.has(node)){const mark=document.createComment('');node.before(mark);homes.set(node,mark)}
 to.insertBefore(node,before)
}
function applyLook(){
 document.body.classList.toggle('neuf',fresh())
 if(fresh()){
  for(const id of ['missions','talks','know','watchAll'])move($(id),$('places'))
  for(const id of ['card','cardWho','queue','cardQueue'])move($(id),$('gpu'))
  move($('finishbar'),$('headActs'));move($('starter'),$('homeStart'))
 }else{for(const [node,mark] of homes)mark.replaceWith(node);homes.clear()}
 $('clips').textContent=fresh()?'Images collées':'Images'
 for(const s of sessions.values())Object.assign(s.term.options,termLook())
}
const termLook=()=>({fontFamily:fresh()?'"Cascadia Mono",Consolas,monospace':'Consolas, monospace',fontWeight:fresh()?350:'normal',fontSize:baseSize(),theme:{background:fresh()?'#14161b':'#111318',foreground:'#e8e8ed',cursor:'#ffa881'}})
const baseSize=()=>fresh()?14:15
function setLook(name){
 if(panel.open)panel.close()
 closeStarter();prefs.look=name;persist();applyLook();select(p);showDecisions();showCard();showFinish();layoutTabs(false)
 openPage('Options',p)
}
// Pages take the place of the terminal. Only the questions asked before closing stay above the window.
function showPanel(){
 closeStarter()
 if(!fresh())return panel.showModal()
 panel.show();for(const id of ['screen','strip'])$(id).inert=true
}
panel.close=()=>{
 HTMLDialogElement.prototype.close.call(panel)
 for(const id of ['screen','strip'])$(id).inert=false
 if(!fresh())return
 showHead();if(document.activeElement===document.body)sessions.get(current)?.term.focus()
}
// The project on top is always the one of the tab on screen.
function followTab(id){
 const s=sessions.get(id);if(s)lastTab.set(s.path,id)
 if(inPage()&&!quiet)panel.close()
 const q=s&&projects.find(v=>v.path===s.path)
 if(q&&q!==p)select(q);else showHead()
}
const tabsOf=q=>[...sessions.values()].filter(s=>s.path===q.path)
function followProject(){
 if(p&&sessions.get(current)?.path!==p.path&&sessions.size){const mine=tabsOf(p);activate(mine.find(s=>s.id===lastTab.get(p.path))?.id||mine.pop()?.id||0)}
 showHead()
}
const nextTab=path=>[...sessions.values()].filter(s=>s.path===path).pop()?.id||0
function stepTab(way){
 const all=[...sessions.keys()];if(all.length<2)return
 activate(all[(all.indexOf(current)+(way<0&&!current?0:way)+all.length)%all.length])
}

// Left column: each project says what it is doing.
function usedAt(q){
 const read=t=>{const m=/^(\d+)\/(\d+)\/(\d+)\D+(\d+):(\d+)/.exec(t||'');return m?new Date(m[3],m[2]-1,m[1],m[4],m[5]).getTime():0}
 return Math.max(0,...meta(q).records.slice(0,3).map(r=>read(r.date)))
}
function dayName(time,now=new Date()){
 const d=new Date(time),days=Math.round((new Date(now).setHours(0,0,0,0)-new Date(d).setHours(0,0,0,0))/864e5)
 return days<1?'aujourd’hui':days<2?'hier':days<7?d.toLocaleDateString('fr-FR',{weekday:'long'}):'le '+d.toLocaleDateString('fr-FR',{day:'numeric',month:'long'})
}
const minutes=s=>{const n=Math.floor((Date.now()-s.since)/6e4);return n<1?'':', '+(n<60?n+' min':Math.floor(n/60)+' h '+String(n%60).padStart(2,'0'))}
function projectState(q){
 const all=tabsOf(q).filter(s=>!s.ended),ask=all.find(s=>s.state==='ask'),busy=all.filter(s=>s.state==='busy'),team=all.filter(s=>s.state==='agents'),done=all.find(s=>s.state==='done'&&!s.read)
 if(ask)return ['ask',agentName(ask.agent)+' attend ta réponse']
 if(missionCalls().some(m=>m.path===q.path))return ['ask','Mission à regarder']
 if(busy.length>1)return ['busy',busy.length+' sessions travaillent']
 if(busy.length)return ['busy',agentName(busy[0].agent)+' travaille'+minutes(busy[0])]
 // The client has answered, its helpers go on by themselves.
 if(team.length)return ['agents',team.length>1?team.length+' sessions attendent leurs agents':agentName(team[0].agent)+' a répondu, '+many(team[0].wait||1,'agent')+' en cours']
 if(done)return ['done','Réponse de '+agentName(done.agent)+' à lire']
 if(queue?.rows.some(t=>t.etat==='attend'&&all.some(s=>s.id===t.tab)))return ['queue','En file, attend la carte']
 const n=renders.filter(r=>r.path===q.path).length
 if(n)return ['ask',many(n,'rendu')+' à juger']
 if(all.length)return ['open',all.length>1?all.length+' sessions ouvertes':'Session ouverte']
 const t=usedAt(q);return ['rest',t?'Dernière session '+dayName(t):'Pas encore de session']
}
function drawProjects(){
 const box=$('projects');box.replaceChildren()
 const pinned=q=>Number(!!meta(q).pin),all=[...projects].sort((a,b)=>pinned(b)-pinned(a)||usedAt(b)-usedAt(a))
 const near=all.filter((q,i)=>i<5||q===p||meta(q).pin||tabsOf(q).length),far=all.filter(q=>!near.includes(q))
 for(const v of allProjects?[...near,...far]:near){
  const b=el('button',box);projectButton(v,b);b.onclick=()=>{if(panel.open)panel.close();select(v)}
  el('i',b);const t=el('span',b);el('b',t,(meta(v).pin?'★  ':'')+v.name);el('small',t)
  if(p===v)b.className='active'
 }
 if(far.length){const b=btn(box,allProjects?'Montrer moins de projets':'Autres projets ('+far.length+')',()=>{allProjects=!allProjects;drawProjects()},'more');b.id='moreProjects'}
 paintProjects()
}
function paintProjects(){
 if(!fresh())return
 for(const b of $('projects').children){
  const q=b.dataset.path&&projects.find(v=>v.path===b.dataset.path);if(!q)continue
  const [state,text]=projectState(q),line=b.querySelector('small')
  if(b.dataset.state!==state)b.dataset.state=state
  if(line.textContent!==text)line.textContent=text
 }
 showStrip()
}
const callsText=n=>!n?'Rien à décider':n>1?n+' décisions t’attendent':'1 décision t’attend'
function showCalls(n){
 if(!fresh())return
 const b=$('calls'),who=[...new Set([...asking(),...missionCalls(),...talkCalls().map(t=>({path:t.from,name:t.fromName})),...renders].map(v=>projects.find(q=>q.path===v.path)?.name||v.name))]
 if(sheetWaits().length)who.push('Réglages à choisir')
 if(blockedCount)who.push(many(blockedCount,'opération bloquée','opérations bloquées'))
 b.classList.toggle('none',!n);b.replaceChildren();el('b',b,callsText(n));if(n)el('small',b,who.join(', '))
 b.title=n?who.join('\n'):'Validations, autorisations et rendus à juger'
 if(panel.open&&section==='Décisions')$('panelTitle').textContent=callsText(n)
 paintProjects();showHead()
}

// Top of the window: the project, its next step and its pages.
const mainPages=['Session','Rendus','Tâches','Mémoire','Tableau de bord']
const morePages=[['Sessions','Historique','Activité','Sauvegardes'],['Raccourcis','Captures','Prompts','Consommation'],['Connexions','Autorisations','Opérations','Publication','Surveillance']]
const pageNames={Captures:'Images collées','Mémoire commune':'Mémoire partagée',Options:'Réglages',Retour:'Onglets précédents',Utilisation:'Compteur d’utilisation'}
const globalPages=['Vue d’ensemble','Décisions','Échanges','File d’attente','Missions','Mémoire commune','Suivi','Options','À propos','Copies de la mémoire','Journal d’erreurs','Retour','Utilisation']
const wide=()=>inPage()&&globalPages.includes(section)
const shown=()=>inPage()&&!wide()&&target||p
function showHead(){
 if(!fresh())return
 $('overview').setAttribute('aria-pressed',overOn())
 const q=shown(),page=inPage()?section:'Session',d=q&&meta(q)
 $('head').hidden=$('pages').hidden=wide()||!q;showNotes(wide()?null:q)
 panel.classList.toggle('wide',wide())
 if(!q)return
 const next=(d.next||d.progress||'').replace(/\s+/g,' ').trim()
 $('headName').textContent=q.name;$('headName').title=q.path
 $('headNext').textContent=next?(d.next?'Ensuite : ':'')+next:'';$('headNext').title=d.next||d.progress||''
 $('headActs').hidden=q!==p
 const row=$('pages'),n=renders.filter(r=>r.path===q.path).length
 if(!row.children.length){
  for(const name of mainPages)btn(row,name,()=>{const v=shown();if(name!=='Session')return openPage(name,v);panel.close();if(v!==p)select(v)}).dataset.page=name
  const more=btn(row,'',e=>moreMenu(more,e));more.id='morePages';more.setAttribute('aria-haspopup','menu')
 }
 for(const b of row.children){
  const name=b.dataset.page,extra=!mainPages.includes(page)
  const text=name==='Rendus'&&n?'Rendus ('+n+')':name||(extra?(pageNames[page]||page)+' ▾':'Plus ▾')
  if(b.textContent!==text)b.textContent=text
  b.classList.toggle('active',name?name===page:extra)
 }
}
function moreMenu(owner,e){
 const q=shown(),menu=$('menu');closeMenu()
 const item=(title,fn)=>btn(menu,title,()=>{closeMenu();fn()}).setAttribute('role','menuitem')
 for(const group of morePages){for(const name of group)item(pageNames[name]||name,()=>openPage(name,q));el('hr',menu)}
 item('Ouvrir le dossier',()=>send('showPath',{value:q.path}));if(q.folder)item('Ouvrir les rapports',()=>send('showPath',{value:q.folder}))
 item('Modifier le projet',()=>edit(q))
 placeMenu(owner,owner.getBoundingClientRect().left,owner.getBoundingClientRect().bottom+2)
}
// The notes stay beside the terminal and the pages of their project.
let noted=''
function showNotes(q){
 const on=!!q&&!!prefs.notes,box=$('notesText');$('notes').hidden=!on;$('stage').classList.toggle('noted',on)
 $('notesOpen').classList.toggle('has',!!q&&!!meta(q).private?.trim());$('notesOpen').setAttribute('aria-expanded',on)
 if(!q)return
 if(noted!==q.path||document.activeElement!==box){noted=q.path;if(box.value!==(meta(q).private||''))box.value=meta(q).private||''}
}
function openNotes(on){prefs.notes=on;persist();showHead();if(on)$('notesText').focus();else if(!panel.open)sessions.get(current)?.term.focus()}
$('notesOpen').onclick=()=>openNotes(!prefs.notes)
$('notesClose').onclick=()=>openNotes(false)
$('notesText').oninput=()=>{const q=projects.find(v=>v.path===noted);if(q){meta(q).private=$('notesText').value;persist();showNotes(q)}}
// A project without a session, and a new session beside the others, use the same form.
function closeStarter(){if($('starterBox').open)$('starterBox').close()}
$('starterBox').addEventListener('close',()=>{if(fresh())move($('starter'),$('homeStart'))})
$('starterClose').onclick=closeStarter
$('newSession').onclick=()=>{
 const q=shown();if(!q)return
 if(panel.open)panel.close()
 if(q!==p)select(q)
 if(!current)return $('launch').focus()
 $('starterTitle').textContent='Nouvelle session, '+q.name
 move($('starter'),$('starterBox'));$('starterBox').showModal();$('launch').focus()
}
function showHome(){
 const box=$('homeRecent');box.replaceChildren()
 if(!fresh()||!p)return
 const last=meta(p).records.filter(r=>r.agent!=='cmd').slice(0,5)
 if(last.length)el('h2',box,'Reprendre une conversation')
 for(const r of last){const q=p,b=btn(box,'',()=>resume(q,r));el('b',b,r.title);el('small',b,agentName(r.agent)+', '+r.date)}
 if(restoreList.length)btn(box,'Onglets précédents ('+restoreList.length+')',()=>openPage('Retour'),'plain coral')
}
// One line above the message, for the project on screen only.
function stripFor(){
 const s=sessions.get(current);if(!s||!p)return null
 const open=v=>!hushed.has(v.key)
 const m=missionCalls().find(m=>m.path===p.path)
 if(m){const e=m.etapes[m.courante];return {key:'m'+m.id+m.courante+e.etat,text:'Mission : l’étape « '+(e.nom||'libre')+' » attend ta décision.',acts:[['Décider',()=>openPage('Décisions',p),'primary']]}}
 const other=s.agent==='cmd'||s.ended?null:tabsOf(p).find(v=>v!==s&&!v.ended&&v.agent!=='cmd'&&running(v.state)&&!missionTab(v.id))
 const talk=talkCalls().find(t=>t.from===p.path||t.path===p.path)
 const asked=talk&&{key:'t'+talk.id+talk.etat,text:'Question de « '+talk.fromName+' » à « '+talk.name+' » : '+(talk.raison||'elle attend ton accord.'),acts:[['Décider',()=>openPage('Échanges',p),'primary']],hide:'Plus tard'}
 if(asked&&open(asked))return asked
 const clash=other&&{key:'c'+[s.id,other.id].sort(),text:agentName(other.agent)+' travaille aussi dans ce dossier. Les deux peuvent modifier les mêmes fichiers.',acts:[['Voir l’autre onglet',()=>activate(other.id)]],hide:'Compris'}
 if(clash&&open(clash))return clash
 const card=renders.find(r=>r.path===p.path&&!hushed.has('r'+r.id))
 return card?{key:'r'+card.id,text:(card.nbImages>1?card.nbImages+' rendus':'1 rendu')+' à juger.',acts:[['Décider',()=>openPage('Décisions',p),'primary']],hide:'Plus tard'}:null
}
let stripKey=''
function showStrip(){
 const v=fresh()?stripFor():null,key=v?v.key+v.text:''
 if(key===stripKey)return
 stripKey=key;const box=$('strip');box.replaceChildren();box.hidden=!v;if(!v)return
 el('span',box,v.text).className='stretch'
 for(const a of v.acts)btn(box,a[0],a[1],a[2]||'')
 if(v.hide)btn(box,v.hide,()=>{hushed.add(v.key);showStrip()},'plain')
}

// Renders: one large picture, its variants, and the other views of the folder.
let shots=null,shotPics=new Map(),shotAsked=new Set(),shotEyes=null
const shotWide=new Map()
const versionOf=/(^|[ _.-])(v\d{1,4})(?=$|[ _.-])/i
// Folders of « Rendus_a_voir », newest first, read from the disk: a new one shows without waiting for a report.
const shotSets=new Map(),setsOf=q=>shotSets.get(q?.path)||[]
function setLabel(name){
 const m=/^(\d{4})-(\d\d)-(\d\d)(?:_(\d\d)h(\d\d))?[_ -]+(.+)$/.exec(name);if(!m)return name.replaceAll('_',' ')
 const day=new Date(+m[1],m[2]-1,+m[3]).toLocaleDateString('fr-FR',{day:'numeric',month:'short',...(+m[1]!==new Date().getFullYear()&&{year:'numeric'})}),[who,...what]=m[6].split('_')
 return day+(m[4]?', '+m[4]+':'+m[5]:'')+' · '+who+(what.length?' · '+what.join(' '):'')
}
const samePath=(a,b)=>!!a&&!!b&&a.toLowerCase()===b.toLowerCase()
// A folder chosen by hand stays until a newer delivery arrives.
function shotFolders(q,d){
 const sets=setsOf(q),others=renderSources(d).filter(l=>!sets.some(s=>samePath(s.path,l.path))),all=[...sets,...others],mine=all.find(l=>samePath(l.path,d.activeRender))
 return {sets,others,folder:(mine&&(!sets.length||d.renderSeen===sets[0].name)?mine:all[0])?.path}
}
// ready: a delivery, whose pictures are already named and numbered for the user.
function groupShots(files,ready){
 const parts=f=>{const at=f.lastIndexOf('\\'),name=f.slice(at+1).replace(/\.\w+$/,'');return {dir:at<0?'':f.slice(0,at),name}}
 const frames=new Map(),stem=f=>{const {dir,name}=parts(f),m=/^(.*?)[._ -]?\d{3,}$/.exec(name);return m?dir+'\\'+m[1]:''}
 for(const f of files){const s=stem(f.file);if(s)frames.set(s,(frames.get(s)||0)+1)}
 const out=new Map()
 for(const f of files){
  const s=stem(f.file),{dir,name}=parts(f.file),folder=dir.split('\\').pop()
  if(s&&frames.get(s)>7){
   if(!out.has('film '+s))out.set('film '+s,{name:s.split('\\').pop().replaceAll('_',' ').trim()||folder,film:frames.get(s),items:[{...f,label:'Dernière image'}]})
   continue
  }
  const m=versionOf.exec(name),view=name.replace(versionOf,'').replace(/^[ _.-]+/,'')||name,key=(ready?dir+'\\':'')+view.toLowerCase()
  if(!out.has(key))out.set(key,{name:view.replaceAll('_',' '),items:[]})
  out.get(key).items.push({...f,label:m?m[2]:folder||'Racine',whole:name.replaceAll('_',' '),inside:dir.replaceAll('_',' ')})
 }
 const groups=[...out.values()];if(!ready)return groups
 for(const g of groups)if(!g.film&&g.items.length===1){g.name=g.items[0].whole;g.items[0].label=g.items[0].inside}
 const deep=g=>g.items[0].file.includes('\\')?1:0
 return groups.sort((a,b)=>deep(a)-deep(b)||a.items[0].file.localeCompare(b.items[0].file,'fr',{numeric:true}))
}
function shotBar(bar,q,d,folder){
 const {sets,others}=shotFolders(q,d),sources=[...sets,...others];bar.replaceChildren()
 const go=path=>{d.activeRender=path;d.renderSeen=sets[0]?.name;persist();openPage('Rendus',q)}
 if(sources.length){
  const s=el('select',bar);s.setAttribute('aria-label','Dossier de rendus')
  const add=(box,list,name)=>{for(const l of list){const o=el('option',box,name(l));o.value=l.path}}
  if(sets.length){const a=el('optgroup',s);a.label='À voir, du plus récent au plus ancien';add(a,sets,l=>setLabel(l.name));if(others.length){const b=el('optgroup',s);b.label='Autres dossiers';add(b,others,l=>l.name)}}else add(s,others,l=>l.name)
  s.value=folder;s.title=folder;s.onchange=()=>go(s.value)
 }
 if(sets.length&&!samePath(sets[0].path,folder))btn(bar,'Voir les plus récents',()=>go(sets[0].path),'primary').title=setLabel(sets[0].name)
 btn(bar,sources.length?'Autre dossier…':'Choisir le dossier des rendus',()=>pick(q,'gallery',false),sources.length?'plain':'primary')
 if(folder)btn(bar,'Ouvrir dans l’Explorateur',()=>send('showPath',{value:folder}),'plain')
}
const askSets=q=>send('shotSets',{path:q.path,folder:meta(q).excludes})
function setsRead(m){
 const old=shotSets.get(m.path);shotSets.set(m.path,m.rows)
 if(JSON.stringify(old)===JSON.stringify(m.rows)||!panel.open||section!=='Rendus'||target?.path!==m.path||!$('shotBar'))return
 // The picture on screen stays: only the list changes.
 const at=$('shotBar').querySelector('select')?.value
 if(at&&[...m.rows,...renderSources(meta(target))].some(l=>samePath(l.path,at)))shotBar($('shotBar'),target,meta(target),at);else openPage('Rendus',target)
}
setInterval(()=>{if(panel.open&&section==='Rendus'&&target&&!document.hidden&&$('shotBar'))askSets(target)},15000)
function shotsPage(q,d){
 const known=shotSets.has(q.path),{folder}=shotFolders(q,d),bar=row();bar.id='shotBar';askSets(q)
 if(known)shotBar(bar,q,d,folder)
 const box=el('div',body);box.id='shots';shots=null
 if(!known){box.textContent='Lecture du dossier…';return}
 if(!folder)return el('p',box,'Choisis le dossier où arrivent les images de ce projet.')
 box.textContent='Lecture du dossier…';send('shots',{path:q.path,value:folder,folder:d.excludes})
}
function shotsRead(m){
 if(!panel.open||section!=='Rendus'||target?.path!==m.path||!$('shots')||$('shotBar')?.querySelector('select')?.value!==m.value)return
 const ready=setsOf(target).some(l=>samePath(l.path,m.value)),groups=groupShots(m.files,ready);shots={path:m.path,folder:m.value,groups,at:0,n:0,both:false,more:m.more,zoom:zoomStart(),full:new Map(),seen:0}
 const first=judged.find(r=>r.path===m.path)?.images[0]?.fichier
 if(first&&!ready)showFile(fullShot(m.path,first),false)
 if(shotWanted){showFile(shotWanted,false);shotWanted=''}
 drawShots()
}
const fullShot=(path,f)=>f.includes(':')?f:path+'\\'+f
const shotFile=i=>shots.folder.replace(/\\$/,'')+'\\'+i.file
function showFile(file,draw=true){
 shots.groups.forEach((g,at)=>g.items.forEach((i,n)=>{if(shotFile(i).toLowerCase()===file.toLowerCase()){shots.at=at;shots.n=n}}));if(draw)drawShots()
}
function shotBox(box,item,x){
 const file=shotFile(item),key=file+'|'+x,had=shotPics.get(key);box.classList.add('shot');box.dataset.pic=key
 if(had?.date===item.date&&!had.wait)return fillShot(box,had.image)
 if(had?.image&&!had.date)return fillShot(box,had.image)
 if(!box.querySelector('img')){box.replaceChildren();el('small',box,'Chargement…')}
 if(shotAsked.has(key))return
 shotAsked.add(key);send('shot',{path:shots.path,value:file,x});shotPics.set(key,{date:item.date,image:null,wait:true})
}
function gotShot(m){
 const key=m.value+'|'+m.x,had=shotPics.get(key);shotAsked.delete(key);shotPics.delete(key);shotPics.set(key,{date:had?.date,image:m.image})
 while(shotPics.size>160)shotPics.delete(shotPics.keys().next().value)
 if(m.wide)shotWide.set(m.value,m.wide)
 if(m.x===fullSize)return gotFull(m)
 for(const b of body.querySelectorAll('[data-pic]'))if(b.dataset.pic===key)fillShot(b,m.image)
 drawZoom()
}
// Zoom: one place and one scale for the picture, and for both when two are compared. The original is read only then.
const fullSize=8192,small=1600
const zoomStart=()=>({z:1,x:0,y:0})
function wideOf(){return Math.max(1,...[...$('shotBig').querySelectorAll('[data-full]')].map(b=>shotWide.get(b.dataset.full)||b.querySelector('img')?.naturalWidth||0))}
// Screen pixels for one pixel of the picture, when the whole picture is shown.
function fitOf(){
 const box=$('shotBig'),img=box?.querySelector('img'),r=img?.naturalWidth/img?.naturalHeight;if(!r)return 0
 return Math.min(box.clientWidth,box.clientHeight*r)*devicePixelRatio/wideOf()
}
function zoomTo(z,cx,cy){
 const v=shots,box=$('shotBig');if(!v||!box)return
 const w=box.clientWidth,h=box.clientHeight,one=v.zoom,fit=fitOf(),most=Math.max(8,fit?4/fit:0);z=Math.min(most,Math.max(1,z));cx??=w/2;cy??=h/2
 const keep=(at,from,size)=>Math.min(0,Math.max(size*(1-z),at-(at-from)*z/one.z))
 v.zoom={z,x:keep(cx,one.x,w),y:keep(cy,one.y,h)};drawZoom()
}
function zoomMove(x,y){const b=$('shotBig'),o=shots.zoom,hold=(v,size)=>Math.min(0,Math.max(size*(1-o.z),v));o.x=hold(x,b.clientWidth);o.y=hold(y,b.clientHeight);drawZoom()}
// The place of the picture changes with the window and with a comparison: the same detail stays in the middle, at the same size.
function zoomKeep(){
 const v=shots,box=$('shotBig');if(!box?.isConnected||!v)return
 const w=box.clientWidth,h=box.clientHeight,size=fitOf()*wideOf(),was=v.last,o=v.zoom;if(!size)return drawZoom()
 if(was&&o.z>1.01&&(was.w!==w||was.h!==h||was.size!==size)){
  const z=Math.max(1,o.z*was.size/size),at=(x,a,b)=>b/2-z*(b/2+((a/2-x)/o.z-a/2)*size/was.size)
  v.zoom={z,x:at(o.x,was.w,w),y:at(o.y,was.h,h)}
 }
 v.last={w,h,size};zoomMove(v.zoom.x,v.zoom.y)
}
// 100 %: one pixel of the picture on one pixel of the screen.
function zoomReal(cx,cy){const fit=fitOf();zoomTo(shots.zoom.z>1.01?1:fit&&1/fit>1.05?1/fit:2,cx,cy)}
function drawZoom(){
 const box=$('shotBig'),v=shots;if(!box||!v)return
 const o=v.zoom;box.style.setProperty('--z',o.z);box.style.setProperty('--x',o.x+'px');box.style.setProperty('--y',o.y+'px');box.classList.toggle('zoomed',o.z>1.01)
 let waits=false
 if(o.z>1.01)for(const b of box.querySelectorAll('[data-full]')){
  const file=b.dataset.full,img=b.querySelector('img');if(!img||!(shotWide.get(file)>small)||b.dataset.sharp)continue
  const had=v.full.get(file);if(had){if(had!=='no'){img.src=had;b.dataset.sharp=1}continue}
  waits=true;const key=file+'|'+fullSize;if(!shotAsked.has(key)){shotAsked.add(key);send('shot',{path:v.path,value:file,x:fullSize})}
 }
 inkMove()
 const fit=fitOf();$('zoomFit').textContent=fit?Math.round(o.z*fit*100)+' %':'…';$('zoomWait').textContent=waits?'Chargement de l’original…':''
}
// Large: only the last two originals are kept.
function gotFull(m){
 shotPics.delete(m.value+'|'+fullSize);if(!shots)return
 shots.full.delete(m.value);shots.full.set(m.value,m.image||'no');while(shots.full.size>2)shots.full.delete(shots.full.keys().next().value)
 drawZoom()
}
function zoomable(box){
 const bar=el('div',box);bar.id='shotZoom';el('small',bar).id='zoomWait'
 btn(bar,'−',()=>zoomTo(shots.zoom.z/1.5)).title='Zoom arrière (-)'
 const fit=btn(bar,'',()=>zoomTo(1));fit.id='zoomFit';fit.title='Voir l’image entière (0)'
 btn(bar,'+',()=>zoomTo(shots.zoom.z*1.5)).title='Zoom avant (+)'
 const show=()=>{$('shots').classList.toggle('large',!!shots.large);more.textContent=shots.large?'Réduire':'Agrandir'},more=btn(bar,'',()=>{shots.large=!shots.large;show()});more.id='zoomLarge';show()
 const at=e=>{const r=box.getBoundingClientRect();return [e.clientX-r.left,e.clientY-r.top]},on=e=>!bar.contains(e.target)
 box.addEventListener('wheel',e=>{if(e.ctrlKey||!e.deltaY)return;e.preventDefault();zoomTo(shots.zoom.z*Math.exp(-Math.sign(e.deltaY)*Math.min(Math.abs(e.deltaY),120)*.002),...at(e))},{passive:false})
 box.ondblclick=e=>{if(on(e))zoomReal(...at(e))}
 // The size of a picture is known once it is decoded, and the window may change.
 box.addEventListener('load',zoomKeep,true);new ResizeObserver(zoomKeep).observe(box)
 let from=null
 box.onpointerdown=e=>{if(e.button&&!(ink.on&&e.button===2)||!on(e)||shots.zoom.z<=1.01)return;e.preventDefault();from=[e.clientX-shots.zoom.x,e.clientY-shots.zoom.y];box.setPointerCapture(e.pointerId)}
 box.onpointermove=e=>{if(from)zoomMove(e.clientX-from[0],e.clientY-from[1])}
 box.onpointerup=box.onpointercancel=()=>from=null
 drawZoom()
}
function drawShots(){
 const box=$('shots'),v=shots;if(!box||!v)return
 const side=$('shotViews')?.scrollTop||0;box.replaceChildren();shotEyes?.disconnect()
 if(!v.groups.length)return el('p',box,'Aucune image dans ce dossier. Un film s’ouvre depuis l’Explorateur.')
 const g=v.groups[v.at],item=g.items[v.n],other=g.items[v.n+1]||g.items[v.n-1],main=el('div',box),file=shotFile(item);main.id='shotMain'
 const top=row(main),says=el('div',top);says.className='stretch';el('b',says,g.name+(g.items.length>1||item.inside&&item.label===item.inside&&g.name===item.whole?', '+item.label:''));el('small',says,item.file.split('\\').pop()+', '+new Date(item.date).toLocaleString('fr-FR',{dateStyle:'medium',timeStyle:'short'})).title=file
 if(other)btn(top,v.both?'Voir l’image seule':'Comparer avec '+other.label,()=>{v.both=!v.both;drawShots()}).id='shotCompare'
 btn(top,'Mettre le chemin dans la console',()=>appendDraft('"'+file+'"')).disabled=!current
 btn(top,'Voir dans l’Explorateur',()=>send('showPath',{value:file}),'plain')
 if(v.seen!==v.at){v.seen=v.at;v.zoom=zoomStart()}
 const big=el('div',main),large=(parent,i)=>{const b=el('div',parent);b.dataset.full=shotFile(i);shotBox(b,i,small)};big.id='shotBig'
 if(v.both&&other){
  big.className='over';large(el('figure',big),item)
  const under=el('figure',big);under.className='under';large(under,other)
  const bar=row(main);el('span',bar,other.label);const c=el('input',bar);c.type='range';c.min=0;c.max=100;c.value=50;c.className='stretch';c.setAttribute('aria-label','Comparer les deux images');el('span',bar,item.label)
  const slide=()=>big.style.setProperty('--cut',(100-c.value)+'%');c.oninput=slide;slide()
 }else large(big,item)
 zoomable(big);inkPage(top,big,file)
 const card=judged.find(r=>r.path===v.path&&r.images.some(i=>fullShot(r.path,i.fichier).toLowerCase()===file.toLowerCase()))
 if(card){
  const c=el('div',main),t=el('input',c);c.id='shotJudge';t.placeholder='Correction ou remarque (facultatif)';t.maxLength=2000;t.value=comments.get(card.id)||'';t.oninput=()=>comments.set(card.id,t.value)
  el('b',c,card.nbImages>1?'Garder ces '+card.nbImages+' rendus ?':'Garder ce rendu ?');c.prepend(c.lastChild)
  const decide=how=>()=>{judge(card,how);drawShots()};const r=row(c)
  btn(r,'Accepter',decide('accepte'),'primary');btn(r,'Refuser',decide('refuse'));btn(r,'Envoyer la remarque',decide('commente'));el('span',r).className='spacer';btn(r,'Voir la tâche',()=>openTask(card),'plain')
 }
 // Small pictures come when they are seen.
 const later=[]
 if(g.items.length>1){
  const line=el('div',main);line.id='shotLine'
  g.items.forEach((i,n)=>{const b=btn(line,'',()=>{v.n=n;drawShots()},n===v.n?'active':'');later.push([el('div',b),i]);el('small',b,i.label);b.title=i.file})
 }
 const list=el('div',box);list.id='shotViews';el('small',list,v.groups.length>1?v.groups.length+' vues':'1 vue')
 shotEyes=new IntersectionObserver(seen=>{for(const e of seen)if(e.isIntersecting&&shots===v){shotEyes.unobserve(e.target);shotBox(e.target,e.target.shotItem,240)}})
 v.groups.slice(0,120).forEach((w,at)=>{
  const b=btn(list,'',()=>{v.at=at;v.n=0;v.both=false;drawShots()},at===v.at?'active':''),i=el('div',b);later.push([i,w.items[0]])
  const t=el('span',b);el('b',t,w.name);el('small',t,w.film?'Film, '+w.film+' images':w.items.length>1?w.items.length+' variantes':w.items[0].label);b.title=w.items[0].file
 })
 if(v.more||v.groups.length>120)el('small',list,'Seules les images les plus récentes sont affichées.')
 list.scrollTop=side;$('shotLine')?.querySelector('.active')?.scrollIntoView({block:'nearest',inline:'nearest'})
 for(const [i,item] of later){i.className='shot';i.shotItem=item;if(shotPics.get(shotFile(item)+'|240')?.image)shotBox(i,item,240);else shotEyes.observe(i)}
}
// Arrows move through the pictures, except while a field is being edited.
function shotKey(e){
 if(inkKey(e))return true
 if(!inPage()||section!=='Rendus'||!shots?.groups.length||/INPUT|TEXTAREA|SELECT/.test(document.activeElement?.tagName)||e.ctrlKey||e.altKey)return false
 if(['+','=','-','0'].includes(e.key)){zoomTo(e.key==='0'?1:shots.zoom.z*(e.key==='-'?1/1.5:1.5));return true}
 const to={ArrowLeft:[0,-1],ArrowRight:[0,1],ArrowUp:[-1,0],ArrowDown:[1,0]}[e.key];if(!to)return false
 const at=shots.at+to[0],n=to[0]?0:shots.n+to[1]
 if(shots.groups[at]?.items[n]){shots.at=at;shots.n=n;if(to[0])shots.both=false;drawShots();$('shotViews').querySelector('.active')?.scrollIntoView({block:'nearest'})}
 return true
}
function freshPage(name,q,d){
 if(talkPage(name))return true
 if(name===overName){overPage();return true}
 if(name==='Utilisation'){usagePage();return true}
 if(!fresh()||name!=='Rendus'||!q)return false
 shotsPage(q,d);return true
}
// A slow beat on what is working. A permanent CSS animation redraws the window at every frame of the screen: here a few steps, then a rest.
const beats=[.88,.7,.52,.4,.52,.7,.88,1]
let beatAt=0
function beat(){
 const on=document.hidden||matchMedia('(prefers-reduced-motion:reduce)').matches?[]:document.querySelectorAll('#projects [data-state=busy] i,nav [data-state=busy],.overCard[data-state=busy] i'),v=beats[beatAt]
 for(const e of on)e.style.setProperty('--beat',v)
 beatAt=on.length?(beatAt+1)%beats.length:0;setTimeout(beat,beatAt?110:1400)
}
setTimeout(beat,1400)
function freshMessage(m){
 if(m.op==='shots')shotsRead(m);else if(m.op==='shotSets')setsRead(m);else if(m.op==='lately')gotOverPics(m);else if(m.op==='listen')readAnswer(m);else if(m.op==='inked')inked(m);else if(voiceMessage(m)||micMessage(m)){}else if(m.op==='shot')gotShot(m);else return sheetMessage(m)||talkMessage(m)
 return true
}

// A count per day of the pages and of the buttons below, by their fixed name. Never a text, a project or a file. Nothing leaves this PC.
const usageKey='atelier-usage-1'
const countedIds={newSession:'Nouvelle session',notesOpen:'Notes',finish:'Fin de session',overview:'Vue d’ensemble',split:'Diviser',full:'Plein écran',tray:'Réduire près de l’horloge',voice:'Dictée',listen:'Écouter',fold:'Masquer la colonne',reveal:'Voir dans l’Explorateur (sélection)',add:'Ajouter un projet',morePages:'Plus',moreProjects:'Autres projets',shotCompare:'Comparer deux rendus',zoomFit:'Image entière',zoomLarge:'Agrandir l’image'}
const countedTexts=new Set(['Accepter','Refuser','Envoyer le commentaire','Envoyer la remarque','Accepter une fois','Voir la tâche','Voir dans l’Explorateur','Ouvrir dans l’Explorateur','Mettre le chemin dans la console','Lancer la mission','Mettre en attente','Demander la correction','Voir l’autre onglet','Compris','Plus tard','Décider','Envoyer la question','Autoriser la question','Transmettre la réponse','Poser de nouveau','Proposer des choix','Retenir','Retenir la mienne','Écarter','Ouvrir la conversation et transmettre'])
const startNames={smart:'Reprise courte',history:'Choisir une conversation',new:'Nouvelle conversation',continue:'Dernière conversation',reports:'Reprise avec rapports',resume:'Reprendre une conversation',cmd:'Invite de commandes'}
function readUsage(){
 try{const v=JSON.parse(localStorage.getItem(usageKey)),d=v?.days;if(d&&typeof d==='object'&&!Array.isArray(d))return {off:!!v.off,days:d}}catch{}
 return {off:false,days:{}}
}
let usage=readUsage(),usageTimer=0
const saveUsage=()=>{clearTimeout(usageTimer);usageTimer=0;if(!test)try{localStorage.setItem(usageKey,JSON.stringify(usage))}catch{}}
function count(name){
 if(usage.off)return
 const d=new Date(),day=[d.getFullYear(),d.getMonth()+1,d.getDate()].map(n=>String(n).padStart(2,'0')).join('-'),t=usage.days[day]??={}
 t[name]=(t[name]||0)+1
 for(const old of Object.keys(usage.days).sort().slice(0,-90))delete usage.days[old]
 usageTimer||=setTimeout(saveUsage,2000)
}
const countPage=name=>count('Page · '+([...mainPages,...morePages.flat(),...globalPages,'Aperçu'].includes(name)?pageNames[name]||name:'Autre'))
function countClick(b){
 const name=b.closest('#tabs')?'Changer d’onglet':b.closest('#projects')&&b.dataset.path?'Choisir un projet':Object.hasOwn(countedIds,b.id)?countedIds[b.id]:countedTexts.has(b.textContent)?b.textContent:''
 if(name)count('Bouton · '+name)
}
document.addEventListener('click',e=>{const b=e.isTrusted&&e.target.closest?.('button');if(b)countClick(b)},true)
window.addEventListener('pagehide',()=>{if(usageTimer)saveUsage()})
function usageRows(){
 const all=new Map();for(const t of Object.values(usage.days))for(const [k,n] of Object.entries(t)){const r=all.get(k)||{name:k,total:0,days:0};r.total+=Number(n)||0;r.days++;all.set(k,r)}
 return [...all.values()].sort((a,b)=>b.total-a.total||a.name.localeCompare(b.name))
}
function usagePage(){
 const days=Object.keys(usage.days).sort(),rows=usageRows()
 el('p',body,'Atelier AI compte chaque jour les pages ouvertes et les boutons utilisés, par leur nom seulement. Aucun message, projet ou fichier n’est noté, et rien n’est envoyé. Les 90 derniers jours d’utilisation sont gardés.')
 const l=el('label',body),c=el('input',l);c.type='checkbox';c.checked=!usage.off;c.id='usageOn';l.append('Compter l’utilisation')
 c.onchange=()=>{usage.off=!c.checked;saveUsage()}
 const r=row();btn(r,'Copier le relevé',()=>{send('copy',{value:['Atelier AI '+release+', du '+days[0]+' au '+days.at(-1),...rows.map(v=>v.name+' : '+v.total+' en '+v.days+' j')].join('\n')});news('Relevé copié.')}).disabled=!rows.length
 btn(r,'Effacer le compteur',()=>{if(!confirm('Effacer tous les comptages ?'))return;usage.days={};saveUsage();openPage('Utilisation',target)}).disabled=!rows.length
 if(!rows.length)return el('p',body,'Rien n’est compté pour l’instant.')
 const t=el('table',body),h=el('tr',t);t.id='usageTable';for(const n of ['Page ou bouton','Nombre','Jours'])el('th',h,n)
 for(const v of rows){const line=el('tr',t);el('td',line,v.name);el('td',line,countFR(v.total));el('td',line,String(v.days))}
}
function lookOptions(q){
 el('h3',body,'Présentation');el('p',body,fresh()?'Tu utilises la nouvelle présentation. L’ancienne garde les mêmes sessions et la même mémoire.':'Tu utilises l’ancienne présentation. La nouvelle garde les mêmes sessions et la même mémoire.')
 const r=row();btn(r,fresh()?'Revenir à l’ancienne présentation':'Essayer la nouvelle présentation',()=>setLook(fresh()?'ancienne':'nouvelle'),fresh()?'':'primary').id='lookSwitch'
 btn(r,'Compteur d’utilisation',()=>openPage('Utilisation',q))
}
applyLook()

function exerciseLook(){
 const fail=t=>{throw Error('Présentation : '+t)},real=send,sent=[],kept=usage,sure=window.confirm,one=sessions.get(1)
 send=(op,d)=>sent.push({op,...d});usage={off:false,days:{}};window.confirm=()=>true
 try{
  // Names: versions, the same view in several folders, and a film.
  const names=['3_Matin\\Phare.png','2_Bleu\\Phare.png','Coin_v02.png','Coin_v01.png',...Array.from({length:9},(_,i)=>'film\\plan_000'+i+'.png')],files=names.map((file,i)=>({file,date:2e12-i*1e6}))
  const g=groupShots(files);if(g.map(v=>v.name+v.items.length+(v.film||'')).join()!=='Phare2,Coin2,plan19'||g[0].items[0].label!=='3_Matin'||g[1].items[1].label!=='v01')fail('vues '+JSON.stringify(g.map(v=>[v.name,v.items.length])))
  if(groupShots([{file:'vue_02.png'},{file:'vue_03.png'},{file:'A_2048.png'}]).length!==3)fail('numéros de vues')
  if(!fresh()||!$('places').contains($('missions')))fail('départ')
  const d=meta(p),folder=p.path+'\\Images';d.gallery=folder;delete d.activeRender
  // Deliveries: the newest first, a folder chosen by hand, then a newer delivery.
  if(setLabel('2026-01-02_11h17_Camille_Retouches_du_feu').replace(/ 2026/,'')!=='2 janv., 11:17 · Camille · Retouches du feu'||setLabel('Divers_essais')!=='Divers essais')fail('nom de livraison '+setLabel('2026-01-02_11h17_Camille_Retouches_du_feu'))
  const ready=groupShots(['INTERNE\\01_Photo.jpg','10_Roue.jpg','03_Avant_v08_v09.jpg','02_Coin_v02.jpg','02_Coin_v01.jpg','01_Photo.jpg'].map(file=>({file,date:1})),true).map(g=>g.name+g.items.length).join();if(ready!=='01 Photo1,02 Coin2,03 Avant v08 v091,10 Roue1,01 Photo1')fail('images d’une livraison '+ready)
  const set=n=>({name:n,path:p.path+'\\Rendus_a_voir\\'+n}),a1=set('2026-01-01_10h00_A_Un'),a2=set('2026-01-02_10h00_B_Deux'),a3=set('2026-01-03_10h00_C_Trois'),pick1=()=>$('shotBar').querySelector('select'),arrive=rows=>freshMessage({op:'shotSets',path:p.path,rows})
  shotSets.delete(p.path);openPage('Rendus',p);if(pick1()||sent.at(-1).op!=='shotSets')fail('attente des livraisons')
  arrive([a2,a1]);if(pick1().value!==a2.path||!sent.some(m=>m.op==='shots'&&m.value===a2.path)||pick1().querySelectorAll('optgroup').length!==2)fail('dernière livraison')
  pick1().value=folder;pick1().onchange();if(pick1().value!==folder||shotFolders(p,d).folder!==folder)fail('dossier choisi')
  const asked=sent.filter(m=>m.op==='shots').length;arrive([a3,a2,a1]);if(pick1().value!==folder||sent.filter(m=>m.op==='shots').length!==asked)fail('image à l’écran gardée')
  if(shotFolders(p,d).folder!==a3.path)fail('nouvelle livraison');[...$('shotBar').querySelectorAll('button')].find(b=>b.textContent==='Voir les plus récents').click();if(pick1().value!==a3.path)fail('plus récents')
  arrive([]);if(pick1().value!==folder)fail('livraisons retirées');panel.close();delete d.activeRender;delete d.renderSeen;sent.length=0
  openPage('Rendus',p);if(!inPage()||!$('screen').inert||!$('pages').querySelector('.active').textContent.startsWith('Rendus'))fail('page')
  judged=renders=[{path:p.path,name:p.name,id:'j',cle:'',agent:'claude',titre:'T',nbImages:1,images:[{fichier:'Images\\2_Bleu\\Phare.png',genre:'cree',precedent:''}]}]
  freshMessage({op:'shots',path:p.path,value:folder,files})
  if(shots.n!==1||!$('shotJudge')||$('shotLine').children.length!==2)fail('rendu à juger')
  const ask=sent.find(m=>m.op==='shot');if(ask?.value!==folder+'\\2_Bleu\\Phare.png')fail('image demandée '+JSON.stringify(ask))
  freshMessage({op:'shot',value:ask.value,x:ask.x,image:'data:image/gif;base64,R0lGODlhAQABAAAAACwAAAAAAQABAAA='});if(!$('shotBig').querySelector('img'))fail('image reçue')
  // Zoom: around the pointer, kept inside, the original asked once, the same for both pictures.
  const at=()=>JSON.stringify(shots.zoom),pic='data:image/gif;base64,R0lGODlhAQABAAAAACwAAAAAAQABAAA=',fulls=()=>sent.filter(m=>m.op==='shot'&&m.x===fullSize);shotWide.set(ask.value,3840)
  const w=$('shotBig').clientWidth,h=$('shotBig').clientHeight;if(!w||!h)fail('taille de l’image')
  zoomTo(2,w,h);if(shots.zoom.z!==2||shots.zoom.x!==-w||shots.zoom.y!==-h||fulls().length!==1||fulls()[0].value!==ask.value)fail('zoom '+at())
  zoomMove(50,-9e9);if(shots.zoom.x||shots.zoom.y!==-h)fail('bords '+at());drawZoom();if(fulls().length!==1)fail('original demandé deux fois')
  freshMessage({op:'shot',value:ask.value,x:fullSize,image:pic,wide:3840});if(!$('shotBig').querySelector('[data-sharp]')||$('zoomWait').textContent)fail('original')
  $('shotBig').dispatchEvent(new WheelEvent('wheel',{deltaY:-100,cancelable:true}));if(!(shots.zoom.z>2))fail('molette');shotKey({key:'0'});if(shots.zoom.z!==1||shots.zoom.x||shots.zoom.y)fail('image entière')
  $('zoomLarge').click();if($('shotJudge').offsetHeight||$('shotViews').offsetWidth||!($('shotBig').clientHeight>h))fail('agrandir');$('zoomLarge').click();if(!$('shotJudge').offsetHeight)fail('réduire')
  shotKey({key:'+'});const held=shots.zoom.z;$('shotCompare').click();if(!$('shotBig').querySelector('.under'))fail('comparaison')
  if(shots.zoom.z!==held||$('shotBig').querySelectorAll('[data-full]').length!==2)fail('zoom des deux images')
  ;[...$('shotJudge').querySelectorAll('button')].find(b=>b.textContent==='Refuser').click()
  if(sent.find(m=>m.op==='taskDecide')?.name!=='refuse'||$('shotJudge'))fail('refus')
  shotKey({key:'ArrowDown'});if(shots.at!==1||shots.both||shots.zoom.z!==1)fail('flèches')
  document.dispatchEvent(new KeyboardEvent('keydown',{key:'Escape',bubbles:true}));if(panel.open||$('screen').inert)fail('Échap')
  // One project on top, its tab on screen.
  const other={name:'Autre',path:p.path+' 9',folder:''},was=p;projects.push(other);select(other)
  if(current!==0||$('welcome').hidden||$('headName').textContent!=='Autre'||!$('homeStart').contains($('launch')))fail('projet sans session')
  activate(1);if(p!==was||$('headName').textContent!==was.name)fail('projet de l’onglet')
  openPage('Mémoire',other);if($('headName').textContent!=='Autre'||p!==was)fail('page d’un autre projet');panel.close();if($('headName').textContent!==was.name)fail('retour')
  select(other);select(was);if(current!==1)fail('dernier onglet '+current)
  projects.splice(projects.indexOf(other),1);delete store.projects[other.path]
  stepTab(1);if(current!==2)fail('onglet suivant');stepTab(1);if(current!==1)fail('onglets en boucle')
  sessions.get(2).wait=2;setState(sessions.get(2),'agents');showStrip();if(!$('projects').textContent.includes('a répondu, 2 agents en cours'))fail('agents '+$('projects').textContent)
  setState(sessions.get(2),'busy');showStrip();if($('strip').hidden||!$('projects').textContent.includes('travaille'))fail('conflit '+$('projects').textContent)
  ;[...$('strip').children].pop().click();if(!$('strip').hidden)fail('Compris')
  renders=[{path:p.path,name:p.name,id:'k',cle:'',agent:'claude',titre:'T',nbImages:1,images:[]}];showStrip();if(!$('strip').textContent.includes('à juger'))fail('rendu après Compris');renders=[];showStrip()
  setState(one,'ask');if(!$('calls').textContent.startsWith('1 décision t’attend')||!$('projects').textContent.includes('attend ta réponse'))fail('décisions '+$('calls').textContent)
  setState(one,'idle');setState(sessions.get(2),'idle')
  $('newSession').click();if(!$('starterBox').open||!$('starterBox').contains($('agent')))fail('nouvelle session');closeStarter()
  // Notes follow the project on top, and never reach the clients.
  const own=meta(p).private,box=$('notesText'),more={name:'Autre',path:p.path+' 9',folder:''};openNotes(true);box.value='À MOI';box.oninput();projects.push(more);openPage('Mémoire',more)
  if(box.value||meta(p).private!=='À MOI')fail('notes d’un autre projet');panel.close();if(box.value!=='À MOI'||summary(p).includes('À MOI')||!$('notesOpen').classList.contains('has'))fail('notes')
  projects.pop();delete store.projects[more.path];openNotes(false);if(!$('notes').hidden)fail('notes masquées');meta(p).private=own;showHead()
  // Counts hold fixed names only.
  const b=document.createElement('button');b.textContent='Projet secret';countClick(b);b.id='finish';countClick(b);countPage('Inconnue')
  const list=usageRows().map(v=>v.name);if(list.some(n=>n.includes('secret'))||!list.includes('Bouton · Fin de session')||!list.includes('Page · Autre')||!list.includes('Page · Rendus'))fail('compteur '+list)
  openPage('Utilisation',p);if($('usageTable').rows.length!==list.length+2&&$('usageTable').rows.length!==list.length+1)fail('relevé');$('usageOn').checked=false;$('usageOn').onchange();const before=JSON.stringify(usage.days);openPage('Options',p);if(JSON.stringify(usage.days)!==before)fail('compteur coupé')
  // And back, with everything in its first place.
  $('lookSwitch').click()
  if(fresh()||!panel.matches(':modal')||document.querySelector('aside').contains($('launch'))!==true||$('places').children.length||!$('projects').textContent.includes(p.path))fail('ancienne présentation')
  panel.close();for(const page of ['Décisions','Rendus','Options'])openPage(page,p)
  $('lookSwitch').click();if(!fresh()||!inPage()||!$('headActs').contains($('finish')))fail('nouvelle présentation')
 }finally{send=real;usage=kept;window.confirm=sure;renders=[];judged=[];shots=null;hushed.clear();delete meta(p).gallery;prefs.look='nouvelle';if(panel.open)panel.close();if(!homes.size)applyLook();select(p);showDecisions()}
}
