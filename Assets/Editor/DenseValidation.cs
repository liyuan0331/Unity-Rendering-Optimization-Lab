using System;
using System.IO;
using System.Text;
using System.Linq;
using UnityEngine;
using Object=UnityEngine.Object;
using Path124=DenseStudy.Path;

public static partial class RegionExperiment
{
    // Match 12.2: subtract the per-frame 8x8 image before looking for a
    // change of sign. The wheel mask moves, histories stay in screen space.
    sealed class DenseMeter
    {
        const int W=FlickerStudy.W,H=FlickerStudy.H;
        readonly short[] prev=new short[W*H*3],delta=new short[W*H*3];
        struct Totals
        {
            public long l1,motion,detail,truth;
            public int n,flips;
            public void Write(StringBuilder csv,string name,Path124 path,int f)
            {
                csv.AppendLine(FormattableString.Invariant($"{name},{path},{f},{n},{flips},{l1/(3.0*n):F7},{motion/(3.0*n):F7},{detail},{truth}"));
            }
        }
        internal void Log(StringBuilder csv,string name,Path124 path,int f,byte[] rgb,byte[] reference,Vector2 hub)
        {
            Totals all=default,wheel=default;
            bool taxi=name=="Taxi";
            int cx=Mathf.FloorToInt(hub.x*W),cy=Mathf.FloorToInt(hub.y*H);
            for(int y=0,k=0;y<H;y++)
            for(int x=0;x<W;x++,k+=3)
            {
                int err=0,motion=0,detail=0,truth=0,hit=0;
                for(int j=k;j<k+3;j++)
                {
                    int e=rgb[j]-reference[j],d=e-prev[j];
                    err+=Math.Abs(e);
                    if(f>0)motion+=Math.Abs(d);
                    if(f>1 && d*delta[j]<0 && Math.Abs(d)>=8 && Math.Abs(delta[j])>=8)hit=1;
                    prev[j]=(short)e;delta[j]=(short)d;
                }
                if(x>0 && y>0)
                {
                    int j=k+1;
                    detail=Math.Abs(rgb[j]-rgb[j-3])+Math.Abs(rgb[j]-rgb[j-W*3]);
                    truth=Math.Abs(reference[j]-reference[j-3])+Math.Abs(reference[j]-reference[j-W*3]);
                }
                all.n++;all.l1+=err;all.motion+=motion;all.flips+=hit;all.detail+=detail;all.truth+=truth;
                if(taxi && Math.Abs(y-cy)<=13 && Math.Abs(x-cx)<=13)
                {
                    wheel.n++;wheel.l1+=err;wheel.motion+=motion;wheel.flips+=hit;
                    wheel.detail+=detail;wheel.truth+=truth;
                }
            }
            if(all.truth==0 || all.detail==0)throw new InvalidDataException("Blank frame "+name);
            all.Write(csv,name,path,f);
            if(taxi)wheel.Write(csv,"Wheel",path,f);
        }
    }
    public static void CheckDense()=>MeasureDense(0,7,120,"frames");
    static void MeasureDense(int first,int end,int count,string output)
    {
        const int w=FlickerStudy.W,h=FlickerStudy.H;
        if(StrokeStudy.Scale(w,h)!=8)throw new NotSupportedException("8x reference unavailable");
        var t=DenseSetup();
        var img=new Texture2D(w,h,TextureFormat.RGB24,false,true);
        var a=CanvasStudy.Target(w,h);var b=CanvasStudy.Target(w,h,1,0);
        var csv=new StringBuilder("shot,path,frame,pixels,reverse8,mae,motion_mae,detail,reference_detail\n");
        var modes=new[]{Path124.Before,Path124.Brush,Path124.Msaa,Path124.Solo};
        var truth=new byte[w*h*3];var current=new byte[w*h*3];var seek=new byte[w*h*3];
        void Grab(Path124 path,byte[] data,string label=null)
        {
            t.Render(a,b,path);ReadEdge(b,img);img.GetRawTextureData<byte>().CopyTo(data);
            if(label!=null)File.WriteAllBytes($"{DenseFolder}/{label}_{path}.png",img.EncodeToPNG());
        }
        try
        {
            for(int s=first;s<end;s++)
            {
                DenseShot(t,s);
                string name=DenseStudy.Names[s];
                var meters=new DenseMeter[t.IsFence?4:3];
                for(int j=0;j<meters.Length;j++)meters[j]=new DenseMeter();
                for(int f=0;f<count;f++)
                {
                    t.Pose(f);
                    string save=f==count/2?name:null;
                    Grab(Path124.Reference,truth,save);
                    var hub=s==0?t.Wheel():Vector2.zero;
                    for(int j=0;j<meters.Length;j++)
                    {
                        Grab(modes[j],current,save);
                        meters[j].Log(csv,name,modes[j],f,current,truth,hub);
                        if(save!=null && j==1)Array.Copy(current,seek,current.Length);
                    }
                }
                t.Pose(count/2);Grab(Path124.Brush,current);
                if(!seek.SequenceEqual(current))throw new InvalidDataException("Seek mismatch "+name);
                Debug.Log($"Lab124 {name} {count} frames and seek OK");
                File.WriteAllText($"{DenseFolder}/{output}.csv",csv.ToString());
            }
        }
        finally
        {
            RenderTexture.active=null;t.Release();Object.DestroyImmediate(a);Object.DestroyImmediate(b);Object.DestroyImmediate(img);
        }
    }
}
