using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;

public static partial class RegionExperiment
{
    // One row per detector per pose. Pixel counts are additive, so readers
    // can recompute precision and recall without averaging frame percentages.
    public static void CheckEdges()
    {
        var game=EdgeSetup(out var edges);
        var truth=AssetDatabase.LoadAssetAtPath<ComputeShader>("Assets/Editor/EdgeTruth.compute");
        int kernel=truth.FindKernel("Score");
        var csv=new StringBuilder("series,index,width,height,method,pixels,marked,tiles8,tiles8_hit,mixed,mixed_hit,visible,visible_hit\n");
        var crop=new StringBuilder(csv.ToString());
        string[] names={"Color","Geometry","Combined","Expanded"};
        try
        {
            void Run(int width,int height,int count,bool gap)
            {
                var large=NativeTarget(game.Eye,width*8,height*8,1);
                var single=NativeTarget(game.Eye,width,height,1);
                var data=new uint[width*height];
                int tilesX=(width+7)/8;
                var tiles=new int[tilesX*((height+7)/8)];
                using (var buffer=new ComputeBuffer(data.Length,4))
                try
                {
                    if (large.width!=width*8 || large.height!=height*8) throw new InvalidDataException("Reference size mismatch.");
                    truth.SetBuffer(kernel,"Results",buffer);
                    for(int i=0;i<count;i++)
                    {
                        bool moving=i>=24;
                        string series=gap ? "gap":moving ? "moving":"still";
                        float phase=gap ? (147.5f+.125f*i)/360 : moving ? (i-24)/24f:0;
                        game.SetPose(gap ? WalkCamera.Home:WalkCamera.Tour(i%24/24f),phase);
                        game.Paint();
                        game.Eye.targetTexture=single;
                        game.Eye.Render();
                        edges.Detect(single);
                        game.Eye.targetTexture=large;
                        game.Eye.Render();
                        truth.SetTexture(kernel,"SingleFrame",single);
                        truth.SetTexture(kernel,"LargeFrame",large);
                        truth.SetTexture(kernel,"Marks",edges.Mask);
                        truth.Dispatch(kernel,tilesX,(height+7)/8,1);
                        buffer.GetData(data);
                        void Summarize(StringBuilder output,int left,int top,int w,int h)
                        {
                            int tilesWide=(w+7)/8,tileCount=tilesWide*((h+7)/8);
                            // The camera renders to a texture. Its data runs from bottom to top.
                            int offsetY=height-top-h;
                            int mixed=0,visible=0;
                            var marked=new int[4]; var mixedHit=new int[4]; var visibleHit=new int[4];
                            Array.Clear(tiles,0,tileCount);
                            for (int y=0;y<h;y++)
                            for (int x=0;x<w;x++)
                            {
                                uint v=data[(y+offsetY)*width+x+left];
                                if ((v&2048)!=0) throw new InvalidDataException("Invalid reference tag.");
                                int m=(v&512)!=0 ? 1:0, d=(v&1024)!=0 ? 1:0;
                                mixed+=m; visible+=d;
                                if ((v&511)==0) continue;
                                int flags=((v&240)!=0 ? 1:0) | ((v&15)!=0 ? 2:0) |
                                    ((v&255)!=0 ? 4:0) | ((v&256)!=0 ? 8:0);
                                tiles[(y/8)*tilesWide+x/8]|=flags;
                                for (int k=0;k<4;k++) if ((flags&(1<<k))!=0)
                                {
                                    marked[k]++;
                                    mixedHit[k]+=m;
                                    visibleHit[k]+=d;
                                }
                            }
                            if(mixed==0 || visible==0 || marked[2]==0 || marked[3]<marked[2])
                                throw new InvalidDataException($"Invalid reference at {series} {i}, top={offsetY}, mixed={mixed}, visible={visible}, marks={marked[2]}, expanded={marked[3]}.");
                            for(int k=0;k<4;k++)
                            {
                                int active=0;
                                for (int t=0;t<tileCount;t++) if ((tiles[t]&(1<<k))!=0) active++;
                                output.AppendLine($"{series},{i%24},{w},{h},{names[k]},{w*h},{marked[k]},{tileCount},{active},{mixed},{mixedHit[k]},{visible},{visibleHit[k]}");
                            }
                            if (i%12==0 || (gap && i==2))
                                Debug.Log($"LabEdge {series} {i} {w}x{h} marked {marked[2]}/{w*h}, mixed hit {mixedHit[2]}/{mixed}, visible hit {visibleHit[2]}/{visible}.");
                        }
                        Summarize(csv,0,0,width,height);
                        // Same top-origin crop as 10's black-line regression, measured separately.
                        if (gap) Summarize(crop,375,470,21,110);
                    }
                }
                finally
                {
                    game.Eye.targetTexture=null;
                    Object.DestroyImmediate(single);
                    Object.DestroyImmediate(large);
                }
            }
            Run(1280,720,48,false);
            Run(768,768,9,true);
            File.WriteAllText($"{EdgeOutput}/scores.csv",csv.ToString());
            File.WriteAllText($"{EdgeOutput}/gap.csv",crop.ToString());
            Debug.Log("LabEdge reference complete.");
        }
        finally { edges.Release(); game.Release(); }
    }
}
