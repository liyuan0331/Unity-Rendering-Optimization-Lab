using System;
using System.Collections.Generic;
using UnityEngine;

// One texel per window. RG stores lit and priority-weighted lit.
// BA stores the same two signals after a flux-preserving 3x3 filter.
// All neighbours belong to the same facade. Nothing depends on the camera.
internal sealed class AccentAtlas : IDisposable
{
    const int Columns=64;
    readonly Texture2D texture;
    readonly int width,height;
    internal int Bytes=>texture.width*texture.height*4;

    internal static bool Lit(int x,int y,int id)
    {
        uint h=unchecked((uint)(x*1973+y*9277+id*26699));
        h=unchecked((h^(h>>9))*1597334677u);
        return h%7<2;
    }
    internal static float Priority(int x,int y,int id,int w,int h,Color paint)
    {
        if(!Lit(x,y,id))return 0;
        int near=0;
        for(int j=Math.Max(0,y-1);j<=Math.Min(y+1,h-1);j++)
        for(int i=Math.Max(0,x-1);i<=Math.Min(x+1,w-1);i++)
            if((x!=i || y!=j) && Lit(i,j,id))near++;
        // Use the unlit wall colour, so a moving light cannot re-rank panes.
        float contrast=Mathf.Clamp01((.82f-paint.grayscale)/.6f);
        return Mathf.Clamp01(1-.38f*near)*(.62f+.38f*contrast);
    }

    internal AccentAtlas(CityField field)
    {
        var uv=new List<Vector3>();field.mesh.GetUVs(0,uv);
        var colors=field.mesh.colors;
        if(uv.Count!=4*(field.count+1) || colors.Length!=uv.Count)
            throw new InvalidOperationException("Expected 4 coloured corners per face.");
        for(int i=0;i<field.count;i++)
        {
            Vector3 end=uv[(i+1)*4+2];
            width=Mathf.Max(width,(int)end.y);height=Mathf.Max(height,(int)end.z);
        }
        int stride=Columns*width,rows=(field.count+Columns-1)/Columns*height;
        var pixels=new Color32[stride*rows];
        var lit=new Vector2[width*height];
        for(int i=0;i<field.count;i++)
        {
            int k=(i+1)*4;
            int w=(int)uv[k+2].y,h=(int)uv[k+2].z,id=i+2;
            if((int)uv[k+2].x!=id)throw new InvalidOperationException("Face numbering changed.");
            if(w<=0)continue;
            int start=i%Columns*width+i/Columns*height*stride;
            for(int y=0;y<h;y++)
            {
                var paint=Color.Lerp(colors[k],colors[k+2],(y+.5f)/h);
                for(int x=0;x<w;x++)
                    lit[y*w+x]=new Vector2(Lit(x,y,id)?1:0,Priority(x,y,id,w,h,paint));
            }
            for(int y=0;y<h;y++)
            for(int x=0;x<w;x++)
            {
                Vector2 c=lit[y*w+x],low=Vector2.zero;
                for(int j=-1;j<=1;j++)
                for(int r=-1;r<=1;r++)
                    low+=lit[Mathf.Clamp(y+j,0,h-1)*w+Mathf.Clamp(x+r,0,w-1)]*((r==0?2:1)*(j==0?2:1)/16f);
                pixels[start+y*stride+x]=new Color(c.x,c.y,low.x,low.y);
            }
        }
        texture=new Texture2D(stride,rows,TextureFormat.RGBA32,false,true){
            name="12.6 | Window priorities",filterMode=FilterMode.Bilinear,
            wrapMode=TextureWrapMode.Clamp,hideFlags=HideFlags.HideAndDontSave};
        texture.SetPixelData(pixels,0);texture.Apply(false,true);
    }
    internal void Bind(Material facade,int mode)
    {
        facade.SetTexture("_AccentAtlas",texture);
        facade.SetVector("_AccentTile",new Vector4(width,height,Columns,mode));
        facade.SetVector("_AccentInv",new Vector4(1f/texture.width,1f/texture.height,0,0));
    }
    public void Dispose()=>CityField.Discard(texture);
}
