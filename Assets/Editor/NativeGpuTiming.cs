using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Profiling;
using Object=UnityEngine.Object;

public static partial class RegionExperiment
{
    // One submission per editor update. Read the asynchronous counters by
    // sampler identity, independently of the CPU frame which returns them.
    public static void TimeNative()
    {
        if (!Application.isBatchMode || !SystemInfo.supportsGpuRecorder)
            throw new InvalidOperationException("GPU counters and batch mode required.");
        var game=NativeSetup();
        var square=NativeTarget(game.Eye,768,768,4);
        var wide=NativeTarget(game.Eye,1920,1080,4);
        var compute=new LiveLighting(game.GetComponent<BoxStudy>(),LiveLighting.FieldSize,walk:true);
        string[] labels={"09_cached_768","10_cached_768","10_cached_1080p","10_repaint_1080p"};
        var markers=Array.ConvertAll(labels,s=>CustomSampler.Create("Lab10."+s,true));
        var readers=Array.ConvertAll(markers,m=>m.GetRecorder());
        foreach (var reader in readers) reader.enabled=true;
        var csv=new StringBuilder("update,path,gpu_ms\n");
        var counts=new int[labels.Length];
        const int samples=180;
        int tick=0;
        void Step()
        {
            int exit=0;
            try
            {
                if (tick>=40)
                for(int i=0;i<readers.Length;i++)
                {
                    var r=readers[i];
                    if (counts[i]>=samples || r.gpuSampleBlockCount!=1 || r.gpuElapsedNanoseconds<=0) continue;
                    csv.AppendLine(FormattableString.Invariant($"{tick},{labels[i]},{r.gpuElapsedNanoseconds/1e6:F6}"));
                    counts[i]++;
                }
                if(tick%160==0) Debug.Log("Lab10 GPU "+tick+" samples "+string.Join(",",counts));
                if (Array.Exists(counts,n=>n<samples))
                {
                    if(tick>=980) throw new InvalidOperationException("Missing native GPU counters.");
                    int k=tick%4;
                    var eye=WalkCamera.Tour((tick/4)%samples/(float)samples);
                    if (k!=0)
                    {
                        game.Eye.targetTexture=k==1 ? square:wide;
                        game.Eye.aspect=k==1 ? 1f:16f/9;
                        game.SetPose(eye,0);
                    }
                    markers[k].Begin();
                    try
                    {
                        if(k==0) compute.RenderWalk(eye,0);
                        else
                        {
                            game.Paint(k==3);
                            game.Eye.Render();
                            game.Eye.targetTexture.ResolveAntiAliasedSurface();
                        }
                    }
                    finally {markers[k].End();}
                    tick++;
                    EditorApplication.QueuePlayerLoopUpdate();
                    return;
                }
                if (compute.PaintCount!=1 || game.PaintCount!=1+tick/4)
                    throw new InvalidOperationException("Unexpected cache invalidation during timing.");
                File.WriteAllText($"{NativeOutput}/gpu.csv",csv.ToString());
                Debug.Log($"Lab10 GPU complete {SystemInfo.graphicsDeviceName} {SystemInfo.graphicsDeviceType}, {samples} per path.");
            }
            catch(Exception e) {Debug.LogException(e); exit=1;}
            EditorApplication.update-=Step;
            foreach(var r in readers) r.enabled=false;
            compute.Dispose();
            game.Eye.targetTexture=null;
            Object.DestroyImmediate(square);
            Object.DestroyImmediate(wide);
            game.Release();
            EditorApplication.Exit(exit);
        }
        EditorApplication.update+=Step;
    }
}
