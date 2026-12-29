using System;
using UnityEngine;

// 11.2. The ceiling stays at y=2. Direct light depends only on the current
// lamp and the visibility mask. Never feed last frame's RGB into the result.
internal sealed class CityVisibility : IDisposable
{
    readonly ComputeShader shader;
    readonly CityField field;
    readonly ComputeBuffer mask;
    internal ComputeBuffer VisibilityBits=>mask;
    readonly int trace,shade,inspect;
    internal readonly RenderTexture light,preview;
    internal int Builds {get;private set;}
    internal int Updates {get;private set;}
    float lastPower;
    Vector4 lastPanel;

    internal CityVisibility(CityField f,ComputeShader cs)
    {
        field=f;shader=cs;
        trace=cs.FindKernel(f.streetRows>0?"StreetTrace":"Trace");shade=cs.FindKernel("Shade");inspect=cs.FindKernel("Inspect");
        light=Create(f.light.width,f.light.height,FilterMode.Bilinear);
        preview=Create(16,16,FilterMode.Point,RenderTextureFormat.ARGB32);
        mask=new ComputeBuffer(light.width*light.height*8,4);
    }
    static RenderTexture Create(int w,int h,FilterMode filter,RenderTextureFormat format=RenderTextureFormat.RHalf)
    {
        var t=new RenderTexture(w,h,0,format,RenderTextureReadWrite.Linear){
            name="11.2 visibility",enableRandomWrite=true,filterMode=filter,wrapMode=TextureWrapMode.Clamp,
            hideFlags=HideFlags.HideAndDontSave};
        if(!t.Create())throw new InvalidOperationException("11.2 allocation failed.");
        return t;
    }
    internal void Rebuild()
    {
        field.Bind(shader,trace,Vector4.zero,0,false);
        shader.SetInts("Blocks",Math.Max(1,field.nx),Math.Max(1,field.nz+field.streetRows));
        if(field.streetRows>0)shader.SetInts("RoadGap",field.nz/2,field.streetRows);
        shader.SetBuffer(trace,"OutputMask",mask);
        shader.Dispatch(trace,light.width,light.height/8,1);
        Builds++;
        lastPower=float.NaN;
        UpdatePreview();
    }
    void UpdatePreview()
    {
        if(!preview.IsCreated() && !preview.Create())throw new InvalidOperationException("11.2 preview unavailable.");
        shader.SetVector("Layout",field.layout);
        shader.SetBuffer(inspect,"Mask",mask);
        shader.SetTexture(inspect,"ViewMask",preview);
        shader.Dispatch(inspect,1,1,1);
    }
    internal void Paint(Vector4 panel,float power)
    {
        if(Builds==0 || !light.IsCreated()) Rebuild();
        if(!preview.IsCreated())UpdatePreview();
        if(lastPower==power && lastPanel.Equals(panel))return;
        if(!light.IsCreated() && !light.Create())throw new InvalidOperationException("11.2 lighting target lost.");
        field.Bind(shader,shade,panel,power,false);
        shader.SetBuffer(shade,"Mask",mask);
        shader.SetTexture(shade,"Direct",light);
        shader.Dispatch(shade,light.width/8,light.height/8,1);
        lastPanel=panel;lastPower=power;Updates++;
    }
    internal void DrawMap(Vector4 panel)
    {
        if(Builds==0)return;
        const float side=192;
        GUI.Box(new Rect(12,56,side+20,side+70),"红墙采样点看到的天花板");
        var area=new Rect(22,86,side,side);
        GUI.DrawTexture(area,preview);
        float cx=area.center.x+panel.x*side*.5f;
        float cy=area.center.y+panel.y*side*(SystemInfo.graphicsUVStartsAtTop?.5f:-.5f);
        float w=panel.z*side,h=panel.w*side,x=cx-w*.5f,y=cy-h*.5f;
        var old=GUI.color;
        GUI.color=new Color(1,.77f,.18f);
        void Line(float a,float b,float c,float d)=>GUI.DrawTexture(new Rect(a,b,c,d),Texture2D.whiteTexture);
        Line(x,y,w,2);Line(x,y+h-2,w,2);Line(x,y,2,h);Line(x+w-2,y,2,h);
        GUI.color=old;
        GUI.Label(new Rect(22,area.yMax+4,side,24),"青色可见    暗色遮挡    黄框灯板");
    }
    public void Dispose()
    {
        mask.Dispose();
        CityField.Discard(light);CityField.Discard(preview);
    }
}
