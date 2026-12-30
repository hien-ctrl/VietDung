const fs=require('fs');
const icons=fs.readFileSync("VietDung.ico");
for(let i=0;i<icons.readUInt16LE(4);i++){
 let pos=6+16*i,n=icons[pos],length=icons.readUInt32LE(pos+8),start=icons.readUInt32LE(pos+12);
 if([16,32,48,128].includes(n))fs.writeFileSync("../Chrome-Edge/"+n+".png",icons.subarray(start,start+length))
}
const map=new Map();
for(const file of ["Rules.tsv","Extra.tsv"])for(const row of fs.readFileSync(file,"utf8").replace(/^\uFEFF/,'').trim().split(/\r?\n/)){
 let [a,b,c]=row.split('\t');if(a&&b&&c)map.set(a.toLowerCase(),[a,b,c]);
}
fs.writeFileSync("../Chrome-Edge/rules.js","globalThis.vietDungData="+JSON.stringify([...map.values()])+";\nvoid 0;\n")
console.log("Browser dictionary",map.size);

