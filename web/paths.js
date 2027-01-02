// Mapping by terminal cells keeps wide glyphs and surrogate pairs aligned.
function logicalLine(term,row){
 const buffer=term.buffer.active
 let first=row-1,last=first
 // Windows drops the line break after a full row: an indented row is a new line, whatever the terminal says.
 const follows=y=>{const l=buffer.getLine(y);return !!l?.isWrapped&&!!l.translateToString(false,0,2).trim()}
 while(first>0&&row-first<32&&follows(first))first--
 while(last-first<64&&follows(last+1))last++
 let line='',cells=[]
 for(let y=first;y<=last;y++){
  const l=buffer.getLine(y)
  if(!l)break
  for(let x=0;x<term.cols;x++){
   const cell=l.getCell(x)
   if(!cell||cell.getWidth()===0)continue
   const chars=cell.getChars()||' '
   for(let i=0;i<chars.length;i++)cells.push({x:x+1,y:y+1})
   line+=chars
  }
 }
 return {line:line.trimEnd(),cells,first,last}
}
function pathSpans(line){
 const result=[]
 const pattern=/(?:file:\/\/\/)?[a-z]:[\\/]|(?<![^\s"'«(\[\x60@])(?:\/(?:mnt\/)?[a-z]\/|(?:\.{1,2}|~|[\p{L}\d_.-]+)[\\/]|[\p{L}\d_-][\p{L}\d._-]*\.[a-z][a-z\d]{0,12}(?=[\s:),;\x60"'»\]#.]|$))/giu
 let match
 while((match=pattern.exec(line))){
  let start=match.index,text=match[0]
  if(/[\\/]$/.test(text)){
   const tail=line.slice(pattern.lastIndex)
   const end=tail.search(/["\x60<>|?*»“”│\r\n]|[,:;]\s|\s(?:[—–→]|->|(?:file:\/\/\/)?[a-z]:[\\/])|\s{3,}|\]\(|\s(?:et|ou|dans|puis)\s(?=[\w.-]+[\\/])/i)
   text+=end<0?tail:tail.slice(0,end)
   if(line[start-1]==="'")text=text.split("'")[0]
   text=text.trimEnd().replace(/[,;!]+$/,'')
   pattern.lastIndex=Math.max(pattern.lastIndex,start+text.length)
  }
  result.push({start,text})
 }
 return result
}
// The sentence keeps its punctuation, the address keeps its own parentheses.
function trimAddress(text){
 const count=c=>text.split(c).length
 for(;;){
  const last=text.at(-1)
  if(/[.,;:!?'’*…]/.test(last)||last===')'&&count(')')>count('(')||last===']'&&count(']')>count('['))text=text.slice(0,-1)
  else return text
 }
}
const addressSigns='[^\\s<>"\\x60│┃║|{}\\\\^«»“”]+'
function webSpans(line){
 const result=[]
 for(const m of line.matchAll(new RegExp('(?:https?://|www\\.(?=[\\p{L}\\d-]+\\.))'+addressSigns,'giu'))){
  // In D:\sites\www.exemple.fr, www is a folder.
  if(/[\p{L}\d_\\/.@-]/u.test(line[m.index-1]||' '))continue
  const text=trimAddress(m[0])
  if(/^(?:https?:\/\/|www\.)[\p{L}\d[]/iu.test(text))result.push({start:m.index,text,whole:m[0]})
 }
 return result
}
const isBar=c=>c==='│'||c==='┃'||c==='║'
// The clicked line and its neighbours, without frames. In a table, only the clicked column is read.
function around(term,row,col){
 const here=logicalLine(term,row)
 const at=here.cells.findIndex(c=>c.y===row&&c.x>=col)
 if(at<0||at>=here.line.length||isBar(here.line[at]))return null
 let lo=0,hi=Infinity
 if(here.first===here.last)for(let i=0;i<here.line.length;i++)if(isBar(here.line[i])){
  if(i<at)lo=here.cells[i].x
  else{hi=here.cells[i].x;break}
 }
 const cut=l=>{
  let from=l.cells.findIndex(c=>c.x>lo),to=from
  if(from<0)return {text:'',from:0}
  if(lo||hi<Infinity)while(to<l.line.length&&l.cells[to].x<hi)to++
  else to=l.line.length
  const raw=l.line.slice(from,to),lead=raw.match(/^[\s│┃║›•●⎿]*/)[0]
  const text=raw.slice(lead.length).replace(/[\s│┃║]+$/,'')
  // A new item of a list never continues the line above. A dash may also belong to the name of a folder.
  return {text,from:from+lead.length,item:/[›•●⎿]/.test(lead),dash:/^(?:[-*]|\d+\.)\s/.test(text),full:l.cells[from+lead.length+text.length-1]?.x>=Math.min(hi-2,term.cols)-6}
 }
 const framed=l=>[lo,hi].every(x=>!x||x===Infinity||isBar(l.line[l.cells.findIndex(c=>c.x===x)]))
 const lines=[cut(here)],cursor=at-lines[0].from
 let zero=0
 for(let y=here.first;y>0&&zero<3;zero++){
  const l=logicalLine(term,y),part=cut(l)
  if(!part.text||!framed(l)||lines[0].item)break
  lines.unshift(part);y=l.first
 }
 for(let y=here.last+2,n=0;n<3;n++){
  const l=logicalLine(term,y),part=cut(l)
  if(!part.text||!framed(l)||part.item)break
  lines.push(part);y=l.last+2
 }
 return {lines,zero,cursor}
}
// Where a path may end on its last line: whatever follows it in the sentence is left out, longest first.
function readings(text,cursor){
 const words=text.split(' '),out=[]
 for(let n=Math.min(words.length,16);n>0;n--){
  const part=words.slice(0,n).join(' ')
  if(part.length<=cursor)break
  out.push(part,part.replace(/[.,;:!?)\]}»”"’'\x60…]+$/,''))
 }
 return out.filter(Boolean)
}
function candidates(term,row,col){
 const near=around(term,row,col)
 if(!near||near.cursor<0)return []
 const {lines,zero,cursor}=near,line=lines[zero].text,choices=[]
 const absolute=/^(?:file:\/\/\/)?[a-z]:[\\/]/i
 // Every way to continue on the next lines, longest first. The host keeps the one that exists.
 const extend=(k,text)=>{
  let whole=[text],all=[]
  for(let i=k+1;i<lines.length&&i<=k+3&&!absolute.test(lines[i].text);i++){
   const next=lines[i].text
   if(i>=zero)all=[...readings(next,i===zero?cursor:0).flatMap(end=>whole.flatMap(t=>[t+end,t+' '+end])),...all]
   if(/[:*?"<>|]/.test(next))break
   whole=whole.flatMap(t=>[t+next,t+' '+next])
  }
  return all
 }
 const own=pathSpans(line).filter(p=>p.start<=cursor&&cursor<p.start+p.text.length)
 if(!own.some(hit=>absolute.test(hit.text)))for(let k=zero-1;k>=0;k--){
  const prev=pathSpans(lines[k].text).pop()
  if(prev&&prev.start+prev.text.length===lines[k].text.length)choices.push(...extend(k,prev.text))
 }
 for(const hit of own){
  if(hit.start+hit.text.length===line.length)choices.push(...extend(zero,hit.text))
  choices.push(hit.text)
 }
 const left=line.slice(0,cursor+1).split(/[\s"'«(\[\x60@]/).pop()
 const right=line.slice(cursor+1).split(/[\s"'»\]\x60]/)[0]
 choices.push(left+right,line)
 return [...new Set(choices.filter(Boolean))]
}
// A client only cuts an address that is longer than its line.
function webAt(term,row,col){
 const near=around(term,row,col)
 if(!near||near.cursor<0)return ''
 const {lines,zero,cursor}=near
 for(let k=zero;k>=0;k--){
  for(const span of webSpans(lines[k].text)){
   let whole=span.whole,end=k
   const long=t=>t.length>=term.cols-12||lines[k].full&&t.length>=lines[k].text.length
   while(span.start+span.whole.length===lines[k].text.length&&lines[end].full&&end+1<lines.length){
    const next=lines[end+1].text.match(new RegExp('^'+addressSigns,'u'))?.[0]||''
    if(!next||lines[end+1].dash||/^(?:https?:|www\.)/i.test(next)||!long(whole+next))break
    whole+=next;end++
    if(next.length<lines[end].text.length)break
   }
   const inside=k===zero?span.start<=cursor&&cursor<span.start+span.text.length:end>zero||end===zero&&!/\s/.test(lines[zero].text.slice(0,cursor+1))
   if(inside)return trimAddress(whole)
  }
 }
 return ''
}
function installPaths(term,id,send){
 // Some clients give the address of a link beside its text.
 let hovered=''
 term.options.linkHandler={allowNonHttpProtocols:true,activate(){},hover(e,uri){hovered=uri;if(/^file:/i.test(uri))peekShow([uri],e,id)},leave(){hovered='';peekHide()}}
 // Capture the pointer before xterm or mouse-aware TUIs consume a Ctrl+click.
 const screen=term.element.querySelector('.xterm-screen')
 screen.addEventListener('mousedown',e=>{
  if(!e.ctrlKey||e.button!==0)return
  const r=screen.getBoundingClientRect()
  const row=term.buffer.active.viewportY+1+Math.floor((e.clientY-r.top)*term.rows/r.height)
  const col=1+Math.floor((e.clientX-r.left)*term.cols/r.width)
  const url=/^https?:/i.test(hovered)?hovered:webAt(term,row,col)
  const files=url?[]:candidates(term,row,col)
  if(!url&&/^file:/i.test(hovered))files.unshift(hovered)
  if(!url&&!files.length)return
  e.preventDefault();e.stopImmediatePropagation()
  if(url)send('openUrl',{id,value:url})
  else send('reveal',{id,files,value:files[0]})
 },true)
 // The same readings of the path as a Ctrl + click at this place.
 const filesAt=e=>{const r=screen.getBoundingClientRect();return candidates(term,term.buffer.active.viewportY+1+Math.floor((e.clientY-r.top)*term.rows/r.height),1+Math.floor((e.clientX-r.left)*term.cols/r.width))}
 term.registerLinkProvider({
  provideLinks(row,done){
   const {line,cells}=logicalLine(term,row),links=[],web=webSpans(line)
   const add=({start,text},title,file)=>{
    const a=cells[start],b=cells[start+text.length-1]
    if(!a||!b||a.y>row||b.y<row)return
    links.push({range:{start:a,end:b},text,activate(){},
     hover(e){if(file&&/\.(?:png|jpe?g|bmp|gif)/i.test(line))return peekShow(filesAt(e),e,id);term.element.title=title},
     leave(){term.element.removeAttribute('title');if(file)peekHide()}})
   }
   for(const w of web)add(w,'Ctrl + clic pour ouvrir dans le navigateur')
   for(const f of pathSpans(line))if(!web.some(w=>f.start<w.start+w.text.length&&w.start<f.start+f.text.length))add(f,'Ctrl + clic pour afficher dans l’Explorateur',true)
   done(links)
  }
 })
}
if(typeof module!=='undefined')module.exports={logicalLine,candidates,pathSpans,webSpans,webAt}
