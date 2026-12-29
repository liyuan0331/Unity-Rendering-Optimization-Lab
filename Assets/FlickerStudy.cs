using System;
using UnityEngine;

// 12.1 measures rendered frames. History is private to the instrument:
// none of its textures feed back into the normal shading path.
[DisallowMultipleComponent, RequireComponent(typeof(Camera))]
public sealed class FlickerStudy : MonoBehaviour
{
    [SerializeField] CanvasStudy canvas;
    [SerializeField] CityShadows city;
    [SerializeField] Shader probe;
    [SerializeField] ComputeShader wall;
    internal const int W=768,H=480,Period=120;
    internal static readonly string[] Shots={"Taxi","Windows","Wall","Jump"};
    internal static readonly string[] Edges={"MSAA","Canvas","MSAAWindows"};
    internal static readonly string[] Shadows={"Blend","Visibility","Delayed"};
    static readonly string[] Subjects={"F1 车顶与格纹","F2 楼窗","F3 移动阴影","F4 灯光瞬移"};
    static readonly string[] EdgeButtons={"1 MSAA 4×","2 画布","3 MSAA + 窗"};
    static readonly string[] WallButtons={"1 11.1","2 11.2","3 故意晚一帧"};
    static readonly string[] Views={"原图","参考","检测"};
    internal int Shot {get;private set;}=-1;
    internal int Method {get;private set;}
    internal int Index {get;private set;}
    internal bool Cut {get;private set;}
    internal bool Ready=>brush;
    internal bool IsWall=>Shot>=2;
    internal RenderTexture Source=>pictures[slot];
    internal RenderTexture Reference=>references[slot];
    internal RenderTexture Marks {get;private set;}
    internal RenderTexture Latest=>now;
    readonly RenderTexture[] pictures=new RenderTexture[2],references=new RenderTexture[2],delta=new RenderTexture[2];
    RenderTexture big,now,atlas;
    Material brush;
    ComputeBuffer bits;
    int slot,history,available,order,scale,view=2,trace,shade;
    internal bool Running {get;set;}=true;
    bool hidden;
    double next;
    static RenderTexture Signal()
    {
        var rt=new RenderTexture(W,H,0,RenderTextureFormat.ARGBHalf,RenderTextureReadWrite.Linear)
            {filterMode=FilterMode.Point,hideFlags=HideFlags.HideAndDontSave};
        if(!rt.Create())throw new InvalidOperationException("Signed frame delta unavailable");
        return rt;
    }
    void OnEnable()
    {
        if(Application.isPlaying)Initialize();
    }
    internal void Initialize(int wallOrder=128,int samples=8)
    {
        if(Ready)return;
        if(!canvas || canvas.enabled || !city || city.enabled || !probe || !probe.isSupported || !wall ||
           (wallOrder!=64 && wallOrder!=128) || (samples!=4 && samples!=8))
            throw new InvalidOperationException("Check 12.1 bindings and reference settings.");
        brush=new Material(probe){hideFlags=HideFlags.HideAndDontSave};
        trace=wall.FindKernel("TraceWall");shade=wall.FindKernel("ShadeWall");order=wallOrder;
        for(int i=0;i<2;i++)
        {
            pictures[i]=CanvasStudy.Target(W,H);
            references[i]=CanvasStudy.Target(W,H);
            delta[i]=Signal();
        }
        Marks=CanvasStudy.Target(W,H,1,0);now=CanvasStudy.Target(W,H);
        scale=samples;
        Select(0,1);
    }
    void OpenWall()
    {
        city.Initialize();city.Select(1);city.Display(CityShadows.View.Visibility);
        city.GetComponent<BoxStudy>().surfaces[3].sharedMaterial.EnableKeyword("LAB_EDGE_IDS");
        var f=city.Field;
        var src=city.Sky.light;
        atlas=new RenderTexture(src.descriptor){filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp,
            hideFlags=HideFlags.HideAndDontSave};
        if(!atlas.Create() || f.layout.x!=288)throw new InvalidOperationException("Expected 72 x 72 wall");
        bits=new ComputeBuffer(72*72*order*order/32,4);
        f.Bind(wall,trace,Vector4.zero,0,false);
        wall.SetInts("Blocks",f.nx,f.nz);
        wall.SetInt("Order",order);wall.SetBuffer(trace,"WallBits",bits);
        wall.Dispatch(trace,9*order*(order/32),9,1);
    }
    void CloseShot()
    {
        if(Shot<0)return;
        if(IsWall)
        {
            if(city.Game.Eye)city.Game.Eye.targetTexture=null;
            city.Release();bits?.Dispose();bits=null;CityField.Discard(atlas);atlas=null;
        }
        else
        {
            canvas.Release();
            CityField.Discard(big);big=null;
        }
        Shot=-1;
    }
    internal void Select(int shot,int method)
    {
        if(shot<0 || shot>3 || method<0 || method>2)throw new ArgumentOutOfRangeException();
        if(Shot<0 || (shot>=2)!=IsWall)
        {
            CloseShot();
            if(shot>=2)OpenWall();
            else
            {
                canvas.Initialize();
                big=CanvasStudy.Target(W*scale,H*scale);
            }
        }
        if(shot<2 && shot!=Shot)canvas.Select(shot==0?0:2);
        Shot=shot;Method=method;
        history=0;Index=-1;Cut=false;slot=0;
    }
    static float Lamp(int shot,int i)=>shot==3?(i/30%2==0?315:45)/360f:(i+335)%360/360f;
    void CameraFrame(RenderTexture rt)
    {
        var cam=city.Game.Eye;
        cam.allowMSAA=false;cam.targetTexture=rt;cam.aspect=W/(float)H;cam.Render();
    }
    void ShadowFrame(int i)
    {
        city.Pose(CityShadows.Detail,Lamp(Shot,i));
        city.Display(CityShadows.View.Visibility);city.Paint();
        Graphics.CopyTexture(city.Sky.light,atlas);
        wall.SetVector("Panel",city.Panel);wall.SetFloat("Power",city.Power);
        wall.SetInt("Order",order);wall.SetBuffer(shade,"WallBits",bits);
        wall.SetTexture(shade,"Target",atlas);
        wall.Dispatch(shade,9,9,1);
        city.BindTexture(atlas);CameraFrame(Reference);
        city.Display(Method==0?CityShadows.View.Neural:CityShadows.View.Visibility);city.Paint();
        // Positive control. Only this explicitly labelled path delays RGB.
        if(Method==2 && Index>=0)Graphics.CopyTexture(now,Source);
        CameraFrame(now);
        if(Method!=2 || Index<0)Graphics.CopyTexture(now,Source);
    }
    void EdgeFrame(int i)
    {
        canvas.Pose(i/(Shot==0?1440f:2880f));
        var mode=Method==0?CanvasStudy.Path.Msaa:Method==1?CanvasStudy.Path.Canvas:CanvasStudy.Path.MsaaWindows;
        var frame=canvas.Frame(W,H,mode);
        if(frame.antiAliasing>1)Graphics.Blit(frame,Source);else Graphics.CopyTexture(frame,Source);
        canvas.Draw(big,false);canvas.Reduce(big,Reference,big.width/W);
    }
    internal void Detect()
    {
        int old=1-slot;
        brush.SetInt("_History",available);brush.SetInt("_Wall",IsWall?1:0);brush.SetInt("_Cut",Cut?1:0);
        brush.SetTexture("_Reference",Reference);
        brush.SetTexture("_Previous",pictures[old]);
        brush.SetTexture("_OldReference",references[old]);
        brush.SetTexture("_Earlier",delta[old]);
        Graphics.Blit(Source,delta[slot],brush,0);
        brush.SetTexture("_Delta",delta[slot]);
        Graphics.Blit(Source,Marks,brush,1);
        brush.SetTexture("_Marks",Marks);
    }
    internal void Advance()
    {
        int i=(Index+1)%Period;
        if(i==0){history=0;Index=-1;}
        slot=1-slot;
        Cut=Shot==3 && i>0 && i%30==0;
        var active=RenderTexture.active;
        try
        {
            if(IsWall)ShadowFrame(i);else EdgeFrame(i);
            Index=i;available=history;Detect();
        }
        finally{RenderTexture.active=active;}
        history=Cut?1:Math.Min(2,history+1);
    }
    static Vector2 Fit(int w,int h)
    {
        float a=w*H/(float)(Math.Max(1,h)*W);
        return new Vector2(Mathf.Max(1,a),Mathf.Max(1,1/Mathf.Max(.001f,a)));
    }
    internal void Show(RenderTexture dst,int mode,Vector4 zoom)
    {
        brush.SetVector("_Fit",dst?Fit(dst.width,dst.height):Fit(Screen.width,Screen.height));
        brush.SetInt("_View",mode);brush.SetVector("_Zoom",zoom);
        Graphics.Blit(Source,dst,brush,2);
    }
    internal void Seek(int index)
    {
        if(index<0 || index>=Period)throw new ArgumentOutOfRangeException(nameof(index));
        history=0;
        // Recreate an extra state for the delay control for a single step.
        int start=Math.Max(0,index-3);
        if(Shot==3 && start/30!=index/30)start=Math.Max(0,30*(index/30)-3);
        Index=start-1;
        while(Index<index)Advance();
    }
    void Update()
    {
        if(!Ready)return;
        for(int i=0;i<4;i++)if(Input.GetKeyDown(KeyCode.F1+i))Select(i,1);
        for(int i=0;i<3;i++)if(Input.GetKeyDown(KeyCode.Alpha1+i))Switch(i);
        if(Input.GetKeyDown(KeyCode.H))hidden=!hidden;
        if(Input.GetKeyDown(KeyCode.V))view=(view+1)%3;
        if(Input.GetKeyDown(KeyCode.Space))Running=!Running;
        if(Input.GetKeyDown(KeyCode.R)){Running=false;Seek(0);}
        if(Input.GetKeyDown(KeyCode.J)){Running=false;Select(3,Method);Seek(30);}
        if(Input.GetKeyDown(KeyCode.LeftArrow)){Running=false;Seek(Math.Max(0,Index-1));}
        if(Input.GetKeyDown(KeyCode.RightArrow)){Running=false;Advance();}
        if(Index<0 || (Running && Time.unscaledTimeAsDouble>=next))
        {
            Advance();next=Time.unscaledTimeAsDouble+1.0/30;
        }
    }
    void Switch(int m)
    {
        int i=Math.Max(Index,0);
        Select(Shot,m);Seek(i);
    }
    void OnRenderImage(RenderTexture src,RenderTexture dst)
    {
        if(!Application.isPlaying || !Ready){Graphics.Blit(src,dst);return;}
        if(Index<0)Advance();
        var mouse=Input.mousePosition;
        var fit=Fit(Screen.width,Screen.height);
        float x=.5f+(mouse.x/Math.Max(1,Screen.width)-.5f)*fit.x;
        float y=.5f+(mouse.y/Math.Max(1,Screen.height)-.5f)*fit.y;
        Show(dst,view,new Vector4(Mathf.Clamp01(x),Mathf.Clamp01(y),Input.GetKey(KeyCode.Z)?4:1,0));
    }
    void OnGUI()
    {
        if(!Ready || hidden)return;
        float w=Mathf.Min(Screen.width-10,740);
        GUILayout.BeginArea(new Rect((Screen.width-w)/2,7,w,38),GUI.skin.box);
        int s=GUILayout.Toolbar(Shot,Subjects);
        if(s!=Shot)Select(s,1);
        GUILayout.EndArea();
        GUILayout.BeginArea(new Rect((Screen.width-w)/2,Screen.height-90,w,86),GUI.skin.box);
        GUILayout.BeginHorizontal();
        int m=GUILayout.Toolbar(Method,IsWall?WallButtons:EdgeButtons);
        if(m!=Method)Switch(m);
        view=GUILayout.Toolbar(view,Views);
        if(GUILayout.Button(Running?"暂停":"播放"))Running=!Running;
        GUILayout.EndHorizontal();
        GUILayout.Label(Cut?"  灯光跳变    青色 参考变化    粉色 响应偏差 ≥ 16    本帧不计闪烁":
            "  青色 参考变化    橙色 连续两步偏差反向且都 ≥ 8"+(IsWall?"    只测红墙":""));
        GUILayout.Label($"  {Index+1:000} / {Period}   空格 暂停    ← → 逐帧    V 视图    J 跳灯首帧    Z 放大    H 隐藏");
        GUILayout.EndArea();
    }
    void OnApplicationQuit()=>Release();
    void OnDisable()=>Release();
    internal void Release()
    {
        if(!Ready)return;
        CloseShot();
        for(int i=0;i<2;i++)
        {
            CityField.Discard(pictures[i]);CityField.Discard(references[i]);CityField.Discard(delta[i]);
        }
        CityField.Discard(now);CityField.Discard(Marks);
        CityField.Discard(brush);brush=null;
    }
}
