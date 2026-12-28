// The archive stays on disk. Keep machine-generated values separate from personal notes.
const autoFields=['permanent','memo','next','progress']
function importHandoff(d,h,force=false){
 if(!h)return false
 if(d.automatic===false&&!force)return false
 if(d.sourceStamp===h.stamp&&!force)return false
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
if(typeof module!=='undefined')module.exports={memoryText,importHandoff,renderSources}
