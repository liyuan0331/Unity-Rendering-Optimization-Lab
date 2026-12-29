using System;
using System.IO;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using Object=UnityEngine.Object;

public static partial class RegionExperiment
{
    const string SteadyMenu="Light Lab/12.2 - Single frame stability";
    const string SteadyScene="Assets/12_2_Steady.unity",SteadyFolder="Results/12.2";
    [MenuItem(SteadyMenu,true)]
    static bool CanSteady()=>!EditorApplication.isPlayingOrWillChangePlaymode;
    [MenuItem(SteadyMenu)]
    static void OpenSteady()
    {
        if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
        EditorSceneManager.OpenScene(SteadyScene);
        EditorApplication.isPlaying=true;
    }
    static SteadyStudy SteadySetup()
    {
        if(!Application.isBatchMode)throw new InvalidOperationException("Run in a batch editor.");
        Directory.CreateDirectory(SteadyFolder);
        EditorSceneManager.OpenScene(SteadyScene);
        var t=Object.FindObjectOfType<SteadyStudy>();
        t.Initialize();
        return t;
    }
}
