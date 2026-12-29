using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object=UnityEngine.Object;

public static partial class RegionExperiment
{
    const string JumpScene="Assets/11_2_Jump.unity";
    const string JumpFolder="Results/11.2";
    const string JumpMenu="Light Lab/11.2 - Instant shadows";
    [MenuItem(JumpMenu,true)]
    static bool MayOpenJump()=>!EditorApplication.isPlayingOrWillChangePlaymode;
    [MenuItem(JumpMenu)]
    static void OpenJump()
    {
        if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
        EditorSceneManager.OpenScene(JumpScene);
        EditorApplication.isPlaying=true;
    }
    static CityShadows JumpSetup()
    {
        if(!Application.isBatchMode)throw new InvalidOperationException("Batch editor only.");
        Directory.CreateDirectory(JumpFolder);
        EditorSceneManager.OpenScene(JumpScene);
        var city=Object.FindObjectOfType<CityShadows>();
        city.Initialize();
        if(city.Sky==null)throw new InvalidOperationException("11.2 shader missing.");
        return city;
    }
}
