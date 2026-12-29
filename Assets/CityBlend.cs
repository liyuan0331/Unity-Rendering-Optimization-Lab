using System;
using UnityEngine;

// A 3x3 quadratic B-spline in lamp position, with a spare row and column
// for incremental lookahead. No dependency on past camera or displayed RGB.
internal sealed class CityBlend : IDisposable
{
    const float Step=.12f;
    readonly CityField field;
    readonly ComputeShader blend;
    readonly int update,seed,resolve,w,h;
    int rawUpdate=-1,rawSeed;
    bool lastRaw;
    readonly RenderTexture cache;
    readonly Vector2Int[] keys=new Vector2Int[16];
    readonly Vector2Int[] pending=new Vector2Int[9];
    readonly bool[] ready=new bool[16];
    internal readonly RenderTexture light;
    internal int Samples {get;private set;}
    internal int Updates {get;private set;}
    int projection=-1;
    float power;
    Vector4 last;
    internal CityBlend(CityField f,ComputeShader shader)
    {
        field=f;blend=shader;
        update=blend.FindKernel("Update");seed=blend.FindKernel("Seed");resolve=blend.FindKernel("Resolve");
        w=f.light.width;h=f.light.height;
        cache=Target(4,"11.1 grid");light=Target(1,"11.1 direct");
    }
    RenderTexture Target(int scale,string name)
    {
        var t=new RenderTexture(w*scale,h*scale,0,scale==4?RenderTextureFormat.RFloat:RenderTextureFormat.RHalf,RenderTextureReadWrite.Linear){
            name=name,enableRandomWrite=true,filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp,
            hideFlags=HideFlags.HideAndDontSave};
        if(!t.Create()) throw new InvalidOperationException(name+" allocation failed");
        return t;
    }

    static Vector4 Weights(float d)
    {
        // d in [-.5,.5). The outgoing sample and its slope go to zero
        // before the next row/column enters.
        return new Vector4(.5f*(.5f-d)*(.5f-d),.75f-d*d,.5f*(.5f+d)*(.5f+d),0);
    }
    static int Slot(int x,int y)=>(x&3)+4*(y&3);
    bool Ready(int x,int y)
    {
        int i=Slot(x,y);
        return ready[i] && keys[i].x==x && keys[i].y==y;
    }
    internal void Paint(ComputeBuffer weights,Material roof,Vector4 panel,float intensity,bool raw=false)
    {
        bool clear=raw!=lastRaw || field.Draws!=projection || !field.height.IsCreated() || !cache.IsCreated() ||
                   panel.z!=last.z || panel.w!=last.w || intensity!=power;
        if(!clear && last.Equals(panel) && light.IsCreated()) return;
        if(raw && rawUpdate<0){rawUpdate=blend.FindKernel("RawUpdate");rawSeed=blend.FindKernel("RawSeed");}
        lastRaw=raw;
        if(clear) Array.Clear(ready,0,ready.Length);
        if(!cache.IsCreated() && !cache.Create() || !light.IsCreated() && !light.Create())
            throw new InvalidOperationException("Lost 11.1 target");
        field.EnsureHeight(roof);
        int before=Samples;
        float u=panel.x/Step,v=panel.y/Step;
        int cx=Mathf.FloorToInt(u+.5f),cy=Mathf.FloorToInt(v+.5f);
        void Fill(int x,int y)
        {
            if(Ready(x,y))return;
            pending[Samples-before]=new Vector2Int(x,y);
            int i=Slot(x,y);
            ready[i]=true;keys[i]=new Vector2Int(x,y);Samples++;
        }
        for(int y=cy-1;y<=cy+1;y++)
        for(int x=cx-1;x<=cx+1;x++) Fill(x,y);

        // Fetch at most one optional node in the direction of travel.
        // On a teleport the required 3x3 is always complete before display.
        if(Samples==before)
        {
            float dx=panel.x-last.x,dy=panel.y-last.y;
            int sx=dx<0?-1:1, sy=dy<0?-1:1;
            float tx=dx==0 ? float.PositiveInfinity:(.5f-sx*(u-cx))/Mathf.Abs(dx);
            float ty=dy==0 ? float.PositiveInfinity:(.5f-sy*(v-cy))/Mathf.Abs(dy);
            for(int i=0;i<2 && Samples==before;i++)
            {
                bool horizontal=(tx<=ty)==(i==0);
                if(horizontal ? dx==0:dy==0)continue;
                for(int j=-1;j<=1 && Samples==before;j++)
                    Fill(cx+(horizontal?2*sx:j),cy+(horizontal?j:2*sy));
            }
            if(dx!=0 && dy!=0 && Samples==before)Fill(cx+2*sx,cy+2*sy);
        }
        blend.SetVector("Grid",new Vector4(w,h,cx-1,cy-1));
        blend.SetVector("WeightsX",Weights(u-cx));blend.SetVector("WeightsY",Weights(v-cy));
        int count=Samples-before;
        for(int i=0;i<Math.Max(1,count);i++)
        {
            bool storeOnly=i+1<count;
            int k=count==0?resolve:storeOnly?(raw?rawSeed:seed):(raw?rawUpdate:update);
            if(count>0)
            {
                var node=pending[i];
                var sample=new Vector4(node.x*Step,node.y*Step,panel.z,panel.w);
                field.Bind(blend,k,sample,intensity);
                if(!raw)blend.SetBuffer(k,"Params",weights);
                blend.SetVector("Node",new Vector4(node.x,node.y,0,0));
            }
            blend.SetTexture(k,"Cache",cache);
            if(!storeOnly)blend.SetTexture(k,"Smooth",light);
            blend.Dispatch(k,w/8,h/8,1);
        }
        projection=field.Draws;last=panel;power=intensity;Updates++;
    }
    public void Dispose()
    {
        CityField.Discard(cache);CityField.Discard(light);
    }
}
