// In-memory event tests for text and contenteditable editors. No installed browser or live site is touched.
const assert=require('node:assert/strict'),listeners=new Map();
global.document={
  activeElement:null,hasFocus:()=>true,
  addEventListener:(key,handler)=>listeners.set(key,handler),
  removeEventListener:key=>listeners.delete(key)
};
global.Node={TEXT_NODE:3};
global.InputEvent=class{constructor(type,options){Object.assign(this,{type},options)}};
require('../Chrome-Edge/rules.js');require('../Chrome-Edge/engine.js');require('../Chrome-Edge/content.js');
function field(type='text'){
 const el={tagName:'INPUT',type,value:'',readOnly:false,disabled:false,isConnected:true,closest:()=>null,
   selectionStart:0,selectionEnd:0,maxLength:200,getAttribute:()=>null,dispatchEvent:()=>true,
   setRangeText(s,a,b){this.value=this.value.slice(0,a)+s+this.value.slice(b);this.selectionEnd=this.selectionStart=a+s.length;}};
 document.activeElement=el;
 return el;
}
const sleep=n=>new Promise(r=>setTimeout(r,n));
function input(el,data){listeners.get("input")({target:el,isTrusted:true,inputType:'insertText',data});}
async function word(el,value){
 el.value+=value;el.selectionEnd=el.selectionStart=el.value.length;input(el,value.at(-1));
 await sleep(32);
}
(async()=>{
 global.vietDung12.start({learn:true,letter:true,english:true,accents:true,short:true});
 let x=field();
 await word(x,'đnag ');await word(x,'khôgn ');assert.equal(x.value,'đang không ');
 await word(x,'l');await sleep(490);assert.equal(x.value,'đang khôgn ');
 await word(x,'l');await sleep(490);assert.equal(x.value,'đnag khôgn ');
 await word(x,'mik ');await word(x,'l');await word(x,'àm ');await sleep(490);
 assert.equal(x.value,'đnag khôgn mình làm ');
 for(const type of ['password','email','number','tel','url']){
   x=field(type);await word(x,'teh ');assert.equal(x.value,'teh ');
 }
 x=field();x.getAttribute=k=>k==='autocomplete'?'one-time-code':null;
 await word(x,'teh ');assert.equal(x.value,'teh ');
 x=field();x.value='teh ';x.selectionEnd=4;x.selectionStart=0;input(x,' ');await sleep(40);assert.equal(x.value,'teh ');
 x=field();x.tagName='DIV';x.isContentEditable=true;
 const node={nodeType:3,data:'Tôi uống sửa ',isConnected:true};
 x.contains=t=>t===node;
 let range;
 const selection={isCollapsed:true,rangeCount:1,anchorNode:node,anchorOffset:node.data.length,removeAllRanges(){},addRange(r){range=r;}};
 global.getSelection=()=>selection;
 document.createRange=()=>({setStart(n,p){this.start=p},setEnd(n,p){this.end=p}});
 document.execCommand=(key,unused,val)=>{assert.equal(key,'insertText');node.data=node.data.slice(0,range.start)+val+node.data.slice(range.end);return true;};
 input(x,' ');await sleep(32);assert.equal(node.data,'Tôi uống sữa ');
 x=field();const learnWord=async ()=>{
  await word(x,'viêen ');
  const start=x.value.length-6;
  x.selectionStart=start;x.selectionEnd=start+5;
  listeners.get('beforeinput')({target:x,isTrusted:true,inputType:'insertText'});
  x.value=x.value.slice(0,start)+'viên';x.selectionStart=x.selectionEnd=x.value.length;
  input(x,'n');await word(x,' ');
 };
 await learnWord();assert.equal(global.vietDung12.stats.length,1);assert.equal(global.vietDung12.stats[0].n,1);
 await learnWord();assert.equal(global.vietDung12.stats[0].n,2);
 assert.equal(global.vietDung12.approve('viêen','viên'),true);
 await word(x,'viêen ');assert.equal(x.value,'viên viên viên ');
 console.log('OK web corrections after two manual edits');
 global.vietDung12.stop();assert.equal(listeners.size,0);
 console.log('OK simulated input, two L undos, normal l, password & OTP exclusions, selection guard, contenteditable, deactivation');
})().catch(e=>{console.error(e);process.exitCode=1;global.vietDung12.stop()});
