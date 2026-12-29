using System.Collections.Generic;
using UnityEngine;


namespace Yuan.Showcase
{
// All 40 x 25 buildings share a single mesh. Each face has an integer ID
// for window placement, a window grid and a local UV for the roof edges.
internal sealed class WebCity
{
    readonly List<Vector3> pos=new List<Vector3>(),data=new List<Vector3>();
    readonly List<Color32> colors=new List<Color32>();
    readonly List<int> indices=new List<int>();
    readonly System.Random random;
    WebCity(int seed=101) { random=new System.Random(seed); }
    int id;

    internal static Mesh CityMesh(int nx,int nz,int seed,int streetRows=0)
    {
        var g=new WebCity(seed);
        if(nx>0) g.City(nx,nz,streetRows);
        else g.Base(new Color(.1f,.14f,.22f));
        var uv=new Vector2[g.pos.Count];
        for(int i=0;i<g.id;i++)
        {
            int k=i*4;
            uv[k]=Vector2.zero; uv[k+1]=Vector2.right;
            uv[k+2]=Vector2.one; uv[k+3]=Vector2.up;
        }
        for(int k=0;k<g.indices.Count;k+=3)
        {
            int temp=g.indices[k];
            g.indices[k]=g.indices[k+1];g.indices[k+1]=temp;
        }
        var m=new Mesh{name="13 City "+nx*nz,hideFlags=HideFlags.HideAndDontSave};
        m.SetVertices(g.pos); m.SetColors(g.colors); m.SetUVs(0,g.data); m.uv2=uv;
        m.SetTriangles(g.indices,0); m.RecalculateNormals();
        return m;
    }
    float Rand(float low,float high)=>Mathf.Lerp(low,high,(float)random.NextDouble());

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

}
}
