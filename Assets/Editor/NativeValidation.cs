using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.Media;
using UnityEngine;
using Object=UnityEngine.Object;

public static partial class RegionExperiment
{
    // Match 09's output dimensions, trajectory and color transform. The
    // rasterizer and the analytic reference differ at subpixel boundaries.
    public static void CheckNative()
    {
        NativeModes();
        var game=NativeSetup();
        var target=NativeTarget(game.Eye,Resolution,Resolution,4);
        var mesh=new Texture2D(Resolution,Resolution,TextureFormat.RGBA32,false,true);
        var ray=new Texture2D(Resolution,Resolution,TextureFormat.RGBA32,false,true);
        var csv=new StringBuilder("sample,route_24ths,light_phase,mae_rgb_8bit,pixels_any_delta_gt8,peak_delta,atlas_updates\n");
        try
        {
            using(var reference=new LiveLighting(game.GetComponent<BoxStudy>(),LiveLighting.FieldSize,walk:true))
            for(int i=0;i<49;i++)
            {
                bool gap=i==48;
                float phase=gap ? 147.75f/360 : i<24 ? 0:(i-24)/24f;
                var eye=WalkCamera.Tour(i%24/24f);
                game.SetPose(eye,phase);
                game.Paint();
                NativeFrame(game,mesh);
                reference.RenderWalk(eye,phase);
                ReadFrame(reference,ray);
                var a=mesh.GetRawTextureData<Color32>();
                var b=ray.GetRawTextureData<Color32>();
                long sum=0;
                int peak=0,different=0;
                for(int j=0;j<a.Length;j++)
                {
                    var x=a[j]; var y=b[j];
                    int r=Math.Abs(x.r-y.r), g=Math.Abs(x.g-y.g), blue=Math.Abs(x.b-y.b);
                    sum+=r+g+blue;
                    int delta=Math.Max(r,Math.Max(g,blue));
                    peak=Math.Max(peak,delta);
                    if (delta>8) different++;
                }
                double mae=sum/(3.0*a.Length);
                var line=FormattableString.Invariant($"{i},{i%24},{phase:F7},{mae:F6},{different},{peak},{game.PaintCount}");
                csv.AppendLine(line);
                if (i%6==0) Debug.Log("Lab10 comparison "+line);
                if (mae>2 || (i<24 && game.PaintCount!=1))
                    throw new InvalidDataException("Unexpected rendering difference or cache update at "+i);
                if (gap)
                {
                    File.WriteAllBytes($"{NativeOutput}/gap10.png",mesh.EncodeToPNG());
                    int black=0;
                    for (int y=470;y<580;y++) for (int x=375;x<396;x++)
                    {
                        var c=a[(Resolution-1-y)*Resolution+x];
                        if ((c.r|c.g|c.b)==0) black++;
                    }
                    if (black!=0) throw new InvalidDataException("Black samples in gap.");
                    Debug.Log($"Lab10 gap {black} black pixels, center "+a[(Resolution-1-548)*Resolution+384]);
                }
            }
            File.WriteAllText($"{NativeOutput}/quality.csv",csv.ToString());
            Debug.Log("Lab10 native quality complete.");
        }
        finally
        {
            game.Eye.targetTexture=null;
            Object.DestroyImmediate(target);
            Object.DestroyImmediate(mesh);
            Object.DestroyImmediate(ray);
            game.Release();
        }
    }

    // 4 seconds of direct/full comparison, then 09's 14 second tour. Three
    // six-second light/ball cycles. No editor UI or screen-image replacement.
    public static void ExportNative()
    {
        var game=NativeSetup();
        const int width=1920,height=1080,rate=60,intro=4*rate;
        const int frames=intro+WalkFrames;
        var target=NativeTarget(game.Eye,width,height,4);
        var copy=new Texture2D(width,height,TextureFormat.RGBA32,false,true);
        var track=new VideoTrackAttributes { width=width,height=height,frameRate=new MediaRational(rate),
            includeAlpha=false,bitRateMode=VideoBitrateMode.High };
        var first=new uint[width*height];
        try
        {
            using (var encoder=new MediaEncoder($"{NativeOutput}/Motion.mp4",track))
            for(int f=0;f<=frames;f++)
            {
                int t=f%frames;
                float route=.135f+Mathf.Max(0,t-intro)/(float)WalkFrames;
                game.SetPose(WalkCamera.Tour(route),t%MovieFrames/(float)MovieFrames);
                float slide=.5f-.5f*Mathf.Cos(2*Mathf.PI*t/intro);
                if(t>0 && t<intro) game.Select(NativeLighting.View.Split,slide);
                else if (game.Display!=NativeLighting.View.Full) game.Select(NativeLighting.View.Full);
                game.Paint();
                NativeFrame(game,copy);
                if(f==0) copy.GetRawTextureData<uint>().CopyTo(first);
                if(f==frames)
                {
                    var last=copy.GetRawTextureData<uint>();
                    for(int i=0;i<last.Length;i++) if(first[i]!=last[i]) throw new InvalidDataException("Loop seam.");
                    break;
                }
                if (f%180==0) Debug.Log($"Lab10 frame {f}/{frames}");
                if (!encoder.AddFrame(copy)) throw new InvalidDataException("Video encoder failure at "+f);
            }
            Debug.Log($"Lab10 exported {frames} frames, {game.PaintCount} atlas updates including loop check.");
        }
        finally
        {
            game.Eye.targetTexture=null;
            Object.DestroyImmediate(target);
            Object.DestroyImmediate(copy);
            game.Release();
        }
    }
}
