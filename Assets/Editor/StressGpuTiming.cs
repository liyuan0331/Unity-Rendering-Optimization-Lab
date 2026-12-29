using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Profiling;
using Object=UnityEngine.Object;

public static partial class RegionExperiment
{
    // Interleave all fixtures for the same pose. Render and Detect each get
    // their own GPU markers. No overlays, offline reference or readbacks.
    public static void TimeStress()
    {
        if(!SystemInfo.supportsGpuRecorder || !Application.isBatchMode)
            throw new InvalidOperationException("Needs GPU counters in batch mode.");
        var game=StressSetup(out var test,out var edges);
        var rt=NativeTarget(game.Eye,1920,1080,1);
        edges.Prepare(rt.width,rt.height);
        foreach(var scene in Trials) test.Select(scene);
        var sceneMarkers=Array.ConvertAll(Trials,s=>CustomSampler.Create("Stress.Draw."+s,true));
        var edgeMarkers=Array.ConvertAll(Trials,s=>CustomSampler.Create("Stress.Detect."+s,true));
        var draw=Array.ConvertAll(sceneMarkers,m=>m.GetRecorder());
        var detect=Array.ConvertAll(edgeMarkers,m=>m.GetRecorder());
        foreach(var r in draw) r.enabled=true;
        foreach(var r in detect) r.enabled=true;
        int tick=0;
        const int samples=180;
        var count=new int[Trials.Length];
        var csv=new StringBuilder("update,scene,render_ms,detect_ms\n");
        void Step()
        {
            int exit=0;
            try
            {
                if(tick>=72)
                for(int i=0;i<Trials.Length;i++)
                {
                    if(count[i]>=samples || draw[i].gpuSampleBlockCount!=1 || detect[i].gpuSampleBlockCount!=1) continue;
                    long a=draw[i].gpuElapsedNanoseconds,b=detect[i].gpuElapsedNanoseconds;
                    if(a<=0 || b<=0) continue;
                    csv.AppendLine(FormattableString.Invariant($"{tick},{Trials[i]},{a/1e6:F6},{b/1e6:F6}"));
                    count[i]++;
                }
                if(tick%240==0) Debug.Log("Stress counters "+tick+" samples "+string.Join(",",count));
                if(Array.Exists(count,n=>n<samples))
                {
                    if(tick>1800) throw new InvalidOperationException("Missing GPU samples.");
                    int k=tick%Trials.Length;
                    test.Select(Trials[k]);
                    game.SetPose(StressStudy.Path((tick/Trials.Length)%samples/(float)samples),0);
                    game.Paint();
                    sceneMarkers[k].Begin();
                    try { game.Eye.Render(); }
                    finally { sceneMarkers[k].End(); }
                    edgeMarkers[k].Begin();
                    try { edges.Detect(rt); }
                    finally { edgeMarkers[k].End(); }
                    tick++;
                    EditorApplication.QueuePlayerLoopUpdate();
                    return;
                }
                if(game.PaintCount!=1) throw new InvalidOperationException("Unexpected cache invalidation.");
                File.WriteAllText($"{StressOutput}/gpu.csv",csv.ToString());
                Debug.Log($"Stress GPU complete on {SystemInfo.graphicsDeviceName} {SystemInfo.graphicsDeviceType}.");
            }
            catch(Exception e) { Debug.LogException(e);exit=1; }
            EditorApplication.update-=Step;
            foreach(var r in draw) r.enabled=false;
            foreach(var r in detect) r.enabled=false;
            game.Eye.targetTexture=null;
            edges.Release(); test.Release(); game.Release();
            Object.DestroyImmediate(rt);
            EditorApplication.Exit(exit);
        }
        EditorApplication.update+=Step;
    }
}
