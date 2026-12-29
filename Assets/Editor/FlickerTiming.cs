using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Profiling;

public static partial class RegionExperiment
{
    // Diagnostic cost at the probe's internal size, not the cost of a
    // shipping renderer. Complete includes the reference and the detector.
    public static void TimeProbe()
    {
        if(!SystemInfo.supportsGpuRecorder)throw new NotSupportedException("GPU counters required");
        var t=ProbeSetup();
        const int paths=2,n=120;
        var marks=new CustomSampler[8];
        var readers=new Recorder[8];
        var counts=new int[8];
        for(int i=0;i<8;i++)
        {
            marks[i]=CustomSampler.Create("Lab121."+i,true);
            readers[i]=marks[i].GetRecorder();readers[i].enabled=true;
        }
        var csv=new StringBuilder("shot,path,sample,gpu_ms\n");
        int shot=0,tick=0;
        void Step()
        {
            int exit=0;
            try
            {
                bool more=false;
                for(int j=0;j<paths;j++)
                {
                    int i=shot*paths+j;
                    var r=readers[i];
                    if(tick>36 && counts[i]<n && r.gpuSampleBlockCount==1 && r.gpuElapsedNanoseconds>0)
                    {
                        string label=j==0?"complete":"detector_only";
                        csv.AppendLine(FormattableString.Invariant($"{FlickerStudy.Shots[shot]},{label},{counts[i]},{r.gpuElapsedNanoseconds/1e6:F6}"));
                        counts[i]++;
                    }
                    if(counts[i]<n)more=true;
                }
                if(!more)
                {
                    Debug.Log($"Lab121 GPU {FlickerStudy.Shots[shot]} at {tick}");
                    shot++;tick=0;
                    if(shot<4)t.Select(shot,1);
                }
                if(shot<4)
                {
                    if(tick>2000)throw new Exception("Counters missing "+string.Join(",",counts));
                    int k=tick%paths;
                    var mark=marks[shot*paths+k];
                    mark.Begin();
                    try
                    {
                        if(k==0)t.Advance();else t.Detect();
                    }
                    finally{mark.End();RenderTexture.active=null;}
                    tick++;
                    EditorApplication.QueuePlayerLoopUpdate();
                    return;
                }
                File.WriteAllText(ProbeFolder+"/gpu.csv",csv.ToString());
                Debug.Log($"Lab121 timestamps {SystemInfo.graphicsDeviceName} {SystemInfo.graphicsDeviceType}");
            }
            catch(Exception e){Debug.LogException(e);exit=1;}
            EditorApplication.update-=Step;
            foreach(var r in readers)r.enabled=false;
            t.Release();EditorApplication.Exit(exit);
        }
        EditorApplication.update+=Step;
    }
}
