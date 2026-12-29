using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;
using TrafficPass=TrafficStudy.Pass;
using Lens=TrafficStudy.Lens;

public static partial class RegionExperiment
{
    // Match all road texels, including pixels occluded by traffic or off screen.
    // The full reference has its own persistent target and dispatches W x H.
    public static void CheckTraffic()
    {
        TrafficViews();
        var t=TrafficSetup();
        using var control=new RoadShadow(AssetDatabase.LoadAssetAtPath<ComputeShader>("Assets/RoadShadow.compute"));
        const int area=RoadShadow.W*RoadShadow.H;
        var pixels=new uint[area];
        var expected=new uint[area];
        var csv=new StringBuilder("layout,frame,test,x,phase,work,nonzero,mismatch,builds,static_updates\n");
        var cam=t.Eye;
        var rt=NativeTarget(cam,960,600,1);
        var copy=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false,true);
        byte[] Capture()
        {
            cam.Render();ReadEdge(rt,copy);return copy.GetRawTextureData();
        }
        try
        {
            int pictures=0;
            for(int scene=0;scene<3;scene++)
            {
                t.Select(scene);
                t.RenderState(0,TrafficStudy.LampStart,Lens.Follow,TrafficPass.Local);
                int initial=t.City.Sky.Builds;
                for(int i=0;i<320;i++)
                {
                    bool teleport=i>=240;
                    bool hidden=i>=300 && (i%2==1);
                    float x=teleport?(i%2==0?-.723f:.72f):TrafficStudy.Position(i/720f);
                    float light=i<120?TrafficStudy.LampStart:i<240?i/360f:Mathf.Repeat(i*.381966f,1);
                    string test=i<120?"car":i<240?"both":i<300?"jump":"hide";
                    int prev=t.City.Sky.Updates;
                    t.RenderState(x,light,Lens.Follow,TrafficPass.Local,!hidden);
                    int work=t.Road.Work,sky=t.City.Sky.Updates-prev;
                    control.Paint(t.City,t.Location,t.Center,true,!hidden,true);
                    var a=AsyncGPUReadback.Request(t.Road.texture);
                    var b=AsyncGPUReadback.Request(control.texture);
                    a.WaitForCompletion();b.WaitForCompletion();
                    if(a.hasError || b.hasError)throw new IOException("Road readback failed.");
                    a.GetData<uint>().CopyTo(pixels);b.GetData<uint>().CopyTo(expected);
                    int mismatch=0,ink=0;
                    for(int j=0;j<area;j++)
                    {
                        if(pixels[j]!=expected[j])mismatch++;
                        if(pixels[j]!=0)ink++;
                    }
                    csv.AppendLine(FormattableString.Invariant($"{scene+1},{i},{test},{x:F6},{light:F6},{work},{ink},{mismatch},{t.City.Sky.Builds-initial},{sky}"));
                    if(mismatch>0 || (ink==0)!=hidden || t.City.Sky.Builds!=initial || (i<120 && sky!=0))
                        throw new Exception($"Traffic mismatch layout {scene} at {i}, incorrect {mismatch}, marked {ink}");
                    if(i%20==0 || i==305)
                    {
                        var first=Capture();
                        t.RenderState(x,light,Lens.Follow,TrafficPass.Local,!hidden);
                        if(t.Road.Work!=0)throw new Exception("Stationary car redrew");
                        t.RenderState(x,light,Lens.Follow,TrafficPass.Full,!hidden,false,true);
                        if(!System.Linq.Enumerable.SequenceEqual(first,Capture()))throw new Exception("Final RGB mismatch");
                        pictures++;
                    }
                }
            }
            File.WriteAllText($"{TrafficFolder}/checks.csv",csv.ToString());
            Debug.Log($"113 test complete 960 overlays and {pictures} camera frames");
        }
        finally{cam.targetTexture=null;t.Release();Object.DestroyImmediate(rt);Object.DestroyImmediate(copy);}
    }
}
