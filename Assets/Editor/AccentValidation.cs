using System;
using System.IO;
using System.Text;
using System.Linq;
using UnityEngine;
using Object=UnityEngine.Object;
using Method126=AccentStudy.Path;

public static partial class RegionExperiment
{
    // Same residual sign reversal as 12.2/12.4. Also report the centre
    // because a shrinking object otherwise contributes fewer pixels.
    sealed class AccentMeter
    {
        const int W=FlickerStudy.W,H=FlickerStudy.H;
        readonly short[] prev=new short[W*H*3],delta=new short[W*H*3];
        readonly short[] prevRaw=new short[W*H*3],deltaRaw=new short[W*H*3];
        struct Stats
        {
            public long l1,motion,detail,truth,bias;
            public int n,flips,raw;
            public void Write(StringBuilder csv,string name,Method126 path,int f,string region)
            {
                csv.AppendLine(FormattableString.Invariant($"{name},{path},{f},{region},{n},{flips},{raw},{l1/(3.0*n):F7},{motion/(3.0*n):F7},{detail},{truth},{bias/(3.0*n):F7}"));
            }
        }
        internal void Log(StringBuilder csv,string name,Method126 path,int f,byte[] rgb,byte[] reference,int start)
        {
            Stats all=default,centre=default;
            for(int y=0,k=0;y<H;y++)
            for(int x=0;x<W;x++,k+=3)
            {
                int err=0,motion=0,detail=0,truth=0,hit=0,bias=0,raw=0;
                for(int j=k;j<k+3;j++)
                {
                    int e=rgb[j]-reference[j],d=e-prev[j];
                    err+=Math.Abs(e);bias+=e;
                    if(f>start)motion+=Math.Abs(d);
                    if(f>start+1 && d*delta[j]<0 && Math.Abs(d)>=8 && Math.Abs(delta[j])>=8)hit=1;
                    int swing=rgb[j]-prevRaw[j];
                    if(f>start+1 && swing*deltaRaw[j]<0 && Math.Abs(swing)>=8 && Math.Abs(deltaRaw[j])>=8)raw=1;
                    prevRaw[j]=rgb[j];deltaRaw[j]=(short)swing;
                    prev[j]=(short)e;delta[j]=(short)d;
                }
                if(x>0 && y>0)
                {
                    int j=k+1;
                    detail=Math.Abs(rgb[j]-rgb[j-3])+Math.Abs(rgb[j]-rgb[j-W*3]);
                    truth=Math.Abs(reference[j]-reference[j-3])+Math.Abs(reference[j]-reference[j-W*3]);
                }
                all.n++;all.l1+=err;all.motion+=motion;all.flips+=hit;all.raw+=raw;all.detail+=detail;all.truth+=truth;all.bias+=bias;
                if(x>=W/2-64 && x<W/2+64 && y>=H/2-64 && y<H/2+64)
                {
                    centre.n++;centre.l1+=err;centre.motion+=motion;centre.flips+=hit;centre.raw+=raw;
                    centre.detail+=detail;centre.truth+=truth;centre.bias+=bias;
                }
            }
            if(all.truth==0 || all.detail==0)throw new InvalidDataException("Blank frame "+name);
            all.Write(csv,name,path,f,"All");
            centre.Write(csv,name,path,f,"Centre");
        }
    }


    public static void CheckAccents()=>MeasureAccents(false);
    public static void CrossAccents()=>MeasureAccents(true);
    static void MeasureAccents(bool cross)
    {
        const int w=FlickerStudy.W,h=FlickerStudy.H;
        int multiple=cross?2:1,scale=multiple*StrokeStudy.Scale(multiple*w,multiple*h);
        if(scale!=(cross?12:8))throw new NotSupportedException("Reference resolution unavailable");
        var t=AccentSetup();
        var img=new Texture2D(w,h,TextureFormat.RGB24,false,true);
        var a=CanvasStudy.Target(w,h);var b=CanvasStudy.Target(w,h,1,0);
        var large=cross?CanvasStudy.Target(2*w,2*h,1,0):null;
        var reduce=cross?t.GetComponent<DenseStudy>().Source:null;
        var csv=new StringBuilder("shot,path,frame,region,pixels,reverse8,raw8,mae,motion_mae,detail,reference_detail,rgb_bias\n");
        var truth=new byte[w*h*3];var current=new byte[w*h*3];var seek=new byte[w*h*3];
        var paths=new[]{Method126.Prior,Method126.Uniform,Method126.Accent};
        void Grab(Method126 path,byte[] data,string label=null)
        {
            if(cross && path==Method126.Reference)
            {
                t.Render(a,large,path);reduce.Reduce(large,b,2);
            }
            else t.Render(a,b,path);
            ReadEdge(b,img);img.GetRawTextureData<byte>().CopyTo(data);
            if(label!=null)File.WriteAllBytes($"{AccentFolder}/{label}_{path}.png",img.EncodeToPNG());
        }
        try
        {
            foreach(int s in cross?new[]{0,3}:new[]{0,1,2,3,4,5})
            {
                t.Select(s);
                string name=AccentStudy.Names[s];
                var meter=new[]{new AccentMeter(),new AccentMeter(),new AccentMeter()};
                int end=cross?60:s<2?180:s==4?151:120;
                var forward=new byte[91][];
                for(int f=0;f<end;f++)
                {
                    t.Pose(f);
                    string save=!cross && (f==60 || s<2 && (f==0 || f==45 || f==90) || s==4 && f==120)?name+"_"+f:null;
                    Grab(Method126.Reference,truth,save);
                    for(int i=0;i<paths.Length;i++)
                    {
                        Grab(paths[i],current,save);
                        meter[i].Log(csv,name,paths[i],f,current,truth,0);
                    }
                    if(f==10)Array.Copy(current,seek,current.Length);
                    if(s==1)
                    {
                        if(f>0 && f<90)forward[f]=(byte[])current.Clone();
                        if(f>90 && !forward[180-f].SequenceEqual(current))throw new InvalidDataException("Return mismatch "+f);
                    }
                    if(save!=null)Grab(Method126.Guide,current,save);
                }
                if(s==1)Debug.Log("Lab126 89 reverse camera pairs exact");
                t.Pose(10);Grab(Method126.Accent,current);
                if(!seek.SequenceEqual(current))throw new InvalidDataException("Seek mismatch "+name);
                Debug.Log($"Lab126 {name} {end} frames {scale}x{scale} seek OK, table bytes {t.Bytes}");
                File.WriteAllText($"{AccentFolder}/"+(cross?"cross.csv":"frames.csv"),csv.ToString());
            }
        }
        finally
        {
            RenderTexture.active=null;t.Release();Object.DestroyImmediate(a);Object.DestroyImmediate(b);
            if(large)Object.DestroyImmediate(large);
            Object.DestroyImmediate(img);
        }
    }
}
