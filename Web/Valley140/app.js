'use strict';
const $=id=>document.getElementById(id);
const touch=matchMedia('(pointer:coarse)').matches;
const pixelRatio=()=>Math.min(3,Math.sqrt((touch?960*540:1920*1080)/Math.max(1,innerWidth*innerHeight)));
const paths=['Unity LOD',labelFor('Grouped','羽安 分组'),labelFor('Adaptive','羽安 自适应')],levels=[10000,50000,100000,500000],fmt=n=>Math.round(n).toLocaleString(labelFor('en-US','zh-CN'));
const params=new URLSearchParams(location.search);
const measuring=parent!==window&&params.get('sample')==='1';
let path=measuring?+params.get('route'):2,level=measuring?+params.get('level'):1;
let view=1,bands=false,play=true,auto=true,budget=measuring?+params.get('budget'):.55;
let world,runtime,ready=false,trial=null;
let x=.25,y=3.45,z=96,yaw=2,pitch=6,clock=0,age=0,last=0,first=0,frames=0;
const toRad=Math.PI/180,clamp=(n,a,b)=>Math.max(a,Math.min(n,b)),pressed=new Set();
let padX=0,padY=0,touchId=null;
const memory=()=>runtime?.GetMemoryInfo?.()?.usedWASMHeapSize/1048576;
const sample={warm:0,seen:0,start:0,frames:[],heap:[],tris:[],calls:[],trees:[],reps:[],slots:[],done:false};
function fail(message){
    if(measuring)return finish({error:String(message).slice(0,200)});
    $('loader').hidden=false;$('error').textContent=String(message).slice(0,550);
    document.dispatchEvent(new CustomEvent('weberror',{detail:String(message)}));
}
function reset(){first=0;frames=0;last=0;}
function press(id,key,p){
    $(id).querySelectorAll('button').forEach(b=>b.setAttribute('aria-pressed',+b.dataset[key]===p));
}
function hud(){
    press('views','view',auto?view:-1);press('routes','path',path);press('loads','load',level);
    $('play').textContent=play?labelFor('Pause','暂停'):labelFor('Resume','继续');
    $('tour').textContent=auto?labelFor('Auto tour','自动巡航'):labelFor('Resume tour','返回巡航');
    $('tour').setAttribute('aria-pressed',auto);
    $('inspect').setAttribute('aria-pressed',bands);$('layers').hidden=!bands;
    $('budgetLabel').hidden=path!==2||level===0;
    $('budgetValue').textContent=Math.round(100*budget)+'%';
    $('touchPad').hidden=!touch;
}
function setView(i){
    view=i;auto=true;age=0;
    clock=([ -290,96,164,22 ][i]+182.5)/17;
    tour();reset();hud();
}
function tour(){
    z=clock*17-182.5;
    if(z>1210&&!measuring){setView((view+1)%4);return}
    if(view===0){x=-.7;y=6.3;pitch=12.5;yaw=2.8}
    if(view===1){x=.2+Math.sin(age*.22)*.86;y=3.7+.35*Math.sin(age*.27);yaw=2.6-Math.sin(age*.22)*3;pitch=6}
    if(view===2){x=-5+Math.sin(age*.21)*3;y=5.1+Math.min(age,10)*1.3;yaw=6;pitch=3+Math.min(age,10)*1.15}
    if(view===3){x=162+38*Math.sin(age*.13);y=145;pitch=23;yaw=-26+Math.sin(age*.10)*6}
}
function free(){
    if(auto){auto=false;hud()}
}
function changePath(n){path=n;reset();hud()}
function changeLevel(n){level=n;reset();hud()}
function pause(){play=!play;hud()}
function toggleBands(){bands=!bands;hud()}
for(const [field,fn] of [['view',setView],['path',changePath],['load',changeLevel]])
 document.querySelectorAll('[data-'+field+']').forEach(b=>b.onclick=()=>fn(+b.dataset[field]));
