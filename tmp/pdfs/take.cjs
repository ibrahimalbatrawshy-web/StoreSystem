const {chromium}=require('../../web/node_modules/playwright'),{spawn}=require('child_process')
process.env.DEMO_API_PORT='5298';process.env.DEMO_PREVIEW='1';process.env.PORT='3098'
const api=spawn("dotnet",["backend/src/StoreManagement.API/bin/Release/net10.0/StoreManagement.API.dll"],{stdio:'ignore'}),app=spawn(process.execPath,["node_modules/next/dist/bin/next","start","-H","127.0.0.1"],{cwd:'web',stdio:'ignore'})
;(async()=>{const b=await chromium.launch({channel:"msedge"})
try{
for (let folded of [true]){
const p=await b.newPage({viewport:folded?{width:466,height:678}:{width:1246,height:876},deviceScaleFactor:1.5,reducedMotion:'reduce'});p.setDefaultTimeout(4000)
let btn=name=>p.getByRole('button',{name,exact:true}).click(),fill=(l,v)=>p.getByLabel(l,{exact:true}).fill(v)
async function shot(name) {
  await p.evaluate(async()=>{window.scrollTo(0,0);await document.fonts.ready;await Promise.all([...document.images].map(i=>i.decode().catch(()=>{})))})
  const src=await p.screenshot({animations:'disabled'})
  await require('../../web/node_modules/sharp')(src).webp({quality:91}).toFile('tmp/pdfs/'+(folded?'folded-':'open-')+name+'.webp')
}
await new Promise(r=>setTimeout(r,1500));await p.goto('http://127.0.0.1:3098')
await btn('الضروري فقط');await btn('جرّب الديمو')
await fill('بحث','QA-0001');await p.getByRole('button',{name:/QA-0001/}).click();await fill('بحث','')
await shot('pos')
await btn('إتمام البيع النقدي');await btn('عرض الفاتورة');await shot('invoices')
for(const [page,name] of [['المخزون','stock'],['لوحة التحكم','reports'],['الآجل','credit'],['الخزينة','cash'],['المشتريات','supply']]){
  await btn(page)
  if(name==='credit'){await fill('اسم الحساب','شركة النور');await btn('إضافة حساب');await p.getByRole('button',{name:/بيع على الحساب/}).waitFor()}
  if(name==='supply'){await fill('اسم المورد','شركة التوريدات');await btn('إضافة المورد');await fill('رقم فاتورة المورد','B-20');await btn('لصق من Excel');await p.locator('.invoice-paste textarea').fill('QA-0001\t2\t8\nQA-0002\t1\t12');await btn('إضافة للمراجعة')}
  await shot(name)
}
await p.close()
}
}finally{await b.close()}})().finally(()=>{api.kill();app.kill()})



