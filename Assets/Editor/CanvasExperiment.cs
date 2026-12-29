using System;
using System.IO;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using Object=UnityEngine.Object;

public static partial class RegionExperiment
{
    const string CanvasMenu="Light Lab/12.0 - Canvas edges",CanvasScene="Assets/12_Canvas.unity";
    const string CanvasOut="Results/12.0";
    static readonly string[] CanvasNames={"Taxi","Sphere","Facades","Skyline"};
    [MenuItem(CanvasMenu,true)]
    static bool CanCanvas()=>!EditorApplication.isPlayingOrWillChangePlaymode;
    [MenuItem(CanvasMenu)]
    static void OpenCanvas()
    {
        if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
        EditorSceneManager.OpenScene(CanvasScene);
        EditorApplication.isPlaying=true;
    }
    static CanvasStudy CanvasSetup()
    {
        if(!Application.isBatchMode)throw new InvalidOperationException("Run in a batch editor.");
        Directory.CreateDirectory(CanvasOut);
        EditorSceneManager.OpenScene(CanvasScene);
        var study=Object.FindObjectOfType<CanvasStudy>();
        study.Initialize();return study;
    }
}
