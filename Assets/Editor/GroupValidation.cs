using System;
using System.IO;
using System.Text;
using System.Linq;
using UnityEngine;
using Object=UnityEngine.Object;
using Method125=GroupStudy.Path;

public static partial class RegionExperiment
{
    // Same residual sign reversal as 12.2/12.4. Also report the centre
    // because a shrinking object otherwise contributes fewer pixels.
    sealed class GroupMeter
    {
        const int W=FlickerStudy.W,H=FlickerStudy.H;
        readonly short[] prev=new short[W*H*3],delta=new short[W*H*3];
        struct Stats
        {
            public long l1,motion,detail,truth,bias;
            public int n,flips;
            public void Write(StringBuilder csv,string name,Method125 path,int f,float pitch,string region)
            {
                csv.AppendLine(FormattableString.Invariant($"{name},{path},{f},{pitch:F5},{region},{n},{flips},{l1/(3.0*n):F7},{motion/(3.0*n):F7},{detail},{truth},{bias/(3.0*n):F7}"));
            }
        }
        internal void Log(StringBuilder csv,string name,Method125 path,int f,byte[] rgb,byte[] reference,float pitch,int start)
        {
            Stats all=default,centre=default;
            for(int y=0,k=0;y<H;y++)
            for(int x=0;x<W;x++,k+=3)
            {
                int err=0,motion=0,detail=0,truth=0,hit=0,bias=0;
                for(int j=k;j<k+3;j++)
                {
                    int e=rgb[j]-reference[j],d=e-prev[j];
                    err+=Math.Abs(e);bias+=e;
                    if(f>start)motion+=Math.Abs(d);
                    if(f>start+1 && d*delta[j]<0 && Math.Abs(d)>=8 && Math.Abs(delta[j])>=8)hit=1;
                    prev[j]=(short)e;delta[j]=(short)d;
                }
                if(x>0 && y>0)
                {
                    int j=k+1;
                    detail=Math.Abs(rgb[j]-rgb[j-3])+Math.Abs(rgb[j]-rgb[j-W*3]);
                    truth=Math.Abs(reference[j]-reference[j-3])+Math.Abs(reference[j]-reference[j-W*3]);
                }
                all.n++;all.l1+=err;all.motion+=motion;all.flips+=hit;all.detail+=detail;all.truth+=truth;all.bias+=bias;
                if(x>=W/2-64 && x<W/2+64 && y>=H/2-64 && y<H/2+64)
                {
                    centre.n++;centre.l1+=err;centre.motion+=motion;centre.flips+=hit;
                    centre.detail+=detail;centre.truth+=truth;centre.bias+=bias;
                }
            }
            if(all.truth==0 || all.detail==0)throw new InvalidDataException("Blank frame "+name);
            all.Write(csv,name,path,f,pitch,"All");
            centre.Write(csv,name,path,f,pitch,"Centre");
        }
    }

    public static void CheckGroups()=>MeasureGroups(false);
    public static void CrossGroups()=>MeasureGroups(true);
    static void MeasureGroups(bool cross)
    {
        const int w=FlickerStudy.W,h=FlickerStudy.H;
        int multiple=cross?2:1,scale=multiple*StrokeStudy.Scale(multiple*w,multiple*h);
        if(scale!=(cross?12:8))throw new NotSupportedException("Reference resolution unavailable");
        var t=GroupSetup();
        var img=new Texture2D(w,h,TextureFormat.RGB24,false,true);
        var a=CanvasStudy.Target(w,h);var b=CanvasStudy.Target(w,h,1,0);
        var large=cross?CanvasStudy.Target(2*w,2*h,1,0):null;
        var reduce=cross?t.GetComponent<DenseStudy>().Source:null;
        var csv=new StringBuilder("shot,path,frame,pitch_px,region,pixels,reverse8,mae,motion_mae,detail,reference_detail,rgb_bias\n");
        var truth=new byte[w*h*3];var current=new byte[w*h*3];var seek=new byte[w*h*3];var baseline=new byte[w*h*3];
        void Grab(Method125 path,byte[] data,string label=null)
        {
            if(cross && path==Method125.Reference)
            {
                t.Render(a,large,path);reduce.Reduce(large,b,2);
            }
            else t.Render(a,b,path);
            ReadEdge(b,img);img.GetRawTextureData<byte>().CopyTo(data);
            if(label!=null)File.WriteAllBytes($"{GroupFolder}/{label}_{path}.png",img.EncodeToPNG());
        }
        try
        {
            if(!cross)CheckCuts(t);
            for(int s=0;s<(cross?3:6);s++)
            {
                t.Select(s);
                string name=GroupStudy.Names[s];
                var before=new GroupMeter();var after=new GroupMeter();
                int start=cross?100:0,end=cross?150:s<3?151:120;
                for(int f=start;f<end;f++)
                {
                    t.Pose(f);
                    string save=!cross && (s<3?(f==0 || f==75 || f==120 || f==150):f==60)?name+"_"+f:null;
                    float pitch=t.Pitch(h);
                    Grab(Method125.Reference,truth,save);
                    Grab(Method125.Dense,current,save);
                    before.Log(csv,name,Method125.Dense,f,current,truth,pitch,start);
                    bool same=t.Fence && !t.UsePlane(h);
                    if(same)Array.Copy(current,baseline,current.Length);
                    Grab(Method125.Grouped,current,save);
                    if(same && !baseline.SequenceEqual(current))throw new InvalidDataException("Near draw changed "+name);
                    after.Log(csv,name,Method125.Grouped,f,current,truth,pitch,start);
                    if(f==start+10)Array.Copy(current,seek,current.Length);
                    if(save!=null)Grab(Method125.Scale,current,save);
                }
                t.Pose(start+10);Grab(Method125.Grouped,current);
                if(!seek.SequenceEqual(current))throw new InvalidDataException("Seek mismatch "+name);
                Debug.Log($"Lab125 {name} {end-start} frames {scale}x{scale} seek OK, table bytes {t.Bytes}");
                File.WriteAllText($"{GroupFolder}/"+(cross?"cross.csv":"frames.csv"),csv.ToString());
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
