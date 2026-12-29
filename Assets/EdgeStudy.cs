using System;
using UnityEngine;

// 10.1 only. Single-sample color and surface tags in, one directional byte out.
// No temporal state or filtering of the scene. The second pass is a viewer.
[DisallowMultipleComponent, RequireComponent(typeof(NativeLighting))]
public sealed class EdgeStudy : MonoBehaviour
{
    [SerializeField] Shader detector;
    internal enum View { Raw=1, Overlay, Edges, Contrast, Expanded, Split }
    static readonly string[] Names={"1 原图","2 叠加","3 边缘","4 仅颜色","5 扩圈","6 左右"};
    internal View Mode=View.Overlay;
    internal RenderTexture Mask {get; private set;}
    internal int Frames {get; private set;}
    Material material;

    internal void Prepare(int width,int height)
    {
        if (!material)
        {
            if (!detector || !detector.isSupported || !SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.R8))
                throw new InvalidOperationException("10.1 needs the edge shader and an R8 render target.");
            material=new Material(detector) { hideFlags=HideFlags.HideAndDontSave };
        }
        if (Mask && Mask.width==width && Mask.height==height && Mask.IsCreated()) return;
        FreeMask();
        Mask=new RenderTexture(width,height,0,RenderTextureFormat.R8,RenderTextureReadWrite.Linear)
            {name="Edge bits",filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp,hideFlags=HideFlags.HideAndDontSave};
        if(!Mask.Create()) throw new InvalidOperationException("Edge mask allocation failed.");
        material.SetTexture("_Edges",Mask);
    }

    internal void Detect(RenderTexture source)
    {
        if (source.antiAliasing>1) throw new InvalidOperationException("Edge input must be single-sample.");
        Prepare(source.width,source.height);
        Graphics.Blit(source,Mask,material,0);
        Frames++;
    }

    internal void Inspect(RenderTexture source,RenderTexture target,View view,float split=.5f,Vector4 zoom=default)
    {
        material.SetInt("_Mode",(int)view);
        material.SetFloat("_Split",split);
        material.SetVector("_Zoom",zoom);
        Graphics.Blit(source,target,material,1);
    }

    void OnRenderImage(RenderTexture source,RenderTexture destination)
    {
        if (!Application.isPlaying) { Graphics.Blit(source,destination); return; }
        Detect(source);
        Vector3 mouse=Input.mousePosition;
        float x=Mathf.Clamp01(mouse.x/Mathf.Max(Screen.width,1));
        float y=Mathf.Clamp01(mouse.y/Mathf.Max(Screen.height,1));
        // The camera texture and Input.mousePosition share a bottom-left origin.
        Inspect(source,destination,Mode,x,new Vector4(x,y,Input.GetKey(KeyCode.Z) ? 6:1,0));
    }

    void Update()
    {
        for(int i=0;i<Names.Length;i++) if (Input.GetKeyDown(KeyCode.Alpha1+i)) Mode=(View)(i+1);
    }

    internal void DrawPanel(ref bool tour,ref bool animate)
    {
        float width=Mathf.Min(Screen.width-16,710);
        GUILayout.BeginArea(new Rect((Screen.width-width)*.5f,Screen.height-85,width,78),GUI.skin.box);
        GUILayout.BeginHorizontal();
        Mode=(View)(GUILayout.Toolbar((int)Mode-1,Names)+1);
        if(GUILayout.Button(tour ? "暂停":"漫游")) tour=!tour;
        animate=GUILayout.Toggle(animate,"L 灯球","Button");
        GUILayout.EndHorizontal();
        GUILayout.Label("  <color=#FFBF38>金色  轮廓和色差</color>      <color=#2BF2F0>青色  低对比轮廓</color>      <color=#FF68B2>粉色  仅色差</color>      <color=#80A5FF>蓝色  扩展一圈</color>",Legend);
        GUILayout.Label("  MSAA 关    ·    Z 按住放大    G 窄缝    右键转向    WASD 移动    R 复位    H 隐藏");
        GUILayout.EndArea();
    }
    GUIStyle legend;
    GUIStyle Legend => legend ?? (legend=new GUIStyle(GUI.skin.label) {richText=true});

    void FreeMask()
    {
        if (!Mask) return;
        Mask.Release();
        if (Application.isPlaying) Destroy(Mask); else DestroyImmediate(Mask);
        Mask=null;
    }
    internal void Release()
    {
        FreeMask();
        if (!material) return;
        if (Application.isPlaying) Destroy(material); else DestroyImmediate(material);
        material=null;
    }
    void OnDisable() => Release();
}
