'use strict';
const el=id=>document.getElementById(id), controls=['accents','short','english','letter','learn'];
let tabId,imported=null;
const invoke=async opt=>(await chrome.scripting.executeScript({target:{tabId},...opt}))[0]?.result;
function view(config){
    el('run').disabled=false;
    el('off').hidden=!config;
    el('run').textContent=config?'Áp dụng cho thẻ này':'Bật cho thẻ này';
    el('info').textContent=config?'Đang bật trong thẻ này':'Chưa bật trong thẻ này';
    if(config)for(const key of controls)el(key).checked=config[key];
    if(config)showPairs().catch(error);else el("pairs").hidden=true;
}
function error(){el('info').textContent='Không dùng được trong thẻ này. Hãy mở trang web cho phép tiện ích.';}
(async()=>{
    try{
        const [tab]=await chrome.tabs.query({active:true,currentWindow:true});
        tabId=tab.id;
        if(!/^https?:/.test(tab.url||''))return error();
        view(await invoke({func:()=>globalThis.vietDung12?.options||null}));
    }catch{error();}
})();
el('pick').onclick=()=>el('file').click();
el('file').onchange=async()=>{
    const file=el('file').files[0];if(!file)return;
    try{
        if(file.size>3000000)throw new Error();
        const data=(await file.text()).replace(/^\uFEFF/,'').split(/\r?\n/);
        if(!['VietDung-1.1','VietDung-1.2','VietDung-2.0'].includes(data.shift()))throw new Error();
        const good=s=>/^[\p{L}\p{M}]+( [\p{L}\p{M}]+){0,3}$/u.test(s||'')&&s.length<=48;
        const pairs=[],skip=[];
        for(const row of data){
            const [k,a,b]=row.split('\t');
            if(k==='rule'&&good(a)&&good(b))pairs.push([a,b]);
            if(k==='name'&&good(a))skip.push(a);
        }
        imported={pairs,skip};
        el('info').textContent=pairs.length+' quy tắc, '+skip.length+' ngoại lệ. Bấm nút bên dưới để áp dụng.';
    }catch{el('info').textContent='Chọn đúng bản sao TSV của Viết Đúng.';}
};
el('run').onclick=async()=>{
    const settings=Object.fromEntries(controls.map(k=>[k,el(k).checked]));
    try{
        await invoke({files:['rules.js','engine.js','content.js']});
        await invoke({func:(s,x)=>globalThis.vietDung12.start(s,x),args:[settings,imported]});
        await chrome.action.setBadgeBackgroundColor({color:'#09785f',tabId});
        await chrome.action.setBadgeText({text:'ON',tabId});
        view(settings);
    }catch{error();}
};
el('off').onclick=async()=>{
    try{
        await invoke({func:()=>globalThis.vietDung12?.stop()});
        await chrome.action.setBadgeText({text:'',tabId});
        view(null);
    }catch{error();}
};

async function showPairs(){
 const rows=await invoke({func:()=>globalThis.vietDung12?.stats||[]});
 el('rows').replaceChildren();
 el('pairs').hidden=!rows.length;
 for(const {a,b,n,accepted} of rows.slice(0,10)){
   const row=document.createElement('p');
   row.textContent=a+' → '+b+'  ·  '+(accepted?'Đã nhớ':n<=2?n+'/2':n+' lần');
   if(n>=2&&!accepted){
      const button=document.createElement('button');
      button.textContent='Ghi nhớ trong thẻ';
      button.onclick=async()=>{
        try{await invoke({func:(x,y)=>globalThis.vietDung12.approve(x,y),args:[a,b]});await showPairs();}catch{error();}
      };
      row.append(button);
   }
   el('rows').append(row);
 }
 el('export').onclick=()=>{
   const data=['VietDung-1.2'];
   for(const {a,b,n,accepted} of rows){
      if(accepted)data.push(['rule',a,b].join('\t'));
      data.push(['log',a,b,n,0,0,accepted?1:0].join('\t'));
   }
   const url=URL.createObjectURL(new Blob(['\uFEFF'+data.join('\r\n')],{type:'text/tab-separated-values;charset=utf-8'}));
   const a=document.createElement('a');a.href=url;a.download='VietDung-Web-1.2.tsv';a.click();setTimeout(()=>URL.revokeObjectURL(url),1000);
 };
}
