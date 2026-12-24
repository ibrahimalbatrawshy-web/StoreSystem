const {chromium}=require('../../web/node_modules/playwright'),{spawn}=require('child_process')
process.env.DEMO_API_PORT='5298';process.env.DEMO_PREVIEW='1';process.env.PORT='3098'
const api=spawn("dotnet",["backend/src/StoreManagement.API/bin/Release/net10.0/StoreManagement.API.dll"],{stdio:'ignore'}),app=spawn(process.execPath,["node_modules/next/dist/bin/next","start","-H","127.0.0.1"],{cwd:'web',stdio:'ignore'})
;(async()=>{const b=await chromium.launch({channel:"msedge"})
try{
const p=await b.newPage({viewport:{width:1250,height:870},reducedMotion:'reduce'});p.setDefaultTimeout(4500)
let btn=name=>p.getByRole('button',{name,exact:true}).click(),fill=(l,v)=>p.getByLabel(l,{exact:true}).fill(v)
let shot=async name=>{await p.evaluate(()=>window.scrollTo(0,0)); await p.screenshot({path:'tmp/pdfs/'+name+'.png',animations:'disabled'})}
await new Promise(r=>setTimeout(r,2100));await p.goto('http://127.0.0.1:3098')
await shot('start');await btn('التفاصيل');await shot('privacy');await p.getByRole('dialog').getByText('الضروري فقط',{exact:true}).click()
await btn('استلام المشتريات');await btn('استلم فاتورة مورد');await fill('اسم المورد','شركة النور');await btn('إضافة المورد');await fill('رقم فاتورة المورد','B-20');await btn('لصق من Excel')
await p.locator('.invoice-paste textarea').fill('QA-0001\t2\t8\nQA-0002\t1\t12');await shot('paste');await btn('إضافة للمراجعة');await shot('purchase');await btn('صنف جديد');await fill('اسم الصنف','قهوة سادة ٢٥٠ جم');await fill('الفئة','مشروبات');await btn('توليد باركود');await fill('سعر البيع بالجنيه','30');await shot('product')
await p.goto('http://127.0.0.1:3098');await btn('نقطة البيع')
await fill('بحث','QA-0001');await p.getByRole('button',{name:/QA-0001/}).click();await p.getByLabel('زيادة').click();await shot('buy');await btn('إتمام البيع النقدي');await btn('عرض الفاتورة');await shot('bill')
await p.getByRole('button',{name:/زيادة إرجاع/}).click();await shot('return')
await btn('الآجل');await fill('اسم الحساب','شركة النور');await btn('إضافة حساب');await p.getByRole('button',{name:/بيع على الحساب/}).click()
await fill('بحث','QA-0001');await p.getByRole('button',{name:/QA-0001/}).click();await p.getByLabel('مدفوع الآن').fill('2');await shot('defer');await btn('إتمام البيع الآجل');await btn('الآجل');await shot('debts')
await btn('سجل العمليات');await shot('audit');await btn('الخزينة');await shot('drawer');await btn('لوحة التحكم');await shot('chart');await btn('المخزون');await btn('جرد المخزون')
const lookup=p.getByLabel('بحث الجرد');await lookup.fill('QA-0001');await lookup.press('Enter');await p.getByLabel('الكمية الفعلية QA-0001').fill('150');await shot('stocktake')
}finally{await b.close()}})().finally(()=>{api.kill();app.kill()})



