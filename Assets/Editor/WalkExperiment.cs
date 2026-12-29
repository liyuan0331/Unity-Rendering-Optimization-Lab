using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.Media;
using UnityEngine;
using Object=UnityEngine.Object;

public static partial class RegionExperiment
{
    const int WalkFrames=(int)(WalkCamera.Seconds*60);

    static int CompareWalk(Texture2D a,Texture2D b)
    {
        var x=a.GetRawTextureData<uint>();
        var y=b.GetRawTextureData<uint>();
        int count=0;
        for(int i=0;i<x.Length;i++) if (x[i]!=y[i]) count++;
        return count;
    }

    // Video frames come from the cached instance. A second instance always
    // repaints, with separate buffers, to catch stale or view-dependent light.
    public static void ExportWalk()
    {
        OpenLiveTest();
        Directory.CreateDirectory(WalkOutput);
        var study=LiveLighting.Find();
        var copy=new Texture2D(Resolution,Resolution,TextureFormat.RGBA32,false,true);
        var check=new Texture2D(Resolution,Resolution,TextureFormat.RGBA32,false,true);
        var track=new VideoTrackAttributes { width=Resolution,height=Resolution,frameRate=new MediaRational(60),
            includeAlpha=false,bitRateMode=VideoBitrateMode.High };
        var csv=new StringBuilder("frame,eye_x,eye_y,eye_z,fov,encode_total,shade_total,view_total,forced_shade_total,unequal_pixels\n");
        var report=new StringBuilder("test,views,encode,shade,reference_shade,unequal_pixels\n");
        var first=new uint[Resolution*Resolution];
        try
        {
            using (var live=new LiveLighting(study,LiveLighting.FieldSize,walk:true))
            using (var reference=new LiveLighting(study,LiveLighting.FieldSize,walk:true))
            {
                int unequal=0;
                void Compare(WalkCamera eye,float phase,LiveLighting.Pass pass=LiveLighting.Pass.Full)
                {
                    live.RenderWalk(eye,phase,pass);
                    ReadFrame(live,copy);
                    reference.RenderWalk(eye,phase,pass,force:true);
                    ReadFrame(reference,check);
                    unequal=CompareWalk(copy,check);
                    if (unequal!=0) throw new InvalidDataException($"Cache mismatch in view {live.ViewCount}.");
                }
                using (var encoder=new MediaEncoder($"{WalkOutput}/Motion.mp4",track))
                for (int i=0;i<WalkFrames;i++)
                {
                    var eye=WalkCamera.Tour(i/(float)WalkFrames);
                    var p=eye.position;
                    eye.Move(Vector3.zero,study,0);
                    if ((eye.position-p).sqrMagnitude>1e-8f) throw new InvalidDataException($"Collision at frame {i}.");
                    Compare(eye,0);
                    csv.AppendLine(FormattableString.Invariant(
                        $"{i},{p.x:F6},{p.y:F6},{p.z:F6},{eye.fov:F3},{live.EncodeCount},{live.PaintCount},{live.ViewCount},{reference.PaintCount},{unequal}"));
                    if (i==0) copy.GetRawTextureData<uint>().CopyTo(first);
                    if (i%105==0) File.WriteAllBytes($"{WalkOutput}/frame{i:000}.png",copy.EncodeToPNG());
                    if (!encoder.AddFrame(copy)) throw new InvalidOperationException($"Failed at frame {i}.");
                }
                if (live.EncodeCount!=1 || live.PaintCount!=1 || live.ViewCount!=WalkFrames || reference.PaintCount!=WalkFrames)
                    throw new InvalidDataException("Unexpected dispatch counts.");
                report.AppendLine($"tour,{live.ViewCount},{live.EncodeCount},{live.PaintCount},{reference.PaintCount},0");
                Debug.Log($"Lab09 tour {live.ViewCount} views, {live.EncodeCount} encode, {live.PaintCount} shade, 0 mismatches.");
                Compare(WalkCamera.Tour(1),0);
                var loop=copy.GetRawTextureData<uint>();
                for(int i=0;i<first.Length;i++) if(loop[i]!=first[i]) throw new InvalidDataException("Loop seam.");
                // Three views per pose, then one scene change. A change of pass
                // also invalidates the atlas, even at the same instant.
                int paints=live.PaintCount;
                for (int j=1;j<=120;j++) Compare(WalkCamera.Tour(j/120f),((j+2)/3)/40f);
                if (live.PaintCount-paints!=40) throw new InvalidDataException("Animation invalidation error.");
                report.AppendLine("moving_light_ball,120,40,40,120,0");
                Compare(WalkCamera.Home,0,LiveLighting.Pass.Direct);
                Compare(WalkCamera.Home,0);
                if (live.PaintCount-paints!=42 || live.EncodeCount!=live.PaintCount-1)
                    throw new InvalidDataException("Pass invalidation error.");
                report.AppendLine("switch_pass,2,1,2,2,0");
                Compare(WalkCamera.Home,147.75f/360);
                var gap=copy.GetRawTextureData<Color32>();
                int black=0;
                for(int y=470;y<580;y++) for(int x=375;x<396;x++)
                {
                    var c=gap[(Resolution-1-y)*Resolution+x];
                    if((c.r|c.g|c.b)==0) black++;
                }
                if (black!=0) throw new InvalidDataException("Black pixel in the 07 gap.");
                File.WriteAllBytes($"{WalkOutput}/gap09.png",copy.EncodeToPNG());
                Debug.Log("Lab09 loop, animation, pass switching and gap verified.");
            }
        }
        finally
        {
            Object.DestroyImmediate(copy);
            Object.DestroyImmediate(check);
        }
        File.WriteAllText($"{WalkOutput}/route.csv",csv.ToString());
        File.WriteAllText($"{WalkOutput}/checks.csv",report.ToString());
    }
}
