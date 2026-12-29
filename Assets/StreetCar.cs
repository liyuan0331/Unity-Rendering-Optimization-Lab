using System.Collections.Generic;
using UnityEngine;

// A small hard-surface model in millimetres. Flat panels carry a paint
// colour and an emission flag. The four instances share one rolling mesh.
internal sealed class StreetCar
{
    readonly List<Vector3> pos=new List<Vector3>();
    readonly List<int> tris=new List<int>();
    readonly List<Color32> color=new List<Color32>();
    const int Amber=0xFFAB16, Trim=0x182535, Rubber=0x15202A, Glass=0x234560,
        Cream=0xFFF0C0, Red=0xFF3921, Alloy=0xB6CFD6;
    static Vector3 P(float x,float y,float z)=>new Vector3(x,y,z);
    void Point(Vector3 p,int rgb)
    {
        pos.Add(.001f*p);
        color.Add(new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,(byte)(rgb>>24)));
    }
    void Tri(Vector3 a,Vector3 b,Vector3 c,int rgb)
    {
        int i=pos.Count;
        Point(a,rgb);Point(b,rgb);Point(c,rgb);
        tris.Add(i);tris.Add(i+1);tris.Add(i+2);
    }
    void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,int rgb)
    {
        int i=pos.Count;
        Point(a,rgb);Point(b,rgb);Point(c,rgb);Point(d,rgb);
        tris.Add(i);tris.Add(i+1);tris.Add(i+2);
        tris.Add(i);tris.Add(i+2);tris.Add(i+3);
    }
    Vector3[] Ring(float x0,float x1,float y,float z,float r)
    {
        return new[]{P(x0+r,y,-z),P(x1-r,y,-z),P(x1,y,-z+r),P(x1,y,z-r),
            P(x1-r,y,z),P(x0+r,y,z),P(x0,y,z-r),P(x0,y,-z+r)};
    }
    void Band(Vector3[] a,Vector3[] b,int paint)
    {
        for(int i=0;i<8;i++){int j=(i+1)%8;Quad(a[i],b[i],b[j],a[j],paint);}
    }
    void Cap(Vector3[] ring,int paint)
    {
        Vector3 p=(ring[0]+ring[4])*.5f;
        for(int i=0;i<8;i++)Tri(p,ring[(i+1)%8],ring[i],paint);
    }
    void Box(float x,float y,float z,float dx,float dy,float dz,int paint)
    {
        var a=P(x-dx/2,y-dy/2,z-dz/2);
        var u=P(dx,0,0);var v=P(0,dy,0);var w=P(0,0,dz);
        Quad(a,a+v,a+u+v,a+u,paint);
        Quad(a+w,a+w+u,a+w+u+v,a+w+v,paint);
        Quad(a,a+w,a+w+v,a+v,paint);Quad(a+u,a+u+v,a+u+v+w,a+u+w,paint);
        Quad(a+v,a+v+w,a+v+w+u,a+v+u,paint);Quad(a,a+u,a+u+w,a+w,paint);
    }
    Mesh Finish(string name)
    {
        var m=new Mesh{name=name,hideFlags=HideFlags.HideAndDontSave};
        m.SetVertices(pos);m.SetColors(color);m.SetTriangles(tris,0);
        m.RecalculateNormals();
        return m;
    }
    internal static Mesh Chassis()
    {
        var b=new StreetCar();
        var sill=b.Ring(-98,99,10,39,9);
        var lip=b.Ring(-103,103,17,43,9);
        var belt=b.Ring(-101,102,36,43,10);
        var hood=b.Ring(-96,95,44,39,9);
        b.Band(sill,lip,Trim);b.Band(lip,belt,Amber);b.Band(belt,hood,0xFFB722);b.Cap(hood,Amber);
        var glass0=b.Ring(-81,59,44,38,7);
        var glass1=b.Ring(-60,30,73,32,8);
        var roof=b.Ring(-58,29,77,30,7);
        b.Band(glass0,glass1,Glass);b.Band(glass1,roof,Amber);b.Cap(roof,Amber);
        // Door frames, side mouldings and mirrors.
        foreach(int s in new[]{-1,1})
        {
            void Pillar(float x0,float x1,float d,int paint)
            {
                var a=P(x0,44,s*38.3f);var c=P(x1,73,s*32.3f);
                b.Quad(a,c,c+Vector3.right*d,a+Vector3.right*d,paint);
            }
            Pillar(-74,-52,5,Amber);Pillar(-21,-20,4,Trim);Pillar(48,18,4,Amber);
            b.Box(-9,42,39.8f*s,137,2,1.3f,Trim);
            b.Box(-1,21,43.2f*s,89,2,1,Trim);
            b.Box(-1,30,43.25f*s,86,8,1,Trim);
            for(int i=0;i<18;i++)b.Box(-41+i*4.6f,28+(i%2)*4,43.9f*s,4.4f,3.8f,.55f,Cream);
            b.Box(-35,38,42.5f*s,11,1.7f,2,Trim);
            b.Box(9,38,42.5f*s,11,1.7f,2,Trim);
            b.Box(40,47,40*s,4,3,7,Trim);b.Box(40,49,45*s,8,5,6,Amber);
            b.Box(102,30,24*s,4,10,17,Trim);
            b.Box(104,30,24*s,2,6,13,Cream|0x1000000);
            b.Box(-101,31,24*s,4,9,16,Red|0x1000000);
        }
        b.Box(102,24,0,3,12,29,Trim);
        for(int i=-1;i<=1;i++)b.Box(104,24+i*3,0,1,1,26,Alloy);
        b.Box(-102,23,0,3,7,22,Cream);
        b.Box(102,14,0,5,4,70,Trim);b.Box(-102,15,0,6,4,69,Trim);
        b.Box(-16,78,0,18,3,34,Trim);
        b.Box(-16,82,0,14,6,29,Cream|0x1000000);
        string[] letters={"111010101010111","010101101010010","010111010010010","010101101010010","010101101010111"};
        for(int y=0;y<5;y++)for(int x=0;x<15;x++)
            if(letters[y][x]=='1')b.Box(-8.85f,84-y,(7-x)*1.6f,.5f,1,1.58f,Trim);
        return b.Finish("11.3 | Checker cab");
    }
    internal static Mesh Wheel()
    {
        var b=new StreetCar();
        const int n=24;
        Vector3 Rim(int i,float r,float z)=>P(Mathf.Cos(i*2*Mathf.PI/n)*r,Mathf.Sin(i*2*Mathf.PI/n)*r,z);
        for(int i=0;i<n;i++)
        {
            int j=i+1;
            b.Quad(Rim(i,17,-6),Rim(j,17,-6),Rim(j,17,6),Rim(i,17,6),Rubber);
            foreach(int s in new[]{-1,1})
            {
                void Band(float r0,float z0,float r1,float z1,int paint)
                {
                    if(s>0)b.Quad(Rim(i,r0,z0),Rim(j,r0,z0),Rim(j,r1,z1),Rim(i,r1,z1),paint);
                    else b.Quad(Rim(j,r0,-z0),Rim(i,r0,-z0),Rim(i,r1,-z1),Rim(j,r1,-z1),paint);
                }
                Band(17,6,15,8,0x25303B);Band(15,8,10,8,Rubber);
                Band(10,8,8,8.5f,Alloy);Band(8,8.5f,3,8.5f,i%4==0?Alloy:Trim);
                Band(3,8.5f,0,9,Amber);
            }
        }
        return b.Finish("11.3 | Wheel");
    }
}
