import fs from 'node:fs';
const [,,html,out]=process.argv;
const t=await (await fetch('http://127.0.0.1:9333/json/new?about:blank',{method:'PUT'})).json(); const ws=new WebSocket(t.webSocketDebuggerUrl); await new Promise(r=>ws.onopen=r);
let id=0;const p=new Map();let car;ws.onmessage=m=>{const d=JSON.parse(m.data);if(d.id){const q=p.get(d.id);d.error?q[1](new Error(JSON.stringify(d.error))):q[0](d.result)}else if(d.method==='Page.loadEventFired')car?.()};
const c=(m,a={})=>new Promise((r,j)=>{p.set(++id,[r,j]);ws.send(JSON.stringify({id,method:m,params:a}))});
await c('Page.enable');const l=new Promise(r=>car=r);await c('Page.navigate',{url:html});await l;
console.log((await c('Runtime.evaluate',{expression:`document.fonts.ready.then(()=>[...document.images].filter(i=>!i.naturalWidth).map(i=>i.src).join()+'|fontes '+[...document.fonts].filter(f=>f.status==='loaded').length+'|'+navigator.userAgent.match(/Chrome.[0-9]+/)[0])`,awaitPromise:true,returnByValue:true})).result.value);
const r=await c('Page.printToPDF',{printBackground:true,preferCSSPageSize:true,generateTaggedPDF:true,generateDocumentOutline:true,transferMode:'ReturnAsStream'});
const f=fs.openSync(out,'w');for(;;){const x=await c('IO.read',{handle:r.stream,size:1<<20});fs.writeSync(f,Buffer.from(x.data,x.base64Encoded?'base64':'utf8'));if(x.eof)break}fs.closeSync(f);await c('Page.close').catch(()=>{});process.exit(0)
