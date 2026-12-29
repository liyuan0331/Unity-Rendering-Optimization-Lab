using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Profiling;

public static partial class RegionExperiment
{
    // One submission per editor update. Marker names contain the shot and
    // renderer, so delayed counters cannot be charged to another path.
    public static void TimeCanvas()
    {
        if(!SystemInfo.supportsGpuRecorder)throw new NotSupportedException("GPU timestamps required.");
        var t=CanvasSetup();
        const int paths=5,n=120;
        string[] labels={"raw","canvas","msaa4","resolve_only","msaa_windows"};
        int size=CanvasNames.Length*paths;
        var marks=new CustomSampler[size];
        var readers=new Recorder[size];
        var counts=new int[size];
        for(int i=0;i<size;i++)
        {
            marks[i]=CustomSampler.Create("Lab12."+CanvasNames[i/paths]+"."+labels[i%paths],true);
            readers[i]=marks[i].GetRecorder();
            readers[i].enabled=true;
        }
        var a=CanvasStudy.Target(1920,1080);
        var b=CanvasStudy.Target(1920,1080,4);
        var dst=CanvasStudy.Target(1920,1080,1,0);
        var csv=new StringBuilder("subject,path,sample,gpu_ms\n");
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
                        csv.AppendLine(FormattableString.Invariant($"{CanvasNames[lens]},{labels[j]},{counts[i]},{r.gpuElapsedNanoseconds/1e6:F6}"));
                        counts[i]++;
                    }
                    if(counts[i]<n)more=true;
                }
                if(!more)
                {
                    Debug.Log($"Lab12 GPU {CanvasNames[lens]} completed at {tick}");
                    lens++;tick=0;
                    if(lens<CanvasNames.Length)t.Select(lens);
                }
                if(lens<CanvasNames.Length)
                {
                    if(tick>900)throw new Exception("Counters missing "+string.Join(",",counts));
                    int k=tick%paths;
                    if(k==0)t.Pose((tick/paths)/360f);
                    var mark=marks[lens*paths+k];
                    mark.Begin();
                    try
                    {
                        if(k!=3)t.Draw((k==2 || k==4)?b:a,k==1,k==4);
                        if(k==1 || k==3)t.Resolve(a,dst);
                    }
                    finally{mark.End();}
                    tick++;
                    EditorApplication.QueuePlayerLoopUpdate();
                    return;
                }
                File.WriteAllText(CanvasOut+"/gpu.csv",csv.ToString());
                Debug.Log($"Lab12 timestamps {SystemInfo.graphicsDeviceName} {SystemInfo.graphicsDeviceType}");
            }
            catch(Exception e){Debug.LogException(e);exit=1;}
            EditorApplication.update-=Step;
            foreach(var r in readers)r.enabled=false;
            RenderTexture.active=null;
            t.Release();CityField.Discard(a);CityField.Discard(b);CityField.Discard(dst);
            EditorApplication.Exit(exit);
        }
        EditorApplication.update+=Step;
    }
}
