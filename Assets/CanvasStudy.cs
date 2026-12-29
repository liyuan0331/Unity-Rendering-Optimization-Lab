using System;
using UnityEngine;

// 12.0. The presentation camera draws no geometry. The original, disabled
// study camera is rendered explicitly so each path controls its own MSAA.
[RequireComponent(typeof(Camera)),DisallowMultipleComponent]
public sealed class CanvasStudy : MonoBehaviour
{
    [SerializeField] TrafficStudy traffic;
    [SerializeField] Shader resolve;
    internal enum Path { Raw, Canvas, Msaa, Reference, Split, MsaaWindows }
    internal Camera Eye {get; private set;}
    internal int Subject {get; private set;}=-1;
    internal Material Brush {get; private set;}
    internal const int Room=1;
    static readonly string[] Subjects={"F1 出租车","F2 球与方块","F3 楼窗","F4 千栋全景"};
    static readonly string[] Methods={"1 原图","2 画布","3 MSAA 4×","4 静帧参考","5 左右","6 MSAA + 窗"};
    NativeLighting game;
    BoxStudy box;
    RenderTexture single,multi,canvas,large,reference;
    Path mode=Path.Canvas;
    int width,height,scale;
    bool animate,hidden,dirty;
    float phase;

    void OnEnable()
    {
        if(Application.isPlaying)Initialize();
    }
    internal void Initialize()
    {
        if(Brush)return;
        if(!traffic || traffic.enabled || !resolve || !resolve.isSupported)
            throw new InvalidOperationException("12.0 needs the study scene and canvas shader.");
        Eye=traffic.GetComponent<Camera>();
        if(Eye.enabled)throw new InvalidOperationException("Only the presentation camera should run automatically.");
        game=traffic.GetComponent<NativeLighting>();
        box=traffic.GetComponent<BoxStudy>();
        Brush=new Material(resolve){hideFlags=HideFlags.HideAndDontSave};
        Select(0);
    }
    internal void Select(int id)
    {
        bool room=id==Room;
        if(Subject<0 || (Subject==Room)!=room)
        {
            if(Subject==Room)game.Release();
            else if(Subject>=0)traffic.Release();
            if(room)game.Initialize();
            else
            {
                traffic.Initialize();
                LabelPanels(traffic.BodyMesh);
                LabelPanels(traffic.TireMesh);
            }
        }
        Subject=id;
        if(!room)
        {
            traffic.Select(id==0?0:1);
            traffic.City.Facade.SetBuffer("_CanvasFaces",traffic.City.Field.facets);
        }
        phase=0;
        Pose(0);
    }
    // StreetCar builds hard panels with separate vertices. Give each
    // quad unit UVs and each cap triangle a coordinate to the outer rim.
    // These meshes are generated for this scene instance only.
    static void LabelPanels(Mesh mesh)
    {
        int[] tri=mesh.triangles;
        var uv=new Vector3[mesh.vertexCount];
        for(int i=0;i<tri.Length;)
        {
            int a=tri[i],b=tri[i+1],c=tri[i+2];
            if(i+5<tri.Length && tri[i+3]==a && tri[i+4]==c)
            {
                uv[a]=Vector3.zero;uv[b]=Vector3.right;uv[c]=new Vector3(1,1,0);uv[tri[i+5]]=Vector3.up;
                i+=6;
            }
            else
            {
                uv[a]=new Vector3(1,0,1);uv[b]=uv[c]=Vector3.forward;
                i+=3;
            }
        }
        mesh.SetUVs(0,uv);
    }
    internal void Pose(float time)
    {
        float s=Mathf.Sin(2*Mathf.PI*time),c=Mathf.Cos(2*Mathf.PI*time);
        if(Subject==Room)
        {
            game.SetPose(WalkCamera.Look(new Vector3(.20f+.39f*s,.84f,-2.14f+.16f*(1-c)),
                new Vector3(.09f,.52f,-.04f),39),147.75f/360);
            game.Paint();
        }
        else
        {
            traffic.RenderState(.58f*s,TrafficStudy.LampStart,TrafficStudy.Lens.Follow,TrafficStudy.Pass.Local);
            if(Subject!=0)
            {
                var shot=Subject==2?
                    WalkCamera.Look(new Vector3(.37f+.44f*s,1.08f,-1.15f+.24f*(1-c)),new Vector3(.02f,.47f,.27f),36):
                    WalkCamera.Look(new Vector3(.49f+.70f*s,1.89f,-1.46f+.11f*(1-c)),new Vector3(0,.15f,.08f),48);
                traffic.City.Pose(shot,TrafficStudy.LampStart);
            }
            else
            {
                var shot=traffic.CameraAt(TrafficStudy.Lens.Follow,traffic.Distance);
                shot.position+=new Vector3(.024f*s,.014f*(1-c),0);
                traffic.City.Pose(shot,TrafficStudy.LampStart);
            }
        }
        dirty=true;
    }
    static void SetInk(Material m,bool on)
    {
        if(on)m.EnableKeyword("LAB_CANVAS");
        else m.DisableKeyword("LAB_CANVAS");
    }
    internal void Draw(RenderTexture target,bool filtered,bool windowsOnly=false)
    {
        if(Subject!=Room)
        {
            var facade=traffic.City.Facade;
            if(windowsOnly)facade.EnableKeyword("LAB_WINDOWS_ONLY");
            else facade.DisableKeyword("LAB_WINDOWS_ONLY");
            SetInk(facade,filtered);
            SetInk(traffic.VehiclePaint,filtered);
        }
        foreach(var part in box.surfaces)SetInk(part.sharedMaterial,filtered);
        Eye.targetTexture=target;
        Eye.aspect=target.width/(float)target.height;
        Eye.allowMSAA=target.antiAliasing>1;
        Eye.Render();
        if(Eye.allowMSAA)target.ResolveAntiAliasedSurface();
    }
    internal void Resolve(RenderTexture input,RenderTexture output)=>Graphics.Blit(input,output,Brush,0);
    internal void Reduce(RenderTexture input,RenderTexture output,int factor)
    {
        Brush.SetVector("_Lens",new Vector4(0,0,1,factor));
        Graphics.Blit(input,output,Brush,2);
    }
    internal static RenderTexture Target(int w,int h,int aa=1,int depth=24)
    {
        var rt=new RenderTexture(w,h,depth,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Linear)
            {antiAliasing=aa,filterMode=FilterMode.Point,hideFlags=HideFlags.HideAndDontSave};
        if(!rt.Create() || rt.antiAliasing!=aa || rt.width!=w || rt.height!=h)
        {
            CityField.Discard(rt);
            throw new InvalidOperationException($"12.0 target unavailable {w}×{h} {aa}x");
        }
        return rt;
    }
    static void Drop(ref RenderTexture rt)
    {
        if(rt && rt==RenderTexture.active)RenderTexture.active=null;
        if(rt)CityField.Discard(rt);
        rt=null;
    }
    void Free()
    {
        if(Eye)Eye.targetTexture=null;
        Drop(ref single);Drop(ref multi);Drop(ref canvas);Drop(ref large);Drop(ref reference);
    }
    internal RenderTexture Frame(int w,int h,Path path)
    {
        if(w!=width || h!=height)
        {
            Free();width=w;height=h;dirty=true;
            scale=4;
            while(scale>1 && (Math.Max(w,h)*scale>SystemInfo.maxTextureSize ||
                (long)w*h*scale*scale>35000000))scale--;
        }
        if(path!=Path.Reference && reference)
        {
            Drop(ref reference);
            dirty=true;
        }
        if(path!=Path.Msaa && path!=Path.MsaaWindows && multi)
        {
            Eye.targetTexture=null;
            Drop(ref multi);
        }
        switch(path)
        {
            case Path.MsaaWindows:
            case Path.Msaa:
                if(!multi)multi=Target(w,h,4);
                Draw(multi,false,path==Path.MsaaWindows);
                return multi;
            case Path.Reference:
                if(!reference || !reference.IsCreated() || dirty)
                {
                    if(!reference)reference=Target(w,h,1,0);
                    large=Target(w*scale,h*scale);
                    Draw(large,false);Reduce(large,reference,scale);
                    Eye.targetTexture=null;
                    Drop(ref large);
                    dirty=false;
                }
                return reference;
            default:
                if(!single)single=Target(w,h);
                Draw(single,path!=Path.Raw);
                if(path==Path.Raw)return single;
                if(!canvas)canvas=Target(w,h,1,0);
                Resolve(single,canvas);
                if(path==Path.Split)Draw(single,false);
                return canvas;
        }
    }

