using UnityEngine;
using UnityEngine.Rendering;
using System.Collections.Generic;

namespace Yuan.Showcase
{
// One deterministic layout for both paths. Only native LOD expands all the
// patches into persistent individual objects. All public scene bindings stay on Duel.
internal sealed class LanternField
{
    internal const int Layer=12;
    internal const int Patch=64, Max=30720;
    const int NativeLayer=13, Block=511, Tail=32;
    const int GlowCount=256;
    int lastStep=-1;
    internal int Reused { get; private set; }
    internal int Triangles { get; private set; }
    internal bool Instanced=>SystemInfo.supportsInstancing;
    struct Point {internal Vector4 seed; internal int group;}
    Point[] points;
    int cachedN,cachedHeight;
    float cachedAspect;
    bool cachedNative;
    readonly Camera eye;
    readonly Shader viewShader,glowShader;
    readonly TextAsset atlas;
    readonly Material[] paper=new Material[4];
    readonly Material halo,sky;
    Material view,cloudGlow,singleView;
    Texture2D views;
    readonly Mesh[] shapes=new Mesh[4];
    readonly int[] faces=new int[4],totals=new int[4];
    readonly Mesh quad;
    Mesh cloud,lights,singleCard;
    readonly Vector4[] brush=new Vector4[Patch],front=new Vector4[Patch];
    readonly Matrix4x4[][] byLevel=new Matrix4x4[4][];
    readonly Matrix4x4[] tail=new Matrix4x4[Tail],glow=new Matrix4x4[GlowCount];
    readonly Matrix4x4[] patches=new Matrix4x4[Tail];
    readonly int[] far=new int[Max/Patch];
    readonly Vector2[] wind=new Vector2[Max/Patch];
    readonly LOD[] template=new LOD[4];
    Transform[] groups,parents;
    Transform root;
    int farCount,active,lastHeight;
    float lastNormal;
    internal LanternField(Camera cam,Shader paperShader,Shader haloShader,Shader skyShader,
        Shader viewShader,Shader glowShader,TextAsset atlas)
    {
        eye=cam;
        this.viewShader=viewShader;this.glowShader=glowShader;this.atlas=atlas;

        halo=new Material(haloShader){enableInstancing=Instanced};
        sky=new Material(skyShader);
        quad=new Mesh{name="Sky quad"};
        quad.vertices=new[]{new Vector3(-1,-1,0),new Vector3(1,-1,0),new Vector3(1,1,0),new Vector3(-1,1,0)};
        quad.triangles=new[]{0,2,1,0,3,2};
        shapes[0]=Lantern(224,196);shapes[1]=Lantern(48,24);
        shapes[2]=Lantern(20,10);shapes[3]=Lantern(10,5);
        for(int k=0;k<4;k++){
            paper[k]=new Material(paperShader){enableInstancing=Instanced};
            faces[k]=(int)shapes[k].GetIndexCount(0)/3;
            shapes[k].UploadMeshData(true);
        }
        // Keep the original close-up composition.
        var gen=new System.Random(7179);
        float Random01()=>(float)gen.NextDouble();
        for(int i=0;i<Patch;i++){
            float z=10+Mathf.Pow(Random01(),.48f)*146;
            float y=-.492f+1.01f*Mathf.Pow(Random01(),2.22f)+.048f*(Random01()-.5f);
            front[i]=new Vector4(Random01()-.5f,y,z,Random01()*6.283185f);
        }
        front[0]=new Vector4(-.095f,-.015f,3.8f,1.3f);
        front[1]=new Vector4(.225f,-.105f,5.7f,3.7f);
        front[2]=new Vector4(-.332f,.148f,7.1f,5.6f);
        front[3]=new Vector4(.39f,.219f,8.5f,2.3f);
        front[4]=new Vector4(.023f,.249f,10.5f,5.3f);
        front[5]=new Vector4(-.256f,-.219f,8.2f,3.1f);
        front[6]=new Vector4(.365f,-.25f,11.4f,1.9f);
        front[7]=new Vector4(.099f,-.265f,7.75f,.5f);
        front[8]=new Vector4(-.442f,-.085f,6.35f,4.7f);
        // The same 64 quantized marks serve every patch. No list of far lamp poses.
        float Unit()=>gen.Next(1024)/1024f;
        for(int i=0;i<Patch;i++)brush[i]=new Vector4(Unit(),Unit(),Unit(),Unit());
    }
    void PrepareAtlas()
    {
        if(views)return;
        var asset=atlas;
        if(!asset)throw new System.Exception("Bake LampViews before entering play mode.");
        var bytes=asset.GetData<byte>();
        if(bytes.Length!=768*576*4)throw new System.Exception("Invalid LampViews layout");
        views=new Texture2D(768,576,TextureFormat.RGBA32,false,true){
            filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp,name="Shared lamp views"};
        views.LoadRawTextureData(bytes);
        views.Apply(false,true);
        // The serialized atlas belongs to the scene and is reused on re-entry.
    }
    Material ViewMaterial()
    {
        PrepareAtlas();
        var shader=viewShader;
        if(!shader)throw new System.Exception("Missing LanternView");
        var mat=new Material(shader){enableInstancing=Instanced};
        mat.SetTexture("_Views",views);
        lastStep=-1;
        return mat;
    }
    void PrepareView()
    {
        if(view)return;
        for(int i=0;i<4;i++)byLevel[i]=new Matrix4x4[Block];
        cloud=PatchMesh(true);lights=PatchMesh(false);
        view=ViewMaterial();
        cloudGlow=new Material(glowShader){enableInstancing=Instanced};
    }
    Mesh PatchMesh(bool body,bool single=false)
    {
        var v=new List<Vector3>();var uv=new List<Vector4>();var ix=new List<int>();
        for(int i=0;i<(single?1:Patch);i++){
            int b=v.Count;
            for(int j=0;j<(body?5:4);j++){
                v.Add(j==4?Vector3.zero:new Vector3(j==1||j==2?1:-1,j<2?-1:1,0));
                uv.Add(brush[i]);
            }
            if(body)for(int j=0;j<4;j++){ix.Add(b+j);ix.Add(b+(j+1)%4);ix.Add(b+4);}
            else ix.AddRange(new[]{b,b+2,b+1,b,b+3,b+2});
        }
        var mesh=new Mesh{name=single?"Single paper view":body?"64 paper views":"64 glows"};
        mesh.SetVertices(v);mesh.SetUVs(0,uv);mesh.SetTriangles(ix,0);
        // Translation encodes two wind coefficients and the patch index.
        // Conservative bounds include all placements in the demo camera.
        mesh.bounds=new Bounds(Vector3.zero,single?Vector3.one*2.2f:new Vector3(4096,1024,1024));
        mesh.UploadMeshData(true);return mesh;
    }
    internal static Mesh Lantern(int sides,int rows)
    {
        // Fill Unity's mesh buffers in place. Avoid large managed lists and
        // their successive reallocations each time we enter the lantern scene.
        int vertices=(sides+1)*(rows+5),indices=sides*(rows+4)*6;
        if(vertices>65535)throw new System.ArgumentOutOfRangeException(nameof(sides));
        var buffers=Mesh.AllocateWritableMeshData(1);
        var data=buffers[0];
        data.SetVertexBufferParams(vertices,
            new VertexAttributeDescriptor(VertexAttribute.Position),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord0,VertexAttributeFormat.Float32,2,1));
        data.SetIndexBufferParams(indices,IndexFormat.UInt16);
        var v=data.GetVertexData<Vector3>(0);
        var uv=data.GetVertexData<Vector2>(1);
        var ix=data.GetIndexData<ushort>();
        int vi=0,ii=0;
        // Fluted paper, a folded lip, a closed curved top, and a recessed opening.
        void Ring(float y,float radius,float t,float wave)
        {
            for(int i=0;i<=sides;i++){
                float u=(float)i/sides,angle=u*Mathf.PI*2;
                float r=radius*(1+wave*(.021f*Mathf.Cos(8*angle)+.008f*Mathf.Sin(21*angle+12*t)
                        +.005f*Mathf.Sin(4*angle+53*t)+.0025f*Mathf.Cos(31*angle-11*t)
                        +.0019f*Mathf.Sin(12*angle+182*t)*Mathf.Sin(49*angle-9*t)));
                v[vi]=new Vector3(r*Mathf.Cos(angle),y,r*Mathf.Sin(angle));
                uv[vi++]=new Vector2(u,t);
            }
        }
        Ring(-.47f,.001f,-.2f,0);Ring(-.61f,.216f,-.1f,0);
        for(int j=0;j<=rows;j++){
            float t=(float)j/rows;
            float r=.237f+.191f*Mathf.Sin(t*2.15f)+.046f*Mathf.Sin(t*Mathf.PI);
            r-=.057f*Mathf.Pow(t,10);
            Ring(t*1.22f-.61f,r,t,1);
        }
        Ring(.657f,.267f,1.1f,.45f);Ring(.68f,.001f,1.2f,0);
        for(int j=0;j<rows+4;j++)for(int i=0;i<sides;i++){
            int a=j*(sides+1)+i,b=a+sides+1;
            ix[ii++]=(ushort)a;ix[ii++]=(ushort)b;ix[ii++]=(ushort)(a+1);
            ix[ii++]=(ushort)(a+1);ix[ii++]=(ushort)b;ix[ii++]=(ushort)(b+1);
        }
        var m=new Mesh{name="Paper "+sides};
        data.subMeshCount=1;
        data.SetSubMesh(0,new SubMeshDescriptor(0,indices));
        Mesh.ApplyAndDisposeWritableMeshData(buffers,m);
        m.RecalculateBounds();
        return m;
    }


