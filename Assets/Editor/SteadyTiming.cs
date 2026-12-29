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
    public static void TimeSteady()
    {
        if(!SystemInfo.supportsGpuRecorder)throw new NotSupportedException("GPU timestamps required.");
        var t=SteadySetup();
        const int paths=4,n=120;
        var methods=new[]{SteadyStudy.Path.Canvas,SteadyStudy.Path.Steady,SteadyStudy.Path.Front,SteadyStudy.Path.Road};
        int size=SteadyStudy.Names.Length*paths;
        var marks=new CustomSampler[size];
        var readers=new Recorder[size];
        var counts=new int[size];
        for(int i=0;i<size;i++)
        {
            marks[i]=CustomSampler.Create("Lab122."+SteadyStudy.Names[i/paths]+"."+methods[i%paths],true);
            readers[i]=marks[i].GetRecorder();
            readers[i].enabled=true;
        }
        var a=CanvasStudy.Target(1920,1080);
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
                        csv.AppendLine(FormattableString.Invariant($"{SteadyStudy.Names[lens]},{methods[j]},{counts[i]},{r.gpuElapsedNanoseconds/1e6:F6}"));
                        counts[i]++;
                    }
                    if(counts[i]<n)more=true;
                }
                if(!more)
                {
                    Debug.Log($"Lab122 GPU {SteadyStudy.Names[lens]} completed at {tick}");
                    lens++;tick=0;
                    if(lens<SteadyStudy.Names.Length)t.Select(lens);
                }
                if(lens<SteadyStudy.Names.Length)
                {
                    if(tick>2000)throw new Exception("Counters missing "+string.Join(",",counts));
                    int k=tick%paths;
                    if(k==0)t.Pose((tick/paths)%120);
                    var mark=marks[lens*paths+k];
                    mark.Begin();
                    try
                    {
                        t.Draw(a,methods[k]);
                        t.Resolve(a,dst,methods[k]);
                    }
                    finally{mark.End();}
                    tick++;
                    EditorApplication.QueuePlayerLoopUpdate();
                    return;
                }
                File.WriteAllText(SteadyFolder+"/gpu.csv",csv.ToString());
                Debug.Log($"Lab122 timestamps {SystemInfo.graphicsDeviceName} {SystemInfo.graphicsDeviceType}");
            }
            catch(Exception e){Debug.LogException(e);exit=1;}
            EditorApplication.update-=Step;
            foreach(var r in readers)r.enabled=false;
            RenderTexture.active=null;
            t.Release();CityField.Discard(a);CityField.Discard(dst);
            EditorApplication.Exit(exit);
        }
        EditorApplication.update+=Step;
    }
}
