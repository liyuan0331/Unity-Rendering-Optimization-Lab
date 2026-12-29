mergeInto(LibraryManager.library,{
  Forest140Tick:function(){return window.forest.tick();},
  Forest140Value:function(i){return window.forest.input[i];},
  Forest140Begin:function(){window.forest.begin();},
  Forest140Done:function(active,trees,reduced,reps,slots,radius,height,instanced){window.forest.end(GLctx,active,trees,reduced,reps,slots,radius,height,instanced);}
});
