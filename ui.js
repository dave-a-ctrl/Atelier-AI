const $=id=>document.getElementById(id),send=(op,data={})=>chrome.webview.postMessage({op,...data})
const el=(tag,parent,txt)=>{let e=document.createElement(tag);parent.append(e);if(txt)e.textContent=txt;return e}
let projects=[],p,editing,current=0,serial=0,sessions=new Map(),timer,test=false,ran=false
const mode=$('mode'),modal=$('modal'),checked=()=>Array.from(document.querySelectorAll('#files input:checked'),e=>e.value)
function error(value){
 if($('panel').open){const msg=el('p',$('body'),value);msg.className='coral';msg.scrollIntoView();return}
 if(modal.open){$('err').textContent=value;return}
 say(value)
}
function say(value,ok=false){
 $('toast').classList.toggle('ok',ok)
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
 p=q;$('projects').replaceChildren();if(q)loadProject(q);
 [...projects].sort((a,b)=>Number(!!meta(b).pin)-Number(!!meta(a).pin)).forEach(v=>{
 let b=el('button',$('projects'));b.title=v.path;b.onclick=()=>select(v)
 if(meta(v).cover)send('cover',{path:v.path,value:meta(v).cover})
 b.dataset.path=v.path
 el('b',b,(meta(v).pin?'★  ':'')+v.name);el('small',b,v.path)
 if(p===v)b.className='active'
 })
 refresh()
}
function edit(q){
 editing=q?.path||'';$('heading').textContent=q?'Modifier le projet':'Ajouter un projet'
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
$('remove').onclick=()=>{if(confirm('Retirer « '+p.name+' » de la liste ?\n'+p.path+'\n\nSes fichiers restent sur le disque. Sa mémoire ne sera plus affichée, sauf si tu ajoutes de nouveau ce dossier.\nS’il a seulement changé de place, annule et utilise « Changer l’emplacement ».'))send('remove',{path:editing})}
for(let [id,value] of [['pick','work'],['pick2','folder']])$(id).onclick=e=>{if(e.detail<2)send('browse',{value,path:$(value).value||$('work').value})}
mode.onchange=$('refresh').onclick=refresh
function showFinish(){
 const s=sessions.get(current)
 $('finishbar').hidden=!s
 if(!s)return
 $('finish').disabled=!!(s.pending||s.ended||s.waiting)
 $('stopwatch').hidden=!s.waiting
 const info=$('finishinfo')
 info.classList.toggle('ok',!!s.saved)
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
 send('cancelWatch',{id:current});s.waiting=false;s.target='';showFinish()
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
 if(sessions.has(current))sessions.get(current).draft=$('draft').value
 current=id
 $('draft').value=sessions.get(id)?.draft||''
 $('writer').hidden=!id||!prefs.writer
 $('searchbar').hidden=true
 showSelection()
 showFinish()
 $('welcome').hidden=!!id
 $('status').textContent=id?sessions.get(id).path:'Prêt'
 layoutTabs()
 rememberTabs()
}
function closeTab(id,force){
 let s=sessions.get(id)
 if(!force&&!s.ended&&!confirm(s.waiting?'Le rapport n’a pas encore été détecté. Fermer quand même ?':(!s.saved&&s.agent!=='cmd'?'Aucun rapport demandé depuis la dernière activité. Annule pour utiliser « Fin de session ». Fermer quand même ?':'Fermer cet onglet et interrompre les tâches en cours ?')))return
 send('close',{id});s.term.dispose();s.box.remove();s.tab.remove();sessions.delete(id);rememberTabs();layoutTabs()
 if(current===id)activate([...sessions.keys()].pop()||0)
}
function start(value,resumeId=null){
 if(!p)return
 if(value==='smart'&&!test&&!latest.has(p.path))return error('Lecture du rapport en cours. Réessaie dans un instant.')
 const path=p.path,agent=value==='cmd'?'cmd':$('agent').value
 if(!test&&[...sessions.values()].some(t=>t.path.toLowerCase()===path.toLowerCase()&&!t.ended)&&!confirm('Un autre onglet utilise ce dossier. Les modifications simultanées peuvent entrer en conflit. Continuer ?'))return
 const session=resumeId||(agent==='claude'&&!['continue','history'].includes(value)?uuid():'')
 const brief=value==='smart'?summary(p):''
 if(value==='smart'&&!brief&&meta(p).reports?.length){openPage('Mémoire');preview(p,meta(p).reports[0].Name);return}
 if(value==='smart'&&!brief)value='new'
 if(!test){meta(p).agent=$('agent').value;persist()}
 let id=++serial,box=el('section',$('screen')),tab=el('button',$('tabs'))
 const label=el('b',tab,agentName(agent)+' · '+p.name)
 tab.onclick=()=>activate(id)
 el('i',tab,'×').onclick=e=>{e.stopPropagation();closeTab(id)}
 let term=new Terminal({fontFamily:'Consolas, monospace',fontSize:15,scrollback:10000,cursorBlink:true,theme:{background:'#111318',foreground:'#e8e8ed',cursor:'#ffa881'},allowProposedApi:false})
 let fit=new FitAddon.FitAddon();term.loadAddon(fit);term.open(box)
 installPaths(term,id,send)
 term.onSelectionChange(showSelection)
 sessions.set(id,{id,term,fit,box,tab,label,path,name:p.name,agent,session,resumed:['resume','continue'].includes(value),pending:true,state:'idle',changes:[],since:Date.now(),decoder:new TextDecoder()})
 installTab(sessions.get(id));activate(id)
 term.onData(value=>{if(value==='\r')markBusy(sessions.get(id));send('input',{id,value})})
 term.onResize(({cols:x,rows:y})=>send('size',{id,x,y}))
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
 else{term.options.fontSize=k==='0'?15:Math.max(10,Math.min(30,term.options.fontSize+(k==='-'?-1:1)));fit.fit()}
 }
 return false
 }
 return true
 })
 send('start',{id,path,value,agent,session,brief,excludes:meta(p).excludes,files:checked(),x:term.cols,y:term.rows})
}
$('launch').onclick=()=>start(mode.value);$('cmd').onclick=()=>start('cmd')
window.onresize=()=>layoutTabs(false)
let output=''
chrome.webview.addEventListener("message",({data:m})=>{
 let s=sessions.get(m.id)
 if(extraMessage(m,s))return
 switch(m.op){
 case 'projects':
 test=m.test;projects=m.projects;modal.close()
 // Before select(), which creates an empty record for every listed project.
 try{if(relocate(store,projects,restoreList)&&persist())say('Projet relié à son nouveau dossier. Mémoire et raccourcis conservés.',true)}
 catch{error('Une mémoire n’a pas suivi son projet. Elle est conservée. Ne retire pas ce projet et redémarre Atelier AI.')}
 select(projects[0]);restoreWorkspace()
 window.demo=m.demo;window.versionMarker=m.codexTest?"codex-cli":"Claude Code"
 if(test&&!ran){ran=true;if(m.demo)start('new');else{mode.value='reports';refresh()}}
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
 let span=el('span',l);el('div',span,Name.replace(/^\d{4}-\d\d-\d\d_\d{4}_/,'').replaceAll('_',' ')).className='cut';el('small',span,date)
 })
 update()
 if(window.demo&&m.files.length)send('result',{value:checked().some(f=>f.includes('Projet - été - 01.md'))&&summary(project).includes('Test permanent')&&summary(project).includes('Test immédiat')&&!summary(project).includes('Détail privé')&&meta(project).autoRenders?.length===1&&meta(project).autoLinks?.length===1?'OK rapport, mémoire et accès':'Erreur de sélection'})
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
 case 'started':if(s){s.pending=false;registerSession(s)}showFinish();break
 case 'waiting':if(s){s.target=m.file;showFinish()}break
 case 'failed':
 if(s){s.waiting=false;s.target='';showFinish()}
 if(window.demo)send('result',{value:m.value});else error(m.value)
 break
 case 'saved':{
 const q=projects.find(v=>v.path===m.path)
 if(q){q.folder=m.folder;if(s?.record)s.record.report=m.file;send('files',{path:q.path})}
 if(s){s.waiting=false;s.saved=m.file;showFinish()}
 if(q&&p===q){mode.value=test?'reports':'smart';$('reports').hidden=!test;update()}
 break
 }
 case 'error':if(sessions.get(current)?.pending)closeTab(current,true);error(m.value);break
 case 'paste':s?.term.paste(m.value);break
 case 'data':
 let b=atob(m.b);if(s){const bytes=Uint8Array.from(b,c=>c.charCodeAt(0));s.term.write(bytes);observe(s,s.decoder.decode(bytes,{stream:true}))}
 if(test&&s){
 if(m.id===2){
  s.testOutput=(s.testOutput||'')+b
  if(!s.backup&&s.testOutput.includes('PROMPT_OK')&&s.testOutput.includes(window.versionMarker)){s.backup=true;send('backup',{path:p.path})}
  break
 }
 output+=b
 if(window.demo&&output.includes('PROBE_READY')&&!window.sent){window.sent=true;$('finish').click()}
 if(output.includes('PROMPT_OK')&&output.includes(window.versionMarker)&&!window.sent){window.sent=true;send('input',{id:m.id,value:'echo ATELIER_%CD%\r'})}
 if(output.replace(/\x1b\[[0-9;?]*[A-Za-z]/g,'').replace(/[\r\n]/g,'').includes('ATELIER_'+p.path)&&!window.tested){window.tested=true;exerciseUI()}
 }
 break
 case 'end':if(s){s.ended=true;setState(s,'ended');showFinish();s.term.writeln('\r\n[Session terminée]')}break
 }
})
window.onerror=(msg,url,line)=>send('result',{value:msg+' '+line})
window.addEventListener('DOMContentLoaded',()=>send('ready'))
