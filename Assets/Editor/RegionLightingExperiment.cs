using System;
using System.IO;
using UnityEditor;
using UnityEngine;

public static partial class RegionExperiment
{
    internal const string RegionalOutput="Results/06";

    public static void RunRegional() => RunRoomPair(RegionalOutput,true);

    [MenuItem("Light Lab/06 - Export regional lighting")]
    static void ExportRegional() => EvaluatePointModel(RegionalOutput,true);

    sealed class RegionalPrediction
    {
        public Patch[][] sites;
        public readonly Vector3[] light=new Vector3[Resolution*Resolution];
        public readonly Vector3[] constant=new Vector3[Resolution*Resolution];
    }

    static RegionalPrediction PredictRegions(BoxStudy study, Patch[][] layout, uint[] ids)
    {
        const int parameters=11472, recordSize=19;
        var model=AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Editor/RegionModel.bytes");
        if (!model || model.bytes.Length!=parameters*4)
            throw new InvalidDataException("Expected 32-64-64-64-16 region model.");
        var weights=new float[parameters];
        Buffer.BlockCopy(model.bytes,0,weights,0,parameters*4);
        var starts=new uint[layout.Length+1];
        for (int f=0; f<layout.Length; f++)
        {
            if (layout[f].Length==0) throw new InvalidDataException("Missing visible surface.");
            starts[f+1]=starts[f]+(uint)layout[f].Length;
        }
        if (starts[layout.Length]!=Budget || ids.Length!=Budget)
            throw new InvalidDataException("Expected 128 centers.");
        var prediction=new RegionalPrediction { sites=Array.ConvertAll(layout,face=>(Patch[])face.Clone()) };
        var shader=study.shader;
        int encode=shader.FindKernel("RegionCoefficients");
        int decode=shader.FindKernel("RegionRender");
        study.PreparePointExperiment();
        var data=new Vector3[Budget*recordSize];
        using (var network=new ComputeBuffer(parameters,4))
        using (var queries=new ComputeBuffer(Budget,4))
        using (var records=new ComputeBuffer(data.Length,12))
        using (var ranges=new ComputeBuffer(starts.Length,4))
        using (var light=new ComputeBuffer(prediction.light.Length,12))
        using (var constant=new ComputeBuffer(prediction.constant.Length,12))
        {
            network.SetData(weights);
            queries.SetData(ids);
            ranges.SetData(starts);
            shader.SetInt("Width",Resolution);
            shader.SetInt("Height",Resolution);
            shader.SetInt("QueryCount",Budget);
            shader.SetBuffer(encode,"Model",network);
            shader.SetBuffer(encode,"QueryIds",queries);
            shader.SetBuffer(encode,"RegionData",records);
            shader.Dispatch(encode,(Budget+63)/64,1,1);
            // The decoder consumes the coefficient records, never the MLP.
            shader.SetBuffer(decode,"Records",records);
            shader.SetBuffer(decode,"FaceStart",ranges);
            shader.SetBuffer(decode,"RegionResult",light);
            shader.SetBuffer(decode,"ConstantResult",constant);
            shader.Dispatch(decode,Resolution/8,Resolution/8,1);
            records.GetData(data);
            light.GetData(prediction.light);
            constant.GetData(prediction.constant);
        }

        // Export the center colors for the viewer. The records stay on the GPU
        // throughout reconstruction and are only read back for diagnostics.
        for (int f=0; f<layout.Length; f++)
        {
            var c=study.surfaces[f<6 ? f : f-1].sharedMaterial.color.linear;
            var scale=study.emission*new Vector3(c.r,c.g,c.b);
            for (int j=0; j<layout[f].Length; j++)
            {
                int start=recordSize*((int)starts[f]+j);
                var a=Vector3.Max(Vector3.zero,data[start+3]+3*Vector3.one)/30;
                prediction.sites[f][j].value=Vector3.Scale(scale,Vector3.Scale(a,a));
            }
        }
        // A failed shader dispatch can still return a finite, zero-filled buffer.
        foreach (var values in new[] { data, prediction.constant, prediction.light })
        {
            double energy=0;
            foreach (var v in values) energy+=v.sqrMagnitude;
            if (!(energy>0) || double.IsInfinity(energy))
                throw new InvalidDataException("Invalid region output. Check the compute shader log.");
        }
        Debug.Log($"Region study: {Budget} centers, 16 RGB coefficients each, two reconstructions complete.");
        return prediction;
    }
}