$('tour').onclick=()=>auto?free():setView(view);
$('play').onclick=pause;$('inspect').onclick=toggleBands;
$('budget').oninput=e=>{budget=+e.target.value/100;hud()};
$('full').onclick=async()=>{try{if(document.fullscreenElement)await document.exitFullscreen();else await document.documentElement.requestFullscreen()}catch{}};
$('help').onclick=()=>{$('guide').showModal();pressed.clear()};
$('close').onclick=()=>$('guide').close();
$('guide').onclose=reset;
const busy=()=>trial||$('guide').open||$('bench').open;
window.addEventListener('keydown',e=>{
    if(busy()||measuring)return;
    const k=e.code;if(k==='Space')e.preventDefault();
    pressed.add(k);
    if(e.repeat)return;
    if(k==='Space')pause();
    if(k==='KeyT')changePath((path+1)%3);
    if(k==='KeyF')toggleBands();
    if(k==='KeyH')$('hud').hidden=!$('hud').hidden;
    if(/^Digit[1-4]$/.test(k))setView(+k.slice(-1)-1);
});
window.addEventListener('keyup',e=>pressed.delete(e.code));
window.addEventListener('blur',()=>{pressed.clear();padX=padY=0});
function advance(dx,dz,dy){
    free();
    const a=toRad*yaw;
    x=clamp(x+Math.sin(a)*dz+Math.cos(a)*dx,-634,634);
    z=clamp(z+Math.cos(a)*dz-Math.sin(a)*dx,-360,1260);
    y=clamp(y+dy,1.8,380);
}
const pointers=new Map(),area=$('canvasArea');
area.onpointerdown=e=>{area.setPointerCapture(e.pointerId);pointers.set(e.pointerId,[e.clientX,e.clientY])};
area.onlostpointercapture=e=>pointers.delete(e.pointerId);
area.onpointermove=e=>{
    if(!pointers.has(e.pointerId))return;
    const [ox,oy]=pointers.get(e.pointerId);
    if(pointers.size===1){
        free();yaw+=(e.clientX-ox)*.20;pitch=clamp(pitch+(e.clientY-oy)*.20,-69,81);
    }else{
        const [px,py]=[...pointers].find(([id])=>id!==e.pointerId)[1];
        advance(0,0,(Math.hypot(e.clientX-px,e.clientY-py)-Math.hypot(ox-px,oy-py))*.36);
    }
    pointers.set(e.pointerId,[e.clientX,e.clientY]);
};
area.onwheel=e=>{e.preventDefault();advance(0,clamp(-e.deltaY*.084,-23,23),0)};
const pad=$('touchPad');
function stick(e){
    const r=pad.getBoundingClientRect();
    padX=clamp((e.clientX-r.left-r.width/2)/34,-1,1);
    padY=clamp((r.top+r.height/2-e.clientY)/34,-1,1);
    pad.firstElementChild.style.transform='translate('+padX*26+'px,'+(-padY*26)+'px)';
}
pad.onpointerdown=e=>{touchId=e.pointerId;pad.setPointerCapture(touchId);stick(e)};
pad.onpointermove=e=>{if(e.pointerId===touchId)stick(e)};
pad.onlostpointercapture=()=>{touchId=null;padX=padY=0;pad.firstElementChild.style.transform=''};
function step(dt){
    if(play){age+=dt;clock+=dt}
    const speed=dt*((pressed.has('ShiftLeft')||pressed.has('ShiftRight'))?105:25);
    const diff=(a,b)=>Number(pressed.has('Key'+a))-Number(pressed.has('Key'+b));
    const dx=padX+diff('D','A'),dz=padY+diff('W','S'),dy=diff('E','Q');
    if(dx||dz||dy)advance(dx*speed,dz*speed,dy*speed);
    if(auto)tour();
}
let triangles=0,drawCalls=0,watch=false;
function watchGeometry(view){
    const proto=view.WebGL2RenderingContext.prototype;
    for(const k of ['drawElements','drawElementsInstanced','drawArrays','drawArraysInstanced']){
        const original=proto[k];
        proto[k]=function(mode,a,b,c,d){
            if(watch){
                drawCalls++;
                if(mode===4)triangles+=(k.startsWith('drawElements')?a*(d??1):b*(c??1))/3;
            }
            return original.apply(this,arguments);
        };
    }
}
const input=new Float32Array(7);
const matchFrames=120;
function itinerary(i){
    // Identical 120 poses in the city, on the road and over the canopy, including a return.
    let j=i%matchFrames,t=j/30;
    view=j<30?0:j<60?1:j<90?2:3;
    age=t;
    clock=([-273,65,161,200][view]+(j%30)*3+182.5)/17;
    tour();
}
window.forest={
    input,
    tick(){
        if(trial||sample.done)return -1;
        const now=performance.now(),dt=last?clamp((now-last)/1000,0,.115):0;last=now;
        if(measuring)itinerary(sample.start?sample.frames.length%matchFrames:0);
        else if(ready&&!busy())step(dt);
        input[0]=clock;input[1]=x;input[2]=y;input[3]=z;input[4]=yaw;input[5]=pitch;input[6]=budget;
        return path+level*4+(bands?16:0)+(measuring?32:0);
    },
    begin(){watch=true;triangles=drawCalls=0},
    end(gl,active,trees,reduced,reps,slots,radius,height,instanced){
        watch=false;
        if(!runtime||trial||sample.done)return;
        const now=performance.now();
        if(measuring)return measure(now,gl,trees,reps,slots,instanced);
        if(!ready){ready=true;$('loader').hidden=true;setTimeout(()=>$('hint').style.opacity=0,5100)}
        if(!auto&&height>y)y=height;
        if(!first){first=now;frames=0}else frames++;
        if(now-first>540){
            const ms=(now-first)/frames;
            $('fps').textContent=(1000/ms).toFixed(1);$('ms').textContent=ms.toFixed(1);
            $('heap').textContent=memory().toFixed(1);
            $('counts').textContent=labelFor('Visible plots  ','视区地块　')+fmt(active)+labelFor(' / 1,024\nTrees in plots  ',' / 1,024\n地块内树木　')+fmt(trees)+labelFor('\nTree shapes  ','\n绘制树形　')+fmt(reps)+
                labelFor('\nShadow cache  ','\n近景树影缓存　')+fmt(slots)+(path===2?(level===0?labelFor('\nSparse · individual trees','\n稀疏林地　保留单树'):labelFor('\nMerge from  ','\n合并起点　')+fmt(radius)+labelFor(' m',' 米')):'')+labelFor('\nScene triangles  ','\n场景三角形　')+fmt(triangles);
            first=now;frames=0;
        }
        if(window.yuanCheck)window.yuanCheck({path,level,view,active,trees,reduced,reps,slots,radius,height,instanced,
            triangles,drawCalls,heap:memory(),clock,x,y,z,yaw,pitch,w:world.width,h:world.height});
    }
};
function finish(r){
    if(sample.done)return;
    sample.done=true;
    const result={type:'valleyResult',path,level,...r};
    queueMicrotask(()=>finishMeasurement(result));
}
function measure(now,gl,trees,reps,slots,instanced){
    const s=sample;
    if(!s.warm)s.warm=now;
    if(!s.start){
        if(++s.seen<24||now-s.warm<1050)return;
        s.w=world.width;s.h=world.height;s.start=s.last=now;return;
    }
    if(s.w!==world.width||s.h!==world.height)return finish({error:labelFor('Window resized.','窗口大小已变化')});
    s.frames.push(now-s.last);s.last=now;
    s.calls.push(drawCalls);s.tris.push(triangles);
    s.trees.push(trees);s.reps.push(reps);s.slots.push(slots);
    const n=s.frames.length;
    if(n%4===0){
        if(n>matchFrames)s.heap.push(memory());
        parent.postMessage({type:'valleyStep',n},'*');
    }
    if(n<matchFrames*2)return;
    const mean=a=>a.reduce((x,y)=>x+y,0)/a.length;
    const firstTrip=s.frames.slice(0,matchFrames);
    const cold=firstTrip.map((v,i)=>[+v.toFixed(3),s.trees[i],s.reps[i],s.tris[i],s.calls[i],s.slots[i]]);
    for(const key of ['frames','trees','reps','calls','tris','slots'])s[key]=s[key].slice(matchFrames);
    const ms=mean(s.frames);
    if(cold.some((v,i)=>v[1]!==s.trees[i]||v[3]!==s.tris[i]))return finish({error:labelFor('Tree or triangle counts changed between runs. Please retry.','两轮树量或三角形不一致，请重测。')});
    s.heap.sort((a,b)=>a-b);
    const ordered=s.frames.slice().sort((a,b)=>a-b);
    const ext=gl.getExtension('WEBGL_debug_renderer_info');
    finish({fps:1000/ms,ms,p95:ordered[Math.ceil(ordered.length*.95)-1],peak:ordered[ordered.length-1],firstMs:mean(firstTrip),firstPeak:Math.max(...firstTrip),cold,frames:matchFrames,w:s.w,h:s.h,instanced,budget,
        calls:mean(s.calls),triangles:mean(s.tris),trees:mean(s.trees),reps:mean(s.reps),heap:(s.heap[s.heap.length/2-1]+s.heap[s.heap.length/2])*.5,
        trace:s.frames.map((v,i)=>[+v.toFixed(3),s.trees[i],s.reps[i],s.tris[i],s.calls[i],s.slots[i]]),
        gpu:ext?gl.getParameter(ext.UNMASKED_RENDERER_WEBGL):'WebGL2'});
}
function nextPlayer(){
    const t=trial,p=t.rows.length,url=new URL(location.href);
    $('task').textContent=paths[p]+labelFor(' · starting a fresh player','　·　准备独立播放器');
    t.timer=setTimeout(()=>stop(labelFor('Test timed out. Try fewer trees.','本轮采样超时，可以尝试降低树木数量。')),115000);
    url.searchParams.set('sample','1');url.searchParams.set('route',p);
    url.searchParams.set('level',level);url.searchParams.set('budget',budget);
    const f=t.frame=document.createElement('iframe');
    f.src=url.href;f.className='measure';f.tabIndex=-1;f.title=labelFor('Independent benchmark','独立性能测试');
    f.style.opacity=0;
    f.onerror=()=>{if(t===trial&&t.frame===f)stop(labelFor('Could not load the test player.','无法加载测试播放器'))};
    document.body.appendChild(f);
}
function removePlayer(){clearTimeout(trial.timer);trial.frame?.remove();trial.frame=null}
function stop(message){
    if(trial)removePlayer();trial=null;reset();
    $('progress').hidden=true;$('exitTest').textContent=labelFor('Close','关闭');$('task').textContent=message;
}
function report(){
    const rows=trial.rows;
    stop(fmt(levels[level])+labelFor(' trees · Same route, two runs of 120 frames per mode.',' 棵树　·　相同路线，每组两轮，各 120 帧'));
    const t=document.createElement('table');
    function row(name,values){
        const tr=t.insertRow();
        for(const [i,s] of [name,...values].entries()){
            const el=document.createElement(i===0?'th':'td');el.textContent=s;tr.append(el)
        }
    }
    row(labelFor('This device','本机实测'),['Unity LOD',labelFor('Grouped','羽安 分组'),labelFor('Adaptive','羽安 自适应')]);
    for(const [key,name] of [['firstMs',labelFor('First avg (ms)','首轮均值 ms')],['firstPeak',labelFor('First max (ms)','首轮最慢 ms')],['fps',labelFor('Repeat FPS','复测 FPS')],['ms',labelFor('Repeat ms','复测 ms')],['p95','P95 ms'],['peak',labelFor('Repeat max (ms)','复测最慢 ms')],['heap',labelFor('Heap (MiB)','已用堆 MiB')],['calls',labelFor('Draw calls','绘制次数')],['triangles',labelFor('Triangles','场景三角形')],['reps',labelFor('Tree shapes','绘制树形')]])
        row(name,rows.map(r=>['triangles','calls','reps'].includes(key)?fmt(r[key]):r[key].toFixed(1)));
    $('stats').replaceChildren(t);
    const save=100*(1-rows[2].reps/rows[1].reps);
    const delta=100*(1-rows[2].triangles/rows[0].triangles);
    const detail=save<.05?labelFor('Sparse forest. No crowns need merging. ','这一档林地稀疏，无需合并树冠。'):labelFor('Adaptive merges distant crowns, drawing ','自适应将远树合并为树冠，平均少画 ')+save.toFixed(1)+labelFor('% fewer tree shapes. ','% 的树形。');
    $('note').textContent=detail+labelFor('Compared with Unity LOD, the triangle count ','相比 Unity LOD，全场三角形')+(delta<0?labelFor('rose by ','增加 '):labelFor('fell by ','减少 '))+Math.abs(delta).toFixed(1)+labelFor('%. First-run results are listed separately. Heap is the median, excluding VRAM and browser overhead.','%。首轮单列，其余为复测。已用堆取中位数，不含显存和浏览器。');
}
window.addEventListener('message',e=>{
    if(!trial||trial.frame?.contentWindow!==e.source)return;
    const r=e.data,p=trial.rows.length;
    if(r?.type==='valleyStep'){
        $('progress').value=p+r.n/(2*matchFrames);
        $('task').textContent=paths[p]+(r.n<=matchFrames?labelFor(' · First ','　·　首轮 '):labelFor(' · Repeat ','　·　复测 '))+((r.n-1)%matchFrames+1)+' / '+matchFrames+labelFor(' frames',' 帧');return;
    }
    if(r?.type!=='valleyResult')return;
    if(r.error)return stop(r.error);
    if(r.path!==p||r.level!==level||r.w!==trial.w||r.h!==trial.h||r.frames!==matchFrames||
        r.budget!==budget||![r.fps,r.ms,r.heap,r.triangles].every(x=>Number.isFinite(x)&&x>0)||
        (p&&r.trace.some((a,i)=>a[1]!==trial.rows[0].trace[i][1])))return stop(labelFor('Camera, canvas or tree counts did not match. Please retry.','镜头、画布或树量未对齐，请重测。'));
    trial.rows.push(r);
    if(window.yuanSample)window.yuanSample(r);
    if(p===2)report();else{removePlayer();nextPlayer()}
});
$('test').onclick=()=>{
    if(!ready||trial||measuring)return;
    trial={rows:[],w:world.width,h:world.height};pressed.clear();
    $('exitTest').textContent=labelFor('Cancel','取消');$('note').textContent='';
    $('stats').replaceChildren();$('progress').value=0;$('progress').hidden=false;
    $('bench').showModal();nextPlayer();
};
$('exitTest').onclick=()=>$('bench').close();
$('bench').onclose=()=>{if(trial)stop('');reset()};
document.addEventListener('visibilitychange',()=>{last=0;if(document.hidden&&trial)stop(labelFor('Test stopped because the tab lost focus.','切到后台会影响结果，测试已中止。'))});
window.addEventListener('resize',()=>{if(trial)stop(labelFor('Keep the window size fixed and retry.','请在固定窗口大小下重测。'));if(runtime?.Module)runtime.Module.devicePixelRatio=pixelRatio();reset()});
window.addEventListener('error',e=>{if(!ready)fail(e.message)});
setView(1);
async function launch(){
    
    if(!window.WebGL2RenderingContext)throw Error(labelFor('WebGL 2 is required. Enable hardware acceleration and try again.','浏览器需要支持 WebGL 2，请打开硬件加速后再试。'));
    const config={companyName:labelFor('Yuan','羽安'),productName:labelFor('Light Lab 14.0','羽安 自适应渲染 14.0'),productVersion:'1.4',matchWebGLToCanvasSize:true,devicePixelRatio:pixelRatio(),
        showBanner(msg,type){if(type==='error')fail(msg);else console.warn(msg)}};
    if(window.pack13){
        if(!window.DecompressionStream)throw Error(labelFor('Use a recent version of Chrome or Edge with gzip decompression support.','请使用近期版本的 Chrome 或 Edge 打开离线版。'));
        const unpack=async (key,mime)=>{
            const binary=atob(window.pack13[key]),buf=new Uint8Array(binary.length);
            for(let i=0;i<buf.length;i++)buf[i]=binary.charCodeAt(i);
            const stream=new Blob([buf]).stream().pipeThrough(new DecompressionStream('gzip'));
            return URL.createObjectURL(new Blob([await new Response(stream).arrayBuffer()],{type:mime}));
        };
        [config.dataUrl,config.frameworkUrl,config.codeUrl]=await Promise.all([
            unpack('data','application/octet-stream'),unpack('framework','text/javascript'),unpack('wasm','application/wasm')]);
        window.pack13=null;
    }else{
        if(location.protocol==='file:')throw Error(labelFor('Open index.html in the parent directory for the standalone version.','请直接打开上级目录中的 index.html 离线版。'));
        config.dataUrl='Build/Player.data.gz';config.frameworkUrl='Build/Player.framework.js.gz';config.codeUrl='Build/Player.wasm.gz';
    }
    // Keep only the immutable build URLs across scene changes. The browser
    // releases the page-owned blob URLs when this document is unloaded.
    await mountPlayer(config);
}
launch().catch(fail);
