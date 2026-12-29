#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Yuan.Showcase
{
// Bake the actual L0 mesh once. No atlas building or image readback in WebGL.
public static class LampAtlas
{
    const int Columns=16,Rows=9,W=48,H=64,SS=2,X=W*SS,Y=H*SS;
    const float Step=.026f/SS;
    const string FileName="Assets/Experiments/Showcase/Shaders/LampViews.bytes";

    [MenuItem("Light Lab/WebGL/Rebake lantern atlas")]
    public static void Bake()
    {
        var mesh=LanternField.Lantern(224,196);
        var vertices=mesh.vertices;
        var uv=mesh.uv;
        var indices=mesh.triangles;
        var image=new byte[W*H*Columns*Rows*4];
        var screen=new Vector3[vertices.Length];
        var pigment=new Vector2[vertices.Length];
        var depth=new float[X*Y];
        var nearest=new int[X*Y];
        var sdf=new float[X*Y];
        var tone=new Vector2[X*Y];
        try{
            for(int j=0;j<Rows;j++)for(int i=0;i<Columns;i++){
                float az=i*2*Mathf.PI/Columns,el=(j-4)*10*Mathf.Deg2Rad;
                var forward=new Vector3(Mathf.Sin(az),0,Mathf.Cos(az));
                var toward=forward*Mathf.Cos(el)+Vector3.up*Mathf.Sin(el);
                var right=new Vector3(forward.z,0,-forward.x);
                var up=Vector3.Cross(toward,right);
                for(int v=0;v<vertices.Length;v++){
                    var p=vertices[v];
                    screen[v]=new Vector3(Vector3.Dot(p,right)/Step+X*.5f-.5f,
                        Vector3.Dot(p,up)/Step+Y*.5f-.5f,Vector3.Dot(p,toward));
                    float t=uv[v].y;
                    float a=Mathf.Abs(Vector3.Dot(new Vector3(p.x,0,p.z).normalized,toward));
                    float energy=.87f-.68f*t+.12f*a+.026f*Mathf.Cos(uv[v].x*50.265f);
                    float shade=.8f+.2f*a;
                    // The rim and opening have distinct colors. Fold fine fibers
                    // into the mean response, keeping the large paper ribs.
                    if(t<0){energy=1.09f;shade=.99f;}
                    else if(t>1){energy=0;shade=.85f;}
                    else{
                        float rib=Mathf.Pow(Mathf.Max(0,Mathf.Cos(uv[v].x*50.265f)),18);
                        shade*=1-.045f*rib;
                    }
                    pigment[v]=new Vector2(energy,shade);
                }
                for(int n=0;n<depth.Length;n++)depth[n]=-5;
                for(int k=0;k<indices.Length;k+=3){
                    int ia=indices[k],ib=indices[k+1],ic=indices[k+2];
                    var a=screen[ia];var b=screen[ib];var c=screen[ic];
                    int x0=Mathf.CeilToInt(Mathf.Min(a.x,Mathf.Min(b.x,c.x)));
                    int x1=Mathf.FloorToInt(Mathf.Max(a.x,Mathf.Max(b.x,c.x)));
                    int y0=Mathf.CeilToInt(Mathf.Min(a.y,Mathf.Min(b.y,c.y)));
                    int y1=Mathf.FloorToInt(Mathf.Max(a.y,Mathf.Max(b.y,c.y)));
                    if(x0>x1||y0>y1)continue;
                    b-=a;c-=a;
                    float det=b.x*c.y-b.y*c.x;
                    if(Mathf.Abs(det)<1e-8f)continue;
                    for(int y=y0;y<=y1;y++)for(int x=x0;x<=x1;x++){
                        float s=((x-a.x)*c.y-(y-a.y)*c.x)/det;
                        float t=(b.x*(y-a.y)-b.y*(x-a.x))/det;
                        if(s<-.00001f||t<-.00001f||s+t>1.00001f)continue;
                        int k0=y*X+x;
                        float z=a.z+b.z*s+c.z*t;
                        if(z<=depth[k0])continue;
                        depth[k0]=z;
                        tone[k0]=pigment[ia]*(1-s-t)+pigment[ib]*s+pigment[ic]*t;
                    }
                }
                // Distance from the projected edge. Carry color and depth into
                // the gutter so filtering the silhouette never pulls in black.
                for(int p=0;p<depth.Length;p++){
                    nearest[p]=p;sdf[p]=999;
                    int x=p%X,y=p/X;
                    if(x==0||x==X-1||y==0||y==Y-1)continue;
                    bool inner=depth[p]>-2;
                    if((depth[p-1]>-2)!=inner||(depth[p+1]>-2)!=inner||
                       (depth[p-X]>-2)!=inner||(depth[p+X]>-2)!=inner){
                        sdf[p]=.5f;
                        if(!inner)nearest[p]=depth[p-1]>-2?p-1:depth[p+1]>-2?p+1:depth[p-X]>-2?p-X:p+X;
                    }
                }
                void Take(int p,int q,float ds){
                    if(sdf[q]+ds>=sdf[p])return;
                    nearest[p]=nearest[q];sdf[p]=sdf[q]+ds;
                }
                for(int dir=1;dir>=-1;dir-=2){
                    for(int n=0;n<X*Y;n++){
                        int p=dir==1?n:X*Y-1-n;
                        if(p%X!=0&&p%X!=X-1)Take(p,p-dir,1);
                        if(p-X*dir<0||p-X*dir>=X*Y)continue;
                        Take(p,p-X*dir,1);
                        if(p%X!=0)Take(p,p-X*dir-1,1.4142f);
                        if(p%X!=X-1)Take(p,p-X*dir+1,1.4142f);
                    }
                }
                for(int y=0;y<H;y++)for(int x=0;x<W;x++){
                    float edge=0,z=0,light=0,shade=0;
                    for(int yy=0;yy<SS;yy++)for(int xx=0;xx<SS;xx++){
                        int p=(y*SS+yy)*X+x*SS+xx;
                        bool inside=depth[p]>-2;int q=inside?p:nearest[p];
                        edge+=sdf[p]*Step*(inside?1:-1);
                        z+=depth[q];light+=tone[q].x;shade+=tone[q].y;
                    }
                    int at=((j*H+y)*W*Columns+i*W+x)*4;
                    const float avg=1f/(SS*SS);
                    image[at]=Byte(.5f+edge*avg/.32f);
                    image[at+1]=Byte(.5f+z*avg/1.6f);
                    image[at+2]=Byte(light*avg/1.1f);
                    image[at+3]=Byte(shade*avg);
                }
            }
            File.WriteAllBytes(FileName,image);
            AssetDatabase.ImportAsset(FileName,ImportAssetOptions.ForceSynchronousImport);
            Debug.Log("Lamp atlas "+image.Length+" bytes from "+indices.Length/3+" triangles");
        }finally{Object.DestroyImmediate(mesh);}
    }
    static byte Byte(float x)=>(byte)Mathf.RoundToInt(Mathf.Clamp01(x)*255);
}
}
#endif
