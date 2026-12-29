using System;
using System.IO;
using System.Text;
using System.Linq;
using UnityEngine;
using Object=UnityEngine.Object;
using Pen=StrokeStudy.Path;

public static partial class RegionExperiment
{
    // One cross section per column (or row for steep lines). Capture in the
    // same gamma-space target as the interactive display, before the loupe.
    const int SW=768,SH=432;
    static readonly string[] Tests123={"Slide","Slope","Turn","Bridge"};
    static void StrokeProfile(StringBuilder csv,StrokeStudy t,Pen mode,byte[] rgb)
    {
        float a=t.Index*.5f*Mathf.Deg2Rad;
        bool vertical=t.Shot==0 || (t.Shot==2 && Mathf.Abs(Mathf.Cos(a))<Mathf.Abs(Mathf.Sin(a)));
        double k=t.Shot==0?0:t.Shot==1?34.0/440:vertical?1/Math.Tan(a):Math.Tan(a);
        double offset=t.Shot==2?0:t.Index/32.0+(t.Shot==0?.5:0);
        int radius=t.Shot==1?248:94;
        double area=0,peak=0,error=0,worst=0,moment=0;
        int gaps=0,count=2*radius;
        for(int i=-radius;i<radius;i++)
        {
            double centre=(vertical?SW:SH)/2+offset+(i+.5)*k;
            double m=0,sum=0,m2=0,high=0;
            for(int j=(int)centre-4;j<=(int)centre+4;j++)
            {
                int x=vertical?j:SW/2+i,y=vertical?SH/2+i:j;
                double ink=(rgb[3*(x+SW*y)]-15)/240.0;
                double d=j+.5-centre;
                sum+=ink;m+=ink*d;m2+=ink*d*d;high=Math.Max(high,ink);
            }
            area+=sum/Math.Sqrt(1+k*k);peak+=high;
            if(sum<=0){gaps++;continue;}
            double e=Math.Abs(m/sum);
            error+=e;worst=Math.Max(worst,e);
            moment+=Math.Max(0,m2/sum-e*e);
        }
        int hits=count-gaps;
        double Mean(double sum)=>hits>0?sum/hits:double.NaN;
        csv.AppendLine(FormattableString.Invariant($"{Tests123[t.Shot]},{t.Width},{mode},{t.Index},{count},{gaps},{area/count:F7},{peak/count:F7},{Mean(error):F7},{worst:F7},{Mean(moment):F7}"));
        if(mode==Pen.Brush && (gaps!=0 || Math.Abs(area/count-t.Width)>.012 ||
            (t.Shot==0 && t.Width==.5f && worst>.025)))throw new InvalidDataException("Stroke profile "+t.Shot+" at "+t.Index);
    }

    // Only count pixels where the line would be visible without the foreground.
    // Probe well inside the near mast. Mixed pixels on its silhouette are excluded.
    static void StrokeCover(StringBuilder csv,StrokeStudy t,byte[] image,byte[] empty,byte[] lines)
    {
        Matrix4x4 vp=t.CameraMatrix(SW,SH);
        Vector2 Pixel(float x,float y)
        {
            var v=vp.MultiplyPoint(new Vector3(x,y,-280));
            return new Vector2((1+v.x)*SW*.5f,(1+(SystemInfo.graphicsUVStartsAtTop?-v.y:v.y))*SH*.5f);
        }
        Vector2 l=Pixel(105,-69),r=Pixel(121,66);
        int probes=0,changes=0;
        for(int y=Mathf.CeilToInt(l.y)+1;y<r.y-1;y++)
        for(int x=Mathf.CeilToInt(l.x)+1;x<r.x-2;x++)
        {
            int p=(y*SW+x)*3;
            if(lines[p+2]<=40)continue;
            probes++;
            if(image[p]!=empty[p] || image[p+1]!=empty[p+1] || image[p+2]!=empty[p+2])changes++;
        }
        csv.AppendLine($"{t.Index},{probes},{changes}");
        if(changes!=0 || probes==0)throw new InvalidDataException($"Occlusion {t.Index}: {changes}/{probes}");
    }

    public static void CheckStroke()
    {
        var t=StrokeSetup();
        var img=new Texture2D(SW,SH,TextureFormat.RGB24,false,true);
        var rt=CanvasStudy.Target(SW,SH);
        if(StrokeStudy.Scale(SW,SH)!=8)throw new NotSupportedException("8 x 8 reference unavailable");
        var csv=new StringBuilder("shot,width,path,frame,sections,gaps,mean_ink,mean_peak,mean_abs_center_error,max_center_error,mean_variance\n");
        var cover=new StringBuilder("frame,cable_hits_inside_mast,leaked_pixels\n");
        byte[] Read(){ReadEdge(rt,img);return img.GetRawTextureData();}
        byte[] Snap(Pen mode){t.Render(rt,mode);return Read();}
        try
        {
            for(int s=0;s<4;s++)
            {
                t.Select(s);t.Width=.5f;
                t.Pose(13);var check=Snap(Pen.Brush);
                if(s<3)
                {
                    foreach(float width in s==0?new[]{.25f,.5f,.75f,1f,1.5f,2f}:new[]{.25f,.5f,1f})
                    {
                        t.Width=width;
                        for(int f=0;f<(s==2?120:32);f++)
                        {
                            t.Pose(s==2?3*f:f);
                            for(int p=0;p<5;p++)
                            {
                                var mode=(Pen)p;
                                var rgb=Snap(mode);
                                StrokeProfile(csv,t,mode,rgb);
                                if(width==.5f && f==(s==0?8:s==2?18:13))
                                    File.WriteAllBytes($"{StrokeFolder}/{Tests123[s]}_{mode}.png",img.EncodeToPNG());
                            }
                        }
                    }
                }
                else
                {
                    for(int i=0;i<720;i+=6)
                    {
                        t.Pose(i);
                        t.Draw(rt,Pen.Brush,SW,SH,false);
                        var empty=Read();
                        t.Draw(rt,Pen.Brush,SW,SH,true,false);
                        var strokes=Read();
                        StrokeCover(cover,t,Snap(Pen.Brush),empty,strokes);
                    }
                    t.Pose(21);
                    for(int p=0;p<5;p++)
                    {
                        Snap((Pen)p);
                        File.WriteAllBytes($"{StrokeFolder}/Bridge_{(Pen)p}.png",img.EncodeToPNG());
                    }
                }
                t.Width=.5f;t.Pose(13);
                if(!check.SequenceEqual(Snap(Pen.Brush)))throw new InvalidDataException("Seek mismatch");
                Debug.Log($"Lab123 {Tests123[s]} passed including seek");
            }
            File.WriteAllText(StrokeFolder+"/profiles.csv",csv.ToString());
            File.WriteAllText(StrokeFolder+"/occlusion.csv",cover.ToString());
        }
        finally
        {
            RenderTexture.active=null;t.Release();
            Object.DestroyImmediate(rt);Object.DestroyImmediate(img);
        }
    }
}
