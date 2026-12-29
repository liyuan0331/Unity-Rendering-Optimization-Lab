using System;
using System.IO;
using System.Text;
using UnityEngine;
using Object=UnityEngine.Object;
using Lane=SteadyStudy.Path;

public static partial class RegionExperiment
{
    // Match the two steps and same-channel reversal threshold of 12.1.
    // These arrays exist only during the offline check.
    sealed class SteadyMeter
    {
        const int W=FlickerStudy.W,H=FlickerStudy.H,N=W*H;
        readonly short[] previous=new short[N*3],earlier=new short[N*3];
        internal readonly byte[] count=new byte[N];
        internal void Log(StringBuilder csv,string name,Lane path,byte[] image,byte[] reference,int f)
        {
            long sum=0,motion=0,detail=0,truthDetail=0;
            int spikes=0,high=0,worst=0;
            for(int i=0,k=0;i<image.Length;i+=3,k++)
            {
                int flip=0,peak=0;
                for(int j=i;j<i+3;j++)
                {
                    int e=image[j]-reference[j];
                    peak=Math.Max(peak,Math.Abs(e));
                    sum+=Math.Abs(e);
                    int d=e-previous[j];previous[j]=(short)e;
                    if(f>0)motion+=Math.Abs(d);
                    if(f>1 && d*earlier[j]<0)
                        flip=Math.Max(flip,Math.Min(Math.Abs(d),Math.Abs(earlier[j])));
                    earlier[j]=(short)d;
                }
                if(peak>16)worst++;
                if(flip>=8){spikes++;count[k]++;}
                if(flip>=16)high++;
                if(k>=W && k%W!=0)
                {
                    detail+=Math.Abs(image[i+1]-image[i-2])+Math.Abs(image[i+1]-image[i+1-3*W]);
                    truthDetail+=Math.Abs(reference[i+1]-reference[i-2])+Math.Abs(reference[i+1]-reference[i+1-3*W]);
                }
            }
            if(truthDetail==0 || detail==0)throw new InvalidDataException("Blank frame");
            csv.AppendLine(FormattableString.Invariant($"{name},{path},{f},{N},{spikes},{high},{sum/(3.0*N):F7},{motion/(3.0*N):F7},{worst},{detail},{truthDetail}"));
        }
    }
    static void SteadyHeat(SteadyMeter meter,byte[] mid,string name,Texture2D img)
    {
        var rgb=(byte[])mid.Clone();
        for(int i=0;i<meter.count.Length;i++)
        {
            int k=i*3,hits=meter.count[i];
            if(hits==0){for(int j=k;j<k+3;j++)rgb[j]=(byte)(mid[j]*.32f);continue;}
            float t=Mathf.Min(1,hits/12f);
            rgb[k]=255;rgb[k+1]=(byte)(180-125*t);rgb[k+2]=(byte)(38+69*t);
        }
        img.LoadRawTextureData(rgb);img.Apply(false,false);
        File.WriteAllBytes($"{SteadyFolder}/{name}_Heat.png",img.EncodeToPNG());
    }
    public static void CheckSteady()=>SteadySequence(8);
    public static void CrossSteady()=>SteadySequence(12);
    static void SteadySequence(int factor)
    {
        const int w=FlickerStudy.W,h=FlickerStudy.H;
        bool full=factor==8;
        var t=SteadySetup();
        var img=new Texture2D(w,h,TextureFormat.RGB24,false,true);
        var big=CanvasStudy.Target(w*factor,h*factor);
        var dst=CanvasStudy.Target(w,h,1,0);
        var csv=new StringBuilder("shot,path,frame,pixels,reverse8,reverse16,mae,motion_mae,over16,detail,reference_detail\n");
        var paths=full?new[]{Lane.Canvas,Lane.Steady,Lane.Front,Lane.Road,Lane.Half}:new[]{Lane.Canvas,Lane.Steady};
        byte[] Capture(RenderTexture rt,string name=null)
        {
            ReadEdge(rt,img);
            if(name!=null)File.WriteAllBytes($"{SteadyFolder}/{name}.png",img.EncodeToPNG());
            return img.GetRawTextureData();
        }
        try
        {
            for(int s=0;s<(full?4:2);s++)
            {
                var meters=new SteadyMeter[paths.Length];
                for(int j=0;j<paths.Length;j++)meters[j]=new SteadyMeter();
                string name=SteadyStudy.Names[s];
                t.Select(s);
                byte[] mid=null,check=null;
                for(int f=0;f<120;f++)
                {
                    t.Pose(f);
                    t.Reference(big,dst,factor);
                    bool save=full && f==60;
                    var truth=Capture(dst,save?name+"_Reference":null);
                    if(f==60)mid=truth;
                    for(int j=0;j<paths.Length;j++)
                    {
                        t.Choose(paths[j]);
                        byte[] rgb=Capture(t.Frame(w,h),save && j<2?name+"_"+paths[j]:null);
                        meters[j].Log(csv,name,paths[j],rgb,truth,f);
                        if(f==60 && j==1)check=rgb;
                    }
                }
                t.Pose(60);t.Choose(Lane.Steady);
                if(!System.Linq.Enumerable.SequenceEqual(Capture(t.Frame(w,h)),check))
                    throw new Exception($"Seek mismatch {name}");
                if(full)for(int j=0;j<2;j++)SteadyHeat(meters[j],mid,name+"_"+paths[j],img);
                Debug.Log($"Lab122 verified {name} {factor}x{factor} incl. seek");
            }
            File.WriteAllText(SteadyFolder+(full?"/frames.csv":"/cross.csv"),csv.ToString());
        }
        finally
        {
            RenderTexture.active=null;t.Release();
            foreach(var o in new Object[]{img,big,dst})Object.DestroyImmediate(o);
        }
    }
}
