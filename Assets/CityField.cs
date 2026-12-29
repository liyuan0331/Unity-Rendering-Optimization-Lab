using System;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

// 11. One top view and one chart per facade. Charts 0..3 are the room
// floor and three walls. Each city has its own persistent geometry map.
internal sealed class CityField : IDisposable
{
    internal readonly int nx,nz,count,streetRows;
    internal readonly Mesh mesh;
    internal readonly ComputeBuffer facets;
    internal readonly RenderTexture height,light;
    internal readonly Vector4 layout;
    internal int Draws {get;private set;}
    internal int Updates {get;private set;}
    Vector4 lastPanel;
    float lastPower=float.NaN;

    internal CityField(int nx,int nz,int seed,int streetRows=0)
    {
        this.nx=nx;this.nz=nz;this.streetRows=streetRows;
        mesh=StressGeometry.CityMesh(nx,nz,seed,out var data,streetRows);
        count=data.Length/3;
        facets=new ComputeBuffer(Math.Max(3,data.Length),16);
        if(data.Length!=0) facets.SetData(data);
        const int side=72;
        int w=nx>10 ? 3:6,h=nx>10 ? 5:9;
        int cols=4*side/w;
        int rows=(count+cols-1)/cols;
        int pixels=side+(rows*h+7)/8*8;
        layout=new Vector4(4*side,pixels,w,h);
        height=Texture("11 roof",512,512,RenderTextureFormat.RFloat,false);
        light=Texture("11 direct",4*side,pixels,RenderTextureFormat.RGHalf,true);
    }
    static RenderTexture Texture(string name,int width,int height,RenderTextureFormat format,bool write)
    {
        var rt=new RenderTexture(width,height,0,format,RenderTextureReadWrite.Linear)
            {name=name,enableRandomWrite=write,filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp,
            hideFlags=HideFlags.HideAndDontSave};
        if(!rt.Create()) throw new InvalidOperationException(name+" allocation failed.");
        return rt;
    }
    internal void Project(Material roof)
    {
        using(var cmd=new CommandBuffer {name="11 ceiling view"})
        {
            cmd.SetRenderTarget(height);
            cmd.ClearRenderTarget(false,true,Color.clear);
            cmd.DrawMesh(mesh,Matrix4x4.identity,roof,0,0);
            Graphics.ExecuteCommandBuffer(cmd);
        }
        Draws++;
        lastPower=float.NaN;
    }
    internal void Bind(ComputeShader cs,int kernel,Vector4 panel,float power,bool useRoof=true)
    {
        cs.SetVector("Panel",panel);
        cs.SetFloat("Power",power);
        cs.SetInt("FaceCount",count);
        cs.SetVector("Layout",layout);
        cs.SetBuffer(kernel,"Facets",facets);
        if(useRoof) cs.SetTexture(kernel,"Roof",height);
    }
    internal void EnsureHeight(Material roof)
    {
        if(Draws==0 || !height.IsCreated())
        {
            if(!height.IsCreated() && !height.Create()) throw new InvalidOperationException("Lost roof texture");
            Project(roof);
        }
    }
    internal void Paint(ComputeShader cs,int kernel,ComputeBuffer weights,Material roof,Vector4 panel,float power)
    {
        EnsureHeight(roof);
        if(light.IsCreated() && panel.Equals(lastPanel) && power==lastPower) return;
        if(!light.IsCreated() && !light.Create()) throw new InvalidOperationException("Lost lighting texture");
        Bind(cs,kernel,panel,power);
        cs.SetBuffer(kernel,"Params",weights);
        cs.SetTexture(kernel,"Lighting",light);
        cs.Dispatch(kernel,light.width/8,light.height/8,1);
        lastPanel=panel;lastPower=power;Updates++;
    }
    public void Dispose()
    {
        facets.Dispose();
        Discard(height);Discard(light);Discard(mesh);
    }
    internal static void Discard(Object item)
    {
        if(!item) return;
        if(Application.isPlaying) Object.Destroy(item);else Object.DestroyImmediate(item);
    }
}
