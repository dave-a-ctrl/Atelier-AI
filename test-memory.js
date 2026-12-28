const assert=require('node:assert/strict')
const {memoryText,importHandoff,renderSources}=require('./memory')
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
console.log('OK: mémoire, limites, conservation des accès, verrouillage et confidentialité')
