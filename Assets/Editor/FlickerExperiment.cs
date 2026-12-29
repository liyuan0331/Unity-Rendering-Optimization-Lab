using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object=UnityEngine.Object;

public static partial class RegionExperiment
{
    const string ProbeMenu="Light Lab/12.1 - Flicker probe", ProbeScene="Assets/12_1_Flicker.unity";
    const string ProbeFolder="Results/12.1";
    [MenuItem(ProbeMenu,true)]
    static bool CanOpenProbe()=>!EditorApplication.isPlayingOrWillChangePlaymode;
    [MenuItem(ProbeMenu)]
    static void OpenProbe()
    {
        if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
        EditorSceneManager.OpenScene(ProbeScene);EditorApplication.isPlaying=true;
    }
    static FlickerStudy ProbeSetup(int order=128,int samples=8)
    {
        if(!Application.isBatchMode)throw new InvalidOperationException("Batch editor only.");
        Directory.CreateDirectory(ProbeFolder);
        EditorSceneManager.OpenScene(ProbeScene);
        var t=Object.FindObjectOfType<FlickerStudy>();
        t.Initialize(order,samples);return t;
    }
}
