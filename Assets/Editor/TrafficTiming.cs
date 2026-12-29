using System;
using System.IO;
using System.Text;
using UnityEngine;
using Object=UnityEngine.Object;
using TrafficPass=TrafficStudy.Pass;
using Lens=TrafficStudy.Lens;

public static partial class RegionExperiment
{
    // Match the explicit GPU-completion protocol of 11.2. Isolate small
    // shadow costs in batches to amortise the one-pixel synchronization.
    public static void TimeTraffic()
    {
        var t=TrafficSetup();
        try {TrafficCosts(t,TrafficFolder+"/timing.csv");}
        finally{t.Release();}
    }
    static void TrafficCosts(TrafficStudy t,string file)
    {
        var cam=t.Eye;
        var rt=NativeTarget(cam,1920,1080,1);
        var csv=new StringBuilder("buildings,test,method,sample,batch,ms_per_frame,work_per_frame,city_rebuilds\n");
        var sw=new System.Diagnostics.Stopwatch();
        string[] tests={"car","both","jump","hold","road_only","rebuild"};
        try
        {
            for(int scene=0;scene<2;scene++)
            {
                t.Select(scene);
                int count=scene==0?100:1000;
                for(int test=0;test<tests.Length;test++)
                for(int round=0;round<3;round++)
                for(int index=0;index<3;index++)
                {
                    // Rotate the order to spread warmup and clock changes across methods.
                    int pass=(round+index)%3;
                    if((test>0 && pass==0) || ((test==3 || test==5) && pass==1))continue;
                    var mode=(TrafficPass)pass;
                    int batch=test==4?32:1;
                    int rounds=test==4?16:test==5?12:40;
                    t.RenderState(0,TrafficStudy.LampStart,Lens.Follow,mode);
                    for(int i=-12;i<rounds;i++)
                    {
                        int work=0,builds=t.City.Sky.Builds;
                        sw.Restart();
                        for(int j=0;j<batch;j++)
                        {
                            int f=(i+round*rounds)*batch+j;
                            float x=test==2?(i%2==0?-.72f:.72f):test==3?0:TrafficStudy.Position(f/720f);
                            float phase=test==1?Mathf.Repeat(f/360f,1):TrafficStudy.LampStart;
                            if(test==4)
                            {
                                t.Road.Paint(t.City,new Vector2(x,t.Location.y),t.Center,mode==TrafficPass.Full,true);
                            }
                            else
                            {
                                // Deliberate worst-case control: discard even the unchanged static mask.
                                if(test==5)t.City.Sky.Rebuild();
                                t.RenderState(x,phase,Lens.Follow,mode);
                                cam.Render();
                            }
                            work+=t.Road.Work;
                        }
                        WaitForJumpTarget(test==4?t.Road.texture:rt);
                        sw.Stop();
                        if(i<0)continue;
                        int delta=t.City.Sky.Builds-builds;
                        if(delta!=(test==5?1:0) || (test==3 && work!=0))
                            throw new InvalidOperationException("Unexpected shadow work.");
                        csv.AppendLine(FormattableString.Invariant($"{count},{tests[test]},{mode},{i+round*rounds},{batch},{sw.Elapsed.TotalMilliseconds/batch:F6},{work/(float)batch:F1},{delta}"));
                    }
                }
            }
            File.WriteAllText(file,csv.ToString());
            Debug.Log($"113 test timing done {SystemInfo.graphicsDeviceName} {SystemInfo.graphicsDeviceType}");
        }
        finally{cam.targetTexture=null;Object.DestroyImmediate(rt);}
    }
}
