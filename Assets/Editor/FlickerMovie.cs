using System;
using System.IO;
using UnityEditor;
using UnityEditor.Media;
using UnityEngine;
using Object=UnityEngine.Object;

public static partial class RegionExperiment
{
    // 4 seconds per shot. Hold the first switched frame of each cut
    // for twenty extra output frames; never blend the diagnostic images.
    public static void ExportProbe()
    {
        const int half=FlickerStudy.W,w=2*half,h=FlickerStudy.H,rate=30;
        var t=ProbeSetup();
        var frame=CanvasStudy.Target(w,h,1,0);
        var side=CanvasStudy.Target(half,h,1,0);
        var rgb=new Texture2D(w,h,TextureFormat.RGBA32,false,true);
        var track=new VideoTrackAttributes{width=w,height=h,frameRate=new MediaRational(rate),includeAlpha=false,bitRateMode=VideoBitrateMode.High};
        void Show(int col,int mode,float zoom=1)
        {
            t.Show(side,mode,new Vector4(.5f,.5f,zoom,0));
            Graphics.CopyTexture(side,0,0,0,0,half,h,frame,0,0,col*half,0);
        }
        try
        {
            using var external=StressEncoder(w,h,rate,ProbeFolder);
            using var encoder=external==null?new MediaEncoder($"{ProbeFolder}/Motion.mp4",track):null;
            using var input=external?.StandardInput.BaseStream;
            var bytes=external==null?null:new byte[w*h*4];
            for(int shot=0;shot<4;shot++)
            {
                t.Select(shot,1);
                for(int f=0;f<120;f++)
                {
                    if(shot<3)
                    {
                        t.Advance();
                        Show(0,0);Show(1,shot==2?1:2,shot==2?1:2);
                    }
                    else
                    {
                        int k=f%40;
                        if(k==0 || k==10 || k==31)
                        {
                            int i=(1+f/40)*30+(k==0?-1:k==10?0:1);
                            for(int j=0;j<2;j++)
                            {
                                t.Select(shot,1+j);t.Seek(i);Show(j,2);
                            }
                        }
                    }
                    ReadEdge(frame,rgb);
                    if(input!=null)
                    {
                        rgb.GetRawTextureData<byte>().CopyTo(bytes);
                        input.Write(bytes,0,bytes.Length);
                    }
                    else if(!encoder.AddFrame(rgb))throw new InvalidDataException("Failed to encode frame");
                }
                Debug.Log($"Lab121 movie shot {shot} complete");
            }
            if(external!=null)
            {
                input.Close();
                if(!external.WaitForExit(60000) || external.ExitCode!=0)
                    throw new InvalidDataException("Movie encoding failed");
            }
            Debug.Log("Lab121 movie complete 480 frames");
        }
        finally
        {
            RenderTexture.active=null;t.Release();
            Object.DestroyImmediate(frame);Object.DestroyImmediate(side);Object.DestroyImmediate(rgb);
        }
    }
}
