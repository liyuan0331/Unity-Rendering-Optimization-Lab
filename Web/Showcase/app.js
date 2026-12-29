'use strict';
const $=id=>document.getElementById(id);
let world=null;
const touch=matchMedia('(pointer:coarse)').matches;
const levels=[
    [0,64,256,512,1024,2048,4096,6144,8192,12288,16384,20480,24576],
    [0,16,64,128,256,512,1024,1536,2048,3072,4096,5120,6144],
    [64,256,512,1024,2048,4096,7680,10240,12288,15360,20480,24576,30720]
];
const selected=touch?[2,2,7]:[7,7,7];
let mode=2,path=0,phase=0,playing=true,ready=false;
let last=0,start=0,frames=0,skip=2;
let runtime=null,trial=null;
const query=new URLSearchParams(location.search);
const measuring=parent!==window && query.get('sample')==='1';
// Prime the instanced lantern materials once during initial startup.
let warmSky=!measuring;
if(measuring){
    mode=Number(query.get('scene'));path=Number(query.get('route'));
    const index=Number(query.get('level'));
    if(![0,1,2].includes(mode)||![0,1].includes(path)||!Number.isInteger(index)||levels[mode][index]===undefined)
        throw Error('测量参数无效');
    selected[mode]=index;playing=false;$('hud').hidden=true;
}
const heapMiB=()=>runtime?.GetMemoryInfo?.()?.usedWASMHeapSize/1048576;
const value=()=>levels[mode][selected[mode]];
const pixelRatio=()=>Math.min(3,Math.sqrt((touch?960*540:1920*1080)/Math.max(1,innerWidth*innerHeight)));
const number=n=>n.toLocaleString('zh-CN');
function fail(reason){
    if(measuring)sendSample({error:String(reason).slice(0,120)});
    $('loader').hidden=false;$('bar').hidden=true;$('error').hidden=false;
    $('error').textContent=String(reason).slice(0,200);
    document.dispatchEvent(new CustomEvent('weberror',{detail:String(reason)}));
}
function reset(blank=false){
    last=0;frames=0;start=0;skip=2;
    if(blank!==true)return;
    $('heap').textContent='–';$('fps').textContent='–';$('ms').textContent='–';
}
function press(selector,key,active){
    document.querySelectorAll(selector).forEach(b=>b.setAttribute('aria-pressed',String(+b.dataset[key]===active)));
}
function paint(){
    press('[data-scene]','scene',mode);press('[data-path]','path',path);
    $('amount').textContent=number(value())+[' 个',' 盏',' 盏'][mode];
    $('engine').textContent=document.querySelector('#leftTag strong').textContent=mode===2?baselineName():'引擎自带渲染方式';
    $('load').max=levels[mode].length-1;
    $('load').value=selected[mode];$('load').setAttribute('aria-valuetext',$('amount').textContent);
    $('minus').disabled=selected[mode]===0;
    $('plus').disabled=selected[mode]===levels[mode].length-1;
    reset(true);
}
function scene(m){
    if(mode===m||!ready||trial||review||measuring)return;
    mode=m;paint();
}
function route(r){if(path!==r){path=r;paint()}}
function loadAt(n){
    n=Math.max(0,Math.min(n,levels[mode].length-1));
    if(n===selected[mode])return;
    selected[mode]=n;paint();
}
document.querySelectorAll('[data-scene]').forEach(b=>b.onclick=()=>scene(+b.dataset.scene));
document.querySelectorAll('[data-path]').forEach(b=>b.onclick=()=>route(+b.dataset.path));
$('load').oninput=e=>loadAt(+e.target.value);
$('plus').onclick=()=>loadAt(selected[mode]+1);
$('minus').onclick=()=>loadAt(selected[mode]-1);
$('about').onclick=()=>$('guide').showModal();
$('close').onclick=()=>$('guide').close();
$('guide').onclick=e=>{if(e.target===$('guide')){
    const r=$('guide').getBoundingClientRect();
    if(e.clientX<r.left||e.clientX>r.right||e.clientY<r.top||e.clientY>r.bottom)$('guide').close()
}};
$('guide').onclose=reset;
async function fullscreen(){
    try{
        if(document.fullscreenElement)await document.exitFullscreen();
        else await document.documentElement.requestFullscreen();
    }catch{$('fullscreen').hidden=true}
}
if(!document.fullscreenEnabled)$('fullscreen').hidden=true;
$('fullscreen').onclick=fullscreen;$('viewport').ondblclick=fullscreen;
document.addEventListener('fullscreenchange',()=>{$('iconFull').setAttribute('href',document.fullscreenElement?'#fold':'#expand')});
window.addEventListener('keydown',e=>{
    if(trial){if(e.code==='Escape')stopTrial();return}
    if(measuring||$('report').open)return;
    if(e.repeat||e.ctrlKey||e.altKey||e.metaKey||$('guide').open)return;
    if(!panel.hidden){
        if(e.code==='Escape'){e.preventDefault();leave()}
        return;
    }
    if(e.code==='Space'&&e.target.tagName==='BUTTON'&&e.target.matches(':focus-visible'))return;
    if(e.code==='KeyT')route(1-path);
    else if(e.code==='Digit1')route(0);
    else if(e.code==='Digit2')route(1);
    else if(e.code==='KeyF')fullscreen();
    else if(e.code==='Space')playing=!playing;
    else return;
    e.preventDefault();
},true);
document.addEventListener('visibilitychange',reset);
// Stage 0 uses the live path. During review we request one frame per side,
// then leave Unity idle (5) while CSS clips the two cached canvases.
let review=null,restoreFocus=false;
const panel=$('inspect'),pictures=$('pictures'),divider=$('divider'),slider=$('step');
const stepLabels=['','几何','分层','着色','合成'];
function split(x){
    x=Math.max(0,Math.min(x,100));
    panel.style.setProperty('--split',x+'%');
    divider.setAttribute('aria-valuenow',Math.round(x));
    divider.setAttribute('aria-valuetext','左侧 '+Math.round(x)+'%');
}
function moveSplit(e){split(100*e.clientX/Math.max(1,panel.clientWidth))}
panel.onpointerdown=e=>{
    if(e.button!==0||e.target.closest('#controls'))return;
    panel.setPointerCapture(e.pointerId);moveSplit(e);
};
panel.onpointermove=e=>{if(panel.hasPointerCapture(e.pointerId))moveSplit(e)};
divider.onkeydown=e=>{
    const v=+divider.getAttribute('aria-valuenow');
    const next={Home:0,End:100,ArrowLeft:v-2,ArrowRight:v+2}[e.key];
    if(next!==undefined){e.preventDefault();split(next)}
};
function showPair(step,pair){
    const [left,right]=pair;
    const layer=mode===0?'烟雾':'路面';
    const d=right.divisor;
    const native='原生 LOD · 逐盏更新',grouped=right.cards?'远灯按组更新':'逐盏选级 · 批量提交';
    let a,b,detail;
    if(step===1){
        if(mode===2){
            a='灯体三角形 '+number(left.faces);
            b='灯体三角形 '+number(right.faces);
            detail='同一批 '+number(value())+' 盏天灯。'+
                (left.cards===right.cards?(right.cards?'两侧各有 '+number(right.cards)+' 盏远灯，每盏 4 个三角形。':'当前没有使用远景图像的灯。'):
                '左、右侧分别有 '+number(left.cards)+'、'+number(right.cards)+' 盏远灯使用 4 个三角形。')+
                (left.faces===right.faces?'本帧面数相同。':'本帧相差 '+number(Math.abs(left.faces-right.faces))+' 个三角形。');
        }else{
            a=b='车身与街道灰模';
            detail='两侧使用相同的几何与遮挡，暂不加入材质和特效';
        }
    }else if(step===2){
        if(mode===2){
            a=native;b=right.cards?number(right.cards/PATCH)+' 组远灯':grouped;
            detail=right.cards?'青色和紫色标出同一批远灯。左侧逐盏更新，右侧每 64 盏共享一组运动参数。':
                '金、红、蓝、绿代表从密到疏的四档网格，本档两侧均逐盏选级。';
        }else{
            a=layer+'随主画布采样';b=value()?layer+'层采样间距为左侧的 '+d+' 倍':'不分配独立画布';
            const percent=100*right.layerPixels/(right.canvas.width*right.canvas.height);
            detail=value()?'右侧'+layer+'层像素数为主画布的 '+percent.toFixed(1)+'%　·　示意网格放大 6 倍':
                '当前'+(mode===0?'烟雾粒子':'点光')+'数量为零，特效层已关闭。';
        }
    }else if(step===3){
        if(mode===2){
            a=b=right.cards?'共用多角度灯纸图像':'灯纸着色';
            detail=right.cards?'两侧都根据观察角度还原远灯的轮廓和明暗。此处隐藏天空和光晕。':'单看灯纸的颜色、纹理和轮廓，暂时去掉天空与光晕';
        }else{
            a=mode===0?'独立粒子顶点':'Unity 逐灯照明';b=mode===0?'共享网格 · 按编号生成':'GPU 逐灯计算路面反光';
            detail=!value()?'当前负载为零':mode===0?'两侧各绘制 '+number(value())+' 个粒子。右侧反复使用同一组 64 个四边形。':
                '两侧各有 '+number(value())+' 盏点光。右侧根据编号和时间生成灯位，使用近似距离衰减。';
        }
    }else{
        a=mode===2?native:'直接绘制';b=['按深度遮挡叠回烟雾','把光照投回路面',grouped][mode];
        if(!value())b=a;
        detail=!value()?'当前负载为零，两侧直接绘制街景。':['车窗沿用原来的轮廓，雾气按遮挡关系叠回街景','车身保持原精度，路面上的细小反光和标线更柔和','两侧使用相同的天灯和光晕。拖动分界线可查看同一时刻的画面。'][mode];
    }
    $('leftText').textContent=a;$('rightText').textContent=b;
    $('stepNote').textContent=detail;
    pictures.replaceChildren(left.canvas,right.canvas);
    panel.removeAttribute('aria-busy');
}
function selectStep(step){
    if(!review)return;
    slider.value=step;slider.style.setProperty('--progress',((step-1)*100/3)+'%');
    slider.setAttribute('aria-valuetext',stepLabels[step]);
    press('[data-step]','step',step);
    review.step=step;
    const pair=review.pairs[step]??=[];
    if(pair.length===2){showPair(step,pair);return}
    panel.setAttribute('aria-busy','true');
    $('leftText').textContent=$('rightText').textContent='';
    $('stepNote').textContent='正在对照同一帧的'+stepLabels[step]+'…';
}
slider.oninput=()=>selectStep(+slider.value);
document.querySelectorAll('[data-step]').forEach(b=>b.onclick=()=>selectStep(+b.dataset.step));
$('compare').onclick=()=>{
    if(!ready||review||trial||measuring)return;
    review={step:2,pairs:[],width:world.width,height:world.height};
    restoreFocus=$('compare').matches(':focus-visible');
    reset(true);$('hud').hidden=true;panel.hidden=false;
    // The plume trails the cab, well left of center, especially in portrait.
    split(mode===0?Math.max(14,Math.min(31,50-49/Math.max(1.12,world.width/world.height))):50);
    selectStep(2);
    if(restoreFocus)slider.focus({preventScroll:true});
};
function leave(){
    if(!review)return;
    review=null;reset(true);
    // Keep the captured pair over any diagnostic frame until the live camera is back.
    panel.style.pointerEvents='none';
}
$('back').onclick=leave;
function capture(faces,divisor,layerPixels){
    const {step,pairs}=review,pair=pairs[step];
    const canvas=document.createElement('canvas');
    canvas.width=world.width;canvas.height=world.height;
    const ctx=canvas.getContext('2d',{alpha:false});
    ctx.drawImage(world,0,0);
    pair.push({canvas,faces,divisor,layerPixels,cards:tiers[4]});
    if(pair.length===2)showPair(step,pair);
}
function command(route,scene=mode,count=value(),time=phase){
    const payload=scene===1?count:count/64;
    return Math.floor(time)*131072+payload*8+route*4+scene;
}
// Match the four meshes, single cards and 64-lamp patches in LanternField. Count only
// the lamp bodies in the geometry comparison, excluding sky and glow passes.
const PATCH=64,meshes=[89600,2688,560,180,4],tiers=[0,0,0,0,0];
let watching=false,glows=0,groupedLamps=0;
function countMeshes(view){
    const proto=view.WebGL2RenderingContext.prototype;
    for(const key of ['drawElements','drawElementsInstanced']){
        const original=proto[key];
        proto[key]=function(primitive,indices,type,offset,instances){
            if(watching&&primitive===4){
                const faces=indices/3,n=instances??1;
                if(faces===2)glows+=n;
                else if(faces===2*PATCH)glows+=PATCH*n;
                else if(faces===4*PATCH){groupedLamps+=PATCH*n;tiers[4]+=PATCH*n}
                else{
                    const k=meshes.indexOf(faces);
                    if(k>=0)tiers[k]+=n;
                }
            }
            return original.apply(this,arguments);
        };
    }
}
window.duel={
    stage(){return trial||sample.done?5:review?(review.pairs[review.step].length===2?5:review.step):0},
    tick(){
        if(warmSky)return command(1,2,10240,0); // Both mesh and grouped lantern materials
        if(trial||sample.done)return command(path);
        if(measuring){
            // Sample the identical lamp poses even when the players run at different rates.
            phase=!sample.start?0:mode===2?sample.intervals.length*duration/lampFrames:
                Math.min(duration,performance.now()-sample.start);
            return command(path);
        }
        if(review){
            if(world.width!==review.width||world.height!==review.height){
                review.width=world.width;review.height=world.height;
                review.pairs=[];selectStep(review.step);
            }
            return command(review.pairs[review.step].length===1?1:0);
        }
        const t=performance.now(),delta=last?t-last:0;
        if(playing&&!document.hidden)phase=(phase+delta)%12000;
        if(skip){skip--;start=t}
        else if(last>0&&delta>0){
            frames++;
            if(t-start>=500){
                const avg=(t-start)/frames;
                const heap=heapMiB();
                $('heap').textContent=Number.isFinite(heap)?heap.toFixed(1):'–';
                $('fps').textContent=(1000/avg).toFixed(1);
                $('ms').textContent=avg.toFixed(1);
                frames=0;start=t;
            }
        }
        last=t;
        return command(path);
    },
    begin(){watching=mode===2||warmSky;glows=groupedLamps=0;tiers.fill(0)},
    end(gl,n,resources,divisor,layerPixels){
        watching=false;
        if(warmSky){
            warmSky=false;
            if(n!==10240||tiers.reduce((a,b)=>a+b,0)!==n||glows-1!==n)fail('天灯预热数量不符。');
            return;
        }
        const faces=mode===2?tiers.reduce((s,n,i)=>s+n*meshes[i],0):0;
        const total=mode===2?tiers.reduce((a,b)=>a+b,0):n;
        const halos=mode===2?glows-1:0;
        const composite=!review||review.step===4;
        const active=review?review.pairs[review.step].length:path;
        const expected=mode===2?(active?faces:0):mode===1?(active?0:n):4*(active?Math.min(64,n):n);
        if(n!==value()||n!==total||resources!==expected||mode===2&&
           ((composite&&halos!==n)||groupedLamps!==(active?tiers[4]:0))){
            fail('实际绘制数量与设定不符，已停止对比。'+[n,total,halos,resources,expected].join(' / '));return;
        }
        if(!ready&&runtime){$('loader').hidden=true;ready=true;reset()}
        if(measuring){takeSample(gl,n,faces,resources,divisor,layerPixels);return}
        if(review){
            try{capture(faces,divisor,layerPixels)}catch(e){leave();fail(e)}
            return;
        }
        if(!panel.hidden){
            pictures.replaceChildren();panel.hidden=true;panel.style.pointerEvents='';
            $('hud').hidden=false;
            if(restoreFocus)$('compare').focus({preventScroll:true});
            reset(true);
        }
        if(window.yuanCheck)window.yuanCheck({mode,path,n,total,resources,divisor,layerPixels,halos,tiers:tiers.slice(),grouped:groupedLamps,faces,phase,w:gl.drawingBufferWidth,h:gl.drawingBufferHeight});
    }
};
// Measure each side in a fresh document. The live player stays at stage 5.
const duration=6000,lampFrames=120;
const sample={done:false,warm:0,seen:0,start:0,prev:0,intervals:[],memory:[],lastRead:0,faces:0,faceTrace:[]};
function sendSample(data){
    if(sample.done)return;
    sample.done=true;
    const result={type:'yuanResult',mode,path,level:selected[mode],...data};
    queueMicrotask(()=>finishMeasurement(result));
}
function takeSample(gl,n,faces,resources,divisor,layerPixels){
    if(!runtime||sample.done)return;
    const t=performance.now(),s=sample,w=gl.drawingBufferWidth,h=gl.drawingBufferHeight;
    if(!s.warm)s.warm=t;
    if(!s.start){
        if(++s.seen<12||t-s.warm<900)return;
        s.w=w;s.h=h;s.start=s.prev=t;
    }else{
        if(s.w!==w||s.h!==h)return sendSample({error:'画布大小发生变化，请重新测试。'});
        s.intervals.push(t-s.prev);s.prev=t;s.faces+=faces;
        if(mode===2)s.faceTrace.push(faces);
    }
    s.maxPixels=Math.max(s.maxPixels||0,layerPixels);
    const elapsed=t-s.start,count=s.intervals.length;
    const progress=mode===2?count/lampFrames:elapsed/duration;
    if(mode===2?count%4===0:!s.memory.length||t-s.lastRead>=200){
        const used=heapMiB();
        if(!Number.isFinite(used)||used<=0)return sendSample({error:'当前环境未提供 Unity 堆数据。'});
        s.memory.push(used);s.lastRead=t;
        parent.postMessage({type:'yuanProgress',fraction:Math.min(1,progress)},'*');
    }
    if(progress<1)return;
    s.intervals.sort((a,b)=>a-b);s.memory.sort((a,b)=>a-b);
    sendSample({w,h,n,resources,divisor,layerPixels:s.maxPixels,count,elapsed,ms:elapsed/count,fps:1000*count/elapsed,
        heap:(s.memory[Math.floor((s.memory.length-1)/2)]+s.memory[Math.floor(s.memory.length/2)])/2,p95:s.intervals[Math.ceil(.95*count)-1],
        faces:Math.round(s.faces/count),faceTrace:s.faceTrace,cards:tiers[4],grouped:groupedLamps});
}
const baselineName=()=>mode===2?'Unity 原生 LOD':'Unity';
function startSide(){
    const t=trial,p=t.rows.length;
    $('progressTitle').textContent=(p+1)+' / 2　'+(p?'羽安 自适应渲染':baselineName());
    $('progressDetail').textContent='正在预热…';
    $('progress').value=p;
    t.timer=setTimeout(()=>stopTrial('启动或采样超时，请尝试较低负载。'),90000);
    const url=new URL(location.href);
    url.searchParams.set('sample','1');url.searchParams.set('scene',mode);
    url.searchParams.set('level',selected[mode]);url.searchParams.set('route',p);
    const frame=t.frame=document.createElement('iframe');
    frame.className='measure';frame.tabIndex=-1;frame.title='独立性能测试';
    frame.src=url.href;
    frame.onerror=()=>{if(trial===t&&frame===t.frame)stopTrial('无法加载独立测试页。')};
    document.body.appendChild(frame);
}
function removeSide(){
    clearTimeout(trial.timer);
    trial.frame?.remove();trial.frame=null;
}
function stopTrial(error,complete=false){
    if(!trial)return;
    const t=trial;
    removeSide();trial=null;
    $('running').hidden=true;$('hud').hidden=false;reset(true);
    $('benchmark').focus({preventScroll:true});
    if(!error&&!complete)return;
    $('workload').textContent=['体积烟雾','动态点光','天灯如海'][mode]+'　'+$('amount').textContent;
    $('baseline').textContent=baselineName();
    $('metrics').hidden=!!error;
    const body=$('metrics').tBodies[0];body.replaceChildren();
    if(error)$('method').textContent=error;
    else{
        const row=(title,key,fmt=x=>x.toFixed(1))=>{
            const tr=body.insertRow(),th=document.createElement('th');
            th.scope='row';th.textContent=title;tr.append(th);
            for(const result of t.rows)tr.insertCell().textContent=fmt(result[key]);
        };
        row('平均 FPS','fps');row('每帧 ms','ms');row('P95 帧时 ms','p95');
        row('已用堆 MiB','heap');
        body.rows[body.rows.length-1].className='heap';
        if(mode===2){
            row('灯体三角形 / 帧','faces',number);
            row('4 面远灯 / 盏','cards',number);
            row('其中按组更新 / 盏','grouped',number);
        }else{
            row(mode===1?'点光组件数':'烟雾网格顶点','resources',number);
            if(mode===0){
                // Quads(): float3 position, native float4 seed, 6 indices/quad.
                for(const r of t.rows){
                    const v=r.resources;
                    r.meshKiB=(v*(r.path===0?28:12)+(v/4)*6*(v>65535?4:2))/1024;
                }
                row('网格估算 KiB','meshKiB',x=>x.toFixed(2));
                row('画布估算 MiB','layerPixels',p=>(8*p/1048576).toFixed(2));
            }
        }
        const explanation=value()&&mode!==2?(mode===1?
            '两侧逐灯计算。羽安在 GPU 上生成点光，省去独立灯光组件。':
            '两侧粒子数相同。网格只计顶点和索引，独立画布按峰值尺寸、每像素 8 字节估算。'):'';
        const delta=t.rows[0].heap-t.rows[1].heap;
        const summary=mode===2&&Math.abs(delta)>=.1?
            '羽安已用堆比 Unity 原生 LOD '+(delta>0?'少':'多')+' '+Math.abs(delta).toFixed(1)+' MiB（'+
            (Math.abs(delta)*100/t.rows[0].heap).toFixed(1)+'%）。':explanation;
        let method='两侧独立预热，测同一段 6 秒镜头。';
        if(mode===2){
            const [a,b]=t.rows;
            const equal=a.faceTrace.filter((faces,i)=>faces===b.faceTrace[i]).length;
            method='两侧独立预热，绘制同一组 '+lampFrames+' 帧。'+
                (equal===lampFrames?'每帧灯体面数均相同。':'其中 '+(lampFrames-equal)+' 帧灯体面数不同。');
        }
        $('method').textContent=method+summary+'已用堆取各自 Unity 堆的中位数，不含显存和浏览器开销。';
    }
    $('report').showModal();
}
window.addEventListener('message',e=>{
    if(!trial||!trial.frame||e.source!==trial.frame.contentWindow)return;
    acceptSample(e.data);
});
function acceptSample(r){
    const p=trial.rows.length;
    if(r?.type==='yuanProgress'&&Number.isFinite(r.fraction)){
        $('progress').value=p+r.fraction;
        $('progressDetail').textContent='同一镜头采样中　'+(mode===2?
            Math.round(r.fraction*lampFrames)+' / '+lampFrames+' 帧':(r.fraction*duration/1000).toFixed(1)+' / 6 秒');
        return;
    }
    if(r?.type!=='yuanResult')return;
    if(r.error)return stopTrial('本轮未完成。'+r.error);
    if(r.mode!==mode||r.path!==p||r.level!==selected[mode]||r.w!==trial.w||r.h!==trial.h||r.n!==value()
        ||![r.fps,r.ms,r.p95,r.heap,r.count].every(v=>Number.isFinite(v)&&v>0)
        ||!Number.isInteger(r.layerPixels)||r.layerPixels<0||r.layerPixels>r.w*r.h||!Number.isInteger(r.resources)||!Number.isFinite(r.faces)||!Number.isFinite(r.grouped)
        ||(mode===2?r.count!==lampFrames||!Array.isArray(r.faceTrace)||r.faceTrace.length!==lampFrames||
            !r.faceTrace.every(Number.isSafeInteger)||!Number.isInteger(r.cards)||r.grouped!==(p?r.cards:0)||
            (p===1&&r.cards!==trial.rows[0].cards):r.elapsed<duration))
        return stopTrial('两次测试的画布、负载或采样不一致，请重新测试。');
    trial.rows.push(r);
    if(window.yuanSample)window.yuanSample(r);
    if(p===1)return stopTrial(null,true);
    removeSide();startSide();
}
$('benchmark').onclick=()=>{
    if(!ready||trial||review||measuring)return;
    trial={rows:[],w:world.width,h:world.height};
    $('hud').hidden=true;$('running').hidden=false;
    $('cancel').focus({preventScroll:true});startSide();
};
$('cancel').onclick=()=>stopTrial();
$('dismiss').onclick=()=>$('report').close();
$('report').onclose=reset;
document.addEventListener('visibilitychange',()=>{
    if(document.hidden&&trial)stopTrial('页面进入后台，已中止采样。请保持页面在前台。');
});
window.addEventListener('resize',()=>{if(trial)stopTrial('窗口大小发生变化，请重新测试。')});

paint();
window.addEventListener('resize',()=>{if(runtime?.Module)runtime.Module.devicePixelRatio=pixelRatio();reset()});
window.addEventListener('error',e=>{if(!ready)fail(e.message)});
async function launch(){
    
    if(!window.WebGL2RenderingContext)throw Error('浏览器需要支持 WebGL 2，请打开硬件加速后再试。');
    const config={companyName:'羽安',productName:'羽安 自适应渲染',productVersion:'1.4',matchWebGLToCanvasSize:true,devicePixelRatio:pixelRatio(),
        showBanner(msg,type){if(type==='error')fail(msg);else console.warn(msg)}};
    if(window.pack13){
        if(!window.DecompressionStream)throw Error('请使用近期版本的 Chrome 或 Edge 打开离线版。');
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
        if(location.protocol==='file:')throw Error('请直接打开上级目录中的 index.html 离线版。');
        config.dataUrl='Build/Player.data.gz';config.frameworkUrl='Build/Player.framework.js.gz';config.codeUrl='Build/Player.wasm.gz';
    }
    // Keep only the immutable build URLs across scene changes. The browser
    // releases the page-owned blob URLs when this document is unloaded.
    await mountPlayer(config);
}
launch().catch(fail);