    void OnRenderImage(RenderTexture src,RenderTexture dst)
    {
        if(!Application.isPlaying || !Brush){Graphics.Blit(src,dst);return;}
        var output=Frame(src.width,src.height,mode);
        Vector3 p=Input.mousePosition;
        float x=Mathf.Clamp01(p.x/Mathf.Max(1,Screen.width)),y=Mathf.Clamp01(p.y/Mathf.Max(1,Screen.height));
        Brush.SetVector("_Lens",new Vector4(x,y,Input.GetKey(KeyCode.Z)?6:1,0));
        Brush.SetFloat("_Split",mode==Path.Split?x:-1);
        Brush.SetTexture("_Original",mode==Path.Split?single:output);
        Graphics.Blit(output,dst,Brush,1);
    }
    internal void Choose(Path path)
    {
        mode=path;
        if(mode==Path.Reference)animate=false;
    }
    void Update()
    {
        if(!Brush)return;
        for(int i=0;i<Subjects.Length;i++)if(Input.GetKeyDown(KeyCode.F1+i))Select(i);
        for(int i=0;i<Methods.Length;i++)if(Input.GetKeyDown(KeyCode.Alpha1+i))Choose((Path)i);
        if(Input.GetKeyDown(KeyCode.H))hidden=!hidden;
        if(Input.GetKeyDown(KeyCode.R)){animate=false;phase=0;Pose(0);}
        if(Input.GetKeyDown(KeyCode.Space) && mode!=Path.Reference)animate=!animate;
        int step=(Input.GetKeyDown(KeyCode.RightArrow)?1:0)-(Input.GetKeyDown(KeyCode.LeftArrow)?1:0);
        if(step!=0)animate=false;
        if(animate || step!=0)
        {
            phase=Mathf.Repeat(phase+(animate?Mathf.Min(.05f,Time.unscaledDeltaTime)/12:step/1440f),1);
            Pose(phase);
        }
    }
    void OnGUI()
    {
        if(hidden || !Brush)return;
        float w=Mathf.Min(Screen.width-12,690);
        GUILayout.BeginArea(new Rect((Screen.width-w)/2,8,w,38),GUI.skin.box);
        int next=GUILayout.Toolbar(Subject,Subjects);
        if(next!=Subject)Select(next);
        GUILayout.EndArea();
        GUILayout.BeginArea(new Rect((Screen.width-w)/2,Screen.height-74,w,68),GUI.skin.box);
        int v=GUILayout.Toolbar((int)mode,Methods);
        if(v!=(int)mode)Choose((Path)v);
        string hint=mode==Path.Split?"左原图  /  右画布    移动鼠标":mode==Path.Reference?
            $"静帧参考   {scale*scale} 次采样":animate?"空格 暂停":"空格 播放";
        GUILayout.Label($"  {hint}      Z 按住放大      ← → 微移      R 复位      H 隐藏");
        GUILayout.EndArea();
    }
    void OnApplicationQuit()=>Release();
    void OnDisable()=>Release();
    internal void Release()
    {
        if(!Brush)return;
        Free();
        if(Subject==Room)game.Release();
        else if(Subject>=0)traffic.Release();
        Subject=-1;
        CityField.Discard(Brush);Brush=null;
    }
}
