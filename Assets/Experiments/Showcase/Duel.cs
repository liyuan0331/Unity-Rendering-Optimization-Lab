using System;
using UnityEngine.Rendering;
using UnityEngine;
using System.Runtime.InteropServices;

namespace Yuan.Showcase
{
// Compare the same motion and workload, switching only the rendering path.
// Both paths use the same scene, animation and materials.
[RequireComponent(typeof(Camera))]
public sealed class Duel:MonoBehaviour
{
    [SerializeField] Shader cityShader,carShader,roadShader,mistShader,zShader,mixShader,surfaceShader;
    [SerializeField] Shader paperShader,haloShader,skyShader;
    [SerializeField] Mesh cube;
    [SerializeField] Shader roadLightShader, lanternViewShader, lanternGlowShader;
    [SerializeField] TextAsset lampViews;
    LanternField sky;
    [SerializeField] Light point;
#if UNITY_WEBGL && !UNITY_EDITOR
    [DllImport("__Internal")] static extern int DuelTick();
    [DllImport("__Internal")] static extern int DuelStage();
    [DllImport("__Internal")] static extern void DuelBegin();
    [DllImport("__Internal")] static extern void DuelEnd(int n,int resources,int divisor,int layerPixels);
#else
    bool fast;
    int scene=2;
    int amount=10240;
#endif
    Camera eye;
    RenderTexture low;
    Material road,body,veil,over,depth,surface;
    Transform streetRoot,cab;
    Mesh cityMesh,chassis,wheel;
    Material city;
    Texture2D noise;
    readonly Transform[] tires=new Transform[4];
    const int MaxLights=6144, MaxSmoke=24576, Slots=64;
    Light[] bulbs;
    Vector4[] orbits;
    Mesh fog,batch;
    Material lightStamp;
    Matrix4x4[] blocks;
    int count=-1,mode=-1,scale,stage,divisor=1;
    int previousPath=-1;
    // 0 live, 1 clay, 2 sampling/LOD, 3 isolated shading, 4 final, 5 frozen.
    bool debugView;
    float mistScale=1;
    int smokeWidth;
    bool UseLayer=>scale!=0 && mode!=2 && count>0;
    const int FX=9, Z=10, Road=8, Projected=11, World=1;
    const int All=World|(1<<Road)|(1<<FX);
    Transform Draw(string id,Mesh mesh,Material mat,Vector3 position,Transform parent=null)
    {
        var o=new GameObject(id,typeof(MeshFilter),typeof(MeshRenderer));
        o.transform.SetParent(parent?parent:streetRoot,false);o.transform.localPosition=position;
        o.GetComponent<MeshFilter>().sharedMesh=mesh;
        var r=o.GetComponent<MeshRenderer>();r.sharedMaterial=mat;
        r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;r.receiveShadows=false;
        if(mat==veil)o.layer=FX;
        else if(mat==depth)o.layer=Z;
        else if(mat==surface)o.layer=Projected;
        else{
            if(mat==road)o.layer=Road;
            var proxy=Draw("Depth",mesh,depth,Vector3.zero,o.transform);
            if(mat==road){
                var properties=new MaterialPropertyBlock();
                properties.SetFloat("_IsRoad",1);
                proxy.GetComponent<MeshRenderer>().SetPropertyBlock(properties);
            }
        }
        return o.transform;
    }
    void Start()
    {
        Application.targetFrameRate=-1;
        QualitySettings.antiAliasing=0;
        QualitySettings.lodBias=1;
        QualitySettings.maximumLODLevel=0;
        QualitySettings.pixelLightCount=8; // Local bulbs are explicitly ForcePixel.
        var screen=GetComponent<Camera>();screen.cullingMask=0;screen.clearFlags=CameraClearFlags.Nothing;
        screen.allowHDR=screen.allowMSAA=false;
        eye=new GameObject("Forward").AddComponent<Camera>();eye.enabled=false;
        eye.allowHDR=eye.allowMSAA=false;eye.renderingPath=RenderingPath.Forward;
        eye.nearClipPlane=.012f;eye.farClipPlane=16;eye.aspect=16f/9f;eye.fieldOfView=39;
        eye.clearFlags=CameraClearFlags.SolidColor;eye.useOcclusionCulling=false;
    }
    void CreateStreet()
    {
        streetRoot=new GameObject("Street").transform;
        depth=new Material(zShader);over=new Material(mixShader);veil=new Material(mistShader);
        surface=new Material(surfaceShader);road=new Material(roadShader);body=new Material(carShader);
        noise=new Texture2D(128,128,TextureFormat.RGBA32,true,true);
        var pixels=new Color32[128*128];var rng=new System.Random(1881);
        for(int i=0;i<pixels.Length;i++)
            pixels[i]=new Color32((byte)rng.Next(256),(byte)rng.Next(256),(byte)rng.Next(256),(byte)rng.Next(256));
        noise.SetPixels32(pixels);noise.Apply(true,true);noise.wrapMode=TextureWrapMode.Repeat;
        veil.SetTexture("_Noise",noise);road.SetTexture("_Noise",noise);
        cityMesh=WebCity.CityMesh(10,10,101,2);
        city=new Material(cityShader);
        Draw("City",cityMesh,city,Vector3.zero);
        var lane=Draw("Wet road",cube,road,new Vector3(0,.0085f,0));lane.localScale=new Vector3(2,.001f,.32f);
        Draw("Road composite",cube,surface,Vector3.zero,lane);
        chassis=StreetCar.Chassis();
        cab=Draw("Cab",chassis,body,Vector3.zero);
        wheel=StreetCar.Wheel();
        for(int i=0;i<4;i++)tires[i]=Draw("Wheel",wheel,body,new Vector3(i<2?-.064f:.064f,.017f,i%2==0?-.039f:.039f),cab);
    }
    void ReleaseStreet()
    {
        // The serialized cube, light template and shaders belong to the scene.
        // Only destroy assets generated for the street, including shared meshes.
        Free();
        if(streetRoot){
            streetRoot.gameObject.SetActive(false);
            Destroy(streetRoot.gameObject);
        }
        streetRoot=cab=null;
        Array.Clear(tires,0,tires.Length);
        Destroy(cityMesh);Destroy(chassis);Destroy(wheel);Destroy(noise);
        cityMesh=chassis=wheel=null;noise=null;
        Destroy(city);Destroy(road);Destroy(body);Destroy(veil);
        Destroy(over);Destroy(depth);Destroy(surface);
        city=road=body=veil=over=depth=surface=null;
        debugView=false;
    }
    // Same sequence as Mist.shader. Native stores the seed per vertex,
    // the instanced path reconstructs it from the particle number.
    static float SmokeSeed(uint id)
    {
        unchecked{
            uint x=id+941u;
            x^=x>>16; x*=0x7feb352du;
            x^=x>>15; x*=0x846ca68bu;
            x^=x>>16;
            return (x & 0x00ffffffu)*(1f/16777216f);
        }
    }
    static Mesh Quads(int n,bool expanded)
    {
        var mesh=new Mesh{name=expanded?"Individual steam":"Shared street quads"};
        // Write the final GPU layout once without creating large scratch
        // arrays that raise the managed heap high-water mark on every resize.
        bool wide=n*4>65535;
        var buffers=Mesh.AllocateWritableMeshData(1);
        var data=buffers[0];
        var pos=new VertexAttributeDescriptor(VertexAttribute.Position);
        if(expanded)data.SetVertexBufferParams(n*4,pos,
            new VertexAttributeDescriptor(VertexAttribute.TexCoord0,VertexAttributeFormat.Float32,4,1));
        else data.SetVertexBufferParams(n*4,pos);
        data.SetIndexBufferParams(n*6,wide?IndexFormat.UInt32:IndexFormat.UInt16);
        var corners=data.GetVertexData<Vector3>(0);
        var seeds=expanded?data.GetVertexData<Vector4>(1):default;
        var small=wide?default:data.GetIndexData<ushort>();
        var large=wide?data.GetIndexData<int>():default;
        for(int i=0;i<n;i++){
            int v=4*i,k=6*i;
            Vector4 seed=default;
            if(expanded){
                uint p=(uint)v;
                seed=new Vector4(SmokeSeed(p),SmokeSeed(p+1),SmokeSeed(p+2),SmokeSeed(p+3));
            }
            for(int j=0;j<4;j++){
                corners[v+j]=new Vector3(j==1||j==2?1:-1,j>1?1:-1,expanded?0:i);
                if(expanded)seeds[v+j]=seed;
            }
            for(int j=0;j<6;j++){
                int index=v+(j<3?j:j==3?0:j-2);
                if(wide)large[k+j]=index;
                else small[k+j]=(ushort)index;
            }
        }
        data.subMeshCount=1;
        data.SetSubMesh(0,new SubMeshDescriptor(0,n*6));
        Mesh.ApplyAndDisposeWritableMeshData(buffers,mesh);
        mesh.bounds=new Bounds(Vector3.zero,Vector3.one*8);
        mesh.UploadMeshData(true);
        return mesh;
    }
    void ResizeLights(int size)
    {
        int old=bulbs?.Length??0;
        if(old==size)return;
        for(int i=size;i<old;i++){
            bulbs[i].enabled=false;
            Destroy(bulbs[i].gameObject);
        }
        if(size==0){bulbs=null;orbits=null;return;}
        Array.Resize(ref bulbs,size);Array.Resize(ref orbits,size);
        for(int i=old;i<size;i++){
            var l=bulbs[i]=Instantiate(point);
            float hue=Fraction(i*.618034f);
            l.color=hue>.5f?new Color(1f,.177f,.047f):new Color(.1f,.58f,1f);
            orbits[i]=new Vector4(Fraction(i*.41421356f+.5f),Fraction(i*.732051f),hue,6.2831853f*Fraction(i*.1863f));
            l.gameObject.SetActive(true);
        }
        float brightness=Intensity(size);
        for(int i=0;i<size;i++)bulbs[i].intensity=brightness;
    }
    static float Intensity(int n)=>2.1f*Mathf.Pow(24f/Mathf.Max(24,n),.76f)*Mathf.Pow(1024f/Mathf.Max(1024,n),.28f);
    void ResizeBatch(int size)
    {
        int slots=Mathf.Min(size,Slots);
        if(batch&&batch.vertexCount!=slots*4){Destroy(batch);batch=null;}
        if(size==0){blocks=null;return;}
        if(!batch)batch=Quads(slots,false);
        if(size%slots!=0)throw new ArgumentException("Expected full groups of street effects");
        // Pack the group index as an exact binary fraction close to the camera.
        blocks=new Matrix4x4[size/slots];
        for(int i=0;i<blocks.Length;i++)blocks[i]=Matrix4x4.Translate(new Vector3(i/1024f,0,0));
    }
    void SubmitEffects()
    {
        if(mode==2||count==0||stage==1||(mode==1&&stage==2))return;
        const UnityEngine.Rendering.ShadowCastingMode off=UnityEngine.Rendering.ShadowCastingMode.Off;
        const UnityEngine.Rendering.LightProbeUsage probes=UnityEngine.Rendering.LightProbeUsage.Off;
        if(scale==0){
            if(mode==0)Graphics.DrawMesh(fog,Matrix4x4.identity,veil,FX,eye,0,null,off,false,null,probes);
            return;
        }
        Material mat=mode==1?lightStamp:veil;
        int layer=mode==1?Road:FX;
        if(SystemInfo.supportsInstancing)
            Graphics.DrawMeshInstanced(batch,0,mat,blocks,blocks.Length,null,off,false,layer,eye,probes);
        else foreach(var block in blocks)Graphics.DrawMesh(batch,block,mat,layer,eye,0,null,off,false,null,probes);
    }
    static float Fraction(float x)=>x-Mathf.Floor(x);
    void SetWork(int next,int n)
    {
        // Keep the native lights only while comparing a frozen pose. Recreating
        // them between captures can change Unity's selection of the base light.
        bool retain=stage!=0 && next==1 && scale!=0;
        bool release=scale!=0 && bulbs!=null && !retain;
        if(mode==next && count==n && previousPath==scale && !release)return;
        if(mode==2 && next!=2){sky.Dispose();sky=null;}
        if(next==2 && sky==null){
            if(streetRoot)ReleaseStreet();
            sky=new LanternField(eye,paperShader,haloShader,skyShader,
                lanternViewShader,lanternGlowShader,lampViews);
        }
        if(next!=2 && !streetRoot)CreateStreet();
        mode=next;count=n;previousPath=scale;
        if(mode!=0||!UseLayer)smokeWidth=0;
        if(!retain)ResizeLights(mode==1&&scale==0?n:0);
        if(bulbs!=null)foreach(var l in bulbs)l.enabled=!retain;
        if(fog){Destroy(fog);fog=null;}
        if(mode==0&&n>0){
            if(scale==0)fog=Quads(n,true);
            veil.SetFloat("_Density",.55f*Mathf.Pow(32f/Mathf.Max(32,n),.66f));
        }
        bool generated=mode!=2 && scale!=0 && n>0;
        ResizeBatch(generated?n:0);
        if(veil){
            veil.enableInstancing=generated&&SystemInfo.supportsInstancing;
            if(generated&&mode==0)veil.EnableKeyword("LAB_PARTICLES");
            else veil.DisableKeyword("LAB_PARTICLES");
        }
        if(generated&&mode==1){
            if(!lightStamp){
                lightStamp=new Material(roadLightShader){enableInstancing=SystemInfo.supportsInstancing};
                lightStamp.SetTexture("_Noise",road.GetTexture("_Noise"));
            }
            lightStamp.SetFloat("_Strength",Intensity(n));
            lightStamp.SetFloat("_Radius",point.range);
        }else if(lightStamp){Destroy(lightStamp);lightStamp=null;}
    }
    void Pose(float phase)
    {
        eye.aspect=(float)Screen.width/Mathf.Max(1,Screen.height);
        if(mode==2){sky.SetPose(count,phase,scale,stage);return;}
        eye.farClipPlane=16;
        eye.fieldOfView=2*Mathf.Atan(Mathf.Tan(19.5f*Mathf.Deg2Rad)*Mathf.Max(1,1.12f/eye.aspect))*Mathf.Rad2Deg;
        float a=phase*(2*Mathf.PI),s=Mathf.Sin(a),c=Mathf.Cos(a);
        float x=.66f*s;
        var at=new Vector3(x,.009f,.056f);
        cab.localPosition=at;
        for(int i=0;i<4;i++)tires[i].localRotation=Quaternion.AngleAxis(-x/.017f*Mathf.Rad2Deg,Vector3.forward);
        road.SetVector("_Cab",at);body.SetVector("_Cab",at);veil.SetVector("_Cab",at);veil.SetFloat("_Beat",phase);
        if(lightStamp){lightStamp.SetVector("_Cab",at);lightStamp.SetFloat("_Angle",a);}
        if(bulbs!=null && scale==0)for(int i=0;i<count;i++){
            Vector4 v=orbits[i];float rad=v.w+a*(1+(i%3));
            bulbs[i].transform.localPosition=at+new Vector3((v.x-.5f)*.58f+.043f*Mathf.Sin(rad),
                .035f+.048f*v.y+.016f*Mathf.Sin(v.w+3*a),(v.z>.5f?-.123f:.075f)+.058f*Mathf.Cos(rad));
        }
        var aim=at+new Vector3(.009f,.033f,0);
        var from=aim+new Vector3(.151f+.047f*c,.173f+.02f*s,-.238f);
        eye.transform.SetPositionAndRotation(from,Quaternion.LookRotation(aim-from));
    }
    void Update()
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        int code=DuelTick();
        stage=DuelStage();
        if(stage==5)return;
        scale=(code>>2)&1;
        // Smoke and lantern counts travel in groups of 64. Lights are individual.
        int next=code&3, payload=(code>>3)&16383;
        SetWork(next,next==2?payload*LanternField.Patch:next==0?payload*Slots:payload);
        Pose((code>>17)/12000f);
#else
        if(Input.GetKeyDown(KeyCode.T))fast=!fast;
        if(Input.GetKeyDown(KeyCode.Space)){
            scene=(scene+1)%3;
            amount=scene==2?10240:scene==1?1536:6144;
        }
        int limit=scene==2?LanternField.Max:scene==1?MaxLights:MaxSmoke;
        int unit=scene==2?LanternField.Patch:Slots;
        if(Input.GetKeyDown(KeyCode.UpArrow))amount=Mathf.Min(Mathf.Max(unit,amount*2),limit);
        if(Input.GetKeyDown(KeyCode.DownArrow))amount=scene==1&&amount<=unit?16:Mathf.Max(1,amount/(2*unit))*unit;
        scale=fast?1:0;SetWork(scene,amount);Pose(Time.time%12/12);
#endif
        SubmitEffects();
        divisor=1;mistScale=1;
        if(!UseLayer&&low)Free();
        if(UseLayer){
            // The costly layer gets a smaller working canvas as coverage grows.
            // Neither the opaque city nor the HUD changes resolution.
            divisor=mode==0 ? (count>12288 ? 4 : count>6144 ? 3 : 2) : (count>2048 ? 4 : count>1024 ? 3 : 2);
            int w=Mathf.Max(2,Screen.width/divisor),h=Mathf.Max(2,Screen.height/divisor);
            if(mode==0){
                if(!low||low.height!=h)smokeWidth=0;
                int full=w;
                w=MistWidth(full);
                mistScale=(float)full/w;
            }
            if(!low||low.width!=w||low.height!=h){
                Free();
                low=new RenderTexture(w,h,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Linear){
                    name="Lower resolution",antiAliasing=1,filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
                if(!low.Create())throw new InvalidOperationException("RT allocation failed");
            }
        }
    }
    // Crop only the independent smoke target. Keep the left edge and the
    // pixel lattice fixed, even when the camera moves. The cab follows a
    // level, unrolled camera; reserve a small guard for bilinear filtering.
    int MistWidth(int full)
    {
        var right=eye.transform.right;
        var forward=eye.transform.forward;
        if(right.x<=0||right.z<0||forward.x>=0||forward.y>=0||forward.z<=0||Mathf.Abs(right.y)>.0001f)
            return full;
        // Mist.shader: each particle faces the eye. Bound the right edge
        // separately for each side and age interval. At positive screen x,
        // increasing x,y increases both projection and proximity. For z,
        // test both ends (the projection is linear-fractional in z).
        Vector3 offset=cab.position-eye.transform.position;
        float reach=0;
        for(int i=0;i<8;i++){
            float a=i/8f,b=(i+1)/8f;
            float x=-.085f-.17f*a+.0275f;
            float y=.021f+b*b*.151f;
            float radius=(.044f+.072f*b)*1.24f;
            float z=.04f+b*.061f+.013f;
            for(int side=-1;side<=1;side+=2){
                Vector3 p=offset+new Vector3(x,y,z*side);
                float depth=Vector3.Dot(p,forward);
                if(depth<=eye.nearClipPlane)return full;
                reach=Mathf.Max(reach,(Vector3.Dot(p,right)+radius)/depth);
            }
        }
        float projection=.5f*eye.projectionMatrix.m00;
        // A small reservation for this camera's orbit avoids reallocating
        // on every frame. Grow conservatively if the measured bound exceeds it.
        float end=.5f+Mathf.Max(.132f,reach)*projection;
        int needed=Mathf.CeilToInt((end*full+4)/16f)*16;
        smokeWidth=Mathf.Min(full,Mathf.Max(smokeWidth,needed));
        return smokeWidth;
    }
    void RenderMist(int mask)
    {
        // For the cropped target the original clip x maps to
        // (x + w) * scale - w. Leave y, depth and perspective untouched.
        var projection=eye.projectionMatrix;
        projection.SetRow(0,projection.GetRow(0)*mistScale+projection.GetRow(3)*(mistScale-1));
        eye.projectionMatrix=projection;
        try{Render(mask,low,true);}
        finally{eye.ResetProjectionMatrix();}
        over.SetFloat("_MistScale",mistScale);
    }
    void Render(int mask,RenderTexture target,bool transparent=false)
    {
        eye.cullingMask=mask;eye.targetTexture=target;
        eye.backgroundColor=transparent?Color.clear:new Color(.055f,.085f,.146f,1);
        eye.Render();
        eye.targetTexture=null;
    }
    // Diagnostics are opt-in. The normal depth and smoke variants have no grid math.
    void SetDiagnostic(bool show)
    {
        if(show!=debugView){
            debugView=show;
            depth.SetInt("_Write",show?15:0);
            if(show){depth.EnableKeyword("LAB_DIAGNOSTIC");veil.EnableKeyword("LAB_DIAGNOSTIC");}
            else{depth.DisableKeyword("LAB_DIAGNOSTIC");veil.DisableKeyword("LAB_DIAGNOSTIC");}
        }
        if(!show)return;
        depth.SetFloat("_Pitch",stage==2 && mode==1?divisor:0);
        veil.SetFloat("_Pitch",divisor);
    }
    void InspectShading()
    {
        // Re-render only the relevant layer, using the live camera and materials.
        // On the direct path this is an isolated view, not a stored intermediate.
        int mask=mode==0?(1<<Z)|(1<<FX):1<<Road;
        if(UseLayer&&mode==0){
            RenderMist(mask);
            over.SetInt("_Dst",(int)BlendMode.Zero);
            Graphics.Blit(low,(RenderTexture)null,over);
        }else{
            Render(mask,UseLayer?low:null,true);
            if(UseLayer)Graphics.Blit(low,(RenderTexture)null);
        }
    }
    void OnPostRender()
    {
        if(mode==-1 || stage==5)return;
#if UNITY_WEBGL && !UNITY_EDITOR
        DuelBegin();
#endif
        if(debugView || stage==1 || stage==2)SetDiagnostic(mode!=2 && (stage==1 || stage==2));
        if(mode==2)Render(eye.cullingMask,null);
        else if(stage==1 || stage==2)Render((1<<Z)|(stage==2 && mode==0?1<<FX:0),null);
        else if(stage==3)InspectShading();
        else if(!UseLayer)Render(All,null);
        else if(mode==0){
            RenderMist((1<<Z)|(1<<FX));
            over.SetInt("_Dst",(int)BlendMode.OneMinusSrcAlpha);
            Render(World|(1<<Road),null);
            Graphics.Blit(low,(RenderTexture)null,over);
        }else{
            // Only the Standard wet surface uses the expensive ForwardAdd passes.
            // Reproject the shaded surface onto the original full-resolution road.
            Render(1<<Road,low);
            surface.SetTexture("_MainTex",low);
            Render(World|(1<<Projected),null);
        }
#if UNITY_WEBGL && !UNITY_EDITOR
        // Second field carries the relevant resource count per scene.
        int resources=mode==2?sky.Triangles:mode==1?(scale==0&&bulbs!=null?bulbs.Length:0)
            :fog?fog.vertexCount:batch?batch.vertexCount:0;
        DuelEnd(count,resources,divisor,low?low.width*low.height:0);
#endif
    }
    void Free()
    {
        if(!low)return;
        if(surface)surface.SetTexture("_MainTex",null);
        low.Release();Destroy(low);low=null;
    }
    void OnDestroy()
    {
        ReleaseStreet();sky?.Dispose();
        if(eye)Destroy(eye.gameObject);
        if(bulbs!=null)foreach(var l in bulbs)if(l)Destroy(l.gameObject);
        Destroy(lightStamp);Destroy(fog);Destroy(batch);
    }
}
}
