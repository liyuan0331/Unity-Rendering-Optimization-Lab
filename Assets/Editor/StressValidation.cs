using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;
using Trial=StressStudy.Case;

public static partial class RegionExperiment
{
    // One shared start pose and two 1/60 s endpoints, re-rendered at 1x
    // and 8x per axis. The wide surface IDs never enter the detector.
    public static void CheckStress()
    {
        const int w=1280,h=720,n=w*h,poses=24;
        var game=StressSetup(out var test,out var edges);
        var shader=AssetDatabase.LoadAssetAtPath<ComputeShader>("Assets/Editor/StressTruth.compute");
        int kernel=shader.FindKernel("Score");
        var cam=game.Eye;
        var small=NativeTarget(cam,w,h,1);
        var large=NativeTarget(cam,8*w,8*h,1);
        var ids=NativeTarget(cam,8*w,8*h,1);
        var data=new uint[n];
        var tiles=new int[n/64];
        var stats=new StringBuilder("scene,pose,method,pixels,marked,active_tiles,tiles,mixed,mixed_hit,visible,visible_hit,same_tag_mixed,visible_miss_without_fixture\n");
        var motion=new StringBuilder("scene,pose,speed,pixels,mask_changed,residual16\n");
        string[] names={"Color","Geometry","Combined","Expanded"};
        using(var scores=new ComputeBuffer(n,4))
        using(var first=new ComputeBuffer(n,16))
        using(var reference=new ComputeBuffer(n,4))
        try
        {
            if(large.width!=8*w || large.height!=8*h || ids.width!=8*w || ids.height!=8*h)
                throw new InvalidDataException("Reference size mismatch.");
            shader.SetBuffer(kernel,"Scores",scores);
            shader.SetBuffer(kernel,"Start",first);
            shader.SetBuffer(kernel,"Reference",reference);
            shader.SetTexture(kernel,"SingleFrame",small);
            shader.SetTexture(kernel,"LargeFrame",large);
            shader.SetTexture(kernel,"WideIDs",ids);
            edges.Prepare(w,h);
            shader.SetTexture(kernel,"Marks",edges.Mask);

            void Capture(float phase,int step)
            {
                game.SetPose(StressStudy.Path(phase),0);
                game.Paint();
                cam.targetTexture=small;
                cam.Render();
                edges.Detect(small);
                cam.targetTexture=large;
                cam.Render();
                cam.targetTexture=ids;
                test.Surface.SetInt("_ReferenceIDs",1);
                try { cam.Render(); }
                finally { test.Surface.SetInt("_ReferenceIDs",0); }
                shader.SetInt("Step",step);
                shader.Dispatch(kernel,w/8,h/8,1);
                scores.GetData(data);
            }

            void Maps(Trial scene)
            {
                var image=new Texture2D(w,h,TextureFormat.RGBA32,false,true);
                var pixels=new uint[n];
                void Write(string label)
                {
                    image.SetPixelData(pixels,0);
                    image.Apply(false,false);
                    File.WriteAllBytes($"{StressOutput}/{scene}_{label}.png",image.EncodeToPNG());
                }
                try
                {
                    reference.GetData(pixels);
                    Write("Reference");
                    // RGBA byte order. Restrict the map to visible differences.
                    for(int i=0;i<n;i++) pixels[i]=(data[i]&1024)==0 ? 0xff140d08u :
                        (data[i]&255)==0 ? 0xff5143ffu:0xff9a886au;
                    Write("Misses");
                }
                finally { Object.DestroyImmediate(image); }
            }

            void Spatial(Trial scene,int pose)
            {
                int mixed=0,visible=0,reused=0;
                var absent=new int[4];
                var marked=new int[4]; var mixedHit=new int[4]; var visibleHit=new int[4];
                Array.Clear(tiles,0,tiles.Length);
                for(int p=0;p<n;p++)
                {
                    uint v=data[p];
                    if((v&4096)!=0) throw new InvalidDataException("Wide and compact renders disagree.");
                    int m=(v&512)!=0 ? 1:0,d=(v&1024)!=0 ? 1:0;
                    mixed+=m;visible+=d;
                    if((v&2048)!=0) reused++;
                    int flags=((v&240)!=0 ? 1:0) | ((v&15)!=0 ? 2:0) | ((v&255)!=0 ? 4:0) | ((v&256)!=0 ? 8:0);
                    if(d!=0 && (v&32768)!=0)
                        for(int k=0;k<4;k++) if((flags&(1<<k))==0) absent[k]++;
                    if(flags==0) continue;
                    tiles[(p/w/8)*(w/8)+p%w/8]|=flags;
                    for(int k=0;k<4;k++) if((flags&(1<<k))!=0)
                    {
                        marked[k]++;
                        mixedHit[k]+=m;
                        visibleHit[k]+=d;
                    }
                }
                if(mixed==0 || visible==0 || marked[2]==0 || marked[3]<marked[2])
                    throw new InvalidDataException("Missing edges or reference.");
                for(int k=0;k<4;k++)
                {
                    int active=0;
                    foreach(int tile in tiles) if((tile&(1<<k))!=0) active++;
                    stats.AppendLine($"{scene},{pose},{names[k]},{n},{marked[k]},{active},{tiles.Length},{mixed},{mixedHit[k]},{visible},{visibleHit[k]},{reused},{absent[k]}");
                }
                if(pose==2) Debug.Log($"Stress {scene} at pose {pose}: {marked[2]} marked, {mixedHit[2]}/{mixed} mixed and {visibleHit[2]}/{visible} visible.");
            }

            foreach(Trial scene in Trials)
            {
                test.Select(scene);
                for(int pose=0;pose<poses;pose++)
                {
                    float t=pose/(float)poses;
                    Capture(t,0);
                    Spatial(scene,pose);
                    if(pose==2) Maps(scene);
                    for(int speed=1;speed<=4;speed*=4)
                    {
                        Capture(t+speed/(60*StressStudy.Period),speed);
                        int changed=0,unstable=0;
                        foreach(uint v in data)
                        {
                            if((v&8192)!=0) unstable++;
                            if((v&16384)!=0) changed++;
                        }
                        motion.AppendLine($"{scene},{pose},{speed},{n},{changed},{unstable}");
                    }
                }
            }
            if(game.PaintCount!=1) throw new InvalidOperationException("Lighting cache changed.");
            File.WriteAllText($"{StressOutput}/scores.csv",stats.ToString());
            File.WriteAllText($"{StressOutput}/motion.csv",motion.ToString());
            Debug.Log("Stress reference complete.");
        }
        finally
        {
            cam.targetTexture=null;
            edges.Release(); test.Release(); game.Release();
            Object.DestroyImmediate(small); Object.DestroyImmediate(large); Object.DestroyImmediate(ids);
        }
    }
}
