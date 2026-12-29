using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEditor;
using UnityEngine;

// Inspect the saved images without rerunning the path tracer or changing Play mode.
public sealed class RegionViewer : EditorWindow
{
    static readonly string[] Labels = Array.ConvertAll(RegionExperiment.Counts,n => n.ToString());
    static readonly string[] Methods03 = { "uniform128","fit128","local128","adaptive128","repeat128","uniform512","fit512","reference" };
    static readonly string[] Names03 = { "原均分 128","固定拟合 128","面内移动 128","自适应 128","独立复测 128","原均分 512","固定拟合 512","路径追踪参考" };
    static readonly string[] Methods04 = { "fit128","geometry128","combined128","adaptive128","fit512","reference" };
    static readonly string[] Names04 = { "固定 128","仅几何 128","几何＋材质＋直射光 128","间接光引导 128","固定 512","路径追踪参考" };
    static readonly string[] Methods05 = { "direct","sparse128","neural","reference","fit128","indirectAI","indirectRef" };
    static readonly string[] Names05 = { "仅直接光","AI 仅查 128 点","AI 逐像素","路径追踪参考","AI 逐像素后拟合 128 点","仅反弹光 · AI","仅反弹光 · 参考" };
    static readonly string[] Methods06 = { "sparse128","constant128","region128","reference","neural","fit128","indirectRegion","indirectRef" };
    static readonly string[] Names06 = { "05 · 单点插值 128","06 · 关闭渐变 128","06 · 区域预测 128","路径追踪参考","05 · 逐像素","05 · 逐像素后拟合 128 点","仅反弹光 · 区域预测","仅反弹光 · 参考" };
    string[] Methods => regional ? Methods06 : neural ? Methods05 : placement ? Methods04 : Methods03;
    string[] Names => regional ? Names06 : neural ? Names05 : placement ? Names04 : Names03;
    string Folder => neural ? (regional ? RegionExperiment.RegionalOutput : RegionExperiment.NeuralOutput) + (variant ? "/Variant" : "") :
        placement ? RegionExperiment.PlacementOutput :
        adaptive ? RegionExperiment.AdaptiveOutput : RegionExperiment.Output;
    readonly List<Vector2> leftSites = new List<Vector2>(), rightSites = new List<Vector2>();
    bool adaptive, placement, neural, regional, variant, showSites;
    int rightIndex;
    Texture2D reference, current;
    int index = 2;
    float cut = .65f;

    [MenuItem("Light Lab/02 - Compare regions")]
    static void Open() => ShowExperiment(2);

    [MenuItem("Light Lab/03 - Compare adaptive regions")]
    static void OpenAdaptive() => ShowExperiment(3);

    [MenuItem("Light Lab/04 - Compare placement")]
    static void OpenPlacement() => ShowExperiment(4);

    [MenuItem("Light Lab/05 - Compare neural light")]
    static void OpenNeural() => ShowExperiment(5);

    [MenuItem("Light Lab/06 - Compare regional lighting")]
    static void OpenRegional() => ShowExperiment(6);

    static void ShowExperiment(int experiment)
    {
        var window = GetWindow<RegionViewer>();
        window.titleContent = new GUIContent($"Light Lab {experiment:00}");
        window.adaptive = experiment>=3;
        window.placement = experiment==4;
        window.neural = experiment>=5;
        window.regional = experiment==6;
        window.variant = false;
        window.index = window.regional || window.placement ? 0 : window.neural ? 2 : window.adaptive ? 1 : 2;
        window.rightIndex = window.regional || window.placement ? 2 : 3;
        window.cut = .65f;
        window.minSize = new Vector2(380,440);
        window.Reload();
    }

    Texture2D Read(string name)
    {
        var path = $"{Folder}/{name}.png";
        if (!File.Exists(path)) return null;
        var tex = new Texture2D(2,2,TextureFormat.RGB24,false) { hideFlags = HideFlags.HideAndDontSave };
        if (tex.LoadImage(File.ReadAllBytes(path), true)) return tex;
        DestroyImmediate(tex);
        return null;
    }

    void OnDisable() => ReleaseImages();

    void ReleaseImages()
    {
        if (current) DestroyImmediate(current);
        if (reference) DestroyImmediate(reference);
    }

