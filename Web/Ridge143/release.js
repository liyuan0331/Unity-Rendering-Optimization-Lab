'use strict';
const $=id=>document.getElementById(id);
const zh=new URLSearchParams(location.search).get('lang')==='zh';
const tr=(en,cn)=>zh?cn:en;
if(zh){
    document.documentElement.lang='zh-CN';
    document.title='羽安 自适应渲染 · 树梢间的天空';
    document.querySelectorAll('[data-zh]').forEach(e=>e.textContent=e.dataset.zh);
}
$('language').textContent=tr('中文','English');
$('language').href=zh?'?lang=en':'?lang=zh';
async function startRidge(){
    const config={companyName:'Yuan',productName:'Light Lab Ridge',productVersion:'14.4',
        matchWebGLToCanvasSize:true,devicePixelRatio:Math.min(devicePixelRatio,2),
        showBanner(msg,type){if(type==='error')fail(msg);else console.warn(msg)}};
    const loader=document.createElement('script');
    if(window.pack13){
        if(!window.DecompressionStream)throw Error(tr('Use a browser with gzip support.','请使用支持 gzip 解压的新版浏览器。'));
        const unpack=async (key,type)=>{
            const binary=atob(window.pack13[key]),buf=new Uint8Array(binary.length);
            for(let i=0;i<buf.length;i++)buf[i]=binary.charCodeAt(i);
            const stream=new Blob([buf]).stream().pipeThrough(new DecompressionStream('gzip'));
            return URL.createObjectURL(new Blob([await new Response(stream).arrayBuffer()],{type}));
        };
        [config.dataUrl,config.frameworkUrl,config.codeUrl]=await Promise.all([
            unpack('data','application/octet-stream'),unpack('framework','text/javascript'),unpack('wasm','application/wasm')]);
        window.pack13=null;
        loader.textContent=$('loaderSource').textContent;
        document.body.append(loader);
    }else{
        config.dataUrl='Build/Player.data.gz';config.frameworkUrl='Build/Player.framework.js.gz';config.codeUrl='Build/Player.wasm.gz';
        await new Promise((ok,err)=>{
            loader.src='Build/Player.loader.js';loader.onload=ok;loader.onerror=err;
            document.body.append(loader);
        });
    }
    const player=await createUnityInstance($('world'),config,v=>$('bar').value=v);
    if($('loaderSource'))for(const k of ['dataUrl','frameworkUrl','codeUrl'])URL.revokeObjectURL(config[k]);
    return player;
}
