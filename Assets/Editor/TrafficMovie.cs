using System;
using System.IO;
using UnityEditor;
using UnityEditor.Media;
using UnityEngine;
using Object=UnityEngine.Object;
using Lens=TrafficStudy.Lens;

public static partial class RegionExperiment
{
    public static void ExportTraffic()
    {
        const int w=1440,h=900,rate=60,span=rate*6;
        var study=TrafficSetup();
        var cam=study.Eye;
        var rt=NativeTarget(cam,w,h,1);
        var copy=new Texture2D(w,h,TextureFormat.RGBA32,false,true);
        var track=new VideoTrackAttributes{width=w,height=h,frameRate=new MediaRational(rate),includeAlpha=false,bitRateMode=VideoBitrateMode.High};
        try
        {
            using var external=StressEncoder(w,h,rate,TrafficFolder);
            using var encoder=external==null ? new MediaEncoder($"{TrafficFolder}/Motion.mp4",track):null;
            using var input=external?.StandardInput.BaseStream;
            var bytes=external==null ? null:new byte[w*h*4];
            for(int shot=0;shot<4;shot++)
            {
                study.Select(shot<2?0:1);
                for(int f=0;f<span;f++)
                {
                    float t=f/(float)span;
                    float x=TrafficStudy.Position(t*.5f-.25f);
                    float panel=shot==2?.18f+t:TrafficStudy.LampStart;
                    var lens=shot==1 || shot==3?Lens.Street:Lens.Follow;
                    if(shot==1)x*=.48f;
                    if(shot==3)x=f/rate%2==0?-.183f:.183f;
                    study.RenderState(x,panel,lens,TrafficStudy.Pass.Local,shot!=3 || f/rate!=4,
                        shot==1 || shot==3);
                    cam.Render();
                    ReadEdge(rt,copy);
                    if(input!=null)
                    {
                        copy.GetRawTextureData<byte>().CopyTo(bytes);
                        input.Write(bytes,0,bytes.Length);
                    }
                    else if(!encoder.AddFrame(copy)) throw new InvalidDataException($"Encoder stopped at {shot} / {f}.");
                }
                Debug.Log($"113 test video shot {shot+1}, masks {study.City.Sky.Builds}.");
            }
            if(external!=null)
            {
                input.Close();
                if(!external.WaitForExit(60000) || external.ExitCode!=0)
                    throw new InvalidDataException("External video encoding failed.");
            }
            Debug.Log($"113 test video done {4*span} frames.");
        }
        finally
        {
            cam.targetTexture=null;study.Release();Object.DestroyImmediate(rt);Object.DestroyImmediate(copy);
        }
    }
}
