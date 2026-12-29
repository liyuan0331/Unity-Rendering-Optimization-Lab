using System;
using UnityEngine;

// A separate overlay keeps the static city visibility immutable. Only the
// street can receive this low vehicle's projection within the test bounds.
internal sealed class RoadShadow : IDisposable
{
    internal const int W=1152,H=192;
    internal const float Pixel=2f/W,Half=1f/6;
    internal readonly RenderTexture texture;
    internal RectInt Primary {get;private set;}
    internal RectInt Erased {get;private set;}
    internal int Work {get;private set;}
    internal int Updates {get;private set;}
    readonly ComputeShader shader;
    readonly int draw,clear;
    RectInt previous;
    Vector4 lastLamp;
    Vector2 lastCar;
    CityVisibility lastSky;
    int lastBuild;
    bool lastFull,lastOn,valid;
    internal RoadShadow(ComputeShader cs)
    {
        shader=cs;draw=cs.FindKernel("Draw");clear=cs.FindKernel("Clear");
        texture=new RenderTexture(W,H,0,RenderTextureFormat.RGHalf,RenderTextureReadWrite.Linear){
            name="11.3 car shadow",enableRandomWrite=true,filterMode=FilterMode.Bilinear,
            wrapMode=TextureWrapMode.Clamp,hideFlags=HideFlags.HideAndDontSave};
    }
    static int Size(RectInt a)=>a.width*a.height;
    static RectInt Bounds(Vector2 car,Vector4 panel,float z)
    {
        // Project a box containing chassis, tires, cabin and filter fringe
        // through all corners of the lamp. Include the contact patch.
        var half=new Vector2(.112f,.055f);
        var ray=car-new Vector2(panel.x,panel.y);
        var spread=half+new Vector2(panel.z,panel.w);
        const float k=.081f/(1.991f-.081f);
        var min=car-half+Vector2.Min(Vector2.zero,(ray-spread)*k);
        var max=car+half+Vector2.Max(Vector2.zero,(ray+spread)*k);
        int x0=Mathf.Clamp(Mathf.FloorToInt((min.x+1)/Pixel)-1,0,W);
        int x1=Mathf.Clamp(Mathf.CeilToInt((max.x+1)/Pixel)+1,0,W);
        int y0=Mathf.Clamp(Mathf.FloorToInt((min.y-z+Half)/Pixel)-1,0,H);
        int y1=Mathf.Clamp(Mathf.CeilToInt((max.y-z+Half)/Pixel)+1,0,H);
        return new RectInt(x0,y0,x1-x0,y1-y0);
    }
    static RectInt Union(RectInt a,RectInt b)
    {
        if(Size(a)==0)return b;
        var r=a;
        r.SetMinMax(Vector2Int.Min(a.min,b.min),Vector2Int.Max(a.max,b.max));
        return r;
    }
    void Dispatch(int kernel,RectInt r)
    {
        if(Size(r)==0)return;
        shader.SetVector("Area",new Vector4(r.x,r.y,r.width,r.height));
        shader.SetTexture(kernel,"Shadow",texture);
        shader.Dispatch(kernel,(r.width+7)/8,(r.height+7)/8,1);
    }
    internal void Paint(CityShadows city,Vector2 car,float center,bool full,bool on,bool force=false)
    {
        var sky=city.Sky;var lamp=city.Panel;
        Work=0;
        var whole=new RectInt(0,0,W,H);
        if(!texture.IsCreated())
        {
            if(!texture.Create())throw new InvalidOperationException("Road lighting allocation failed");
            Dispatch(clear,whole);valid=false;previous=default;
        }
        if(!force && valid && lastSky==sky && lastBuild==sky.Builds && lastOn==on &&
            (!on || lastFull==full && lastCar.Equals(car) && lastLamp.Equals(lamp)))return;
        Primary=Erased=default;
        if(!on)
        {
            Erased=previous;Dispatch(clear,Erased);previous=default;
        }
        else
        {
            var next=Bounds(car,lamp,center);
            var both=Union(previous,next);
            if(full)Primary=whole;
            else if(Size(both)<=Size(previous)+Size(next)) Primary=both;
            else{Erased=previous;Dispatch(clear,Erased);Primary=next;}
            shader.SetVector("Street",new Vector4(W,H,center-Half,Pixel));
            shader.SetVector("Car",new Vector4(car.x,car.y,0,0));
            shader.SetVector("Panel",lamp);
            shader.SetFloat("AtlasWidth",sky.light.width);
            shader.SetBuffer(draw,"Mask",sky.VisibilityBits);
            Dispatch(draw,Primary);
            previous=next;
        }
        Work=Size(Primary)+Size(Erased);
        valid=true;lastCar=car;lastLamp=lamp;lastSky=sky;lastBuild=sky.Builds;lastOn=on;lastFull=full;Updates++;
    }
    public void Dispose()=>CityField.Discard(texture);
}
