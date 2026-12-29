using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static partial class RegionExperiment
{
    internal const string AdaptiveOutput = "Results/03";
    const int PilotSamples = 128, Budget = 128, TileSize = 8;
    static readonly string[] Faces = { "floor","ceiling","back","left","right","blockFront","blockSide","ball" };

    // A tile contains samples of a single surface, even on object boundaries.
    struct Tile
    {
        public Vector2 pos;
        public Vector3 rgb;
        public int count;
        public float priority;
    }

    sealed class Surface
    {
        public int area => pixels.Count;
        readonly int side;
        readonly List<int> pixels = new List<int>();
        readonly Tile[] tiles;
        public readonly List<Patch> sites = new List<Patch>();
        public float score;
        public Patch next;

        public Surface(int side, int face, Layers[] geometry, Vector3[] pilot)
        {
            this.side=side;
            int stride = (side+TileSize-1)/TileSize;
            var grid = new Tile[stride*stride];
            Vector2 sum = default;
            for (int i=0; i<geometry.Length; i++)
            {
                if (geometry[i].Coverage(face) != 64) continue;
                int x = i%side, y = i/side;
                ref var t = ref grid[(y/TileSize)*stride+x/TileSize];
                t.pos += new Vector2(x,y);
                t.rgb += pilot[i];
                t.count++;
                sum += new Vector2(x,y);
                pixels.Add(i);
            }
            tiles = Array.FindAll(grid,t => 3*t.count >= TileSize*TileSize);
            if (tiles.Length == 0) throw new InvalidOperationException($"Missing surface {Faces[face]}");
            for (int j=0; j<tiles.Length; j++)
            {
                ref var t = ref tiles[j];
                t.pos /= t.count;
                t.rgb /= t.count;
                // Keep darker surfaces competitive without amplifying near-black noise.
                t.priority = 1/Mathf.Sqrt(t.rgb.sqrMagnitude+.002f);
            }
            sites.Add(new Patch { x=sum.x/area, y=sum.y/area });
        }

        static float Distance2(Tile t, Patch p)
        {
            float x=t.pos.x-p.x, y=t.pos.y-p.y;
            return x*x+y*y;
        }

        // Fit one nonnegative RGB per site. The interpolation kernel and the
        // stored data per site are identical to the fixed-layout control.
        public void Fit(Patch[] points, bool allocate=false, int moves=0)
        {
            int n=points.Length;
            float spacing = (float)area/n, radius2 = .55f*area/n;
            var w = new float[tiles.Length*n];
            var gram = new float[n*n];
            var rhs = new Vector3[n];
            var gradient = new Vector2[n];
            var curvature = new Vector2[n];
            for (int iteration=0; iteration<=moves; iteration++)
            {
                Array.Clear(gram,0,gram.Length);
                Array.Clear(rhs,0,n);
                for (int i=0; i<tiles.Length; i++)
                {
                    var t = tiles[i];
                    float total=0;
                    int row=i*n;
                    for (int j=0; j<n; j++)
                        total += w[row+j] = Weight(t.pos.x-points[j].x,t.pos.y-points[j].y,radius2);
                    for (int j=0; j<n; j++) w[row+j] /= total;
                    float importance = t.count*(allocate ? 1 : Mathf.Sqrt(t.priority));
                    for (int j=0; j<n; j++)
                    {
                        float a=w[row+j]*importance;
                        rhs[j] += a*t.rgb;
                        for (int k=0; k<n; k++) gram[j*n+k] += a*w[row+k];
                    }
                }
                // Projected coordinate descent on the small least-squares system.
                for (int j=0; j<n; j++)
                {
                    float sum=0;
                    for (int k=0; k<n; k++) sum+=gram[j*n+k];
                    points[j].value=rhs[j]/sum;
                }
                for (int step=0; step<24; step++)
                for (int j=0; j<n; j++)
                {
                    var residual=rhs[j];
                    for (int k=0; k<n; k++) residual-=gram[j*n+k]*points[k].value;
                    points[j].value=Vector3.Max(Vector3.zero,points[j].value+residual/gram[j*n+j]);
                }
                if (!allocate && iteration==moves) return;

                Array.Clear(gradient,0,n);
                Array.Clear(curvature,0,n);
                score=0;
                float best=-1;
                for (int i=0; i<tiles.Length; i++)
                {
                    var t=tiles[i];
                    Vector3 prediction=default;
                    for (int j=0; j<n; j++) prediction+=w[i*n+j]*points[j].value;
                    Vector3 residual=t.rgb-prediction;
                    if (allocate)
                    {
                        // Residual per existing site determines which surface gets
                        // the next site. Penalize locations close to previous sites.
                        float loss=residual.sqrMagnitude*t.priority;
                        score+=t.count*loss/n;
                        float nearest=1.44f*spacing;
                        foreach (var p in points) nearest=Mathf.Min(nearest,Distance2(t,p));
                        float gain=loss*Mathf.Sqrt(nearest/spacing);
                        if (gain>best) { best=gain; next=new Patch { x=t.pos.x,y=t.pos.y }; }
                        continue;
                    }
                    // Derivative of the normalized distance weights with respect
                    // to the center. A bounded diagonal Gauss-Newton step follows.
                    float importance=t.count*Mathf.Sqrt(t.priority);
                    for (int j=0; j<n; j++)
                    {
                        var p=points[j];
                        var offset=t.pos-new Vector2(p.x,p.y);
                        var slope=offset*(6*w[i*n+j]/(radius2+offset.sqrMagnitude));
                        var delta=p.value-prediction;
                        gradient[j]+=slope*(Vector3.Dot(delta,residual)*importance);
                        curvature[j]+=Vector2.Scale(slope,slope)*(delta.sqrMagnitude*importance);
                    }
                }
                if (allocate) return;
                float limit=.33f*Mathf.Sqrt(radius2);
                for (int j=0; j<n; j++)
                {
                    ref var p=ref points[j];
                    p.x+=.6f*Mathf.Clamp(gradient[j].x/(curvature[j].x+.0001f),-limit,limit);
                    p.y+=.6f*Mathf.Clamp(gradient[j].y/(curvature[j].y+.0001f),-limit,limit);
                    float bestD=float.PositiveInfinity;
                    Vector2 nearest=default;
                    foreach (var t in tiles)
                    {
                        float d=Distance2(t,p);
                        if (d<bestD) { nearest=t.pos; bestD=d; }
                    }
                    if (bestD>.64f*TileSize*TileSize) { p.x=nearest.x; p.y=nearest.y; }
                }
                if (iteration+1==moves) SnapToSurface(points);
            }
        }

        // A projected centroid is not necessarily on the object near a silhouette.
        // Store each final movable center at a fully covered pixel of its surface.
        void SnapToSurface(Patch[] points)
        {
            var used=new HashSet<int>();
            for (int j=0; j<points.Length; j++)
            {
                ref var p=ref points[j];
                float best=float.PositiveInfinity;
                int chosen=-1;
                foreach (int i in pixels)
                {
                    float dx=i%side-p.x, dy=i/side-p.y;
                    float d=dx*dx+dy*dy;
                    if (d<best && !used.Contains(i)) { best=d; chosen=i; }
                }
                if (chosen<0) throw new InvalidOperationException("Not enough distinct surface pixels.");
                used.Add(chosen);
                p.x=chosen%side;
                p.y=chosen/side;
            }
        }
    }

    static Patch[][] Allocate(Surface[] surfaces, bool equalShares, int minimumPerFace=1)
    {
        foreach (var s in surfaces) s.Fit(s.sites.ToArray(),true);
        for (int total=surfaces.Length; total<Budget; total++)
        {
            var chosen=surfaces[total%surfaces.Length];
            if (!equalShares && total>=surfaces.Length*minimumPerFace)
                foreach (var s in surfaces) if (s.score>chosen.score) chosen=s;
            chosen.sites.Add(chosen.next);
            chosen.Fit(chosen.sites.ToArray(),true);
        }
        return Array.ConvertAll(surfaces,s=>s.sites.ToArray());
    }

    // Site coordinates and colors are estimated only from the extra pilot
    // sequence. No reference indirect light is used to choose the layout.
    static Vector3[] Pilot(BoxStudy study, Layers[] previous, int start, out Layers[] end)
    {
        int samples=start+PilotSamples;
        study.Render(BoxStudy.View.WithBounces,samples,PilotSamples);
        end=new Layers[previous.Length];
        using (var buffer=new ComputeBuffer(end.Length,32))
        {
            study.ReadLayers(buffer);
            buffer.GetData(end);
        }
        var rgb=new Vector3[end.Length];
        for (int i=0; i<rgb.Length; i++)
            rgb[i]=(end[i].indirect*samples-previous[i].indirect*start)/PilotSamples;
        return rgb;
    }

    static void Measure(string name, int side, Layers[] mean, Vector3[] noise, Vector3[] image,
        Vector3[] noiseImage, Patch[][] layout, StringBuilder table, StringBuilder sites, string folder=AdaptiveOutput,
        int contactX=502, int contactY=104, bool reportNoise=false)
    {
        int count=0;
        for (int face=0; face<(layout?.Length ?? 0); face++)
        {
            foreach (var p in layout[face])
            {
                var c=p.value;
                sites.AppendLine(FormattableString.Invariant(
                    $"{name},{Faces[face]},{p.x:R},{side-1-p.y:R},{c.x:R},{c.y:R},{c.z:R}"));
                count++;
            }
        }
        if (layout!=null && count!=(name.EndsWith("512") ? 512 : Budget)) throw new Exception("Budget mismatch");
        double[] loss=new double[3], energy=new double[3];
        double raw=0, variance=0;
        for (int i=0; i<mean.Length; i++)
        {
            bool interior=false;
            for (int f=0; f<8; f++) if (mean[i].Coverage(f)==64) { interior=true; break; }
            if (!interior) continue;
            // Pilot fits are independent of the reference. For 02-style means
            // the reference noise also propagates through the interpolator.
            double residual=(image[i]-mean[i].indirect).sqrMagnitude;
            raw+=residual;
            variance+=noise[i].sqrMagnitude;
            residual-=noiseImage==null ? noise[i].sqrMagnitude : (noiseImage[i]-noise[i]).sqrMagnitude;
            double signal=mean[i].indirect.sqrMagnitude-noise[i].sqrMagnitude;
            loss[0]+=residual;
            energy[0]+=signal;
            int x=i%side, y=i/side;
            bool ball=Math.Abs(x-contactX)<70 && Math.Abs(y-contactY)<38;
            bool corners=Math.Abs(Math.Abs(x-384)-200)<48 && Math.Abs(y-583)<48;
            if (!ball && !corners) continue;
            int roi=ball ? 1 : 2;
            loss[roi]+=residual;
            energy[roi]+=signal;
        }
        var error=new double[3];
        for (int j=0; j<3; j++)
        {
            if (!(energy[j]>0) || !(loss[j]>=0) || double.IsInfinity(loss[j])) throw new Exception("Invalid score");
            error[j]=100*Math.Sqrt(loss[j]/energy[j]);
        }
        table.Append(FormattableString.Invariant(
            $"{name},{count},{error[0]:F4},{error[1]:F4},{error[2]:F4}"));
        if (reportNoise) table.Append(FormattableString.Invariant(
            $",{100*Math.Sqrt(raw/energy[0]):F4},{100*Math.Sqrt(variance/energy[0]):F4}"));
        table.AppendLine();
        Debug.Log($"Adaptive Study: {name} full {error[0]:F3}, contact {error[1]:F3}, corners {error[2]:F3}");
        Save(side,name,mean,image,folder);
    }

    public static void RunAdaptive()
    {
        if (!Application.isBatchMode) throw new InvalidOperationException("Use the menu in the editor.");
        EditorSceneManager.OpenScene(Scene);
        ExportAdaptive();
    }

    [MenuItem("Light Lab/03 - Export adaptive comparison")]
    static void ExportAdaptive()
    {
        var study=Capture(out int side,out var mean,out var noise);
        if (side!=768) throw new InvalidOperationException("The two evaluation areas use the original 768px view.");
        Directory.CreateDirectory(AdaptiveOutput);
        var table=new StringBuilder("method,regions,indirect_nrmse_pct,ball_contact_pct,upper_corners_pct\n");
        var sites=new StringBuilder("method,surface,x,y_from_top,r,g,b\n");
        Save(side,"reference",mean,null,AdaptiveOutput);
        var pilot=Pilot(study,mean,2*Pass,out var previous);
        var surfaces=new Surface[Faces.Length];
        for (int f=0; f<8; f++) surfaces[f]=new Surface(side,f,mean,pilot);
        foreach (int count in new[] { Budget,512 })
        {
            var layout=new Patch[8][];
            var light=new Vector3[mean.Length];
            var propagated=new Vector3[mean.Length];
            Reconstruct(side,count,mean,noise,light,propagated,layout);
            Measure("uniform"+count,side,mean,noise,light,propagated,layout,table,sites);

            Array.Clear(light,0,light.Length);
            for (int f=0; f<8; f++)
            {
                surfaces[f].Fit(layout[f]);
                Interpolate(side,f,surfaces[f].area,mean,layout[f],light);
            }
            Measure("fit"+count,side,mean,noise,light,null,layout,table,sites);
        }
        foreach (var name in new[] { "local128", "adaptive128", "repeat128" })
        {
            if (name=="repeat128") pilot=Pilot(study,previous,2*Pass+PilotSamples,out _);
            if (name!="local128")
                for (int f=0; f<8; f++) surfaces[f]=new Surface(side,f,mean,pilot);
            var adaptive=Allocate(surfaces,name=="local128");
            var light=new Vector3[mean.Length];
            for (int f=0; f<8; f++)
            {
                surfaces[f].Fit(adaptive[f],moves:12);
                Interpolate(side,f,surfaces[f].area,mean,adaptive[f],light);
            }
            Measure(name,side,mean,noise,light,null,adaptive,table,sites);
        }
        File.WriteAllText($"{AdaptiveOutput}/metrics.csv",table.ToString());
        File.WriteAllText($"{AdaptiveOutput}/sites.csv",sites.ToString());
    }
}
