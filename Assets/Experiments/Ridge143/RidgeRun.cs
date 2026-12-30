using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;

namespace Yuan.Ridge143
{
[RequireComponent(typeof(Camera))]
public sealed class RidgeRun:MonoBehaviour
{
#if UNITY_WEBGL && !UNITY_EDITOR
    [DllImport("__Internal")] static extern int RidgeTick();
    [DllImport("__Internal")] static extern float RidgeX();
    [DllImport("__Internal")] static extern void RidgeStart();
    [DllImport("__Internal")] static extern void RidgeEnd(int trees,int active,int switches,int reversals,float cpu,int overlaps,float plan);
#endif
    [SerializeField] Shader ridgeShader;
    Camera eye;
    RidgeField field;
    Material plain,protectedMat,edges;
    int mode=3,density=1,loaded=-1;
    float offset,phase;
    bool paused,mark,reset,hardEdges;
    int mask;
    float cpu;
    void Start()
    {
        eye=GetComponent<Camera>();
        eye.allowMSAA=eye.allowHDR=eye.useOcclusionCulling=false;
        eye.renderingPath=RenderingPath.Forward;
        eye.clearFlags=CameraClearFlags.SolidColor;
        eye.backgroundColor=Color.white;
        eye.nearClipPlane=500;eye.farClipPlane=1400;
        plain=new Material(ridgeShader);
        protectedMat=new Material(ridgeShader);
        protectedMat.EnableKeyword("KEEP_GAPS");
        edges=new Material(protectedMat){renderQueue=2001};
        edges.EnableKeyword("EDGE_COVERAGE");
        edges.SetInt("_Dst",(int)BlendMode.OneMinusSrcAlpha);
        Application.targetFrameRate=-1;
    }
    void Update()
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        int flags=RidgeTick();
        // Low two bits are playable modes. Extra passes are validation only.
        mode=(flags&128)!=0?4:(flags&256)!=0?5:flags&3;
        density=(flags>>2)&3;
        mark=(flags&16)!=0;mask=(flags&512)!=0?2:(flags&32)!=0?1:0;reset=(flags&64)!=0;
        hardEdges=(flags&1024)!=0;
        offset=RidgeX();
#else
        if(Input.GetKeyDown(KeyCode.T))mode=(mode+1)%4;
        if(Input.GetKeyDown(KeyCode.Alpha1))mode=0;
        if(Input.GetKeyDown(KeyCode.Alpha2))mode=1;
        if(Input.GetKeyDown(KeyCode.Alpha3))mode=2;
        if(Input.GetKeyDown(KeyCode.Alpha4))mode=3;
        if(Input.GetKeyDown(KeyCode.Space))paused=!paused;
        if(Input.GetKeyDown(KeyCode.F))mark=!mark;
        if(Input.GetKeyDown(KeyCode.UpArrow))density=Mathf.Min(2,density+1);
        if(Input.GetKeyDown(KeyCode.DownArrow))density=Mathf.Max(0,density-1);
        reset=Input.GetKeyDown(KeyCode.R);
        if(reset)phase=0;
        if(!paused)phase+=Time.deltaTime;
        offset=36*Mathf.Sin(phase*.45f);
#endif
        if(loaded!=density){
            field?.Dispose();
            field=new RidgeField(density);
            field.Bind(protectedMat);
            field.Bind(edges);
            loaded=density;
        }
        float x=RidgeField.Centre+offset;
        eye.transform.SetPositionAndRotation(new Vector3(x,RidgeField.Eye,0),Quaternion.identity);
        int w=eye.pixelWidth,h=eye.pixelHeight;
        if(w<=0||h<=0)return;
        // An off-axis lens keeps the horizontal profile axis parallel to world X.
        float focus=Mathf.Max(w*3.35f,h*4.3f);
        float near=eye.nearClipPlane,halfW=w*.5f*near/focus,halfH=h*.5f*near/focus;
        float cy=near*(42-RidgeField.Eye)/RidgeField.Distance;
        eye.projectionMatrix=Matrix4x4.Frustum(-halfW,halfW,cy-halfH,cy+halfH,near,eye.farClipPlane);
        double start=Time.realtimeSinceStartupAsDouble;
        field.Select(mode,x,w,focus,reset);
        cpu=(float)((Time.realtimeSinceStartupAsDouble-start)*1000);
        Material canopy=mode==0||mode==4?plain:
            mode==3&&mask==0&&!hardEdges?edges:protectedMat;
        plain.SetFloat("_Mask",mask);
        canopy.SetFloat("_Mask",mask);
        canopy.SetFloat("_Mark",mark&&mode!=0?1:0);
        Draw(field.Landscape,plain);
        Draw(mode==4?field.Reference():field.Merged,canopy);
    }
    void Draw(Mesh mesh,Material mat)
    {
        Graphics.DrawMesh(mesh,Matrix4x4.identity,mat,0,eye,0,null,ShadowCastingMode.Off,false,null,LightProbeUsage.Off);
    }
    void OnPreCull()
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        RidgeStart();
#endif
    }
    void OnPostRender()
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        if(field!=null)RidgeEnd(field.Trees,field.Protected,field.Switches,field.Reversals,cpu,
            mode==3?field.OverlapCount:0,field.PlanMs);
#endif
    }
    void OnDestroy()
    {
        field?.Dispose();
        if(plain)Destroy(plain);
        if(protectedMat)Destroy(protectedMat);
        if(edges)Destroy(edges);
    }
}
}
