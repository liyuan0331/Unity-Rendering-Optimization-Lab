using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Profiling;

public static partial class RegionExperiment
{
    // One submission per editor tick. Split, GUI, presentation blit, validation
    // and the offline supersampled reference are excluded from GPU markers.
    public static void TimeStroke()
    {
        if(!SystemInfo.supportsGpuRecorder)throw new NotSupportedException("GPU timestamps required.");
        var t=StrokeSetup();
        t.Select(3);
        const int paths=4,n=120;
        var marks=new CustomSampler[paths];
        var readers=new Recorder[paths];
        var counts=new int[paths];
        for(int i=0;i<paths;i++)
        {
            marks[i]=CustomSampler.Create("Lab123.Bridge."+(StrokeStudy.Path)i,true);
            readers[i]=marks[i].GetRecorder();readers[i].enabled=true;
        }
        var dst=CanvasStudy.Target(1920,1080);
        var csv=new StringBuilder("shot,path,sample,gpu_ms\n");
        int tick=0;
        void Step()
        {
            int exit=0;
            try
            {
                bool more=false;
                for(int i=0;i<paths;i++)
                {
                    var r=readers[i];
                    if(tick>64 && counts[i]<n && r.gpuSampleBlockCount==1 && r.gpuElapsedNanoseconds>0)
                    {
                        csv.AppendLine(FormattableString.Invariant($"Bridge,{(StrokeStudy.Path)i},{counts[i]},{r.gpuElapsedNanoseconds/1e6:F6}"));
                        counts[i]++;
                    }
                    if(counts[i]<n)more=true;
                }
                if(more)
                {
                    if(tick>1800)throw new InvalidOperationException("GPU counters missing "+string.Join(",",counts));
                    int k=tick%paths;
                    if(k==0)t.Pose((tick/paths)*6);
                    marks[k].Begin();
                    try{t.Render(dst,(StrokeStudy.Path)k);}
                    finally{marks[k].End();}
                    tick++;
                    EditorApplication.QueuePlayerLoopUpdate();
                    return;
                }
                File.WriteAllText(StrokeFolder+"/gpu.csv",csv.ToString());
                Debug.Log($"Lab123 GPU {SystemInfo.graphicsDeviceName} {SystemInfo.graphicsDeviceType} {tick} updates");
            }
            catch(Exception e){Debug.LogException(e);exit=1;}
            EditorApplication.update-=Step;
            foreach(var r in readers)r.enabled=false;
            RenderTexture.active=null;t.Release();UnityEngine.Object.DestroyImmediate(dst);
            EditorApplication.Exit(exit);
        }
        EditorApplication.update+=Step;
    }
}
