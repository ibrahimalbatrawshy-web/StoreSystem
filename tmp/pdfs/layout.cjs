const fs=require('fs'), {chromium}=require('../../web/node_modules/playwright'), {pathToFileURL}=require('url')
process.chdir(__dirname)
const ar=n=>String(n).replace(/\d/g,c=>'٠١٢٣٤٥٦٧٨٩'[c])
const groups=[],pages=[]
for(const line of fs.readFileSync('book.txt','utf8').replaceAll('\uFEFF','').replace('SystemStore Shared','Dokkanji Shared').replace('SystemStore العادي','Dokkanji العادي').replace('|open-reports','|start').split(/\r?\n/).filter(Boolean)){
 if(line.startsWith('#'))groups.push(line.slice(1))
 else if(line.startsWith('@')){const [title,path,img]=line.slice(1).split('|');pages.push({title,path,img,lines:[],group:groups.length,n:pages.length+4})}
 else pages.at(-1).lines.push(line)
}
const logo='<img class="logo" src="../../output/brand/Dokkanji.png">'
const top=(text,n)=>'<header>'+logo+'<b>'+text+'</b></header>'
let html='<!DOCTYPE html><html lang="ar" dir="rtl"><meta charset="utf-8"><title>دكّانجي | دليل الاستخدام</title><link rel="stylesheet" href="book.css"><body>'
html+='<section class="cover">'+logo+'<div class="ct"><p>دليل صاحب المحل والكاشير ومسؤول المخزن</p><h1>من أول فاتورة<br> <em>لآخر الشهر.</em></h1><p>كتاب استخدام دكّانجي للويب وويندوز</p></div><div class="receipt"><strong>وردية تدريبية</strong><div><span>رصيد البداية</span>١٠٠ ج.م</div><div><span>بيع نقدي</span>٧٢ ج.م</div><div><span>مرتجع</span>٣٠ ج.م</div><div><b>النقد المتوقع</b><b>١٤٢ ج.م</b></div><aside></aside></div><div class="coverfoot">٦ فصول　 /　 ٣٦ درس عملي　 /　 نسخة عربية مصوّرة</div></section>'
for(let k=0;k<2;k++){
 html+='<section id="p'+(k+2)+'" class="toc">'+top('فهرس الدليل　 '+ar(k+1)+' من ٢')+'<h1>'+(k?'الحسابات والمتابعة':'ابدأ من هنا')+'</h1><p class="intro">'+(k?'اختار اسم الدرس للوصول إليه. اضغط «الفهرس» أسفل أي صفحة للرجوع.':'لو دي أول مرة تستخدم البرنامج، ابدأ بالفصل الأول. لو بتدور على مهمة معينة اضغط اسمها.')+'</p>'
 for(let i=k*3;i<k*3+3;i++)html+='<h3><i>'+ar(i+1)+'</i>'+groups[i]+'</h3>'+pages.filter(p=>p.group===i+1).map(p=>'<a href="#p'+p.n+'"><span>'+p.title+'</span><b>'+ar(p.n)+'</b></a>').join('')
 html+=k?'<div class="note">الصور للتوضيح من بيانات تدريب. بعض اللقطات من الإصدار السابق باسم SystemStore. الأرقام والأزرار بتختلف حسب النسخة والصلاحيات.</div>':'<div class="jump"><a href="#p3">باقي الفهرس　←</a><a href="https://storesystem-production-22f9eeb8.up.railway.app/">افتح تجربة الويب</a><a href="#p39">جرّب وردية كاملة</a></div>'
 html+='</section>'
}
for(const p of pages){
 let body='',table=false,step=0
 for(const line of p.lines.slice(1)){
  if(table && !line.startsWith(':')){body+='</table>';table=false}
  if(line[0]==='!')body+='<div class="note"><b>خد بالك　</b>'+line.slice(1)+'</div>'
  else if('=:'.includes(line[0])){
   if(!table){body+='<table>';table=true}
   body+='<tr>'+line.slice(1).split('|').map(c=>'<td>'+c+'</td>').join('')+'</tr>'
  }else if(line[0]==='~')body+='<pre>'+line.slice(1)+'</pre>'
  else{let [a,b]=line.split('|');body+='<div class="step"><i>'+ar(++step)+'</i><p><b>'+a+'</b>　'+b+'</p></div>'}
 }
 const desktop=p.img?.startsWith('mac-')
 html+='<section id="p'+p.n+'" class="lesson">'+top('الفصل '+ar(p.group)+'　 /　 '+groups[p.group-1])+'<article><h1>'+p.title+'</h1><div class="path">'+p.path+'</div><p class="intro">'+p.lines[0]+'</p>'+(p.img?'<figure><img src="'+(desktop?'../../web/public/showcase/'+p.img+'.webp':p.img+'.png')+'"><figcaption>'+(desktop?'ويندوز':'الويب')+'　 /　 '+p.title+'</figcaption></figure>':'')+body+'</article></section>'
}
const foot=(n)=>'<footer><a href="#p'+(n===2?3:n<22?2:3)+'">الفهرس</a><span>دليل استخدام دكّانجي　 •　 الويب وويندوز</span><b>'+ar(n)+' / ٣٩</b></footer>'
html=html.split('</section>').map((s,i)=>i<39?s+(i?foot(i+1):'')+'</section>':s).join('')
fs.writeFileSync('book.html',html)
fs.writeFileSync('index.json',JSON.stringify({groups,pages}))
;(async()=>{
 const b=await chromium.launch({channel:'msedge'})
 try{const t=await b.newPage();await t.goto(pathToFileURL(__dirname+'/book.html').href);await t.emulateMedia({media:'print'})
 console.log(await t.evaluate(async()=>{
 await document.fonts.ready;await Promise.all([...document.images].map(i=>i.decode()))
 return [...document.querySelectorAll('section:not(.cover)')].map(s=>{
 const a=s.querySelector('article')||s, foot=s.querySelector('footer'),last=foot.previousElementSibling
 const free=()=>foot.getBoundingClientRect().top-last.getBoundingClientRect().bottom
 for(let size=19;free()<14&&size>=14;size-=.25)a.style.fontSize=size+'px'
 return [s.id,a.style.fontSize,Math.round(free())]
 }).filter(x=>x[1]||x[2]>170)
 }))
 await t.pdf({path:'inside.pdf',preferCSSPageSize:true,printBackground:true,tagged:true})
 }finally{await b.close()}
})()
