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
    public static void TimeEdges()
    {
        if (!Application.isBatchMode || !SystemInfo.supportsGpuRecorder)
            throw new InvalidOperationException("GPU counters and batch mode required.");
        var game=EdgeSetup(out var edges);
        // Explicit renders, no implicit OnRenderImage blits. The same geometry
        // is used throughout. Only the tagged path writes IDs into alpha.
        edges.enabled=false;
        var study=game.GetComponent<BoxStudy>();
        var renderers=new Renderer[8];
        study.surfaces.CopyTo(renderers,0);
        renderers[7]=study.lamp.GetComponent<Renderer>();
        var cam=game.Eye;
        var raw=NativeTarget(cam,1920,1080,1);
        var tagged=NativeTarget(cam,1920,1080,1);
        var msaa=NativeTarget(cam,1920,1080,4);
        var preview=new RenderTexture(1920,1080,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Linear);
        if (!preview.Create() || msaa.antiAliasing!=4) throw new InvalidOperationException("Check GPU target support.");
        edges.Prepare(1920,1080);
        string[] labels={"raw","tag_detect","detect_only","tag_detect_overlay","msaa4"};
        var markers=Array.ConvertAll(labels,s=>CustomSampler.Create("LabEdge."+s,true));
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
                if(tick%160==0) Debug.Log("LabEdge GPU "+tick+" samples "+string.Join(",",counts));
                if (Array.Exists(counts,n=>n<samples))
                {
                    if(tick>=1450) throw new InvalidOperationException("Missing native GPU counters.");
                    int k=tick%labels.Length;
                    bool ids=k==1 || k==3;
                    cam.targetTexture=ids ? tagged:k==4 ? msaa:raw;
                    cam.allowMSAA=k==4;
                    var bg=cam.backgroundColor;
                    bg.a=ids ? 0:1;
                    cam.backgroundColor=bg;
                    foreach (var renderer in renderers)
                    {
                        if (ids) renderer.sharedMaterial.EnableKeyword("LAB_EDGE_IDS");
                        else renderer.sharedMaterial.DisableKeyword("LAB_EDGE_IDS");
                    }
                    game.SetPose(WalkCamera.Tour((tick/labels.Length)%samples/(float)samples),0);
                    game.Paint();
                    markers[k].Begin();
                    try
                    {
                        if(k!=2) cam.Render();
                        if(k==4) msaa.ResolveAntiAliasedSurface();
                        // The isolated pass uses the preceding tagged frame of this same pose.
                        if(ids || k==2) edges.Detect(tagged);
                        if(k==3) edges.Inspect(tagged,preview,EdgeStudy.View.Overlay);
                    }
                    finally {markers[k].End();}
                    tick++;
                    EditorApplication.QueuePlayerLoopUpdate();
                    return;
                }
                if (game.PaintCount!=1)
                    throw new InvalidOperationException("Unexpected cache invalidation during timing.");
                File.WriteAllText($"{EdgeOutput}/gpu.csv",csv.ToString());
                Debug.Log($"LabEdge GPU complete {SystemInfo.graphicsDeviceName} {SystemInfo.graphicsDeviceType}, {samples} per path.");
            }
            catch(Exception e) {Debug.LogException(e); exit=1;}
            EditorApplication.update-=Step;
            foreach(var r in readers) r.enabled=false;
            edges.Release();
            game.Eye.targetTexture=null;
            Object.DestroyImmediate(raw);
            Object.DestroyImmediate(tagged);
            Object.DestroyImmediate(msaa);
            Object.DestroyImmediate(preview);
            game.Release();
            EditorApplication.Exit(exit);
        }
        EditorApplication.update+=Step;
    }
}
