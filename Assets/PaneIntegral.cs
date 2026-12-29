using System;
using System.Collections.Generic;
using UnityEngine;

// The atlas is static for a layout. Even when a cell is smaller than a
// pixel its actual lamp state contributes to the sum on this facade only.
internal sealed class PaneIntegral : IDisposable
{
    readonly Texture2D texture;
    readonly int width,height;
    const int Columns=64;
    internal int Bytes=>texture.width*texture.height*4;

    internal PaneIntegral(CityField field)
    {
        var uv=new List<Vector3>();
        field.mesh.GetUVs(0,uv);
        if(uv.Count!=4*(field.count+1))throw new InvalidOperationException("Expected 4 corners per face.");
        for(int i=0;i<field.count;i++)
        {
            Vector3 end=uv[(i+1)*4+2];
            width=Mathf.Max(width,(int)end.y+1);height=Mathf.Max(height,(int)end.z+1);
        }
        int stride=Columns*width,rows=(field.count+Columns-1)/Columns*height;
        var values=new float[stride*rows];
        for(int i=0;i<field.count;i++)
        {
            var end=uv[(i+1)*4+2];
            uint id=(uint)end.x;
            if(id!=i+2)throw new InvalidOperationException("Face numbering changed.");
            int start=i%Columns*width+i/Columns*height*stride;
            for(uint y=0;y<end.z;y++)
            {
                int row=0;
                for(uint x=0;x<end.y;x++)
                {
                    uint h=unchecked(x*1973u+y*9277u+id*26699u);
                    h=unchecked((h^(h>>9))*1597334677u);
                    if(h%7u<2u)row++;
                    int k=start+((int)y+1)*stride+(int)x+1;
                    values[k]=values[k-stride]+row;
                }
            }
        }
        texture=new Texture2D(stride,rows,TextureFormat.RFloat,false,true){
            name="12.5 | Lit window counts",filterMode=FilterMode.Bilinear,
            wrapMode=TextureWrapMode.Clamp,hideFlags=HideFlags.HideAndDontSave};
        texture.SetPixelData(values,0);
        texture.Apply(false,true);
    }
    internal void Bind(Material facade,bool guide)
    {
        facade.SetTexture("_PaneTable",texture);
        facade.SetVector("_Tile",new Vector4(width,height,Columns,guide?1:0));
        facade.SetVector("_InvTable",new Vector4(1f/texture.width,1f/texture.height,0,0));
    }
    public void Dispose()=>CityField.Discard(texture);
}
