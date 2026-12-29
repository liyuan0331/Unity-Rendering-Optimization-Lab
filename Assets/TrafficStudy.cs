using System;
using UnityEngine;

// 11.3 runs the existing 11.2 component manually, so only one controller
// drives the camera, lamp and mesh lifetimes in this scene.
[RequireComponent(typeof(CityShadows)),DisallowMultipleComponent]
public sealed class TrafficStudy : MonoBehaviour
{
    [SerializeField] ComputeShader dynamicLight;
    [SerializeField] Shader surface;
    internal enum Pass { Off, Full, Local }
    internal enum Lens { Follow, Street, City }
    internal CityShadows City {get;private set;}
    internal RoadShadow Road {get;private set;}
    internal Mesh BodyMesh=>chassis;
    internal Mesh TireMesh=>wheel;
    internal Material Pavement=>pavement;
    internal Material VehiclePaint=>paint;
    internal Camera Eye=>City.Game.Eye;
    internal float Center {get;private set;}
    internal float Distance {get;private set;}
    internal Vector2 Location=>new Vector2(Distance,Center+.061f);
    internal const float Limit=.735f;
    internal const float LampStart=.135f;
    internal static float Position(float t)=>Limit*Mathf.Sin(2*Mathf.PI*t);
    internal static readonly string[] Cases={"F1 百栋","F2 千栋","F3 换布局"};
    static readonly string[] Methods={"1 无车影","2 整路重算","3 局部更新"};
    static readonly string[] Cameras={"4 跟车","5 路口","6 全景"};
    Material pavement,paint;
    Mesh lane,chassis,wheel;
    Transform rig,cab,road;
    readonly Transform[] tires=new Transform[4];
    int layout;
    Pass mode=Pass.Local;
    Lens lens=Lens.Follow;
    bool drive=true,lighting,debug,hidden,showCar=true;
    float phase,lamp=LampStart;
    bool ready;

