global.self=global
const {Terminal}=require('../bin/lib/package/lib/xterm.js')
const {candidates,pathSpans}=require('../web/paths.js')
const assert=require('node:assert/strict')
async function run(){
 const path='D:\\Mes projets\\Démo 3D (final)\\Notes de reprise.md'
 for(const line of ['Fichier : '+path+':12:6','Lire «'+path+'»','📂 '+path,'Voir "'+path+'" puis ouvrir']){
  const t=new Terminal({cols:24,rows:15})
  await new Promise(resolve=>t.write(line,resolve))
  const options=candidates(t,2,4)
  assert.ok(options.some(item=>item.startsWith(path)),JSON.stringify(options))
  t.dispose()
 }
 const t=new Terminal({cols:80,rows:10})
 await new Promise(resolve=>t.write('Fichier : D:\\Mes projets\\Démo 3D (final)\\Notes de\r\n   reprise.md',resolve))
 for(const [row,col] of [[1,15],[2,5]])assert.ok(candidates(t,row,col).includes(path))
 for(const raw of ['src/file.ts','./src/foo.js','../docs/a.md','/mnt/d/Images/a.png','/c/dev/readme.txt','file:///D:/Project/a.png']){
  assert.equal(pathSpans('→ '+raw)[0].text,raw)
 }
 assert.equal(pathSpans('C:\\a.txt et D:\\b.txt').length,2)
 const {webSpans,webAt}=require('../web/paths.js')
 const show=async(cols,text)=>{const t=new Terminal({cols,rows:14});await new Promise(resolve=>t.write(text.replaceAll('\n','\r\n'),resolve));return t}
 const report='D:\\Docs\\Rapports\\2026-12-30_154354_147_Atelier AI.md',half='D:\\Docs\\Rapports\\2026-12-30_154354_147_Atelier'
 for(const [name,text,clicks] of [
  ['retrait','  Voir '+half+'\n  AI.md',[[1,20],[2,4]]],
  ['cadre','│ '+half+'   │\n│ '+'AI.md'.padEnd(half.length)+'   │',[[1,20],[2,4]]],
  ['trois lignes','  D:\\Docs\\Rapports\\\n  2026-12-30_154354_147_Atelier\n  AI.md',[[1,10],[2,10],[3,4]]],
  ['tableau','│ Rapport │ '+half+' │ oui │\n│         │ '+'AI.md'.padEnd(half.length)+' │     │\n├─────────┼─',[[1,20],[2,14]]]
 ]){
  const t=await show(90,text)
  for(const [row,col] of clicks){const c=candidates(t,row,col);assert.ok(c.includes(report),name+' ligne '+row+' '+JSON.stringify(c))}
  t.dispose()
 }
 // The sentence goes on after the path, and a folder may be cut before its dash.
 const cut=async(text,clicks,want)=>{const t=await show(90,text);for(const [row,col] of clicks){const c=candidates(t,row,col);assert.ok(c.includes(want),text+' ligne '+row+' '+JSON.stringify(c))}t.dispose();}
 for(const tail of [' : la suite',' (dernière ligne : 4)','. Puis D:/autre/b.md','). Voir aussi src\\a.js, et "x" ?'])await cut('  Voir '+half+'\n  AI.md'+tail,[[1,20],[2,4]],report)
 await cut('  Voir D:\\Docs\\Projet A\n  - fichiers\\Notes.md.',[[1,12],[2,8]],'D:\\Docs\\Projet A - fichiers\\Notes.md')
 const folder=await show(90,'  D:\\Docs\\Rapports\\\n  suite.md. Fin'),order=candidates(folder,1,8)
 assert.ok(order.indexOf('D:\\Docs\\Rapports\\suite.md')<order.indexOf('D:\\Docs\\Rapports\\'),'fichier avant dossier')
 // ConPTY sends no line break after a row that is exactly full.
 const full=await show(half.length+2,'  '+half+'  AI.md : suite');for(const [row,col] of [[1,20],[2,4]])assert.ok(candidates(full,row,col).includes(report),'ligne pleine '+row)
 const own=await show(90,'  Voir D:\\Docs\\a\n  b.md et D:\\Docs\\c.md');assert.equal(candidates(own,2,16)[0],'D:\\Docs\\c.md')
 const many=await show(90,Array(7).fill('  D:\\Docs\\un deux trois quatre cinq six sept huit').map((l,i)=>i?l.replace('D:\\Docs\\',''):l).join('\n'));assert.ok(candidates(many,3,8).length<700,'trop de lectures')
 const list=await show(90,'  • '+half+'\n  • AI.md')
 assert.ok(!candidates(list,1,20).includes(report),'liste')
 for(const [text,want] of [['Voir www.atelierexemple.fr/projets.','www.atelierexemple.fr/projets'],['(https://fr.wikipedia.org/wiki/Pont_(ponts))','https://fr.wikipedia.org/wiki/Pont_(ponts)'],['[site](https://a.fr/b?c=1#d), puis','https://a.fr/b?c=1#d'],['http://localhost:3000','http://localhost:3000']])assert.equal(webSpans(text)[0]?.text,want)
 for(const text of ['D:\\sites\\www.exemple.fr\\index.html','www/index.html','www.txt','https://'])assert.equal(webSpans(text).length,0,text)
 const url='https://www.atelierexemple.fr/projets/exemple/galerie?langue=fr&page=2'
 const cutUrl=await show(50,'  '+url.slice(0,46)+'\n  '+url.slice(46)+' puis la suite')
 for(const [row,col] of [[1,20],[2,5]])assert.equal(webAt(cutUrl,row,col),url)
 assert.equal(webAt(cutUrl,2,url.length-46+6),'')
 const words=await show(80,'  Voir www.atelierexemple.fr\n  puis la suite')
 assert.equal(webAt(words,1,12),'www.atelierexemple.fr');assert.equal(webAt(words,2,4),'')
 const auto=await show(30,'Lien '+url)
 for(const row of [1,2,3])assert.equal(webAt(auto,row,8),url)
 console.log('OK: xterm paths, web links, frames, wrapping, Unicode and line references')
}
run().catch(e=>{console.error(e.message);process.exitCode=1})
