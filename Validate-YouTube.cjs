// Optional QA only. No external modules, debug socket, saved URL, profile or account.
'use strict';
const assert=require('node:assert/strict'), fs=require('node:fs'), path=require('node:path');
const cp=require('node:child_process'), {setTimeout:delay}=require('node:timers/promises');
function observation(){
  let first,last;
  return v=>{
    if(!v || !v.playing || v.rate!==1 || v.ad || !v.width || v.frames<=0 || !Number.isFinite(v.time)){
      first=last=null;return false;
    }
    const step=last && (v.wall-last.wall)/1000;
    if(!last || step<=0 || step>2.5 || v.time<=last.time || v.time-last.time>1.25*step+.15 ||
       v.frames<=last.frames)first=v;
    last=v;
    return v.wall-first.wall>=60000 && v.time-first.time>=60 && v.frames-first.frames>=60;
  };
}
function delivery(s){return !!(s?.dashManifestUrl||s?.hlsManifestUrl||s?.adaptiveFormats?.length||s?.formats?.length);}
function test(){
  assert(!delivery({formats:[]})&&delivery({adaptiveFormats:[{}]})&&delivery({dashManifestUrl:'fixture'}));
  function run(n,change){
    const sample=observation();
    let ok=false;
    for(let i=0;i<=n;i++)ok=sample({playing:true,rate:1,width:640,time:i,frames:i*24+1,wall:i*1000,...change(i)});
    return ok;
  }
  assert(run(60,()=>({})));
  assert(!run(59,()=>({})));
  for(const field of [{ad:true},{playing:false},{width:0},{frames:0},{time:300},{rate:2},{wall:50000}]){
    assert(!run(60,i=>i===30?field:{}));
  }
  assert(!run(80,()=>({frames:12})));
  assert(!run(100,i=>({time:i*.5})));
  console.log('Playback evidence checks passed');
}
async function live(){
  const exe=path.join(process.env.ProgramFiles,'Google','Chrome','Application','chrome.exe');
  const ps=path.join(process.env.SystemRoot,'System32','WindowsPowerShell','v1.0','powershell.exe');
  cp.execFileSync(ps,['-NoProfile','-NonInteractive','-Command',
    "$s=Get-AuthenticodeSignature -LiteralPath $env:FLOW_CHROME;if($s.Status -ne 'Valid' -or $s.SignerCertificate.Subject -notlike 'CN=Google LLC,*'){exit 1}"],
    {windowsHide:true,env:{...process.env,FLOW_CHROME:exe}});
  const root=fs.mkdtempSync(path.join(require('node:os').tmpdir(),'FlowDPI-Video-'));
  const child=cp.spawn(exe,['--remote-debugging-pipe','--user-data-dir='+root,'--no-first-run','--no-default-browser-check',
    ...(process.argv.includes('--tcp')?['--disable-quic']:[]),'--disable-sync','--disable-background-networking','--no-proxy-server','--mute-audio','--incognito','about:blank'],
    {stdio:['ignore','ignore','ignore','pipe','pipe']});
  let id=0,sessionId,buf='',progress=false,media=0,streamInfo=false,manifest=false,mediaErrors=0;
  const hosts=new Set(),addresses=new Set(),protocols=new Set(),pending=new Map(),sample=observation();
  const exit=new Promise(resolve=>{child.once('exit',resolve);child.once('error',resolve)});
  function send(method,params={}){
    return new Promise((ok,fail)=>{
      const key=++id;
      const timer=setTimeout(()=>{pending.delete(key);fail(Error('control timeout'))},8000);
      pending.set(key,msg=>{clearTimeout(timer);msg.error?fail(Error('control error')):ok(msg.result)});
      child.stdio[3].write(JSON.stringify({id:key,method,params,sessionId})+'\0');
    });
  }
  child.stdio[3].on('error',()=>{});
  child.stdio[4].setEncoding('utf8').on('data',chunk=>{
    buf+=chunk;
    for(let i;(i=buf.indexOf('\0'))>=0;){
      const msg=JSON.parse(buf.slice(0,i));buf=buf.slice(i+1);
      if(msg.id){pending.get(msg.id)?.(msg);pending.delete(msg.id);continue;}
      if(msg.method==='Network.responseReceived'){
        const r=msg.params.response;
        if(/^https:\/\/[^/]+\.googlevideo\.com\/videoplayback[?]/.test(r.url)){
          if(r.status>=400)mediaErrors++;
          if([200,206].includes(r.status)&&!r.fromDiskCache&&!r.fromServiceWorker&&!r.fromPrefetchCache){
            media++;
            hosts.add(new URL(r.url).hostname);
            if(r.remoteIPAddress)addresses.add(r.remoteIPAddress);
            protocols.add(r.protocol+'/'+r.status);
          }
        }
      }
    }
  });
  const deadline=performance.now()+145000;
  try{
    let tab;
    for(let i=0;i<30&&!tab;i++){
      tab=(await send('Target.getTargets')).targetInfos.find(t=>t.type==='page'&&t.url==='about:blank');
      if(!tab)await delay(100);
    }
    if(!tab)throw Error('No isolated browser target');
    sessionId=(await send('Target.attachToTarget',{targetId:tab.targetId,flatten:true})).sessionId;
    await send('Network.enable',{maxPostDataSize:0});
    await send('Page.navigate',{url:'https://www.youtube.com/watch?v=M7lc1UVf-VE'});
    while(performance.now()<deadline && child.exitCode===null){
      await delay(1000);
      const r=await send('Runtime.evaluate',{returnByValue:true,userGesture:true,expression:"(()=>{if(location.hostname!=='www.youtube.com'||new URLSearchParams(location.search).get('v')!=='M7lc1UVf-VE')return null;const p=document.querySelector('#movie_player'),v=p?.querySelector('video');if(!v)return null;const ad=p.classList.contains('ad-showing')||p.classList.contains('ad-interrupting');if(!ad&&v.paused&&!v.ended&&!v.error){v.muted=true;v.play().catch(()=>{})}const q=v.getVideoPlaybackQuality();const s=p.getPlayerResponse?.()?.streamingData;return {streamInfo:("+delivery.toString()+")(s),manifest:!!(s?.dashManifestUrl||s?.hlsManifestUrl),time:v.currentTime,playing:!v.paused&&!v.seeking&&!v.ended&&v.readyState>=3&&!v.error,width:v.videoWidth,frames:q.totalVideoFrames-q.droppedVideoFrames,rate:v.playbackRate,ad}})()"});
      const v=r.result?.value;
      if(v){v.wall=performance.now();if(!v.ad){streamInfo ||= v.streamInfo;manifest ||= v.manifest;}}
      if(sample(v)&&media>0){progress=true;break;}
    }
    console.log(JSON.stringify({utc:new Date().toISOString(),decoded60s:progress,streamInfo,manifestUrlPresent:manifest,mediaErrors,media,cdnHosts:hosts.size,cdnAddresses:addresses.size,protocols:[...protocols],route:'verify separately'}));
    if(!progress)process.exitCode=2;
  }finally{
    if(child.exitCode===null)await send('Browser.close').catch(()=>{});
    await Promise.race([exit,delay(2500)]);
    if(child.exitCode===null){child.kill();await exit;}
    fs.rmSync(root,{recursive:true,force:true,maxRetries:5});
  }
}
if(process.argv[2]==='--test')test();
else if(process.argv[2]==='--live')live().catch(()=>{console.error('Unconfirmed browser test');process.exitCode=1});
else process.exitCode=2;
