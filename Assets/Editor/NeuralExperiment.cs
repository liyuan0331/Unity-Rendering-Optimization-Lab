using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

public static partial class RegionExperiment
{
    internal const string NeuralOutput = "Results/05";

    static Vector3[] Predict(BoxStudy study, uint[] ids)
    {
        const int parameters = 10497;
        var model=AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Editor/PointModel.bytes");
        if (!model || model.bytes.Length!=parameters*4) throw new InvalidDataException("Expected 32-64-64-64-1 point model.");
        var weights=new float[parameters];
        Buffer.BlockCopy(model.bytes,0,weights,0,parameters*4);
        var values=new Vector3[ids?.Length ?? Resolution*Resolution];
        var shader=study.shader;
        int kernel=shader.FindKernel("PointRender");
        study.PreparePointExperiment();
        using (var network=new ComputeBuffer(parameters,4))
        using (var queries=new ComputeBuffer(ids?.Length ?? 1,4))
        using (var output=new ComputeBuffer(values.Length,12))
        {
            network.SetData(weights);
            queries.SetData(ids ?? new uint[1]);
            shader.SetInt("Width",Resolution);
            shader.SetInt("Height",Resolution);
            shader.SetInt("QueryCount",ids?.Length ?? 0);
            shader.SetBuffer(kernel,"Model",network);
            shader.SetBuffer(kernel,"QueryIds",queries);
            shader.SetBuffer(kernel,"Predictions",output);
            shader.Dispatch(kernel,(values.Length+63)/64,1,1);
            output.GetData(values);
        }
        if (!Array.Exists(values,v=>v.sqrMagnitude>0))
            throw new InvalidDataException("Empty point output. Check the compute shader log.");
        return values;
    }

    [MenuItem("Light Lab/05 - Export neural comparison")]
    static void ExportNeural() => EvaluatePointModel(NeuralOutput);

