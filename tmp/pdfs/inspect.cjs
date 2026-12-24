const {chromium}=require('../../web/node_modules/playwright');
(async()=>{let b=await chromium.launch({channel:'msedge'});try{
let p=await b.newPage({viewport:{width:375,height:720}});await p.goto('http://127.0.0.1:3187');await p.locator('.privacy-bar').screenshot({path:__dirname+'/cookie-preview.png'});await p.locator('.privacy-more').click();await p.locator('.privacy-modal').screenshot({path:__dirname+'/cookie-modal.png'});
}finally{await b.close()}})()
