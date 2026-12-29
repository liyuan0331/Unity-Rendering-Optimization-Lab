mergeInto(LibraryManager.library,{
  ForestTick:function(){return window.forest.tick();},
  ForestValue:function(i){return window.forest.input[i];},
  ForestBegin:function(){window.forest.begin(GLctx);},
  ForestDone:function(active,trees,reduced,reps,slots,radius,height,instanced,resident,builds,retired,visited){window.forest.end(GLctx,active,trees,reduced,reps,slots,radius,height,instanced,resident,builds,retired,visited);}
});
