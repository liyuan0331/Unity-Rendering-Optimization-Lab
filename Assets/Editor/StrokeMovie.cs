using System.IO;
using UnityEditor;
using UnityEditor.Media;
using UnityEngine;
using Object=UnityEngine.Object;
using Pen=StrokeStudy.Path;

public static partial class RegionExperiment
{
    // Match the exact camera on both sides. A point-sampled crop magnifies
    // finished pixels only, so changing the zoom cannot change line coverage.
    public static void ExportStroke()
    {
        const int half=SW,w=2*half,h=SH,rate=30;
        var t=StrokeSetup();
        var frame=CanvasStudy.Target(w,h,1,0);
        var side=CanvasStudy.Target(half,h,1,0);
        var draw=CanvasStudy.Target(half,h);
        var mat=new Material(Shader.Find("Hidden/LightLab/CanvasResolve"));
        var rgb=new Texture2D(w,h,TextureFormat.RGBA32,false,true);
        var track=new VideoTrackAttributes{width=w,height=h,frameRate=new MediaRational(rate),includeAlpha=false,bitRateMode=VideoBitrateMode.High};
        var zooms=new[]{new Vector4(.5f,.5f,1,0),new Vector4(.61f,.52f,4,0),
            new Vector4(.5f,.5f,6,0),new Vector4(386f/SW,.5f,48,0)};
        try
        {
            using var external=StressEncoder(w,h,rate,StrokeFolder);
            using var encoder=external==null?new MediaEncoder(StrokeFolder+"/Motion.mp4",track):null;
            using var input=external?.StandardInput.BaseStream;
            var bytes=external==null?null:new byte[w*h*4];
            for(int part=0;part<4;part++)
            {
                t.Select(part<2?3:part==2?2:0);
                var left=part==0?Pen.Raw:part==3?Pen.Area:Pen.Msaa;
                for(int f=0;f<120;f++)
                {
                    t.Pose(part==1?f+320:part==2?f+4:f);
                    for(int j=0;j<2;j++)
                    {
                        t.Render(draw,j==0?left:Pen.Brush);
                        mat.SetVector("_Lens",zooms[part]);mat.SetFloat("_Split",-1);mat.SetTexture("_Original",draw);
                        Graphics.Blit(draw,side,mat,1);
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
            Debug.Log("Lab123 movie 480 frames complete");
        }
        finally
        {
            RenderTexture.active=null;t.Release();
            foreach(var o in new Object[]{frame,side,draw,mat,rgb})Object.DestroyImmediate(o);
        }
    }
}
