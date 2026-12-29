using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Profiling;

// Run the batch editor without -quit. Recorder returns delayed GPU timestamps
// on later editor frames. A bounded update loop owns shutdown.
public static class LiveGpuTiming
{
    const int Count=16;
    static LiveLighting live,previous;
    static CustomSampler full,direct;
    static Recorder a,b;
    static int tick,valid,fullCount,directCount;
    static bool single,walk;
    static string folder;
    static StringBuilder csv;
    public static void Run() => Start(false);
    public static void RunSingle() => Start(true);
    public static void RunField() => Start(true,true);
    public static void RunWalk() => Start(true,true,true);
    static void Start(bool one,bool field=false,bool camera=false)
    {
        if (!Application.isBatchMode) throw new InvalidOperationException("Batch mode only.");
        try
        {
            Debug.Log("GPU recorder supported: "+SystemInfo.supportsGpuRecorder);
            if (!SystemInfo.supportsGpuRecorder) { EditorApplication.Exit(2); return; }
            single=one;
            walk=camera;
            folder=walk ? "Results/09":field ? "Results/08":"Results/07";
            Directory.CreateDirectory(folder);
            EditorSceneManager.OpenScene("Assets/01_CornellBox.unity");
            live=new LiveLighting(LiveLighting.Find(),field ? LiveLighting.FieldSize:LiveLighting.DefaultGrid,surface:field,walk:walk);
            if (walk) previous=new LiveLighting(LiveLighting.Find(),LiveLighting.FieldSize,walk:true);
            else if (field) previous=new LiveLighting(LiveLighting.Find());
            full=CustomSampler.Create(walk ? "Lab09.Forced":field ? "Lab08.Surface":"Lab07.Full",true);
            direct=CustomSampler.Create(walk ? "Lab09.Reuse":field ? "Lab08.Screen":"Lab07.Direct",true);
            a=full.GetRecorder();
            b=direct.GetRecorder();
            a.enabled=b.enabled=true;
            csv=new StringBuilder(single ? "update,pass,gpu_ms\n" :
                "update,frames,full_gpu_ms,direct_gpu_ms,full_cpu_ms,direct_cpu_ms\n");
            EditorApplication.update+=Update;
        }
        catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
    }

    static void Sample(bool gi)
    {
        var sampler=gi?full:direct;
        sampler.Begin();
        int frames=single ? 1 : Count;
        // Pair adjacent updates at the same pose for the 07/08 comparison.
        if (walk) (gi ? live:previous).RenderWalk(WalkCamera.Tour((tick & ~1)%360/360f),0,force:gi);
        else if (live.field) (gi ? live:previous).Render((tick & ~1)%360/360f);
        else for (int j=0;j<frames;j++)
            live.Render(((tick*frames+j)%360)/360f,gi ? LiveLighting.Pass.Full : LiveLighting.Pass.Direct);
        sampler.End();
    }

    static bool SingleFrame()
    {
        // GPU results arrive late. Identify each measurement by its sampler,
        // not by the CPU frame in which the counter is read.
        if (tick>=24)
        {
            if (a.gpuSampleBlockCount==1 && a.gpuElapsedNanoseconds>0 && fullCount<180)
            {
                csv.AppendLine(FormattableString.Invariant($"{tick},{(walk ? "Forced":live.field ? "Surface08":"Full")},{a.gpuElapsedNanoseconds/1e6:F6}"));
                fullCount++;
            }
            if (b.gpuSampleBlockCount==1 && b.gpuElapsedNanoseconds>0 && directCount<180)
            {
                csv.AppendLine(FormattableString.Invariant($"{tick},{(walk ? "Reuse":live.field ? "Screen07":"Direct")},{b.gpuElapsedNanoseconds/1e6:F6}"));
                directCount++;
            }
        }
        if (fullCount>=180 && directCount>=180)
        {
            if (walk && (previous.PaintCount!=1 || live.PaintCount!=live.ViewCount))
                throw new InvalidOperationException("Inconsistent walk timing paths.");
            File.WriteAllText(folder+"/gpu_single.csv",csv.ToString());
            Debug.Log($"Standalone GPU samples: {fullCount} / {directCount} in {tick} updates.");
            return true;
        }
        if (tick>=500) throw new InvalidOperationException("Missing GPU samples.");
        Sample((tick&1)==0);
        tick++;
        EditorApplication.QueuePlayerLoopUpdate();
        return false;
    }

    static void Update()
    {
        int status=0;
        try
        {
            if (tick%40==0) Debug.Log($"GPU recorder {tick}, {a.gpuSampleBlockCount} blocks, {a.gpuElapsedNanoseconds} ns.");
            if (single)
            {
                if (!SingleFrame()) return;
            }
            else if (tick>=24 && a.gpuSampleBlockCount==1 && b.gpuSampleBlockCount==1 &&
                a.gpuElapsedNanoseconds>0 && b.gpuElapsedNanoseconds>0)
            {
                double d=Count*1e6;
                csv.AppendLine(FormattableString.Invariant(
                    $"{tick},{Count},{a.gpuElapsedNanoseconds/d:F6},{b.gpuElapsedNanoseconds/d:F6},{a.elapsedNanoseconds/d:F6},{b.elapsedNanoseconds/d:F6}"));
                valid++;
            }
            if (!single && valid<100 && tick<180)
            {
                Sample((tick&1)==0);
                Sample((tick&1)!=0);
                tick++;
                EditorApplication.QueuePlayerLoopUpdate();
                return;
            }
            if (!single)
            {
                Debug.Log("Lab07 recorder valid pairs: "+valid);
                if (valid==100) File.WriteAllText("Results/07/gpu.csv",csv.ToString());
                else status=2;
            }
        }
        catch (Exception e) { Debug.LogException(e); status=1; }
        EditorApplication.update-=Update;
        live.Dispose();
        previous?.Dispose();
        a.enabled=b.enabled=false;
        EditorApplication.Exit(status);
    }
}