    static void EvaluatePointModel(string folder, bool compareRegions=false)
    {
        var study=Object.FindObjectOfType<BoxStudy>();
        if (!study || study.gameObject.scene.path!=Scene || !SystemInfo.supportsComputeShaders)
            throw new InvalidOperationException("Open 01_CornellBox with compute shader support.");
        var mask=ChooseLocations(study,out _,out var layout);
        var ids=new uint[Budget];
        int j=0;
        foreach (var face in layout)
            foreach (var p in face)
                ids[j++]=(uint)((int)p.y*Resolution+(int)p.x);
        if (j!=Budget) throw new InvalidDataException("Expected 128 query locations.");
        // 06 finishes both regional reconstructions before any point-model
        // prediction or reference capture. Only the site coordinates are shared.
        var regions=compareRegions ? PredictRegions(study,layout,ids) : null;
        var samples=Predict(study,ids);
        var sparse=new Vector3[mask.Length];
        j=0;
        for (int f=0; f<layout.Length; f++)
        {
            for (int k=0; k<layout[f].Length; k++) layout[f][k].value=samples[j++];
            int area=0;
            foreach (var pixel in mask) if (pixel.Coverage(f)==64) area++;
            Interpolate(Resolution,f,area,mask,layout[f],sparse);
        }
        // Independent control: predict everywhere, then fit the same 128 centers.
        var dense=Predict(study,null);
        for (int k=0; k<ids.Length; k++)
            if ((samples[k]-dense[ids[k]]).sqrMagnitude>1e-8f)
                throw new InvalidDataException("Dense and sparse GPU queries disagree.");
        var fit=new Patch[layout.Length][];
        var compressed=new Vector3[mask.Length];
        for (int f=0; f<layout.Length; f++)
        {
            fit[f]=(Patch[])layout[f].Clone();
            var surface=new Surface(Resolution,f,mask,dense);
            surface.Fit(fit[f]);
            Interpolate(Resolution,f,surface.area,mask,fit[f],compressed);
        }
        Debug.Log($"Point study {folder}: 128 queries verified against dense predictions before reference.");
        Capture(out int side,out var mean,out var noise);
        if (side!=Resolution) throw new InvalidOperationException("Expected 768px reference.");
        Directory.CreateDirectory(folder);
        Save(side,"direct",mean,new Vector3[mean.Length],folder);
        Save(side,"reference",mean,null,folder);
        var table=new StringBuilder("method,regions,indirect_nrmse_pct,ball_contact_pct,upper_corners_pct,raw_nrmse_pct,ref_noise_pct\n");
        var sites=new StringBuilder("method,surface,x,y_from_top,r,g,b\n");
        var ball=study.surfaces[6].transform;
        var foot=study.transform.InverseTransformPoint(ball.position-Vector3.up*ball.lossyScale.x*.5f);
        float scale=side*.5f/(foot.z*Mathf.Tan(study.GetComponent<Camera>().fieldOfView*Mathf.Deg2Rad*.5f));
        int cx=Mathf.RoundToInt(side*.5f+scale*foot.x), cy=Mathf.RoundToInt(side*.5f+scale*foot.y);
        Measure("sparse128",side,mean,noise,sparse,null,layout,table,sites,folder,cx,cy,reportNoise:true);
        Measure("fit128",side,mean,noise,compressed,null,fit,table,sites,folder,cx,cy,reportNoise:true);
        Measure("neural",side,mean,noise,dense,null,null,table,sites,folder,cx,cy,reportNoise:true);
        if (regions!=null)
        {
            Measure("constant128",side,mean,noise,regions.constant,null,regions.sites,table,sites,folder,cx,cy,reportNoise:true);
            Measure("region128",side,mean,noise,regions.light,null,regions.sites,table,sites,folder,cx,cy,reportNoise:true);
        }
        File.WriteAllText($"{folder}/metrics.csv",table.ToString());
        File.WriteAllText($"{folder}/sites.csv",sites.ToString());
        // Strip the common direct layer only after exporting all composite images.
        for (int i=0; i<mean.Length; i++) mean[i].direct=default;
        Save(side,"indirectAI",mean,dense,folder);
        Save(side,"indirectRef",mean,null,folder);
        if (regions!=null) Save(side,"indirectRegion",mean,regions.light,folder);
        Debug.Log($"Point study {folder}: finished. Contact center {cx}, {cy}.");
    }

    // The alternate test is confined to an unsaved batch scene.
    public static void RunNeural() => RunRoomPair(NeuralOutput,false);

    static void RunRoomPair(string folder, bool compareRegions)
    {
        if (!Application.isBatchMode) throw new InvalidOperationException("Use the menu in the editor.");
        EditorSceneManager.OpenScene(Scene);
        EvaluatePointModel(folder,compareRegions);
        var study=Object.FindObjectOfType<BoxStudy>();
        var ball=study.surfaces[6].transform;
        var center=ball.position;
        var lamp=study.lamp.position;
        var left=study.surfaces[3];
        var right=study.surfaces[4];
        var oldLeft=left.sharedMaterial;
        var oldRight=right.sharedMaterial;
        var blue=new Material(oldLeft) { color=new Color(.03f,.17f,.72f).gamma };
        var orange=new Material(oldRight) { color=new Color(.76f,.27f,.028f).gamma };
        try
        {
            left.sharedMaterial=blue;
            right.sharedMaterial=orange;
            ball.position=new Vector3(.27f,center.y,-.48f);
            study.lamp.position=new Vector3(-.32f,lamp.y,-.28f);
            EvaluatePointModel(folder+"/Variant",compareRegions);
        }
        finally
        {
            ball.position=center;
            study.lamp.position=lamp;
            left.sharedMaterial=oldLeft;
            right.sharedMaterial=oldRight;
            Object.DestroyImmediate(blue);
            Object.DestroyImmediate(orange);
            study.Restart();
        }
    }
}
