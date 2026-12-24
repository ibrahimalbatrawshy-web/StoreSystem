const {spawn}=require('child_process')
const env={...process.env,DEMO_PREVIEW:"1",PORT:'3097',DEMO_API_PORT:'5298',NEXT_PUBLIC_STORE_MODE:"demo"}
const kill=[],log=require('fs').openSync('../output/rc-verify.log','w')
function start(cmd,args){let proc=spawn(cmd,args,{env,stdio:['ignore',log,log]});kill.push(proc);return proc}
;(async()=>{
try{
const api=await fetch('http://127.0.0.1:5298/api/v1/demo/start').catch(()=>null);
if(!api)start('dotnet',['../backend/src/StoreManagement.API/bin/Release/net10.0/StoreManagement.API.dll'])
start(process.execPath,['node_modules/next/dist/bin/next','start','-H','127.0.0.1'])
await new Promise(r=>setTimeout(r,2400))
let proc=start(process.execPath,['node_modules/@playwright/test/cli.js','test','--config','../tmp/pdfs/verify.cjs','--workers=3','--reporter=list'])
process.exitCode=await new Promise(resolve=>proc.on('exit',resolve))
}finally{for(const proc of kill)if(proc.exitCode===null)proc.kill()}
})()