    void Reload()
    {
        ReleaseImages();
        reference = Read(adaptive ? Methods[rightIndex] : "reference");
        current = Read(adaptive ? Methods[index] : Labels[index]);
        leftSites.Clear();
        rightSites.Clear();
        string path = $"{Folder}/sites.csv";
        if (adaptive && File.Exists(path))
        {
            foreach (var line in File.ReadLines(path))
            {
                var cells=line.Split(',');
                if (cells[0]!=Methods[index] && cells[0]!=Methods[rightIndex]) continue;
                var p=new Vector2(float.Parse(cells[2],CultureInfo.InvariantCulture),float.Parse(cells[3],CultureInfo.InvariantCulture));
                if (cells[0]==Methods[index]) leftSites.Add(p);
                if (cells[0]==Methods[rightIndex]) rightSites.Add(p);
            }
        }
        Repaint();
    }

    void OnEnable() => Reload();

    void Controls02()
    {
        int next = GUILayout.Toolbar(index,Labels,GUILayout.Height(26));
        if (next != index)
        {
            index = next;
            if (current) DestroyImmediate(current);
            current = Read(Labels[index]);
        }
        GUILayout.BeginHorizontal();
        GUILayout.Label($"左侧  ·  {Labels[index]} 区域");
        GUILayout.FlexibleSpace();
        if (GUILayout.Button("重新读取")) Reload();
        GUILayout.FlexibleSpace();
        GUILayout.Label("右侧  ·  路径追踪");
        GUILayout.EndHorizontal();
    }

    void PlacementControls()
    {
        GUILayout.BeginHorizontal();
        EditorGUI.BeginChangeCheck();
        index=EditorGUILayout.Popup(index,Names);
        rightIndex=EditorGUILayout.Popup(rightIndex,Names);
        if (EditorGUI.EndChangeCheck()) Reload();
        GUILayout.EndHorizontal();
        GUILayout.BeginHorizontal();
        showSites=GUILayout.Toggle(showSites,"显示区域中心");
        if (neural)
        {
            EditorGUI.BeginChangeCheck();
            variant=GUILayout.Toggle(variant,"蓝橙房间");
            if (EditorGUI.EndChangeCheck()) Reload();
        }
        GUILayout.FlexibleSpace();
        if (GUILayout.Button("重新读取")) Reload();
        GUILayout.EndHorizontal();
    }

    void MarkSites(Rect rect, List<Vector2> sites, bool left)
    {
        foreach (var p in sites)
        {
            float u=(p.x+.5f)/current.width;
            if ((u<cut)!=left) continue;
            Vector2 point=rect.position+new Vector2(rect.width*u,rect.height*(p.y+.5f)/current.height);
            EditorGUI.DrawRect(new Rect(point.x-3,point.y-3,6,6),Color.black);
            EditorGUI.DrawRect(new Rect(point.x-2,point.y-2,4,4),Color.yellow);
        }
    }

    void OnGUI()
    {
        GUILayout.Space(6);
        if (adaptive) PlacementControls();
        else Controls02();
        cut = GUILayout.HorizontalSlider(cut,0,1);
        if (!current || !reference)
        {
            EditorGUILayout.HelpBox(neural ? (variant ? "未找到蓝橙房间的结果，请参考 README 的批量导出说明。" :
                regional ? "请先运行 Light Lab > 06 - Export regional lighting。" :
                "请先运行 Light Lab > 05 - Export neural comparison。") :
                placement ? "请先运行 Light Lab > 04 - Export placement comparison。" :
                adaptive ? "请先运行 Light Lab > 03 - Export adaptive comparison。" :
                "请先在 Light Lab 菜单中选择 02 - Export region comparison。",MessageType.Info);
            return;
        }
        float side = Mathf.Min(position.width,position.height-88);
        var rect = new Rect((position.width-side)/2,82,side,side);
        var e = Event.current;
        if (rect.Contains(e.mousePosition) && e.button == 0 &&
            (e.type == EventType.MouseDown || e.type == EventType.MouseDrag))
        {
            cut = (e.mousePosition.x - rect.x)/side;
            e.Use();
            Repaint();
        }
        GUI.DrawTexture(rect,reference);
        if (cut > 0) GUI.DrawTextureWithTexCoords(new Rect(rect.x,rect.y,side*cut,side),current,new Rect(0,0,cut,1));
        if (adaptive && showSites && e.type==EventType.Repaint)
        {
            MarkSites(rect,leftSites,true);
            MarkSites(rect,rightSites,false);
        }
        if (cut > 0 && cut < 1)
            EditorGUI.DrawRect(new Rect(rect.x+cut*side-1,rect.y,2,side),Color.white);
    }
}
