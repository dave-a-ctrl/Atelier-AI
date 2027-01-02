'use strict'
// Questions from one project to another, asked by an agent or by the user, and what still needs a click.
let talks={mode:'direct',rows:[]},talkDraft='',talkTo='',talkHeard=null
const talkState={avalider:['À autoriser','prepare'],attend:['En attente','publie'],transmis:['Question transmise','publie'],arevoir:['Réponse à lire','prepare'],repondu:['Réponse prête','publie'],rendu:['Terminé','verifie'],refuse:['Annulé','bloque'],echec:['Sans réponse','bloque']}
const talkCalls=()=>talks.rows.filter(t=>t.etat==='avalider'||t.etat==='arevoir'||t.etat==='echec'||t.closed||t.lost)
const talkTab=id=>talks.rows.some(t=>t.etat==='transmis'&&t.tabTo===id)
function showTalks(){
 const n=talks.rows.filter(t=>!['rendu','refuse','echec'].includes(t.etat)).length
 $('talks').textContent=n?'Échanges · '+n:'Échanges'
 showDecisions();drawTalks($('talkList'),talks.rows);drawTalks($('talkAsks'),talkCalls())
}
function drawTalks(box,rows){
 if(!box)return
 box.replaceChildren();if(!rows.length&&box.id==='talkList')el('p',box,'Aucun échange pour l’instant.')
 for(const t of rows){
  const c=el('div',box),h=row(c),[state,tint]=talkState[t.etat]||[t.etat,''];c.className='svcRow';c.dataset.talk=t.id
  el('b',h,t.fromName+' → '+t.name).className='stretch';chip(h,state,tint);el('small',h,t.date)
  el('p',c,t.texte);if(t.raison)el('p',c,t.raison).className='coral'
  if(t.reponse){const d=el('details',c);d.open=t.etat==='arevoir';el('summary',d,'Réponse de '+t.name);el('p',d,t.reponse)}
  if(t.absents.length)el('p',c,'Fichiers introuvables : '+t.absents.join(', ')).className='coral'
  const r=row(c)
  if(t.closed)btn(r,'Ouvrir la conversation et transmettre',()=>{const q=projects.find(v=>v.path===t.path);if(!q)return error('Ce projet n’est plus dans la liste.');panel.close();select(q);mode.value='smart';refresh();waitingStart=q.path},'primary')
  if(t.etat==='avalider')btn(r,'Autoriser la question',()=>send('talkOk',{value:t.id}),'primary')
  if(t.etat==='arevoir')btn(r,'Transmettre la réponse',()=>send('talkGive',{value:t.id}),'primary')
  if(t.etat==='echec')btn(r,'Poser de nouveau',()=>send('talkAgain',{value:t.id}),'primary')
  if(t.reponse)btn(r,'Copier la réponse',()=>{send('copy',{value:t.reponse});news('Réponse copiée.')})
  for(const f of t.fichiers.slice(0,4))btn(r,'Voir '+f.split('\\').pop(),()=>send('showPath',{value:f}),'plain').onmouseenter=e=>peekShow([f],e)
  for(const [id,title] of [[t.tab,'Onglet qui demande'],[t.tabTo,'Onglet interrogé']])if(id&&sessions.has(id))btn(r,title,()=>{panel.close();activate(id)},'plain')
  btn(r,['rendu','refuse','echec'].includes(t.etat)?'Retirer':'Annuler',()=>send('talkDrop',{value:t.id}),'plain')
 }
}
function talkPage(name){
 if(name!=='Échanges')return false
 el('p',body,'Un projet pose une question à un autre, par exemple pour obtenir ses dernières images. La réponse revient dans la conversation qui a demandé, avec les fichiers vérifiés sur le disque. L’agent interrogé répond en lecture seule.')
 const s=sessions.get(current),others=projects.filter(q=>q.path!==s?.path),d=el('details',body);d.open=!!s&&s.agent!=='cmd';el('summary',d,'Poser une question'+(s?' depuis « '+s.label.textContent+' »':''))
 if(!s||s.agent==='cmd'||s.ended)el('p',d,'Ouvre d’abord la conversation Claude ou Codex qui a besoin de la réponse.')
 else{
  const l=el('label',d,'Projet à interroger'),to=el('select',d);to.id='talkProject';l.htmlFor=to.id
  for(const q of others){const o=el('option',to,q.name);o.value=q.path}
  if(others.some(q=>q.path===talkTo))to.value=talkTo;to.onchange=()=>talkTo=to.value
  const t=el('textarea',d);t.id='talkText';t.rows=3;t.maxLength=3000;t.placeholder='Exemple : donne-moi les deux dernières images validées pour le site, avec leur titre';t.value=talkDraft;t.oninput=()=>talkDraft=t.value
  btn(row(d),'Envoyer la question',()=>{if(!t.value.trim())return error('Écris d’abord la question.');talkTo=to.value;send('talkAsk',{id:current,path:to.value,value:t.value})},'primary')
 }
 const r=row(),l=el('label',r,'Questions posées par les agents'),m=el('select',r);m.id='talkMode';l.htmlFor=m.id
 for(const [v,n] of [['direct','Transmises directement'],['accord','Avec mon accord'],['non','Coupées']]){const o=el('option',m,n);o.value=v}
 m.value=talks.mode;m.onchange=()=>send('talkMode',{value:m.value})
 el('small',body,'Un agent ne peut demander que si son projet est relié dans Connexions. Le projet interrogé n’a pas besoin de l’être.')
 el('div',body).id='talkList';drawTalks($('talkList'),talks.rows);send('talks');return true
}
function talkMessage(m){
 switch(m.op){
 case 'projects':send('talks');return false
 case 'talks':{
  talks=m;if($('talkMode'))$('talkMode').value=m.mode
  const now=talkCalls(),fresh=talkHeard&&now.find(t=>!talkHeard.has(t.id+t.etat));talkHeard=new Set(now.map(t=>t.id+t.etat));showTalks()
  if(fresh)announce({kind:'ask',title:'Échange',text:fresh.fromName+' → '+fresh.name+' : '+(fresh.raison||'à autoriser'),open:()=>openPage('Échanges',p)})
  break}
 case 'talkAsked':talkDraft='';if($('talkText'))$('talkText').value='';news('Question enregistrée. Elle part dès que l’autre conversation est disponible.');break
 case 'talkSent':{const s=sessions.get(m.id);if(s)typed(s);news(m.value,()=>s&&activate(s.id));break}
 case 'stuck':{const s=sessions.get(m.id);announce({kind:'ask',title:'Message à envoyer',text:(s?s.label.textContent+' : ':'')+'appuie sur Entrée dans l’onglet',open:()=>s&&activate(s.id)});break}
 default:return false
 }
 return true
}
$('talks').onclick=()=>openPage('Échanges',p)

