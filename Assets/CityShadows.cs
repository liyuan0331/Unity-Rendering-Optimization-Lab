using System;
using UnityEngine;
using UnityEngine.Rendering;

// The city experiments share the camera and gallery. NativeLighting is disabled;
// it owns the existing indirect-light and legacy comparison resources.
[RequireComponent(typeof(NativeLighting)),DisallowMultipleComponent]
public sealed class CityShadows : MonoBehaviour
{
    [SerializeField] Shader fixture,project,standard;
    [SerializeField] ComputeShader network;
    [SerializeField] TextAsset weights;
    [SerializeField] ComputeShader blend;
    [SerializeField] ComputeShader visibility; // The 11.2 and 11.3 scenes assign this.
    readonly CityVisibility[] sky=new CityVisibility[4];
    internal CityVisibility Sky=>sky[SceneIndex];
    static readonly View[] JumpViews={View.Neural,View.Unity,View.Visibility,View.Coarse};
    static readonly string[] JumpNames={"1 11.1 AI","2 Unity","3 11.2 可见区域","4 11.1 关直接光网络"};
    string[] Labels=>visibility?JumpNames:blend?Continuous:Modes;
    View Choice(int i)=>visibility?JumpViews[i]:(View)(i+1);
    bool jumps;
    float jumpTime;
    internal void Jump()
    {
        animate=false;jumpTime=0;
        Pose(eye,phase<.5f?315f/360:45f/360);
    }
    readonly CityBlend[] smooth=new CityBlend[4];
    internal CityBlend Smooth=>smooth[SceneIndex];
    static readonly string[] Continuous={"1 11.0","2 Unity","3 11.1"};
    internal static WalkCamera Detail
    {
        get
        {
            var c=Shot;
            c.rotation=Quaternion.LookRotation(c.rotation*new Vector3(-.368f,-.322f,1));
            c.fov=14;
            return c;
        }
    }
    bool slow;
    void Replay()
    {
        jumps=tour=false;slow=animate=true;
        Pose(Detail,86f/360);
    }
    internal enum View { Legacy=1, Unity, Neural, Split, Coarse, Visibility }
    internal const float ShotPhase=.2625f;
    internal static WalkCamera Shot=>new WalkCamera {position=new Vector3(.76474f,1.635f,-2.22828f),
        rotation=Quaternion.Euler(9.1083f,-21.23554f,0),fov=47};
    internal static readonly string[] Names={"F1 空房","F2 百栋","F3 千栋","F4 换布局"};
    static readonly string[] Modes={"1 旧模型","2 Unity","3 新模型","4 左右","5 粗采样"};
    internal View Mode {get;private set;}
    internal CityField Field=>fields[SceneIndex];
    internal Material Facade=>original[5];
    internal int SceneIndex {get;private set;}
    internal NativeLighting Game {get;private set;}
    internal Vector4 Panel=>new Vector4(room.lamp.position.x,room.lamp.position.z,room.lamp.lossyScale.x*.5f,room.lamp.lossyScale.z*.5f);
    internal float Power=>room.emission;

    readonly CityField[] fields=new CityField[4];
    readonly Renderer[] objects=new Renderer[6];
    readonly Material[] original=new Material[6],native=new Material[6];
    readonly bool[] castState=new bool[2];
    MeshFilter shape;
    Material projector;
    ComputeBuffer parameters;
    BoxStudy room;
    Light point;
    int kernel;
    bool tour,animate,hud=true,showMap;
    float phase=ShotPhase,route,divider=.5f;
    WalkCamera eye;
    Vector3 lastMouse;
    ShadowCastingMode previousLamp;
    AmbientMode previousMode;
    Color previousAmbient;
    float previousReflections;
    RenderingPath previousPath;
    bool ready,roomCaptured;

    void OnEnable()
    {
        if(!Application.isPlaying) return;
        Initialize();
        // Build layouts during loading, outside interactive mode switches.
        for(int i=0;i<fields.Length;i++) if(i!=1) { Select(i);Paint(); }
        Select(1);
        if(visibility){jumps=true;Pose(Detail,45f/360);Paint();}
        else if(blend){Replay();Paint();}
    }

    bool street;
    internal void Initialize(bool street=false)
    {
        if(ready) return;
        this.street=street;
        Game=GetComponent<NativeLighting>();
        room=GetComponent<BoxStudy>();
        if(Game.enabled || !weights || weights.bytes.Length!=492*4 || !network || !standard || !fixture || !project)
            throw new InvalidOperationException("Check the 11_City scene bindings.");
        Game.Initialize();
        ready=true;
        try { CreateCity(); }
        catch { Release(); throw; }
    }

