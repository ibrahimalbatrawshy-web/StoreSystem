const sharp=require('../../web/node_modules/sharp'),fs=require('fs');
const desk="desktop/StoreManagement.Desktop/Brand/",src="output/brand/Dokkanji.png";
fs.mkdirSync(desk,{recursive:true});
(async()=>{
const sizes=[16,24,32,48,64,128,256],base=sharp(src).extract({left:1336,top:68,width:686,height:686});
await sharp(src).resize(620).png().toFile('web/public/dokkanji.png');
fs.copyFileSync('web/public/dokkanji.png',desk+'Dokkanji.png');
await base.clone().resize(180).flatten({background:'#fff'}).png().toFile('web/src/app/apple-icon.png')
const images=await Promise.all(sizes.map(n=>base.clone().resize(n).png().toBuffer()))
const header=Buffer.alloc(6+16*sizes.length);header[2]=1;header[4]=sizes.length;
let pos=header.length
images.forEach((img,i)=>{const k=6+i*16;header[k]=header[k+1]=sizes[i]%256;header[k+4]=1;header[k+6]=32;header.writeUInt32LE(img.length,k+8);header.writeUInt32LE(pos,k+12);pos+=img.length})
const ico=Buffer.concat([header,...images])
for(const file of [desk+'Dokkanji.ico','web/src/app/favicon.ico','output/brand/Dokkanji.ico'])fs.writeFileSync(file,ico)
fs.writeFileSync('output/brand/Dokkanji-icon.png',images.at(-1))
})()
