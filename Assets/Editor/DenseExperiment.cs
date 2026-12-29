using System;
using System.IO;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using Object=UnityEngine.Object;

public static partial class RegionExperiment
{
    const string DenseMenu="Light Lab/12.4 - Dense detail",DenseScene="Assets/12_4_Dense.unity",DenseFolder="Results/12.4";
    [MenuItem(DenseMenu,true)]static bool CanDense()=>!EditorApplication.isPlayingOrWillChangePlaymode;
    [MenuItem(DenseMenu)]static void OpenDense()
    {
        if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
        EditorSceneManager.OpenScene(DenseScene);
        EditorApplication.isPlaying=true;
    }
    static DenseStudy DenseSetup()
    {
        if(!Application.isBatchMode)throw new InvalidOperationException("Run in a batch editor.");
        Directory.CreateDirectory(DenseFolder);
        EditorSceneManager.OpenScene(DenseScene);
        var t=Object.FindObjectOfType<DenseStudy>();
        t.Initialize();
        return t;
    }
    static void DenseShot(DenseStudy t,int i)=>t.Select(i<5?i:i-2,i>=5);
}
