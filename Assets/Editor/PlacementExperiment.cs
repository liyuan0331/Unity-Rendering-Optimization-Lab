using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

public static partial class RegionExperiment
{
    internal const string PlacementOutput = "Results/04";
    const int Resolution = 768;

    // Exactly the output of ReadPlacement. No indirect RGB or temporal history.
    struct PlacementPixel
    {
        public Vector3 position, normal;
        public float direct;
        public uint low, high;
    }

    // Distance to the closest OTHER solid. The room extends from (-1,0,-1)
    // to (1,2,1) with the front open. Block and sphere are read from the scene.
    struct Solids
    {
        public Vector3 block, half, ball;
        public Quaternion inverse;
        public float radius;

        public float Gap(Vector3 p, int face)
        {
            float d=2;
            if (face!=0) d=Mathf.Min(d,p.y);
            if (face!=1) d=Mathf.Min(d,2-p.y);
            if (face!=2) d=Mathf.Min(d,1-p.z);
            if (face!=3) d=Mathf.Min(d,1+p.x);
            if (face!=4) d=Mathf.Min(d,1-p.x);
            if (face!=5 && face!=6)
            {
                var q=inverse*(p-block);
                var v=new Vector3(Mathf.Abs(q.x),Mathf.Abs(q.y),Mathf.Abs(q.z))-half;
                d=Mathf.Min(d,Vector3.Max(Vector3.zero,v).magnitude);
            }
            if (face!=7) d=Mathf.Min(d,(p-ball).magnitude-radius);
            return Mathf.Max(d,0);
        }
    }

    // Three dimensionless features describe spatial variation, not irradiance.
    // Reuse the 03 allocator to preserve those variations. Discard its fitted
    // feature values completely before estimating real RGB at fixed positions.
    static Patch[][] Place(Layers[] mask, Vector3[] cues)
    {
        var surfaces=new Surface[Faces.Length];
        for (int face=0; face<surfaces.Length; face++)
            surfaces[face]=new Surface(Resolution,face,mask,cues);
        var layout=Allocate(surfaces,false,minimumPerFace:8);
        for (int f=0; f<surfaces.Length; f++)
        {
            surfaces[f].Fit(layout[f],moves:12);
            for (int j=0; j<layout[f].Length; j++) layout[f][j].value=default;
        }
        return layout;
    }

    static Layers[] ChooseLocations(BoxStudy study, out Patch[][] geometry, out Patch[][] combined)
    {
        var input=new PlacementPixel[Resolution*Resolution];
        using (var buffer=new ComputeBuffer(input.Length,36))
        {
            study.ReadPlacement(buffer);
            buffer.GetData(input);
        }
        var cube=study.surfaces[5].transform;
        var ball=study.surfaces[6].transform;
        var solids=new Solids { block=cube.position,half=cube.lossyScale*.5f,
            inverse=Quaternion.Inverse(cube.rotation),ball=ball.position,radius=ball.lossyScale.x*.5f };
        var lamp=study.lamp.position;
        lamp.y=2;
        var albedo=Array.ConvertAll(study.surfaces,r=>
        {
            var c=r.sharedMaterial.color.linear;
            return new Vector3(c.r,c.g,c.b);
        });
        var mask=new Layers[input.Length];
        var shape=new Vector3[input.Length];
        var lit=new Vector3[input.Length];
        for (int i=0; i<input.Length; i++)
        {
            var q=input[i];
            mask[i].low=q.low;
            mask[i].high=q.high;
            int face=0;
            while (face<8 && mask[i].Coverage(face)!=64) face++;
            if (face==8) continue;

            var p=q.position;
            var n=q.normal;
            float u=(i%Resolution)*(2f/Resolution);
            float v=(i/Resolution)*(2f/Resolution);
            float depth=Mathf.Clamp(1+p.z,0,1.3f);
            float contact=1-Mathf.Exp(-6*solids.Gap(p,face));
            // Screen extent, change of orientation, distance to opening and contacts.
            shape[i]=.16f*Vector3.Max(Vector3.zero,new Vector3(u+.5f*n.x,v+.5f*n.y,
                .65f+.325f*depth+.65f*n.z+.25f*contact));
            var color=albedo[face<6 ? face : face-1];
            // Bound direct contrast so a hard shadow cannot monopolize the budget.
            float incident=q.direct/(q.direct+.25f);
            float proximity=study.emission/11f/(.4f+(p-lamp).sqrMagnitude);
            lit[i]=shape[i]+.032f*color*incident+.024f*(color+.4f*Vector3.one)*proximity;
        }
        geometry=Place(mask,shape);
        combined=Place(mask,lit);
        return mask;
    }

    public static void RunPlacement()
    {
        if (!Application.isBatchMode) throw new InvalidOperationException("Use the menu in the editor.");
        EditorSceneManager.OpenScene(Scene);
        ExportPlacement();
    }

    [MenuItem("Light Lab/04 - Export placement comparison")]
    static void ExportPlacement()
    {
        var study=Object.FindObjectOfType<BoxStudy>();
        if (!study || study.gameObject.scene.path!=Scene || !SystemInfo.supportsComputeShaders)
            throw new InvalidOperationException("Open 01_CornellBox with compute shader support.");
        // The entire placement decision precedes Capture and Pilot.
        ChooseLocations(study,out var geometry,out var combined);
        Debug.Log("Placement: both 128-site layouts locked before reference capture.");
        Capture(out int side,out var mean,out var noise);
        var pilot=Pilot(study,mean,2*Pass,out _);
        var surfaces=new Surface[Faces.Length];
        for (int f=0; f<8; f++) surfaces[f]=new Surface(side,f,mean,pilot);
        var table=new StringBuilder("method,regions,indirect_nrmse_pct,ball_contact_pct,upper_corners_pct\n");
        var sites=new StringBuilder("method,surface,x,y_from_top,r,g,b\n");
        Directory.CreateDirectory(PlacementOutput);
        Save(side,"reference",mean,null,PlacementOutput);

        void Evaluate(string name,Patch[][] layout,int moves=0)
        {
            var light=new Vector3[mean.Length];
            for (int f=0; f<8; f++)
            {
                surfaces[f].Fit(layout[f],moves:moves);
                Interpolate(side,f,surfaces[f].area,mean,layout[f],light);
            }
            Measure(name,side,mean,noise,light,null,layout,table,sites,PlacementOutput);
        }

        Evaluate("geometry128",geometry);
        Evaluate("combined128",combined);
        Evaluate("adaptive128",Allocate(surfaces,false),12);
        foreach (int count in new[] { Budget,512 })
        {
            var fixedLayout=new Patch[8][];
            Reconstruct(side,count,mean,noise,new Vector3[mean.Length],new Vector3[mean.Length],fixedLayout);
            Evaluate("fit"+count,fixedLayout);
        }
        File.WriteAllText($"{PlacementOutput}/metrics.csv",table.ToString());
        File.WriteAllText($"{PlacementOutput}/sites.csv",sites.ToString());
    }
}
