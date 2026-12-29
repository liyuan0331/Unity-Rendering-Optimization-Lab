using System;
using UnityEngine;

// 12.5. Both sides share a camera and lighting state. Matches 12.4 byte
// for byte in the baseline, including the original road and cab materials.
[RequireComponent(typeof(Camera)),DisallowMultipleComponent]
public sealed class GroupStudy : MonoBehaviour
{
    [SerializeField] DenseStudy dense;
    [SerializeField] Shader lattice,frame,display;
    internal enum Path { Dense, Grouped, Scale, Split, Reference }
    internal static readonly string[] Names={"Wire","Rods","Dolly","Windows","Skyline","Taxi"};
    static readonly string[] Subjects={"F1 铁丝网","F2 细杆","F3 城市推拉","F4 密集楼窗","F5 千栋全景","F6 出租车"};
    static readonly string[] Views={"1  12.4","2  12.5","3  层次","4  左右","5  参考"};
    static readonly int[] Lenses={4,3,1,1,2,0};
    internal int Shot {get;private set;}=-1;
    internal int Index {get;private set;}
    internal Path View {get;private set;}=Path.Grouped;
    internal bool Playing {get;private set;}=true;
    internal bool High {get;private set;}=true;
    internal const int Pull=150;
    internal bool Fence=>Shot<2;
    internal int Period=>Shot<=2?2*Pull:Shot==3?2880:1440;
    internal Camera Eye=>dense.Eye;
    internal int Bytes=>Fence?0:tables[Shot==5?1:0].Bytes;
    readonly PaneIntegral[] tables=new PaneIntegral[2];
    readonly Mesh[] planes=new Mesh[2],posts=new Mesh[2];
    SteadyStudy steady;
    TrafficStudy traffic;
    NativeLighting room;
    Material pen,edge,show;
    RenderTexture input,output,other;
    bool native=true,hidden,dirty=true;
    double next;

    static Mesh Plane(bool wire)
    {
        int n=wire?2:1;
        var pos=new Vector3[4*n];var tris=new int[6*n];
        for(int i=0;i<n;i++)
        {
            float z=wire?-1.032f-.002f*i:-1.035f;
            int k=4*i;
            pos[k]=new Vector3(-1,0,z);pos[k+1]=new Vector3(1,0,z);
            pos[k+2]=new Vector3(1,1.8f,z);pos[k+3]=new Vector3(-1,1.8f,z);
            tris[6*i]=k;tris[6*i+1]=k+1;tris[6*i+2]=k+2;
            tris[6*i+3]=k;tris[6*i+4]=k+2;tris[6*i+5]=k+3;
        }
        var m=new Mesh{name="12.5 | Pattern planes",hideFlags=HideFlags.HideAndDontSave};
        m.vertices=pos;m.triangles=tris;m.UploadMeshData(true);return m;
    }
    static Material Make(Shader s)=>new Material(s){hideFlags=HideFlags.HideAndDontSave};
    void OnEnable(){if(Application.isPlaying)Initialize();}
    internal void Initialize()
    {
        if(pen)return;
        steady=GetComponent<SteadyStudy>();
        if(!dense || dense.enabled || !steady || steady.enabled || !lattice || !frame || !display ||
           !lattice.isSupported || !frame.isSupported || !display.isSupported)
            throw new InvalidOperationException("Check 12.5 controllers and shaders.");
        try
        {
            pen=Make(lattice);edge=Make(frame);show=Make(display);
            dense.Initialize();
            traffic=Eye.GetComponent<TrafficStudy>();room=Eye.GetComponent<NativeLighting>();
            for(int i=0;i<2;i++)
            {
                planes[i]=Plane(i==0);
                // Zero generated strips leaves just the perimeter frame.
                posts[i]=StressGeometry.DenseFence(i==0,0);
            }
            Select(0);
        }
        catch{Release();throw;}
    }
    internal void Select(int shot,bool high=true)
    {
        if(Shot==shot && High==high)return;
        Shot=shot;High=high;
        dense.Select(Lenses[shot],Fence && high);
        if(!Fence)
        {
            int k=Shot==5?1:0;
            if(tables[k]==null)tables[k]=new PaneIntegral(traffic.City.Field);
        }
        if(Shot==1)pen.EnableKeyword("GROUP_RODS");else pen.DisableKeyword("GROUP_RODS");
        Pose(0);
    }
    internal void Pose(int index)
    {
        Index=(index%Period+Period)%Period;dirty=true;
        if(Shot>2){dense.Pose(Index);return;}
        float angle=Mathf.PI*Index/Pull;
        float t=.5f-.5f*Mathf.Cos(angle),s=Mathf.Sin(angle);
        if(Fence)
        {
            float depth=.45f*Mathf.Pow(11.5f,t);
            var target=new Vector3(.045f*s,.79f,-1.033f);
            var eye=target+new Vector3(.16f*depth*s,.07f*depth,-depth);
            room.SetPose(WalkCamera.Look(eye,target,44),147.75f/360);
            room.Paint();
        }
        else
        {
            var target=new Vector3(.02f,.47f,.27f);
            var ray=new Vector3(.35f+.34f*s,.61f+.55f*t,-1.42f);
            traffic.City.Pose(WalkCamera.Look(target+ray*Mathf.Pow(5.2f,t),target,36),TrafficStudy.LampStart);
        }
    }

