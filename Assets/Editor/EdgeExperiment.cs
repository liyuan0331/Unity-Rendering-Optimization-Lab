using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object=UnityEngine.Object;

public static partial class RegionExperiment
{
    const string EdgeScene="Assets/10_1_Edges.unity",EdgeOutput="Results/10.1";
    const string EdgeMenu="Light Lab/10.1 - Edge detection";

    [MenuItem(EdgeMenu,true)]
    static bool CanOpenEdges() => !EditorApplication.isPlayingOrWillChangePlaymode;
    [MenuItem(EdgeMenu)]
    static void OpenEdges()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        EditorSceneManager.OpenScene(EdgeScene);
        EditorApplication.isPlaying=true;
    }

    public static void BuildEdgeScene()
    {
        if (!Application.isBatchMode || File.Exists(EdgeScene)) throw new InvalidOperationException("Needs a clean batch copy.");
        var scene=EditorSceneManager.OpenScene(NativeScene);
        var cam=Object.FindObjectOfType<NativeLighting>().GetComponent<Camera>();
        cam.allowMSAA=false;
        cam.allowHDR=false;
        var bg=cam.backgroundColor;
        bg.a=0;
        cam.backgroundColor=bg;
        var fields=new SerializedObject(cam.gameObject.AddComponent<EdgeStudy>());
        fields.FindProperty("detector").objectReferenceValue=AssetDatabase.LoadAssetAtPath<Shader>("Assets/EdgeStudy.shader");
        fields.ApplyModifiedPropertiesWithoutUndo();
        if (!EditorSceneManager.SaveScene(scene,EdgeScene)) throw new IOException(EdgeScene);
        Debug.Log("LabEdge scene saved.");
    }

    static NativeLighting EdgeSetup(out EdgeStudy edges)
    {
        if (!Application.isBatchMode) throw new InvalidOperationException("Batch editor only.");
        Directory.CreateDirectory(EdgeOutput);
        EditorSceneManager.OpenScene(EdgeScene);
        var game=Object.FindObjectOfType<NativeLighting>();
        game.Initialize();
        edges=game.GetComponent<EdgeStudy>();
        if (game.Eye.allowMSAA || game.Eye.allowHDR) throw new InvalidOperationException("Check camera flags.");
        return game;
    }

    static void ReadEdge(RenderTexture rt,Texture2D image)
    {
        var old=RenderTexture.active;
        try
        {
            RenderTexture.active=rt;
            image.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0,false);
            image.Apply(false,false);
        }
        finally { RenderTexture.active=old; }
    }

    public static void EdgeModes()
    {
        var game=EdgeSetup(out var edges);
        void Render(int width,int height,bool gap)
        {
            var src=NativeTarget(game.Eye,width,height,1);
            var dst=new RenderTexture(width,height,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Linear);
            var copy=new Texture2D(width,height,TextureFormat.RGB24,false,true);
            try
            {
                game.SetPose(gap ? WalkCamera.Home:WalkCamera.Tour(.135f),gap ? 147.75f/360:0);
                game.Paint();
                game.Eye.Render();
                edges.Detect(src);
                void Save(string name,EdgeStudy.View view,Vector4 zoom=default)
                {
                    edges.Inspect(src,dst,view,.5f,zoom);
                    ReadEdge(dst,copy);
                    File.WriteAllBytes($"{EdgeOutput}/{name}.png",copy.EncodeToPNG());
                }
                if (!gap)
                {
                    foreach (EdgeStudy.View view in Enum.GetValues(typeof(EdgeStudy.View)))
                        Save(view.ToString(),view);
                }
                else
                {
                    // (384,248) in screen space is (384,520) from the top of the PNG.
                    Save("Gap",EdgeStudy.View.Overlay);
                    Save("GapZoom",EdgeStudy.View.Overlay,new Vector4(.5f,248f/768,6,0));
                }
            }
            finally
            {
                game.Eye.targetTexture=null;
                Object.DestroyImmediate(src); Object.DestroyImmediate(dst); Object.DestroyImmediate(copy);
            }
        }
        try
        {
            Render(1280,720,false);
            Render(768,768,true);
            Debug.Log($"LabEdge modes and gap rendered. Grid updates {game.PaintCount}.");
        }
        finally { edges.Release(); game.Release(); }
    }
}
