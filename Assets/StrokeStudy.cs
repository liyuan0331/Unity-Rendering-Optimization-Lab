using System;
using UnityEngine;

// 12.3. All paths see the same endpoints. Only the pixel footprint changes.
[RequireComponent(typeof(Camera)),DisallowMultipleComponent]
public sealed class StrokeStudy : MonoBehaviour
{
    [SerializeField] Shader stroke,canvas;
    internal enum Path { Raw, Msaa, Area, Brush, Reference, Split }
    static readonly string[] Shots={"F1  平移","F2  斜线","F3  旋转","F4  斜拉桥"};
    static readonly string[] Options={"1  单采样","2  MSAA 4×","3  面积","4  笔触","5  参考","6  左右"};
    static readonly float[] Widths={.25f,.5f,.75f,1,1.5f,2};
    internal int Shot {get;private set;}=3;
    internal int Index {get;private set;}
    internal float Width {get=>width;set{width=value;dirty=true;}}
    float width=.5f;
    internal bool Playing {get;private set;}=true;
    internal Path View {get;private set;}=Path.Brush;
    internal Path Left {get;private set;}=Path.Msaa;
    readonly Mesh[] lines=new Mesh[4];
    Mesh bridge;
    Material ink,screen;
    RenderTexture result,other,msaa,big;
    Vector2 angle,pan;
    float zoom=1;
    int factor;
    bool hidden,dirty=true;
    double next;

