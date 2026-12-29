using System;
using System.IO;
using UnityEditor;
using UnityEditor.Media;
using UnityEngine;
using Object=UnityEngine.Object;

public static partial class RegionExperiment
{
    // Freeze for four seconds to compare the same edges, then move for 14s.
    public static void ExportEdges()
    {
        var game=EdgeSetup(out var edges);
        const int width=1920,height=1080,rate=60,intro=4*rate;
        const int frames=intro+WalkFrames;
        var target=NativeTarget(game.Eye,width,height,1);
        var display=new RenderTexture(width,height,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Linear);
        var copy=new Texture2D(width,height,TextureFormat.RGBA32,false,true);
        var track=new VideoTrackAttributes { width=width,height=height,frameRate=new MediaRational(rate),
            includeAlpha=false,bitRateMode=VideoBitrateMode.High };
        var first=new uint[width*height];
        try
        {
            using (var encoder=new MediaEncoder($"{EdgeOutput}/Motion.mp4",track))
            for(int f=0;f<=frames;f++)
            {
                int t=f%frames;
                float progress=Mathf.Max(0,t-intro)/(float)WalkFrames;
                game.SetPose(WalkCamera.Tour(.135f+progress),progress*2);
                game.Paint();
                game.Eye.Render();
                edges.Detect(target);
                var view=t<rate ? EdgeStudy.View.Raw:t<rate*5/2 ? EdgeStudy.View.Contrast:
                    t<intro ? EdgeStudy.View.Edges:t<frames-rate*2 ? EdgeStudy.View.Overlay:EdgeStudy.View.Split;
                float split=Mathf.SmoothStep(0,1,(t-(frames-rate*2))/(2f*rate));
                edges.Inspect(target,display,view,split);
                ReadEdge(display,copy);
                if(f==0) copy.GetRawTextureData<uint>().CopyTo(first);
                if(f==frames)
                {
                    var last=copy.GetRawTextureData<uint>();
                    for(int i=0;i<last.Length;i++) if(first[i]!=last[i]) throw new InvalidDataException("Loop seam.");
                    break;
                }
                if (f%180==0) Debug.Log($"LabEdge frame {f}/{frames}");
                if (!encoder.AddFrame(copy)) throw new InvalidDataException("Video encoder failure at "+f);
            }
            Debug.Log($"LabEdge exported {frames} frames, {game.PaintCount} atlas updates including loop check.");
        }
        finally
        {
            game.Eye.targetTexture=null;
            edges.Release();
            Object.DestroyImmediate(display);
            Object.DestroyImmediate(target);
            Object.DestroyImmediate(copy);
            game.Release();
        }
    }
}
