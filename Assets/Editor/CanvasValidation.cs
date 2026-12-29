using System;
using System.IO;
using System.Text;
using UnityEngine;
using Object=UnityEngine.Object;

public static partial class RegionExperiment
{
    // Match display RGB at 1x to an 8 by 8 box-filtered offline render.
    // The second sample in each pair moves the camera 1/1440 of a lap.
    public static void CheckCanvas()
    {
        const int w=1024,h=640,n=w*h;
        var active=RenderTexture.active;
        var t=CanvasSetup();
        var big=CanvasStudy.Target(8*w,8*h);
        var reference=CanvasStudy.Target(w,h,1,0);
        var windows=CanvasStudy.Target(w,h,4);
        var read=new Texture2D(w,h,TextureFormat.RGB24,false,true);
        var csv=new StringBuilder("subject,pair,step,path,mae_rgb,max_channel_over16,changed_vs_raw,temporal_mae\n");
        string[] paths={"Raw","Canvas","Msaa","MsaaWindows","Reference"};
        var images=new byte[paths.Length][];
        var first=new byte[paths.Length][];
        byte[] Capture(RenderTexture rt,int k,int view,bool save)
        {
            ReadEdge(rt,read);
            if(save && k!=3)
                File.WriteAllBytes($"{CanvasOut}/{CanvasNames[view]}_{paths[k]}.png",read.EncodeToPNG());
            return read.GetRawTextureData();
        }
        try
        {
            for(int view=0;view<CanvasNames.Length;view++)
            {
                t.Select(view);
                for(int pair=0;pair<8;pair++)
                for(int step=0;step<2;step++)
                {
                    bool save=pair==0 && step==0;
                    t.Pose(pair/8f+step/1440f);
                    for(int k=0;k<3;k++)images[k]=Capture(t.Frame(w,h,(CanvasStudy.Path)k),k,view,save);
                    t.Draw(windows,false,true);
                    images[3]=Capture(windows,3,view,save);
                    t.Draw(big,false);t.Reduce(big,reference,8);
                    images[4]=Capture(reference,4,view,save);
                    for(int k=0;k<4;k++)
                    {
                        long err=0,temporal=0;
                        int high=0,changed=0;
                        var a=images[k];var b=images[4];
                        for(int p=0;p<3*n;p+=3)
                        {
                            int peak=0;bool diff=false;
                            for(int j=p;j<p+3;j++)
                            {
                                int delta=a[j]-b[j],d=Math.Abs(delta);
                                err+=d;peak=Math.Max(peak,d);diff|=a[j]!=images[0][j];
                                if(step==1)temporal+=Math.Abs(delta-(first[k][j]-first[4][j]));
                            }
                            if(diff)changed++;
                            if(peak>16)high++;
                        }
                        double div=3.0*n;
                        string motion=step==0?"":FormattableString.Invariant($"{temporal/div:F7}");
                        csv.AppendLine(FormattableString.Invariant($"{CanvasNames[view]},{pair},{step},{paths[k]},{err/div:F7},{high},{changed},{motion}"));
                        if(k==1 && changed==0) throw new Exception("No canvas correction");
                    }
                    if(step==0)Array.Copy(images,first,images.Length);
                }
                Debug.Log($"Lab12 quality {CanvasNames[view]} complete");
            }
            File.WriteAllText(CanvasOut+"/quality.csv",csv.ToString());
        }
        finally
        {
            RenderTexture.active=active;
            t.Release();Object.DestroyImmediate(big);Object.DestroyImmediate(reference);
            Object.DestroyImmediate(windows);Object.DestroyImmediate(read);
        }
    }
}
