const fs=require('fs'), {chromium}=require('../../web/node_modules/playwright'), {pathToFileURL}=require('url')
process.chdir(__dirname)
;(async()=>{
 const b=await chromium.launch({channel:'msedge'})
 try{const t=await b.newPage();await t.goto(pathToFileURL(__dirname+'/Full.html').href);await t.emulateMedia({media:'print'})
 console.log(await t.evaluate(async()=>{
 await document.fonts.ready;await Promise.all([...document.images].map(i=>i.decode()))
 return [...document.querySelectorAll('section:not(.cover)')].map(s=>{
 const a=s.querySelector('article')||s, foot=s.querySelector('footer'),last=foot.previousElementSibling
 const free=()=>foot.getBoundingClientRect().top-last.getBoundingClientRect().bottom
 for(let size=19;free()<14&&size>=14;size-=.25)a.style.fontSize=size+'px'
 return [s.id,a.style.fontSize,Math.round(free())]
 }).filter(x=>x[2]<12)
 }))
 await t.pdf({path:'Full-inside.pdf',preferCSSPageSize:true,printBackground:true,tagged:true})
 }finally{await b.close()}
})()
