using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

// Fixed-view experiment 02. Region placement depends on geometry alone.
public static partial class RegionExperiment
{
    const string Scene = "Assets/01_CornellBox.unity";
    internal const string Output = "Results/02";
    const int Pass = 16384;
    internal static readonly int[] Counts = { 8, 32, 128, 512, 2048 };

    // Matches Layers in BoxLight.compute.
    struct Layers
    {
        public Vector3 direct, indirect;
        public uint low, high;
        public int Coverage(int face) => (int)(((face < 4 ? low : high) >> (8*(face%4))) & 255u);
    }

    struct Patch
    {
        public float x, y;
        public Vector3 value, noise;
    }

    // Split the longer axis at the median. Equal numbers of fully covered
    // pixels give each region comparable support even on occluded surfaces.
    static void Divide(int[] ids, int start, int end, int side, int remaining,
        Layers[] mean, Vector3[] noise, List<Patch> patches)
    {
        int left = side, right = 0, bottom = side, top = 0;
        for (int k=start; k<end; k++)
        {
            int x = ids[k]%side, y = ids[k]/side;
            left = Math.Min(x,left); right = Math.Max(x,right);
            bottom = Math.Min(y,bottom); top = Math.Max(y,top);
        }
        if (remaining > 1)
        {
            bool alongX = right-left > top-bottom;
            Array.Sort(ids, start, end-start, Comparer<int>.Create((a,b) =>
            {
                int d = alongX ? a%side - b%side : a/side - b/side;
                return d == 0 ? a-b : d;
            }));
            int mid = (start+end)/2;
            Divide(ids,start,mid,side,remaining/2,mean,noise,patches);
            Divide(ids,mid,end,side,remaining/2,mean,noise,patches);
            return;
        }
        var p = new Patch();
        for (int k=start; k<end; k++)
        {
            int i = ids[k];
            p.x += i%side; p.y += i/side;
            p.value += mean[i].indirect;
            p.noise += noise[i];
        }
        float inv = 1f/(end-start);
        p.x *= inv; p.y *= inv; p.value *= inv; p.noise *= inv;
        patches.Add(p);
    }

    // Only the centroid and one RGB value per patch participate in the image.
    // Apply the same linear weights to the half-difference for the noise check.
    static void Reconstruct(int side, int count, Layers[] mean, Vector3[] noise,
        Vector3[] light, Vector3[] filteredNoise, Patch[][] layout = null)
    {
        for (int f=0; f<8; f++)
        {
            int face = f;
            var interior = new List<int>();
            for (int i=0; i<mean.Length; i++)
            {
                int coverage = mean[i].Coverage(face);
                if (coverage == 64) interior.Add(i);
            }
            int size = count/8;
            if (interior.Count < size) throw new Exception($"Surface {face} has insufficient coverage.");
            var patches = new List<Patch>(size);
            Divide(interior.ToArray(),0,interior.Count,side,size,mean,noise,patches);
            if (patches.Count != size) throw new Exception("Region count mismatch.");
            var points = patches.ToArray();
            if (layout != null) layout[face] = points;
            Interpolate(side,face,interior.Count,mean,points,light,filteredNoise);
        }
    }

    static float Weight(float dx, float dy, float radius2)
    {
        float r = radius2/(radius2+dx*dx+dy*dy);
        return r*r*r;
    }

    static void Interpolate(int side, int face, int area, Layers[] mean, Patch[] points,
        Vector3[] light, Vector3[] filteredNoise = null)
    {
        float radius2 = .55f*area/points.Length;
        Parallel.For(0,side,y =>
        {
            for (int x=0; x<side; x++)
            {
                int i = y*side+x, coverage = mean[i].Coverage(face);
                if (coverage == 0) continue;
                float total = 0;
                Vector3 rgb = default, err = default;
                foreach (var p in points)
                {
                    float w = Weight(x-p.x,y-p.y,radius2);
                    total += w;
                    rgb += p.value*w;
                    if (filteredNoise != null) err += p.noise*w;
                }
                float scale = coverage/(64f*total);
                light[i] += rgb*scale;
                if (filteredNoise != null) filteredNoise[i] += err*scale;
            }
        });
    }

    // Same display transform as BoxLight.compute. No filtering of direct light.
    static byte Encode(float x)
    {
        float v = x*(2.51f*x+.03f)/(x*(2.43f*x+.59f)+.14f);
        return (byte)Mathf.RoundToInt(255*Mathf.Pow(Mathf.Clamp01(v),1/2.2f));
    }

