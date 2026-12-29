using System;
using UnityEngine;

// 10. Normal MeshRenderers, native camera matrices and hardware depth.
// The disabled BoxStudy on this scene holds the original room bindings only.
[DisallowMultipleComponent, RequireComponent(typeof(BoxStudy))]
public sealed class NativeLighting : MonoBehaviour
{
    [SerializeField] Shader surfaceShader;
    [SerializeField] TextAsset regionWeights,shadowWeights;

    internal enum View { Direct=1, Full=2, Split=3, Normals=4 }
    internal View Display { get; private set; }=View.Full;
    internal int PaintCount { get; private set; }
    internal bool Ready => atlas!=null;
    internal Camera Eye { get; private set; }

    SurfaceAtlas atlas;
    EdgeStudy edges;
    StressStudy stress;
    BoxStudy study;
    MeshFilter ball;
    Mesh standard, sphere;
    readonly Renderer[] objects=new Renderer[8];
    readonly Material[] original=new Material[8], materials=new Material[8];
    readonly Color[] paints=new Color[7];
    Vector3 lastBall,lastLamp;
    float power=float.NaN, divider=.5f;

    void OnEnable()
    {
        if (Application.isPlaying) Initialize();
    }

    internal void Initialize()
    {
        if (Ready) return;
        study=GetComponent<BoxStudy>();
        edges=GetComponent<EdgeStudy>();
        stress=GetComponent<StressStudy>();
        Eye=GetComponent<Camera>();
        if (study.enabled || !study.shader || !surfaceShader || !surfaceShader.isSupported ||
            !SystemInfo.supportsComputeShaders || study.surfaces.Length!=7)
            throw new InvalidOperationException("Check the 10_Native scene bindings and GPU support.");
        try
        {
            atlas=new SurfaceAtlas(study,SurfaceAtlas.Side,true,true,regionWeights,shadowWeights);
            Array.Copy(study.surfaces,objects,7);
            objects[7]=study.lamp.GetComponent<Renderer>();
            ball=objects[6].GetComponent<MeshFilter>();
            standard=ball.sharedMesh;
            sphere=CreateSphere();
            ball.sharedMesh=sphere;
            for (int i=0;i<objects.Length;i++)
            {
                original[i]=objects[i].sharedMaterial;
                var m=materials[i]=new Material(surfaceShader) { hideFlags=HideFlags.HideAndDontSave };
                m.color=original[i].color;
                m.SetFloat("_Surface",i);
                if (edges) m.EnableKeyword("LAB_EDGE_IDS");
                m.SetTexture("_Atlas",atlas.grid);
                objects[i].sharedMaterial=m;
            }
            PaintCount=0;
            power=float.NaN;
            Select(View.Full);
            ResetView(true);
            Paint();
        }
        catch { Release(); throw; }
    }

    bool cachedIndirectOnly;
    internal void Paint(bool force=false)=>PaintRoom(force,false);
    // 11 supplies direct lighting separately. Avoid running the old shadow
    // network on every lamp change when no legacy comparison is visible.
    internal void PaintIndirect()=>PaintRoom(false,true);
    void PaintRoom(bool force,bool indirectOnly)
    {
        bool dirty=force || cachedIndirectOnly!=indirectOnly || power!=study.emission || !lastBall.Equals(ball.transform.position) ||
            !lastLamp.Equals(study.lamp.position);
        for(int i=0;i<7;i++)
        {
            Color paint=materials[i].color;
            if (!paints[i].Equals(paint)) dirty=true;
            paints[i]=paint;
        }
        if (!atlas.grid.IsCreated())
        {
            if (!atlas.grid.Create()) throw new InvalidOperationException("Lost native light atlas.");
            dirty=true;
        }
        if (!dirty) return;
        study.UploadScene();
        study.shader.SetInt("GridSize",SurfaceAtlas.Side);
        study.shader.SetInt("Mode",indirectOnly ? 2:1);
        atlas.Encode();
        atlas.Shade();
        cachedIndirectOnly=indirectOnly;
        PaintCount++;
        lastBall=ball.transform.position;
        lastLamp=study.lamp.position;
        power=study.emission;
        for (int i=0;i<7;i++) materials[i].SetVector("_Albedo",paints[i].linear);
        materials[7].SetFloat("_Power",power);
    }

