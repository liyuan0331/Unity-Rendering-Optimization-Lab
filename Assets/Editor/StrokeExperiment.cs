using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object=UnityEngine.Object;

public static partial class RegionExperiment
{
    const string StrokeMenu="Light Lab/12.3 - Continuous strokes";
    const string StrokeScene="Assets/12_3_Stroke.unity",StrokeFolder="Results/12.3";
    [MenuItem(StrokeMenu,true)] static bool CanStroke()=>!EditorApplication.isPlayingOrWillChangePlaymode;
    [MenuItem(StrokeMenu)] static void OpenStroke()
    {
        if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
        EditorSceneManager.OpenScene(StrokeScene);
        EditorApplication.isPlaying=true;
    }
    static StrokeStudy StrokeSetup()
    {
        if(!Application.isBatchMode)throw new InvalidOperationException("Run in a batch editor.");
        Directory.CreateDirectory(StrokeFolder);
        EditorSceneManager.OpenScene(StrokeScene);
        var t=Object.FindObjectOfType<StrokeStudy>();
        t.Initialize();
        return t;
    }
}
