using System;
using UnityEngine;
using Steady=SteadyStudy.Path;

// 12.4 drives the disabled 12.2 controller, preserving all three city tracks.
[RequireComponent(typeof(Camera)),DisallowMultipleComponent]
public sealed class DenseStudy : MonoBehaviour
{
    [SerializeField] SteadyStudy steady;
    [SerializeField] Shader fence;
    internal enum Path { Before, Brush, Msaa, Split, Reference, Solo }
    internal static readonly string[] Names={"Taxi","Windows","Skyline","Rods","Wire","Rods4","Wire4"};
    static readonly string[] Shots={"F1 出租车","F2 密集楼窗","F3 千栋全景","F4 细杆","F5 铁丝网","F6 前轮"};
    static readonly string[] Modes={"1 原版","2 新画布","3 MSAA 4×","4 左右","5 参考"};
    static readonly string[] Lines={"1 单采样","2 新画布","3 MSAA 4×","4 左右","5 参考","6 单线笔触"};
    internal int Shot {get;private set;}=-1;
    internal int Index {get;private set;}
    internal Path View {get;private set;}=Path.Brush;
    internal Path Left {get;private set;}=Path.Before;
    internal bool IsFence=>Shot==3 || Shot==4;
    internal bool Dense {get;private set;}
    internal CanvasStudy Source=>steady.Source;
    internal Camera Eye=>Source.Eye;
    internal bool Playing {get;private set;}=true;
    Material pen;
    TrafficStudy traffic;
    NativeLighting room;
    readonly Mesh[] fixtures=new Mesh[4];
    RenderTexture input,output,other,multi,big;
    bool hidden,dirty=true,native=true;
    double next;
    int factor;
    void OnEnable(){if(Application.isPlaying)Initialize();}
    internal void Initialize()
    {
        if(pen)return;
        if(!steady || steady.enabled || !fence || !fence.isSupported)throw new InvalidOperationException("Check 12.4 bindings.");
        pen=new Material(fence){hideFlags=HideFlags.HideAndDontSave};
        try
        {
            steady.Initialize();
            traffic=Eye.GetComponent<TrafficStudy>();
            room=Eye.GetComponent<NativeLighting>();
            Select(0);
        }
        catch{Release();throw;}
    }
    int Fixture=>Shot-3+(Dense?2:0);
    internal void Select(int shot,bool dense=false)
    {
        if(Shot==shot && Dense==dense)return;
        Shot=shot;Dense=dense;
        steady.Select(IsFence?3:shot==5?0:shot);
        if(IsFence && !fixtures[Fixture])fixtures[Fixture]=StressGeometry.DenseFence(Shot==4,Dense?4:1);
        if(!IsFence)
        {
            if(View==Path.Solo)Choose(Path.Brush);
            if(Left==Path.Solo)Left=Path.Before;
        }
        Pose(0);
    }
    internal void Pose(int index)
    {
        int count=IsFence?720:Shot==1?2880:1440;
        Index=(index%count+count)%count;
        if(IsFence)
        {
            room.SetPose(StressStudy.Path(Index/(float)count),147.75f/360);
            room.Paint();
        }
        else steady.Pose(Index);
        dirty=true;
    }
    internal void Choose(Path path)
    {
        if(path==View)return;
        View=path;dirty=true;
        if(path==Path.Reference)Playing=false;
        if(path!=Path.Split)Drop(ref other);
        if(path!=Path.Reference)Drop(ref big);
        if(path!=Path.Msaa && path!=Path.Split)Drop(ref multi);
    }
    static void Drop(ref RenderTexture rt)
    {
        if(!rt)return;
        if(RenderTexture.active==rt)RenderTexture.active=null;
        rt.Release();CityField.Discard(rt);rt=null;
    }
    void Free()
    {
        if(steady && Source && Eye)Eye.targetTexture=null;
        Drop(ref input);Drop(ref output);Drop(ref other);Drop(ref multi);Drop(ref big);
    }
    static void Detail(Material m,bool on)
    {
        if(on)m.EnableKeyword("LAB_DENSE");else m.DisableKeyword("LAB_DENSE");
    }
    void Fence(RenderTexture color,RenderTexture depth,Path path)
    {
        var old=RenderTexture.active;
        try
        {
            Graphics.SetRenderTarget(color.colorBuffer,depth.depthBuffer);
            pen.SetMatrix("_VP",GL.GetGPUProjectionMatrix(Eye.projectionMatrix,true)*Eye.worldToCameraMatrix);
            pen.SetVector("_HalfSize",new Vector4(.5f*color.width,.5f*color.height,0,0));
            pen.SetFloat("_Brush",path==Path.Brush?2:1);
            pen.SetFloat("_Rods",Shot==3?(Dense?960:240):0);
            if(!pen.SetPass(path==Path.Brush || path==Path.Solo?1:0))throw new InvalidOperationException("Fence pass");
            Graphics.DrawMeshNow(fixtures[Fixture],Matrix4x4.identity);
        }
        finally {RenderTexture.active=old;}
    }
    internal void Render(RenderTexture a,RenderTexture dst,Path path)
    {
        int w=dst.width,h=dst.height;
        if(!IsFence)
        {
            Detail(traffic.City.Facade,path==Path.Brush);
            Detail(traffic.VehiclePaint,path==Path.Brush);
            if(path==Path.Reference || path==Path.Msaa)traffic.Pavement.DisableKeyword("LAB_STEADY_ROAD");
        }
        try
        {
            if(path==Path.Reference || path==Path.Msaa)
            {
                bool refImage=path==Path.Reference;
                factor=refImage?StrokeStudy.Scale(w,h):1;
                ref var rt=ref (refImage?ref big:ref multi);
                if(rt && (rt.width!=factor*w || rt.height!=factor*h))Drop(ref rt);
                if(!rt)rt=CanvasStudy.Target(factor*w,factor*h,refImage?1:4);
                Source.Draw(rt,false);
                if(IsFence)Fence(rt,rt,path);
                if(refImage)Source.Reduce(rt,dst,factor);
                else {if(IsFence)rt.ResolveAntiAliasedSurface();Graphics.Blit(rt,dst);}
            }
            else
            {
                steady.Draw(a,Steady.Steady);
                steady.Resolve(a,dst,Steady.Steady);
                if(IsFence)Fence(dst,a,path);
            }
        }
        finally {Eye.targetTexture=null;}
    }
    internal RenderTexture Frame(int w,int h)
    {
        if(!input || input.width!=w || input.height!=h)
        {
            Free();input=CanvasStudy.Target(w,h);output=CanvasStudy.Target(w,h,1,0);dirty=true;
        }
        if(!dirty)return output;
        if(View==Path.Split)
        {
            if(!other)other=CanvasStudy.Target(w,h,1,0);
            Render(input,other,Left);
        }
        Render(input,output,View==Path.Split?Path.Brush:View);
        if(View==Path.Reference && !Playing)Drop(ref big);
        dirty=false;
        return output;
    }
    internal Vector2 Wheel()
    {
        var p=traffic.Location;
        return Eye.WorldToViewportPoint(new Vector3(p.x+.064f,.026f,p.y-.0475f));
    }
    void OnRenderImage(RenderTexture src,RenderTexture dst)
    {
        if(!pen){Graphics.Blit(src,dst);return;}
        var rt=Frame(native?src.width:FlickerStudy.W,native?src.height:FlickerStudy.H);
        float x=Mathf.Clamp01(Input.mousePosition.x/Mathf.Max(1,Screen.width));
        float y=Mathf.Clamp01(Input.mousePosition.y/Mathf.Max(1,Screen.height));
        var centre=Shot==5?Wheel():new Vector2(x,y);
        bool zoom=Input.GetKey(KeyCode.Z);
        float scale=Shot==5?(zoom?10:5):zoom?5:1;
        var m=Source.Brush;
        m.SetVector("_Lens",new Vector4(centre.x,centre.y,scale,0));
        m.SetFloat("_Split",View==Path.Split?(zoom?.5f:x):-1);
        m.SetTexture("_Original",View==Path.Split?other:rt);
        Graphics.Blit(rt,dst,m,1);
    }
    void Update()
    {
        if(!pen)return;
        for(int i=0;i<Shots.Length;i++)if(Input.GetKeyDown(KeyCode.F1+i))Select(i,i==3 || i==4?Dense:false);
        for(int i=0;i<(IsFence?Lines:Modes).Length;i++)if(Input.GetKeyDown(KeyCode.Alpha1+i))Choose((Path)i);
        if(Input.GetKeyDown(KeyCode.C))
        {
            Left=Left==Path.Before?Path.Msaa:Left==Path.Msaa && IsFence?Path.Solo:Path.Before;
            Choose(Path.Split);dirty=true;
        }
        if(Input.GetKeyDown(KeyCode.H))hidden=!hidden;
        if(Input.GetKeyDown(KeyCode.T)){native=!native;dirty=true;}
        if(Input.GetKeyDown(KeyCode.N) && IsFence){int old=Index;Select(Shot,!Dense);Pose(old);}
        if(Input.GetKeyDown(KeyCode.Space))Playing=!Playing;
        if(Input.GetKeyDown(KeyCode.R)){Playing=false;Pose(0);}
        int step=(Input.GetKeyDown(KeyCode.RightArrow)?1:0)-(Input.GetKeyDown(KeyCode.LeftArrow)?1:0);
        if(step!=0){Playing=false;Pose(Index+step);}
        if(Playing && Time.unscaledTimeAsDouble>=next){Pose(Index+1);next=Time.unscaledTimeAsDouble+1.0/30;}
    }
    void OnGUI()
    {
        if(hidden || !pen)return;
        float w=Mathf.Min(Screen.width-12,790),x=(Screen.width-w)/2;
        GUILayout.BeginArea(new Rect(x,8,w,38),GUI.skin.box);
        int s=GUILayout.Toolbar(Shot,Shots);
        if(s!=Shot)Select(s,(s==3 || s==4) && Dense);
        GUILayout.EndArea();
        GUILayout.BeginArea(new Rect(x,Screen.height-92,w,86),GUI.skin.box);
        var names=IsFence?Lines:Modes;
        Choose((Path)GUILayout.Toolbar((int)View,names));
        string left=Left==Path.Before && !IsFence?"12.2":names[(int)Left].Substring(2);
        string view=View==Path.Split?$"左 {left}   右 12.4   C 换左图":View==Path.Reference?$"参考 {factor} × {factor}":
            View==Path.Before && !IsFence?"12.2":names[(int)View].Substring(2);
        string note=IsFence?$"N 切换密度   {(Shot==3?240:380)*(Dense?4:1)} 根":Shot==5?"原车轮 5×":"原轨迹";
        GUILayout.Label($"  12.4     {view}      {note}      第 {Index} 帧");
        GUILayout.Label($"  空格 播停   ← → 逐帧   Z 放大   T {(native?"原生":"768 × 480")}   R 复位   H 隐藏");
        GUILayout.EndArea();
    }
    void OnDisable()=>Release();
    void OnApplicationQuit()=>Release();
    internal void Release()
    {
        if(!pen)return;
        Free();
        foreach(var mesh in fixtures)CityField.Discard(mesh);
        Array.Clear(fixtures,0,fixtures.Length);
        CityField.Discard(pen);pen=null;Shot=-1;
        if(steady)steady.Release();
    }
}
