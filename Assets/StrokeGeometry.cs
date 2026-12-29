using System.Collections.Generic;
using UnityEngine;

// Finite 3D segments, grouped by fixture. The vertex shader projects the
// two end points before constructing a quad in final pixel coordinates.
internal sealed class StrokeGeometry
{
    readonly List<Vector3> pos=new List<Vector3>(),ends=new List<Vector3>();
    readonly List<Vector2> corners=new List<Vector2>();
    readonly List<Color32> colors=new List<Color32>();
    readonly List<int> indices=new List<int>();
    static Color32 Ink(int hex)=>new Color32((byte)(hex>>16),(byte)(hex>>8),(byte)hex,255);
    void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,int lo,int hi)
    {
        int n=pos.Count;
        pos.Add(a);pos.Add(b);pos.Add(c);pos.Add(d);
        colors.Add(Ink(lo));colors.Add(Ink(lo));colors.Add(Ink(hi));colors.Add(Ink(hi));
        indices.Add(n);indices.Add(n+1);indices.Add(n+2);
        indices.Add(n);indices.Add(n+2);indices.Add(n+3);
    }
    void Line(float x,float y,float u,float v,int color)
    {
        var a=new Vector3(x,y,0);
        Quad(a,a,a,a,color,color);
        for(int i=0;i<4;i++)ends.Add(new Vector3(u,v,0));
        corners.Add(new Vector2(0,-1));corners.Add(new Vector2(1,-1));
        corners.Add(new Vector2(1,1));corners.Add(new Vector2(0,1));
    }
    Mesh Build(string label)
    {
        var m=new Mesh{name=label,hideFlags=HideFlags.HideAndDontSave};
        m.SetVertices(pos);m.SetColors(colors);
        if(ends.Count>0){m.SetUVs(0,corners);m.SetUVs(1,ends);}
        m.SetTriangles(indices,0);m.UploadMeshData(true);
        return m;
    }
    internal static Mesh Lines(int shot)
    {
        var g=new StrokeGeometry();
        switch(shot)
        {
            case 0:g.Line(0,-214,0,214,0xffffff);break;
            case 1:
                for(int i=-3;i<=3;i++)
                    g.Line(-440,62*i-34,440,62*i+34+9*i,i==0?0xffba70:0xefefe7);
                break;
            case 2:g.Line(-242,0,242,0,0xffffff);break;
            case 3:
                foreach(int side in new[]{-1,1})
                for(int i=0;i<12;i++)
                {
                    float top=112+6*i;
                    g.Line(side*244,top,side*(209-18*i),-82,0x12283b);
                    g.Line(side*244,top,side*(289+30*i),-82,0x12283b);
                }
                break;
        }
        return g.Build("12.3 | Strokes "+shot);
    }
    void Rect(float l,float b,float r,float t,float z,int lo,int hi=-1)
    {
        Quad(new Vector3(l,b,z),new Vector3(r,b,z),new Vector3(r,t,z),new Vector3(l,t,z),lo,hi<0?lo:hi);
    }
    void Sun(float x,float y,float radius,float z)
    {
        var c=new Vector3(x,y,z);
        Vector3 Rim(int i)=>c+radius*new Vector3(Mathf.Cos(i*Mathf.PI/48),Mathf.Sin(i*Mathf.PI/48),0);
        for(int i=0;i<96;i++)Quad(c,c,Rim(i),Rim(i+1),0xfff8cf,0xfff3bd);
    }
    void Ridge(int seed,int baseY,int z,int lo,int hi)
    {
        float Height(float x)=>baseY+32*Mathf.Sin(.009f*x+seed)+22*Mathf.Sin(.016f*x+seed*3)
            +8*Mathf.Sin(.043f*x+seed)+3*Mathf.Cos(.143f*x);
        for(int x=-3000;x<3000;x+=12)
            Quad(new Vector3(x,-400,z),new Vector3(x+12,-400,z),
                new Vector3(x+12,Height(x+12),z),new Vector3(x,Height(x),z),lo,hi);
    }
    // A small depth test with moving perspective. No baked wire texture.
    internal static Mesh Bridge()
    {
        var g=new StrokeGeometry();
        g.Rect(-4000,-600,4000,0,780,0xf28964,0xffcc89);
        g.Rect(-4000,0,4000,740,780,0xffcc89,0x347396);
        g.Rect(-4000,740,4000,2400,780,0x347396);
        g.Sun(-86,113,88,700);
        g.Ridge(7,22,510,0xfab082,0xe79a71);
        g.Ridge(11,-24,360,0xe49e78,0xad7771);
        g.Ridge(5,-72,160,0xa67770,0x55647a);
        g.Rect(-4000,-2100,4000,-139,80,0x143346,0x143346);
        g.Rect(-4000,-620,4000,-139,79,0x15344a,0x75b1b8);
        var random=new System.Random(123);
        for(int i=0;i<180;i++)
        {
            float v=(float)random.NextDouble();
            float x=i<85?-65+((float)random.NextDouble()-.5f)*(45+v*145):random.Next(-1200,1200);
            float y=-145-280*v;
            g.Rect(x,y,x+random.Next(5,42),y+1+2*v,77,i<85?(i%2==0?0xffd791:0xf3966a):0x57909e);
        }
        foreach(int s in new[]{-1,1})
        {
            float x=s*244;
            g.Rect(x-20,-202,x+20,-173,-10,0x1b3444);
            g.Rect(x-10,-179,x+10,-65,-11,0x18394b);
            g.Rect(x-9,-78,x+9,196,-12,0x172b3b,0x30475a);
            g.Rect(x-9,-76,x-5,196,-13,0xe06543,0xf9945b);
            g.Rect(x-9,192,x+9,198,-14,0xff7c4c);
        }
        g.Rect(-1400,-92,1400,-76,-16,0x162937);
        g.Rect(-1400,-78,1400,-75,-17,0xe97752);
        g.Rect(-1400,-84,1400,-81,-17,0x425768);
        // Near observation mast crosses the far cables. Solid silhouettes
        // write real depth, so the support of a brush must not paint over it.
        g.Rect(105,-480,121,96,-280,0x102333,0x203446);
        g.Rect(94,71,132,78,-281,0x182b3d);
        g.Rect(98,78,128,100,-282,0x233d4f);
        g.Rect(101,81,125,97,-283,0xff8052,0xffe894);
        g.Rect(107,80,109,99,-284,0x182b3d);
        g.Rect(117,80,119,99,-284,0x182b3d);
        g.Rect(93,100,133,104,-285,0x142737);
        var peak=new Vector3(113,116,-285);
        g.Quad(new Vector3(94,104,-285),new Vector3(132,104,-285),peak,peak,0x182d40,0x354c5a);
        g.Rect(111,-480,121,71,-281,0x21394b,0x425969);
        return g.Build("12.3 | Bridge");
    }
}