// What a version brings, once after its installation, and again from « À propos ».
const versionNews={'0.17.0':[
 ['Des notes sur tes rendus','Dans Rendus, clique sur Annoter, entoure une zone et écris ta note, par exemple « arbre ici ». Elle s’affiche sur l’image, à côté de la zone. Tu peux aussi la dicter.'],
 ['Un message déjà rempli','À l’envoi, l’image annotée est jointe et chaque note est écrite dans la console avec sa position. Il ne reste qu’à appuyer sur Entrée.']],'0.16.1':[
 ['La file se nettoie seule','Une demande terminée disparaît au bout d’une heure. Celle d’un agent est retirée si son onglet reste fermé. Une demande qui attend encore son tour reste, et sa durée d’attente est affichée.'],
 ['Qui utilise la carte graphique','Sous la jauge, à gauche, tu vois maintenant le projet et le logiciel qui l’utilisent. Par exemple : Utilisée par Phare de Kervel (Unreal).'],
 ['Zoomer dans les décisions','Clique sur une image : la molette zoome, glisser la déplace, double-clic pour revenir à l’image entière. Le bouton Dessiner dans Rendus permet de l’annoter.'],
 ['Ton accord reste nécessaire','Quand la carte se libère, le message envoyé à l’agent précise qu’il ne remplace pas ta réponse à une question.']],'0.16.0':[
 ['Dessiner sur un rendu','Dans Rendus, clique sur Dessiner : crayon, flèche ou cercle, en quatre couleurs. La molette zoome pendant le dessin, et Ctrl + Z retire le dernier trait.'],
 ['L’envoyer dans la discussion','Le bouton Envoyer dans la discussion joint une copie annotée dans la console. Écris ou dicte ta remarque, puis appuie sur Entrée. Ton rendu d’origine n’est jamais modifié.']],'0.15.0':[
 ['Une dictée plus fidèle','Le bouton Dictée utilise maintenant Whisper, sur ton PC et sans Internet, à installer une fois d’un clic. Parle, puis clique sur Terminer : le texte s’écrit dans la console avec sa ponctuation. Raccourci : Ctrl + Maj + D.'],
 ['Tes mots de métier','Dans Réglages > Dictée, ajoute les mots qu’elle comprend mal. Les noms de tes projets et de leurs agents sont déjà pris en compte.'],
 ['Tout dans la console','La zone de texte en bas a disparu. Prompts, chemins et images déposées s’écrivent directement dans la console, et rien ne part sans ta touche Entrée.'],
 ['« À lire » corrigé','Une réponse déjà lue ne revient plus quand les agents finissent. Un bouton Lu la retire aussi de la Vue d’ensemble, sans ouvrir la conversation.']],'0.14.0':[
 ['Une voix naturelle','Le bouton Écouter peut maintenant utiliser une vraie voix française, sur ton PC et sans Internet. Clique sur « Installer la voix naturelle » pendant une lecture ou dans Réglages. Trois voix au choix.'],
 ['Le texte en direct','Un panneau affiche la réponse lue et surligne la phrase en cours. Clique sur une phrase pour y aller. Il indique quelle conversation est lue : seule sa dernière réponse l’est.'],
 ['Une Vue d’ensemble bien plus grande','Les cartes remplissent la fenêtre. Chacune montre ta demande, puis ce qui est en train de se faire ou ce qui a été fait.']],'0.13.0':[
 ['Vue d’ensemble','Le bouton Vue d’ensemble, à gauche des onglets, montre toutes les conversations ouvertes : état, dernière demande, console en miniature, avancement et derniers rendus. À droite, ce qui attend ta réponse et ce qui vient de se passer. Un clic ouvre la conversation.'],
 ['Écouter une réponse','Le bouton Écouter, en bas de la session, lit la dernière réponse à voix haute. Pause, passage suivant et vitesse jusqu’à 2,5×. Les chemins sont raccourcis et le code n’est pas lu. Voix et vitesse : Réglages.'],
 ['Dictée en un clic','Le bouton Dictée remplace Rédiger en bas de la session. Parle, relis, puis Ctrl + Entrée met le message dans le terminal et la zone se referme.'],
 ['Les derniers rendus en premier','La page Rendus lit le dossier Rendus_a_voir du projet : le plus récent s’ouvre tout seul, avec sa date, l’agent et le sujet. Plus besoin d’attendre un rapport de reprise. Les anciens dossiers restent en bas de la liste.'],
 ['Une pastille violette','Bleu qui bat : Claude ou Codex travaille. Violet fixe : il t’a répondu, tu peux lui écrire, et un de ses agents travaille encore.']],'0.11.3':[
 ['Une réponse ne reste plus bloquée','Quand un projet répondait avec des chemins d’images, sa réponse pouvait rester écrite dans l’autre onglet sans partir. L’app vérifie maintenant que chaque message est bien pris, et te prévient sinon.'],
 ['Des chemins, pas des images','Les agents s’échangent les chemins des images sans que Claude les ouvre toutes. C’est plus rapide et consomme moins de tokens.']],'0.11.2':[
 ['Une exception pour un projet','Dans Mémoire partagée, un réglage commun peut avoir une autre valeur dans un projet. Si tes rapports disent autre chose pour un projet, la page te le signale et propose d’en faire une exception.'],
 ['Les projets oubliés','La même page liste les projets non reliés, dont les agents ne reçoivent pas tes réglages.']],'0.11.1':[
 ['Mémoire partagée','Le bouton Recherche s’appelle maintenant Mémoire partagée. Tes réglages retenus et la recherche dans les rapports sont au même endroit.'],
 ['Un tri en arrière-plan','« Proposer des choix » n’ouvre plus de discussion. Tu peux l’arrêter, continuer ton travail, et les choix arrivent dans Décisions. Il consomme aussi bien moins de tokens.'],
 ['Moins de fausses décisions','Les images d’essai d’un agent ne comptent plus : elles restent dans Rendus. Une image n’arrive dans Décisions que si un agent te le demande. Une mission dont tu as fermé l’onglet ne réclame plus rien.']],'0.11.0':[
 ['Tes réglages, triés par une IA','Dans Mémoire partagée, cherche un sujet comme « path tracing », puis « Proposer des choix ». Une IA lit tes rapports et te propose des valeurs : valables partout ou propres à un projet. Tu décides, et tes agents reliés les trouvent ensuite en premier.'],
 ['Des sources vérifiées','Chaque valeur cite son rapport. L’app cherche la citation dans le fichier et prévient si elle n’y est pas.'],
 ['Aperçu d’une image au survol','Passe la souris sur le chemin d’une image dans une session : elle s’affiche à côté. Ctrl + clic l’ouvre toujours dans l’Explorateur.'],
 ['Un battement lent','La pastille d’un projet ou d’un onglet au travail bat de nouveau, doucement, sans faire travailler ton PC.'],
 ['Tes dossiers d’agents','La recherche peut lire d’autres dossiers de rapports, par exemple celui de tes agents.']],'0.10.1':[
 ['Zoom dans les rendus','Molette pour zoomer là où pointe la souris, glisser pour se déplacer, double-clic pour voir l’image à 100 %, bouton Agrandir pour lui laisser la place. L’original est chargé dès que tu zoomes, et les deux images d’une comparaison zooment ensemble.'],
 ['Toutes les variantes','La page Rendus affiche toutes les variantes d’une vue, sans s’arrêter à 24.'],
 ['Des échanges qui préviennent','Une question restée sans réponse arrive dans Décisions, avec un bouton pour la poser de nouveau.'],
 ['Une app plus légère','La pastille d’un agent qui travaille ne clignote plus : elle occupait le processeur sans arrêt.']],'0.10.0':[
 ['Une nouvelle présentation','Chaque projet dit ce qu’il fait, et ses pages s’ouvrent à la place du terminal. Ctrl + Tab passe à l’onglet suivant. L’ancienne présentation revient en un clic dans Réglages.'],
 ['Des rendus en grand','La page Rendus regroupe les images par vue, compare deux variantes et permet de les accepter ou de les refuser sur place.'],
 ['Des projets qui se parlent','Le projet du site peut demander ses dernières images à un autre projet. La réponse revient dans sa conversation. La page Échanges montre tout.'],
 ['Tes notes toujours à portée','Le bouton Notes ouvre tes notes privées à côté du terminal. Elles suivent le projet affiché et ne sont jamais transmises aux agents.'],
 ['Un compteur d’utilisation','Il compte les pages et les boutons, jamais tes textes, pour savoir quoi garder. Il se lit, se coupe et s’efface dans Réglages.']]}
