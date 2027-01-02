'use strict'
// Settings of reference: what an agent proposes, what the user keeps, and the folders that are searched.
let sheets={dossiers:[],rows:[],tri:null,rate:null},sheetHeard=null,sheetOpen='',sortAgent='claude'
const sheetWaits=()=>[...new Set(sheets.rows.filter(c=>c.etat==='propose').map(c=>c.sujet))]
const sheetNotes=new Map()
function showSheets(){showDecisions();drawSorting();drawSheets();drawSheetAsks()}
// The sorting has no tab: its state is told here, and nowhere else until the choices are ready.
function drawSorting(){
 const box=$('sortState');if(!box)return
 box.replaceChildren();const t=sheets.tri,f=sheets.rate;if(!t&&!f)return
 const c=el('div',box),r=row(c);c.className='svcRow'
 if(t){el('b',r,agentName(t.client)+' trie « '+t.sujet+' »').className='stretch';el('small',r,'depuis '+t.depuis);btn(r,'Arrêter',()=>send('ficheStop'));el('p',c,'Tout se passe en arrière-plan, en quelques minutes. Tu peux fermer cette page : les choix arriveront dans Décisions. Fermer l’application arrête le tri.')}
 else{el('b',r,'Tri de « '+f.sujet+' » non terminé').className='stretch';const other=f.client==='claude'?'codex':'claude';btn(r,'Réessayer',()=>send('ficheSort',{value:f.sujet,agent:f.client}),'primary');btn(r,'Essayer avec '+agentName(other),()=>send('ficheSort',{value:f.sujet,agent:other}));btn(r,'Fermer',()=>send('ficheSeen'),'plain');el('p',c,f.why)}
}
function drawSheetAsks(){
 const box=$('sheetAsks');if(!box)return
 box.replaceChildren()
 for(const t of sheetWaits()){
  const n=sheets.rows.filter(c=>c.sujet===t&&c.etat==='propose').length,c=el('div',box),h=row(c);c.className='svcRow'
  el('b',h,'Réglages à choisir : '+t).className='stretch';el('p',c,many(n,'choix','choix')+' proposé'+(n>1?'s':'')+' à partir de tes rapports.')
  btn(row(c),'Choisir',()=>{sheetOpen=t;known=null;knownAsked='';openPage('Mémoire commune',p)},'primary')
 }
}
// Shown with the answers of a search: the cost is said before anything starts. Measured on real sortings: 2.35 characters for a token, and about 15 000 tokens for the order, the thinking and the answer.
function sortBar(box){
 if(!known?.passages||sheets.tri)return
 const c=el('div',box);c.className='svcRow';c.id='sortBar'
 el('b',c,'Trop de réponses pour trancher ?');el('p',c,'Une IA lit ces passages et te propose des choix : ce qui vaut pour tous tes projets, ce qui dépend d’une scène, et ce qui se contredit. Tu décides de chaque réglage.')
 const r=row(c),s=el('select',r);s.id='sortAgent';s.setAttribute('aria-label','Client');for(const a of ['claude','codex']){const o=el('option',s,agentName(a));o.value=a}s.value=sortAgent;s.onchange=()=>sortAgent=s.value
 btn(r,'Proposer des choix',()=>{send('ficheSort',{value:knownAsked,agent:sortAgent});$('sortBar').remove()},'primary')
 el('small',r,many(known.passages,'passage')+(known.coupe?', les plus récents':'')+', environ '+countFR(Math.round((known.taille/2.35+15e3)/5e3)*5e3)+' tokens. Travail en arrière-plan, sans onglet.')
}
function drawSheets(){
 const box=$('sheets');if(!box||box.contains(document.activeElement)&&/INPUT|TEXTAREA|SELECT/.test(document.activeElement.tagName))return
 box.replaceChildren();box.hidden=!!known;if(known)return
 for(const t of sheetWaits()){
  const list=sheets.rows.filter(c=>c.sujet===t&&c.etat==='propose'),sure=list.filter(c=>c.sur).length,d=el('details',box);d.open=sheetOpen===t||sheetWaits().length===1;d.ontoggle=()=>{if(d.open)sheetOpen=t}
  el('summary',d,'À choisir : '+t+' ('+list.length+')')
  const r=row(d);if(sure)btn(r,sure>1?'Retenir les '+sure+' conseils sûrs':'Retenir le conseil sûr',()=>{if(confirm('Retenir pour tous les projets '+(sure>1?'les '+sure+' valeurs conseillées':'la valeur conseillée')+', dont la citation a été retrouvée ?'))send('ficheAll',{value:t})}).title='Valeurs communes, sans autre valeur commune qui les contredit, et dont la citation a été retrouvée dans le rapport'
  for(const c of list)drawChoice(d,c)
 }
 const kept=sheets.rows.filter(c=>c.etat==='retenu');el('h3',box,'Réglages retenus')
 if(!kept.length)el('p',box,'Aucun pour l’instant. Cherche un sujet, par exemple « path tracing », puis demande des choix.')
 else el('p',box,'Les agents des projets reliés les trouvent avant les rapports. Dans un autre projet, mets-les dans ton message.')
 for(const t of [...new Set(kept.map(c=>c.sujet))]){
  const list=kept.filter(c=>c.sujet===t),d=el('details',box);d.open=true;el('summary',d,t+' ('+list.length+')')
  for(const c of list){
   const k=el('div',d),h=row(k);k.className='svcRow kept';const s=el('div',h);s.className='stretch';el('small',s,c.question);el('b',s,c.valeur)
   chip(h,c.projet?c.projetNom:'Tous les projets',c.projet?'prepare':'verifie')
   if(!c.projet)btn(h,'Exception',()=>{sheetBut=sheetBut?.id===c.id?null:{id:c.id,path:'',text:''};drawSheets()},'plain').title='Une autre valeur pour un seul projet'
   if(c.fichier)btn(h,'Source',()=>readReport(c.fichier),'plain');btn(h,'Changer',()=>{sheetOpen=t;send('ficheBack',{value:c.id})},'plain')
   drawBut(k,c)
  }
  const text=()=>'Réglages retenus, '+t+' :\n'+list.map(c=>'- '+c.question+' '+c.valeur+(c.projet?' (seulement '+c.projetNom+')':'')+(c.sauf||[]).map(x=>' (sauf '+x.nom+' : '+x.valeur+')').join('')).join('\n'),r=row(d)
  btn(r,'Copier',()=>{send('copy',{value:text()});news('Réglages copiés.')});if(sessions.size)btn(r,'Mettre dans le message',()=>appendDraft(text()),'plain')
 }
 if(kept.length&&sheets.sans?.length){const r=row(box);el('small',r,'Projets non reliés, qui ne reçoivent pas ces réglages :');for(const q of sheets.sans)btn(r,q.name,()=>openPage('Connexions',projects.find(v=>v.path===q.path)),'plain').title='Ouvrir Connexions pour relier ce projet'}
 const f=el('details',box);el('summary',f,'Dossiers cherchés en plus ('+sheets.dossiers.length+')');el('p',f,'Les rapports de tes projets sont toujours lus. Ajoute ici un dossier qui n’appartient à aucun projet, par exemple celui de tes agents. Seuls les fichiers .md y sont lus.')
 for(const v of sheets.dossiers){const r=row(f);el('span',r,v).className='stretch';btn(r,'Retirer',()=>send('ficheRemove',{value:v}),'plain')}
 btn(row(f),'Ajouter un dossier…',()=>p&&send('browse',{path:p.path,value:'savoir'}))
}
// Where a common value does not apply, and what the reports say of it.
let sheetBut=null
const plainWords=s=>s.normalize('NFD').replace(/\p{M}/gu,'').toLowerCase().match(/[\p{L}\p{N}]{5,}/gu)||[]
function drawBut(k,c){
 if(c.projet)return
 for(const x of c.sauf||[]){const r=row(k);r.className='row but';el('span',r,'Sauf '+x.nom+' : '+x.valeur).className='stretch';btn(r,'Retirer',()=>send('ficheSauf',{value:c.id,path:x.projet,brief:''}),'plain')}
 if(sheetBut?.id===c.id){
  const b=sheetBut,r=row(k),s=el('select',r);s.setAttribute('aria-label','Projet de l’exception');el('option',s,'Projet…').value='';for(const q of projects)el('option',s,q.name).value=q.path
  s.value=b.path;s.onchange=()=>b.path=s.value;const i=el('input',r);i.className='stretch';i.maxLength=400;i.placeholder='Valeur pour ce projet';i.value=b.text;i.oninput=()=>b.text=i.value
  btn(r,'Ajouter l’exception',()=>{if(!b.path)return error('Choisis le projet.');if(!b.text.trim())return error('Écris la valeur pour ce projet.');sheetBut=null;send('ficheSauf',{value:c.id,path:b.path,brief:b.text});drawSheets()},'primary');btn(r,'Annuler',()=>{sheetBut=null;drawSheets()},'plain');return
 }
 // Another value was read for one project only, and nothing was decided about it.
 for(const v of c.valeurs.filter(v=>v.portee==='projet'&&v.valeur!==c.valeur)){
  const said=plainWords(v.projet),q=projects.find(q=>q.path===v.path)||projects.find(q=>plainWords(q.name).some(w=>said.includes(w)))
  if(q&&(c.sauf||[]).some(x=>x.projet===q.path))continue
  const r=row(k);r.className='row but coral';el('span',r,'Tes rapports disent autre chose pour '+(q?.name||v.projet)+' : '+v.valeur).className='stretch'
  btn(r,'En faire une exception',()=>{if(q)send('ficheSauf',{value:c.id,path:q.path,brief:v.valeur});else{sheetBut={id:c.id,path:'',text:v.valeur};drawSheets()}})
 }
}
function drawChoice(box,c){
 const k=el('div',box);k.className='svcRow choice';k.dataset.choice=c.id;el('b',k,c.question)
 const best=c.valeurs[c.conseil],line=row(k),scope=document.createElement('select');scope.setAttribute('aria-label','Pour quels projets')
 line.remove()
 c.valeurs.forEach((v,i)=>{
  const o=el('div',k),h=row(o);o.className='value'+(i===c.conseil?' best':'');el('b',h,v.valeur).className='stretch'
  if(i===c.conseil)chip(h,'Conseillé','verifie');chip(h,v.portee==='projet'?'Propre à un projet':'Valable partout',v.portee==='projet'?'prepare':'publie')
  btn(h,'Retenir',()=>keep(i),i===c.conseil?'primary':'')
  const s=row(o);el('small',s,[v.projet,v.date].filter(Boolean).join(', ')+(v.citation?' : « '+v.citation+' »':'')).className='stretch'
  if(!v.verifiee)el('small',s,'Citation introuvable dans le rapport').className='coral'
  if(v.fichier)btn(s,'Lire le rapport',()=>readReport(v.fichier),'plain')
 })
 if(c.pourquoi)el('p',k,'Pourquoi ce conseil : '+c.pourquoi)
 const r=row(k);el('span',r,'Pour');r.append(scope)
 const all=el('option',scope,'tous les projets');all.value='';for(const q of projects){const o=el('option',scope,q.name+' seulement');o.value=q.path}
 if(best?.portee==='projet'){if(best.path)scope.value=best.path;else{const o=document.createElement('option');o.textContent='un projet à choisir…';o.value='?';scope.prepend(o);scope.value='?'}}
 const free=el('input',r);free.className='stretch';free.maxLength=400;free.placeholder='Ou ta propre valeur';free.value=sheetNotes.get(c.id)||'';free.oninput=()=>sheetNotes.set(c.id,free.value)
 const keep=i=>{if(scope.value==='?')return error('Choisis d’abord le projet concerné.');if(i<0&&!free.value.trim())return error('Écris d’abord ta valeur.');sheetNotes.delete(c.id);document.activeElement?.blur?.();send('ficheKeep',{value:c.id,x:i,brief:i<0?free.value:'',path:scope.value})}
 btn(r,'Retenir la mienne',()=>keep(-1));btn(r,'Écarter',()=>send('ficheDrop',{value:c.id}),'plain')
}
function sheetMessage(m){
 if(m.op==='projects'){send('fiches');return false}
 if(m.op==='picked'&&m.value==='savoir'){send('ficheAdd',{value:m.path});return true}
 if(m.op==='peek'){peeked(m);return true}
 if(m.op!=='fiches')return false
 const failed=sheets.rate;sheets=m;const now=sheetWaits(),fresh=sheetHeard&&now.find(t=>!sheetHeard.has(t));sheetHeard=new Set(now);showSheets()
 if(m.rate&&!failed)news('Tri non terminé : '+m.rate.why,()=>openPage('Mémoire commune',p))
 if(fresh)announce({title:'Réglages à choisir',text:fresh,open:()=>{sheetOpen=fresh;known=null;knownAsked='';openPage('Mémoire commune',p)}})
 return true
}