    internal void Select(View mode,float split=.5f)
    {
        Display=mode;
        divider=Mathf.Clamp01(split);
        foreach (var m in materials)
        {
            m.SetFloat("_Display",(float)mode);
            m.SetFloat("_Divider",divider);
        }
    }

    internal void SetPose(WalkCamera view,float phase)
    {
        cameraPose=view;
        lightPhase=phase;
        WalkCamera.Pose(phase,out var l,out var s);
        study.lamp.position=new Vector3(l.x,study.lamp.position.y,l.y);
        ball.transform.position=new Vector3(s.x,ball.transform.position.y,s.y);
        transform.SetPositionAndRotation(view.position,view.rotation);
        Eye.fieldOfView=view.fov;
    }

    // A regular UV sphere, with a duplicated seam and the same orientation as
    // surfacePoint(7). Interpolation is done by the rasterizer, not ray tests.
    static Mesh CreateSphere()
    {
        const int slices=160,rings=80,stride=slices+1;
        var positions=new Vector3[stride*(rings+1)];
        var normals=new Vector3[positions.Length];
        var uv=new Vector2[positions.Length];
        var triangles=new int[6*slices*(rings-1)];
        int t=0;
        for (int y=0;y<=rings;y++)
        for (int x=0;x<=slices;x++)
        {
            int k=y*stride+x;
            uv[k]=new Vector2((float)x/slices,(float)y/rings);
            float a=(x==slices ? -1:2*uv[k].x-1)*Mathf.PI;
            float b=(uv[k].y-.5f)*Mathf.PI;
            float r=y==0 || y==rings ? 0:Mathf.Cos(b);
            normals[k]=new Vector3(Mathf.Sin(a)*r,Mathf.Sin(b),-Mathf.Cos(a)*r);
            positions[k]=normals[k]*.5f;
            if (x==slices || y==rings) continue;
            if(y>0) { triangles[t++]=k; triangles[t++]=k+stride; triangles[t++]=k+1; }
            if(y+1<rings) { triangles[t++]=k+1; triangles[t++]=k+stride; triangles[t++]=k+stride+1; }
        }
        var mesh=new Mesh {name="Light Lab sphere",hideFlags=HideFlags.HideAndDontSave,
            vertices=positions,normals=normals,uv=uv,triangles=triangles};
        mesh.UploadMeshData(true);
        return mesh;
    }

    void OnDisable() => Release();

    static void Discard(UnityEngine.Object item)
    {
        if (Application.isPlaying) Destroy(item);
        else DestroyImmediate(item);
    }
    internal void Release()
    {
        if (ball && sphere && ball.sharedMesh==sphere) ball.sharedMesh=standard;
        if (sphere) Discard(sphere);
        sphere=null;
        for (int i=0;i<materials.Length;i++)
        {
            if (!materials[i]) continue;
            if (objects[i] && objects[i].sharedMaterial==materials[i]) objects[i].sharedMaterial=original[i];
            Discard(materials[i]);
            materials[i]=null;
        }
        atlas?.Dispose();
        atlas=null;
    }

    WalkCamera cameraPose;
    float route,lightPhase;
    bool tour=true,animate,showHud=true;
    Vector3 lastMouse;
    void ResetView(bool play)
    {
        route=0;
        tour=play;
        animate=false;
        SetPose(WalkCamera.Home,0);
    }

