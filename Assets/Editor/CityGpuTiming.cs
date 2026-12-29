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
    // One submission per editor update. Preload layouts once. For "still",
    // set the lamp and prepare caches before opening the marker. For "move"
    // both the original room atlas and the new city update inside it.
    public static void TimeCity()
    {
        if(!SystemInfo.supportsGpuRecorder || !Application.isBatchMode)
            throw new InvalidOperationException("Needs GPU counters in batch mode.");
        var city=CitySetup();
        var game=city.Game;
        var rt=NativeTarget(game.Eye,1920,1080,1);
        string[] labels={"old_still","old_move","unity_move","ai_still","ai_move","dense_still","dense_move",
            "unity_still","dense_unity_move","switch_cached","reproject100","reproject1000"};
        var markers=Array.ConvertAll(labels,s=>CustomSampler.Create("Lab11."+s,true));
        var readers=Array.ConvertAll(markers,m=>m.GetRecorder());
        foreach(var r in readers) r.enabled=true;
        const int samples=120;
        int tick=0;
        var counts=new int[labels.Length];
        var csv=new StringBuilder("update,path,gpu_ms\n");
        var first=new StringBuilder("layout,cpu_prepare_ms\n");
        for(int i=1;i<=3;i++)
        {
            var clock=System.Diagnostics.Stopwatch.StartNew();
            city.Select(i);city.Paint();
            clock.Stop();
            if(i!=1) first.AppendLine(FormattableString.Invariant($"{i},{clock.Elapsed.TotalMilliseconds:F4}"));
        }
        File.WriteAllText($"{CityOutput}/prepare.csv",first.ToString());
        void Step()
        {
            int exit=0;
            try
            {
                if(tick>=labels.Length*10)
                for(int i=0;i<readers.Length;i++)
                {
                    var r=readers[i];
                    if(counts[i]>=samples || r.gpuSampleBlockCount!=1 || r.gpuElapsedNanoseconds<=0) continue;
                    csv.AppendLine(FormattableString.Invariant($"{tick},{labels[i]},{r.gpuElapsedNanoseconds/1e6:F6}"));
                    counts[i]++;
                }
                if(tick%360==0) Debug.Log("Lab11 GPU "+tick+" samples "+string.Join(",",counts));
                if(Array.Exists(counts,n=>n<samples))
                {
                    if(tick>2300) throw new InvalidOperationException("Missing GPU samples.");
                    int k=tick%labels.Length;
                    float t=((tick/labels.Length)%samples+.5f)/samples;
                    var eye=StressStudy.Path(t);
                    var mode=k<2 ? CityView.Legacy:k==2 || k==7 || k==8 ? CityView.Unity:CityView.Neural;
                    bool dense=k==5 || k==6 || k==8 || k==11;
                    bool still=k==0 || k==3 || k==5 || k==7 || k==9;
                    city.Display(mode);
                    city.Select(dense ? 2:1);
                    city.Pose(eye,still?0:k==11 ? t+.5f:t);
                    if(still) city.Paint();
                    if(k==9)
                    {
                        city.Select(3);city.Paint();
                        city.Select(1);
                    }
                    int stamp=city.Field.Updates,atlas=game.PaintCount;
                    markers[k].Begin();
                    try
                    {
                        if(k==9) city.Select(3);
                        if(k>=10) city.ForceProjection();
                        city.Paint();game.Eye.Render();
                    }
                    finally {markers[k].End();}
                    if(still && ((k!=9 && city.Field.Updates!=stamp) || game.PaintCount!=atlas))
                        throw new InvalidOperationException("Unexpected cache invalidation.");
                    if((k==1 || k==4 || k==6 || k>=10) && game.PaintCount!=atlas+1)
                        throw new InvalidOperationException("Expected a fresh room atlas.");
                    if((k==4 || k==6 || k>=10) && city.Field.Updates!=stamp+1)
                        throw new InvalidOperationException("Expected a fresh field for "+labels[k]);
                    tick++;EditorApplication.QueuePlayerLoopUpdate();
                    return;
                }
                File.WriteAllText($"{CityOutput}/gpu.csv",csv.ToString());
                Debug.Log($"Lab11 GPU complete on {SystemInfo.graphicsDeviceName} {SystemInfo.graphicsDeviceType}.");
            }
            catch(Exception e) {Debug.LogException(e);exit=1;}
            EditorApplication.update-=Step;
            foreach(var r in readers) r.enabled=false;
            game.Eye.targetTexture=null;city.Release();Object.DestroyImmediate(rt);
            EditorApplication.Exit(exit);
        }
        EditorApplication.update+=Step;
    }
}