    void OnEnable(){if(Application.isPlaying)Initialize();}
    internal void Initialize()
    {
        if(ink)return;
        if(!stroke || !canvas || !stroke.isSupported || !canvas.isSupported)
            throw new InvalidOperationException("Check 12.3 scene shader bindings.");
        try
        {
            ink=new Material(stroke){hideFlags=HideFlags.HideAndDontSave};
            screen=new Material(canvas){hideFlags=HideFlags.HideAndDontSave};
            for(int i=0;i<lines.Length;i++)lines[i]=StrokeGeometry.Lines(i);
            bridge=StrokeGeometry.Bridge();dirty=true;
        }
        catch {Release();throw;}
    }
    internal void Select(int shot)
    {
        if(Shot==shot)return;
        Shot=shot;ResetCamera();Pose(0);
    }
    internal void Pose(int index)
    {
        int count=Shot<2?384:720;
        Index=(index%count+count)%count;
        dirty=true;
    }
    internal void Choose(Path path)
    {
        if(View==path)return;
        View=path;dirty=true;
        if(path==Path.Reference)Playing=false;
        if(path!=Path.Split)Drop(ref other);
        if(path!=Path.Reference)Drop(ref big);
        if(path!=Path.Msaa && path!=Path.Split)Drop(ref msaa);
    }
    void ResetCamera(){angle=pan=Vector2.zero;zoom=1;dirty=true;}
    internal Matrix4x4 CameraMatrix(int w,int h)
    {
        const float distance=1800f;
        float phase=2*Mathf.PI*Index/720;
        float sway=Shot==3?Mathf.Sin(phase):0;
        var turn=Quaternion.Euler(angle.y,angle.x+5*sway,Shot==2?Index*.5f:0);
        var view=Matrix4x4.Translate(new Vector3(-pan.x+48*sway,-pan.y,distance*zoom))*
            Matrix4x4.Rotate(turn);
        float fov=2*Mathf.Atan(360/distance)*Mathf.Rad2Deg;
        var p=Matrix4x4.Perspective(fov,(float)w/h,10,6000);
        if(Shot<2)
        {
            // Start exactly on a pixel centre, travel 1/32 px per step.
            float drift=Mathf.PingPong(Index,192)/32f;
            p.m02=-2*(Shot==0?drift+(w%2==0?.5f:0):0)/w;
            p.m12=Shot==1?-2*drift/h:0;
        }
        return GL.GetGPUProjectionMatrix(p,true)*Matrix4x4.Scale(new Vector3(1,1,-1))*view;
    }
    void Submit(Mesh mesh,int pass)
    {
        if(!ink.SetPass(pass))throw new InvalidOperationException("Stroke shader unavailable");
        Graphics.DrawMeshNow(mesh,Matrix4x4.identity);
    }
    // Draws directly into the output for each of the single-sample modes.
    internal void Draw(RenderTexture rt,Path path,int w,int h,bool includeLines=true,bool includeBridge=true)
    {
        bool soft=path==Path.Area || path==Path.Brush;
        if(path==Path.Brush)ink.EnableKeyword("LAB_STROKE");else ink.DisableKeyword("LAB_STROKE");
        ink.SetMatrix("_VP",CameraMatrix(w,h));
        ink.SetVector("_Screen",new Vector4(w*.5f,h*.5f,Width,soft?(path==Path.Brush?1.5f:.71f):0));
        var old=RenderTexture.active;
        try
        {
            RenderTexture.active=rt;
            GL.Clear(true,true,new Color32(15,28,40,255));
            if(Shot==3 && includeBridge)Submit(bridge,0);
            if(includeLines)Submit(lines[Shot],soft?2:1);
        }
        finally { RenderTexture.active=old; }
    }
    static void Drop(ref RenderTexture rt)
    {
        if(!rt)return;
        if(RenderTexture.active==rt)RenderTexture.active=null;
        rt.Release();CityField.Discard(rt);rt=null;
    }
    void Free(){Drop(ref result);Drop(ref other);Drop(ref msaa);Drop(ref big);}
    internal static int Scale(int w,int h)
    {
        int limit=SystemInfo.maxTextureSize;
        int n=8;
        while(n>1 && (n*w>limit || n*h>limit || (long)n*n*w*h>60000000))n--;
        return n;
    }
    internal void Render(RenderTexture rt,Path path)
    {
        int w=rt.width,h=rt.height;
        if(path==Path.Msaa)
        {
            if(msaa && (msaa.width!=w || msaa.height!=h))Drop(ref msaa);
            if(!msaa)
            {
                var desc=rt.descriptor;
                desc.msaaSamples=4;desc.bindMS=true;
                msaa=new RenderTexture(desc){hideFlags=HideFlags.HideAndDontSave};
                if(!msaa.Create() || msaa.antiAliasing!=4)
                {
                    Drop(ref msaa);throw new NotSupportedException("4x MSAA is unavailable.");
                }
            }
            Draw(msaa,path,w,h);
            msaa.ResolveAntiAliasedSurface(rt);
        }
        else if(path==Path.Reference)
        {
            factor=Scale(w,h);
            if(big && (big.width!=w*factor || big.height!=h*factor))Drop(ref big);
            if(!big)big=CanvasStudy.Target(w*factor,h*factor);
            Draw(big,Path.Raw,w,h);
            screen.SetVector("_Lens",new Vector4(0,0,1,factor));
            Graphics.Blit(big,rt,screen,2);
        }
        else Draw(rt,path,w,h);
    }
    internal RenderTexture Frame(int w,int h)
    {
        if(!result || result.width!=w || result.height!=h)
        {
            Free();result=CanvasStudy.Target(w,h);dirty=true;
        }
        if(!dirty)return result;
        if(View==Path.Split)
        {
            if(!other)other=CanvasStudy.Target(w,h);
            Render(other,Left);Render(result,Path.Brush);
        }
        else Render(result,View);
        if(View==Path.Reference && !Playing)Drop(ref big);
        dirty=false;
        return result;
    }
    void OnRenderImage(RenderTexture src,RenderTexture dst)
    {
        if(!ink){Graphics.Blit(src,dst);return;}
        var rt=Frame(src.width,src.height);
        float x=Mathf.Clamp01(Input.mousePosition.x/Mathf.Max(1,Screen.width));
        float y=Mathf.Clamp01(Input.mousePosition.y/Mathf.Max(1,Screen.height));
        bool inspect=Input.GetKey(KeyCode.Z);
        screen.SetVector("_Lens",new Vector4(x,y,inspect?8:1,0));
        screen.SetFloat("_Split",View==Path.Split?(inspect?.5f:x):-1);
        screen.SetTexture("_Original",View==Path.Split?other:rt);
        Graphics.Blit(rt,dst,screen,1);
    }
    void SetWidth(int dir)
    {
        Width=Widths[Mathf.Clamp(Array.IndexOf(Widths,Width)+dir,0,Widths.Length-1)];
    }
    void Update()
    {
        if(!ink)return;
        for(int i=0;i<Shots.Length;i++)if(Input.GetKeyDown(KeyCode.F1+i))Select(i);
        for(int i=0;i<Options.Length;i++)if(Input.GetKeyDown(KeyCode.Alpha1+i))Choose((Path)i);
        if(Input.GetKeyDown(KeyCode.H))hidden=!hidden;
        if(Input.GetKeyDown(KeyCode.C)){Left=(Path)(((int)Left+1)%3);Choose(Path.Split);dirty=true;}
        if(Input.GetKeyDown(KeyCode.Space))Playing=!Playing;
        if(Input.GetKeyDown(KeyCode.LeftBracket))SetWidth(-1);
        if(Input.GetKeyDown(KeyCode.RightBracket))SetWidth(1);
        if(Input.GetKeyDown(KeyCode.R)){Playing=false;ResetCamera();Pose(0);}
        int step=(Input.GetKeyDown(KeyCode.RightArrow)?1:0)-(Input.GetKeyDown(KeyCode.LeftArrow)?1:0);
        if(step!=0){Playing=false;Pose(Index+step);}
        float wheel=Input.mouseScrollDelta.y;
        if(wheel!=0){zoom=Mathf.Clamp(zoom-wheel*.075f,.72f,1.36f);dirty=true;}
        if(Input.GetMouseButton(1))
        {
            angle.x=Mathf.Clamp(angle.x+Input.GetAxisRaw("Mouse X")*2,-23,23);
            angle.y=Mathf.Clamp(angle.y-Input.GetAxisRaw("Mouse Y")*2,-15,15);dirty=true;
        }
        var move=new Vector2((Input.GetKey(KeyCode.D)?1:0)-(Input.GetKey(KeyCode.A)?1:0),
            (Input.GetKey(KeyCode.W)?1:0)-(Input.GetKey(KeyCode.S)?1:0));
        if(move!=Vector2.zero){pan=Vector2.ClampMagnitude(pan+move*Time.unscaledDeltaTime*250,400);dirty=true;}
        if(Playing && Time.unscaledTimeAsDouble>=next)
        {
            Pose(Index+1);next=Time.unscaledTimeAsDouble+1.0/30;
        }
    }
    // Magnify existing texels only. The marker is the intended centre and
    // stays visible even when the single-sample line is completely absent.
    void Loupe(RenderTexture tex,float x,string label)
    {
        if(!tex)return;
        const int pitch=16,span=14;
        float y=(Screen.height-90)/2f;
        int first=tex.width/2-4;
        GUI.Box(new Rect(x-8,y-31,span*pitch+16,129),"");
        GUI.Label(new Rect(x,y-26,233,24),label+"    /    16×");
        GUI.DrawTextureWithTexCoords(new Rect(x,y,pitch*span,80),tex,
            new Rect((float)first/tex.width,.5f-2f/tex.height,(float)span/tex.width,5f/tex.height));
        var old=GUI.color;
        GUI.color=new Color(.64f,.87f,.95f,.14f);
        for(int i=0;i<=span;i++)GUI.DrawTexture(new Rect(x+pitch*i,y,1,80),Texture2D.whiteTexture);
        GUI.color=new Color(1,.65f,.26f);
        GUI.DrawTexture(new Rect(x+pitch*(4.5f+Mathf.PingPong(Index,192)/32f)-1,y+80,2,9),Texture2D.whiteTexture);
        GUI.color=old;
    }
    void OnGUI()
    {
        if(hidden || !ink)return;
        float w=Mathf.Min(Screen.width-12,768),x=(Screen.width-w)/2;
        if(Shot==0 && Screen.width>=594 && Screen.height>=380 && pan==Vector2.zero && angle==Vector2.zero && !Input.GetKey(KeyCode.Z))
        {
            if(View==Path.Split)Loupe(other,Screen.width*.25f-112,Options[(int)Left]);
            Loupe(result,Screen.width*.75f-112,Options[(int)(View==Path.Split?Path.Brush:View)]);
        }
        GUILayout.BeginArea(new Rect(x,8,w,38),GUI.skin.box);
        GUILayout.BeginHorizontal();
        if(w>540)GUILayout.Label("  12.3   /   连续笔触",GUILayout.Width(132));
        Select(GUILayout.Toolbar(Shot,Shots));
        GUILayout.EndHorizontal();GUILayout.EndArea();
        GUILayout.BeginArea(new Rect(x,Screen.height-103,w,98),GUI.skin.box);
        Choose((Path)GUILayout.Toolbar((int)View,Options));
        GUILayout.BeginHorizontal();
        if(GUILayout.Button("－",GUILayout.Width(35)))SetWidth(-1);
        GUILayout.Label($" {Width:0.##} px",GUILayout.Width(60));
        if(GUILayout.Button("＋",GUILayout.Width(35)))SetWidth(1);
        if(GUILayout.Button(Playing?"暂停":"播放",GUILayout.Width(60)))Playing=!Playing;
        string mode=View==Path.Split?$"左 {Options[(int)Left].Substring(3)}   /   右 笔触    C 换左图":
            View==Path.Reference?$"参考 {factor} × {factor}  采样":Options[(int)View].Substring(3);
        GUILayout.Label($"  帧 {Index}    {mode}");
        GUILayout.EndHorizontal();
        GUILayout.Label("  空格 播停   ← → 逐帧   Z 放大   [ ] 线宽   右键 转动   WASD 平移   滚轮 缩放   R 复位   H 隐藏");
        GUILayout.EndArea();
    }
    void OnDisable()=>Release();
    void OnApplicationQuit()=>Release();
    internal void Release()
    {
        Free();
        foreach(var m in lines)CityField.Discard(m);
        Array.Clear(lines,0,lines.Length);
        CityField.Discard(bridge);bridge=null;
        CityField.Discard(ink);ink=null;
        CityField.Discard(screen);screen=null;
    }
}