    static int Axis(KeyCode plus,KeyCode minus) => (Input.GetKey(plus) ? 1:0)-(Input.GetKey(minus) ? 1:0);
    void Update()
    {
        if (!Ready) return;
        if (Input.GetKeyDown(KeyCode.H)) showHud=!showHud;
        if (Input.GetKeyDown(KeyCode.Space)) tour=!tour;
        if (Input.GetKeyDown(KeyCode.L)) animate=!animate;
        if (Input.GetKeyDown(KeyCode.R)) ResetView(false);
        if (Input.GetKeyDown(KeyCode.G)) { ResetView(false); lightPhase=147.75f/360; }
        if (!edges)
        {
            if (Input.GetKeyDown(KeyCode.Alpha1)) Select(View.Direct);
            if (Input.GetKeyDown(KeyCode.Alpha2)) Select(View.Full);
            if (Input.GetKeyDown(KeyCode.Alpha3)) Select(View.Split);
            if (Input.GetKeyDown(KeyCode.Alpha4)) Select(View.Normals);
        }
        float dt=Mathf.Min(.06f,Time.unscaledDeltaTime);
        if (animate) lightPhase=Mathf.Repeat(lightPhase+dt/6,1);
        Vector3 mouse=Input.mousePosition;
        if (Display==View.Split)
        {
            float x=Mathf.Clamp(mouse.x/Mathf.Max(1,Screen.width),.01f,.99f);
            if (x!=divider) Select(View.Split,x);
        }
        Vector3 axes=new Vector3(Axis(KeyCode.D,KeyCode.A),Axis(KeyCode.E,KeyCode.Q),Axis(KeyCode.W,KeyCode.S));
        float wheel=Input.mouseScrollDelta.y;
        bool turn=Input.GetMouseButton(1);
        if (turn || axes.sqrMagnitude>0 || wheel!=0) tour=false;
        if (tour)
        {
            bool test=stress && stress.isActiveAndEnabled;
            route=Mathf.Repeat(route+dt/(test ? stress.Seconds:WalkCamera.Seconds),1);
            cameraPose=test ? StressStudy.Path(route):WalkCamera.Tour(route);
        }
        else
        {
            if (turn && !Input.GetMouseButtonDown(1))
                cameraPose.Turn(new Vector2(mouse.x-lastMouse.x,lastMouse.y-mouse.y)*.16f);
            var delta=cameraPose.rotation*new Vector3(axes.x,0,axes.z)+Vector3.up*axes.y;
            float speed=Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift) ? 2:.78f;
            cameraPose.Move(delta.normalized*(speed*dt)+cameraPose.rotation*Vector3.forward*(wheel*.1f),study,lightPhase);
        }
        lastMouse=mouse;
        SetPose(cameraPose,lightPhase);
    }
    void LateUpdate()
    {
        if (Ready) Paint();
    }

    void OnGUI()
    {
        if (!showHud || !Ready) return;
        if (stress && stress.isActiveAndEnabled) stress.DrawPanel();
        if (edges) { edges.DrawPanel(ref tour,ref animate); return; }
        float width=Mathf.Min(610,Screen.width-24);
        GUILayout.BeginArea(new Rect((Screen.width-width)*.5f,Screen.height-71,width,62),GUI.skin.box);
        GUILayout.BeginHorizontal();
        if (GUILayout.Toggle(Display==View.Direct,"1  直接光","Button") && Display!=View.Direct) Select(View.Direct);
        if (GUILayout.Toggle(Display==View.Full,"2  完整光照","Button") && Display!=View.Full) Select(View.Full);
        if (GUILayout.Toggle(Display==View.Split,"3  左右对照","Button") && Display!=View.Split) Select(View.Split);
        if (GUILayout.Toggle(Display==View.Normals,"4  法线","Button") && Display!=View.Normals) Select(View.Normals);
        if (GUILayout.Button(tour ? "暂停漫游":"自动漫游")) tour=!tour;
        animate=GUILayout.Toggle(animate,"L  灯球运动","Button");
        GUILayout.EndHorizontal();
        GUILayout.Label($"  光照更新 {PaintCount} 次    ·    WASD 移动    右键转向    Q/E 升降    R 复位    H 隐藏");
        GUILayout.EndArea();
    }
}
