using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object=UnityEngine.Object;
using CityView=CityShadows.View;

public static partial class RegionExperiment
{
    // Older versions could abort OnDisable and leave hidden city meshes
    // alive between play sessions. Quarantine only known temporary draws.
    [InitializeOnLoadMethod]
    static void WatchOldCityMeshes()
    {
        EditorApplication.playModeStateChanged-=OnCityPlayState;
        EditorApplication.playModeStateChanged+=OnCityPlayState;
        if(!Application.isBatchMode)EditorApplication.delayCall+=SilenceOldCities;
    }
    static void OnCityPlayState(PlayModeStateChange state)
    {
        if(state==PlayModeStateChange.ExitingEditMode || state==PlayModeStateChange.EnteredEditMode)
            SilenceOldCities();
    }
    static void SilenceOldCities()
    {
        var cities=Resources.FindObjectsOfTypeAll<CityShadows>();
        var tests=Resources.FindObjectsOfTypeAll<StressStudy>();
        // An editor script reload can also happen in the middle of Play Mode.
        if(EditorApplication.isPlaying && !Array.Exists(cities,c=>c && c.Field!=null) &&
           !Array.Exists(tests,t=>t && t.Surface))return;
        int n=0;
        foreach(var f in Resources.FindObjectsOfTypeAll<MeshFilter>())
        {
            if(!f || EditorUtility.IsPersistent(f))continue;
            var go=f.gameObject;
            if(go.hideFlags!=HideFlags.HideAndDontSave || go.transform.parent)continue;
            var mesh=f.sharedMesh;
            if(!mesh || mesh.hideFlags!=HideFlags.HideAndDontSave || EditorUtility.IsPersistent(mesh))continue;
            bool legacy=go.name=="10.1B geometry";
            if(!legacy && go.name!="11 | Receivers")continue;
            string prefix=legacy?"City":"11 City ";
            if(!((mesh.name==prefix+"100" && mesh.vertexCount==2004) ||
                 (mesh.name==prefix+"1000" && mesh.vertexCount==20004)))continue;
            if(!go.TryGetComponent<MeshRenderer>(out var renderer) || !renderer.enabled)continue;
            var m=renderer.sharedMaterial;
            if(!m || EditorUtility.IsPersistent(m) || m.hideFlags!=HideFlags.HideAndDontSave ||
                !m.shader || (m.shader.name!="Hidden/LightLab/StressSurface" && m.shader.name!="Standard"))continue;
            // Protect the live session, including manual editor renders.
            if(Array.Exists(cities,c=>c && c.Field?.mesh==mesh) ||
                Array.Exists(tests,t=>t && t.Surface==m))continue;
            renderer.enabled=false;
            n++;
        }
        if(n>0)Debug.Log($"Light Lab | Disabled {n} orphaned city renderers from earlier play sessions.");
    }

