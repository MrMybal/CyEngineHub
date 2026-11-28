// Real Chromium file:// checks. No documentation server or desktop input.
// Set CYDOC_BROWSER to a local Chrome/Edge executable on other machines.
import {spawn} from 'node:child_process';
import {readFile,writeFile,mkdir,mkdtemp,access,realpath,lstat,rm} from 'node:fs/promises';
import {resolve,join,dirname} from 'node:path';
import {pathToFileURL} from 'node:url';
import assert from 'node:assert/strict';
const work=resolve(import.meta.dirname,'..'),repo=resolve(work,'..');
const root=join(repo,'Documentation'),out=join(repo,'artifacts/cydoc-0.2.0-qa');
const candidates=[process.env.CYDOC_BROWSER,'C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe','C:/Program Files/Google/Chrome/Application/chrome.exe'].filter(Boolean);
let executable;
for(const candidate of candidates)if(await access(candidate).then(()=>true,()=>false)){executable=candidate;break;}
assert(executable,'Set CYDOC_BROWSER to a local Chromium executable');
await mkdir(join(work,'.cache'),{recursive:true});await mkdir(out,{recursive:true});
const profile=await mkdtemp(join(work,'.cache/browser-qa-'));
const child=spawn(executable,['--headless=new','--remote-debugging-port=0',`--user-data-dir=${profile}`,'--no-first-run','--no-default-browser-check','--disable-background-networking','about:blank'],{windowsHide:true,stdio:'ignore'});
const delay=ms=>new Promise(resolve=>setTimeout(resolve,ms));
let socket,sequence=0,session,checks=0;
const pending=new Map(),errors=[],remoteRequests=[];
function send(method,params={},sessionId){return new Promise((resolve,reject)=>{
 const id=++sequence,timer=setTimeout(()=>{pending.delete(id);reject(Error('CDP timeout: '+method));},15000);
 pending.set(id,{resolve,reject,timer});socket.send(JSON.stringify({id,method,params,...(sessionId?{sessionId}:{})}));
});}
const call=(method,params={})=>send(method,params,session);
async function js(expression){
 const response=await call('Runtime.evaluate',{expression,returnByValue:true,awaitPromise:true,userGesture:true});
 if(response.exceptionDetails)throw Error(JSON.stringify(response.exceptionDetails));
 return response.result.value;
}
async function until(expression){
 for(let attempt=0;attempt<100;attempt++){if(await js(expression))return;await delay(50);}
 throw Error('Reader condition: '+expression);
}
function check(value,message){assert(value,message);checks++;console.log('PASS '+message);}
const base=pathToFileURL(join(root,'Documentation.html')).href;
async function open(id,locale='en',anchor='',state=''){
 await call('Page.navigate',{url:base+`#/${locale}/${id}${anchor?'/'+anchor:''}${state?'?'+state:''}`});
 await until(`document.documentElement.lang===${JSON.stringify(locale)}&&!!document.querySelector('article.prose')&&location.hash.includes(${JSON.stringify('/'+id)})`);
 const title=manifest.pages.find(p=>p.id===id&&p.locale===locale)?.title;
 await until(`document.querySelector('.article-title h1')?.textContent===${JSON.stringify(title)}`);
}
async function screenshot(name){const shot=await call('Page.captureScreenshot',{format:'png'});await writeFile(join(out,name+'.png'),Buffer.from(shot.data,'base64'));}
const manifest=JSON.parse(await readFile(join(root,'DocData/manifest.json'),'utf8'));
try{
 let debug;
 for(let attempt=0;attempt<200;attempt++){
  debug=await readFile(join(profile,'DevToolsActivePort'),'utf8').catch(()=>null);
  if(debug)break;
  if(child.exitCode!==null)throw Error('Headless browser exited: '+child.exitCode);
  await delay(50);
 }
 assert(debug,'Headless browser did not expose its local debugger');
 const [port,path]=debug.trim().split(/\r?\n/);
 socket=new WebSocket(`ws://127.0.0.1:${port}${path}`);
 await new Promise((resolve,reject)=>{socket.addEventListener('open',resolve,{once:true});socket.addEventListener('error',reject,{once:true});});
 socket.addEventListener('message',event=>{
  const message=JSON.parse(String(event.data)),request=pending.get(message.id);
  if(request){clearTimeout(request.timer);pending.delete(message.id);message.error?request.reject(Error(JSON.stringify(message.error))):request.resolve(message.result);return;}
  if(message.sessionId!==session)return;
  if(message.method==='Runtime.exceptionThrown')errors.push(message.params.exceptionDetails);
  if(message.method==='Network.requestWillBeSent'&&/^https?:/.test(message.params.request.url))remoteRequests.push(message.params.request.url);
 });
 const {targetId}=await send('Target.createTarget',{url:'about:blank'});
 ({sessionId:session}=await send('Target.attachToTarget',{targetId,flatten:true}));
 await call('Page.enable');await call('Runtime.enable');await call('Network.enable');
 await call('Network.emulateNetworkConditions',{offline:true,latency:0,downloadThroughput:-1,uploadThroughput:-1});
 await call('Emulation.setDeviceMetricsOverride',{width:1440,height:1000,deviceScaleFactor:1,mobile:false});
 for(const page of manifest.pages){
  await open(page.id,page.locale);
  check(await js("!document.querySelector('.callout')?.textContent.includes('Page not found')"),`${page.locale}/${page.id} opens from file:// while offline`);
 }
 await open('welcome');
 await js("document.querySelector('[data-cydoc-id=workspace-gallery]').scrollIntoView({block:'center'})");
 await until("[...document.querySelectorAll('.cy-gallery img')].some(img=>img.complete&&img.naturalWidth>0)");
 check(await js("location.protocol==='file:'&&document.querySelector('.content-steps .step-result').textContent.includes('Expected result')"),'First-session tutorial renders expected results locally');
 await js("document.querySelector('[data-reading-mode]').click()");
 check(await js("document.querySelector('#app').classList.contains('reading-mode')&&!!document.querySelector('.header-search input')"),'Reading mode keeps global search available');
 await js("document.querySelector('[data-reading-mode]').click()");
 await js("window.scrollTo({top:0,behavior:'instant'})");await screenshot('welcome-en-desktop');
 await js("document.querySelector('select[aria-label=\"Documentation language\"]').value='fr';document.querySelector('select[aria-label=\"Documentation language\"]').dispatchEvent(new Event('change',{bubbles:true}))");
 await until("document.documentElement.lang==='fr'");
 check(await js("location.hash.startsWith('#/fr/welcome')"),'Language switch preserves the current chapter');
 await js("document.querySelector('.pagination-next').click()");
 await until("location.hash==='#/fr/navigation'&&document.querySelector('h1').textContent==='Navigation et états des tâches'");
 check(true,'Next follows the translated authored learning path');
 await open('projects','en','required-choices','media=project-creation');
 await until("document.querySelector('[data-cydoc-id=project-creation] img')?.naturalWidth>0");
 check(await js("!!document.getElementById('required-choices')&&document.querySelectorAll('.content-steps .step-result').length===4"),'Contextual anchor/media URL and all project tutorial outcomes render');
 await js("document.querySelector('.diagram-expand').click()");
 check(await js("document.querySelector('.diagram-dialog').open&&!document.fullscreenElement&&!!document.querySelector('.diagram-dialog .diagram-description[open]')"),'Diagram enlargement remains inside the reader with its text alternative');
 await screenshot('project-diagram-en');
 await call('Input.dispatchKeyEvent',{type:'keyDown',key:'Escape',code:'Escape',windowsVirtualKeyCode:27});
 await call('Input.dispatchKeyEvent',{type:'keyUp',key:'Escape',code:'Escape',windowsVirtualKeyCode:27});
 await until("!document.querySelector('.diagram-dialog').open");
 check(await js("document.activeElement.classList.contains('diagram-expand')"),'Escape restores focus to the diagram control');
 await js("document.dispatchEvent(new KeyboardEvent('keydown',{key:'k',ctrlKey:true,bubbles:true}));const q=document.querySelector('.search-form input');q.value='HubFirstProject';q.dispatchEvent(new Event('input',{bubbles:true}))");
 await until("document.querySelector('dialog.search-dialog').open&&!!document.querySelector('.search-result[href=\"#/en/projects/required-choices\"]')");
 check(true,'Local search finds the tutorial section');
 await js("document.querySelector('dialog.search-dialog').close()");
 await open('welcome','fr','','media=workspace-gallery');
 await until("!!document.querySelector('.cy-gallery [role=tab]')&&document.querySelector('.cy-gallery img')?.naturalWidth>0");
 await js("document.querySelectorAll('.cy-gallery [role=tab]')[1].click()");
 await until("document.querySelector('.cy-gallery .image-layer img')?.src.includes('project-creation.png')&&document.querySelector('.cy-gallery .image-layer img').naturalWidth>0");
 await js("document.querySelector('.gallery-content [data-action=expand]').click()");
 check(await js("!!document.querySelector('.media-expanded')&&!document.fullscreenElement"),'Local gallery switches images and enlarges inside the window');
 await js("document.dispatchEvent(new KeyboardEvent('keydown',{key:'Escape',bubbles:true}))");
 await open('troubleshooting','fr','common-symptoms');
 await js("document.querySelector('#common-symptoms').nextElementSibling.nextElementSibling.open=true");
 await screenshot('troubleshooting-fr-desktop');
 for(const width of [640,390]){
  await call('Emulation.setDeviceMetricsOverride',{width,height:900,deviceScaleFactor:1,mobile:false});
  for(const id of ['welcome','projects','conversion','troubleshooting']){
   await open(id,'fr');
   check(await js("document.documentElement.scrollWidth<=innerWidth+1"),`${width}px ${id} has no horizontal document overflow`);
  }
  await js("document.getElementById('common-symptoms').scrollIntoView({block:'start'});document.querySelector('#common-symptoms').nextElementSibling.nextElementSibling.open=true");
  await screenshot(`troubleshooting-fr-${width}`);
 }
 await open('welcome','fr');
 await js("document.querySelector('[data-menu]').click()");
 check(await js("document.querySelector('#app').classList.contains('menu-open')"),'Narrow-screen navigation stays available');
 await js("document.querySelector('[data-menu]').click();document.querySelector('[data-set-theme=paper]').click()");
 await call('Page.reload');await until("document.querySelector('#app')?.dataset.theme==='paper'&&!!document.querySelector('article')");
 check(true,'Reader theme persists after a file:// reload');
 await call('Page.navigate',{url:pathToFileURL(join(root,'index.html')).href+'?legacy=1#/fr/overview/first-session'});
 await until("location.pathname.endsWith('/Documentation.html')&&document.querySelector('h1')?.textContent==='Bienvenue dans CyEngineHub'");
 check(await js("location.search==='?legacy=1'&&location.hash==='#/fr/overview/first-session'&&!!document.getElementById('first-session')"),'Legacy entry and alias retain the locale, query and explicit section');
 check(remoteRequests.length===0,'Reader attempted no HTTP/HTTPS resource requests');
 check(errors.length===0,'Reader raised no uncaught browser exceptions');
 await writeFile(join(out,'results.json'),JSON.stringify({checks,base,offline:true,pages:manifest.pages.length,remoteRequests,errors},null,2)+'\n');
 console.log(`Browser QA: ${checks} checks. Captures and results: ${out}`);
}catch(error){
 if(session&&socket?.readyState===WebSocket.OPEN){
  await screenshot('failure').catch(()=>{});
  await writeFile(join(out,'failure.json'),JSON.stringify({message:error.message,errors,remoteRequests},null,2)+'\n');
 }
 throw error;
}finally{
 if(socket?.readyState===WebSocket.OPEN)await Promise.race([send('Browser.close').catch(()=>{}),delay(2000)]);
 socket?.close();
 if(child.exitCode===null)await Promise.race([new Promise(resolve=>child.once('exit',resolve)),delay(3000)]);
 if(child.exitCode===null)child.kill();
 for(const request of pending.values()){clearTimeout(request.timer);request.reject(Error('Browser closed'));}
 // Only this run's disposable local profile is removed, after closing Chromium.
 const cacheRoot=await realpath(join(work,'.cache')),profileRoot=await realpath(profile);
 assert.equal(dirname(profileRoot),cacheRoot,'Temporary profile must remain directly inside the documentation cache');
 assert(!(await lstat(profile)).isSymbolicLink(),'Temporary profile must not be a link');
 await rm(profileRoot,{recursive:true,force:true,maxRetries:20,retryDelay:100});
}