    void CreateCity()
    {
        kernel=network.FindKernel("PaintCity");
        var flat=new float[492];
        Buffer.BlockCopy(weights.bytes,0,flat,0,weights.bytes.Length);
        var packed=new Vector4[123];
        for(int i=0;i<packed.Length;i++) packed[i]=new Vector4(flat[4*i],flat[4*i+1],flat[4*i+2],flat[4*i+3]);
        parameters=new ComputeBuffer(packed.Length,16);
        parameters.SetData(packed);
        projector=new Material(project){hideFlags=HideFlags.HideAndDontSave};
        var instance=new GameObject("11 | Receivers"){hideFlags=HideFlags.HideAndDontSave};
        shape=instance.AddComponent<MeshFilter>();
        objects[5]=instance.AddComponent<MeshRenderer>();
        objects[5].sharedMaterial=new Material(fixture){hideFlags=HideFlags.HideAndDontSave};
        for(int i=0;i<5;i++) objects[i]=room.surfaces[i];
        for(int i=0;i<6;i++)
        {
            original[i]=objects[i].sharedMaterial;
            native[i]=new Material(standard){hideFlags=HideFlags.HideAndDontSave};
            native[i].SetFloat("_Glossiness",0);
            native[i].color=i<5 ? original[i].color:new Color(.8f,.81f,.82f);
        }
        for(int i=0;i<2;i++)castState[i]=room.surfaces[5+i].enabled;
        var lamp=room.lamp.GetComponent<Renderer>();
        previousLamp=lamp.shadowCastingMode;
        previousMode=RenderSettings.ambientMode;
        previousAmbient=RenderSettings.ambientLight;
        previousReflections=RenderSettings.reflectionIntensity;
        previousPath=Game.Eye.renderingPath;
        roomCaptured=true;
        for(int i=0;i<2;i++)room.surfaces[5+i].enabled=false;
        lamp.shadowCastingMode=ShadowCastingMode.Off;
        Game.Eye.renderingPath=RenderingPath.Forward;
        point=new GameObject("11 | Unity reference"){hideFlags=HideFlags.HideAndDontSave}.AddComponent<Light>();
        point.enabled=false;
        point.type=LightType.Point;
        point.range=6;point.intensity=1.05f;
        point.renderMode=LightRenderMode.ForcePixel;
        point.shadows=LightShadows.Hard;
        point.shadowCustomResolution=1024;
        point.shadowNearPlane=.02f;point.shadowBias=.006f;point.shadowNormalBias=0;
        Select(1);
        Display(visibility?View.Visibility:View.Neural);
        Pose(Shot,ShotPhase);
        Paint();
    }

    internal void Select(int index)
    {
        if(fields[index]==null)
        {
            bool dense=index==2;
            fields[index]=new CityField(index==0 ? 0:dense ? 40:10,index==0 ? 0:dense ? 25:10,index==3 ? 204:101,street?(dense?5:2):0);
            if(visibility)sky[index]=new CityVisibility(fields[index],visibility);
            else if(blend)smooth[index]=new CityBlend(fields[index],blend);
        }
        SceneIndex=index;
        shape.sharedMesh=Field.mesh;
        BindMode();
    }
    void BindMode()
    {
        if(Mode==View.Visibility) BindTexture(Sky.light);
        else if(blend && (Mode==View.Neural || (visibility && Mode==View.Coarse)))
        {
            if(Smooth==null)smooth[SceneIndex]=new CityBlend(Field,blend);
            BindTexture(Smooth.light);
        }
        else BindTexture(Field.light);
    }
    internal void BindTexture(RenderTexture rt,Vector4? layout=null)
    {
        foreach(var m in original)
        {
            m.SetTexture("_CityDirect",rt);
            m.SetVector("_CityLayout",layout??Field.layout);
        }
    }

