using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object=UnityEngine.Object;

public static partial class RegionExperiment
{
    const string BlendScene="Assets/11_1_Continuous.unity";
    const string BlendFolder="Results/11.1";
    const string BlendMenu="Light Lab/11.1 - Continuous shadows";
    [MenuItem(BlendMenu,true)]
    static bool MayOpenBlend()=>!EditorApplication.isPlayingOrWillChangePlaymode;
    [MenuItem(BlendMenu)]
    static void OpenBlend()
    {
        if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
        EditorSceneManager.OpenScene(BlendScene);
        EditorApplication.isPlaying=true;
    }
    static CityShadows BlendSetup()
    {
        if(!Application.isBatchMode)throw new InvalidOperationException("Batch editor only.");
        Directory.CreateDirectory(BlendFolder);
        EditorSceneManager.OpenScene(BlendScene);
        var city=Object.FindObjectOfType<CityShadows>();
        city.Initialize();
        if(city.Smooth==null)throw new InvalidOperationException("11.1 shader missing.");
        return city;
    }
}
