using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// 09. The window owns the camera, so the scene and other previews stay intact.
public sealed class WalkViewer : EditorWindow
{
    readonly HashSet<KeyCode> held=new HashSet<KeyCode>();
    WalkCamera eye=WalkCamera.Home;
    BoxStudy source;
    LiveLighting live;
    bool tour=true,animate,force,dragging;
    float route,phase;
    double last;
    int mouseControl;

    [MenuItem("Light Lab/09 - Camera walk")]
    static void Open()
    {
        var window=GetWindow<WalkViewer>();
        window.titleContent=new GUIContent("Light Lab 09");
        window.minSize=new Vector2(525,420);
        window.Show();
    }
    void OnEnable()
    {
        last=EditorApplication.timeSinceStartup;
        EditorApplication.update+=Tick;
        EditorApplication.projectChanged+=Reload;
    }
    void OnDisable()
    {
        EditorApplication.update-=Tick;
        EditorApplication.projectChanged-=Reload;
        OnLostFocus();
        Release();
    }
    void OnLostFocus()
    {
        held.Clear();
        if (dragging) EndDrag();
    }
    void EndDrag()
    {
        if (GUIUtility.hotControl==mouseControl) GUIUtility.hotControl=0;
        EditorGUIUtility.SetWantsMouseJumping(0);
        dragging=false;
    }
    void Release()
    {
        live?.Dispose();
        live=null;
    }
    void Reload()
    {
        Release();
        Repaint();
    }
    void StopTour()
    {
        tour=false;
    }
    void ResetView()
    {
        held.Clear();
        tour=animate=force=false;
        phase=route=0;
        eye=WalkCamera.Home;
    }
    int Axis(KeyCode positive,KeyCode negative)
        => (held.Contains(positive) ? 1:0)-(held.Contains(negative) ? 1:0);

    void Tick()
    {
        double now=EditorApplication.timeSinceStartup;
        if (now-last<1.0/60) return;
        float dt=Mathf.Min(.06f,(float)(now-last));
        last=now;
        if (!source || (!tour && !animate && held.Count==0)) return;
        if (animate) phase=Mathf.Repeat(phase+dt/LiveLighting.Period,1);
        if (tour)
        {
            route=Mathf.Repeat(route+dt/WalkCamera.Seconds,1);
            eye=WalkCamera.Tour(route);
        }
        else
        {
            var motion=eye.rotation*new Vector3(Axis(KeyCode.D,KeyCode.A),0,Axis(KeyCode.W,KeyCode.S))
                +Vector3.up*Axis(KeyCode.E,KeyCode.Q);
            float speed=held.Contains(KeyCode.LeftShift) || held.Contains(KeyCode.RightShift) ? 2f:.78f;
            eye.Move(motion.normalized*(speed*dt),source,phase);
        }
        Repaint();
    }
    void InputInView(Rect area)
    {
        var ev=Event.current;
        int id=GUIUtility.GetControlID(FocusType.Passive);
        if (ev.type==EventType.KeyDown || ev.type==EventType.KeyUp)
        {
            bool down=ev.type==EventType.KeyDown;
            if (down && (ev.control || ev.command || ev.alt)) return;
            switch (ev.keyCode)
            {
                case KeyCode.A: case KeyCode.D: case KeyCode.W: case KeyCode.S:
                case KeyCode.Q: case KeyCode.E:
                    if (down) { StopTour(); held.Add(ev.keyCode); }
                    else held.Remove(ev.keyCode);
                    break;
                case KeyCode.LeftShift: case KeyCode.RightShift:
                    if (down) held.Add(ev.keyCode); else held.Remove(ev.keyCode);
                    break;
                case KeyCode.R: if (down) ResetView(); break;
                case KeyCode.Space:
                    if (down && held.Add(ev.keyCode)) tour=!tour;
                    if (!down) held.Remove(ev.keyCode);
                    break;
                default: return;
            }
        }
        else if (ev.type==EventType.MouseDown && ev.button<=1 && area.Contains(ev.mousePosition))
        {
            StopTour();
            Focus();
            mouseControl=GUIUtility.hotControl=id;
            dragging=true;
            EditorGUIUtility.SetWantsMouseJumping(1);
        }
        else if (dragging && ev.type==EventType.MouseDrag)
            eye.Turn(ev.delta*.18f);
        else if (dragging && ev.rawType==EventType.MouseUp) EndDrag();
        else if (ev.type==EventType.ScrollWheel && area.Contains(ev.mousePosition))
        {
            StopTour();
            eye.Move(eye.rotation*Vector3.forward*Mathf.Clamp(-ev.delta.y*.045f,-.35f,.35f),source,phase);
        }
        else return;
        ev.Use();
        Repaint();
    }

