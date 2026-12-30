mergeInto(LibraryManager.library,{
    RidgeTick:function(){return window.ridge.tick();},
    RidgeX:function(){return window.ridge.x;},
    RidgeStart:function(){window.ridge.start(GLctx);},
    RidgeEnd:function(trees,active,changes,reversals,cpu,overlaps,plan){
        window.ridge.end(GLctx,trees,active,changes,reversals,cpu,overlaps,plan);
    }
});
