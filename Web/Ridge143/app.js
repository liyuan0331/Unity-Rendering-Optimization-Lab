'use strict';
const world=$('world'),buttons=[...$('modes').children],modes=buttons.map(b=>b.textContent);
let player,mode=3,density=1,mark=false,playing=true,angle=0,dirty=true,last=0;
let job=null,nowFrame=null,ready=false,output=null;
const memory=()=>player?.GetMemoryInfo?.()?.usedWASMHeapSize/1048576;
const mean=a=>a.length?a.reduce((v,s)=>v+s,0)/a.length:null;
const p95=a=>[...a].sort((a,b)=>a-b)[Math.ceil(.95*a.length)-1];
const fmt=(n,d=2)=>Number.isFinite(n)?n.toFixed(d):'–';
const clock={ext:undefined,wait:[],open:null};
let live=[],stamp=0,updated=0;
function reset(){
    dirty=true;stamp++;live=[];last=0;
    for(const id of ['fps','frame','gpu','heap'])$(id).textContent='–';
}
function fail(err){
    $('load').hidden=false;$('bar').hidden=true;$('message').textContent=String(err);
    if(job)cancel(String(err));
    console.error(err);
}
function ui(){
    buttons.forEach((b,i)=>b.setAttribute('aria-pressed',mode===i));
    $('mark').disabled=mode===0;
    $('mark').setAttribute('aria-pressed',mark&&mode!==0);
    $('legend').hidden=!(mark&&mode===3);
    $('play').textContent=playing?tr('Pause','暂停'):tr('Play','播放');
}
function pick(i){if(job)return;mode=i;reset();ui()}
buttons.forEach((b,i)=>b.onclick=()=>pick(i));
$('density').onchange=()=>{density=$('density').selectedIndex;reset()};
$('mark').onclick=()=>{mark=!mark;ui()};
$('play').onclick=()=>{playing=!playing;last=0;ui()};
$('camera').oninput=()=>{playing=false;angle=Math.asin(Number($('camera').value)/36);ui()};
$('notes').innerHTML=tr(
    '<p>A painter can simplify a forest and still leave a sliver of sky between two trees. Follow one gap as the camera travels 36 m either side of the centre.</p>'+
    '<p><b>Original merge</b> uses the 14.1 far canopy shape on one card per patch. All modes keep the same 36 plots, individual landmarks and 1,224 tree triangles.</p>'+
    '<p><b>Protect gaps</b> stores 32 heights across each card at the centre view. Patches within 1 screen pixel of either estimated skyline use that profile.</p>'+
    '<p><b>Hysteresis</b> keeps protection until the patch drops more than 3 pixels below both skylines. Highlight shows protected cards in amber. The profiles stay fixed throughout the pass.</p>'+
    '<p><b>Occlusion</b> checks 13 views along this path once. It keeps the skyline in amber and protects extra crowns in turquoise where simplification would expose a different tree over a large area or change the colour sharply. The selection stays fixed as you move.</p>'+
    '<p>Use 3 and 4 to compare while moving. Space pauses. F highlights. R centres the camera. The benchmark separates timing, silhouettes and three-frame brightness changes.</p>',
    '<p>画家可以用几笔概括整片树林，同时留住树梢间的一线天空。镜头在中心两侧各横移 36 米，可以暂停拖动观察。</p>'+
    '<p><b>原始合并</b> 沿用 14.1 远景树冠形状，每个小块合成一张卡片。四档共用 36 个地块、独立地标树和 1,224 个树木三角形。</p>'+
    '<p><b>空隙保护</b> 在中心机位给每块树丛记下 32 个高度。只要距离简化或拟合后的天际线在 1 像素以内，就用这排高度画树冠。</p>'+
    '<p><b>滞回稳定</b> 开启条件相同，离开两条估算天际线超过 3 像素才取消保护。橙色标出正在保护的树丛。横移过程中不更新高度样本。</p>'+
    '<p><b>遮挡保护</b> 预先观察这条路线上的 13 个机位。橙色保留天际线。若简化会大面积露出另一棵树，或造成明显色差，就额外保护前景树冠，以青色标出。移动过程中保持这份选择。</p>'+
    '<p>用数字键 3 和 4 对比移动画面。空格暂停，F 标记，R 回到中心。测试分别测量正常绘制、天际线误差和连续三帧的亮度突变。</p>');
