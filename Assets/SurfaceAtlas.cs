using System;
using UnityEngine;
using Object=UnityEngine.Object;

#if UNITY_EDITOR
[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("Assembly-CSharp-Editor")]
#endif

// The live experiments share one implementation of the neural surface passes.
// Only the editor comparison path allocates a screen-space compute output.
internal sealed class SurfaceAtlas : IDisposable
{
    internal const int Side=80;
    readonly ComputeShader shader;
    readonly int encode,shade;
    readonly ComputeBuffer network,anchors,starts,shadow;
    internal readonly ComputeBuffer records;
    internal readonly RenderTexture grid;

    internal SurfaceAtlas(BoxStudy source,int side,bool field,bool walk,TextAsset region,TextAsset weights)
    {
        shader=source.shader;
        encode=shader.FindKernel(field ? "SurfaceEncode":"LiveEncode");
        shade=shader.FindKernel(walk ? "WalkShade":field ? "SurfaceShade":"LiveShade");
        if (!region || region.bytes.Length!=11472*4) throw new InvalidOperationException("Invalid region model.");
        var flat=new float[11472];
        var packed=new float[11472];
        Buffer.BlockCopy(region.bytes,0,flat,0,region.bytes.Length);
        int start=0;
        void Transpose(int inputs,int outputs)
        {
            for (int i=0;i<=inputs;i++)
                for (int j=0;j<outputs;j++)
                    packed[start+i*outputs+j]=flat[start+j*(inputs+1)+i];
            start+=(inputs+1)*outputs;
        }
        Transpose(32,64);
        Transpose(64,64);
        Transpose(64,64);
        Transpose(64,16);
        var points=MakeAnchors(source.surfaces[5].transform,field,walk);
        try
        {
            if (field) shadow=LoadShadow(weights);
            network=new ComputeBuffer(packed.Length,4);
            network.SetData(packed);
            records=new ComputeBuffer(points.Length/2*19,12);
            anchors=new ComputeBuffer(points.Length,16);
            anchors.SetData(points);
            uint[] offsets=walk ? new uint[]{0,24,40,56,72,88,96,104,152,160,168,177}
                : new uint[]{0,24,40,56,72,88,96,104,(uint)points.Length/2};
            starts=new ComputeBuffer(offsets.Length,4);
            starts.SetData(offsets);
            grid=Texture(side,RenderTextureFormat.ARGBHalf,field,walk ? 3:2);
        }
        catch { Dispose(); throw; }
    }

    internal static ComputeBuffer LoadShadow(TextAsset weights)
    {
        if (!weights || weights.bytes.Length!=1620*4) throw new InvalidOperationException("Missing 08 model.");
        var flat=new float[1620];
        var rows=new Vector4[405];
        Buffer.BlockCopy(weights.bytes,0,flat,0,weights.bytes.Length);
        for(int i=0;i<rows.Length;i++) rows[i]=new Vector4(flat[4*i],flat[4*i+1],flat[4*i+2],flat[4*i+3]);
        var result=new ComputeBuffer(rows.Length,16);
        try { result.SetData(rows); return result; }
        catch { result.Dispose(); throw; }
    }

    internal static RenderTexture Texture(int size,RenderTextureFormat format,bool atlas=false,int rows=2)
    {
        var rt=new RenderTexture(atlas ? size*4:size,atlas ? size*rows:size,0,format,RenderTextureReadWrite.Linear)
            {enableRandomWrite=true,hideFlags=HideFlags.HideAndDontSave,wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear};
        if (!rt.Create()) { Object.DestroyImmediate(rt); throw new InvalidOperationException("Lighting texture allocation failed."); }
        return rt;
    }

    static Vector4[] MakeAnchors(Transform cube,bool field,bool walk)
    {
        var data=new Vector4[(walk ? 177:field ? 152:128)*2];
        int pos=0;
        void Add(Vector3 p,Vector3 n,int id,bool track=false)
        {
            data[pos++]=new Vector4(p.x,p.y,p.z,track ? 1:0);
            data[pos++]=new Vector4(n.x,n.y,n.z,id);
        }
        // 16 floor centers outside the block plus eight that follow the contact patch.
        float[] axis={-.81f,-.27f,.27f,.81f};
        foreach (float x in axis) foreach (float z in axis)
            Add(new Vector3(x,0,x<0 && z==.27f ? -.12f:z),Vector3.up,0);
        for (int i=0;i<8;i++)
        {
            float a=i*Mathf.PI/4;
            Add(.21f*new Vector3(Mathf.Cos(a),0,Mathf.Sin(a)),Vector3.up,0,true);
        }
        foreach (float x in axis) foreach (float z in axis) Add(new Vector3(x,2,z),Vector3.down,1);
        foreach (float x in axis) foreach (float y in axis) Add(new Vector3(x,1+y,1),Vector3.back,2);
        foreach (float z in axis) foreach (float y in axis) Add(new Vector3(-1,1+y,z),Vector3.right,3);
        foreach (float z in axis) foreach (float y in axis) Add(new Vector3(1,1+y,z),Vector3.left,4);
        foreach (float y in axis) for (int j=-1;j<=1;j+=2)
            Add(cube.TransformPoint(new Vector3(j*.3f,y*.5f,-.5f)),-cube.forward,5);
        foreach (float y in axis) for (int j=-1;j<=1;j+=2)
            Add(cube.TransformPoint(new Vector3(-.5f,y*.5f,j*.3f)),-cube.right,5);
        // 07 samples the visible cap. 08 covers the whole sphere in object space.
        for (int i=0;i<(field ? 48:24);i++)
        {
            float z=1-(i+.5f)*(field ? 2f:.88f)/(field ? 48:24), r=Mathf.Sqrt(1-z*z), a=i*2.39996323f;
            Add(Vector3.zero,new Vector3(Mathf.Cos(a)*r,Mathf.Sin(a)*r,z),6);
        }
        if (walk)
        {
            foreach (float y in axis) for (int j=-1;j<=1;j+=2)
                Add(cube.TransformPoint(new Vector3(.5f,y*.5f,j*.3f)),cube.right,5);
            foreach (float y in axis) for (int j=-1;j<=1;j+=2)
                Add(cube.TransformPoint(new Vector3(j*.3f,y*.5f,.5f)),cube.forward,5);
            for (int i=-1;i<=1;i++) for (int j=-1;j<=1;j++)
                Add(cube.TransformPoint(new Vector3(i*.36f,.5f,j*.36f)),cube.up,5);
        }
        if (pos!=data.Length) throw new InvalidOperationException("Incorrect center count.");
        return data;
    }

    internal void Encode()
    {
        shader.SetBuffer(encode,"Anchors",anchors);
        shader.SetBuffer(encode,"Model",network);
        shader.SetBuffer(encode,"RegionData",records);
        if (shadow!=null) shader.SetBuffer(encode,"ShadowWeights",shadow);
        shader.Dispatch(encode,anchors.count/2,1,1);
    }

    internal void Shade()
    {
        shader.SetBuffer(shade,"Records",records);
        shader.SetBuffer(shade,"FaceStart",starts);
        shader.SetTexture(shade,"GridOut",grid);
        if (shadow!=null) shader.SetBuffer(shade,"ShadowWeights",shadow);
        shader.Dispatch(shade,grid.width/8,grid.height/8,1);
    }

    public void Dispose()
    {
        network?.Dispose();
        shadow?.Dispose();
        records?.Dispose();
        anchors?.Dispose();
        starts?.Dispose();
        if (!grid) return;
        if (Application.isPlaying) Object.Destroy(grid);
        else Object.DestroyImmediate(grid);
    }
}