// The picture of a path, while the pointer stays on it.
let peekKey='',peekAt=null,peekTimer=0,peekCount=0
function peekHide(){clearTimeout(peekTimer);peekKey='';$('peek').hidden=true}
function peekShow(files,e,id=0){
 clearTimeout(peekTimer);if(!files.some(f=>/\.(png|jpe?g|bmp|gif)/i.test(f)))return
 peekAt={x:e.clientX,y:e.clientY};peekTimer=setTimeout(()=>{peekKey='v'+ ++peekCount;send('peek',{id,value:peekKey,files})},250)
}
function peeked(m){
 if(m.value!==peekKey||!m.image)return
 const box=$('peek');box.replaceChildren();const i=el('img',box);i.alt='';i.src=m.image
 const k=Math.min(1,480/m.wide,360/m.high,innerWidth*.6/m.wide,innerHeight*.55/m.high),w=Math.max(120,Math.round(m.wide*k)),h=Math.round(m.high*k);i.style.width=w+'px';i.style.height=Math.round(m.high*w/m.wide)+'px'
 el('b',box,m.name);el('small',box,m.wide+' × '+m.high+', '+(m.size/1048576).toLocaleString('fr-FR',{maximumFractionDigits:1})+' Mo, '+m.date)
 // Beside the pointer, above or below its line, never under it.
 box.hidden=false;const r=box.getBoundingClientRect(),up=peekAt.y+20+r.height>innerHeight&&peekAt.y>r.height+20
 box.style.left=Math.max(8,Math.min(innerWidth-r.width-8,peekAt.x+12))+'px';box.style.top=Math.max(8,up?peekAt.y-r.height-14:Math.min(innerHeight-r.height-8,peekAt.y+20))+'px'
}
for(const t of ['keydown','mousedown','wheel','blur'])window.addEventListener(t,peekHide,true)

