using System;
using System.IO;
using UnityEditor;
using UnityEditor.Media;
using UnityEngine;
using Object=UnityEngine.Object;
using CityView=CityShadows.View;

public static partial class RegionExperiment
{
    // Six seconds of the original camera, six with a moving emitter, and
    // two identical tours through the 100 and 1000 building layouts.
    public static void ExportCity()
    {
        const int w=1440,h=1080,rate=60,span=rate*6;
        var city=CitySetup();
        var cam=city.Game.Eye;
        var rt=NativeTarget(cam,w,h,1);
        var copy=new Texture2D(w,h,TextureFormat.RGBA32,false,true);
        var track=new VideoTrackAttributes{width=w,height=h,frameRate=new MediaRational(rate),includeAlpha=false,bitRateMode=VideoBitrateMode.High};
        try
        {
            using var external=StressEncoder(w,h,rate,CityOutput);
            using var encoder=external==null ? new MediaEncoder($"{CityOutput}/Motion.mp4",track):null;
            using var input=external?.StandardInput.BaseStream;
            var bytes=external==null ? null:new byte[w*h*4];
            for(int shot=0;shot<4;shot++)
            {
                city.Select(shot==3 ? 2:1);
                for(int f=0;f<span;f++)
                {
                    float t=f/(float)span;
                    CityView mode=shot>0 || f>=270 ? CityView.Neural:f<60 ? CityView.Legacy:CityView.Split;
                    if(city.Mode!=mode || mode==CityView.Split)
                        city.Display(mode,Mathf.SmoothStep(1,0,(f-60)/210f));
                    var eye=shot<2 ? CityShadows.Shot:StressStudy.Path(t);
                    float phase=CityShadows.ShotPhase+(shot==0 ? 0:t);
                    city.Pose(eye,phase);
                    city.Paint();
                    cam.Render();
                    ReadEdge(rt,copy);
                    if(input!=null)
                    {
                        copy.GetRawTextureData<byte>().CopyTo(bytes);
                        input.Write(bytes,0,bytes.Length);
                    }
                    else if(!encoder.AddFrame(copy)) throw new InvalidDataException($"Encoder stopped at {shot} / {f}.");
                }
                Debug.Log($"Lab11 film shot {shot+1}, top views {city.Field.Draws}.");
            }
            if(external!=null)
            {
                input.Close();
                if(!external.WaitForExit(60000) || external.ExitCode!=0)
                    throw new InvalidDataException("External video encoding failed.");
            }
            Debug.Log($"Lab11 movie done {4*span} frames.");
        }
        finally
        {
            cam.targetTexture=null;city.Release();Object.DestroyImmediate(rt);Object.DestroyImmediate(copy);
        }
    }
}
