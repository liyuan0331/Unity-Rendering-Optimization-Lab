using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;

namespace Yuan.Valley141
{
// Flat faces keep the painted planes legible even when a mesh is very small.
internal sealed class Model
{
    readonly List<Vector3> pos=new List<Vector3>();
    readonly List<Color32> col=new List<Color32>();
    readonly List<Vector4> attr=new List<Vector4>();
    readonly List<Vector4> target,foliage;
    internal Model(bool withTargets=false){if(withTargets){target=new List<Vector4>();foliage=new List<Vector4>();}}
    readonly List<int> ix=new List<int>();
    internal void Clear(){
        pos.Clear();col.Clear();attr.Clear();target?.Clear();foliage?.Clear();ix.Clear();
        tag=end=palette=Vector4.zero;
    }
    internal Vector4 tag,end,palette;
    internal void Vertex(Vector3 p,Color c){pos.Add(p);col.Add(c);attr.Add(tag);if(target!=null){target.Add(end);foliage.Add(palette);}}
    internal void CloseTri(){int n=pos.Count;ix.Add(n-3);ix.Add(n-2);ix.Add(n-1);}
    internal void Tri(Vector3 a,Vector3 b,Vector3 c,Color tint){
        int n=pos.Count; Vertex(a,tint);Vertex(b,tint);Vertex(c,tint);
        ix.Add(n);ix.Add(n+1);ix.Add(n+2);
    }
    internal void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color tint){
        int n=pos.Count;Vertex(a,tint);Vertex(b,tint);Vertex(c,tint);Vertex(d,tint);
        ix.Add(n);ix.Add(n+1);ix.Add(n+2);ix.Add(n);ix.Add(n+2);ix.Add(n+3);
    }
    internal void Facade(Vector3 a,Vector3 b,float h,Color c,int id){
        float w=Round((b-a).magnitude/2.5f),y=Round(h/3.3f);
        Quad(a,b,b+Vector3.up*h,a+Vector3.up*h,c);
        int n=pos.Count-4;
        attr[n]=new Vector4(0,0,id,1);attr[n+1]=new Vector4(w,0,id,1);
        attr[n+2]=new Vector4(w,y,id,1);attr[n+3]=new Vector4(0,y,id,1);
    }
    internal static Color RGB(int c)=>new Color32((byte)(c>>16),(byte)(c>>8),(byte)c,255);
    internal void Box(Vector3 center,float w,float h,float d,int tint){
        Vector3 p=center-new Vector3(w,h,d)*.5f;
        Vector3 x=Vector3.right*w, y=Vector3.up*h,z=Vector3.forward*d;
        Color c=RGB(tint);
        Quad(p,p+y,p+y+x,p+x,c);Quad(p+z,p+z+x,p+z+x+y,p+z+y,c);
        Quad(p,p+z,p+z+y,p+y,c);Quad(p+x,p+x+y,p+x+z+y,p+x+z,c);
        Quad(p+y,p+y+z,p+y+x+z,p+y+x,c);Quad(p,p+x,p+x+z,p+z,c);
    }
    internal void Bar(Vector3 a,Vector3 b,float width,int tint){
        var dir=(b-a).normalized;
        var axis=Vector3.Cross(dir,Abs(dir.x)<.85f?Vector3.right:Vector3.up).normalized;
        var x=width*axis;var y=width*Vector3.Cross(dir,axis);
        var c=RGB(tint);
        Quad(a+x,a+y,b+y,b+x,c);Quad(a+y,a-x,b-x,b+y,c);
        Quad(a-x,a-y,b-y,b-x,c);Quad(a-y,a+x,b+x,b-y,c);
    }
    internal Mesh Finish(string title,bool targets=false){
        var m=new Mesh{name=title};
        if(pos.Count>=65535)m.indexFormat=IndexFormat.UInt32;
        m.SetVertices(pos);m.SetColors(col);m.SetUVs(0,attr);
        if(targets){m.SetUVs(1,target);m.SetUVs(2,foliage);}
        m.SetTriangles(ix,0);m.RecalculateNormals();
        m.UploadMeshData(true);return m;
    }
}

