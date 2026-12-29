using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Profiling;
using CityView=CityShadows.View;
using Object=UnityEngine.Object;

public static partial class RegionExperiment
{
    // One uninterrupted traversal per mode. Interleaving modes on one field
    // would invalidate the lamp cache. Only collect after a moving warmup.
    public static void TimeBlend()
    {
        if(!SystemInfo.supportsGpuRecorder || !Application.isBatchMode)
            throw new InvalidOperationException("Needs GPU counters in batch mode.");
        var city=BlendSetup();
        var game=city.Game;
        var rt=NativeTarget(game.Eye,1920,1080,1);
        string[] labels={"100_11.0","100_11.1","100_still","1000_11.0","1000_11.1","1000_still"};
        var markers=Array.ConvertAll(labels,s=>CustomSampler.Create("Blend."+s,true));
        var readers=Array.ConvertAll(markers,m=>m.GetRecorder());
        foreach(var r in readers)r.enabled=true;
        const int frames=360;
        var csv=new StringBuilder("path,sample,gpu_ms\n");
        int k=0,tick=-48,n=0;
        void Step()
        {
            int exit=0;
            try
            {
                var r=readers[k];
                if(tick>0 && r.gpuSampleBlockCount==1 && r.gpuElapsedNanoseconds>0)
                {
                    csv.AppendLine(FormattableString.Invariant($"{labels[k]},{n},{r.gpuElapsedNanoseconds/1e6:F6}"));
                    if(++n==frames){k++;n=0;tick=-48;}
                }
                if(k<labels.Length)
                {
                    if(tick>frames*2)throw new InvalidOperationException("GPU measurements incomplete.");
                    bool still=k%3==2;
                    if(tick==-48)
                    {
                        city.Select(k<3?1:2);
                        city.Display(k%3==0?CityView.Legacy:CityView.Neural);
                    }
                    float t=(tick+frames)%frames/(float)frames;
                    city.Pose(StressStudy.Path(t),still?CityShadows.ShotPhase:t);
                    int updates=city.Smooth.Updates,samples=city.Smooth.Samples;
                    if(tick>=0)markers[k].Begin();
                    try{city.Paint();game.Eye.Render();}
                    finally{if(tick>=0)markers[k].End();}
                    if(tick>=0 && still && updates!=city.Smooth.Updates)throw new Exception("Cache miss");
                    if(tick>=0 && city.Smooth.Samples>samples+1)Debug.LogWarning("Multiple new lamp samples at "+tick);
                    tick++;EditorApplication.QueuePlayerLoopUpdate();
                    return;
                }
                File.WriteAllText($"{BlendFolder}/gpu.csv",csv.ToString());
                Debug.Log($"11.1 GPU timing done {SystemInfo.graphicsDeviceName} {SystemInfo.graphicsDeviceType}.");
            }
            catch(Exception e){Debug.LogException(e);exit=1;}
            EditorApplication.update-=Step;
            foreach(var r in readers)r.enabled=false;
            game.Eye.targetTexture=null;city.Release();Object.DestroyImmediate(rt);
            EditorApplication.Exit(exit);
        }
        EditorApplication.update+=Step;
    }
}
