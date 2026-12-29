using UnityEngine;
using System.Runtime.InteropServices;
using static UnityEngine.Mathf;

namespace Yuan.Valley141
{
[RequireComponent(typeof(Camera))]
public sealed class ForestRun:MonoBehaviour
{
#if UNITY_WEBGL && !UNITY_EDITOR
    [DllImport("__Internal")] static extern int ForestTick();
    [DllImport("__Internal")] static extern float ForestValue(int i);
    [DllImport("__Internal")] static extern void ForestBegin();
    [DllImport("__Internal")] static extern void ForestDone(int active,int trees,int collapsed,int crowns,int slots,float radius,float height,int instancing,int resident,int builds,int retired,int visited);
#endif
    [SerializeField] Shader landscapeShader, groveShader, shadeShader;
    Camera eye;
    ForestField grove;
    Scenery valley;
    readonly Plane[] planes=new Plane[6];
    int path=2,level=1,loaded=-1;bool test;
    bool bands,suspended;
    float clock,budget=.55f;
    Vector3 pos=new Vector3(1,5,108);
    float yaw=0,pitch=5;
    void Start(){
        Application.targetFrameRate=-1;
        QualitySettings.antiAliasing=0;QualitySettings.lodBias=1;
        QualitySettings.maximumLODLevel=0;QualitySettings.shadows=ShadowQuality.Disable;
        eye=GetComponent<Camera>();eye.allowHDR=eye.allowMSAA=false;
        eye.clearFlags=CameraClearFlags.SolidColor;eye.backgroundColor=new Color(.74f,.79f,.84f);
        eye.fieldOfView=60;eye.nearClipPlane=.16f;eye.farClipPlane=4100;
        eye.useOcclusionCulling=false;eye.renderingPath=RenderingPath.Forward;
        valley=new Scenery(landscapeShader, shadeShader);grove=new ForestField(groveShader, shadeShader);
    }
    void Update(){
#if UNITY_WEBGL && !UNITY_EDITOR
        int flags=ForestTick();suspended=flags<0;
        if(suspended){eye.cullingMask=0;eye.clearFlags=CameraClearFlags.Nothing;return;}
        eye.cullingMask=~0;eye.clearFlags=CameraClearFlags.SolidColor;
        path=flags&3;level=(flags>>2)&15;bands=(flags&64)!=0;test=(flags&128)!=0;
        clock=ForestValue(0);pos=new Vector3(ForestValue(1),ForestValue(2),ForestValue(3));
        yaw=ForestValue(4);pitch=ForestValue(5);budget=ForestValue(6);
#else
        clock+=Time.deltaTime;
        if(Input.GetKeyDown(KeyCode.T))path=(path+1)%3;
        if(Input.GetKeyDown(KeyCode.F))bands=!bands;
        if(Input.GetKeyDown(KeyCode.UpArrow))level=Min(level+1,ForestField.Loads.Length-1);
        if(Input.GetKeyDown(KeyCode.DownArrow))level=Max(level-1,0);
        if(Input.GetMouseButton(0)){yaw+=Input.GetAxis("Mouse X")*2;pitch=Clamp(pitch-Input.GetAxis("Mouse Y")*2,-70,82);}
        pos+=(Quaternion.Euler(0,yaw,0)*new Vector3(Input.GetAxisRaw("Horizontal"),0,Input.GetAxisRaw("Vertical"))+
          Vector3.up*((Input.GetKey(KeyCode.E)?1:0)-(Input.GetKey(KeyCode.Q)?1:0)))*Time.deltaTime*32;
#endif
        if(level!=loaded){
            int scale=ForestField.Extent(level);
            eye.farClipPlane=4100*scale;
            valley.SetExtent(scale);
        }
        float floor=Scenery.Hill(pos.x,pos.z)+1.8f;
        eye.transform.SetPositionAndRotation(new Vector3(pos.x,Max(floor,pos.y),pos.z),Quaternion.Euler(pitch,yaw,0));
        GeometryUtility.CalculateFrustumPlanes(eye,planes);
        Shader.SetGlobalFloat("_Clock",clock);
        valley.Draw(eye,clock,planes);
        grove.Render(eye,planes,path,level,bands,budget,test);
        if(loaded!=level){loaded=level;System.GC.Collect();}
    }
    void OnPreCull(){
#if UNITY_WEBGL && !UNITY_EDITOR
        if(!suspended)ForestBegin();
#endif
    }
    void OnPostRender(){
#if UNITY_WEBGL && !UNITY_EDITOR
        if(!suspended&&grove!=null)ForestDone(grove.Active,grove.Drawn,grove.Reduced,grove.Representations,grove.Expanded,
            grove.Radius,eye.transform.position.y,SystemInfo.supportsInstancing?1:0,grove.Resident,grove.Builds,grove.Evictions,grove.Visited);
#endif
    }
    void OnDestroy(){grove?.Dispose();valley?.Dispose();}
}
}