internal sealed class Scenery
{
    internal static float Hill(float x,float z){
        float e=Clamp01((Abs(x)-11)/120)*Clamp01((z+2)/90);
        return e*(15+9*Sin(.032f*x+.017f*z)+7*Cos(.026f*z-.016f*x)+5*Sin(.064f*x+.048f*z)+20*Clamp01((Abs(x)-90)/180));
    }
    readonly List<Material> mats=new List<Material>();
    readonly List<Mesh> owned=new List<Mesh>();
    readonly Material[] paint=new Material[9];
    readonly Mesh sky,grass,car,tire,shade;
    readonly Material shadow;
    readonly Matrix4x4[] cars=new Matrix4x4[44],wheels=new Matrix4x4[176],contact=new Matrix4x4[44];
    readonly Matrix4x4[] lawn=new Matrix4x4[196];
    readonly Transform scene;
    Transform ridge;

    readonly System.Random gen=new System.Random(704);
    float R(float a,float b)=>Lerp(a,b,(float)gen.NextDouble());
    Mesh Keep(Mesh m){owned.Add(m);return m;}
    internal Scenery(Shader shader, Shader shadeShader){
        scene=new GameObject("Valley road").transform;
        for(int i=0;i<paint.Length;i++){
            var mat=paint[i]=new Material(shader){enableInstancing=SystemInfo.supportsInstancing};
            mat.SetFloat("_Kind",i);mats.Add(mat);
        }
        shadow=new Material(shadeShader){enableInstancing=SystemInfo.supportsInstancing};mats.Add(shadow);
        var b=new Model();b.Box(Vector3.zero,3200,3200,3200,0xffffff);
        sky=Keep(b.Finish("Sky"));
        // Place the sky in the background queue so all opaque surfaces overwrite it.
        paint[0].renderQueue=1000;paint[0].SetFloat("_Depth",0);
        var s=new Model();s.Quad(new Vector3(-1,0,-1),new Vector3(-1,0,1),new Vector3(1,0,1),new Vector3(1,0,-1),Color.white);
        shade=Keep(s.Finish("Car contact"));
        car=Keep(StreetCar.Chassis());tire=Keep(StreetCar.Wheel());
        Land();Town();Highway();grass=Keep(Meadow());
    }
    Transform Place(string name,Model g,int kind)=>Place(name,g.Finish(name),kind);
    Transform Place(string name,Mesh mesh,int kind){
        var node=new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer));
        node.transform.SetParent(scene,false);
        node.GetComponent<MeshFilter>().sharedMesh=Keep(mesh);
        var r=node.GetComponent<MeshRenderer>();r.sharedMaterial=paint[kind];
        r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;
        return node.transform;
    }
    void Land(){
        // Share vertices, write directly into the Unity buffers and keep 16 bit indices.
        const int W=243,H=255,N=W*H,I=(W-1)*(H-1)*6;
        var buffers=Mesh.AllocateWritableMeshData(1);
        var data=buffers[0];
        data.SetVertexBufferParams(N,new VertexAttributeDescriptor(VertexAttribute.Position));
        data.SetIndexBufferParams(I,IndexFormat.UInt16);
        var points=data.GetVertexData<Vector3>();var indices=data.GetIndexData<ushort>();int idx=0;
        for(int j=0;j<H;j++)for(int i=0;i<W;i++){
            int t=j*W+i;
            float x=(i-121)*6f,z=j==0?-560:(j-10)*6;
            if(Abs(i-121)==2)x=Sign(x)*10.25f;
            points[t]=new Vector3(x,Hill(x,z),z);
            if(i==W-1||j==H-1)continue;
            indices[idx++]=(ushort)t;indices[idx++]=(ushort)(t+W);indices[idx++]=(ushort)(t+W+1);
            indices[idx++]=(ushort)t;indices[idx++]=(ushort)(t+W+1);indices[idx++]=(ushort)(t+1);
        }
        var ground=new Mesh{name="Valley floor"};
        data.subMeshCount=1;
        data.SetSubMesh(0,new SubMeshDescriptor(0,I));
        Mesh.ApplyAndDisposeWritableMeshData(buffers,ground);
        ground.RecalculateNormals();
        ground.bounds=new Bounds(new Vector3(0,40,5200),new Vector3(12000,200,12200));
        ground.UploadMeshData(true);
        Place("Meadows",ground,1);
        var mountain=new Model();
        for(int range=0;range<2;range++){
            float radius=range==0?1300:1090;
            const int count=216,levels=9;
            var peaks=new Vector3[count,levels];
            for(int i=0;i<count;i++){
                float a=i*PI*2/count;
                float h=175+65*Sin(7*a)+59*Cos(13*a+range)+R(-44,53)+range*(-72);
                for(int j=0;j<levels;j++){
                    float y=(float)j/(levels-1);
                    float q=a+(1-y)*.062f*Sin(a*14)+R(-.012f,.012f);
                    float d=radius-(1-y)*310+R(-54,54);
                    peaks[i,j]=new Vector3(d*Sin(q),y*(h+88)-85+R(-9,9),475+1.24f*d*Cos(q));
                }
            }
            for(int i=0;i<count;i++)for(int j=0;j<levels-1;j++){
                int k=(i+1)%count;
                Color c=Model.RGB(range==0?0x7787a5:0x506f87)*R(.95f,1.08f);
                mountain.Tri(peaks[i,j],peaks[i,j+1],peaks[k,j],c);
                mountain.Tri(peaks[k,j],peaks[i,j+1],peaks[k,j+1],c*.98f);
            }
        }
        ridge=Place("Ridge",mountain,4);
    }
    internal void SetExtent(int extent){
        ridge.localScale=new Vector3(extent,1+.63f*(extent-1),extent);
        Shader.SetGlobalFloat("_Extent",extent);
    }
    void Town(){
        int id=0;
        for(int row=0;row<8;row++){
            var walls=new Model();var trim=new Model();
            for(int side=-1;side<=1;side+=2)for(int col=0;col<14;col++){
                float x=(25+col*28)*side,z=-25-row*42+R(-4,4);
                float w=R(14,24),d=R(19,31),h=R(16,54)+(col>1?R(0,65):0);
                if(col==2&&row==2&&side==-1)h=148;
                var c=Model.RGB(new[]{0xa3bbbc,0xdbbc9e,0x8298a7,0xc0b29d,0xc6d4d7,0xb17b65}[gen.Next(6)]);
                Vector3 p=new Vector3(x-w/2,0,z-d/2),u=Vector3.right*w,v=Vector3.forward*d;
                walls.Facade(p,p+v,h,c,++id);walls.Facade(p+v,p+v+u,h,c*.9f,++id);
                walls.Facade(p+u+v,p+u,h,c*.84f,++id);walls.Facade(p+u,p,h,c,++id);
                trim.Box(new Vector3(x,h,z),w+.6f,1,d+.6f,0xcad3cf);
                trim.Box(new Vector3(x,h+1,z),w*.6f,2,d*.6f,0x758993);
                if(col==0||id%12==0){
                    for(int j=0;j<4;j++)trim.Box(new Vector3(x-w*.5f+(j%2)*w,h*.5f,z-d*.5f+(j/2)*d),.58f,h,.58f,0x92a3ae);
                    if(col==0){
                        trim.Box(new Vector3(x,3.8f,z),w+3,.52f,d+.8f,side>0?0xec8247:0x38766d);
                        trim.Box(new Vector3(10.85f*side,.1f,z),5.5f,.2f,39,0x96a2a3);
                        for(int j=-1;j<2;j++){
                            trim.Box(new Vector3(10.25f*side,.32f,z+j*12),1.85f,.5f,4.6f,0x777e81);
                            trim.Box(new Vector3(10.25f*side,.88f,z+j*12),1.68f,.65f,4.2f,0x688647);
                        }
                    }
                    for(float y=col==0?15:4;y<h-1;y+=11)trim.Box(new Vector3(x,y,z),w+.8f,.55f,d+.8f,0xc8cdcd);
                }
                if(col>0&&id%20==0){
                    trim.Box(new Vector3(x,h+3,z),w*.68f,6,d*.63f,0x829ba6);
                    trim.Box(new Vector3(x,h+7,z),w*.43f,4,d*.45f,0xc0c8b7);
                }
                if(h>94)trim.Box(new Vector3(x,h+6,z),.36f,12,.36f,0xe47549);
            }
            Place("Street "+row,walls,3);Place("Roofscape "+row,trim,6);
        }
    }
    void Highway(){
        var road=new Model();
        road.Quad(new Vector3(-6.3f,.048f,-500),new Vector3(-6.3f,.048f,1450),
            new Vector3(6.3f,.048f,1450),new Vector3(6.3f,.048f,-500),Color.white);
        Place("National road",road,2);
        for(int k=-2;k<7;k++){
            var rails=new Model();
            for(int side=-1;side<=1;side+=2){
                float x=side*6.86f;
                rails.Box(new Vector3(x,.66f,k*200+100),.11f,.19f,200,0xc0cacf);
                for(int j=0;j<40;j++){
                    float z=k*200+j*5;
                    rails.Box(new Vector3(x,.38f,z),.14f,.76f,.13f,0x697b7d);
                    if(j%2==0)rails.Box(new Vector3(x,.88f,z),.18f,.18f,.18f,0xffbb60);
                    if(j%5==1&&(z<20||j%10==1)){
                        float a=side*7.7f;
                        rails.Box(new Vector3(a,3.8f,z),.12f,7.6f,.12f,0x3f5154);
                        rails.Bar(new Vector3(a,7.2f,z),new Vector3(a-2*side,8.35f,z),.1f,0x435369);
                        rails.Box(new Vector3(a-2.45f*side,8.31f,z),1.2f,.17f,.34f,0xf5dfab);
                    }
                }
            }
            Place("Posts "+k,rails,6);
        }
        // A persistent landmark. Its silhouette is independent of the forest budget.
        var arch=new Model();
        for(int j=0;j<2;j++){
            float z=196+j*100;
            for(int side=-1;side<=1;side+=2){
                float x=side*9.15f;
                arch.Box(new Vector3(x,17,z),1.35f,34,2,0xd95132);
                arch.Box(new Vector3(x,2,z),1.85f,4,2.4f,0x495663);
                arch.Box(new Vector3(x,34,z),1.42f,1.1f,2.1f,0xffc674);
                Vector3 Cable(float t)=>new Vector3(x,33-18*4*t*(1-t),196+t*100);
                if(j==0)for(int e=0;e<20;e++){
                    float t=e*.05f;
                    arch.Bar(Cable(t),Cable(t+.05f),.22f,0xff7954);
                    arch.Bar(Cable(t),new Vector3(x,1,196+t*100),.061f,0xce4b39);
                }
                arch.Bar(new Vector3(x,33,z),new Vector3(x,.6f,z+(j==0?-52:52)),.22f,0xe36648);
            }
            arch.Box(new Vector3(0,30,z),18,2,1.46f,0xd95132);
            arch.Box(new Vector3(0,16,z),18,1.42f,1.46f,0xe86a40);
            for(int s=-1;s<=1;s+=2)arch.Bar(new Vector3(-8.8f*s,17,z),new Vector3(8.8f*s,29,z),.49f,0xc04632);
        }
        Place("Vermilion viaduct",arch,6);
    }
    Mesh Meadow(){
        var g=new Model();
        for(int i=0;i<680;i++){
            float x=R(-5,5),z=R(-5,5),h=R(.13f,.64f);
            float a=R(0,6.28f),r=R(.025f,.09f);
            var p=new Vector3(x,-.1f,z);var w=new Vector3(Cos(a),0,Sin(a))*r;
            var top=p+new Vector3(.06f,h,.03f);
            var c=Model.RGB(i%5==0?0xe3c564:0x9ca839)*R(.72f,1.25f);
            float range=R(.46f,1.18f);
            g.tag=new Vector4(0,range,0,0);g.Vertex(p-w,c);g.Vertex(p+w,c);
            g.tag.x=1;g.Vertex(top,c);g.CloseTri();
            if(i%11==0){
                var flower=Model.RGB(i%3==0?0xf9ece8:0xffb436);
                var b=Vector3.up*.067f;
                g.Quad(top-w,top+b,top+w,top-b,flower);
            }
        }
        var mesh=g.Finish("Windgrass");mesh.bounds=new Bounds(Vector3.zero,new Vector3(11,144,11));return mesh;
    }
    static void Batch(Mesh mesh,Material mat,Matrix4x4[] m,int count,Camera eye){
        if(count==0)return;
        if(mat.enableInstancing) Graphics.DrawMeshInstanced(mesh,0,mat,m,count,null,ShadowCastingMode.Off,false,0,eye,LightProbeUsage.Off);
        else for(int i=0;i<count;i++)Graphics.DrawMesh(mesh,m[i],mat,0,eye);
    }
    internal const float Speed=17;
    internal void Draw(Camera eye,float time,Plane[] planes){
        var cam=eye.transform.position;
        Graphics.DrawMesh(sky,Matrix4x4.Translate(cam),paint[0],0,eye);
        int q=0;
        for(int i=0;i<44;i++){
            int side=(i%2==0?1:-1),lane=i%4<2?0:1;
            float speed=i==0?Speed:(12+(i*13)%11);
            float z=-410+Repeat(238+time*side*speed+i*277.33f,1700);
            float x=side*(1.51f+2.86f*lane);
            var p=new Vector3(x,.055f,z);
            if(!GeometryUtility.TestPlanesAABB(planes,new Bounds(p,Vector3.one*6)))continue;
            var m=Matrix4x4.TRS(p,Quaternion.Euler(0,-90*side,0),Vector3.one*22);
            cars[q]=m;
            contact[q]=Matrix4x4.TRS(p+Vector3.up*.011f,Quaternion.identity,new Vector3(1.48f,1,2.86f));
            var spin=Quaternion.AngleAxis(-time*speed/.374f*Rad2Deg,Vector3.forward);
            for(int j=0;j<4;j++)wheels[q*4+j]=m*Matrix4x4.TRS(new Vector3(j<2?-.064f:.064f,.017f,j%2==0?-.039f:.039f),spin,Vector3.one);
            q++;
        }
        Batch(car,paint[7],cars,q,eye);Batch(tire,paint[7],wheels,4*q,eye);Batch(shade,shadow,contact,q,eye);
        int count=0;
        for(int i=-7;i<7;i++)for(int j=-7;j<7;j++){
            float x=(Floor(cam.x/10)+i+.5f)*10,z=(Floor(cam.z/10)+j+.5f)*10;
            if(Abs(x)<10||z<0||z>=1280||Abs(x)>650)continue;
            var c=new Vector3(x,Hill(x,z),z);
            if((cam-c).sqrMagnitude>75*75||!GeometryUtility.TestPlanesAABB(planes,new Bounds(c,new Vector3(11,17,11))))continue;
            lawn[count++]=Matrix4x4.Translate(new Vector3(x,0,z));
        }
        Batch(grass,paint[5],lawn,count,eye);
    }
    internal void Dispose(){
        // Unity may tear down the scenery root before the camera on scene exit.
        if(scene)UnityEngine.Object.Destroy(scene.gameObject);
        foreach(var m in mats)UnityEngine.Object.Destroy(m);
        foreach(var m in owned)UnityEngine.Object.Destroy(m);
    }
}
}
