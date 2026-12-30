globalThis.buildVietDung12=(data,options,custom)=>{
  const dict=new Map(),skip=new Set((custom?.skip||[]).map(s=>s.normalize().toLowerCase()));
  const group={'Thêm dấu':'accents','Viết tắt':'short','Tiếng Anh':'english'};
  for(const [a,b,g] of data){
    if(group[g]&&!options[group[g]])continue;
    dict.set(a.normalize().toLowerCase(),{b,g});
  }
  for(const [a,b] of custom?.pairs||[])dict.set(a.normalize().toLowerCase(),{b,g:'custom'});
  const stack=[];
  const norm=s=>s.normalize().toLowerCase();
  function fix(before){
    if(!/[ \u00a0]$/.test(before))return;
    const end=before.replace(/[ \u00a0.,;:!?…'"\u2019\u201D)]+$/u,'');
    const tail=before.slice(end.length);
    if(!end||tail.length>5||/[@#\\/=<>_{}\x60+|]/.test(end.split(/[\s]/).at(-1)))return;
    const line=end.split(/\r?\n/).pop();
    if(/=>|==|!=|:=|\+\+|&&|\|\||[{}]|^\s*(?:#include|\/\/|def |var |let |const |class |import |function |public |private )|\w+\s*=\s*\S/.test(line)||line.split('\x60').length%2===0)return;
    const match=end.match(/(?:^|[\s“"'(])([\p{L}\p{M}]+(?:[ \u00a0][\p{L}\p{M}]+){0,3})$/u);
    if(!match)return;
    const words=match[1].split(/[ \u00a0]/u);
    let best;
    for(let i=words.length-1;i>=0;i--){
      const part=words.slice(i).join(' '), key=norm(part);
      if(skip.has(key))return;
      const hit=dict.get(key);
      if(!hit)continue;
      if(words.slice(i).some(w=>skip.has(norm(w))))return;
      if(hit.g!=='custom'&&/\p{Ll}\p{Lu}/u.test(part))continue;
      const upper=part===part.toUpperCase();
      if(upper&&hit.g==='Viết tắt')continue;
      const to=upper?hit.b.toUpperCase():hit.b.split(' ').map((s,k)=>/^\p{Lu}/u.test(words[i+k]||'')?s.charAt(0).toUpperCase()+s.slice(1):s).join(' ');
      const from=end.slice(-part.length);
      if(to!==from)best={from,to,tail};
      if(hit.g==='custom')break;
    }
    if(!best)return;
    return {from:best.from+tail,to:best.to+tail};
  }
  function fresh(now){while(stack.length&&now-stack[0].time>15000)stack.shift();}
  function remember(change,position,now){
    fresh(now);
    if(stack.length===32)stack.shift();
    stack.push({...change,start:position-change.from.length,time:now});
  }
  function undo(before,position,now){
    fresh(now);
    const n=before.match(/(?:^|\s)(l+)$/u)?.[1].length;
    if(!n||n>stack.length)return;
    let out=before.slice(0,-n),first=out.length;
    for(const item of stack.slice(-n).reverse()){
      let i=item.start-(position-before.length);
      if(i<0||out.slice(i,i+item.to.length)!==item.to)return;
      first=Math.min(first,i);out=out.slice(0,i)+item.from+out.slice(i+item.to.length);
    }
    return {from:before.slice(first),to:out.slice(first),n};
  }
  return {fix,remember,undo,clear:()=>{stack.length=0;},commit:n=>stack.splice(-n)};
};
void 0;
