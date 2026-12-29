using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object=UnityEngine.Object;

public static partial class RegionExperiment
{
    const string TrafficScene="Assets/11_3_Traffic.unity";
    const string TrafficFolder="Results/11.3";
    const string TrafficMenu="Light Lab/11.3 - Moving car";
    [MenuItem(TrafficMenu,true)]
    static bool MayOpenTraffic()=>!EditorApplication.isPlayingOrWillChangePlaymode;
    [MenuItem(TrafficMenu)]
    static void OpenTraffic()
    {
        if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
        EditorSceneManager.OpenScene(TrafficScene);
        EditorApplication.isPlaying=true;
    }
    static TrafficStudy TrafficSetup()
    {
        if(!Application.isBatchMode)throw new InvalidOperationException("Batch editor only.");
        Directory.CreateDirectory(TrafficFolder);
        EditorSceneManager.OpenScene(TrafficScene);
        var t=Object.FindObjectOfType<TrafficStudy>();
        t.Initialize();
        return t;
    }
    public static void TrafficViews()
    {
        var t=TrafficSetup();var cam=t.Eye;
        var rt=NativeTarget(cam,1440,900,1);
        var copy=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false,true);
        void Draw(string name,int index,float p,float l,TrafficStudy.Lens lens,bool mark=false,bool off=false)
        {
            t.Select(index);
            t.RenderState(p,l,lens,off?TrafficStudy.Pass.Off:TrafficStudy.Pass.Local,true,mark,true);
            cam.Render();ReadEdge(rt,copy);
            File.WriteAllBytes($"{TrafficFolder}/{name}.png",copy.EncodeToPNG());
        }
        try
        {
            Draw("Off",0,0,TrafficStudy.LampStart,TrafficStudy.Lens.Follow,false,true);
            Draw("Cab",0,0,TrafficStudy.LampStart,TrafficStudy.Lens.Follow);
            Draw("Area",0,0,TrafficStudy.LampStart,TrafficStudy.Lens.Follow,true);
            Draw("Street",0,.055f,.16f,TrafficStudy.Lens.Street);
            Draw("Dense",1,0,.135f,TrafficStudy.Lens.Follow);
            Draw("DenseCity",1,0,.135f,TrafficStudy.Lens.City);
            Draw("Other",2,.56f,.62f,TrafficStudy.Lens.Follow);
        }
        finally{cam.targetTexture=null;t.Release();Object.DestroyImmediate(rt);Object.DestroyImmediate(copy);}
    }
}
