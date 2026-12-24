from pathlib import Path
d=Path('desktop/StoreManagement.Desktop')
w=Path('web/src/app')
def edit(p,*edits):
 x=p.read_bytes().decode('utf8')
 newline='\r\n' if '\r\n' in x else '\n'
 x=x.replace('\r\n','\n')
 for a,b in edits:
  assert a in x,a
  x=x.replace(a,b)
 p.write_bytes(x.replace('\n',newline).encode())
s=Path('tmp/pdfs/capture.cjs').read_text(encoding='utf-8-sig')
s=s.replace("const p=await b.newPage({viewport:{width:1250,height:870},reducedMotion:'reduce'});p.setDefaultTimeout(4500)", """for (let folded of [false,true]){
const p=await b.newPage({viewport:folded?{width:466,height:678}:{width:1246,height:876},deviceScaleFactor:1.5,reducedMotion:'reduce'});p.setDefaultTimeout(4000)""")
s=s[:s.index('let shot=')]+"""async function shot(name) {
  await p.evaluate(async()=>{window.scrollTo(0,0);await document.fonts.ready;await Promise.all([...document.images].map(i=>i.decode().catch(()=>{})))})
  const src=await p.screenshot({animations:'disabled'})
  await require('../../web/node_modules/sharp')(src).webp({quality:91}).toFile('tmp/pdfs/'+(folded?'folded-':'open-')+name+'.webp')
}
await new Promise(r=>setTimeout(r,1500));await p.goto('http://127.0.0.1:3098')
await btn('الضروري فقط');await btn('جرّب الديمو')
await fill('بحث','QA-0001');await p.getByRole('button',{name:/QA-0001/}).click();await fill('بحث','')
await shot('pos')
if(folded)await p.getByRole('button',{name:/عرض السلة/}).click()
await btn('إتمام البيع النقدي');await btn('عرض الفاتورة');await shot('invoices')
for(const [page,name] of [['المخزون','stock'],['لوحة التحكم','reports'],['الآجل','credit'],['الخزينة','cash'],['المشتريات','supply']]){
  await btn(page)
  if(name==='credit'){await fill('اسم الحساب','شركة النور');await btn('إضافة حساب');await p.getByRole('button',{name:/بيع على الحساب/}).waitFor()}
  if(name==='supply'){await fill('اسم المورد','شركة التوريدات');await btn('إضافة المورد');await fill('رقم فاتورة المورد','B-20');await btn('لصق من Excel');await p.locator('.invoice-paste textarea').fill('QA-0001\\t2\\t8\\nQA-0002\\t1\\t12');await btn('إضافة للمراجعة')}
  await shot(name)
}
await p.close()
}
"""+s[s.index('}finally'):]
Path('tmp/pdfs/take.cjs').write_text(s,encoding='utf8')
