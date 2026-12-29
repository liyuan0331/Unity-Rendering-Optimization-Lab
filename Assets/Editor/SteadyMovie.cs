using System;
using System.IO;
using UnityEditor;
using UnityEditor.Media;
using UnityEngine;
using Object=UnityEngine.Object;

public static partial class RegionExperiment
{
    // Identical pose on the two sides. Enlarge finished pixels with point
    // sampling rather than rendering the close-ups at a higher resolution.
    public static void ExportSteady()
    {
        const int half=FlickerStudy.W,w=2*half,h=FlickerStudy.H,rate=30;
        var t=SteadySetup();
        var frame=CanvasStudy.Target(w,h,1,0);
        var side=CanvasStudy.Target(half,h,1,0);
        var rgb=new Texture2D(w,h,TextureFormat.RGBA32,false,true);
        var track=new VideoTrackAttributes{width=w,height=h,frameRate=new MediaRational(rate),includeAlpha=false,bitRateMode=VideoBitrateMode.High};
        var zooms=new[]{new Vector4(.5f,.5f,1,0),new Vector4(160f/768,1-78f/480,4,0),
            new Vector4(410f/768,1-348f/480,4,0),new Vector4(.5f,.5f,3,0)};
        try
        {
            using var external=StressEncoder(w,h,rate,SteadyFolder);
            using var encoder=external==null?new MediaEncoder($"{SteadyFolder}/Motion.mp4",track):null;
            using var input=external?.StandardInput.BaseStream;
            var bytes=external==null?null:new byte[w*h*4];
            for(int part=0;part<zooms.Length;part++)
            {
                t.Select(part==3?1:0);
                for(int f=0;f<120;f++)
                {
                    t.Pose(f);
                    for(int j=0;j<2;j++)
                    {
                        t.Choose(j==0?SteadyStudy.Path.Canvas:SteadyStudy.Path.Steady);
                        var rt=t.Frame(half,h);
                        var mat=t.Source.Brush;
                        mat.SetVector("_Lens",zooms[part]);mat.SetFloat("_Split",-1);mat.SetTexture("_Original",rt);
                        Graphics.Blit(rt,side,mat,1);
                        Graphics.CopyTexture(side,0,0,0,0,half,h,frame,0,0,j*half,0);
                    }
                    ReadEdge(frame,rgb);
                    if(input!=null)
                    {
                        rgb.GetRawTextureData<byte>().CopyTo(bytes);
                        input.Write(bytes,0,bytes.Length);
                    }
                    else if(!encoder.AddFrame(rgb))throw new InvalidDataException("Failed to encode frame");
                }
            }
            if(external!=null)
            {
                input.Close();
                if(!external.WaitForExit(60000) || external.ExitCode!=0)
                    throw new InvalidDataException("Movie encoding failed");
            }
            Debug.Log("Lab122 movie 480 frames complete");
        }
        finally
        {
            RenderTexture.active=null;t.Release();
            foreach(var o in new Object[]{frame,side,rgb})Object.DestroyImmediate(o);
        }
    }
}
