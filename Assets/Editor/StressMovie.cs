using System;
using System.IO;
using UnityEditor;
using UnityEditor.Media;
using UnityEngine;
using Object=UnityEngine.Object;

public static partial class RegionExperiment
{
    // The Unity preset compresses fine wires heavily. For a higher bitrate
    // pass an explicit local ffmpeg.exe path with -stressEncoder in batch mode.
    static System.Diagnostics.Process StressEncoder(int width,int height,int rate,string output=StressOutput)
    {
        var args=Environment.GetCommandLineArgs();
        int i=Array.IndexOf(args,"-stressEncoder");
        if(i<0) return null;
        if(i+1>=args.Length || !Path.IsPathRooted(args[i+1]) || !File.Exists(args[i+1]) ||
            !Path.GetFileName(args[i+1]).Equals("ffmpeg.exe",StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Expected an absolute local ffmpeg.exe path.");
        var info=new System.Diagnostics.ProcessStartInfo(args[i+1],
            $"-v error -nostdin -f rawvideo -pix_fmt rgba -s {width}x{height} -framerate {rate} -i pipe:0 "+
            "-vf vflip,scale=out_color_matrix=bt709 -colorspace bt709 -color_trc bt709 -color_primaries bt709 "+
            "-an -c:v libx264 -preset veryfast -crf 15 -maxrate 58M -bufsize 65M -pix_fmt yuv420p "+
            $"-movflags +faststart -y {output}/Motion.mp4")
            {UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true};
        return System.Diagnostics.Process.Start(info);
    }

    // One 3-second pass per fixture followed by a matched wire crop.
    public static void ExportStress()
    {
        const int w=1280,h=720,rate=60,span=rate*3;
        var game=StressSetup(out var test,out var edges);
        var cam=game.Eye;
        var src=NativeTarget(cam,w,h,1);
        var large=NativeTarget(cam,8*w,8*h,1);
        var dst=new RenderTexture(w,h,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Linear){enableRandomWrite=true};
        var copy=new Texture2D(w,h,TextureFormat.RGBA32,false,true);
        var shader=AssetDatabase.LoadAssetAtPath<ComputeShader>("Assets/Editor/StressTruth.compute");
        var track=new VideoTrackAttributes{width=w,height=h,frameRate=new MediaRational(rate),includeAlpha=false,bitRateMode=VideoBitrateMode.High};
        try
        {
            if(!dst.Create() || large.width!=8*w || large.height!=8*h) throw new InvalidOperationException("Bad render target.");
            int compare=shader.FindKernel("Compare");
            shader.SetTexture(compare,"SingleFrame",src);
            shader.SetTexture(compare,"LargeFrame",large);
            shader.SetTexture(compare,"Preview",dst);
            using var external=StressEncoder(w,h,rate);
            using var encoder=external==null ? new MediaEncoder($"{StressOutput}/Motion.mp4",track):null;
            using var input=external?.StandardInput.BaseStream;
            var bytes=external==null ? null:new byte[w*h*4];
            for(int shot=0;shot<Trials.Length+2;shot++)
            {
                bool closeup=shot>=Trials.Length;
                test.Select(closeup ? StressStudy.Case.Wire:Trials[shot]);
                int speed=shot==Trials.Length+1 ? 4:1;
                for(int f=0;f<span;f++)
                {
                    float t=f/(float)rate;
                    game.SetPose(StressStudy.Path(t*speed/StressStudy.Period),0);
                    game.Paint();
                    cam.targetTexture=src;
                    cam.Render();
                    if(!closeup)
                    {
                        edges.Detect(src);
                        float split=Mathf.SmoothStep(1,.31f,(t-.5f)/1.9f);
                        edges.Inspect(src,dst,t<=.5f ? EdgeStudy.View.Raw:EdgeStudy.View.Split,split);
                    }
                    else
                    {
                        cam.targetTexture=large;
                        cam.Render();
                        shader.Dispatch(compare,w/8,h/8,1);
                    }
                    ReadEdge(dst,copy);
                    if(closeup && speed==1 && f==30)
                        File.WriteAllBytes($"{StressOutput}/WirePair.png",copy.EncodeToPNG());
                    if(input!=null)
                    {
                        copy.GetRawTextureData<byte>().CopyTo(bytes);
                        input.Write(bytes,0,bytes.Length);
                    }
                    else if(!encoder.AddFrame(copy)) throw new InvalidDataException($"Encoder stopped at {shot} / {f}.");
                }
                Debug.Log($"Stress movie shot {shot+1} {test.Current} at {speed}x.");
            }
            if(external!=null)
            {
                input.Close();
                if(!external.WaitForExit(60000) || external.ExitCode!=0)
                    throw new InvalidDataException("External video encoding failed.");
            }
            Debug.Log($"Stress movie complete. {(Trials.Length+2)*span} frames.");
        }
        finally
        {
            cam.targetTexture=null;
            edges.Release(); test.Release(); game.Release();
            Object.DestroyImmediate(src); Object.DestroyImmediate(large);
            Object.DestroyImmediate(dst); Object.DestroyImmediate(copy);
        }
    }
}
