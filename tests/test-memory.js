const assert=require('node:assert/strict')
const {wholeStore,memoryText,importHandoff,renderSources,held,kept,relocate}=require('../web/memory')
assert(wholeStore({projects:{},prefs:{},prompts:[],tabs:[]}))
for(const v of [null,undefined,3,[],{},{projects:[],prefs:{},prompts:[],tabs:[]},{projects:{},prefs:null,prompts:[],tabs:[]},{projects:{},prefs:{},prompts:[]}])assert(!wholeStore(v))
const project={rules:'Consignes',private:'Ne pas transmettre',links:[{name:'Mon accès',path:'x'}]}
const old={stamp:'1',source:'1.md',permanent:'Objectif',memo:'État 1',next:'Action',progress:'10 %',
 renders:[{name:'Dossier',path:'D:/Images'}],links:[{name:'Objet',path:'D:/Objet.blend'}]}
assert(importHandoff(project,old))
assert(!importHandoff(project,old))
assert(memoryText(project).includes('Objectif'))
assert(!memoryText(project).includes(project.private))
project.locks.next=true
project.next='Choix manuel'
const newer={stamp:'2',source:'2.md',structured:true,memo:'État 2',next:'Action 2',progress:'60 %'}
assert(importHandoff(project,newer))
assert.equal(project.next,'Choix manuel')
assert.equal(project.memo,'État 2')
assert.equal(project.permanent,'Objectif')
assert.equal(renderSources(project).length,1)
assert.equal(project.autoLinks[0].name,'Objet')
assert.equal(project.links[0].name,'Mon accès')
project.automatic=false
assert(!importHandoff(project,old))
assert(importHandoff(project,old,true))
assert.equal(project.next,old.next)
assert.equal(project.private,'Ne pas transmettre')
assert(!importHandoff(project,{stamp:'broken',warning:'incomplet'},true))
const large='Long '.repeat(1000)
assert(memoryText({rules:large,permanent:large,memo:large,next:large,progress:large}).length<=3200)
// A moved project: the memory follows once, whatever the number of starts.
const link={name:'Scène',path:'D:\\A\\s.blend'}
const store={projects:{'D:\\A':{private:'à garder',cover:'D:\\A\\c.png',links:[link,{name:'Autre',path:'D:\\AB\\x.md'}],autoLinks:[link]}}}
const files=held(store.projects['D:\\A'])
assert.equal(files.length,4)
const move=(n,from,to,files,now)=>({id:'2026-12-30T00:00:0'+n,from,to,files,now})
const list=[{path:'D:\\B',moves:[move('1','D:\\A','D:\\B',files,files.map(f=>f.replace('D:\\A\\','D:\\B\\')))]}]
const tabs=[{path:'D:\\A'},{path:'D:\\AB'}],before=JSON.stringify(store)
assert.equal(relocate(store,list,tabs),1)
const moved=store.projects['D:\\B']
assert.equal(moved.private,'à garder')
assert.deepEqual([moved.cover,moved.links[0].path,moved.links[1].path,moved.autoLinks[0].path],['D:\\B\\c.png','D:\\B\\s.blend','D:\\AB\\x.md','D:\\B\\s.blend'])
assert.deepEqual(tabs.map(t=>t.path),['D:\\B','D:\\AB'])
assert(!store.projects['D:\\A'])
// Stopped before the memory was written: the next start gives the same result.
const again=JSON.parse(before)
assert.equal(relocate(again,list,[]),1)
assert.deepEqual(again,store)
store.projects['D:\\A']={private:'nouveau projet au même endroit'}
assert.equal(relocate(store,list,tabs),0)
assert.equal(store.projects['D:\\A'].private,'nouveau projet au même endroit')
// An existing memory at the destination is kept aside, never erased.
store.projects['D:\\C']={private:'déjà là'}
list[0].moves.push(move('2','D:\\B','D:\\C',[],[]))
assert.equal(relocate(store,list,tabs),1)
assert.equal(store.projects['D:\\C'].private,'à garder')
assert(Object.values(store.projects).some(d=>d.private==='déjà là'))
// It comes back once the project leaves that folder.
list[0].moves.push(move('3','D:\\C','D:\\D',[],[]))
assert.equal(relocate(store,list,tabs),1)
assert.equal(store.projects['D:\\D'].private,'à garder')
assert.equal(store.projects['D:\\C'].private,'déjà là')
// A record that only repeats a report never hides a real memory.
store.projects['D:\\E']={links:[],memo:'du rapport',sourceStamp:'D:\\E\\r.md|5|9'}
assert.deepEqual(kept(store).sort(),['D:\\A','D:\\C','D:\\D'])
list[0].moves.push(move('4','D:\\E','D:\\D',[],[]))
assert.equal(relocate(store,list,tabs),1)
assert.equal(store.projects['D:\\D'].private,'à garder')
// The same report in another folder is not imported again over manual changes.
const seen={links:[],sourceStamp:'D:\\A\\r.md|5|9',memo:'corrigé'}
assert(!importHandoff(seen,{stamp:'D:\\B\\r.md|5|9',memo:'ancien'}))
console.log('OK: déplacement, mémoire, limites, conservation des accès, verrouillage et confidentialité')
