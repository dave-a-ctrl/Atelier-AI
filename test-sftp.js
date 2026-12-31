// A strict local SFTP server for the tests: node test-sftp.js <node_modules/ssh2> <folder> <answer file>
const fs=require('fs'),path=require('path'),crypto=require('crypto')
const {Server,utils}=require(path.resolve(process.argv[2])),root=path.resolve(process.argv[3]),out=process.argv[4]
const {STATUS_CODE:S,OPEN_MODE:O}=utils.sftp
const host=utils.generateKeyPairSync('ed25519'),user=utils.generateKeyPairSync('ed25519'),allowed=utils.parseKey(user.public)
fs.writeFileSync(out+'.key',user.private)
const full=p=>{const f=path.join(root,path.posix.normalize('/'+p));if(f!==root&&!f.startsWith(root+path.sep))throw Error('hors racine');return f}
new Server({hostKeys:[host.private]},client=>{
 client.on('error',()=>{})
 client.on('authentication',c=>{
  if(c.method!=='publickey'||c.username!=='essai'||!c.key.data.equals(allowed.getPublicSSH()))return c.reject(['publickey'])
  if(c.signature&&allowed.verify(c.blob,c.signature,c.hashAlgo)!==true)return c.reject()
  c.accept()
 }).on('ready',()=>client.on('session',yes=>yes().on('sftp',ok=>{
  const s=ok(),open=new Map();let n=0
  // Like a real server, leave when the client has finished.
  s.on('end',()=>client.end())
  const handle=v=>{const b=Buffer.alloc(4);b.writeUInt32BE(++n);open.set(n,v);return b},of=h=>open.get(h.readUInt32BE(0))
  const safe=fn=>(id,...a)=>{try{fn(id,...a)}catch(e){s.status(id,e.code==='ENOENT'?S.NO_SUCH_FILE:S.FAILURE)}}
  const attrs=st=>({mode:st.mode,uid:0,gid:0,size:st.size,atime:st.atimeMs/1000|0,mtime:st.mtimeMs/1000|0})
  const stat=safe((id,p)=>s.attrs(id,attrs(fs.statSync(full(p)))))
  s.on('REALPATH',(id,p)=>s.name(id,[{filename:path.posix.normalize('/'+p).replace(/(.)\/$/,'$1'),longname:'',attrs:{}}]))
  s.on('STAT',stat).on('LSTAT',stat).on('FSTAT',safe((id,h)=>s.attrs(id,attrs(fs.fstatSync(of(h).fd)))))
  s.on('OPEN',safe((id,p,flags)=>{
   fs.appendFileSync(out+'.log',(flags&O.WRITE?'ecriture ':'lecture ')+p+'\n')
   s.handle(id,handle({fd:fs.openSync(full(p),flags&O.WRITE?'w+':'r')}))
  }))
  s.on('READ',safe((id,h,off,len)=>{const b=Buffer.alloc(len),k=fs.readSync(of(h).fd,b,0,len,off);k?s.data(id,b.subarray(0,k)):s.status(id,S.EOF)}))
  s.on('WRITE',safe((id,h,off,data)=>{fs.writeSync(of(h).fd,data,0,data.length,off);s.status(id,S.OK)}))
  s.on('CLOSE',safe((id,h)=>{const v=of(h);if(v.fd!==undefined)fs.closeSync(v.fd);open.delete(h.readUInt32BE(0));s.status(id,S.OK)}))
  s.on('OPENDIR',safe((id,p)=>s.handle(id,handle({list:fs.readdirSync(full(p)).map(f=>({filename:f,longname:f,attrs:attrs(fs.statSync(path.join(full(p),f)))}))}))))
  s.on('READDIR',safe((id,h)=>{const v=of(h);if(!v.list.length||v.done)return s.status(id,S.EOF);v.done=true;s.name(id,v.list)}))
  s.on('MKDIR',safe((id,p)=>{fs.mkdirSync(full(p));s.status(id,S.OK)})).on('REMOVE',safe((id,p)=>{fs.unlinkSync(full(p));s.status(id,S.OK)}))
  s.on('SETSTAT',id=>s.status(id,S.OK)).on('FSETSTAT',id=>s.status(id,S.OK))
  // Version 3 of the protocol: no rename over an existing file.
  s.on('RENAME',safe((id,a,b)=>{if(fs.existsSync(full(b)))throw Error('existe');fs.renameSync(full(a),full(b));s.status(id,S.OK)}))
 })))
}).listen(0,'127.0.0.1',function(){
 const blob=Buffer.from(host.public.split(' ')[1],'base64')
 fs.writeFileSync(out,this.address().port+'|'+crypto.createHash('sha256').update(blob).digest('base64').replace(/=+$/,'')+'|'+out+'.key')
})