    // Select a whole depth band before expansion. Both the native transforms and
    // the GPU use the same per-patch wind, slot offsets and positions.
    static bool IsDistant(int g)=>g!=0&&(g<24?g%4!=0:g<64||((g-64)*7)%20>=3);
    static float MinDepth(int g)=>g<24?82:g<64?153:((g-64)*7)%20<7?82:140;
    // Both paths substitute exactly the same lamps. The entire band stays
    // below 22 px throughout the loop, safely inside the last LOD (<24 px).
    static bool UseCard(int g,int h,float normal)=>IsDistant(g)&&
        (MinDepth(g)-.94f)*22f>1.29f*1.06f*normal*Mathf.Max(h,160);
    Vector4 Seed(int g,int j)
    {
        if(g==0)return front[j];
        Vector4 b=brush[j];
        float Shift(float x,int m)=>Mathf.Repeat(x+((g*m)%1024)/1024f,1);
        float u=Shift(b.x,653),v=Shift(b.y,337),z=Shift(b.z,873),w=Shift(b.w,427);
        if(!IsDistant(g))return new Vector4(u-.5f,-.47f+.94f*Mathf.Pow(v,1.56f),g<24?21+60*z:24+42*z,w*6.283185f);
        float lo=MinDepth(g),hi=g<24?156:g<64?346:lo==82?140:346;
        float y=-.48f+(g<24?1f:g<64?.54f:lo==82?.94f:.67f)*v*(.34f+.66f*v);
        return new Vector4(((g%5)+u)*.2f-.5f,y,lo+(hi-lo)*z,w);
    }
    void Layout(int amount,bool native,float ratio,int h,float normal)
    {
        if(amount==cachedN&&cachedHeight==h&&cachedAspect==ratio&&native==cachedNative)return;
        if(amount>Max||amount%Patch!=0)throw new System.ArgumentException("Expected full patches");
        if(native){
            if(!root){
                root=new GameObject("Unity LOD").transform;
                groups=new Transform[Max];parents=new Transform[Max/Patch];
            }
            Configure(amount,h,normal);
        }else{
            PrepareView();
        }
        farCount=0;
        for(int g=0;g<amount/Patch;g++)
            if(!native&&UseCard(g,h,normal))
                far[farCount++]=g;
        points=new Point[amount-farCount*Patch];
        int n=0,f=0;
        for(int g=0;g<amount/Patch;g++){
            if(f<farCount&&far[f]==g){f++;continue;}
            for(int j=0;j<Patch;j++)points[n++]=new Point{seed=Seed(g,j),group=g};
        }
        cachedN=amount;cachedNative=native;cachedHeight=h;cachedAspect=ratio;
    }
    void ReleaseNative()
    {
        if(!root)return;
        root.gameObject.SetActive(false);Object.Destroy(root.gameObject);
        root=null;groups=parents=null;active=lastHeight=0;
        Object.Destroy(singleCard);Object.Destroy(singleView);
        singleCard=null;singleView=null;
        System.Array.Clear(template,0,4);
    }
    // Reuse the fourth renderer. Keep an actual LODGroup and transform per lamp.
    void SetLastMesh(Transform node,bool card)
    {
        if(card&&!singleCard){
            singleCard=PatchMesh(true,true);
            singleView=ViewMaterial();
            singleView.EnableKeyword("LAMP_SINGLE");
        }
        var child=node.GetChild(3);
        child.GetComponent<MeshFilter>().sharedMesh=card?singleCard:shapes[3];
        child.GetComponent<MeshRenderer>().sharedMaterial=card?singleView:paper[3];
    }
    void Configure(int count,int height,float normal)
    {
        // Drop the surplus objects, including their four child renderers.
        // Destroy is deferred, so hide them before the camera renders.
        if(count<active){
            for(int i=count/Patch;i<active/Patch;i++){
                var surplus=parents[i].gameObject;
                parents[i]=null;
                surplus.SetActive(false);
                Object.Destroy(surplus);
            }
            System.Array.Clear(groups,count,active-count);
            active=count;
        }
        if(height!=lastHeight||normal!=lastNormal){
            float k=Mathf.Max(160,height);
            template[0]=new LOD(150/k,null);template[1]=new LOD(66/k,null);
            template[2]=new LOD(24/k,null);template[3]=new LOD(0,null);
            for(int i=0;i<active;i++){
                bool card=UseCard(i/Patch,height,normal);
                if(card!=UseCard(i/Patch,lastHeight,lastNormal))SetLastMesh(groups[i],card);
                if(height==lastHeight)continue;
                var lod=groups[i].GetComponent<LODGroup>();
                var a=lod.GetLODs();
                for(int l=0;l<4;l++)a[l].screenRelativeTransitionHeight=template[l].screenRelativeTransitionHeight;
                lod.SetLODs(a);
            }
            lastHeight=height;lastNormal=normal;
        }
        Transform cardTemplate=null;
        for(int i=active;i<count;i++){
            // Clone the configured hierarchy so Unity remaps the renderer
            // references without building thousands of temporary C# arrays.
            int patch=i/Patch;
            if(i%Patch==0){
                parents[patch]=new GameObject("Native patch").transform;
                parents[patch].SetParent(root,false);
            }
            if(i>0){
                bool card=UseCard(patch,height,normal);
                groups[i]=Object.Instantiate(card&&cardTemplate?cardTemplate:groups[0],parents[patch],false);
                if(card&&!cardTemplate){
                    cardTemplate=groups[i];
                    SetLastMesh(cardTemplate,true);
                }
                continue;
            }
            var node=new GameObject("Lantern");
            groups[i]=node.transform;
            groups[i].SetParent(parents[patch],false);
            node.layer=NativeLayer;
            var group=node.AddComponent<LODGroup>();
            for(int l=0;l<4;l++){
                var child=new GameObject("Paper",typeof(MeshFilter),typeof(MeshRenderer));
                child.layer=NativeLayer;child.transform.SetParent(node.transform,false);
                child.GetComponent<MeshFilter>().sharedMesh=shapes[l];
                var r=child.GetComponent<MeshRenderer>();r.sharedMaterial=paper[l];
                r.receiveShadows=false;r.shadowCastingMode=ShadowCastingMode.Off;
                r.lightProbeUsage=LightProbeUsage.Off;r.reflectionProbeUsage=ReflectionProbeUsage.Off;
                r.motionVectorGenerationMode=MotionVectorGenerationMode.ForceNoMotion;
                template[l].renderers=new Renderer[]{r};
            }
            group.SetLODs(template);group.fadeMode=LODFadeMode.None;
            group.size=1.29f;group.localReferencePoint=Vector3.zero;
        }
        active=count;
    }

