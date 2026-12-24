const {spawn}=require('child_process'),{chromium}=require('../../web/node_modules/playwright'),fs=require('fs');
process.chdir(__dirname+'/../../web')
const cfg='playwright.manual.config.ts'
const api=spawn('../backend/src/StoreManagement.API/bin/Release/net10.0/StoreManagement.API.exe',[],{env:{...process.env,STORE_WEB_SQL:''},windowsHide:true})
const next=spawn(process.execPath,['node_modules/next/dist/bin/next','start','-H','127.0.0.1','-p','3188'],{windowsHide:true})
const url='http://127.0.0.1:3188'
;(async()=>{const b=await chromium.launch({channel:'msedge'})
try{
for(let i=0;i<30;i++){try{if((await fetch(url)).ok)break}catch{}await new Promise(r=>setTimeout(r,300))}
const p=await b.newPage({viewport:{width:1360,height:800},deviceScaleFactor:1.6});await p.goto(url)
await p.locator('.privacy-more').click()
await p.locator('.privacy-modal').screenshot({path:__dirname+'/policy-new.png'})
await p.getByRole('dialog').getByText('الضروري فقط',{exact:true}).click()
await p.locator('.staff-header').screenshot({path:__dirname+'/bar-new.png'})
await p.getByRole('button',{name:'جرّب الديمو'}).click()
for(let i=0;i<7;i++)await p.locator('.products .item:enabled').nth(i).click({timeout:5000})
await p.locator('#cart').screenshot({path:__dirname+'/cart-new.png'})
fs.writeFileSync(cfg,'export default {testDir:"./tests",use:{baseURL:"'+url+'",channel:"msedge"}}')
const t=spawn(process.execPath,['node_modules/@playwright/test/cli.js','test','--config='+cfg,'privacy.spec.ts','cart-layout.spec.ts','landing.spec.ts','--workers=3','--reporter=list','--timeout=12000'],{stdio:'inherit',windowsHide:true})
await new Promise(r=>t.on('exit',r))
}finally{await b.close();next.kill();api.kill();if(fs.existsSync(cfg))fs.unlinkSync(cfg)}})()

