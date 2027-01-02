// The archive stays on disk. Keep machine-generated values separate from personal notes.
const autoFields=['permanent','memo','next','progress']
// The same report, wherever its folder is now.
const reportId=stamp=>(stamp||'').split('\\').pop()
function importHandoff(d,h,force=false){
 if(!h)return false
 if(d.automatic===false&&!force)return false
 if(reportId(d.sourceStamp)===reportId(h.stamp)&&!force)return false
 if(h.warning&&!h.memo&&!h.permanent&&!h.next)return false
 d.locks??={}
 if(!d.sourceStamp){
  for(const key of autoFields)if(d[key]&&!force)d.locks[key]=true
 }
 for(const key of autoFields){
  if(force)delete d.locks[key]
  if(d.locks[key])continue
  if(h[key])d[key]=h[key]
  else if(key!=='permanent'&&h.memo)d[key]=''
 }
 // A session without new assets must not erase the previous working set.
 if(h.renders?.length||!d.autoRenders||force)d.autoRenders=h.renders||[]
 if(h.links?.length||!d.autoLinks||force)d.autoLinks=h.links||[]
 d.sourceStamp=h.stamp
 d.sourceName=h.source
 d.sourceType=h.structured?'Fiche structurée':'Extraction du rapport'
 return true
}
function memoryText(d){
 const parts=[
  ['Consignes personnelles',d.rules,650],
  ['Projet et décisions durables',d.permanent,700],
  ['Prochaine étape',d.next,500],
  ['Avancement',d.progress,160],
  ['Opérations consignées',d.ops,320],
  ['État et précautions',d.memo,1200]
 ]
 return parts.filter(([,v])=>v?.trim()).map(([label,v,n])=>label+' : '+v.trim().slice(0,n)).join('\n').slice(0,3200)
}
function renderSources(d){
 const out=[]
 for(const item of [d.gallery&&{name:'Mon dossier',path:d.gallery},...(d.autoRenders||[]),...d.links.filter(l=>/rendu/i.test(l.name))]){
  if(item&&!out.some(o=>o.path.toLowerCase()===item.path.toLowerCase()))out.push(item)
 }
 return out
}
// What the window saves is one value: anything else has been damaged.
const wholeStore=v=>!!v&&[v.projects,v.prefs].every(o=>o&&typeof o==='object'&&!Array.isArray(o))&&[v.prompts,v.tabs].every(Array.isArray)
// Something of its own: what comes from a report can be read again.
const holds=d=>!!(d.rules||d.private||autoFields.some(k=>d[k]&&(d.locks?.[k]||!d.sourceStamp))||[d.records,d.messages,d.links].some(v=>v?.length))
// Folders that have such a memory here, listed or not. A damaged record blocks nothing.
const kept=store=>Object.keys(store.projects).filter(k=>{try{return holds(store.projects[k])}catch{return false}})
// Every absolute path kept in a record.
const held=d=>[d.activeRender,d.gallery,d.cover,...[d.links,d.autoLinks,d.autoRenders].flatMap(v=>(v||[]).map(l=>l?.path))].filter(Boolean)
// Applies each move once, oldest first. Its id is saved in the same value as the memory: an interrupted move runs again at the next start.
function relocate(store,projects,tabs){
 const done=store.moves??=[]
 let count=0
 for(const m of projects.flatMap(q=>q.moves||[]).filter(m=>!done.includes(m.id)).sort((a,b)=>a.id<b.id?-1:1)){
  const d=store.projects[m.from],other=store.projects[m.to]
  if(d){
   const now=v=>m.now[m.files.indexOf(v)]??v
   const next={...d,activeRender:now(d.activeRender),gallery:now(d.gallery),cover:now(d.cover)}
   for(const key of ['links','autoLinks','autoRenders'])if(d[key])next[key]=d[key].filter(Boolean).map(l=>({...l,path:now(l.path)}))
   if(!other||holds(next)||!holds(other)){
    // Never erased: kept aside under its own key.
    if(other&&holds(other))store.projects[m.to+' · '+m.id]=other
    store.projects[m.to]=next
   }
   delete store.projects[m.from]
   // A project leaving a wrong folder gives back the memory kept aside there. Only a move id holds a colon, never a folder name.
   const aside=Object.keys(store.projects).filter(k=>k.startsWith(m.from+' · ')&&k.includes(':',m.from.length)).pop()
   if(aside){store.projects[m.from]=store.projects[aside];delete store.projects[aside]}
   count++
  }
  for(const t of tabs)if(t.path===m.from)t.path=m.to
  done.push(m.id)
 }
 return count
}
if(typeof module!=='undefined')module.exports={wholeStore,memoryText,importHandoff,renderSources,held,kept,relocate}