    void SubmitHalo(int n)
    {
        if(Instanced)Graphics.DrawMeshInstanced(quad,0,halo,glow,n,null,ShadowCastingMode.Off,false,Layer,eye,LightProbeUsage.Off);
        else for(int i=0;i<n;i++)Graphics.DrawMesh(quad,glow[i],halo,Layer,eye,0,null,ShadowCastingMode.Off,false,null,LightProbeUsage.Off);
    }
    void Draw(Mesh m,Material mat,Matrix4x4[] items,int n)
    {
        if(Instanced)Graphics.DrawMeshInstanced(m,0,mat,items,n,null,ShadowCastingMode.Off,false,Layer,eye,LightProbeUsage.Off);
        else for(int i=0;i<n;i++)Graphics.DrawMesh(m,items[i],mat,Layer,eye,0,null,ShadowCastingMode.Off,false,null,LightProbeUsage.Off);
    }
    void SubmitTier(int k)
    {
        int n=totals[k];
        if(n==Block)Draw(shapes[k],paper[k],byLevel[k],Block);
        else for(int i=0;i<n;i+=Tail){
            int take=Mathf.Min(Tail,n-i);
            System.Array.Copy(byLevel[k],i,tail,0,take);
            Draw(shapes[k],paper[k],tail,take);
        }
        totals[k]=0;
    }
    void Inspect(Material mat,int step,int tier)
    {
        if(step==1||step==2){
            mat.EnableKeyword("LAB_DIAGNOSTIC");
            mat.SetFloat("_ShowTier",step==2?1:0);
            mat.SetFloat("_Tier",tier);
        }else mat.DisableKeyword("LAB_DIAGNOSTIC");
    }
    internal void SetPose(int amount,float phase,int path,int stage)
    {
        int h=Screen.height;
        bool native=path==0;
        float ratio=eye.aspect,normal=Mathf.Min(1,ratio*1.28f);
        // A frozen inspection can alternate between sides without rebuilding
        // all the LODGroups. Keep the hidden layer out of the optimized camera.
        if(stage==0){
            if(!native)ReleaseNative();
            else if(view)ReleaseView();
        }
        Layout(amount,native,ratio,h,normal);
        bool composite=stage==0||stage==4;
        if(stage!=lastStep){
            for(int k=0;k<4;k++)Inspect(paper[k],stage,k);
            if(view)Inspect(view,stage,4);
            if(singleView)Inspect(singleView,stage,4);
            lastStep=stage;
        }
        eye.cullingMask=(1<<Layer)|(native?1<<NativeLayer:0);

        eye.fieldOfView=53.1301f;eye.farClipPlane=388;
        float a=phase*Mathf.PI*2,cs=Mathf.Cos(a),sn=Mathf.Sin(a);
        var camera=new Vector3(.38f*sn,.14f*cs,.56f*sn);
        eye.transform.SetPositionAndRotation(camera,Quaternion.identity);
        sky.SetVector("_View",new Vector4(ratio,sn,cs,phase));
        for(int k=0;k<4;k++){
            paper[k].SetFloat("_Angle",a);
            paper[k].SetFloat("_Mix",1);paper[k].SetFloat("_Norm",1/normal);
        }
        halo.SetFloat("_Angle",a);
        if(native&&singleView){
            singleView.SetFloat("_Angle",a);singleView.SetFloat("_Mix",1);
            singleView.SetFloat("_Norm",1/normal);
        }
        if(composite)Graphics.DrawMesh(quad,Matrix4x4.Translate(new Vector3(0,0,3)),sky,Layer,eye);
        Reused=farCount*Patch;Triangles=4*Reused;
        for(int g=0;g<amount/Patch;g++){
            float freq=g*2.39996323f;
            wind[g]=new Vector2(Mathf.Sin(a+freq),Mathf.Cos(2*a+freq));
        }
        int n=0;
        for(int i=0;i<points.Length;i++){
            int g=points[i].group;
            Vector4 seed=points[i].seed;
            float d=seed.z,x,y,z,size,sway,rise;
            Quaternion rotation;
            if(IsDistant(g)){
                Vector2 w=wind[g];
                float key=seed.w;
                sway=w.x*(.72f+.28f*key)+w.y*(.24f*key-.12f);
                rise=w.y*(.8f+.2f*key)+w.x*(.16f*key-.08f);
                z=d+.38f*(.75f*w.y-.25f*w.x);
                size=(.82f+.24f*key)*normal;
                rotation=Quaternion.Euler(6*sway,key*360+11*sway,9*rise);
            }else{
                float t=a+seed.w;
                sway=Mathf.Sin(t);rise=Mathf.Cos(2*a+seed.w);
                z=d+.38f*Mathf.Cos(t);
                size=(.94f+.12f*Mathf.Sin(seed.w*4))*normal;
                rotation=Quaternion.Euler(6*sway,seed.w*90+11*sway,9*Mathf.Sin(t+seed.w));
            }
            x=seed.x*ratio*d+(.16f+.01f*d)*sway;
            y=seed.y*d+(.15f+.018f*d)*rise;
            float extent=(z-camera.z)*.485f;
            x=camera.x+Mathf.Clamp(x-camera.x,-extent*ratio,extent*ratio);
            y=camera.y+Mathf.Clamp(y-camera.y,-extent,extent);
            var pos=new Vector3(x,y,z);
            var matrix=Matrix4x4.TRS(pos,rotation,Vector3.one*size);
            if(composite){
                glow[n++]=matrix;
                if(n==GlowCount){SubmitHalo(n);n=0;}
            }
            if(native){
                var tr=groups[i];
                tr.SetPositionAndRotation(pos,rotation);
                if(tr.localScale.x!=size)tr.localScale=Vector3.one*size;
            }else{
                float px=1.29f*size*Mathf.Max(h,160)/(pos-camera).magnitude;
                int k=px>=150?0:px>=66?1:px>=24?2:3;
                byLevel[k][totals[k]++]=matrix;
                Triangles+=faces[k];
                if(totals[k]==Block)SubmitTier(k);
            }
        }
        if(n>0)SubmitHalo(n);
        if(!native){
            for(int k=0;k<4;k++)SubmitTier(k);
            view.SetFloat("_Angle",a);view.SetFloat("_Mix",1);
            cloudGlow.SetFloat("_Angle",a);
            Vector4 field=new Vector4(ratio,normal,0,0);
            view.SetVector("_Field",field);cloudGlow.SetVector("_Field",field);
            view.SetFloat("_Norm",1/normal);
            int i=0;
            while(i<farCount){
                int take=Mathf.Min(Tail,farCount-i);
                for(int j=0;j<take;j++){
                    int g=far[i++];
                    patches[j]=Matrix4x4.Translate(new Vector3(wind[g].x,wind[g].y,g));
                }
                Draw(cloud,view,patches,take);
                if(composite)Draw(lights,cloudGlow,patches,take);
            }
        }
    }
    void ReleaseView()
    {
        Object.Destroy(lights);Object.Destroy(cloud);
        Object.Destroy(cloudGlow);Object.Destroy(view);
        lights=cloud=null;cloudGlow=view=null;
        System.Array.Clear(byLevel,0,byLevel.Length);
        lastStep=-1;
    }
    internal void Dispose()
    {
        ReleaseNative();
        ReleaseView();
        Object.Destroy(views);
        foreach(var m in shapes)Object.Destroy(m);
        foreach(var m in paper)Object.Destroy(m);
        Object.Destroy(quad);Object.Destroy(halo);Object.Destroy(sky);
    }
}
}
