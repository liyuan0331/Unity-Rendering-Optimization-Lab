using System;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;

namespace Yuan.Valley141
{
// A square grid of 40 m plots separated by the highway. Inventory is deterministic and
// independent of the renderer. A partial final row never creates extra trees.
internal sealed class ForestField
{
    internal static readonly int[] Loads={10000,50000,100000,500000,2000000,4500000,8000000,12500000,18000000,24500000,32000000};
    internal static int Extent(int level)=>Max(1,level-2);
    const int Variants=12,TileSize=8,IdleFrames=150;
    int side,cells;
    float Range;
    internal int Resident{get;private set;}
    internal int Builds{get;private set;}
    internal int Evictions{get;private set;}
    internal int Visited{get;private set;}
    const int Batch=192;
    const float Close=76,Medium=172;
    internal struct Tree {
        internal Vector2 site;
        internal float h;
        internal int type;
        internal Color color;
        internal int cluster;
        internal float width=>h*(type==0?.23f:type==1?.34f:.16f);
    }
    internal sealed class Stand {
        internal Tree[] trees;
        internal Mesh[] shape=new Mesh[4];
        internal int crowns;
        internal Vector4[] parents;
        internal readonly int n;
        readonly int kind;
        readonly int[] touched=new int[4];
        Vector4[] palette;
        float[] area;
        internal Stand(int n,int kind){this.n=n;this.kind=kind;}
        internal void Describe(){
            if(trees!=null)return;
            var gen=new System.Random(14731+kind*311);
            crowns=0;trees=new Tree[n];parents=new Vector4[n];
            // A tall conifer can establish the silhouette, yet say little about
            // the colour of the other trees in the patch. Weight by projected area.
            palette=new Vector4[16];area=new float[16];
            var count=new int[16];var sum=new Vector2[16];var tallest=new int[16];
            for(int i=0;i<n;i++){
                // A fixed progressive point sequence, reflected separately on each plot.
                float x=Repeat(.43f+.119f*kind+.75487767f*i,1);
                float y=Repeat(.74f+.271f*kind+.5698403f*i,1);
                int type=gen.Next(100);type=type<40+kind*6?0:type<84?1:2;
                float h=Lerp(6,14,(float)gen.NextDouble())*(type==1?.82f:1);
                int tint=type==0?(i%3==0?0x457764:0x2d6555):type==2?0xb7bd4c:
                    (i%5==1?0xe08131:i%5==2?0xeebb48:0x79a64d);
                if(type==1&&kind==1)tint=i%3==0?0xc64f32:0xfab647;
                if(type==0&&kind==4)tint=i%2==0?0x336a74:0x467c70;
                if(type==2&&kind==2)tint=0xa9d377;
                int g=FloorToInt(x*4)+4*FloorToInt(y*4);
                // Keep the dominant landmark tree in each plot as an individual.
                if(i==0){h=16;g=-1;}
                Tree t=new Tree{site=new Vector2(x*39-19.5f,y*39-19.5f),h=h,type=type,
                    color=Model.RGB(tint)*Lerp(.82f,1.14f,(float)gen.NextDouble()),cluster=g};
                trees[i]=t;
                if(g>=0){
                    if(count[g]==0||h>trees[tallest[g]].h)tallest[g]=i;
                    count[g]++;sum[g]+=t.site;
                    float a=t.h*t.width;
                    palette[g]+=a*new Vector4(t.color.r,t.color.g,t.color.b,t.type==1?1f:0f);
                    area[g]+=a;
                }
            }
            for(int i=0;i<n;i++){
                Tree t=trees[i];int g=t.cluster;
                bool merge=g>=0&&count[g]>1;
                Vector2 center=merge?sum[g]/count[g]:t.site;
                Tree root=merge?trees[tallest[g]]:t;
                float w=merge?Min(6.7f,root.width+1.02f*Sqrt(count[g]-1)):root.width;
                bool leader=!merge||tallest[g]==i;
                if(leader)crowns++;
                parents[i]=new Vector4(center.x,center.y,root.h,leader?w:-w);
            }
        }
        internal Mesh Get(int tier, ForestField field){
                touched[tier]=Time.frameCount;
                if(shape[tier])return shape[tier];
                Describe();
                Model m=tier>=2?field.flat:field.solid;
                m.Clear();
                for(int i=0;i<n;i++){
                    if(tier==3&&parents[i].w<0)continue;
                    Tree t=trees[i];
                    m.tag=new Vector4(t.site.x,t.site.y,t.h,t.type);
                    m.end=parents[i];
                    if(tier>=2&&t.cluster>=0)m.palette=palette[t.cluster]/area[t.cluster];
                    if(tier>=2){
                        m.Quad(new Vector3(-1,0,0),new Vector3(-1,1,0),new Vector3(1,1,0),new Vector3(1,0,0),t.color);
                    }else Trunk(m,t,tier==0);
                }
                shape[tier]=m.Finish("Stand "+n+" / "+tier,tier>=2);
                // Object origin is the centre of the vertical envelope.
                shape[tier].bounds=new Bounds(Vector3.zero,new Vector3(56,58,56));
                field.Builds++;
                return shape[tier];
        }
        internal int Trim(bool native,ForestField field){
            int live=0;
            for(int k=0;k<4;k++){
                if(!shape[k])continue;
                if((native&&k<3)||Time.frameCount-touched[k]<IdleFrames){live++;continue;}
                UnityEngine.Object.Destroy(shape[k]);shape[k]=null;field.Evictions++;
            }
            // Flat proxies use self-contained GPU attributes. Only keep a full
            // procedural recipe while close meshes or a recent build require it.
            if(!shape[0]&&!shape[1]&&trees!=null&&Time.frameCount-Max(touched[2],touched[3])>=IdleFrames){
                trees=null;parents=null;palette=null;area=null;
            }
            return live;
        }
        static void Frustum(Model m,float bottom,float top,float r,float r2,int sides,Color c,float phase,Vector3 offset){
            Vector3 P(int j,float y,float radius){
                float a=2*PI*j/sides+phase;
                return offset+new Vector3(Cos(a)*radius,y,Sin(a)*radius);
            }
            for(int j=0;j<sides;j++){
                var a=P(j,bottom,r);var b=P(j+1,bottom,r);
                var high=P(j,top,r2);
                if(r2==0)m.Tri(a,high,b,c);
                else m.Quad(a,high,P(j+1,top,r2),b,c);
            }
        }
        static void Trunk(Model m,Tree t,bool close){
            Color c=t.color;int n=close?7:4;
            Frustum(m,-.07f,.65f,.024f,.012f,close?5:3,Model.RGB(0x76513b),.17f,Vector3.zero);
            if(t.type==1){
                Frustum(m,.31f,.60f,.074f,.35f,n,c*.69f,0,Vector3.zero);
                if(close){
                    Frustum(m,.60f,.83f,.35f,.285f,n,c,.0f,Vector3.zero);
                    Frustum(m,.83f,1,.285f,0,n,c*1.14f,0,Vector3.zero);
                    for(int k=0;k<3;k++){
                        var p=new Vector3(Cos(2.1f*k)*.21f,0,Sin(2.1f*k)*.21f);
                        Frustum(m,.48f,.65f,.03f,.177f,5,c*.86f,k,p);
                        Frustum(m,.65f,.85f,.177f,0,5,c*1.08f,k,p);
                    }
                }else Frustum(m,.60f,1,.35f,0,n,c*1.14f,0,Vector3.zero);
            }else{
                float w=t.type==0?.23f:.16f;
                int layers=close?5:3;
                for(int j=0;j<layers;j++){
                    float q=j/(float)(layers-1);
                    Frustum(m,.18f+.49f*q,.61f+.39f*q,w*(1-.53f*q),0,n,
                        c*(.71f+.49f*q),j*.31f,Vector3.zero);
                }
            }
        }
        internal void Dispose(){foreach(var mesh in shape)UnityEngine.Object.Destroy(mesh);}
    }
    struct Plot {internal Matrix4x4 matrix;internal int variant;internal Bounds bounds;}
    Plot[] plots;
    Bounds[] tiles;
    readonly Model solid=new Model(),flat=new Model(true);
    int seen,total;
    bool cached;
    Matrix4x4 lastVP;
    readonly Stand[] stands=new Stand[Variants];
    readonly Material[] mats=new Material[4];
    readonly Matrix4x4[][] batch=new Matrix4x4[Variants*4][];
    readonly int[] used=new int[Variants*4];
    int[] visible;
    readonly Material shade;
    Transform root;
    int previous=-1,load=-1;
    Vector3 lastCam;
    internal int Drawn{get;private set;}
    internal int Reduced{get;private set;}
    internal int Representations{get;private set;}
    internal int Active{get;private set;}
    internal int Expanded{get;private set;}
    internal float Radius{get;private set;}
    internal ForestField(Shader shader, Shader shadeShader){
        for(int i=0;i<4;i++){
            mats[i]=new Material(shader){enableInstancing=SystemInfo.supportsInstancing};
            mats[i].SetFloat("_Detail",i);
            if(i>=2)mats[i].EnableKeyword("FLAT_TREE");
            if(i==3)mats[i].EnableKeyword("CANOPY");
        }
        shade=new Material(shadeShader){enableInstancing=SystemInfo.supportsInstancing};
        for(int i=0;i<used.Length;i++)batch[i]=new Matrix4x4[Batch];
        shade.SetFloat("_Trees",1);
    }
    void Release(){
        if(!root)return;
        root.gameObject.SetActive(false);UnityEngine.Object.Destroy(root.gameObject);root=null;
    }
    void Inventory(int level){
        Release();cached=false;load=level;previous=-1;
        side=32*Extent(level);cells=side*side;Range=1080*Extent(level);
        plots=new Plot[cells];visible=new int[cells];
        shadows=new Matrix4x4[cells][];shadowCount=shadowSlots=0;
        int blocks=side/TileSize;
        tiles=new Bounds[blocks*blocks];
        int n=Loads[level]/cells,extra=Loads[level]%cells;
        for(int i=0;i<Variants;i++){
            stands[i]?.Dispose();
            stands[i]=new Stand(n+(i&1),i/2);
        }
        for(int i=0;i<cells;i++){
            int column=i%side,row=i/side;
            float x=40*(column-(side-1)*.5f)+(column<side/2?-12:12);
            float z=20+40*row;
            var center=new Vector3(x,Scenery.Hill(x,z)+7,z);
            // Choose a regional mix of species. 457 is coprime to every grid size.
            int kind=((column/4)*11+(row/5)*17+column*row/53)%(Variants/2);
            int k=2*kind+((i*457%cells)<extra?1:0);
            plots[i]=new Plot{variant=k,matrix=Matrix4x4.Translate(center),bounds=new Bounds(center,new Vector3(56,58,56))};
            int tile=column/TileSize+row/TileSize*blocks;
            if(column%TileSize==0&&row%TileSize==0)tiles[tile]=plots[i].bounds;
            else tiles[tile].Encapsulate(plots[i].bounds);
        }
    }
    // Real LODGroups per 40 m plot, shared meshes & instanced materials.
    // The thresholds use the same fixed 60 degree vertical field of view.
    void Native(){
        root=new GameObject("Unity LOD · 40 m").transform;
        var templates=new Transform[Variants];
        foreach(var p in plots){
            int k=p.variant;
            Transform node;
            if(templates[k])node=UnityEngine.Object.Instantiate(templates[k],root,false);
            else{
                node=new GameObject("Stand").transform;node.SetParent(root,false);
                var lod=node.gameObject.AddComponent<LODGroup>();
                var levels=new LOD[3];
                for(int j=0;j<3;j++){
                    var go=new GameObject("Tree LOD "+j,typeof(MeshFilter),typeof(MeshRenderer));
                    go.transform.SetParent(node,false);
                    go.GetComponent<MeshFilter>().sharedMesh=stands[k].Get(j,this);
                    var r=go.GetComponent<MeshRenderer>();r.sharedMaterial=mats[j];
                    r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;
                    r.lightProbeUsage=LightProbeUsage.Off;r.reflectionProbeUsage=ReflectionProbeUsage.Off;
                    r.motionVectorGenerationMode=MotionVectorGenerationMode.ForceNoMotion;
                    float dist=j==0?Close:j==1?Medium:Range;
                    levels[j]=new LOD(40*.8660254f/dist,new Renderer[]{r});
                }
                lod.SetLODs(levels);lod.fadeMode=LODFadeMode.None;lod.size=40;lod.localReferencePoint=Vector3.zero;
                templates[k]=node;
            }
            node.position=p.bounds.center;
        }
    }
    void Add(int k,Plot plot,Camera eye){
        int bin=plot.variant*4+k;
        batch[bin][used[bin]++]=plot.matrix;
        if(used[bin]==Batch)Flush(bin,eye);
    }
    void Flush(int bin,Camera eye){
        int n=used[bin];if(n==0)return;
        var mesh=stands[bin/4].Get(bin%4,this);var mat=mats[bin%4];
        if(mat.enableInstancing)Graphics.DrawMeshInstanced(mesh,0,mat,batch[bin],n,null,ShadowCastingMode.Off,false,0,eye,LightProbeUsage.Off);
        else for(int i=0;i<n;i++)Graphics.DrawMesh(mesh,batch[bin][i],mat,0,eye);
        used[bin]=0;
    }
    // Only the close neighbourhood needs per-tree shadow positions. Hold a
    // small buffer around the active radius to avoid churn on direction changes.
    Matrix4x4[][] shadows;
    readonly int[] localShadows=new int[192];
    int shadowSlots,shadowCount;
    void ShadowPlot(int index,Camera eye,float distance){
        var plot=plots[index];
        Vector3 c=plot.bounds.center;
        var stamps=shadows[index];
        if(stamps==null){
            localShadows[shadowCount++]=index;
            stands[plot.variant].Describe();
            var trees=stands[plot.variant].trees;
            stamps=shadows[index]=new Matrix4x4[trees.Length];shadowSlots+=trees.Length;
            int ax=FloorToInt((c.x+8000)/40),az=FloorToInt(c.z/40);
            int hash=(ax*173+az*251+ax*az*31)%257;
            bool flipX=hash%2==1,flipZ=hash%4>=2;
            float fx=hash%11*.29f-1.45f,fz=hash%13*.23f-1.38f;
            for(int j=0;j<trees.Length;j++){
                Tree t=trees[j];
                Vector2 u=hash%8>=4?new Vector2(t.site.y,t.site.x):t.site;
                float x=c.x+(flipX?-u.x:u.x)+fx,z=c.z+(flipZ?-u.y:u.y)+fz;
                var p=new Vector3(x+.18f*t.h,.082f,z-.48f*t.h);
                stamps[j]=Matrix4x4.TRS(p,Quaternion.Euler(0,-20.5f,0),new Vector3(t.width,1,t.h*.8f));
            }
        }
        if(shade.enableInstancing)
            Graphics.DrawMeshInstanced(shadowQuad,0,shade,stamps,stamps.Length,null,ShadowCastingMode.Off,false,0,eye,LightProbeUsage.Off);
        else foreach(var m in stamps)Graphics.DrawMesh(shadowQuad,m,shade,0,eye);
    }
    Mesh shadowQuad;
    internal void Render(Camera eye,Plane[] planes,int path,int level,bool diagnostic,float budget,bool test){
        if(level!=load)Inventory(level);
        if(path==0){if(!root)Native();}else Release();
        var cam=eye.transform.position;
        for(int j=shadowCount-1;j>=0;j--){
            int id=localShadows[j];
            if((plots[id].bounds.center-cam).sqrMagnitude<=155*155)continue;
            shadowSlots-=shadows[id].Length;shadows[id]=null;
            localShadows[j]=localShadows[--shadowCount];
        }
        var vp=eye.projectionMatrix*eye.worldToCameraMatrix;
        Visited=0;
        if(!cached||!vp.Equals(lastVP)){
            lastVP=vp;cached=true;seen=total=0;
            int blocks=side/TileSize;
            for(int b=0;b<tiles.Length;b++){
                if(tiles[b].SqrDistance(cam)>Range*Range||!GeometryUtility.TestPlanesAABB(planes,tiles[b]))continue;
                int start=(b/blocks*side+b%blocks)*TileSize;
                Visited+=TileSize*TileSize;
                for(int y=0;y<TileSize;y++)for(int x=0;x<TileSize;x++){
                    int i=start+y*side+x;
                    var bounds=plots[i].bounds;
                    if((bounds.center-cam).sqrMagnitude>Range*Range||!GeometryUtility.TestPlanesAABB(planes,bounds))continue;
                    visible[seen++]=i;total+=stands[plots[i].variant].n;
                }
            }
        }
        // Aim to retain a screen-dependent number of individual distant crowns.
        // A screen-space threshold and a smooth 110 m transition cap the response.
        float allowance=50000*Clamp(Screen.height/980f,.65f,1.4f);
        float radius=Clamp((210+410*budget)*Sqrt(allowance/Max(20000,total/(Extent(level)*Extent(level)))),184,550);
        if(previous!=path||Radius==0||(cam-lastCam).sqrMagnitude>3600)Radius=radius;
        else Radius=MoveTowards(Radius,radius,test?5f:Max(.28f,Time.unscaledDeltaTime*85));
        previous=path;lastCam=cam;
        Shader.SetGlobalFloat("_BlendEdges",path==2?1:0);
        Shader.SetGlobalFloat("_Merge",path==2?Radius:5000);
        Shader.SetGlobalFloat("_Bands",diagnostic?1:0);
        if(!shadowQuad){
            var s=new Model();s.Quad(new Vector3(-1,0,-1),new Vector3(-1,0,1),new Vector3(1,0,1),new Vector3(1,0,-1),Color.white);
            shadowQuad=s.Finish("Canopy shade");
            shadowQuad.bounds=new Bounds(Vector3.zero,new Vector3(3,142,3));
        }
        int reduced=0,reps=0;
        for(int j=0;j<seen;j++){
            int index=visible[j];var plot=plots[index];var stand=stands[plot.variant];
            float d=Vector3.Distance(cam,plot.bounds.center);
            if(d<117)ShadowPlot(index,eye,d);
            if(path==0)continue;
            int k=d<Close?0:d<Medium?1:path==2&&d>Radius+110?3:2;
            if(k==3){if(!stand.shape[3])stand.Describe();reduced+=stand.n;reps+=stand.crowns;}
            Add(k,plot,eye);
            if(path==2){
                if(Abs(d-Close)<9)Add(k==0?1:0,plot,eye);
                else if(Abs(d-Medium)<14)Add(k==1?2:1,plot,eye);
            }
        }
        if(path!=0)for(int i=0;i<used.Length;i++)Flush(i,eye);
        Resident=0;
        foreach(var stand in stands)Resident+=stand.Trim(path==0,this);
        Active=seen;Drawn=total;Reduced=reduced;Representations=total-reduced+reps;Expanded=shadowSlots;
    }
    internal void Dispose(){
        Release();shadows=null;
        foreach(var s in stands)s?.Dispose();
        foreach(var m in mats)UnityEngine.Object.Destroy(m);
        UnityEngine.Object.Destroy(shadowQuad);UnityEngine.Object.Destroy(shade);
    }
}
}
