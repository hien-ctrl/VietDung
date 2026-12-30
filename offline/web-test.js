const assert=require("node:assert/strict");
require('../Chrome-Edge/rules.js');require('../Chrome-Edge/engine.js');
const cfg={accents:true,short:true,english:true,letter:true};
const e=globalThis.buildVietDung12(globalThis.vietDungData,cfg);
function type(s,engine=e){
  let text='';engine.clear();for(const word of s.split(' ')){
    text+=word+' ';const f=engine.fix(text);
    if(f){engine.remember(f,text.length,100);text=text.slice(0,-f.from.length)+f.to;}
  }
  return text.trimEnd();
}
for(let [input,expected] of [
['toi dang hoc','tôi đang học'],['đc kh mik','được không mình'],['uống sửa tươi','uống sữa tươi'],['sữa xe','sửa xe'],['xin nghĩ học','xin nghỉ học'],['suy nghỉ','suy nghĩ'],['Teh studnet','The student'],['https://x.com/teh','https://x.com/teh'],['const teh = foo','const teh = foo'],['Tôi đnag học tiếng Việt','Tôi đang học tiếng Việt'],['khôgn','không'],['đnag','đang']]){
 assert.equal(type(input),expected);console.log('OK web',input);
}
assert.equal(type("teh",globalThis.buildVietDung12(globalThis.vietDungData,cfg,{skip:['Teh']})),'teh');
assert.equal(type("lanx",globalThis.buildVietDung12(globalThis.vietDungData,cfg,{pairs:[['lanx','Lan']]})),'Lan');
let s=type("đnag khôgn")+' ';
for(const expected of ['đang khôgn ','đnag khôgn ']){
  s+='l';let p=e.undo(s,s.length,150);assert.ok(p);s=s.slice(0,-p.from.length)+p.to;e.commit(1);assert.equal(s,expected);
}
assert.equal(e.undo(s+'l',s.length+1,300),undefined);
type('đnag');assert.equal(e.undo('đang l',6,16000),undefined);assert.equal(e.undo('đang làm',8,250),undefined);
console.log('Web undo, names, dictionary, expiry passed');
