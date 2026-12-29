using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object=UnityEngine.Object;
using Trial=StressStudy.Case;

public static partial class RegionExperiment
{
    const string StressScene="Assets/10_1B_Stress.unity",StressOutput="Results/10.1B";
    const string StressMenu="Light Lab/10.1B - Edge stress test";
    static readonly Trial[] Trials=(Trial[])Enum.GetValues(typeof(Trial));

    [MenuItem(StressMenu,true)]
    static bool CanOpenStress()=>!EditorApplication.isPlayingOrWillChangePlaymode;
    [MenuItem(StressMenu)]
    static void OpenStress()
    {
        if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        EditorSceneManager.OpenScene(StressScene);
        EditorApplication.isPlaying=true;
    }

    public static void BuildStressScene()
    {
        if(!Application.isBatchMode || File.Exists(StressScene)) throw new InvalidOperationException("Needs a clean batch copy.");
        var scene=EditorSceneManager.OpenScene(EdgeScene);
        var obj=Object.FindObjectOfType<EdgeStudy>().gameObject;
        var fields=new SerializedObject(obj.AddComponent<StressStudy>());
        fields.FindProperty("fixture").objectReferenceValue=AssetDatabase.LoadAssetAtPath<Shader>("Assets/StressSurface.shader");
        fields.ApplyModifiedPropertiesWithoutUndo();
        if(!EditorSceneManager.SaveScene(scene,StressScene)) throw new IOException(StressScene);
        Debug.Log("Stress scene saved.");
    }

    static NativeLighting StressSetup(out StressStudy test,out EdgeStudy edges)
    {
        if(!Application.isBatchMode) throw new InvalidOperationException("Batch editor only.");
        Directory.CreateDirectory(StressOutput);
        EditorSceneManager.OpenScene(StressScene);
        var game=Object.FindObjectOfType<NativeLighting>();
        game.Initialize();
        test=game.GetComponent<StressStudy>();
        test.Initialize();
        edges=game.GetComponent<EdgeStudy>();
        edges.enabled=false;
        if(game.Eye.allowMSAA || game.Eye.allowHDR) throw new InvalidOperationException("Expected 1x LDR.");
        return game;
    }

    public static void StressViews()
    {
        var game=StressSetup(out var test,out var edges);
        var src=NativeTarget(game.Eye,1280,720,1);
        var dst=new RenderTexture(1280,720,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Linear);
        var copy=new Texture2D(1280,720,TextureFormat.RGB24,false,true);
        try
        {
            game.SetPose(StressStudy.Path(1/12f),0);
            game.Paint();
            foreach(Trial scene in Trials)
            {
                test.Select(scene);
                game.Eye.Render();
                edges.Detect(src);
                foreach(var view in new[]{EdgeStudy.View.Raw,EdgeStudy.View.Overlay,EdgeStudy.View.Edges})
                {
                    edges.Inspect(src,dst,view);
                    ReadEdge(dst,copy);
                    File.WriteAllBytes($"{StressOutput}/{scene}_{view}.png",copy.EncodeToPNG());
                }
            }
            Debug.Log("Stress stills completed.");
        }
        finally
        {
            game.Eye.targetTexture=null;
            edges.Release(); test.Release(); game.Release();
            Object.DestroyImmediate(src); Object.DestroyImmediate(dst); Object.DestroyImmediate(copy);
        }
    }
}