    static void Save(int side, string name, Layers[] mean, Vector3[] indirect, string folder=Output)
    {
        var pixels = new Color32[mean.Length];
        for (int i=0; i<pixels.Length; i++)
        {
            var c = mean[i].direct + (indirect == null ? mean[i].indirect : indirect[i]);
            pixels[i] = new Color32(Encode(c.x),Encode(c.y),Encode(c.z),255);
        }
        var tex = new Texture2D(side,side,TextureFormat.RGB24,false);
        try
        {
            tex.SetPixels32(pixels);
            File.WriteAllBytes($"{folder}/{name}.png",tex.EncodeToPNG());
        }
        finally { Object.DestroyImmediate(tex); }
    }

    static void Compare(int side, Layers[] mean, Vector3[] noise)
    {
        Directory.CreateDirectory(Output);
        Save(side,"reference",mean,null);
        var interior = new List<int>();
        double signal = 0, variance = 0;
        for (int i=0; i<mean.Length; i++)
        {
            for (int face=0; face<8; face++)
            {
                if (mean[i].Coverage(face) != 64) continue;
                interior.Add(i);
                signal += mean[i].indirect.sqrMagnitude;
                variance += noise[i].sqrMagnitude;
                break;
            }
        }
        signal -= variance;
        if (!(signal > 0)) throw new Exception("Missing indirect light.");
        var csv = new StringBuilder("regions,interior_pixels,spp,indirect_nrmse_pct,raw_nrmse_pct,ref_noise_pct\n");
        double floor = 100*Math.Sqrt(variance/signal);
        foreach (int count in Counts)
        {
            var light = new Vector3[mean.Length];
            var filteredNoise = new Vector3[mean.Length];
            Reconstruct(side,count,mean,noise,light,filteredNoise);
            double raw = 0, noisePower = 0;
            foreach (int i in interior)
            {
                raw += (light[i]-mean[i].indirect).sqrMagnitude;
                noisePower += (filteredNoise[i]-noise[i]).sqrMagnitude;
            }
            // E[||mean residual||² - ||half-difference residual||²] cancels
            // sampling variance for two independent estimates and a fixed filter.
            double corrected = 100*Math.Sqrt(Math.Max(0,raw-noisePower)/signal);
            if (double.IsNaN(corrected)) throw new Exception("Invalid reconstruction.");
            Save(side,count.ToString(),mean,light);
            csv.AppendLine(FormattableString.Invariant(
                $"{count},{interior.Count},{2*Pass},{corrected:F4},{100*Math.Sqrt(raw/signal):F4},{floor:F4}"));
            Debug.Log($"Region Study: {count} regions, indirect error {corrected:F3}%, ref noise {floor:F3}%.");
        }
        File.WriteAllText($"{Output}/metrics.csv",csv.ToString());
    }

    public static void Run()
    {
        if (!Application.isBatchMode) throw new InvalidOperationException("Use the menu in the editor.");
        EditorSceneManager.OpenScene(Scene);
        Export();
    }

    [MenuItem("Light Lab/02 - Export region comparison")]
    static void Export()
    {
        Capture(out int side, out var mean, out var noise);
        Compare(side,mean,noise);
    }

    static BoxStudy Capture(out int side, out Layers[] mean, out Vector3[] noise)
    {
        var study = Object.FindObjectOfType<BoxStudy>();
        if (!study || study.gameObject.scene.path != Scene || !SystemInfo.supportsComputeShaders)
            throw new InvalidOperationException("Open 01_CornellBox with compute shader support.");
        study.Restart();
        side = study.Render(BoxStudy.View.WithBounces,Pass,Pass).width;
        mean = new Layers[side*side];
        var first = new Layers[mean.Length];
        using (var buffer = new ComputeBuffer(mean.Length,32))
        {
            study.ReadLayers(buffer);
            buffer.GetData(first);
            // Continue the path sequence without repeating any sample index.
            study.Render(BoxStudy.View.WithBounces,Pass*2,Pass);
            study.ReadLayers(buffer);
            buffer.GetData(mean);
        }
        noise = new Vector3[mean.Length];
        for (int i=0; i<noise.Length; i++) noise[i] = first[i].indirect-mean[i].indirect;
        return study;
    }
}
