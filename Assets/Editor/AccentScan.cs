using System;
using System.IO;
using System.Text;
using System.Collections.Generic;
using UnityEngine;
using Object=UnityEngine.Object;

public static partial class RegionExperiment
{
    // A separate control: hold the pixel on the centre of one lit window.
    // Test actual city IDs, without occlusion, shaking or a changing lamp.
    public static void ScanAccents()
    {
        const int half=128,width=169,rows=2*half;
        var t=AccentSetup();
        var field=t.Eye.GetComponent<TrafficStudy>().City.Field;
        var keys=new Vector4[rows*2];
        var uv=new List<Vector3>();field.mesh.GetUVs(0,uv);
        var colors=field.mesh.colors;
        int high=0,low=0;
        var material=new Material(Shader.Find("Hidden/LightLab/AccentProbe"));
        using var buffer=new ComputeBuffer(keys.Length,16);
        using var atlas=new AccentAtlas(field);
        using var prior=new PaneIntegral(field);
        var dst=CanvasStudy.Target(width,rows,1,0);
        var img=new Texture2D(width,rows,TextureFormat.RGB24,false,true);
        try
        {
            for(int i=0;i<field.count && (high<half || low<half);i++)
            {
                int k=(i+1)*4,w=(int)uv[k+2].y,h=(int)uv[k+2].z,id=i+2;
                for(int y=0;y<h;y++)
                for(int x=0;x<w;x++)
                {
                    if(!AccentAtlas.Lit(x,y,id))continue;
                    var paint=Color.Lerp(colors[k],colors[k+2],(y+.5f)/h);
                    float q=AccentAtlas.Priority(x,y,id,w,h,paint);
                    int row;
                    if(q>=.8f && high<half)row=high++;
                    else if(q<=.2f && low<half)row=half+low++;
                    else continue;
                    keys[row*2]=new Vector4(id,x+.5f,y+.5f,w);
                    keys[row*2+1]=new Vector4(paint.r,paint.g,paint.b,h);
                }
            }
            if(high+low!=rows)throw new InvalidDataException("Panel sample too small.");
            buffer.SetData(keys);material.SetBuffer("_Samples",buffer);
            prior.Bind(material,false);
            var csv=new StringBuilder("path,priority,span,windows,red,reference,mae,max_step,reverse8\n");
            foreach(string path in new[]{"Prior","Uniform","Accent"})
            {
                material.SetInt("_Prior",path=="Prior"?1:0);
                atlas.Bind(material,path=="Uniform"?3:1);
                Graphics.Blit(Texture2D.blackTexture,dst,material);
                ReadEdge(dst,img);
                var rgb=img.GetRawTextureData();
                if(rgb[0]!=255 || rgb[1]!=255 || rgb[3*168+1]>249)throw new InvalidDataException("Probe failed.");
                for(int band=0;band<2;band++)
                for(int x=0;x<width;x++)
                {
                    int sum=0,truth=0,error=0,peak=0,reverse=0;
                    for(int j=0;j<half;j++)
                    {
                        // The blue tag distinguishes the two bands after readback.
                        int row=band*half+j;
                        if(rgb[2]<128)row=rows-1-row;
                        int k=3*(row*width+x);
                        sum+=rgb[k];truth+=rgb[k+1];error+=Math.Abs(rgb[k]-rgb[k+1]);
                        if(x==0)continue;
                        int d=rgb[k]-rgb[k-3];
                        peak=Math.Max(peak,Math.Abs(d));
                        if(x<2)continue;
                        int prev=rgb[k-3]-rgb[k-6];
                        if(d*prev<0 && Math.Min(Math.Abs(d),Math.Abs(prev))>=8)reverse++;
                    }
                    csv.AppendLine(FormattableString.Invariant($"{path},{(band==0?"High":"Low")},{.48+.005*x:F3},{half},{sum/(double)half:F5},{truth/(double)half:F5},{error/(double)half:F5},{peak},{reverse}"));
                }
            }
            File.WriteAllText(AccentFolder+"/scan.csv",csv.ToString());
            Debug.Log($"Lab126 scanned {rows} windows at {width} scales");
        }
        finally
        {
            RenderTexture.active=null;t.Release();Object.DestroyImmediate(img);Object.DestroyImmediate(dst);Object.DestroyImmediate(material);
        }
    }
}
