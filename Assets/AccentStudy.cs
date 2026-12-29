using System;
using UnityEngine;

// 12.6. Use the actual 12.5 controller for baseline and reference draws.
// The only new run-time input is a static atlas per building layout.
[RequireComponent(typeof(Camera)),DisallowMultipleComponent]
public sealed class AccentStudy : MonoBehaviour
{
    [SerializeField] GroupStudy prior;
    [SerializeField] Shader display;
    internal enum Path { Prior, Accent, Guide, Split, Reference, Uniform }
    internal static readonly string[] Names={"Drift","Breathe","Windows","Skyline","Dolly","Taxi"};
    static readonly string[] Subjects={"F1 微移","F2 往返","F3 密集楼窗","F4 千栋全景","F5 城市推拉","F6 出租车"};
    static readonly string[] Views={"1  12.5","2  12.6","3  重要度","4  左右","5  参考","6  等权"};
    static readonly int[] Lenses={2,2,3,4,2,5};
    internal int Shot {get;private set;}=-1;
    internal int Index {get;private set;}
    internal Path View {get;private set;}=Path.Accent;
    internal bool Playing {get;private set;}=true;
    internal int Period=>Shot<2?180:prior.Period;
    internal Camera Eye=>prior.Eye;
    internal int Bytes=>Table.Bytes;
    AccentAtlas Table=>tables[Shot==5?1:0];
    readonly AccentAtlas[] tables=new AccentAtlas[2];
    SteadyStudy steady;
    TrafficStudy traffic;
    Material show;
    RenderTexture input,output,other;
    bool native=true,hidden,dirty=true;
    double next;

    void OnEnable(){if(Application.isPlaying)Initialize();}
    internal void Initialize()
    {
        if(show)return;
        steady=GetComponent<SteadyStudy>();
        if(!prior || prior.enabled || !steady || steady.enabled || !display || !display.isSupported)
            throw new InvalidOperationException("Check 12.6 study bindings.");
        try
        {
            show=new Material(display){hideFlags=HideFlags.HideAndDontSave};
            prior.Initialize();
            traffic=Eye.GetComponent<TrafficStudy>();
            Select(0);
        }
        catch{Release();throw;}
    }
    internal void Select(int shot)
    {
        if(Shot==shot)return;
        Shot=shot;prior.Select(Lenses[shot]);
        if(Table==null)tables[shot==5?1:0]=new AccentAtlas(traffic.City.Field);
        Pose(0);
    }
    internal void Pose(int index)
    {
        Index=(index%Period+Period)%Period;dirty=true;
        if(Shot>=2){prior.Pose(Index);return;}
        // The small drift repeats exactly. The second track retraces the
        // same camera samples backwards, including the transition region.
        float a=(2*Mathf.PI/Period)*(Shot==0?Index:Math.Min(Index,Period-Index));
        var target=new Vector3(.02f,.47f,.27f);
        bool drift=Shot==0;
        var ray=new Vector3(.55f,.96f,-1.42f);
        var distance=drift?3.5f:3.3f-1.6f*Mathf.Cos(a);
        var shift=drift?new Vector3(.018f*Mathf.Sin(a),.007f*Mathf.Sin(2*a),0):Vector3.zero;
        traffic.City.Pose(WalkCamera.Look(target+ray*distance+shift,target+shift,36),TrafficStudy.LampStart);
    }
    internal void Render(RenderTexture a,RenderTexture dst,Path path)
    {
        if(path==Path.Prior || path==Path.Reference)
        {
            prior.Render(a,dst,path==Path.Prior?GroupStudy.Path.Grouped:GroupStudy.Path.Reference);
            return;
        }
        var wall=traffic.City.Facade;
        try
        {
            Table.Bind(wall,path==Path.Guide?2:path==Path.Uniform?3:1);
            wall.DisableKeyword("LAB_DENSE");wall.EnableKeyword("LAB_ACCENT");
            traffic.VehiclePaint.EnableKeyword("LAB_DENSE");
            steady.Draw(a,SteadyStudy.Path.Steady);
            steady.Resolve(a,dst,SteadyStudy.Path.Steady);
        }
        finally{Eye.targetTexture=null;wall.DisableKeyword("LAB_ACCENT");}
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
        if(View==Path.Reference)GetComponent<DenseStudy>().Choose(DenseStudy.Path.Brush);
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
            Render(input,other,Path.Prior);
        }
        if(View==Path.Reference)GetComponent<DenseStudy>().Choose(DenseStudy.Path.Reference);
        Render(input,output,View==Path.Split?Path.Accent:View);
        if(View==Path.Reference && !Playing)GetComponent<DenseStudy>().Choose(DenseStudy.Path.Brush);
        dirty=false;
        return output;
    }
    void OnRenderImage(RenderTexture src,RenderTexture dst)
    {
        if(!show){Graphics.Blit(src,dst);return;}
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
        if(!show)return;
        for(int i=0;i<Subjects.Length;i++)if(Input.GetKeyDown(KeyCode.F1+i))Select(i);
        for(int i=0;i<Views.Length;i++)if(Input.GetKeyDown(KeyCode.Alpha1+i))Choose((Path)i);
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
        if(hidden || !show)return;
        float w=Mathf.Min(Screen.width-12,790),x=(Screen.width-w)/2;
        GUILayout.BeginArea(new Rect(x,8,w,38),GUI.skin.box);
        int s=GUILayout.Toolbar(Shot,Subjects);
        if(s!=Shot)Select(s);
        GUILayout.EndArea();
        GUILayout.BeginArea(new Rect(x,Screen.height-112,w,106),GUI.skin.box);
        Choose((Path)GUILayout.Toolbar((int)View,Views));
        GUILayout.BeginHorizontal();
        if(GUILayout.Button(Playing?"暂停":"播放",GUILayout.Width(60)))Playing=!Playing;
        int f=Mathf.RoundToInt(GUILayout.HorizontalSlider(Index,0,Period-1));
        if(f!=Index){Playing=false;Pose(f);}
        GUILayout.Label($" 第 {Index} 帧",GUILayout.Width(78));
        GUILayout.EndHorizontal();
        string view=View==Path.Guide?"金色 重点亮窗    青色 普通亮窗    深色 墙面与暗窗":
            View==Path.Split?"左 12.5    右 12.6":
            View==Path.Reference && output?$"每轴 {StrokeStudy.Scale(output.width,output.height)} 次采样":
            View==Path.Uniform?"所有窗户同步淡化":"单帧    无历史缓存";
        GUILayout.Label($"  12.6     {view}");
        GUILayout.Label($"  空格 播停    ← → 逐帧    Z 放大    T {(native?"原生":"768 × 480")}    R 复位    H 隐藏");
        GUILayout.EndArea();
    }
    void OnDisable()=>Release();
    void OnApplicationQuit()=>Release();
    internal void Release()
    {
        if(!show)return;
        Free();
        if(prior)prior.Release();
        for(int i=0;i<tables.Length;i++){tables[i]?.Dispose();tables[i]=null;}
        CityField.Discard(show);show=null;Shot=-1;
    }
}
