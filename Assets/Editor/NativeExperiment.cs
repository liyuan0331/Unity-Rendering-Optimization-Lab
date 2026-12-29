using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object=UnityEngine.Object;

public static partial class RegionExperiment
{
    const string NativeScene="Assets/10_Native.unity",NativeOutput="Results/10";

    [MenuItem("Light Lab/10 - Native Game view",true)]
    static bool CanOpenNative() => !EditorApplication.isPlayingOrWillChangePlaymode;
    [MenuItem("Light Lab/10 - Native Game view")]
    static void OpenNative()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        EditorSceneManager.OpenScene(NativeScene);
        EditorApplication.isPlaying=true;
    }

    // One-time scene construction in a batch copy. Never replace a saved scene.
    public static void BuildNativeScene()
    {
        if (!Application.isBatchMode || File.Exists(NativeScene))
            throw new InvalidOperationException("Requires a clean batch copy without 10_Native.");
        var scene=EditorSceneManager.OpenScene(Scene);
        var study=LiveLighting.Find();
        study.enabled=false;
        var camera=study.GetComponent<Camera>();
        camera.nearClipPlane=.01f;
        camera.farClipPlane=32;
        camera.allowMSAA=true;
        camera.backgroundColor=new Color(.05770713f,.06873269f,.08908915f,1);
        var driver=study.gameObject.AddComponent<NativeLighting>();
        var fields=new SerializedObject(driver);
        void Bind(string name,string path)
        {
            var asset=AssetDatabase.LoadMainAssetAtPath(path);
            if (!asset) throw new InvalidDataException(path);
            fields.FindProperty(name).objectReferenceValue=asset;
        }
        Bind("surfaceShader","Assets/NativeSurface.shader");
        Bind("regionWeights","Assets/Editor/WalkModel.bytes");
        Bind("shadowWeights","Assets/Editor/SurfaceModel.bytes");
        fields.ApplyModifiedPropertiesWithoutUndo();
        if (!EditorSceneManager.SaveScene(scene,NativeScene)) throw new IOException(NativeScene);
        Debug.Log("Lab10 native scene saved.");
    }

    static NativeLighting NativeSetup()
    {
        if (!Application.isBatchMode) throw new InvalidOperationException("Batch editor only.");
        Directory.CreateDirectory(NativeOutput);
        EditorSceneManager.OpenScene(NativeScene);
        var live=Object.FindObjectOfType<NativeLighting>();
        live.Initialize();
        return live;
    }

    static RenderTexture NativeTarget(Camera camera,int width,int height,int aa)
    {
        var rt=new RenderTexture(width,height,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Linear)
            { antiAliasing=aa, hideFlags=HideFlags.HideAndDontSave };
        if (!rt.Create()) throw new InvalidOperationException("Camera target creation failed.");
        camera.targetTexture=rt;
        camera.aspect=width/(float)height;
        return rt;
    }

    static void NativeFrame(NativeLighting live,Texture2D copy)
    {
        var previous=RenderTexture.active;
        var target=live.Eye.targetTexture;
        try
        {
            live.Eye.Render();
            RenderTexture.active=target;
            copy.ReadPixels(new Rect(0,0,target.width,target.height),0,0,false);
            copy.Apply(false,false);
        }
        finally { RenderTexture.active=previous; }
    }

    public static void NativeModes()
    {
        var live=NativeSetup();
        var copy=new Texture2D(1280,720,TextureFormat.RGBA32,false,true);
        var target=NativeTarget(live.Eye,copy.width,copy.height,4);
        try
        {
            live.SetPose(WalkCamera.Tour(.135f),0);
            live.Paint();
            foreach(NativeLighting.View mode in Enum.GetValues(typeof(NativeLighting.View)))
            {
                live.Select(mode);
                NativeFrame(live,copy);
                File.WriteAllBytes($"{NativeOutput}/{mode}.png",copy.EncodeToPNG());
            }
            if (live.PaintCount!=1) throw new InvalidDataException("Display changes repainted lighting.");
            Debug.Log($"Lab10 four native modes, {live.PaintCount} atlas update. MSAA {target.antiAliasing}x.");
        }
        finally
        {
            live.Eye.targetTexture=null;
            Object.DestroyImmediate(target);
            Object.DestroyImmediate(copy);
            live.Release();
        }
    }
}
