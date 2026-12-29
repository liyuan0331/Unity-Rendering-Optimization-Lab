using System;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEditor;
using UnityEditor.Media;
using Object=UnityEngine.Object;

public static partial class RegionExperiment
{
    const string FieldOutput="Results/08";
    // Coordinates in texture order (origin at bottom left). Each sample
    // represents one fixed pixel over a full loop, before video compression.
    sealed class ShadowRegion
    {
        readonly int x0,y0,x1,y1;
        readonly string name;
        readonly byte[][] values=new byte[MovieFrames][];
        internal ShadowRegion(string label,int left,int bottom,int right,int top)
        {
            name=label;
            x0=left; y0=bottom; x1=right; y1=top;
        }

        internal void Read(int f,Unity.Collections.NativeArray<Color32> pixels)
        {
            var samples=values[f]=new byte[((x1-x0)/2+1)*((y1-y0)/2+1)];
            int i=0;
            for (int y=y0;y<=y1;y+=2) for (int x=x0;x<=x1;x+=2)
            {
                var c=pixels[y*Resolution+x];
                samples[i++]=(byte)((54*c.r+183*c.g+19*c.b+128)>>8);
            }
        }

        internal void Measure(string version,StringBuilder table)
        {
            int jumps=0,peak=0;
            for (int f=0;f<MovieFrames;f++)
            {
                var a=values[(f+MovieFrames-1)%MovieFrames];
                var b=values[f];
                var c=values[(f+1)%MovieFrames];
                int above=0,max=0;
                long squared=0;
                for(int i=0;i<b.Length;i++)
                {
                    int d=Math.Abs(c[i]-2*b[i]+a[i]);
                    if (d>4) above++;
                    max=Math.Max(max,d);
                    squared+=d*d;
                }
                jumps+=above;
                peak=Math.Max(peak,max);
                table.AppendLine($"{version},{name},{f},{b.Length},{above},{max},{squared}");
            }
            Debug.Log($"Lab08 {version} {name} jumps {jumps}/{values[0].Length*MovieFrames}, peak {peak}.");
        }
    }

    public static void ExportSurface()
    {
        OpenLiveTest();
        Directory.CreateDirectory(FieldOutput);
        var study=LiveLighting.Find();
        var copy=new Texture2D(Resolution,Resolution,TextureFormat.RGBA32,false,true);
        var track=new VideoTrackAttributes { width=Resolution,height=Resolution,frameRate=new MediaRational(60),
            includeAlpha=false,bitRateMode=VideoBitrateMode.High };
        var motion=new StringBuilder("version,region,frame,samples,abs_d2_gt4,max_abs_d2,sum_squared_d2\n");
        var gap=new StringBuilder("version,frame,black_count,r384_548,g384_548,b384_548\n");
        var first=new Color32[Resolution*Resolution];
        try
        {
            foreach (bool field in new[]{false,true})
            using (var live=new LiveLighting(study,field ? LiveLighting.FieldSize:LiveLighting.DefaultGrid,surface:field))
            using (var encoder=field ? new MediaEncoder($"{FieldOutput}/Motion.mp4",track):null)
            {
                string version=field ? "08":"07";
                var ball=new ShadowRegion("ball",351,31,663,65);
                var block=new ShadowRegion("block",135,101,195,131);
                int total=0;
                // Include four fractional times around the reported gap.
                for (int f=0;f<MovieFrames+4;f++)
                {
                    float at=f<MovieFrames ? f:147.5f+.125f*(f-MovieFrames);
                    live.Render(at/MovieFrames);
                    ReadFrame(live,copy);
                    var pix=copy.GetRawTextureData<Color32>();
                    int black=0;
                    for (int y=470;y<580;y++) for (int x=375;x<396;x++)
                    {
                        var c=pix[(Resolution-1-y)*Resolution+x];
                        if ((c.r|c.g|c.b)==0) black++;
                    }
                    var mid=pix[(Resolution-1-548)*Resolution+384];
                    gap.AppendLine(FormattableString.Invariant($"{version},{at:F3},{black},{mid.r},{mid.g},{mid.b}"));
                    total+=black;
                    if (at==147.75f) File.WriteAllBytes($"{FieldOutput}/gap{version}.png",copy.EncodeToPNG());
                    if (f>=MovieFrames) continue;
                    ball.Read(f,pix);
                    block.Read(f,pix);
                    if (f==0) pix.CopyTo(first);
                    if (field && !encoder.AddFrame(copy)) throw new InvalidOperationException($"Failed at frame {f}.");
                    if (field && f%90==0) File.WriteAllBytes($"{FieldOutput}/frame{f:000}.png",copy.EncodeToPNG());
                }
                foreach (float phase in new[]{1f,.75f,0f})
                {
                    live.Render(phase);
                    if (phase==.75f) continue;
                    ReadFrame(live,copy);
                    var pixels=copy.GetRawTextureData<Color32>();
                    for (int k=0;k<first.Length;k++)
                        if (!first[k].Equals(pixels[k])) throw new InvalidDataException("Loop or seek mismatch.");
                }
                ball.Measure(version,motion);
                block.Measure(version,motion);
                Debug.Log($"Lab08 {version} black samples {total}, loop and seek verified.");
                if (field && total!=0) throw new InvalidDataException("Black samples in gap.");
            }
        }
        finally { Object.DestroyImmediate(copy); }
        File.WriteAllText($"{FieldOutput}/shadows.csv",motion.ToString());
        File.WriteAllText($"{FieldOutput}/gap.csv",gap.ToString());
        Debug.Log("Lab08 movie complete.");
    }
}
