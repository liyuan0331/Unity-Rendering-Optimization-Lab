using System;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Media;
using Object=UnityEngine.Object;
using LivePass=LiveLighting.Pass;
using Stage=LiveLighting.Stage;
using Stopwatch=System.Diagnostics.Stopwatch;

public static partial class RegionExperiment
{
    const string LiveOutput="Results/07";
    const int MovieFrames=360;
    static readonly int[] TestGrids={128,192,256,384};
    static void OpenLiveTest()
    {
        if (!Application.isBatchMode) throw new InvalidOperationException("Run the export in a batch editor.");
        EditorSceneManager.OpenScene(Scene);
        Directory.CreateDirectory(LiveOutput);
    }

    static void ReadFrame(LiveLighting live,Texture2D copy)
    {
        var old=RenderTexture.active;
        try
        {
            RenderTexture.active=live.frame;
            copy.ReadPixels(new Rect(0,0,Resolution,Resolution),0,0,false);
            copy.Apply(false,false);
        }
        finally { RenderTexture.active=old; }
    }

    public static void TimeLive()
    {
        OpenLiveTest();
        var study=LiveLighting.Find();
        const int frames=48, runs=21;
        var tests=new (LivePass pass,Stage stage)[] {
            (LivePass.Direct,Stage.Complete),(LivePass.Full,Stage.Complete),
            (LivePass.Full,Stage.Encode),(LivePass.Full,Stage.Shade),(LivePass.Full,Stage.Resolve)
        };
        var csv=new StringBuilder("grid,pass,stage,batch,frames,ms_per_frame\n");
        var summary=new StringBuilder("grid,pass,stage,median_ms,p95_batch_ms\n");
        Debug.Log($"Lab07 hardware {SystemInfo.graphicsDeviceName}, {SystemInfo.graphicsDeviceType}, Unity {Application.unityVersion}");
        var image=new Texture2D(Resolution,Resolution,TextureFormat.RGBA32,false,true);
        try
        {
            foreach (int side in TestGrids)
            using (var live=new LiveLighting(study,side))
            {
                var timer=new Stopwatch();
                var timings=Array.ConvertAll(tests,_=>new double[runs]);
                for (int i=0;i<96;i++) live.Render(i/96f);
                live.Synchronize(Stage.Complete);
                live.Render(.25f);
                ReadFrame(live,image);
                if (image.GetPixel(384,480).maxColorComponent<.05f)
                    throw new InvalidDataException("Empty lighting buffer.");
                File.WriteAllBytes($"{LiveOutput}/grid{side}.png",image.EncodeToPNG());
                // Interleave tests to distribute GPU clock and editor load changes.
                for (int batch=-2;batch<runs;batch++)
                for (int item=0;item<tests.Length;item++)
                {
                    int t=(item+batch+tests.Length)%tests.Length;
                    var (pass,stage)=tests[t];
                    // Seed inputs to isolated kernels, then drain any earlier work.
                    live.Render(0);
                    live.Synchronize(Stage.Complete);
                    timer.Restart();
                    for (int f=0; f<frames; f++) live.Render((f+batch*.04f)/frames,pass,stage);
                    live.Synchronize(stage);
                    timer.Stop();
                    if (batch<0) continue;
                    double ms=timings[t][batch]=timer.Elapsed.TotalMilliseconds/frames;
                    csv.AppendLine(FormattableString.Invariant($"{side},{pass},{stage},{batch},{frames},{ms:F6}"));
                }
                for (int t=0;t<tests.Length;t++)
                {
                    var ms=timings[t];
                    Array.Sort(ms);
                    var row=FormattableString.Invariant($"{side},{tests[t].pass},{tests[t].stage},{ms[runs/2]:F5},{ms[(int)Math.Ceiling(.95*runs)-1]:F5}");
                    summary.AppendLine(row);
                    Debug.Log("Lab07 benchmark "+row);
                }
            }
        }
        finally { Object.DestroyImmediate(image); }
        File.WriteAllText($"{LiveOutput}/benchmark.csv",summary.ToString());
        File.WriteAllText($"{LiveOutput}/batches.csv",csv.ToString());
        File.WriteAllText($"{LiveOutput}/device.txt",$"{SystemInfo.graphicsDeviceName}\n{SystemInfo.graphicsDeviceVersion}\n{SystemInfo.processorType}\nUnity {Application.unityVersion}\n");
    }

    public static void ExportLive()
    {
        OpenLiveTest();
        var copy=new Texture2D(Resolution,Resolution,TextureFormat.RGBA32,false,true);
        var track=new VideoTrackAttributes { width=Resolution,height=Resolution,frameRate=new MediaRational(60),
            includeAlpha=false,bitRateMode=VideoBitrateMode.High };
        var changes=new StringBuilder("from_frame,to_frame,back_wall_mean_abs_rgb_8bit,block_mean_abs_rgb_8bit\n");
        var previous=new Color32[Resolution*Resolution];
        var first=new Color32[previous.Length];
        try
        {
            using (var live=new LiveLighting(LiveLighting.Find()))
            using (var encoder=new MediaEncoder($"{LiveOutput}/Motion.mp4",track))
            {
                for (int i=0;i<=MovieFrames;i++)
                {
                    live.Render(i/(float)MovieFrames);
                    ReadFrame(live,copy);
                    var pixels=copy.GetRawTextureData<Color32>();
                    if (i==0) pixels.CopyTo(first);
                    else
                    {
                        double wall=Change(pixels,previous,220,462,328,88);
                        double block=Change(pixels,previous,247,165,104,219);
                        changes.AppendLine(FormattableString.Invariant(
                            $"{i-1},{i%MovieFrames},{wall:F5},{block:F5}"));
                    }
                    if (i==MovieFrames)
                    {
                        for (int k=0;k<first.Length;k++)
                            if (!first[k].Equals(pixels[k])) throw new InvalidDataException("Loop seam mismatch.");
                        break;
                    }
                    pixels.CopyTo(previous);
                    if (!encoder.AddFrame(copy)) throw new InvalidOperationException($"Failed at frame {i}.");
                    if (i%90==0) File.WriteAllBytes($"{LiveOutput}/frame{i:000}.png",copy.EncodeToPNG());
                }
                // Seek backwards across a large discontinuity. A stationary pose
                // must reproduce identically, regardless of preceding frames.
                live.Render(.75f);
                live.Render(0);
                ReadFrame(live,copy);
                var again=copy.GetRawTextureData<Color32>();
                for (int k=0;k<first.Length;k++)
                    if (!first[k].Equals(again[k])) throw new InvalidDataException("History affected output.");
            }
        }
        finally { Object.DestroyImmediate(copy); }
        File.WriteAllText($"{LiveOutput}/temporal.csv",changes.ToString());
        Debug.Log("Lab07 movie: 360 frames written. Loop closure and seek verified pixel for pixel.");
    }

    static double Change(Unity.Collections.NativeArray<Color32> image,Color32[] previous,int x,int y,int w,int h)
    {
        long total=0;
        for (int row=y;row<y+h;row++)
        for (int i=row*Resolution+x;i<row*Resolution+x+w;i++)
        {
            var a=image[i];
            var b=previous[i];
            total+=Math.Abs(a.r-b.r)+Math.Abs(a.g-b.g)+Math.Abs(a.b-b.b);
        }
        return (double)total/(w*h*3);
    }
}