function showNews(){
 const list=versionNews[release];if(!list)return
 $('newsTitle').textContent='Nouveautés de la version '+release;const box=$('newsList');box.replaceChildren()
 for(const [title,text] of list){const c=el('div',box);el('b',c,title);el('p',c,text)}
 if(!$('newsBox').open)$('newsBox').showModal();$('newsOk').focus()
}
// A first installation has nothing to compare with.
function offerNews(){
 if(test||prefs.vu===release)return
 const known=Object.values(store.projects).some(d=>d.records?.length)
 prefs.vu=release;persist();if(known)showNews()
}
$('newsOk').onclick=()=>$('newsBox').close()
function exerciseTalks(){
 const sent=[],real=send,one=sessions.get(1),agent=one.agent,fail=t=>{throw Error('Échanges : '+t)};send=(op,d)=>sent.push({op,...d});one.agent='claude'
 const t={id:'e1',etat:'attend',raison:'Aucune conversation ouverte dans « Autre ».',texte:'<b>images ?</b>',reponse:'',fichiers:[],absents:[],path:p.path,name:'Autre',from:p.path,fromName:'Site',agent:'claude',tab:1,tabTo:0,closed:true,date:''}
 const press=(box,n)=>{const b=[...box.querySelectorAll('button')].find(b=>b.textContent===n);if(!b)fail('bouton '+n);b.click()}
 projects.push({name:'Autre',path:p.path+' 9',folder:''})
 try{
  activate(1);openPage('Échanges',p);if($('talkProject').options.length!==1)fail('projets')
  $('talkText').value='Tes images ?';$('talkText').oninput();press(body,'Envoyer la question');const a=sent.find(m=>m.op==='talkAsk');if(a?.id!==1||a.path!==p.path+' 9'||a.value!=='Tes images ?')fail('question '+JSON.stringify(a))
  talkMessage({op:'talks',mode:'direct',rows:[t]});if($('talks').textContent!=='Échanges · 1'||$('talkList').querySelector('p b')||!/Décisions · 1/.test($('decide').textContent))fail('attente '+$('decide').textContent)
  openPage('Décisions',p);if(!$('talkAsks').textContent.includes('<b>images ?</b>'))fail('décision')
  talkMessage({op:'talks',mode:'direct',rows:[{...t,etat:'arevoir',closed:false,reponse:'Voilà',absents:['C:\\x.png']}]});press($('talkAsks'),'Transmettre la réponse');if(sent.at(-1).op!=='talkGive')fail('transmettre')
  talkMessage({op:'talks',mode:'direct',rows:[{...t,etat:'echec',closed:false}]});press($('talkAsks'),'Poser de nouveau');if(sent.at(-1).op!=='talkAgain')fail('poser de nouveau')
  talkMessage({op:'talks',mode:'accord',rows:[{...t,etat:'transmis',closed:false,tabTo:1}]});if(talkCalls().length||!talkTab(1))fail('en cours')
  panel.close();showNews();if(!$('newsBox').open||$('newsList').children.length!==versionNews[release].length)fail('nouveautés');$('newsOk').click();if($('newsBox').open)fail('fermeture des nouveautés')
 }finally{send=real;one.agent=agent;projects.pop();delete store.projects[p.path+' 9'];talks={mode:'direct',rows:[]};talkHeard=null;talkDraft=talkTo='';if(panel.open)panel.close();showTalks()}
}
