using System;
using UnityEngine;

// 10.1B. Geometry changes independently of the original room's lighting cache.
[DisallowMultipleComponent, RequireComponent(typeof(EdgeStudy))]
public sealed class StressStudy : MonoBehaviour
{
    [SerializeField] Shader fixture;
    internal enum Case { Room, City100, City1000, Meadow, Rods, Wire }
    static readonly string[] Titles={"F1 房间","F2 百栋","F3 千栋","F4 草地","F5 细杆","F6 丝网"};
    internal const float Period=6;
    internal float Seconds=>fast ? Period/4:Period;
    internal Case Current { get; private set; }
    internal Material Surface { get; private set; }
    readonly Mesh[] meshes=new Mesh[Titles.Length];
    MeshFilter shape;
    BoxStudy room;
    bool fast,block,ball;

    internal static WalkCamera Path(float t)
    {
        float a=t*Mathf.PI*2;
        var eye=new Vector3(1.02f*Mathf.Sin(a),1.32f+.38f*Mathf.Cos(a),-2.43f+.16f*Mathf.Sin(2*a));
        return WalkCamera.Look(eye,new Vector3(0,.63f,-.12f),47);
    }

    void OnEnable()
    {
        if (Application.isPlaying) Initialize();
    }

    internal void Initialize()
    {
        if (shape) return;
        if (!fixture || !fixture.isSupported) throw new InvalidOperationException("Missing 10.1B material shader.");
        room=GetComponent<BoxStudy>();
        block=room.surfaces[5].enabled;
        ball=room.surfaces[6].enabled;
        var root=new GameObject("10.1B geometry"){hideFlags=HideFlags.HideAndDontSave};
        shape=root.AddComponent<MeshFilter>();
        Surface=new Material(fixture){hideFlags=HideFlags.HideAndDontSave};
        root.AddComponent<MeshRenderer>().sharedMaterial=Surface;
        Select(Case.City100);
    }

    internal void Select(Case mode)
    {
        int i=(int)mode;
        if (i>0 && !meshes[i]) meshes[i]=StressGeometry.Create(mode);
        bool original=mode==Case.Room || mode==Case.Rods || mode==Case.Wire;
        room.surfaces[5].enabled=original && block;
        room.surfaces[6].enabled=original && ball;
        shape.sharedMesh=meshes[i];
        Current=mode;
    }

    void Update()
    {
        for(int i=0;i<Titles.Length;i++) if(Input.GetKeyDown(KeyCode.F1+i)) Select((Case)i);
        if(Input.GetKeyDown(KeyCode.T)) fast=!fast;
    }

    internal void DrawPanel()
    {
        float w=Mathf.Min(Screen.width-16,700);
        GUILayout.BeginArea(new Rect((Screen.width-w)*.5f,10,w,38),GUI.skin.box);
        GUILayout.BeginHorizontal();
        int i=GUILayout.Toolbar((int)Current,Titles);
        if(i!=(int)Current) Select((Case)i);
        fast=GUILayout.Toggle(fast,fast ? "T  4×":"T  1×","Button",GUILayout.Width(68));
        GUILayout.EndHorizontal();
        GUILayout.EndArea();
    }

    static void Discard(UnityEngine.Object item)
    {
        if(!item) return;
        if(Application.isPlaying) Destroy(item); else DestroyImmediate(item);
    }
    void OnApplicationQuit()=>Release();
    void OnDisable()=>Release();
    internal void Release()
    {
        // Detach first, even if the room has already gone away.
        if (shape)
        {
            shape.sharedMesh=null;
            Discard(shape.gameObject);
            shape=null;
        }
        foreach(var m in meshes) Discard(m);
        Array.Clear(meshes,0,meshes.Length);
        Discard(Surface);
        Surface=null;
        if (room && room.surfaces[5]) room.surfaces[5].enabled=block;
        if (room && room.surfaces[6]) room.surfaces[6].enabled=ball;
        room=null;
    }
}
