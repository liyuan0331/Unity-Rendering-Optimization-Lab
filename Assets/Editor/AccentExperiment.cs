using System;
using System.IO;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using Object=UnityEngine.Object;

public static partial class RegionExperiment
{
    const string AccentMenu="Light Lab/12.6 - Stable window details";
    const string AccentScene="Assets/12_6_Accents.unity",AccentFolder="Results/12.6";
    [MenuItem(AccentMenu,true)]static bool CanAccents()=>!EditorApplication.isPlayingOrWillChangePlaymode;
    [MenuItem(AccentMenu)]static void OpenAccents()
    {
        if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
        EditorSceneManager.OpenScene(AccentScene);
        EditorApplication.isPlaying=true;
    }
    static AccentStudy AccentSetup()
    {
        if(!Application.isBatchMode)throw new InvalidOperationException("Run in a batch editor.");
        Directory.CreateDirectory(AccentFolder);
        EditorSceneManager.OpenScene(AccentScene);
        var t=Object.FindObjectOfType<AccentStudy>();
        t.Initialize();
        return t;
    }
}
