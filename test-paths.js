global.self=global
const {Terminal}=require('./bin/lib/package/lib/xterm.js')
const {candidates,pathSpans}=require('./paths.js')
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
 console.log('OK: xterm paths, wrapping, Unicode and line references')
}
run().catch(e=>{console.error(e.message);process.exitCode=1})
