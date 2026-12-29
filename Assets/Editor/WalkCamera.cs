using System;
using UnityEngine;

internal sealed partial class LiveLighting
{
    readonly bool walking;
    internal int EncodeCount {get; private set;}
    internal int PaintCount {get; private set;}
    internal int ViewCount {get; private set;}
    readonly Color[] paints=new Color[7];
    float cachedPhase=float.NaN,cachedEmission;
    Pass cachedPass;

    // For the 09 experiment the room geometry and light dimensions are fixed.
    // The animation phase controls both movable objects. The eye is never a key.
    internal bool RenderWalk(WalkCamera camera,float phase,Pass pass=Pass.Full,bool force=false)
    {
        if (!walking) throw new InvalidOperationException("Use the walk kernels for a movable camera.");
        phase=Mathf.Repeat(phase,1);
        bool dirty=force || cachedPhase!=phase || cachedPass!=pass || cachedEmission!=study.emission;
        for (int i=0;i<paints.Length;i++)
        {
            var c=study.surfaces[i].sharedMaterial.color;
            if (!paints[i].Equals(c)) dirty=true;
            paints[i]=c;
        }
        if (!grid.IsCreated())
        {
            if (!grid.Create()) throw new InvalidOperationException("Could not restore the atlas.");
            dirty=true;
        }
        if (!frame.IsCreated() && !frame.Create()) throw new InvalidOperationException("Could not restore the view.");
        Dispatch(phase,pass,dirty ? Stage.Complete:Stage.Resolve,camera);
        cachedPhase=phase;
        cachedPass=pass;
        cachedEmission=study.emission;
        return dirty;
    }
}
