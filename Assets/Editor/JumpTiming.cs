using System;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;
using CityView=CityShadows.View;
using Object=UnityEngine.Object;

public static partial class RegionExperiment
{
    // One explicit completion per submission. Includes CPU submission and
    // synchronization. Not comparable to an isolated GPU timestamp interval.
    static void WaitForJumpTarget(RenderTexture target)
    {
        var request=AsyncGPUReadback.Request(target,0,0,1,0,1,0,1);
        request.WaitForCompletion();
        if(request.hasError)throw new InvalidOperationException("Readback failed");
    }
    public static void TimeJump()
    {
        var city=JumpSetup();
        try{MeasureJumpCost(city,JumpFolder+"/timing.csv");}
        finally{city.Release();}
    }
    static void MeasureJumpCost(CityShadows city,string output)
    {
        var cam=city.Game.Eye;
        var rt=NativeTarget(cam,1920,1080,1);
        var csv=new StringBuilder("buildings,test,method,sample,elapsed_ms,network_evaluations,mask_rebuilds\n");
        string[] tests={"six","nine","varied","moving","fixed","build"};
        string[] methods={"11.1","11.1raw","11.2"};
        var modes=new[]{CityView.Neural,CityView.Coarse,CityView.Visibility};
        var sw=new System.Diagnostics.Stopwatch();
        try
        {
            for(int scene=1;scene<=2;scene++)
            {
                city.Select(scene);
                for(int kind=0;kind<tests.Length;kind++)
                for(int order=0;order<3;order++)
                {
                    int method=(kind+order+scene)%3;
                    if(kind>=4 && method!=2)continue;
                    city.Display(modes[method]);
                    bool build=kind==5;
                    int count=build?24:kind==3?360:120;
                    for(int i=build?-3:-24;i<count;i++)
                    {
                        int f=(i+360)%360;
                        float t=kind==0?(f%2==0?45:315)/360f:kind==1?(f%2==0?135:315)/360f:
                            kind==2?Mathf.Repeat(f*.381966f+.013f,1):kind==3?f/360f:CityShadows.ShotPhase;
                        int old=city.Smooth?.Samples??0,builds=city.Sky.Builds,updates=city.Sky.Updates;
                        sw.Restart();
                        if(build){city.Sky.Rebuild();WaitForJumpTarget(city.Sky.preview);}
                        else
                        {
                            city.Pose(kind==4?StressStudy.Path(f/360f):CityShadows.Shot,t);
                            city.Paint();cam.Render();
                            WaitForJumpTarget(rt);
                        }
                        sw.Stop();
                        if(i<0)continue;
                        int samples=(city.Smooth?.Samples??0)-old,rebuilds=city.Sky.Builds-builds;
                        if(method==2 && !build && (rebuilds!=0 || city.Sky.Updates-updates!=(kind==4?0:1)))
                            throw new Exception("Unexpected visibility work");
                        if(method<2 && kind<=1 && samples!=(kind==0?6:9))
                            throw new Exception("Unexpected cached grid samples");
                        csv.AppendLine(FormattableString.Invariant($"{(scene==1?100:1000)},{tests[kind]},{methods[method]},{i},{sw.Elapsed.TotalMilliseconds:F6},{(method==0?samples:0)},{rebuilds}"));
                    }
                }
            }
            File.WriteAllText(output,csv.ToString());
            Debug.Log($"11.2 timings done {SystemInfo.graphicsDeviceName} {SystemInfo.graphicsDeviceType}");
        }
        finally{cam.targetTexture=null;Object.DestroyImmediate(rt);}
    }
}
