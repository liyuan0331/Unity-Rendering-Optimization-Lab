using System;
using System.IO;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using Object=UnityEngine.Object;

public static partial class RegionExperiment
{
    const string GroupMenu="Light Lab/12.5 - Detail and distance";
    const string GroupScene="Assets/12_5_Groups.unity",GroupFolder="Results/12.5";
    [MenuItem(GroupMenu,true)]static bool CanGroups()=>!EditorApplication.isPlayingOrWillChangePlaymode;
    [MenuItem(GroupMenu)]static void OpenGroups()
    {
        if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
        EditorSceneManager.OpenScene(GroupScene);
        EditorApplication.isPlaying=true;
    }
    static GroupStudy GroupSetup()
    {
        if(!Application.isBatchMode)throw new InvalidOperationException("Run in a batch editor.");
        Directory.CreateDirectory(GroupFolder);
        EditorSceneManager.OpenScene(GroupScene);
        var t=Object.FindObjectOfType<GroupStudy>();
        t.Initialize();
        return t;
    }
}