    const string CityScene="Assets/11_City.unity";
    const string CityMenu="Light Lab/11 - City shadows";
    [MenuItem(CityMenu,true)]
    static bool MayOpenCity()=>!EditorApplication.isPlayingOrWillChangePlaymode;
    [MenuItem(CityMenu)]
    static void OpenCity()
    {
        if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        EditorSceneManager.OpenScene(CityScene);
        EditorApplication.isPlaying=true;
    }
    public static void BuildCity()
    {
        if(!Application.isBatchMode || File.Exists(CityScene)) throw new InvalidOperationException("Needs a clean copy.");
        var scene=EditorSceneManager.OpenScene(NativeScene);
        var game=Object.FindObjectOfType<NativeLighting>();
        game.enabled=false;
        var cam=game.GetComponent<Camera>();
        cam.allowMSAA=false;
        cam.allowHDR=false;
        var so=new SerializedObject(game.gameObject.AddComponent<CityShadows>());
        void Bind(string name,Object value)
        {
            if(!value) throw new InvalidDataException(name);
            so.FindProperty(name).objectReferenceValue=value;
        }
        Bind("fixture",AssetDatabase.LoadAssetAtPath<Shader>("Assets/StressSurface.shader"));
        Bind("project",AssetDatabase.LoadAssetAtPath<Shader>("Assets/CityHeight.shader"));
        Bind("standard",Shader.Find("Standard"));
        Bind("network",AssetDatabase.LoadAssetAtPath<ComputeShader>("Assets/CityShadow.compute"));
        Bind("weights",AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Editor/CityModel.bytes"));
        so.ApplyModifiedPropertiesWithoutUndo();
        if(!EditorSceneManager.SaveScene(scene,CityScene)) throw new IOException(CityScene);
        Debug.Log("Lab11 scene saved.");
        CityViews();
    }

    static CityShadows CitySetup()
    {
        if(!Application.isBatchMode) throw new InvalidOperationException("Batch editor only.");
        Directory.CreateDirectory(CityOutput);
        EditorSceneManager.OpenScene(CityScene);
        var city=Object.FindObjectOfType<CityShadows>();
        city.Initialize();
        return city;
    }
    static Vector4 TeacherLayout(CityField f)
    {
        int w=f.nx>10 ? 4:8,h=f.nx>10 ? 6:12;
        int cols=384/w;
        return new Vector4(384,96+(((f.count+cols-1)/cols)*h+7)/8*8,w,h);
    }
    static RenderTexture TeacherTarget(CityField f)
    {
        var d=f.light.descriptor;
        var layout=TeacherLayout(f);
        d.width=(int)layout.x;d.height=(int)layout.y;
        return new RenderTexture(d){wrapMode=TextureWrapMode.Clamp};
    }
    static void CityTruth(CityShadows city,RenderTexture output)
    {
        var cs=Teacher11();
        int k=cs.FindKernel("Reference");
        var f=city.Field;
        f.Bind(cs,k,city.Panel,city.Power,false);
        cs.SetVector("Layout",TeacherLayout(f));
        cs.SetInts("Blocks",f.nx,f.nz);
        cs.SetTexture(k,"RefLight",output);
        cs.Dispatch(k,output.width/8,output.height/8,1);
    }
    public static void CityViews()
    {
        var city=CitySetup();
        var cam=city.Game.Eye;
        var rt=NativeTarget(cam,1430,1179,1);
        var copy=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false,true);
        void Draw(string name)
        {
            cam.Render();ReadEdge(rt,copy);
            File.WriteAllBytes($"{CityOutput}/{name}.png",copy.EncodeToPNG());
        }
        try
        {
            foreach(var mode in new[]{CityView.Legacy,CityView.Unity,CityView.Split,CityView.Coarse,CityView.Neural})
            {
                city.Display(mode);city.Paint(); Draw(mode.ToString());
            }
            for(int i=1;i<=3;i++)
            {
                city.Select(i);city.Paint();
                string prefix=i==1 ? "":i==2 ? "Dense":"Other";
                if(i!=1) Draw(prefix+"Neural");
                var f=city.Field;
                var truth=TeacherTarget(f);
                try
                {
                    if(!truth.Create()) throw new InvalidOperationException();
                    CityTruth(city,truth);city.BindTexture(truth,TeacherLayout(f));
                    Draw(prefix+"Reference");
                }
                finally {city.BindTexture(f.light);Object.DestroyImmediate(truth);}
                Debug.Log($"Lab11 {f.count} faces, {f.Draws} projections, {f.Updates} field updates.");
            }
            city.Select(0);city.Paint();Draw("Empty");
            city.Select(1);city.Paint();Draw("Return");
            if(city.Field.Draws!=1 || city.Field.Updates!=1) throw new InvalidOperationException("City cache lost.");
            Debug.Log("Lab11 shots complete.");
        }
        finally
        {
            cam.targetTexture=null;city.Release();Object.DestroyImmediate(rt);Object.DestroyImmediate(copy);
        }
    }
}