    internal void Display(View mode,float split=.5f)
    {
        bool reference=mode==View.Unity;
        if(reference!=(Mode==View.Unity))
        {
            RenderSettings.ambientMode=reference ? AmbientMode.Flat:previousMode;
            RenderSettings.ambientLight=reference ? new Color(.18f,.18f,.18f):previousAmbient;
            RenderSettings.reflectionIntensity=reference ? 0:previousReflections;
        }
        Mode=mode;
        if(blend) BindMode();
        if(point)point.enabled=reference;
        divider=split;
        for(int i=0;i<objects.Length;i++)
        {
            // The editor can remove a transient renderer before OnDisable.
            if(!objects[i] || !original[i])continue;
            objects[i].sharedMaterial=reference ? native[i]:original[i];
            if(mode==View.Legacy && !blend) original[i].DisableKeyword("LAB_CITY");
            else original[i].EnableKeyword("LAB_CITY");
            original[i].SetFloat("_CityRaw",mode==View.Coarse && !visibility ? 1:0);
            original[i].SetFloat("_CitySplit",mode==View.Split ? divider:0);
        }
    }
    internal void Pose(WalkCamera view,float t)
    {
        eye=view;phase=t;
        Game.SetPose(view,t);
        point.transform.position=room.lamp.position-Vector3.up*.001f;
    }
    internal void Paint()
    {
        if(Mode==View.Unity) return;
        if(blend)
        {
            Game.PaintIndirect();
            if(Mode==View.Visibility)Sky.Paint(Panel,Power);
            else if(Mode==View.Neural || (visibility && Mode==View.Coarse))
                Smooth.Paint(parameters,projector,Panel,Power,Mode==View.Coarse);
            else PaintField();
            return;
        }
        if(Mode==View.Neural || Mode==View.Coarse) Game.PaintIndirect();
        else Game.Paint();
        if(Mode!=View.Legacy) PaintField();
    }
    internal void PaintField()=>Field.Paint(network,kernel,parameters,projector,Panel,Power);
    internal void ForceProjection()
    {
        Field.Project(projector);
        Sky?.Rebuild();
    }

    void Update()
    {
        if(!ready) return;
        for(int i=0;i<Names.Length;i++) if(Input.GetKeyDown(KeyCode.F1+i)) Select(i);
        for(int i=0;i<Labels.Length;i++) if(Input.GetKeyDown(KeyCode.Alpha1+i)) Display(Choice(i));
        if(Input.GetKeyDown(KeyCode.H)) hud=!hud;
        if(Input.GetKeyDown(KeyCode.V)) showMap=!showMap;
        if(Input.GetKeyDown(KeyCode.Space)) tour=!tour;
        if(Input.GetKeyDown(KeyCode.L)){jumps=false;animate=!animate;}
        if(visibility && Input.GetKeyDown(KeyCode.J)){jumps=false;Jump();}
        if(visibility && Input.GetKeyDown(KeyCode.B)){jumps=!jumps;animate=false;jumpTime=0;}
        if(blend && Input.GetKeyDown(KeyCode.G)) Replay();
        if(blend && Input.GetKeyDown(KeyCode.T)) slow=!slow;
        if(Input.GetKeyDown(KeyCode.R)){jumps=tour=animate=slow=false;route=0;Pose(Shot,ShotPhase);}
        float dt=Mathf.Min(.06f,Time.unscaledDeltaTime);
        if(jumps && (jumpTime+=dt)>=1.5f)Jump();
        if(animate) phase=Mathf.Repeat(phase+dt/(slow?24:6),1);
        Vector3 mouse=Input.mousePosition;
        if(Mode==View.Split)
        {
            float x=Mathf.Clamp01(mouse.x/Mathf.Max(1,Screen.width));
            if(x!=divider)
            {
                divider=x;
                foreach(var m in original) m.SetFloat("_CitySplit",x);
            }
        }
        bool turn=Input.GetMouseButton(1);
        int Axis(KeyCode a,KeyCode b)=>(Input.GetKey(a)?1:0)-(Input.GetKey(b)?1:0);
        var axes=new Vector3(Axis(KeyCode.D,KeyCode.A),Axis(KeyCode.E,KeyCode.Q),Axis(KeyCode.W,KeyCode.S));
        if(turn || axes.sqrMagnitude>0) tour=false;
        if(tour)
        {
            route=Mathf.Repeat(route+dt/StressStudy.Period,1);
            eye=StressStudy.Path(route);
        }
        else
        {
            if(turn && !Input.GetMouseButtonDown(1)) eye.Turn(new Vector2(mouse.x-lastMouse.x,lastMouse.y-mouse.y)*.16f);
            eye.position+=eye.rotation*axes.normalized*(dt*.82f);
        }
        lastMouse=mouse;
        Pose(eye,phase);
        Paint();
    }

