'use strict';
// English is the public default. Each demo and its benchmark frames share the URL language.
const chineseUI = new URLSearchParams(location.search).get('lang') === 'zh';
const labelFor = (english, chinese) => chineseUI ? chinese : english;
if (chineseUI) {
    document.documentElement.lang = 'zh-CN';
    for (const element of document.querySelectorAll('[data-zh]')) {
        const node = Array.from(element.childNodes).find(n => n.nodeType === Node.TEXT_NODE && n.data.trim());
        if (node) node.data = element.dataset.zh;
    }
    for (const attr of ['title', 'aria-label']) {
        for (const element of document.querySelectorAll('[data-zh-' + attr + ']'))
            element.setAttribute(attr, element.getAttribute('data-zh-' + attr));
    }
}
const languageLink = document.getElementById('language');
languageLink.href = chineseUI ? '?lang=en' : '?lang=zh';
languageLink.textContent = chineseUI ? 'English' : '中文';
languageLink.lang = chineseUI ? 'en' : 'zh-CN';

// A single host for live scenes. ForestRun releases resources when the
// scene or rendering path changes. Benchmarks own separate, short-lived hosts.
async function mountPlayer(config){
    const frame=document.createElement('iframe');
    frame.title=labelFor('Light Lab live scene','羽安 自适应渲染 实时三维场景');frame.tabIndex=-1;
    $('viewport').append(frame);
    const view=frame.contentWindow,doc=frame.contentDocument;
    doc.body.style.margin='0';
    world=doc.createElement('canvas');
    world.id='unity-canvas';world.tabIndex=-1;
    world.style.cssText='display:block;width:100vw;height:100vh;outline:none';
    world.width=1920;world.height=1080;
    doc.body.append(world);
    world.addEventListener('webglcontextlost',()=>{
        if(!sample.done)fail(labelFor('Graphics context lost. Please reload.','图形上下文已丢失，请重新加载页面。'));
    });
    view.forest=window.forest;
    if(window.checkDrawCalls)window.checkDrawCalls(view);
    watchGeometry(view);
    const script=doc.createElement('script');
    const bundled=$('loaderSource');
    if(bundled){script.textContent=bundled.textContent;doc.body.append(script)}
    else await new Promise((ok,err)=>{
        script.onload=ok;script.onerror=()=>err(Error(labelFor('Unity loader missing.','加载器未找到')));
        script.src=new URL('Build/Player.loader.js',location.href).href;
        doc.body.append(script);
    });
    const options={...config,devicePixelRatio:pixelRatio(),
        streamingAssetsUrl:new URL('StreamingAssets/',location.href).href};
    for(const k of ['dataUrl','frameworkUrl','codeUrl'])options[k]=new URL(config[k],location.href).href;
    runtime=await view.createUnityInstance(world,options,v=>$('bar').value=v);
}

// Called only in the measurement document after the last sample. Leave the
// render callback first and finish cleanup before the next side starts.
async function finishMeasurement(result){
    if(runtime&&!result.error){
        try{
            await runtime.Quit();
            world.getContext('webgl2')?.getExtension('WEBGL_lose_context')?.loseContext();
        }catch(e){
            result.error=labelFor('Could not release benchmark resources. Please retry.','测试资源释放失败，请重新测试。');
            console.warn(e);
        }
    }
    parent.postMessage(result,'*');
}
