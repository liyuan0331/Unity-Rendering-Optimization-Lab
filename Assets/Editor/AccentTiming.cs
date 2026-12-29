using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Profiling;

public static partial class RegionExperiment
{
    // One method per editor update. Unique names prevent delayed timestamp
    // counters crossing scene boundaries. Pose / shadow update is shared.
    public static void TimeAccents()
    {
        if(!SystemInfo.supportsGpuRecorder)throw new NotSupportedException("GPU timestamps required");
        var t=AccentSetup();
        int shots=AccentStudy.Names.Length;
        const int paths=2,n=180;
        var marks=new CustomSampler[paths*shots];
        var readers=new Recorder[marks.Length];
        var counts=new int[marks.Length];
        for(int i=0;i<marks.Length;i++)
        {
            marks[i]=CustomSampler.Create("Lab126."+AccentStudy.Names[i/paths]+"."+(AccentStudy.Path)(i%paths),true);
            readers[i]=marks[i].GetRecorder();
            readers[i].enabled=true;
        }
        var a=CanvasStudy.Target(1920,1080);
        var b=CanvasStudy.Target(1920,1080,1,0);
        var csv=new StringBuilder("shot,path,sample,gpu_ms\n");
        int lens=0,tick=0;
        void Step()
        {
            int exit=0;
            try
            {
                bool more=false;
                for(int j=0;j<paths;j++)
                {
                    int i=lens*paths+j;
                    var r=readers[i];
                    if(tick>48 && counts[i]<n && r.gpuSampleBlockCount==1 && r.gpuElapsedNanoseconds>0)
                    {
                        csv.AppendLine(FormattableString.Invariant($"{AccentStudy.Names[lens]},{(AccentStudy.Path)j},{counts[i]},{r.gpuElapsedNanoseconds/1e6:F6}"));
                        counts[i]++;
                    }
                    if(counts[i]<n)more=true;
                }
                if(!more)
                {
                    Debug.Log($"Lab126 GPU {AccentStudy.Names[lens]} completed at {tick}");
                    lens++;tick=0;
                    if(lens<shots)t.Select(lens);
                }
                if(lens<shots)
                {
                    if(tick>1800)throw new Exception("Unavailable counters "+string.Join(",",counts));
                    int k=tick%paths;
                    if(k==0)t.Pose((tick/paths)%180);
                    var mark=marks[lens*paths+k];
                    mark.Begin();
                    try{t.Render(a,b,(AccentStudy.Path)k);}
                    finally{mark.End();}
                    tick++;
                    EditorApplication.QueuePlayerLoopUpdate();
                    return;
                }
                File.WriteAllText(AccentFolder+"/gpu.csv",csv.ToString());
                Debug.Log($"Lab126 timestamps {SystemInfo.graphicsDeviceName} {SystemInfo.graphicsDeviceType}");
            }
            catch(Exception e){Debug.LogException(e);exit=1;}
            EditorApplication.update-=Step;
            foreach(var r in readers)r.enabled=false;
            RenderTexture.active=null;t.Release();CityField.Discard(a);CityField.Discard(b);
            EditorApplication.Exit(exit);
        }
        EditorApplication.update+=Step;
    }
}