    // Central normal-to-normal spacing, evaluated in the actual render target.
    // The shader uses the local derivatives, including the outer screen edges.
    internal float Pitch(int h)
    {
        if(!Fence)return 0;
        var tr=Eye.transform;
        var c=tr.forward;
        float step=2*Mathf.Tan(Eye.fieldOfView*Mathf.Deg2Rad*.5f)/h;
        float z=(Shot==0?-1.032f:-1.035f)-tr.position.z;
        var tangent=Shot==0?new Vector3(-1,1,0):Vector3.right;
        float Axis(Vector3 a)=>Vector3.Dot(tangent,a-c*(a.z/c.z))*(z/c.z)*step;
        float x=Axis(tr.right),y=Axis(tr.up);
        return (Shot==0?.02f:2f/240)/(High?4:1)/Mathf.Sqrt(x*x+y*y);
    }
    // Only the representation changes: either a strip mesh or the integral
    // of the periodic pattern. Both express the original projected width.
    internal bool UsePlane(int h)=>Pitch(h)<(Shot==0?2.75f:4f);
    void PaintFence(RenderTexture a,RenderTexture dst,bool guide)
    {
        Matrix4x4 vp=GL.GetGPUProjectionMatrix(Eye.projectionMatrix,true)*Eye.worldToCameraMatrix;
        var old=RenderTexture.active;
        try
        {
            Graphics.SetRenderTarget(dst.colorBuffer,a.depthBuffer);
            pen.SetMatrix("_VP",vp);pen.SetFloat("_Density",High?4:1);pen.SetFloat("_Guide",guide?(UsePlane(dst.height)?2:1):0);
            if(!pen.SetPass(0))throw new InvalidOperationException("Pattern shader");
            Graphics.DrawMeshNow(planes[Shot],Matrix4x4.identity);
            edge.SetMatrix("_VP",vp);
            edge.SetVector("_HalfSize",new Vector4(.5f*dst.width,.5f*dst.height,0,0));
            edge.SetFloat("_Brush",2);edge.SetFloat("_Rods",0);
            if(!edge.SetPass(1))throw new InvalidOperationException("Perimeter shader");
            Graphics.DrawMeshNow(posts[Shot],Matrix4x4.identity);
        }
        finally {RenderTexture.active=old;}
    }
    internal void Render(RenderTexture a,RenderTexture dst,Path path,bool forcePlane=false)
    {
        if(path==Path.Dense || path==Path.Reference || (Fence && path==Path.Grouped && !forcePlane && !UsePlane(dst.height)))
        {
            dense.Render(a,dst,path==Path.Reference?DenseStudy.Path.Reference:DenseStudy.Path.Brush);
            return;
        }
        bool guide=path==Path.Scale;
        var wall=Fence?null:traffic.City.Facade;
        try
        {
            if(wall)
            {
                tables[Shot==5?1:0].Bind(wall,guide);
                wall.DisableKeyword("LAB_DENSE");wall.EnableKeyword("LAB_GROUPED");
                traffic.VehiclePaint.EnableKeyword("LAB_DENSE");
            }
            steady.Draw(a,SteadyStudy.Path.Steady);
            steady.Resolve(a,dst,SteadyStudy.Path.Steady);
            if(Fence)PaintFence(a,dst,guide);
        }
        finally
        {
            Eye.targetTexture=null;
            if(wall)wall.DisableKeyword("LAB_GROUPED");
        }
    }
    static void Drop(ref RenderTexture rt)
    {
        if(!rt)return;
        if(RenderTexture.active==rt)RenderTexture.active=null;
        rt.Release();CityField.Discard(rt);rt=null;
    }
    void Free(){Drop(ref input);Drop(ref output);Drop(ref other);}
    internal void Choose(Path path)
    {
        if(View==path)return;
        if(path==Path.Reference)Playing=false;
        if(path!=Path.Split)Drop(ref other);
        if(View==Path.Reference)dense.Choose(DenseStudy.Path.Brush);
        // Reference storage is acquired only when the frame is rendered.
        View=path;dirty=true;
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
            Render(input,other,Path.Dense);
        }
        if(View==Path.Reference)dense.Choose(DenseStudy.Path.Reference);
        Render(input,output,View==Path.Split?Path.Grouped:View);
        if(View==Path.Reference && !Playing)dense.Choose(DenseStudy.Path.Brush);
        dirty=false;
        return output;
    }
    void OnRenderImage(RenderTexture src,RenderTexture dst)
    {
        if(!pen){Graphics.Blit(src,dst);return;}
        var rt=Frame(native?src.width:FlickerStudy.W,native?src.height:FlickerStudy.H);
        float x=Mathf.Clamp01(Input.mousePosition.x/Mathf.Max(1,Screen.width));
        float y=Mathf.Clamp01(Input.mousePosition.y/Mathf.Max(1,Screen.height));
        float fit=src.width*(float)rt.height/(src.height*rt.width);
        float sx=Mathf.Max(1,fit),sy=Mathf.Max(1,1/fit);
        bool zoom=Input.GetKey(KeyCode.Z);
        float scale=zoom?.25f:1;
        show.SetVector("_Zoom",new Vector4(zoom?Mathf.Clamp01((x-.5f)*sx+.5f):.5f,
            zoom?Mathf.Clamp01((y-.5f)*sy+.5f):.5f,sx*scale,sy*scale));
        show.SetFloat("_Split",View==Path.Split?(zoom?.5f:x):-1);
        show.SetTexture("_Before",View==Path.Split?other:rt);
        Graphics.Blit(rt,dst,show,1);
    }
    void Update()
    {
        if(!pen)return;
        for(int i=0;i<Subjects.Length;i++)if(Input.GetKeyDown(KeyCode.F1+i))Select(i,High);
        for(int i=0;i<Views.Length;i++)if(Input.GetKeyDown(KeyCode.Alpha1+i))Choose((Path)i);
        if(Input.GetKeyDown(KeyCode.N) && Fence){int f=Index;Select(Shot,!High);Pose(f);}
        if(Input.GetKeyDown(KeyCode.T)){native=!native;dirty=true;}
        if(Input.GetKeyDown(KeyCode.H))hidden=!hidden;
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
        int s=GUILayout.Toolbar(Shot,Subjects);
        if(s!=Shot)Select(s,High);
        GUILayout.EndArea();
        GUILayout.BeginArea(new Rect(x,Screen.height-112,w,106),GUI.skin.box);
        Choose((Path)GUILayout.Toolbar((int)View,Views));
        GUILayout.BeginHorizontal();
        if(GUILayout.Button(Playing?"暂停":"播放",GUILayout.Width(60)))Playing=!Playing;
        int f=Mathf.RoundToInt(GUILayout.HorizontalSlider(Index,0,Period-1));
        if(f!=Index){Playing=false;Pose(f);}
        GUILayout.Label($" 第 {Index} 帧",GUILayout.Width(78));
        GUILayout.EndHorizontal();
        string info=Fence && output?$"{Pitch(output.height):0.00} px 中央间距    N {(High?4:1)}× 密度    {(View==Path.Grouped?(UsePlane(output.height)?"分组":"逐根"):"")}":
            Shot==2?"从楼窗到城市":"12.4 原轨迹";
        string view=View==Path.Scale?(Fence?"青 逐根    黄 合组    橙 平均":"青 逐窗    橙 合组"):View==Path.Split?"左 12.4    右 12.5":
            View==Path.Reference && output?$"每轴 {StrokeStudy.Scale(output.width,output.height)} 次采样":"单帧";
        GUILayout.Label($"  12.5     {info}      {view}");
        GUILayout.Label($"  空格 播停    ← → 逐帧    Z 放大    T {(native?"原生":"768 × 480")}    R 复位    H 隐藏");
        GUILayout.EndArea();
    }
    void OnDisable()=>Release();
    void OnApplicationQuit()=>Release();
    internal void Release()
    {
        if(!pen)return;
        Free();
        if(dense)dense.Release();
        for(int i=0;i<2;i++)
        {
            tables[i]?.Dispose();tables[i]=null;
            CityField.Discard(planes[i]);planes[i]=null;
            CityField.Discard(posts[i]);posts[i]=null;
        }
        CityField.Discard(pen);pen=null;CityField.Discard(edge);edge=null;CityField.Discard(show);show=null;Shot=-1;
    }
}
