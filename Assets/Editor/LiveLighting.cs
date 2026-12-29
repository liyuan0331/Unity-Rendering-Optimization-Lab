using System;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;

// 07-09. The live path never reads a pixel or coefficient back to the CPU.
// The benchmark and movie exporter perform their own explicit synchronization.
internal sealed partial class LiveLighting : IDisposable
{
    internal const int Size=768, DefaultGrid=192, FieldSize=SurfaceAtlas.Side;
    internal const float Period=6;
    internal enum Pass { Direct, Full, Indirect, Linear }
    internal enum Stage { Complete, Encode, Shade, Resolve }
    readonly BoxStudy study;
    readonly ComputeShader shader;
    readonly int resolve;
    readonly SurfaceAtlas atlas;
    RenderTexture grid => atlas.grid;
    internal readonly RenderTexture frame;
    readonly Vector4 lamp,ball;
    internal readonly int side;
    internal readonly bool field;

    internal static BoxStudy Find()
    {
        var study=Object.FindObjectOfType<BoxStudy>();
        if (!study || study.gameObject.scene.path!="Assets/01_CornellBox.unity" || !SystemInfo.supportsComputeShaders)
            throw new InvalidOperationException("Open 01_CornellBox with compute shader support.");
        return study;
    }

    internal LiveLighting(BoxStudy source,int gridSize=DefaultGrid,bool linear=false,bool surface=false,bool walk=false)
    {
        if (gridSize<8 || gridSize%8!=0) throw new ArgumentOutOfRangeException(nameof(gridSize));
        study=source;
        side=gridSize;
        shader=study.shader;
        field=surface || walk;
        walking=walk;
        resolve=shader.FindKernel(walk ? "WalkView":field ? "SurfaceView":"LiveResolve");
        var size=study.lamp.lossyScale;
        lamp=new Vector4(0,0,size.x*.5f,size.z*.5f);
        var sphere=study.surfaces[6].transform;
        ball=new Vector4(0,sphere.position.y,0,sphere.lossyScale.x*.5f);
        string path=walk ? "Assets/Editor/WalkModel.bytes":"Assets/Editor/RegionModel.bytes";
        var asset=AssetDatabase.LoadAssetAtPath<TextAsset>(path);
        atlas=new SurfaceAtlas(study,side,field,walk,asset,field ? ShadowModel():null);
        try { frame=SurfaceAtlas.Texture(Size,linear ? RenderTextureFormat.ARGBHalf : RenderTextureFormat.ARGB32); }
        catch { Dispose(); throw; }
    }

    static TextAsset ShadowModel() => AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Editor/SurfaceModel.bytes");
    internal static ComputeBuffer LoadShadow() => SurfaceAtlas.LoadShadow(ShadowModel());
    internal static void Pose(float phase,out Vector2 light,out Vector2 sphere)
        => WalkCamera.Pose(phase,out light,out sphere);

    internal void Render(float phase,Pass pass=Pass.Full,Stage stage=Stage.Complete)
        => Dispatch(phase,pass,stage,null);

    void Dispatch(float phase,Pass pass,Stage stage,WalkCamera? camera)
    {
        Pose(phase,out var l,out var s);
        var rect=lamp;
        rect.x=l.x; rect.y=l.y;
        var center=ball;
        center.x=s.x; center.z=s.y;
        study.PreparePointExperiment();
        if (camera.HasValue) camera.Value.Bind(shader);
        shader.SetVector("Lamp",rect);
        shader.SetVector("Sphere",center);
        shader.SetInt("Width",Size);
        shader.SetInt("Height",Size);
        shader.SetInt("Mode",(int)pass);
        shader.SetInt("GridSize",side);
        if (pass!=Pass.Direct && (stage==Stage.Complete || stage==Stage.Encode))
        {
            atlas.Encode();
            if (walking) EncodeCount++;
        }
        if (stage==Stage.Complete || stage==Stage.Shade)
        {
            atlas.Shade();
            if (walking) PaintCount++;
        }
        if (stage==Stage.Complete || stage==Stage.Resolve)
        {
            shader.SetTexture(resolve,"GridIn",grid);
            shader.SetTexture(resolve,"LiveFrame",frame);
            int tile=field ? 16:8;
            shader.Dispatch(resolve,Size/tile,Size/tile,1);
            if (walking) ViewCount++;
        }
    }

    internal void Synchronize(Stage stage)
    {
        // Benchmark only. Pay the small readback cost once per batch.
        var request=stage==Stage.Encode ? UnityEngine.Rendering.AsyncGPUReadback.Request(atlas.records,12,0) :
            UnityEngine.Rendering.AsyncGPUReadback.Request(stage==Stage.Shade ? grid : frame,0,0,1,0,1,0,1);
        request.WaitForCompletion();
        if (request.hasError) throw new InvalidOperationException("GPU synchronization failed.");
    }

    public void Dispose()
    {
        atlas.Dispose();
        if (frame) Object.DestroyImmediate(frame);
    }
}
