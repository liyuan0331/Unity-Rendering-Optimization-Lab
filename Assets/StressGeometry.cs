using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// Each opaque test is a single static mesh. IDs refer to visible faces,
// not draw calls. A bent leaf keeps one ID over all of its triangles.
internal sealed class StressGeometry
{
    readonly List<Vector3> pos=new List<Vector3>(),data=new List<Vector3>();
    readonly List<Color32> colors=new List<Color32>();
    readonly List<int> indices=new List<int>();
    readonly System.Random random;
    StressGeometry(int seed=101) { random=new System.Random(seed); }
    int id;

    // 11. Record the actual quad corners for lighting receivers and attach
    // local UVs. Keep CPU-readable triangles for Unity's Standard comparison.
    internal static Mesh CityMesh(int nx,int nz,int seed,out Vector4[] faces,int streetRows=0)
    {
        var g=new StressGeometry(seed);
        if(nx>0) g.City(nx,nz,streetRows);
        else g.Base(new Color(.1f,.14f,.22f));
        faces=new Vector4[3*(g.id-1)];
        var uv=new Vector2[g.pos.Count];
        for(int i=0;i<g.id;i++)
        {
            int k=i*4;
            uv[k]=Vector2.zero; uv[k+1]=Vector2.right;
            uv[k+2]=Vector2.one; uv[k+3]=Vector2.up;
            if(i==0) continue;
            int start=3*(i-1);
            faces[start]=g.pos[k];
            faces[start+1]=g.pos[k+1]-g.pos[k];
            faces[start+2]=g.pos[k+3]-g.pos[k];
        }
        for(int k=0;k<g.indices.Count;k+=3)
        {
            int temp=g.indices[k];
            g.indices[k]=g.indices[k+1];g.indices[k+1]=temp;
        }
        var m=new Mesh{name="11 City "+nx*nz,hideFlags=HideFlags.HideAndDontSave};
        m.SetVertices(g.pos); m.SetColors(g.colors); m.SetUVs(0,g.data); m.uv2=uv;
        m.SetTriangles(g.indices,0); m.RecalculateNormals();
        return m;
    }
    float Rand(float low,float high)=>Mathf.Lerp(low,high,(float)random.NextDouble());

    internal static Mesh Create(StressStudy.Case mode)
    {
        var g=new StressGeometry();
        switch(mode)
        {
            case StressStudy.Case.City100: g.City(10,10); break;
            case StressStudy.Case.City1000: g.City(40,25); break;
            case StressStudy.Case.Meadow: g.Meadow(); break;
            case StressStudy.Case.Rods: g.Fence(false); break;
            case StressStudy.Case.Wire: g.Fence(true); break;
            default: throw new System.ArgumentOutOfRangeException(nameof(mode));
        }
        var mesh=new Mesh {name=mode.ToString(),hideFlags=HideFlags.HideAndDontSave,indexFormat=IndexFormat.UInt32};
        mesh.SetVertices(g.pos);
        mesh.SetColors(g.colors);
        mesh.SetUVs(0,g.data);
        mesh.SetTriangles(g.indices,0);
        mesh.UploadMeshData(true);
        return mesh;
    }