    void OnGUI()
    {
        if(!ready || !hud) return;
        float w=Mathf.Min(Screen.width-16,visibility?920:blend?800:680);
        GUILayout.BeginArea(new Rect((Screen.width-w)*.5f,10,w,38),GUI.skin.box);
        GUILayout.BeginHorizontal();
        int i=GUILayout.Toolbar(SceneIndex,Names);
        if(i!=SceneIndex){Select(i); Paint();}
        if(visibility)
        {
            if(GUILayout.Button("J 单跳")){jumps=false;Jump();Paint();}
            bool nextJump=GUILayout.Toggle(jumps,"B 反复","Button");
            if(nextJump!=jumps){jumps=nextJump;animate=false;jumpTime=0;}
        }
        else if(blend)
        {
            if(GUILayout.Button("G 重看")){Replay();Paint();}
            slow=GUILayout.Toggle(slow,"T 慢放","Button");
        }
        if(GUILayout.Button(tour?"暂停":"漫游")) tour=!tour;
        animate=GUILayout.Toggle(animate,visibility?"L 连续":"L 灯光","Button");
        if(animate)jumps=false;
        GUILayout.EndHorizontal(); GUILayout.EndArea();
        GUILayout.BeginArea(new Rect((Screen.width-w)*.5f,Screen.height-78,w,72),GUI.skin.box);
        int current=visibility?Array.IndexOf(JumpViews,Mode):(int)Mode-1;
        int next=GUILayout.Toolbar(current,Labels);
        if(next!=current){Display(Choice(next));Paint();}
        if(visibility) GUILayout.Label($"  J 瞬移    B 反复    G 近景    R 全景    V 可见区域    H 隐藏    11.2 预计算 {Sky.Builds} 次    更新 {Sky.Updates} 次");
        else if(blend) GUILayout.Label($"  G 红墙回放    T {(slow?"¼×":"1×")}    R 全景    V 高度图    H 隐藏    11.1 灯位采样 {Smooth.Samples} 次    混合 {Smooth.Updates} 次");
        else GUILayout.Label($"  高度图 {Field.Draws} 次    阴影 {Field.Updates} 次    空格 漫游    V 高度图    R 原机位    H 隐藏");
        GUILayout.EndArea();
        if(showMap && visibility)Sky.DrawMap(Panel);
        else if(showMap && Field.Draws>0) GUI.DrawTexture(new Rect(12,56,192,192),Field.height,ScaleMode.ScaleToFit,false);
    }

    // Do not call Display during teardown. It binds lighting textures to
    // renderers that may already have been destroyed by the editor.
    void RestoreRoom()
    {
        if(!roomCaptured)return;
        roomCaptured=false;
        if(Mode==View.Unity)
        {
            RenderSettings.ambientMode=previousMode;
            RenderSettings.ambientLight=previousAmbient;
            RenderSettings.reflectionIntensity=previousReflections;
        }
        if(Game && Game.Eye)Game.Eye.renderingPath=previousPath;
        for(int i=0;i<5;i++)
            if(objects[i] && original[i] && objects[i].sharedMaterial==native[i])
                objects[i].sharedMaterial=original[i];
        if(!room)return;
        if(room.lamp && room.lamp.TryGetComponent<Renderer>(out var lamp))
            lamp.shadowCastingMode=previousLamp;
        for(int i=0;i<2;i++)
            if(room.surfaces[5+i])room.surfaces[5+i].enabled=castState[i];
    }

    void OnApplicationQuit()=>Release();
    void OnDisable()=>Release();
    internal void Release()
    {
        if(!ready)return;
        ready=false;
        // Destroy is deferred during play. A second study can draw this frame.
        if(objects[5])objects[5].enabled=false;
        if(point)point.enabled=false;
        try { RestoreRoom(); }
        finally
        {
            Mode=View.Legacy;
            if(shape)CityField.Discard(shape.gameObject);
            else if(objects[5])CityField.Discard(objects[5].gameObject);
            if(point)CityField.Discard(point.gameObject);
            shape=null;point=null;
            foreach(var m in native)CityField.Discard(m);
            CityField.Discard(original[5]);
            Array.Clear(objects,0,objects.Length);
            Array.Clear(original,0,original.Length);
            Array.Clear(native,0,native.Length);
            foreach(var table in sky)table?.Dispose();
            Array.Clear(sky,0,sky.Length);
            foreach(var grid in smooth)grid?.Dispose();
            Array.Clear(smooth,0,smooth.Length);
            foreach(var field in fields)field?.Dispose();
            Array.Clear(fields,0,fields.Length);
            parameters?.Dispose();parameters=null;
            CityField.Discard(projector);projector=null;
            Game.Release();
        }
    }
}