$('help').onclick=()=>$('guide').showModal();
$('back').onclick=()=>$('guide').close();
document.addEventListener('keydown',e=>{
    if(job||e.repeat||e.altKey||e.ctrlKey||e.metaKey||$('guide').open||$('report').open||e.target.tagName==='SELECT')return;
    if(e.code==='KeyT')pick((mode+1)%modes.length);
    if(['1','2','3','4'].includes(e.key))pick(+e.key-1);
    if(e.code==='Space'&&e.target.tagName!=='BUTTON'){e.preventDefault();$('play').click()}
    if(e.code==='KeyF')$('mark').click();
    if(e.code==='KeyR'){angle=0;reset()}
},true);
function refresh(frame,trees){
    live.push(frame);if(live.length>48)live.shift();
    if(frame.time-updated<240&&live.length>1)return;
    updated=frame.time;
    const dt=live.slice(0,-1).map(a=>a.ms).filter(Number.isFinite);
    $('fps').textContent=fmt(dt.length?1000/mean(dt):null,1);
    $('frame').textContent=fmt(mean(dt));
    $('gpu').textContent=fmt(mean(live.map(a=>a.gpu).filter(Number.isFinite)));
    $('heap').textContent=fmt(memory(),1);
    $('inventory').textContent=trees.toLocaleString('en-US')+tr(' trees · 612 cards',' 棵树 · 612 张卡片');
    $('sky').textContent=tr('Skyline ','天际线 ')+(frame.active-frame.overlaps);
    $('overlap').textContent=tr('Tree overlap ','树间遮挡 ')+frame.overlaps;
    $('status').textContent=tr('Protected ','保护 ')+frame.active+tr('  ·  Changes / frame ','  ·  每帧切换 ')+fmt(mean(live.map(a=>a.flips)),1);
}
function poll(gl){
    const t=clock;
    if(!t.ext||!t.wait.length)return;
    const invalid=gl.getParameter(t.ext.GPU_DISJOINT_EXT);
    while(t.wait.length){
        const {q,frame}=t.wait[0];
        if(!invalid&&!gl.getQueryParameter(q,gl.QUERY_RESULT_AVAILABLE))break;
        if(!invalid){
            let ms=gl.getQueryParameter(q,gl.QUERY_RESULT)/1e6;
            if(ms>0&&Number.isFinite(ms))frame.gpu=ms;
        }
        gl.deleteQuery(q);t.wait.shift();
    }
}
const warm=30,N=240,reference=4,skyOnly=5,firstMask=4,firstMotion=9,ownerPhase=11;
const ownerModes=[reference,0,1,2,skyOnly,3];
function steps(j,p){
    if(p===ownerPhase)return ownerModes.length*25;
    return p<firstMask?N+warm:p<firstMotion?N:2*j.half+1;
}
function position(step){return -36+(144/N)*Math.min(step,N-step)}
window.ridge={
    x:0,
    tick(){
        const time=performance.now();
        if(nowFrame&&nowFrame.stamp===stamp)nowFrame.ms=time-nowFrame.time;
        const dt=last?Math.min(.08,(time-last)/1000):0;
        last=time;
        let path=mode,mask=false,start=dirty,owners=false;
        if(job){
            const j=job;
            path=j.order[j.phase];mask=j.phase>=firstMask&&j.phase<firstMotion;
            const i=j.index;
            start=i===0||(j.phase<firstMask&&i===warm);
            this.x=j.phase>=firstMotion?(i-j.half)*j.step:position(mask?i:Math.max(0,i-warm));
            if(j.phase===ownerPhase){
                owners=true;start=true;
                path=ownerModes[i%ownerModes.length];
                this.x=-36+3*Math.floor(i/ownerModes.length);
            }
        }else{
            if(playing&&!$('guide').open&&!$('report').open)angle+=dt*.45;
            this.x=36*Math.sin(angle);
            $('camera').value=this.x;
            $('offset').textContent=fmt(this.x,1)+' m';
        }
        dirty=false;
        nowFrame={stamp,time,x:this.x,mode:path,mask};
        const code=path===reference?128:path===skyOnly?256:path;
        return code|(density<<2)|(!job&&mark?16:0)|(mask?32:0)|(start?64:0)|(owners?512:0);
    },
    start(gl){
        const t=clock;
        if(t.ext===undefined)t.ext=gl.getExtension('EXT_disjoint_timer_query_webgl2');
        poll(gl);
        if(!t.ext||nowFrame.mask||(job&&job.phase>=firstMotion)||t.wait.length>=24)return;
        const q=gl.createQuery();if(!q)return;
        gl.beginQuery(t.ext.TIME_ELAPSED_EXT,q);t.open={q,frame:nowFrame};
    },
    end(gl,trees,active,flips,reversals,cpu,overlaps,plan){
        if(clock.open){gl.endQuery(clock.ext.TIME_ELAPSED_EXT);clock.wait.push(clock.open);clock.open=null}
        const frame=nowFrame;
        Object.assign(frame,{active,flips,reversals,cpu,overlaps,plan});
        if(!ready){$('load').hidden=true;ready=true}
        if(job){
            try{record(gl,frame,trees)}catch(e){cancel(String(e))}
        }else refresh(frame,trees);
    }
};
// Synchronous reads are confined to the separate, unlit silhouette passes.
function silhouette(gl,j){
    const w=j.w,h=j.h,px=j.pixels;
    gl.readPixels(0,0,w,h,gl.RGBA,gl.UNSIGNED_BYTE,px);
    const line=new Uint16Array(w);
    let ok=0;
    for(let x=0;x<w;x++){
        let y=h-1;
        for(let off=4*(y*w+x);y>=0&&px[off]>127;y--,off-=4*w){}
        if(y>0&&y<h-1)ok++;
        line[x]=y+1;
    }
    if(ok<w*.85)throw Error(tr('Silhouette unavailable.','无法读取完整的轮廓。'));
    return line;
}
function compare(j,mode,ref,line){
    const q=j.metrics[mode],w=j.w,r=8;
    for(let x=r;x<w-r;x++){
        let l=ref[x],h=l;
        for(let d=1;d<=r;d++){l=Math.max(l,ref[x-d]);h=Math.max(h,ref[x+d])}
        const gap=Math.min(l,h)-ref[x],e=line[x]-ref[x];
        if(gap>=1){q.area+=gap;q.lost+=Math.min(gap,Math.max(0,e))}
        q.abs+=Math.abs(e);q.falseSky+=Math.max(0,-e);
        if(j.index>0)q.delta+=Math.abs(e-q.prev[x]);
        q.prev[x]=e;
    }
}
// One screen pixel per step at z=740. Track a sample across three frames
// instead of treating every displaced edge as a flash.
function motion(gl,j,mode){
    const {w,band,tracks,index}=j,px=j.pixels;
    gl.readPixels(0,j.bottom,w,band,gl.RGBA,gl.UNSIGNED_BYTE,px);
    const cur=tracks[index%3],mid=tracks[(index+2)%3],old=tracks[(index+1)%3];
    for(let i=0;i<cur.length;i++){
        const k=i*4;
        cur[i]=Math.round(.2126*px[k]+.7152*px[k+1]+.0722*px[k+2]);
    }
    if(index<2)return;
    let count=0;
    for(let y=0;y<band;y++)for(let x=8;x<w-8;x++){
        const i=y*w+x,a=old[i+2],b=mid[i+1],c=cur[i];
        if(Math.abs(b-c)>=40&&Math.abs(b-a)>=40&&Math.abs(a-c)<=15)count++;
    }
    j.metrics[mode].flashes.push(count);
}
// Compare the visible tree patch at 25 independent positions. Each reference
// pixel is reused immediately so we never store a route of full-sized images.
function checkOwners(gl,j,mode){
    const {w,h,pixels,ids}=j;
    gl.readPixels(0,0,w,h,gl.RGBA,gl.UNSIGNED_BYTE,pixels);
    let visible=0,wrong=0;
    for(let i=0;i<ids.length;i++){
        const id=pixels[4*i]+256*pixels[4*i+1];
        if(mode===reference)ids[i]=id;
        if(ids[i]>0&&ids[i]<=612){
            visible++;
            if(ids[i]!==id)wrong++;
        }
    }
    if(!visible)throw Error(tr('Tree IDs unavailable.','无法识别树丛编号。'));
    if(mode!==reference){
        const key=mode===skyOnly?'sky':mode;
        j.owners[key].visible+=visible;
        j.owners[key].wrong+=wrong;
    }
}
function record(gl,frame,trees){
    const j=job;
    if(j.w!==world.width||j.h!==world.height||j.density!==density)throw Error(tr('View changed. Retry at fixed size.','画布或密度已变化，请重新测试。'));
    j.trees=trees;
    const k=j.phase,i=j.index,mode=frame.mode;
    if(k<firstMask){
        if(i>=warm){
            if(i%20===0)frame.heap=memory();
            j.frames[mode].push(frame);
        }
    }else if(k<firstMotion){
        const line=silhouette(gl,j);
        if(mode===reference)j.ref.push(line);
        else compare(j,mode,j.ref[i],line);
    }else if(k===ownerPhase)checkOwners(gl,j,mode);
    else motion(gl,j,mode);
    j.index++;
    if(j.index===steps(j,k)){
        j.phase++;j.index=0;
        if(j.phase===j.order.length){finish(j);return}
        if(j.phase===ownerPhase)j.ids=new Uint16Array(j.w*j.h);
    }
    const p=j.phase;
    if(!j.index||j.index%6===0){
        const label=p===ownerPhase?tr('Checking tree overlap','核对前后遮挡'):
            (p<firstMask?tr('Timing','性能采样'):p<firstMotion?tr('Checking silhouettes','核对轮廓'):tr('Checking flashes','检测闪烁'))+' · '+
            (j.order[p]===reference?tr('Individual trees','逐树参照'):modes[j.order[p]]);
        $('phase').textContent=label+'   '+(p+1)+' / '+j.order.length;
        $('progress').value=(p+j.index/steps(j,p))/j.order.length;
    }
}
function finish(j){
    const cols=j.w-16,cells=N*cols;
    const wrong=i=>100*j.owners[i].wrong/j.owners[i].visible;
    const rows=j.frames.map((a,i)=>{
        const ms=a.map(f=>f.ms),gpu=a.map(f=>f.gpu).filter(Number.isFinite),q=j.metrics[i];
        if(a.length!==N||ms.some(v=>!Number.isFinite(v)||v<=0)||!q.area||(i>=2&&q.flashes.length!==2*j.half-1))throw Error(tr('Incomplete sample.','采样不完整。'));
        return {mode:i,fps:1000/mean(ms),ms:mean(ms),p95:p95(ms),gpu:gpu.length>=N*.9?mean(gpu):null,
            gpuSamples:gpu.length,heap:mean(a.map(f=>f.heap).filter(Number.isFinite)),selection:mean(a.map(f=>f.cpu)),
            active:mean(a.map(f=>f.active)),changes:mean(a.slice(1).map(f=>f.flips)),
            reversals:a.reduce((sum,f)=>sum+f.reversals,0),blocked:q.lost/q.area*100,
            overlaps:i===3?a[0].overlaps:null,plan:i===3?a[0].plan:null,
            wrong:wrong(i),
            flashes:q.flashes.length?q.flashes.reduce((s,n)=>s+n,0):null,
            worst:q.flashes.length?Math.max(...q.flashes):null,
            mae:q.abs/cells,extra:q.falseSky/cells,delta:q.delta/((N-1)*cols)};
    });
    output={width:j.w,height:j.h,trees:j.trees,cards:612,framesPerPass:N,renderer:j.renderer,rows,frames:j.frames,owners:j.owners,
        motion:{bottom:j.bottom,band:j.band,step:j.step,half:j.half,counts:j.metrics.map(m=>m.flashes)}};
    job=null;reset();ui();
    $('phase').textContent=j.w+' × '+j.h+'   /   '+j.trees.toLocaleString('en-US')+tr(' trees   /   '+N+' frames per pass',' 棵树   /   每轮 '+N+' 帧');
    const fields=[
        ['fps','FPS',1],['ms',tr('Frame ms','每帧 ms')],['p95','P95 ms'],['gpu','GPU ms'],
        ['heap',tr('Used heap MiB','已用堆 MiB'),1],['selection',tr('Selection ms','筛选 ms'),3],
        ['plan',tr('One-time analysis ms','一次性分析 ms')],
        ['overlaps',tr('Extra overlap cards','额外遮挡保护'),0],
        ['active',tr('Protected cards','保护张数'),1],['changes',tr('Changes / step','每步切换'),2],
        ['reversals',tr('A–B–A reversals','连续回切总数'),0],
        ['flashes',tr('Flash pixels · total','亮度回跳像素累计'),0],['worst',tr('Flash pixels · worst frame','单帧最多回跳像素'),0],
        ['wrong',tr('Wrong foreground %','前景归属错误 %'),2],
        ['blocked',tr('Sky gaps filled %','误填空隙 %'),1],['extra',tr('Excess sky px','多露天空 px')],
        ['mae',tr('Contour error px','轮廓误差 px')],['delta',tr('Motion error px','变化误差 px')]
    ];
    $('results').innerHTML='<table><thead><tr><th></th>'+modes.map(m=>'<th>'+m+'</th>').join('')+'</tr></thead><tbody>'+
        fields.map(([k,label,d])=>'<tr><td>'+label+'</td>'+rows.map(r=>'<td>'+fmt(r[k],d)+'</td>').join('')+'</tr>').join('')+'</tbody></table>';
    $('note').textContent=tr(
        'Shared WebAssembly heap, excluding browser and GPU memory. The last two modes get a separate sweep of '+(2*j.half+1)+' frames. A flash is a luma jump of at least 40/255 that returns within 15 on the next frame after motion alignment. Parallax can also trigger it. Dashes mean untested or unavailable.',
        '四档共用 WebAssembly 堆，不含浏览器和显存。后两档各另测 '+(2*j.half+1)+' 帧。对齐移动后，亮度跳变至少 40/255，下一帧回到初始值附近（相差不超过 15）记为一次回跳。视差也可能触发。横线表示未测或数据不可用。');
    $('note').textContent+=tr(
        ' Foreground errors count tree pixels assigned to the wrong patch or background against individual trees at 25 views. Holding just the skyline fixed scored ',
        ' 前景归属错误指 25 个机位中，逐树参照里的树木像素被画成了另一树丛或背景。只固定天际线时为 ')+fmt(wrong('sky'))+'%';
    $('progress').hidden=true;$('save').hidden=false;$('close').textContent=tr('Back','返回');
    window.dispatchEvent(new CustomEvent('ridge-results',{detail:output}));
}
function benchmark(){
    if(!ready||job||!player)return;
    const gl=world.getContext('webgl2'),ext=gl.getExtension('WEBGL_debug_renderer_info');
    const w=world.width,h=world.height;
    const focus=Math.max(w*3.35,h*4.3),step=740/focus;
    const bottom=Math.max(0,Math.round(h/2-focus*120/4288));
    const band=Math.min(h-bottom,Math.round(focus*320/4288));
    job={w,h,density,phase:0,index:0,order:[0,1,2,3,reference,0,1,2,3,2,3,null],frames:modes.map(()=>[]),ref:[],
        owners:Object.fromEntries([0,1,2,3,'sky'].map(key=>[key,{visible:0,wrong:0}])),
        bottom,band,step,half:Math.floor(36/step),tracks:[0,1,2].map(()=>new Uint8Array(w*band)),
        pixels:new Uint8Array(w*h*4),renderer:ext?gl.getParameter(ext.UNMASKED_RENDERER_WEBGL):'WebGL2',
        metrics:modes.map(()=>({abs:0,delta:0,extra:0,falseSky:0,lost:0,area:0,prev:new Int32Array(w),flashes:[]}))};
    output=null;reset();$('legend').hidden=true;
    $('phase').textContent=tr('Warming up','预热中');$('progress').hidden=false;$('progress').value=0;
    $('save').hidden=true;$('results').replaceChildren();$('close').textContent=tr('Cancel','取消');
    $('note').textContent=tr('Keep this tab visible. Pixel readback runs after timing.','请保持页面可见。画质检查在性能采样结束后单独进行。');
    $('report').showModal();
}
function cancel(msg){
    if(!job)return;
    job=null;reset();ui();
    $('phase').textContent=msg;$('progress').hidden=true;$('note').textContent='';
    $('close').textContent=tr('Back','返回');
    if(msg)window.dispatchEvent(new CustomEvent('ridge-error',{detail:msg}));
}
$('test').onclick=benchmark;
$('close').onclick=()=>$('report').close();
$('report').onclose=()=>{cancel('');last=0};
$('save').onclick=()=>{
    if(!output)return;
    const a=document.createElement('a');
    a.href=URL.createObjectURL(new Blob([JSON.stringify(output)],{type:'application/json'}));
    a.download='ridge-'+output.trees+'.json';a.click();setTimeout(()=>URL.revokeObjectURL(a.href),1000);
};
document.addEventListener('visibilitychange',()=>{
    if(document.hidden)cancel(tr('Tab hidden. Please retry.','页面已隐藏，请重测。'));
    last=0;
});
world.addEventListener('webglcontextlost',()=>fail(tr('Graphics context lost. Reload the page.','图形上下文丢失，请重新加载。')));
ui();
startRidge().then(p=>{player=p;window.dispatchEvent(new Event('ridge-ready'))}).catch(fail);