    void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color lo,Color hi,int columns=0,int rows=0)
    {
        int n=pos.Count;
        pos.Add(a);pos.Add(b);pos.Add(c);pos.Add(d);
        colors.Add(lo);colors.Add(lo);colors.Add(hi);colors.Add(hi);
        float x=columns==0 ? -1:0, end=columns==0 ? -1:columns;
        data.Add(new Vector3(id,x,0));data.Add(new Vector3(id,end,0));
        data.Add(new Vector3(id,end,rows));data.Add(new Vector3(id,x,rows));
        indices.Add(n);indices.Add(n+1);indices.Add(n+2);
        indices.Add(n);indices.Add(n+2);indices.Add(n+3);
    }

    void Base(Color color)
    {
        ++id;
        Quad(new Vector3(-1,.008f,-1),new Vector3(1,.008f,-1),
            new Vector3(1,.008f,1),new Vector3(-1,.008f,1),color,color*.68f);
    }

    void City(int nx,int nz,int streetRows=0)
    {
        Base(new Color(.1f,.14f,.22f));
        Color[] stone={new Color(.44f,.67f,.77f),new Color(.68f,.78f,.82f),
            new Color(.86f,.57f,.36f),new Color(.39f,.48f,.64f),new Color(.47f,.71f,.72f)};
        for(int z=0;z<nz;z++)
        for(int x=0;x<nx;x++)
        {
            int row=z<nz/2?z:z+streetRows;
            float px=(x+.5f)*2/nx-1, pz=(row+.5f)*2/(nz+streetRows)-1;
            float w=Rand(.55f,.89f)/nx,d=Rand(.55f,.89f)/(nz+streetRows);
            float peak=Mathf.Exp(-2.1f*(px*px+(pz-.24f)*(pz-.24f)));
            float h=.06f+Rand(.08f,.50f)*(.95f+.44f*pz)+peak*Mathf.Pow(Rand(0,1),2)*.94f;
            if(streetRows>0 && (z==nz/2-1 || z==nz/2))h=Mathf.Min(h,.12f+.12f*Mathf.Abs(px));
            Color paint=stone[random.Next(stone.Length)]*Rand(.88f,1.08f);
            var v=new Vector3(px-w,.008f,pz-d);
            var u=Vector3.right*(2*w);var r=Vector3.forward*(2*d);var t=Vector3.up*h;
            void Wall(Vector3 a,Vector3 b,float light)
            {
                ++id;
                Quad(a,b,b+t,a+t,paint*(light*.42f),paint*light,
                    Mathf.Max(1,Mathf.RoundToInt((b-a).magnitude/.026f)),Mathf.Max(2,Mathf.RoundToInt(h/.036f)));
            }
            Wall(v,v+u,.91f); Wall(v+u,v+u+r,.63f);
            Wall(v+u+r,v+r,.8f); Wall(v+r,v,1.09f);
            ++id;
            Color roof=Color.Lerp(paint,new Color(1,.94f,.81f),.47f);
            Quad(v+t,v+u+t,v+u+r+t,v+r+t,roof*.91f,roof);
        }
    }

    void Meadow()
    {
        Base(new Color(.07f,.145f,.13f));
        for(int i=0;i<12000;i++)
        {
            float x=Rand(-.98f,.98f),z=Rand(-.98f,.98f);
            float wave=.5f+.5f*Mathf.Sin(6*x+2*z+Mathf.Sin(z*7));
            float h=Rand(.12f,.46f)*(.84f+.32f*wave+.33f*z);
            float a=Rand(0,2*Mathf.PI),w=Rand(.002f,.008f);
            var center=new Vector3(x,.008f,z);
            var width=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*w;
            var bend=new Vector3(Rand(-.32f,.32f)+.10f,0,Rand(-.21f,.21f))*h;
            Color root=new Color(.025f,.11f,.115f)*Rand(.65f,1.35f);
            Color tip=Color.Lerp(new Color(.21f,.63f,.44f),new Color(.89f,.92f,.33f),wave*Rand(.28f,1))*Rand(.58f,1.22f);
            ++id;
            var last=center;var side=width;
            for(int j=1;j<=3;j++)
            {
                float t=j/3f;
                var point=center+Vector3.up*(t*h)+bend*(t*t);
                var edge=width*(1-t*t);
                Quad(last-side,last+side,point+edge,point-edge,Color.Lerp(root,tip,t-1/3f),Color.Lerp(root,tip,t));
                last=point;side=edge;
            }
        }
        for(int i=0;i<170;i++)
        {
            var p=new Vector3(Rand(-.96f,.96f),.009f,Rand(-.96f,.96f));
            var top=p+new Vector3(Rand(-.07f,.07f),Rand(.28f,.61f)+p.z*.14f,0);
            var stem=Vector3.right*.0014f;
            ++id;
            Quad(p-stem,p+stem,top+stem,top-stem,new Color(.1f,.18f,.04f),new Color(.55f,.73f,.16f));
            Color flower=i%3==0 ? new Color(1,.96f,.82f):new Color(1,.49f,.12f);
            float radius=Rand(.013f,.033f);
            float tilt=Rand(.14f,.98f);
            var axis=new Vector3(0,tilt,1-tilt).normalized;
            for(int j=0;j<7;j++)
            {
                float a=j*Mathf.PI*2/7+i;
                var dir=(Vector3.right*Mathf.Cos(a)+axis*Mathf.Sin(a))*radius;
                var across=(axis*Mathf.Cos(a)-Vector3.right*Mathf.Sin(a))*(radius*.29f);
                ++id;
                Quad(top,top+dir*.6f-across,top+dir+Vector3.up*.003f,top+dir*.6f+across,
                    new Color(1,.68f,.12f),flower);
            }
        }
    }

    // 12.4 keeps the original panels for hardware samples. The second path
    // needs both endpoints and the physical half width before rasterization.
    internal static Mesh DenseFence(bool wire,int density)
    {
        var g=new StressGeometry();
        g.Fence(wire,density);
        int n=g.pos.Count;
        var a=new Vector3[n];var b=new Vector3[n];var side=new Vector3[n];var uv=new Vector2[n];
        for(int i=0;i<n;i+=4)
        for(int j=0;j<4;j++)
        {
            a[i+j]=(g.pos[i]+g.pos[i+1])*.5f;
            b[i+j]=(g.pos[i+2]+g.pos[i+3])*.5f;
            side[i+j]=(g.pos[i+1]-g.pos[i])*.5f;
            uv[i+j]=new Vector2(j>=2?1:0,j==1 || j==2?1:-1);
        }
        var mesh=new Mesh{name="12.4 | "+(wire?"Wire ":"Rods ")+density,hideFlags=HideFlags.HideAndDontSave};
        mesh.SetVertices(g.pos);mesh.SetColors(g.colors);mesh.uv=uv;
        mesh.SetUVs(1,a);mesh.SetUVs(2,b);mesh.SetUVs(3,side);
        mesh.SetTriangles(g.indices,0);mesh.UploadMeshData(true);
        return mesh;
    }
    void Fence(bool wire,int density=1)
    {
        Color metal=new Color(.08f,.14f,.2f),bright=new Color(.85f,.52f,.19f);
        void Strip(Vector2 a,Vector2 b,float w,float z,Color paint)
        {
            ++id;
            var p=new Vector3(a.x,a.y,z);var q=new Vector3(b.x,b.y,z);
            var side=Vector3.Cross(q-p,Vector3.forward).normalized*(w*.5f);
            Quad(p-side,p+side,q+side,q-side,paint*.68f,paint*1.16f);
        }
        if(!wire)
        {
            for(int i=0;i<240*density;i++)
            {
                float x=(i+.5f)/(120*density)-1;
                float w=.00044f+.0024f*i/(240*density-1);
                float h=1.28f+.24f*Mathf.Sin(5*x)+.12f*Mathf.Cos(13*x);
                Strip(new Vector2(x,0),new Vector2(x,h),w,-1.035f,i%5==0 ? bright:metal);
            }
        }
        else
        {
            // Clip each diagonal to the 2 x 1.8 metre frame. The two
            // directions are on different planes, so crossings have real depth.
            for(int layer=0;layer<2;layer++)
            for(int i=0;i<190*density;i++)
            {
                float b=density==1?-.99f+i*.02f:-1+(i+.5f)*(.02f/density);
                float start=Mathf.Max(-1,-b),end=Mathf.Min(1,1.8f-b);
                float flip=layer==0 ? 1:-1;
                Strip(new Vector2(start*flip,start+b),new Vector2(end*flip,end+b),
                    .00082f,-1.032f-.002f*layer,i%12==0 ? bright:metal);
            }
        }
        for(int i=-1;i<=1;i+=2)
            Strip(new Vector2(i,0),new Vector2(i,1.8f),.027f,-1.045f,bright);
        Strip(new Vector2(-1,0),new Vector2(1,0),.027f,-1.045f,bright);
        if(wire) Strip(new Vector2(-1,1.8f),new Vector2(1,1.8f),.027f,-1.045f,bright);
    }
}