    void OnEnable()
    {
        if(!Application.isPlaying)return;
        Initialize();
        for(int i=1;i<3;i++){Select(i);Present();}
        Select(0);Present();
    }
    Transform Model(string label,Transform parent,Mesh mesh,Material mat)
    {
        var o=new GameObject(label){hideFlags=HideFlags.HideAndDontSave};
        o.transform.SetParent(parent,false);
        o.AddComponent<MeshFilter>().sharedMesh=mesh;
        o.AddComponent<MeshRenderer>().sharedMaterial=mat;
        return o.transform;
    }
    internal void Initialize()
    {
        if(ready)return;
        City=GetComponent<CityShadows>();
        if(!City || City.enabled || !surface || !dynamicLight)throw new InvalidOperationException("Check 11.3 scene bindings.");
        City.Initialize(true);
        Road=new RoadShadow(dynamicLight);
        paint=new Material(surface){hideFlags=HideFlags.HideAndDontSave};
        pavement=new Material(paint){hideFlags=HideFlags.HideAndDontSave};
        pavement.SetFloat("_Road",1);
        pavement.SetTexture("_VehicleShadow",Road.texture);
        float h=RoadShadow.Half;
        lane=new Mesh{name="11.3 street",hideFlags=HideFlags.HideAndDontSave};
        lane.vertices=new[]{new Vector3(-1,0,-h),new Vector3(-1,0,h),new Vector3(1,0,h),new Vector3(1,0,-h)};
        lane.triangles=new[]{0,1,2,0,2,3};lane.RecalculateNormals();
        chassis=StreetCar.Chassis();wheel=StreetCar.Wheel();
        rig=new GameObject("11.3 | Avenue"){hideFlags=HideFlags.HideAndDontSave}.transform;
        road=Model("Street",rig,lane,pavement);cab=Model("Cab",rig,chassis,paint);
        for(int i=0;i<4;i++)
        {
            tires[i]=Model("Wheel",cab,wheel,paint);
            tires[i].localPosition=new Vector3(i<2?-.064f:.064f,.017f,i%2==0?-.039f:.039f);
        }
        ready=true;
        Select(0);Present();
    }
    internal void Select(int index)
    {
        layout=index;City.Select(index+1);
        var f=City.Field;
        Center=(2f*(f.nz/2)+f.streetRows)/(f.nz+f.streetRows)-1;
        road.position=new Vector3(0,.009f,Center);
        pavement.SetFloat("_Center",Center);
        foreach(var m in new[]{pavement,paint})
        {
            m.SetTexture("_CityDirect",City.Sky.light);
            m.SetVector("_CityLayout",f.layout);
        }
    }
    internal WalkCamera CameraAt(Lens view,float x)
    {
        var aim=new Vector3(x,.040f,Center+.057f);
        if(view==Lens.City)return WalkCamera.Look(new Vector3(.22f,2.1f,-1.34f),new Vector3(0,.07f,Center),46);
        if(view==Lens.Street)return WalkCamera.Look(new Vector3(.028f,.79f,Center-.115f),new Vector3(0,.035f,Center+.032f),45);
        return WalkCamera.Look(aim+new Vector3(.18f,.255f,-.22f),aim,42);
    }
    static Vector4 Region(RectInt a)=>new Vector4(a.xMin/(float)RoadShadow.W,a.yMin/(float)RoadShadow.H,
        a.xMax/(float)RoadShadow.W,a.yMax/(float)RoadShadow.H);
    internal void RenderState(float x,float light,Lens view,Pass method,bool visible=true,bool mark=false,bool force=false)
    {
        Distance=Mathf.Clamp(x,-Limit,Limit);
        var p=Location;
        bool draw=visible && method!=Pass.Off;
        if(cab.gameObject.activeSelf!=visible)cab.gameObject.SetActive(visible);
        cab.position=new Vector3(p.x,.009f,p.y);
        Quaternion rotation=Quaternion.AngleAxis(-Distance/.017f*Mathf.Rad2Deg,Vector3.forward);
        foreach(var tire in tires)tire.localRotation=rotation;
        City.Pose(CameraAt(view,Distance),light);
        City.Paint();
        paint.SetVector("_Panel",City.Panel);
        Road.Paint(City,p,Center,method==Pass.Full,draw,force);
        pavement.SetVector("_Paint",Region(Road.Primary));
        pavement.SetVector("_Erase",Region(Road.Erased));
        pavement.SetFloat("_Debug",mark?1:0);
    }
    void Present()=>RenderState(Position(phase),lamp,lens,mode,showCar,debug);
    void Update()
    {
        if(!ready)return;
        for(int i=0;i<3;i++)
        {
            if(Input.GetKeyDown(KeyCode.F1+i))Select(i);
            if(Input.GetKeyDown(KeyCode.Alpha1+i))mode=(Pass)i;
            if(Input.GetKeyDown(KeyCode.Alpha4+i))lens=(Lens)i;
        }
        if(Input.GetKeyDown(KeyCode.Space))drive=!drive;
        if(Input.GetKeyDown(KeyCode.L))lighting=!lighting;
        if(Input.GetKeyDown(KeyCode.V))debug=!debug;
        if(Input.GetKeyDown(KeyCode.H))hidden=!hidden;
        if(Input.GetKeyDown(KeyCode.C))showCar=!showCar;
        if(Input.GetKeyDown(KeyCode.J))
        {
            // Keep both places visible at the fixed street corner.
            float offset=lens==Lens.Street?.04f:.21f;
            drive=false;
            phase=Distance<0?offset:1-offset;
        }
        if(Input.GetKeyDown(KeyCode.R))
        {
            phase=0;lamp=LampStart;drive=lighting=debug=false;
            mode=Pass.Local;lens=Lens.Follow;showCar=true;
        }
        float dt=Mathf.Min(.06f,Time.unscaledDeltaTime);
        int step=(Input.GetKey(KeyCode.RightArrow)?1:0)-(Input.GetKey(KeyCode.LeftArrow)?1:0);
        if(step!=0)
        {
            drive=false;
            phase=Mathf.Asin(Mathf.Clamp((Distance+step*.34f*dt)/Limit,-1,1))/(2*Mathf.PI);
        }
        else if(drive)phase=Mathf.Repeat(phase+dt/12,1);
        if(lighting)lamp=Mathf.Repeat(lamp+dt/6,1);
        Present();
    }
    void OnGUI()
    {
        if(!ready || hidden)return;
        float w=Mathf.Min(900,Screen.width-16);
        GUILayout.BeginArea(new Rect((Screen.width-w)/2,8,w,40),GUI.skin.box);
        GUILayout.BeginHorizontal();
        int n=GUILayout.Toolbar(layout,Cases);
        if(n!=layout)Select(n);
        lens=(Lens)GUILayout.Toolbar((int)lens,Cameras);
        GUILayout.EndHorizontal();GUILayout.EndArea();
        GUILayout.BeginArea(new Rect((Screen.width-w)/2,Screen.height-78,w,72),GUI.skin.box);
        GUILayout.BeginHorizontal();
        mode=(Pass)GUILayout.Toolbar((int)mode,Methods);
        drive=GUILayout.Toggle(drive,"空格 行车","Button");
        lighting=GUILayout.Toggle(lighting,"L 灯光","Button");
        debug=GUILayout.Toggle(debug,"V 更新区","Button");
        GUILayout.EndHorizontal();
        GUILayout.Label($"  路面更新 {100f*Road.Work/(RoadShadow.W*RoadShadow.H):F1}%   楼群预计算 {City.Sky.Builds} 次   ← → 手动   J 瞬移   C 隐藏车   R 复位   H 界面");
        GUILayout.EndArea();
    }
    void OnApplicationQuit()=>Release();
    void OnDisable()=>Release();
    internal void Release()
    {
        if(!ready)return;
        ready=false;
        // A new camera can render before end-of-frame destruction runs.
        if(rig)
        {
            rig.gameObject.SetActive(false);
            CityField.Discard(rig.gameObject);
        }
        foreach(var o in new UnityEngine.Object[]{lane,chassis,wheel,paint,pavement})CityField.Discard(o);
        try { Road.Dispose(); }
        finally { City.Release(); }
    }
}
