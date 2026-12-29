using System.IO;
using UnityEditor;
using UnityEditor.Media;
using UnityEngine;
using Object=UnityEngine.Object;
using Pen=GroupStudy.Path;

public static partial class RegionExperiment
{
    // Match the exact camera on both sides. A point-sampled crop magnifies
    // finished pixels only, so changing the zoom cannot change line coverage.
    public static void ExportGroups()
    {
        const int half=FlickerStudy.W,w=2*half,h=FlickerStudy.H,rate=30;
        var t=GroupSetup();
        var frame=CanvasStudy.Target(w,h,1,0);
        var side=CanvasStudy.Target(half,h,1,0);
        var src=CanvasStudy.Target(half,h);
        var draw=CanvasStudy.Target(half,h,1,0);
        var mat=new Material(Shader.Find("Hidden/LightLab/CanvasResolve"));
        var rgb=new Texture2D(w,h,TextureFormat.RGBA32,false,true);
        var track=new VideoTrackAttributes{width=w,height=h,frameRate=new MediaRational(rate),includeAlpha=false,bitRateMode=VideoBitrateMode.High};
        var shots=new[]{0,0,1,2,2,3,4,5};
        var zooms=new[]{1f,3,2,1,3,4,3,1};
        try
        {
            using var external=StressEncoder(w,h,rate,GroupFolder);
            using var encoder=external==null?new MediaEncoder(GroupFolder+"/Motion.mp4",track):null;
            using var input=external?.StandardInput.BaseStream;
            var bytes=external==null?null:new byte[w*h*4];
            for(int part=0;part<shots.Length;part++)
            {
                t.Select(shots[part]);
                var left=part==0 || part==3?Pen.Scale:Pen.Dense;
                int count=part<5?150:90;
                for(int f=0;f<count;f++)
                {
                    t.Pose(part==4?f+74:f);
                    for(int j=0;j<2;j++)
                    {
                        t.Render(src,draw,j==0?left:Pen.Grouped);
                        mat.SetVector("_Lens",new Vector4(.5f,.5f,zooms[part],0));mat.SetFloat("_Split",-1);mat.SetTexture("_Original",draw);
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
            Debug.Log("Lab125 movie 1020 frames complete");
        }
        finally
        {
            RenderTexture.active=null;t.Release();
            foreach(var o in new Object[]{frame,side,src,draw,mat,rgb})Object.DestroyImmediate(o);
        }
    }
}
