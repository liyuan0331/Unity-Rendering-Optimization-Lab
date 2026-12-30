using System;
using System.IO;
using System.IO.Compression;
using System.Text;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class WebExperiments
{
    const string Showcase = "Assets/13_Showcase.unity";
    const string Valley140 = "Assets/14_0_Valley.unity";
    const string Valley141 = "Assets/14_1_Valley.unity";
    const string Ridge143 = "Assets/14_3_Ridge.unity";

    [MenuItem("Light Lab/13 - Lanterns, lights and smoke")]
    static void PlayShowcase() => Play(Showcase);

    [MenuItem("Light Lab/14.0 - Forest valley")]
    static void PlayValley140() => Play(Valley140);

    [MenuItem("Light Lab/14.1 - Forest valley stress test")]
    static void PlayValley141() => Play(Valley141);

    [MenuItem("Light Lab/14.2 - 14.4 - Ridge visibility")]
    static void PlayRidge143() => Play(Ridge143);

    static bool Ready() =>
        !EditorApplication.isPlayingOrWillChangePlaymode &&
        (Application.isBatchMode || EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo());

    static void Play(string scene)
    {
        if (!Ready()) return;
        EditorSceneManager.OpenScene(scene);
        EditorApplication.isPlaying = true;
    }

    [MenuItem("Light Lab/WebGL/Build 13 - Showcase")]
    public static void BuildShowcase() { if (Ready()) Build(Showcase, "Showcase"); }

    [MenuItem("Light Lab/WebGL/Build 14.0 - Valley")]
    public static void BuildValley140() { if (Ready()) Build(Valley140, "Valley140"); }

    [MenuItem("Light Lab/WebGL/Build 14.1 - Valley")]
    public static void BuildValley141() { if (Ready()) Build(Valley141, "Valley141"); }

    [MenuItem("Light Lab/WebGL/Build 14.2 - 14.4 - Ridge")]
    public static void BuildRidge143() { if (Ready()) Build(Ridge143, "Ridge143"); }

    [MenuItem("Light Lab/WebGL/Build All")]
    public static void BuildAll()
    {
        if (!Ready()) return;
        if (Application.isBatchMode) Validate();
        Build(Showcase, "Showcase");
        Build(Valley140, "Valley140");
        Build(Valley141, "Valley141");
        Build(Ridge143, "Ridge143");
    }

    // Batch only. Opening every scene would interrupt an interactive editing session.
    public static void Validate()
    {
        if (!Application.isBatchMode) throw new InvalidOperationException("Run with -batchmode.");
        int count = 0;
        foreach (var id in AssetDatabase.FindAssets("t:Scene", new[] { "Assets" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(id);
            var scene = EditorSceneManager.OpenScene(path);
            int behaviours = 0;
            foreach (var root in scene.GetRootGameObjects())
            foreach (var script in root.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (!script) throw new BuildFailedException("Missing script in " + path);
                behaviours++;
                if (path != Showcase && path != Valley140 && path != Valley141 && path != Ridge143) continue;
                using (var serialized = new SerializedObject(script))
                {
                    var field = serialized.GetIterator();
                    while (field.NextVisible(true))
                    {
                        if (field.propertyType != SerializedPropertyType.ObjectReference) continue;
                        var asset = field.objectReferenceValue;
                        if (!asset) throw new BuildFailedException(path + " missing " + field.propertyPath);
                        if (field.name == "lampViews" && ((TextAsset)asset).bytes.Length != 768 * 576 * 4)
                            throw new BuildFailedException("Unexpected lantern atlas size");
                    }
                }
            }
            if ((path == Showcase || path == Valley140 || path == Valley141 || path == Ridge143) && behaviours == 0)
                throw new BuildFailedException("Missing scene controller in " + path);
            count++;
        }
        Debug.Log($"Light Lab checked {count} scenes.");
    }

    static void Build(string scene, string key)
    {
        if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.WebGL)
            throw new BuildFailedException("请先在 File > Build Settings 切换到 WebGL 并安装 WebGL Build Support。");
        if (PlayerSettings.WebGL.compressionFormat != WebGLCompressionFormat.Gzip ||
            PlayerSettings.WebGL.decompressionFallback || PlayerSettings.WebGL.dataCaching)
            throw new BuildFailedException("网页需要 Gzip 压缩，请关闭 Decompression Fallback 和 Data Caching。");

        string bundle = key == "Ridge143" ? "Ridge144" : key;
        string output = "Builds/" + bundle;
        string player = output + "/Player";
        Directory.CreateDirectory(output);
        var report = BuildPipeline.BuildPlayer(new[] { scene }, player, BuildTarget.WebGL, BuildOptions.None);
        if (report.summary.result != BuildResult.Succeeded)
            throw new BuildFailedException(key + " build " + report.summary.result);
        foreach (var name in new[] { "index.html", "style.css", "release.js", "app.js" })
            File.Copy("Web/" + key + "/" + name, player + "/" + name, true);
        Pack(player, output, bundle);
        Debug.Log($"Light Lab built {bundle} in {report.summary.totalTime} at {output}/index.html");
    }

    [Serializable]
    sealed class Payload
    {
        public string framework, wasm, data;
        public long bytes;
    }

    static void Pack(string player, string output, string key)
    {
        string prefix = player + "/Build/Player.";
        string loader = File.ReadAllText(prefix + "loader.js");
        var payload = new Payload { bytes = Encoding.UTF8.GetByteCount(loader) };
        string Read(string name)
        {
            byte[] data = File.ReadAllBytes(prefix + name + ".gz");
            payload.bytes += data.Length;
            return Convert.ToBase64String(data);
        }
        payload.framework = Read("framework.js");
        payload.wasm = Read("wasm");
        payload.data = Read("data");
        File.WriteAllText(player + "/size.json", "{\"bytes\":" + payload.bytes + "}");

        string html = File.ReadAllText(player + "/index.html");
        void Embed(string marker, string contents)
        {
            if (!html.Contains(marker)) throw new BuildFailedException("Missing HTML tag " + marker);
            html = html.Replace(marker, contents);
        }
        string Text(string name) => File.ReadAllText(player + "/" + name);
        Embed("<link rel=\"stylesheet\" href=\"style.css\">", "<style>" + Text("style.css") + "</style>");
        Embed("<script src=\"release.js\"></script>", "<script>" + Text("release.js") + "</script>");
        Embed("<script src=\"app.js\"></script>", "<script>window.pack13=" + JsonUtility.ToJson(payload) +
            "</script>\n<script id=\"loaderSource\" type=\"text/plain\">" + loader + "</script>\n<script>" + Text("app.js") + "</script>");
        var bytes = Encoding.UTF8.GetBytes(html);
        File.WriteAllBytes(output + "/index.html", bytes);
        using (var zip = new ZipArchive(File.Create(output + "/LightLab-" + key + ".zip"), ZipArchiveMode.Create))
        using (var stream = zip.CreateEntry("index.html", System.IO.Compression.CompressionLevel.Optimal).Open())
            stream.Write(bytes, 0, bytes.Length);
    }
}
