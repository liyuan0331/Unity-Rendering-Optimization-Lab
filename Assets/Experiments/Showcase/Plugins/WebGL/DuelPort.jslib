mergeInto(LibraryManager.library,{
  DuelTick: function(){return window.duel.tick();},
  DuelStage: function(){return window.duel.stage();},
  DuelBegin: function(){window.duel.begin(GLctx);},
  DuelEnd: function(n,resources,divisor,layerPixels){window.duel.end(GLctx,n,resources,divisor,layerPixels);}
});
