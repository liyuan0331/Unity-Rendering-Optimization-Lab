using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

public static class BoxExperiment
{
    const string Scene = "Assets/01_CornellBox.unity";
    const int Samples = 4096;

    static Material Paint(string name, Color color)
    {
        var m = new Material(Shader.Find("Unlit/Color")) { color = color, name = name };
        AssetDatabase.CreateAsset(m, "Assets/" + name + ".mat");
        return m;
    }

    static Renderer Solid(string name, Material paint, Vector3 position, Vector3 size,
        float yaw = 0, PrimitiveType shape = PrimitiveType.Cube)
    {
        var go = GameObject.CreatePrimitive(shape);
        go.name = name;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.transform.position = position;
        go.transform.localScale = size;
        go.transform.rotation = Quaternion.Euler(0,yaw,0);
        var r = go.GetComponent<Renderer>();
        r.sharedMaterial = paint;
        return r;
    }

    // One-time initialization for a new project. Never replace a saved scene.
    static void BuildBox()
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var white = Paint("Chalk", new Color(.86f,.86f,.86f));
        var red = Paint("Carmine", new Color(.83f,.22f,.17f));
        var green = Paint("Jade", new Color(.22f,.72f,.42f));
        var camera = new GameObject("Study Camera", typeof(Camera)).GetComponent<Camera>();
        camera.tag = "MainCamera";
        camera.transform.position = new Vector3(0,1,-3.48f);
        camera.fieldOfView = 46.5f;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = Color.black;
        camera.allowHDR = false;
        camera.allowMSAA = false;
        var study = camera.gameObject.AddComponent<BoxStudy>();
        study.shader = AssetDatabase.LoadAssetAtPath<ComputeShader>("Assets/BoxLight.compute");
        study.surfaces = new []
        {
            Solid("Floor", white, new Vector3(0,-.005f,0), new Vector3(2,.01f,2)),
            Solid("Ceiling", white, new Vector3(0,2.005f,0), new Vector3(2,.01f,2)),
            Solid("Back", white, new Vector3(0,1,1.005f), new Vector3(2,2,.01f)),
            Solid("Left", red, new Vector3(-1.005f,1,0), new Vector3(.01f,2,2)),
            Solid("Right", green, new Vector3(1.005f,1,0), new Vector3(.01f,2,2)),
            Solid("Block", white, new Vector3(-.40f,.60f,.23f), new Vector3(.62f,1.2f,.62f), -20),
            Solid("Ball", white, new Vector3(.42f,.395f,-.27f), Vector3.one*.79f, 0, PrimitiveType.Sphere)
        };
        study.lamp = Solid("Ceiling emitter", Paint("Emitter", Color.white),
            new Vector3(0,1.999f,-.02f), new Vector3(.82f,.001f,.66f)).transform;
        if (!EditorSceneManager.SaveScene(scene, Scene)) throw new IOException("Cannot save " + Scene);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(Scene, true) };
        AssetDatabase.SaveAssets();
    }

    public static void Run()
    {
        if (!Application.isBatchMode) throw new InvalidOperationException("Run initialization in batch mode only.");
        if (!File.Exists(Scene)) BuildBox();
        else EditorSceneManager.OpenScene(Scene);
        Export();
    }

    [MenuItem("Light Lab/Export comparison")]
    static void Export()
    {
        var study = Object.FindObjectOfType<BoxStudy>();
        if (!study || !study.shader || !SystemInfo.supportsComputeShaders ||
            !study.shader.HasKernel("Trace") || !study.shader.HasKernel("Display"))
            throw new InvalidOperationException("Open the study scene and check compute shader support and compilation.");
        var prior = RenderTexture.active;
        Texture2D pair = null;
        try
        {
            // In the editor, restart so exports also reflect edits made in Scene view.
            study.Restart();
            var a = study.Render(BoxStudy.View.Direct, Samples, Samples);
            int n = a.width;
            pair = new Texture2D(n*2,n,TextureFormat.RGB24,false);
            RenderTexture.active = a;
            pair.ReadPixels(new Rect(0,0,n,n),0,0,false);
            RenderTexture.active = prior;
            RenderTexture.active = study.Render(BoxStudy.View.WithBounces, Samples, 0);
            pair.ReadPixels(new Rect(0,0,n,n),n,0,false);
            RenderTexture.active = prior;
            pair.Apply();
            if (Application.isBatchMode) CheckViews(study,pair);
            Directory.CreateDirectory("Results");
            string path = "Results/01_Direct_vs_Bounce.png";
            File.WriteAllBytes(path, pair.EncodeToPNG());
            Debug.Log($"Light Lab: {Path.GetFullPath(path)}, {n}x{n} per view, {Samples} samples per pixel.");
        }
        finally
        {
            RenderTexture.active = prior;
            if (pair) Object.DestroyImmediate(pair);
        }
    }

    // Test the Camera -> OnRenderImage path independently of the export readback.
    static void CheckViews(BoxStudy study, Texture2D pair)
    {
        int n = pair.height;
        var cam = study.GetComponent<Camera>();
        var oldTarget = cam.targetTexture;
        var oldMode = study.view;
        var oldActive = RenderTexture.active;
        var target = RenderTexture.GetTemporary(n,n,24,RenderTextureFormat.ARGB32);
        var frame = new Texture2D(n,n,TextureFormat.RGB24,false);
        try
        {
            cam.targetTexture = target;
            foreach (BoxStudy.View mode in Enum.GetValues(typeof(BoxStudy.View)))
            {
                study.view = mode;
                cam.Render();
                RenderTexture.active = target;
                frame.ReadPixels(new Rect(0,0,n,n),0,0,false);
                RenderTexture.active = oldActive;
                float maxError = 0;
                for (int y=8; y<n; y+=16)
                for (int x=8; x<n; x+=16)
                {
                    bool right = mode == BoxStudy.View.WithBounces || (mode == BoxStudy.View.Split && x>=n/2);
                    var diff = frame.GetPixel(x,y) - pair.GetPixel(right ? n+x : x,y);
                    maxError = Mathf.Max(maxError,Mathf.Abs(diff.r),Mathf.Abs(diff.g),Mathf.Abs(diff.b));
                }
                Debug.Log($"Light Lab check {mode}, max channel error {maxError}");
                if (maxError > 2f/255) throw new Exception($"Camera output differs in {mode}");
            }
        }
        finally
        {
            cam.targetTexture = oldTarget;
            study.view = oldMode;
            RenderTexture.active = oldActive;
            RenderTexture.ReleaseTemporary(target);
            Object.DestroyImmediate(frame);
        }
    }
}