function exerciseSheets(){
 const sent=[],real=send,sure=window.confirm,last=op=>sent.filter(m=>m.op===op).pop(),fail=t=>{throw Error('Réglages : '+t)};send=(op,d)=>sent.push({op,...d});window.confirm=()=>true
 const press=(box,n)=>{const b=[...box.querySelectorAll('button')].find(b=>b.textContent===n);if(!b)fail('bouton '+n);b.click()}
 const value=(valeur,d)=>({valeur,portee:'commun',projet:'P',path:'',fichier:'C:\\R.md',nom:'R.md',date:'01/01/2027',citation:'c',verifiee:true,...d})
 const c={id:'c1',sujet:'rendu',question:'<b>Combien ?</b>',pourquoi:'Récent',etat:'propose',conseil:1,valeur:'',fichier:'',sur:true,projet:'',projetNom:'',date:'',valeurs:[value('128',{verifiee:false}),value('512')]}
 try{
  known=null;openPage('Mémoire commune',p);$('knowText').value='rendu';press(body,'Chercher');missionMessage({op:'know',value:'rendu',fichiers:9,passages:30,taille:33000,coupe:false,rows:[]})
  if(!$('sortBar')?.textContent.includes('30 passages')||!$('sheets').hidden)fail('coût annoncé');press($('sortBar'),'Proposer des choix');const say=d=>sheetMessage({op:'fiches',dossiers:[],rows:[],tri:null,rate:null,...d});say({tri:{sujet:'rendu',client:'claude',depuis:'10:00'}});press($('sortState'),'Arrêter');if(!last('ficheStop')||sheetWaits().length)fail('arrêt')
  say({rate:{sujet:'rendu',client:'claude',why:'Limite'}});press($('sortState'),'Essayer avec Codex');if(last('ficheSort').agent!=='codex')fail('autre client');sent.splice(sent.indexOf(last('ficheSort')),1);say();if($('sortState').childNodes.length)fail('état du tri')
  if(last('ficheSort')?.value!=='rendu'||last('ficheSort').agent!=='claude')fail('tri')
  sheetMessage({op:'fiches',dossiers:['D:\\Agents'],rows:[c,{...c,id:'c2',valeurs:[value('7',{portee:'projet'})],conseil:0,sur:false}]})
  if(!/Décisions · 1/.test($('decide').textContent))fail('décisions '+$('decide').textContent);openPage('Décisions',p);press($('sheetAsks'),'Choisir')
  const one=()=>body.querySelector('[data-choice=c1]'),two=()=>body.querySelector('[data-choice=c2]');if(!one()?.textContent.includes('<b>Combien ?</b>')||!one().textContent.includes('Citation introuvable'))fail('choix')
  press(one().querySelector('.best'),'Retenir');let k=last('ficheKeep');if(k.value!=='c1'||k.x!==1||k.path!=='')fail('retenir '+JSON.stringify(k))
  sent.length=0;press(two(),'Retenir');if(last('ficheKeep'))fail('projet non choisi');const s=two().querySelector('select');s.value=p.path;const f=two().querySelector('input');f.value='8';f.oninput();press(two(),'Retenir la mienne');k=last('ficheKeep');if(k?.x!==-1||k.brief!=='8'||k.path!==p.path)fail('ma valeur '+JSON.stringify(k))
  press($('sheets'),'Retenir le conseil sûr');if(last('ficheAll')?.value!=='rendu')fail('conseils sûrs')
  sheetMessage({op:'fiches',dossiers:[],rows:[{...c,etat:'retenu',valeur:'512'}]});if(sheetWaits().length||!body.querySelector('.kept')?.textContent.includes('512'))fail('retenus')
  const say2=d=>sheetMessage({op:'fiches',dossiers:[],sans:[{path:p.path,name:p.name}],rows:[{...c,etat:'retenu',valeur:'512',sauf:[],valeurs:[value('512'),value('<i>64</i>',{portee:'projet',projet:'Dossier · '+p.name})],...d}]}),kept=()=>body.querySelector('.kept')
  say2({});sent.length=0;if(!kept().textContent.includes('<i>64</i>')||!$('sheets').textContent.includes('non reliés'))fail('autre valeur');press(kept(),'En faire une exception');k=last('ficheSauf');if(k?.path!==p.path&&!kept().querySelector('input'))fail('exception proposée '+JSON.stringify(k));sheetBut=null
  say2({sauf:[{projet:p.path,nom:p.name,valeur:'64'}]});if(!kept().textContent.includes('Sauf '+p.name+' : 64'))fail('exception');press(kept(),'Retirer');if(last('ficheSauf').brief!=='')fail('exception retirée')
  press(kept(),'Exception');const line=kept().querySelector('input'),where=kept().querySelector('select');line.value='32';line.oninput();where.value=p.path;where.onchange();press(kept(),'Ajouter l’exception');if(last('ficheSauf').brief!=='32'||last('ficheSauf').path!==p.path)fail('exception ajoutée')
  // The picture comes only for the last path, and goes at the first key.
  const at={clientX:innerWidth-5,clientY:innerHeight-5},pic={image:'data:image/gif;base64,R0lGODlhAQABAAAAACwAAAAAAQABAAA=',name:'a.png',wide:4000,high:2000,size:2097152,date:''};peekShow(['a.txt'],at);peekAt={x:at.clientX,y:at.clientY};peekKey='k2'
  peeked({value:'k1',...pic});if(!$('peek').hidden)fail('ancien aperçu');peeked({value:'k2',...pic});const r=$('peek').getBoundingClientRect();if($('peek').hidden||r.right>innerWidth||r.bottom>innerHeight||r.width>520)fail('aperçu '+JSON.stringify(r))
  window.dispatchEvent(new KeyboardEvent('keydown',{key:'a'}));if(!$('peek').hidden)fail('aperçu fermé')
 }finally{send=real;window.confirm=sure;sheets={dossiers:[],rows:[],tri:null,rate:null};sheetHeard=null;sheetOpen='';known=null;knownAsked='';sheetBut=null;sheetNotes.clear();peekHide();if(panel.open)panel.close();showSheets()}
}
