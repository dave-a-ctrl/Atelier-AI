// Mapping by terminal cells keeps wide glyphs and surrogate pairs aligned.
function logicalLine(term,row){
 const buffer=term.buffer.active
 let first=row-1,last=first
 while(first>0&&row-first<32&&buffer.getLine(first)?.isWrapped)first--
 while(last-first<64&&buffer.getLine(last+1)?.isWrapped)last++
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
function candidates(term,row,col){
 const {line,cells,first,last}=logicalLine(term,row)
 const cursor=cells.findIndex(c=>c.y===row&&c.x>=col)
 if(cursor<0||cursor>=line.length)return []
 const hits=pathSpans(line).filter(p=>p.start<=cursor&&cursor<p.start+p.text.length)
 const choices=[]
 const clean=s=>s.replace(/^[\s│┃›•●⎿]+/,'').trimEnd()
 const prior=first?clean(logicalLine(term,first).line):''
 const next=clean(logicalLine(term,last+2).line)
 const prev=pathSpans(prior).pop()
 if(prev&&prev.start+prev.text.length===prior.length&&!/^(?:file:\/\/\/)?[a-z]:/i.test(clean(line))){
  choices.push(prev.text+clean(line),prev.text+' '+clean(line))
 }
 for(const hit of hits){
  if(next&&hit.start+hit.text.length===line.length)choices.push(hit.text+next,hit.text+' '+next)
  choices.push(hit.text)
 }
 const prefix=line.slice(0,cursor+1),suffix=line.slice(cursor+1)
 const left=prefix.split(/[\s"'«(\[\x60@]/).pop()
 const right=suffix.split(/[\s"'»\]\x60]/)[0]
 choices.push(left+right,clean(line))
 return [...new Set(choices.filter(Boolean))]
}
function installPaths(term,id,send){
 // Capture the pointer before xterm or mouse-aware TUIs consume a Ctrl+click.
 const screen=term.element.querySelector('.xterm-screen')
 screen.addEventListener('mousedown',e=>{
  if(!e.ctrlKey||e.button!==0)return
  const r=screen.getBoundingClientRect()
  const row=term.buffer.active.viewportY+1+Math.floor((e.clientY-r.top)*term.rows/r.height)
  const col=1+Math.floor((e.clientX-r.left)*term.cols/r.width)
  const files=candidates(term,row,col)
  if(!files.length)return
  e.preventDefault();e.stopImmediatePropagation()
  send('reveal',{id,files,value:files[0]})
 },true)
 term.registerLinkProvider({
  provideLinks(row,done){
   const {line,cells}=logicalLine(term,row),links=[]
   for(const {start,text} of pathSpans(line)){
    const a=cells[start],b=cells[start+text.length-1]
    if(!a||!b||a.y>row||b.y<row)continue
    links.push({range:{start:a,end:b},text,activate(){},
     hover(){term.element.title='Ctrl + clic pour afficher dans l’Explorateur'},
     leave(){term.element.removeAttribute('title')}})
   }
   done(links)
  }
 })
}
if(typeof module!=='undefined')module.exports={logicalLine,candidates,pathSpans}