    void OnGUI()
    {
        if (!source)
        {
            Release();
            source=Object.FindObjectOfType<BoxStudy>();
        }
        if (!source || source.gameObject.scene.path!="Assets/01_CornellBox.unity" || !SystemInfo.supportsComputeShaders)
        {
            EditorGUILayout.HelpBox("请打开 01_CornellBox 场景，并使用支持 Compute Shader 的显卡。",MessageType.Info);
            return;
        }
        using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
        {
            if (GUILayout.Button(tour ? "暂停漫游":"自动漫游",EditorStyles.toolbarButton,GUILayout.Width(76)))
            {
                held.Clear();
                tour=!tour;
                if (tour) eye=WalkCamera.Tour(route);
            }
            if (GUILayout.Button("原机位",EditorStyles.toolbarButton,GUILayout.Width(62))) ResetView();
            if (GUILayout.Button("窄缝",EditorStyles.toolbarButton,GUILayout.Width(52)))
            {
                ResetView();
                phase=147.75f/360;
            }
            GUILayout.FlexibleSpace();
            animate=GUILayout.Toggle(animate,"灯球运动",EditorStyles.toolbarButton,GUILayout.Width(78));
            force=GUILayout.Toggle(force,"每帧重算",EditorStyles.toolbarButton,GUILayout.Width(78));
        }
        using (new EditorGUILayout.HorizontalScope())
        {
            GUILayout.Label("路线",GUILayout.Width(34));
            EditorGUI.BeginChangeCheck();
            route=GUILayout.HorizontalSlider(route,0,1);
            if (EditorGUI.EndChangeCheck())
            {
                StopTour();
                eye=WalkCamera.Tour(route);
            }
            GUILayout.Label($"{route*WalkCamera.Seconds:F1} s",GUILayout.Width(48));
            GUILayout.Label("视角",GUILayout.Width(34));
            EditorGUI.BeginChangeCheck();
            eye.fov=GUILayout.HorizontalSlider(eye.fov,34,96,GUILayout.Width(88));
            if (EditorGUI.EndChangeCheck()) StopTour();
            GUILayout.Label($"{eye.fov:F0}°",GUILayout.Width(38));
        }
        float size=Mathf.Min(position.width,position.height-94);
        var area=new Rect((position.width-size)*.5f,45+(position.height-94-size)*.5f,size,size);
        InputInView(area);
        if (Event.current.type!=EventType.Repaint) return;
        if (live==null) live=new LiveLighting(source,LiveLighting.FieldSize,walk:true);
        bool dirty=live.RenderWalk(eye,phase,force:force);
        EditorGUI.DrawRect(new Rect(0,44,position.width,position.height-92),new Color(.052f,.065f,.08f));
        GUI.DrawTexture(area,live.frame);
        float y=position.height-46;
        string status=dirty ? "已更新光照":"复用表面光照";
        GUI.Label(new Rect(10,y,position.width-20,21),
            $"{status}       光照更新 {live.PaintCount} 次       相机取色 {live.ViewCount} 次",EditorStyles.boldLabel);
        GUI.Label(new Rect(10,y+22,position.width-20,20),
            "拖动转向    WASD 移动    Q 降 / E 升    滚轮推拉    Shift 加速    空格漫游    R 复位",EditorStyles.miniLabel);
    }
}
