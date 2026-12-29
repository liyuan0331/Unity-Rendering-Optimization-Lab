using System;
using System.IO;
using System.Globalization;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

public static partial class RegionExperiment
{
    const string PointData = "Library/LightLab05";
    const int TrainCases = 512, ValidationCases = 16, ExamplesPerCase = 4096;

    static float Radical(int index, int radix)
    {
        float factor=1, value=0;
        while (index>0)
        {
            factor/=radix;
            value+=(index%radix)*factor;
            index/=radix;
        }
        return value;
    }

    public static void BuildPointData() => WriteExamples(PointData,false);
    public static void BuildWalkData() => WriteExamples("Library/LightLab09",true);

    static void WriteExamples(string folder,bool walk)
    {
        if (!Application.isBatchMode) throw new InvalidOperationException("Dataset generation runs in a batch editor.");
        EditorSceneManager.OpenScene(Scene);
        var study=UnityEngine.Object.FindObjectOfType<BoxStudy>();
        var shader=study.shader;
        int kernel=shader.FindKernel(walk ? "WalkExamples":"PointExamples");
        Directory.CreateDirectory(folder);
        var colors=Array.ConvertAll(study.surfaces,r=>(Vector4)r.sharedMaterial.color.linear);
        var ball=study.surfaces[6].transform;
        var block=study.surfaces[5].transform;
        float radius=ball.lossyScale.x*.5f;
        var lamp=study.lamp.lossyScale;
        var rows=new float[ExamplesPerCase*33];
        var bytes=new byte[rows.Length*sizeof(float)];
        var inv=CultureInfo.InvariantCulture;
        using (var buffer=new ComputeBuffer(rows.Length,4))
        using (var shadow=walk ? LiveLighting.LoadShadow():null)
        using (var stream=File.Create(folder+"/samples.bin"))
        using (var manifest=new StreamWriter(folder+"/cases.csv"))
        {
            manifest.WriteLine("split,lampX,lampZ,ballX,ballZ,leftR,leftG,leftB,rightR,rightG,rightB");
            study.PreparePointExperiment();
            shader.SetBuffer(kernel,"Examples",buffer);
            if (walk) shader.SetBuffer(kernel,"ShadowWeights",shadow);
            int index=0;
            for (int k=0; k<TrainCases+ValidationCases; k++)
            {
                Vector3 center;
                do
                {
                    index++;
                    center=new Vector3(.10f+.49f*Radical(index,5),radius,-.585f+.93f*Radical(index,7));
                } while (block.GetComponent<Renderer>().bounds.SqrDistance(center)<(radius+.015f)*(radius+.015f));
                float x=.94f*(Radical(index,2)-.5f), z=1.04f*(Radical(index,3)-.5f);
                // Each color channel is an independent example of diffuse transport.
                // Include saturated and muted wall pairs in both orientations.
                float a=.01f+.11f*Radical(index,11), b=.01f+.11f*Radical(index,13);
                colors[3]=new Vector4(.33f+.46f*Radical(index,17),a,.012f+.76f*Radical(index,19),1);
                colors[4]=new Vector4(b,.33f+.46f*Radical(index,23),.012f+.76f*Radical(index,29),1);
                if (k%3==0) colors[4].z=b;
                if (k%5==0) colors[3].z=a;
                bool training=k<TrainCases;
                manifest.WriteLine(string.Join(",",training ? "train" : "validation",
                    x.ToString("R",inv),z.ToString("R",inv),center.x.ToString("R",inv),center.z.ToString("R",inv),
                    colors[3].x.ToString("R",inv),colors[3].y.ToString("R",inv),colors[3].z.ToString("R",inv),
                    colors[4].x.ToString("R",inv),colors[4].y.ToString("R",inv),colors[4].z.ToString("R",inv)));
                shader.SetVector("Sphere",new Vector4(center.x,center.y,center.z,radius));
                shader.SetVector("Lamp",new Vector4(x,z,lamp.x*.5f,lamp.z*.5f));
                shader.SetVectorArray("Reflectance",colors);
                shader.SetInt("SceneIndex",k+1);
                shader.SetInt("Paths",training ? 1024 : 4096);
                shader.Dispatch(kernel,8,8,1);
                buffer.GetData(rows);
                Buffer.BlockCopy(rows,0,bytes,0,bytes.Length);
                stream.Write(bytes,0,bytes.Length);
                if (k%64==0) Debug.Log($"Point samples: case {k} / {TrainCases+ValidationCases}");
            }
        }
        Debug.Log("Point samples: finished.");
    }
}
