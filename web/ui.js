const $=id=>document.getElementById(id)
let send=(op,data={})=>chrome.webview.postMessage({op,...data})
const el=(tag,parent,txt)=>{let e=document.createElement(tag);parent.append(e);if(txt)e.textContent=txt;return e}
let projects=[],p,editing,current=0,serial=0,sessions=new Map(),timer,test=false,ran=false
const mode=$('mode'),modal=$('modal'),checked=()=>Array.from(document.querySelectorAll('#files input:checked'),e=>e.value)
function error(value){
 if($('panel').open){const msg=el('p',$('body'),value);msg.className='coral';msg.scrollIntoView();return}
 if(modal.open){$('err').textContent=value;return}
 say(value)
}
// A line of the footer, never above the terminal.
let newsTimer
function news(value,open,keep=false){
 if(open||keep)remember(value,open,keep)
 const line=$('news')
 line.textContent=line.title=value.replace(/\s+/g,' ').trim();line.hidden=false
 line.onclick=()=>{line.hidden=true;open?.()}
 clearTimeout(newsTimer);if(!keep)newsTimer=setTimeout(()=>line.hidden=true,20000)
}
// Only an error covers the window for a moment.
function say(value,ok=false){
 if(ok)return news(value)
 $('toast').textContent=value;$('toast').hidden=false;clearTimeout(timer);timer=setTimeout(()=>$('toast').hidden=true,6000)
}
function update(){
 const n=checked().length
 $('count').textContent=n+' rapport'+(n>1?'s':'')+' / 10'
 $('launch').disabled=!p||mode.value==='reports'&&(!n||n>10)
 $('cmd').disabled=$('edit').disabled=!p
 displayProject()
 $('title').textContent=p?p.name:'Ajoute un projet'
 $('path').textContent=p?.path||''
 $('tip').textContent=!p?'Choisis un dossier de travail pour commencer.':({smart:'La même fiche courte sert à Claude et Codex. Vérifie le contexte avant de reprendre.',history:'Retrouve une conversation par date ou par sujet dans le sélecteur du client.',new:'Démarre Claude ou ouvre une invite de commandes dans ce dossier.',continue:'Reprends la dernière conversation du client dans ce dossier.',reports:'Le client recevra les chemins cochés et une demande de lecture. Il pourra te demander l’accès aux fichiers avant de résumer le travail.'})[mode.value]
}
function refresh(){
 $('files').replaceChildren()
 $('reports').hidden=mode.value!=='reports'
 if(!$('reports').hidden&&p){
 if(p.folder)send('files',{path:p.path})
 else $('files').textContent='Ajoute un dossier de rapports via « Modifier le projet ».'
 }
 update()
}
function select(q){
 closeMenu();waitingStart='';p=q;$('projects').replaceChildren();if(q)loadProject(q);
 if(fresh())drawProjects()
 else [...projects].sort((a,b)=>Number(!!meta(b).pin)-Number(!!meta(a).pin)).forEach(v=>{
 let b=el('button',$('projects'));projectButton(v,b);b.onclick=()=>select(v)
 if(meta(v).cover)send('cover',{path:v.path,value:meta(v).cover})
 el('b',b,(meta(v).pin?'★  ':'')+v.name);el('small',b,v.path)
 if(p===v)b.className='active'
 })
 refresh();if(fresh())followProject()
}
function projectButton(v,b){
 b.title=v.path+'\nClic droit : menu du projet';b.dataset.path=v.path
 b.oncontextmenu=e=>{e.preventDefault();projectMenu(v,b,e)}
 b.onkeydown=e=>{if(e.key==='Delete')removeProject(v)}
}
function edit(q){
 closeStarter();editing=q?.path||'';$('heading').textContent=q?'Modifier le projet':'Ajouter un projet'
 $('name').value=q?.name||'';$('work').value=editing;$('folder').value=q?.folder||''
 // An open tab keeps writing to the memory of its folder.
 const busy=[...sessions.values()].some(s=>s.path===editing)
 $('pick').textContent=q?'Changer l’emplacement':'Parcourir'
 $('pick').disabled=$('work').readOnly=busy
 $('workhint').textContent=busy?'Pour changer l’emplacement, ferme d’abord les onglets de ce projet, même terminés.':q?'Dossier déplacé ou renommé ? Indique où il se trouve maintenant : la mémoire du projet suivra, ainsi que ses rapports s’ils ont bougé avec lui. Atelier AI ne déplace aucun fichier.':'Projet déjà dans la liste mais déplacé ? Annule, sélectionne-le, puis « Modifier le projet » : il gardera sa mémoire.'
 $('remove').hidden=!q;$('err').textContent='';modal.showModal()
}
$('add').onclick=()=>edit(null);$('edit').onclick=()=>edit(p)
$('cancel').onclick=()=>modal.close()
$('save').onclick=e=>{if(e.detail<2)saveProject()}
function saveProject(sure=false){
 $('err').textContent=''
 if(!$('work').value.trim())return error('Indique le dossier de travail.')
 const d=store.projects[editing]
 send('save',{sure,name:$('name').value,path:$('work').value,folder:$('folder').value,value:editing,report:reportId(d?.sourceStamp),files:editing?d?held(d):[]:kept(store)})
}
$('remove').onclick=()=>removeProject(projects.find(v=>v.path===editing))
// The list only: files, memory and local copies stay on the disk.
let keep=''
function removeProject(q){
 if(!q)return
 if([...sessions.values()].some(s=>s.path===q.path))return error('Ferme d’abord les onglets de « '+q.name+' », même terminés.')
 if(!confirm('Retirer « '+q.name+' » de la liste ?\n'+q.path+'\n\nSes fichiers restent sur le disque. Sa mémoire ne sera plus affichée, sauf si tu ajoutes de nouveau ce dossier. Ses surveillances de sites s’arrêtent.\nS’il a seulement changé de place, annule et utilise « Changer l’emplacement ».'))return
 keep=p?.path===q.path?'':p?.path||'';send('remove',{path:q.path})
}
// Right click, or the menu key, on a project of the list.
let menuOwner=null
function closeMenu(back=false){
 const owner=menuOwner;menuOwner=null;$('menu').hidden=true;$('menu').replaceChildren()
 if(back)owner?.focus()
}
function projectMenu(q,owner,e){
 closeMenu()
 const menu=$('menu'),d=meta(q)
 const item=(title,fn,cls='')=>{btn(menu,title,()=>{closeMenu();fn()},cls).setAttribute('role','menuitem')}
 const open=agent=>()=>{select(q);if(agent==='cmd')return start('cmd');$('agent').value=agent;mode.value='smart';refresh();waitingStart=q.path}
 const page=name=>()=>{select(q);openPage(name,q)}
 item('Reprendre avec Claude',open('claude'));item('Reprendre avec Codex',open('codex'));item('Invite de commandes',open('cmd'))
 el('hr',menu)
 for(const name of ['Tableau de bord','Mémoire','Tâches','Historique'])item(name,page(name))
 el('hr',menu)
 item('Ouvrir le dossier',()=>send('showPath',{value:q.path}))
 if(q.folder)item('Ouvrir les rapports',()=>send('showPath',{value:q.folder}))
 el('hr',menu)
 item(d.pin?'Retirer des favoris':'Ajouter aux favoris',()=>{d.pin=!d.pin;persist();select(p)})
 item('Modifier le projet',()=>{select(q);edit(q)})
 item('Retirer de la liste',()=>removeProject(q),'danger')
 // The menu key gives no position: open under the project.
 const r=owner.getBoundingClientRect();placeMenu(owner,e.clientX||r.left+20,e.clientY||r.bottom)
}
function placeMenu(owner,x,y){
 const menu=$('menu');menuOwner=owner;menu.hidden=false
 menu.style.left=Math.max(4,Math.min(x,innerWidth-menu.offsetWidth-6))+'px'
 menu.style.top=Math.max(4,Math.min(y,innerHeight-menu.offsetHeight-6))+'px'
 menu.firstChild.focus()
}
$('menu').oncontextmenu=e=>e.preventDefault()
$('menu').onkeydown=e=>{
 const all=[...$('menu').querySelectorAll('button')],i=all.indexOf(document.activeElement)
 const to={ArrowDown:i+1,ArrowUp:i-1,Home:0,End:all.length-1}[e.key]
 if(to!==undefined){e.preventDefault();all[(to+all.length)%all.length].focus()}
 if(e.key==='Escape'||e.key==='Tab'){e.preventDefault();closeMenu(true)}
}
document.addEventListener('pointerdown',e=>{if(!$('menu').contains(e.target))closeMenu()},true)
for(const type of ['blur','resize'])window.addEventListener(type,()=>closeMenu())
$('projects').addEventListener('scroll',()=>closeMenu())
// Resuming needs the latest report, which the host reads first.
let waitingStart=''
function startWaiting(path){if(waitingStart!==path)return;waitingStart='';if(p?.path===path)start('smart')}
for(let [id,value] of [['pick','work'],['pick2','folder']])$(id).onclick=e=>{if(e.detail<2)send('browse',{value,path:$(value).value||$('work').value})}
mode.onchange=$('refresh').onclick=refresh
function showFinish(){
 const s=sessions.get(current)
 $('finishbar').hidden=!s
 if(!s)return
 $('finish').disabled=!!(s.pending||s.ended||s.waiting)
 $('stopwatch').hidden=!s.waiting
 const info=$('finishinfo')
 info.classList.toggle('ok',!!s.saved);info.classList.toggle('quiet',!(s.saved||s.waiting||s.ended))
 info.textContent=s.saved?'✓ Rapport ajouté · '+s.saved:s.waiting?'Rapport en attente · Vérifie les demandes':s.ended?'Session terminée':'Rapport de reprise · '+s.name
 info.title=s.target||info.textContent
}
$('finish').onclick=()=>{
 const s=sessions.get(current)
 if(!s||s.waiting)return
 if(!window.demo&&!confirm('Demander au client un rapport pour « '+s.name+' » ?\n\nVérifie que le client attend un message et que sa zone de saisie est vide. L’onglet restera ouvert.'))return
 s.saved=null;s.waiting=true;showFinish();s.term.focus();send('finish',{id:current})
}
$('stopwatch').onclick=()=>{
 const s=sessions.get(current)
 if(!confirm('Arrêter la détection du fichier ? La demande déjà envoyée au client reste active.'))return
 closing=null;send('cancelWatch',{id:current});s.waiting=false;s.target='';showFinish()
}
function showSelection(){
 $('reveal').hidden=!sessions.get(current)?.term.hasSelection()
}
$('reveal').onmousedown=e=>e.preventDefault()
$('reveal').onclick=()=>{
 const value=sessions.get(current)?.term.getSelection()
 if(value)send('reveal',{id:current,value})
}
function activate(id){
 current=id;seen(id)
 $('searchbar').hidden=true
 showSelection()
 showFinish()
 $('welcome').hidden=!!id
 $('status').textContent=id?sessions.get(id).path:'Prêt'
 if(fresh())followTab(id)
 layoutTabs()
 rememberTabs()
}
function closeTab(id,force){
 let s=sessions.get(id)
 if(!force&&!test&&!s.ended){closingRequest([id],false);return}
 if(reading?.id===id)stopReading()
 send('close',{id});s.term.dispose();s.box.remove();s.tab.remove();seen(id);sessions.delete(id);showDecisions();rememberTabs();layoutTabs()
 if(current===id)activate(fresh()?nextTab(s.path):[...sessions.keys()].pop()||0)
 if(fresh())paintProjects()
}
// A tab and its terminal. The caller then asks the host to start a client in it, or to bring one back.
function openTab({path,name,agent,session,title,mode:how=''}){
 let id=++serial,box=el('section',$('screen')),tab=el('button',$('tabs'))
 const label=el('b',tab,title)
 tab.onclick=()=>activate(id)
 el('i',tab,'×').onclick=e=>{e.stopPropagation();closeTab(id)}
 let term=new Terminal({...termLook(),scrollback:10000,cursorBlink:true,allowProposedApi:false})
 let fit=new FitAddon.FitAddon();term.loadAddon(fit);term.open(box)
 installPaths(term,id,send)
 term.onSelectionChange(showSelection)
 const s={id,term,fit,box,tab,label,path,name,agent,session,resumed:['resume','continue'].includes(how),back:['resume','continue','history'].includes(how),pending:true,state:'idle',changes:[],since:Date.now(),decoder:new TextDecoder(),drawing:Promise.resolve()}
 sessions.set(id,s)
 installTab(s);activate(id)
 // While the past is drawn again, the terminal answers questions that were asked long ago.
 term.onData(value=>{if(s.replay)return;if(value==='\r')typed(s);send('input',{id,value})})
 term.onResize(({cols:x,rows:y})=>{if(!s.replay)send('size',{id,x,y})})
 term.attachCustomKeyEventHandler(e=>{
 // Claude Code accepts Ctrl+J (LF) for a newline, while Enter sends CR.
 if(e.key==='Enter'&&e.shiftKey&&!e.ctrlKey&&!e.altKey&&!e.metaKey&&!e.isComposing){
 e.preventDefault()
 if(e.type==='keydown')send('input',{id,value:'\n'})
 return false
 }
 if(!e.ctrlKey)return true
 let k=e.key.toLowerCase()
 if(k==='v'||k==='c'&&(e.shiftKey||term.hasSelection())||['+','=','-','0'].includes(k)){
 if(e.type==='keydown'){
 e.preventDefault()
 if(k==='v'){if(!e.repeat)send('paste',{id,retain:prefs.retain})}
 else if(k==='c'){if(term.hasSelection())send('copy',{value:term.getSelection()})}
 else{term.options.fontSize=k==='0'?baseSize():Math.max(10,Math.min(30,term.options.fontSize+(k==='-'?-1:1)));if(!s.replay)fit.fit()}
 }
 return false
 }
 return true
 })
 return s
}
// What the terminal had shown comes back in order, at the sizes it had then.
const draw=(s,step)=>{s.drawing=s.drawing.then(()=>new Promise(step))}
const bytesOf=b=>Uint8Array.from(atob(b),c=>c.charCodeAt(0))
function output(s,bytes){s.term.write(bytes);observe(s,s.decoder.decode(bytes,{stream:true}))}
function pastMessage(m,s){
 switch(m.op){
 case 'again':s.replay=true;s.term.reset();break
 case 'past':draw(s,done=>s.term.write(bytesOf(m.b),done));break
 case 'pastSize':draw(s,done=>{s.term.resize(m.x,m.y);done()});break
 case 'pastEnd':draw(s,done=>{s.replay=false;layoutTabs(s.id===current);done()});break
 default:return false
 }
 return true
}
function start(value,resumeId=null){
 closeStarter()
 if(!p)return
 if(value==='smart'&&!test&&!latest.has(p.path))return error('Lecture du rapport en cours. Réessaie dans un instant.')
 const path=p.path,agent=value==='cmd'?'cmd':$('agent').value
 const session=resumeId||(agent==='claude'&&!['continue','history'].includes(value)?uuid():'')
 const brief=value==='smart'?summary(p):''
 if(value==='smart'&&!brief&&meta(p).reports?.length){openPage('Mémoire');preview(p,meta(p).reports[0].Name);return}
 if(value==='smart'&&!brief)value='new'
 count('Session · '+(startNames[agent==='cmd'?'cmd':value]||'Autre'))
 if(!test){meta(p).agent=$('agent').value;persist()}
 const {id,term}=openTab({path,name:p.name,agent,session,title:agentName(agent)+' · '+p.name,mode:value})
 send('start',{id,path,value,agent,session,brief,excludes:meta(p).excludes,files:checked(),x:term.cols,y:term.rows})
}
$('launch').onclick=()=>{waitingStart='';start(mode.value)};$('cmd').onclick=()=>start('cmd')
window.onresize=()=>layoutTabs(false)
let testOutput=''
// The browser hides the details of a fault in a local page from window.onerror: they are read here.
chrome.webview.addEventListener("message",({data})=>{try{receive(data)}catch(e){fault(e.stack||e)}})
function receive(m){
 let s=sessions.get(m.id)
 if(s&&pastMessage(m,s)||extraMessage(m,s))return
 switch(m.op){
 case 'projects':
 test=m.test;projects=m.projects;modal.close()
 // Before select(), which creates an empty record for every listed project.
 try{if(relocate(store,projects,restoreList)&&persist())say('Projet relié à son nouveau dossier. Mémoire et raccourcis conservés.',true)}
 catch{error('Une mémoire n’a pas suivi son projet. Elle est conservée. Ne retire pas ce projet et redémarre Atelier AI.')}
 select(projects.find(v=>v.path===keep)||projects[0]);keep='';restoreWorkspace(m.alive)
 window.demo=m.demo;window.versionMarker=m.codexTest?"codex-cli":"Claude Code"
 if(test&&!ran){ran=true;if(m.demo)start('new');else if(m.backTest)exerciseReturn(m.alive.filter(f=>f.projet===p.path));else{mode.value='reports';refresh()}}
 break
 case 'files':
 const project=projects.find(v=>v.path===m.path)
 if(project)receiveReports(project,m)
 if(p?.path!==m.path)return
 $('files').replaceChildren()
 if(!m.files.length)$('files').textContent='Aucun rapport dans ce dossier.'
 m.files.forEach(({Name,date},i)=>{
 let l=el('label',$('files'));l.className='file';l.title=Name
 let c=el('input',l);c.type='checkbox';c.checked=i<1;c.value=Name;c.onchange=update
 let span=el('span',l);span.className='stretch';el('div',span,Name.replace(/^\d{4}-\d\d-\d\d_\d{4}_/,'').replaceAll('_',' ')).className='cut';el('small',span,date)
 btn(l,'Lire',e=>{e.preventDefault();openPage('Mémoire',project);preview(project,Name)},'plain coral').title='Lire ce rapport sans démarrer de session'
 })
 update();startWaiting(m.path)
 if(window.demo&&m.files.length)send('result',{value:!closing&&sessions.size===0&&checked().some(f=>f.includes('Projet - été - 01.md'))&&summary(project).includes('Test permanent')&&summary(project).includes('Test immédiat')&&!summary(project).includes('Détail privé')&&meta(project).autoRenders?.length===1&&meta(project).autoLinks?.length===1?'OK rapport automatique, fermeture, mémoire et accès':'Erreur de sélection'})
 else if(test&&!window.demo&&!serial)start('reports')
 else if(window.moving&&p.path!==window.moving)send('result',{value:checkMove(m)})
 break
 // The host asks once the real paths are known. A cancelled answer changes nothing.
 case 'confirmMove':{
 if(!modal.open)break
 const both=[editing,m.path].every(v=>kept(store).includes(v))
 if(confirm(m.value+(both?'\n\nAttention : Atelier AI garde déjà une autre mémoire pour ce dossier. Elle ne sera plus affichée.':'')))saveProject(true)
 else $('work').value=editing
 break
 }
 case 'picked':{
 $(m.value).value=m.path;$('err').textContent=''
 if(!editing||!modal.open)break
 const plain=v=>v.replace(/\\+$/,'').toLowerCase()
 if(plain($('work').value)!==plain(editing))$('save').click()
 else if(m.value==='work')error('Ce projet est déjà relié à ce dossier. S’il a été déplacé ou copié, choisis son nouvel emplacement.')
 break
 }
 case 'started':if(s){s.pending=false;s.key=m.key||'';s.cle=m.cle;registerSession(s)}showFinish();break
 case 'waiting':if(s){s.target=m.file;showFinish()}break
 case 'failed':
 closing=null
 if(s){s.waiting=false;s.target='';showFinish()}
 if(window.demo)send('result',{value:m.value});else error(m.value)
 break
 case 'saved':{
 const q=projects.find(v=>v.path===m.path)
 if(q){q.folder=m.folder;if(s?.record)s.record.report=m.file;send('files',{path:q.path})}
 if(s){s.waiting=false;s.saved=m.file;showFinish()}
 if(window.demo&&s)setState(s,'done')
 if(closing)nextClose()
 if(q&&p===q){mode.value=test?'reports':'smart';$('reports').hidden=!test;update()}
 break
 }
 case 'error':if(sessions.get(current)?.pending)closeTab(current,true);error(m.value);break
 case 'paste':s?.term.paste(m.value);break
 case 'data':
 const bytes=bytesOf(m.b)
 if(s?.replay)draw(s,done=>{output(s,bytes);done()});else if(s)output(s,bytes)
 if(test&&s){
 const b=atob(m.b)
 if(window.returning){testOutput+=b;window.returning();break}
 if(m.id===2){
  s.testOutput=(s.testOutput||'')+b
  if(!s.backup&&s.testOutput.includes('PROMPT_OK')&&s.testOutput.includes(window.versionMarker)){s.backup=true;send('backup',{path:p.path})}
  break
 }
 testOutput+=b
 if(window.demo&&testOutput.includes('PROBE_READY')&&!window.sent){window.sent=true;prefs.autoReport=true;closingRequest([current],false)}
 if(testOutput.includes('PROMPT_OK')&&testOutput.includes(window.versionMarker)&&!window.sent){window.sent=true;send('input',{id:m.id,value:'echo ATELIER_%CD%\r'})}
 if(testOutput.replace(/\x1b\[[0-9;?]*[A-Za-z]/g,'').replace(/[\r\n]/g,'').includes('ATELIER_'+p.path)&&!window.tested){window.tested=true;exerciseUI()}
 }
 break
 case 'end':if(s){s.ended=true;setState(s,'ended');if(closing)nextClose();showFinish();draw(s,done=>{s.replay=false;s.term.writeln('\r\n[Session terminée]');done()})}break
 }
}
// A fault of the page ends a test. Otherwise it is noted in the local journal: message and place in the code only.
const fault=value=>send(test?'result':'fault',{value:String(value).slice(0,600)})
window.onerror=(msg,url,line)=>fault(msg+' · '+String(url).split('/').pop()+' '+line)
window.addEventListener('unhandledrejection',e=>fault(e.reason?.stack||e.reason))
window.addEventListener('DOMContentLoaded',()=>{if(memoryLost)send('memoryRead',{value:''});send('ready')})
