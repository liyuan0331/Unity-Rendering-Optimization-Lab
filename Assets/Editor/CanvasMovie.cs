using System;
using System.IO;
using UnityEngine;
using UnityEditor;
using UnityEditor.Media;
using Object=UnityEngine.Object;

public static partial class RegionExperiment
{
    // One camera pose, two renders. Crop equally, with no interpolation.
    public static void ExportCanvas()
    {
        const int half=832,w=half*2,h=640,rate=60,span=rate*4;
        var study=CanvasSetup();
        var rt=CanvasStudy.Target(w,h,1,0);
        var copy=new Texture2D(w,h,TextureFormat.RGBA32,false,true);
        var track=new VideoTrackAttributes{width=w,height=h,frameRate=new MediaRational(rate),includeAlpha=false,bitRateMode=VideoBitrateMode.High};
        try
        {
            using var external=StressEncoder(w,h,rate,CanvasOut);
            using var encoder=external==null ? new MediaEncoder($"{CanvasOut}/Motion.mp4",track):null;
            using var input=external?.StandardInput.BaseStream;
            var bytes=external==null ? null:new byte[w*h*4];
            for(int shot=0;shot<4;shot++)
            {
                study.Select(shot);
                for(int f=0;f<span;f++)
                {
                    float t=f/(float)(span-1);
                    float phase=(shot==0?.21f:shot==1?.075f:.057f)*Mathf.SmoothStep(-1,1,t);
                    study.Pose(phase);
                    for(int i=0;i<2;i++)
                    {
                        var frame=study.Frame(1024,h,(CanvasStudy.Path)i);
                        Graphics.CopyTexture(frame,0,0,(1024-half)/2,0,half,h,rt,0,0,i*half,0);
                    }
                    ReadEdge(rt,copy);
                    if(input!=null)
                    {
                        copy.GetRawTextureData<byte>().CopyTo(bytes);
                        input.Write(bytes,0,bytes.Length);
                    }
                    else if(!encoder.AddFrame(copy))throw new InvalidDataException("Failed to encode frame.");
                }
                Debug.Log($"Lab12 shot {shot} complete");
            }
            if(external!=null)
            {
                input.Close();
                if(!external.WaitForExit(60000) || external.ExitCode!=0)
                    throw new InvalidDataException("External video encoding failed.");
            }
            Debug.Log($"Lab12 video {4*span} frames");
        }
        finally
        {
            RenderTexture.active=null;study.Release();
            Object.DestroyImmediate(rt);Object.DestroyImmediate(copy);
        }
    }
}
