using UnityEditor;
using UnityEngine;

// Editor-only preview. All animation is sent as shader constants.
public sealed class LiveViewer : EditorWindow
{
    static readonly string[] Labels={"128","192","256","384"};
    static readonly int[] Grids={128,192,256,384};
    static readonly string[] FieldLabels={"64","80","96","128"};
    static readonly int[] Fields={64,80,96,128};
    bool field;
    int grid=System.Array.IndexOf(Grids,LiveLighting.DefaultGrid);
    LiveLighting live;
    BoxStudy source;
    bool paused, direct;
    float phase;
    double lastUpdate;

    [MenuItem("Light Lab/07 - Live lighting")]
    static void Open() => ShowMode(false);

    [MenuItem("Light Lab/08 - Surface lighting")]
    static void OpenSurface() => ShowMode(true);

    static void ShowMode(bool surface)
    {
        var window=GetWindow<LiveViewer>();
        window.SetMode(surface);
        window.minSize=new Vector2(480,530);
        window.Show();
    }

    void SetMode(bool surface)
    {
        field=surface;
        grid=field ? System.Array.IndexOf(Fields,LiveLighting.FieldSize) : System.Array.IndexOf(Grids,LiveLighting.DefaultGrid);
        titleContent=new GUIContent(field ? "Light Lab 08":"Light Lab 07");
        Repaint();
    }

    void OnEnable()
    {
        lastUpdate=EditorApplication.timeSinceStartup;
        EditorApplication.update+=Tick;
    }

    void Tick()
    {
        if (paused) return;
        double now=EditorApplication.timeSinceStartup;
        if (now-lastUpdate<1.0/60) return;
        phase=Mathf.Repeat(phase+(float)(now-lastUpdate)/LiveLighting.Period,1);
        lastUpdate=now;
        Repaint();
    }

    void OnDisable()
    {
        EditorApplication.update-=Tick;
        live?.Dispose();
        live=null;
    }

    void OnGUI()
    {
        GUILayout.BeginHorizontal(EditorStyles.toolbar);
        if (GUILayout.Button(paused ? "播放" : "暂停",EditorStyles.toolbarButton,GUILayout.Width(54)))
        {
            paused=!paused;
            lastUpdate=EditorApplication.timeSinceStartup;
        }
        direct=GUILayout.Toggle(direct,"仅直接光",EditorStyles.toolbarButton,GUILayout.Width(90));
        if (GUILayout.Button("窄缝",EditorStyles.toolbarButton,GUILayout.Width(50)))
        {
            phase=147.75f/360;
            paused=true;
        }
        GUILayout.FlexibleSpace();
        if (GUILayout.Button(field ? "切到 07":"切到 08",EditorStyles.toolbarButton,GUILayout.Width(70))) SetMode(!field);
        grid=GUILayout.Toolbar(grid,field ? FieldLabels:Labels,EditorStyles.toolbarButton,GUILayout.Width(174));
        GUILayout.EndHorizontal();
        EditorGUI.BeginChangeCheck();
        phase=GUILayout.HorizontalSlider(phase,0,1);
        if (EditorGUI.EndChangeCheck()) paused=true;
        if (!source)
        {
            live?.Dispose();
            live=null;
            source=Object.FindObjectOfType<BoxStudy>();
        }
        if (!source || source.gameObject.scene.path!="Assets/01_CornellBox.unity" || !SystemInfo.supportsComputeShaders)
        {
            EditorGUILayout.HelpBox("请打开 01_CornellBox 场景，并使用支持 Compute Shader 的显卡。",MessageType.Info);
            return;
        }
        if (Event.current.type!=EventType.Repaint) return;
        int side=field ? Fields[grid]:Grids[grid];
        if (live==null || live.field!=field || live.side!=side || !live.frame.IsCreated())
        {
            live?.Dispose();
            live=null;
            live=new LiveLighting(source,side,surface:field);
        }
        live.Render(phase,direct ? LiveLighting.Pass.Direct : LiveLighting.Pass.Full);
        float size=Mathf.Min(position.width,position.height-46);
        GUI.DrawTexture(new Rect((position.width-size)*.5f,43,size,size),live.frame);
    }
}
