using System;
using System.IO;
using UnityEditor;
using UnityEngine;

public static partial class RegionExperiment
{
    internal const string CityOutput="Results/11";
    static ComputeShader Teacher11()=>AssetDatabase.LoadAssetAtPath<ComputeShader>("Assets/Editor/CityTeacher.compute");
    public static void CityExamples()
    {
        if(!Application.isBatchMode) throw new InvalidOperationException("Batch only.");
        const int n=4096,groups=18;
        var teacher=Teacher11();
        int k=teacher.FindKernel("Learn");
        var roof=new Material(AssetDatabase.LoadAssetAtPath<Shader>("Assets/CityHeight.shader"));
        var rng=new System.Random(110);
        Directory.CreateDirectory("Library/LightLab11");
        using var buffer=new ComputeBuffer(n*19,4);
        teacher.SetBuffer(k,"Examples",buffer);
        var data=new float[n*19];
        var bytes=new byte[data.Length*4];
        using var stream=File.Create("Library/LightLab11/train.bin");
        try
        {
            // Seeds 310..325 train, 326..327 validate. The two interactive
            // layouts (101 and 204) are never used in either split.
            for(int i=0;i<groups;i++)
            {
                bool dense=i%2==1;
                using var field=new CityField(dense?40:10,dense?25:10,310+i);
                field.Project(roof);
                teacher.SetInts("Blocks",field.nx,field.nz);
                for(int j=0;j<8;j++)
                {
                    // Same receiver and a neighbouring light position at 60 Hz.
                    float x=(float)rng.NextDouble()*.94f-.47f,z=(float)rng.NextDouble()*.86f-.45f;
                    float dx=(float)rng.NextDouble()*.016f-.008f,dz=(float)rng.NextDouble()*.026f-.013f;
                    int seed=rng.Next();
                    for(int t=0;t<2;t++)
                    {
                        field.Bind(teacher,k,new Vector4(x+t*dx,z+t*dz,.41f,.33f),11);
                        teacher.SetInt("Seed",seed);
                        teacher.Dispatch(k,n/64,1,1);
                        buffer.GetData(data);
                        Buffer.BlockCopy(data,0,bytes,0,bytes.Length);
                        stream.Write(bytes,0,bytes.Length);
                    }
                }
                if(i%4==0) Debug.Log($"Lab11 teacher group {i}, open {data[16]}, label {data[17]}.");
            }
            Debug.Log($"Lab11 teacher done {groups*16*n}.");
        }
        finally { CityField.Discard(roof); }
    }
}
