using System;
using UnityEngine;

// 12.2. Both decisions are made from this draw only. The optional split
// frame and the validation buffers never participate in the shading.
[DisallowMultipleComponent,RequireComponent(typeof(Camera))]
public sealed class SteadyStudy : MonoBehaviour
{
    [SerializeField] CanvasStudy canvas;
    [SerializeField] Shader steady;
    internal enum Path { Canvas, Steady, Split, Front, Road, Half }
    internal static readonly string[] Names={"Taxi","Windows","Skyline","Room"};
    static readonly string[] Subjects={"F1 出租车","F2 密集楼窗","F3 千栋全景","F4 房间"};
    static readonly string[] Methods={"1 旧画布","2 新画布","3 左右","4 只判遮挡","5 只改路面","6 锁半值"};
    static readonly int[] Lenses={0,2,3,1};
    internal int Shot {get; private set;}=-1;
    internal CanvasStudy Source=>canvas;
    internal Path View {get; private set;}=Path.Steady;
    internal bool Playing {get; set;}=true;
    internal int Index {get; private set;}
    Material brush,pavement;
    RenderTexture input,output,original;
    bool native,hidden;
    double next;

    void OnEnable(){if(Application.isPlaying)Initialize();}
    internal void Initialize()
    {
        if(brush)return;
        if(!canvas || canvas.enabled || !steady || !steady.isSupported)
            throw new InvalidOperationException("Check 12.2 shader and scene bindings.");
        brush=new Material(steady){hideFlags=HideFlags.HideAndDontSave};
        canvas.Initialize();
        Select(0);
    }
    internal void Select(int shot)
    {
        if(shot==Shot)return;
        if(shot<0 || shot>=Names.Length)throw new ArgumentOutOfRangeException(nameof(shot));
        SetRoad(false);
        canvas.Select(Lenses[shot]);
        Shot=shot;
        pavement=shot==3?null:canvas.Eye.GetComponent<TrafficStudy>().Pavement;
        if(shot!=3 && !pavement)throw new InvalidOperationException("Missing pavement");
        Pose(0);
    }
    internal void Pose(int index)
    {
        int length=Shot==1?2880:1440;
        Index=(index%length+length)%length;
        canvas.Pose(Index/(float)length);
    }
    internal void Choose(Path path)=>View=path;
    void SetRoad(bool stable)
    {
        if(!pavement)return;
        if(stable)pavement.EnableKeyword("LAB_STEADY_ROAD");
        else pavement.DisableKeyword("LAB_STEADY_ROAD");
    }
    internal void Draw(RenderTexture target,Path path)
    {
        SetRoad(path==Path.Steady || path==Path.Road);
        canvas.Draw(target,true);
    }
    internal void Reference(RenderTexture big,RenderTexture destination,int samples)
    {
        SetRoad(false);
        canvas.Draw(big,false);
        canvas.Reduce(big,destination,samples);
    }
    internal void Resolve(RenderTexture a,RenderTexture b,Path path)
    {
        if(path==Path.Canvas || path==Path.Road){canvas.Resolve(a,b);return;}
        if(path==Path.Half)brush.EnableKeyword("LAB_HALF_LOCK");
        else brush.DisableKeyword("LAB_HALF_LOCK");
        var eye=canvas.Eye;
        brush.SetFloat("_Clip",eye.nearClipPlane/(eye.farClipPlane-eye.nearClipPlane));
        brush.SetTexture("_DepthTex",a,UnityEngine.Rendering.RenderTextureSubElement.Depth);
        Graphics.Blit(a,b,brush,0);
    }
    static void Drop(ref RenderTexture rt)
    {
        if(rt && rt==RenderTexture.active)RenderTexture.active=null;
        if(rt)CityField.Discard(rt);
        rt=null;
    }
    void Free()
    {
        if(canvas && canvas.Eye)canvas.Eye.targetTexture=null;
        Drop(ref input);Drop(ref output);Drop(ref original);
    }
    internal RenderTexture Frame(int w,int h)
    {
        if(!input || input.width!=w || input.height!=h)
        {
            Free();
            input=CanvasStudy.Target(w,h);
            output=CanvasStudy.Target(w,h,1,0);
        }
        if(View==Path.Split)
        {
            if(!original)original=CanvasStudy.Target(w,h,1,0);
            Draw(input,Path.Canvas);Resolve(input,original,Path.Canvas);
        }
        else if(original)Drop(ref original);
        var path=View==Path.Split?Path.Steady:View;
        Draw(input,path);Resolve(input,output,path);
        return output;
    }
    void OnRenderImage(RenderTexture src,RenderTexture dst)
    {
        if(!brush){Graphics.Blit(src,dst);return;}
        var rt=Frame(native?src.width:768,native?src.height:480);
        float x=Mathf.Clamp01(Input.mousePosition.x/Mathf.Max(1,Screen.width));
        float y=Mathf.Clamp01(Input.mousePosition.y/Mathf.Max(1,Screen.height));
        float fit=native?1:src.width*480f/(src.height*768f);
        var scale=new Vector2(Mathf.Max(1,fit),Mathf.Max(1,1/fit));
        bool zoom=Input.GetKey(KeyCode.Z);
        x=Mathf.Clamp01((x-.5f)*scale.x+.5f);y=Mathf.Clamp01((y-.5f)*scale.y+.5f);
        brush.SetVector("_Zoom",new Vector4(zoom?x:.5f,zoom?y:.5f,scale.x/(zoom?4:1),scale.y/(zoom?4:1)));
        brush.SetFloat("_Split",View==Path.Split?(zoom?.5f:Input.mousePosition.x/Mathf.Max(1,Screen.width)):-1);
        brush.SetTexture("_Before",View==Path.Split?original:rt);
        Graphics.Blit(rt,dst,brush,1);
    }
    void Update()
    {
        if(!brush)return;
        for(int i=0;i<Subjects.Length;i++)if(Input.GetKeyDown(KeyCode.F1+i))Select(i);
        for(int i=0;i<Methods.Length;i++)if(Input.GetKeyDown(KeyCode.Alpha1+i))Choose((Path)i);
        if(Input.GetKeyDown(KeyCode.H))hidden=!hidden;
        if(Input.GetKeyDown(KeyCode.T))native=!native;
        if(Input.GetKeyDown(KeyCode.Space))Playing=!Playing;
        if(Input.GetKeyDown(KeyCode.R)){Playing=false;Pose(0);}
        int step=(Input.GetKeyDown(KeyCode.RightArrow)?1:0)-(Input.GetKeyDown(KeyCode.LeftArrow)?1:0);
        if(step!=0){Playing=false;Pose(Index+step);}
        if(Playing && Time.unscaledTimeAsDouble>=next)
        {
            Pose(Index+1);next=Time.unscaledTimeAsDouble+1.0/30;
        }
    }
    void OnGUI()
    {
        if(hidden || !brush)return;
        float w=Mathf.Min(Screen.width-12,710);
        GUILayout.BeginArea(new Rect((Screen.width-w)/2,8,w,38),GUI.skin.box);
        Select(GUILayout.Toolbar(Shot,Subjects));
        GUILayout.EndArea();
        GUILayout.BeginArea(new Rect((Screen.width-w)/2,Screen.height-80,w,75),GUI.skin.box);
        Choose((Path)GUILayout.Toolbar((int)View,Methods));
        string hint=View==Path.Split?"左 12.0   右 12.2":View==Path.Half?"锁定半覆盖 · 对照":View==Path.Road && Shot==3?"房间没有道路":"12.2  单帧";
        GUILayout.Label($" {hint}    帧 {Index}    空格 播停   ← → 逐帧   Z 放大   T {(native?"原生":"768 × 480")}   R 复位   H 隐藏");
        GUILayout.EndArea();
    }
    void OnDisable()=>Release();
    void OnApplicationQuit()=>Release();
    internal void Release()
    {
        if(!brush)return;
        SetRoad(false);pavement=null;
        Free();canvas.Release();CityField.Discard(brush);brush=null;Shot=-1;
    }
}
