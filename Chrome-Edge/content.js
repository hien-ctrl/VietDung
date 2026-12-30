(()=>{
'use strict';
if(globalThis.vietDung12)return;
let engine,owned,token,timer,expire,settings,imported,busy=false;
function allowed(el){
  if(!el||!el.isConnected||el!==document.activeElement||el.readOnly||el.disabled)return false;
  if(el.closest('pre,code,[aria-readonly=true],[aria-disabled=true],[data-vd-ignore],.monaco-editor,.CodeMirror,.cm-editor,[role=searchbox]'))return false;
  if(el.tagName==='INPUT'&&el.type!=='text')return false;
  if(el.tagName!=='TEXTAREA'&&el.tagName!=='INPUT'&&!el.isContentEditable)return false;
  if(el.getAttribute('inputmode')&&/numeric|email|url|tel|decimal/i.test(el.getAttribute('inputmode')))return false;
  const labels=['name','id','aria-label','placeholder','autocomplete'].map(k=>el.getAttribute(k)||'').join(' ');
  if(/pass(word|code|wd)?\b|mật khẩu|one.time|mã xác|captcha|\botp\b|credit.?card|cvv|token|secret|username|log.?in|sign.?in|\bpin\b|search|tìm kiếm|e.?mail|cc-/i.test(labels))return false;
  if(el.form?.querySelector('input[type=password]'))return false;
  return true;
}
function read(el){
  if(!allowed(el)||!document.hasFocus())return;
  if(!el.isContentEditable){
    const pos=el.selectionStart;
    if(pos===null||pos!==el.selectionEnd)return;
    return {pos,before:el.value.slice(Math.max(0,pos-220),pos)};
  }
  const sel=getSelection();
  if(!sel?.isCollapsed||sel.rangeCount!==1||!el.contains(sel.anchorNode))return;
  const node=sel.anchorNode;
  if(node.nodeType!==Node.TEXT_NODE)return;
  const pos=sel.anchorOffset;
  return {pos,node,before:node.data.slice(Math.max(0,pos-220),pos)};
}
function apply(el,ctx,patch){
  const {node,pos}=ctx,a=pos-patch.from.length;
  if(a<0||!ctx.before.endsWith(patch.from)||!allowed(el))return false;
  busy=true;
  try{
    if(!node){
      if(el.maxLength>=0&&el.value.length-patch.from.length+patch.to.length>el.maxLength)return false;
      el.setRangeText(patch.to,a,pos,'end');
      el.dispatchEvent(new InputEvent('input',{data:patch.to,inputType:'insertReplacementText',bubbles:true,composed:true}));
      return true;
    }
    const sel=getSelection(),range=document.createRange();
    if(sel.anchorNode!==node||sel.anchorOffset!==pos||!sel.isCollapsed||node.data.slice(a,pos)!==patch.from)return false;
    range.setStart(node,a);range.setEnd(node,pos);sel.removeAllRanges();sel.addRange(range);
    const ok=document.execCommand('insertText',false,patch.to);
    if(!ok&&node.isConnected&&sel.anchorNode===node)sel.collapse(node,Math.min(node.length,pos));
    return ok;
  }finally{busy=false;}
}

let anchor,settle,expiry;
const decisions=[];
function discard(){clearTimeout(settle);clearTimeout(expiry);anchor=null;}
function validPair(a,b){
  if(a===b||Math.abs(a.length-b.length)>2)return false;
  const fold=t=>t.normalize('NFD').replace(/\p{M}/gu,'').replace(/đ/g,'d');
  if(fold(a)===fold(b))return true;
  const d=Array.from({length:a.length+1},(_,i)=>Array.from({length:b.length+1},(_,j)=>i&&j?0:i+j));
  for(let i=1;i<=a.length;i++)for(let j=1;j<=b.length;j++){
    d[i][j]=Math.min(d[i-1][j]+1,d[i][j-1]+1,d[i-1][j-1]+(a[i-1]!==b[j-1]));
    if(i>1&&j>1&&a[i-1]===b[j-2]&&a[i-2]===b[j-1])d[i][j]=Math.min(d[i][j],1+d[i-2][j-2]);
  }
  return d[a.length][b.length]<=(Math.max(a.length,b.length)>=4?2:1);
}
function tokenAt(text,end){
  const line=text.slice(Math.max(0,end-104),end).split(/[\r\n]/u).pop();
  if(/[@#\\/=<>_{}\x60+|]|\b(?:password|passwd|otp|token|pin|secret|cvv)\b|mật khẩu|mat khau|(?:\d[ .-]*){5}/iu.test(line))return;
  const m=/([\p{L}\p{M}]{2,28})[\s.,;:!?…’”)]*$/u.exec(line);
  if(!m||m.index>0&&!/[\s(“"‘]/u.test(line[m.index-1]))return;
  const word=m[1].normalize().toLowerCase();
  if(m[1].toUpperCase()===m[1]||/\p{Lu}/u.test(m[1].slice(1))||imported?.skip?.some(s=>s.toLowerCase()===word))return;
  let hash=0;
  for(const ch of line.slice(Math.max(0,m.index-20),m.index))hash=(Math.imul(hash,31)+ch.charCodeAt(0))|0;
  return {word,at:end-line.length+m.index,hash};
}
function beforeEdit(ev){
  if(!settings?.learn||busy||!ev.isTrusted||ev.isComposing||!document.hasFocus()||!allowed(ev.target))return;
  const el=ev.target;
  let node,from,to,word;
  if(el.isContentEditable){
    const s=getSelection();
    if(!s||s.rangeCount!==1||s.anchorNode!==s.focusNode||s.anchorNode.nodeType!==Node.TEXT_NODE||!el.contains(s.anchorNode))return;
    node=s.anchorNode;from=Math.min(s.anchorOffset,s.focusOffset);to=Math.max(s.anchorOffset,s.focusOffset);
  }else{node=el;from=el.selectionStart;to=el.selectionEnd;}
  if(from==null||to==null||to-from>29||(!ev.inputType.startsWith('delete')&&from===to))return;
  if(anchor&&anchor.el===el&&anchor.node===node&&from>=anchor.at&&from<=anchor.at+anchor.word.length+2)return;
  const text=node===el?el.value:node.data;
  if(to>from&&!/^[\p{L}\p{M}]{2,28}\s?$/u.test(text.slice(from,to)))return;
  if(to===from)while(to<text.length&&to-from<28&&/\p{L}/u.test(text[to]))to++;
  word=tokenAt(text,to);
  discard();
  if(word){anchor={el,node,...word};expiry=setTimeout(discard,45000);}
}
function finishEdit(el){
  if(!anchor||!settings?.learn||anchor.el!==el)return;
  const ctx=read(el);
  if(!ctx||(ctx.node||el)!==anchor.node)return;
  const found=tokenAt(ctx.before,ctx.before.length);
  if(!found)return;
  found.at+=ctx.pos-ctx.before.length;
  if(found.at!==anchor.at||found.hash!==anchor.hash||found.word===anchor.word)return;
  const a=anchor.word,b=found.word;
  discard();
  if(!validPair(a,b))return;
  const idx=decisions.findIndex(q=>q.a===a&&q.b===b);
  const row=idx<0?{a,b,n:0}:decisions.splice(idx,1)[0];
  row.n++;decisions.unshift(row);if(decisions.length>150)decisions.pop();
}
function approve(a,b){
  const row=decisions.find(q=>q.a===a&&q.b===b&&q.n>=2);
  if(!row)return false;
  imported=imported||{pairs:[],skip:[]};
  imported.pairs=imported.pairs.filter(([key])=>key!==a);imported.pairs.push([a,b]);
  engine=globalThis.buildVietDung12(globalThis.vietDungData,settings,imported);
  row.accepted=true;return true;
}
function onInput(e){
  if(busy||!e.isTrusted)return;
  clearTimeout(timer);
  clearTimeout(settle);
  if(e.isComposing)return;
  if(settings?.learn&&anchor&&allowed(e.target)){
    const el=e.target;
    if(e.inputType==='insertText'&&/^[\s,.!?;:]$/u.test(e.data||''))finishEdit(el);
    else if(!e.inputType.startsWith('delete'))settle=setTimeout(()=>finishEdit(el),820);
  }
  if(e.inputType!=='insertText')return;
  const space=e.data===' '||e.data==='\u00a0',letter=e.data==='l'&&settings.letter;
  if(!space&&!letter)return;
  const el=e.target;if(!allowed(el))return;
  if(el!==owned){engine.clear();owned=el;}
  const at=Date.now(),pending=token;
  timer=setTimeout(()=>{
    if(token!==pending||el!==owned)return;
    const ctx=read(el);if(!ctx)return;
    const change=space?engine.fix(ctx.before):engine.undo(ctx.before,ctx.pos,at);
    if(!change||!apply(el,ctx,change))return;
    if(letter)engine.commit(change.n);
    else{
      engine.remember(change,ctx.pos,Date.now());
      clearTimeout(expire);expire=setTimeout(()=>engine?.clear(),15500);
    }
  },space?12:450);
}
function leave(){discard();clearTimeout(timer);owned=null;engine?.clear();}
function stop(keep=false){
  if(!keep)decisions.length=0;
  document.removeEventListener('beforeinput',beforeEdit,true);document.removeEventListener('input',onInput,true);document.removeEventListener('focusout',leave,true);
  clearTimeout(expire);leave();engine=null;settings=null;token=null;imported=null;
}
function start(opts,custom){
  let personal=custom||imported;stop(true);imported=personal;
  settings=opts;token={};engine=globalThis.buildVietDung12(globalThis.vietDungData,settings,imported);
  document.addEventListener('beforeinput',beforeEdit,true);document.addEventListener('input',onInput,true);document.addEventListener('focusout',leave,true);
}
globalThis.vietDung12={start,stop,approve,get stats(){return decisions.map(q=>({...q}));},get options(){return settings;}};
})();
void 0;
