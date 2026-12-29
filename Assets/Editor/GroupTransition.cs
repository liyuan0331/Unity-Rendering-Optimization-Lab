using System;
using System.IO;
using System.Text;
using UnityEngine;
using Object=UnityEngine.Object;

public static partial class RegionExperiment
{
    // At the cut, render both representations with the very same pose.
    // Motion and changes in visibility cannot contaminate the difference.
    static void CheckCuts(GroupStudy t)
    {
        var csv=new StringBuilder("shot,density,width,height,frame,pitch_px,mae,mixed_over8,max_difference\n");
        foreach(int w in new[]{768,1920})
        {
            int h=w==768?480:1080;
            var img=new Texture2D(w,h,TextureFormat.RGB24,false,true);
            var a=CanvasStudy.Target(w,h);var b=CanvasStudy.Target(w,h,1,0);
            try
            {
                foreach(bool high in new[]{true,false})
                for(int s=0;s<2;s++)
                {
                    t.Select(s,high);
                    t.Pose(t.Period-1);
                    bool last=t.UsePlane(h);
                    for(int f=0;f<t.Period;f++)
                    {
                        t.Pose(f);
                        bool use=t.UsePlane(h);
                        if(use==last)continue;
                        last=use;
                        t.Render(a,b,GroupStudy.Path.Dense);ReadEdge(b,img);var strips=img.GetRawTextureData();
                        t.Render(a,b,GroupStudy.Path.Grouped,true);ReadEdge(b,img);var plane=img.GetRawTextureData();
                        long sum=0;int n=0,peak=0;
                        for(int k=0;k<plane.Length;k+=3)
                        {
                            int err=0;
                            for(int j=k;j<k+3;j++)
                            {
                                int d=Math.Abs(plane[j]-strips[j]);
                                err=Math.Max(err,d);sum+=d;
                            }
                            if(err>8)n++;
                            peak=Math.Max(peak,err);
                        }
                        csv.AppendLine(FormattableString.Invariant($"{GroupStudy.Names[s]},{(high?4:1)},{w},{h},{f},{t.Pitch(h):F5},{sum/(double)plane.Length:F7},{n},{peak}"));
                    }
                }
            }
            finally
            {
                RenderTexture.active=null;Object.DestroyImmediate(a);Object.DestroyImmediate(b);Object.DestroyImmediate(img);
            }
        }
        File.WriteAllText(GroupFolder+"/cuts.csv",csv.ToString());
        Debug.Log("Lab125 same-camera transition comparison complete");
    }
}
