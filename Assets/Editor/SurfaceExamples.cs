using System;
using System.IO;
using System.Globalization;
using UnityEditor.SceneManagement;
using UnityEngine;

public static partial class RegionExperiment
{
    // Use the identical training/validation poses as 05. No frames of the movie.
    public static void BuildSurfaceData()
    {
        if (!Application.isBatchMode) throw new InvalidOperationException("Dataset generation is batch-only.");
        EditorSceneManager.OpenScene(Scene);
        var study=LiveLighting.Find();
        var shader=study.shader;
        study.PreparePointExperiment();
        int kernel=shader.FindKernel("SurfaceExamples");
        var lamp=study.lamp.lossyScale;
        var radius=study.surfaces[6].transform.lossyScale.x*.5f;
        const string dir="Library/LightLab08";
        Directory.CreateDirectory(dir);
        var rows=new float[4096*26];
        var bytes=new byte[rows.Length*4];
        var cases=File.ReadAllLines("Results/05/cases.csv");
        if (cases.Length!=529) throw new InvalidDataException("Expected 528 rooms.");
        using (var buffer=new ComputeBuffer(rows.Length,4))
        using (var stream=File.Create(dir+"/direct.bin"))
        {
            shader.SetBuffer(kernel,"ShadowData",buffer);
            for (int k=1;k<cases.Length;k++)
            {
                var values=cases[k].Split(',');
                float V(int i)=>float.Parse(values[i],CultureInfo.InvariantCulture);
                shader.SetVector("Lamp",new Vector4(V(1),V(2),lamp.x*.5f,lamp.z*.5f));
                shader.SetVector("Sphere",new Vector4(V(3),radius,V(4),radius));
                shader.SetInt("PoseIndex",k);
                shader.SetInt("LightPaths",values[0]=="train" ? 1536 : 4096);
                shader.Dispatch(kernel,8,8,1);
                buffer.GetData(rows);
                Buffer.BlockCopy(rows,0,bytes,0,bytes.Length);
                stream.Write(bytes,0,bytes.Length);
            }
        }
        Debug.Log("Lab08 training samples complete.");
    }
}
