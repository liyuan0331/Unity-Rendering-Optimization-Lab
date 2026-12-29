using UnityEngine;

[ExecuteAlways, RequireComponent(typeof(Camera))]
public sealed class BoxStudy : MonoBehaviour
{
    public enum View { Direct, WithBounces, Split }
    public View view = View.WithBounces;
    [Min(0)] public float emission = 11;
    public ComputeShader shader;
    [Tooltip("Floor, ceiling, back, left, right, block, sphere")]
    public Renderer[] surfaces;
    public Transform lamp;

    const int Size = 768;
    readonly Vector4[] center = new Vector4[6], half = new Vector4[6], color = new Vector4[7];
    RenderTexture direct, indirect, preview;
    int samples, lastMode = -1;

    public void Restart() => samples = 0;
    void OnValidate() => Restart();

    void Update()
    {
        if (!Application.isPlaying) return;
        if (Input.GetKeyDown(KeyCode.Space)) view = view == View.Direct ? View.WithBounces : View.Direct;
        if (Input.GetKeyDown(KeyCode.Alpha1)) view = View.Direct;
        if (Input.GetKeyDown(KeyCode.Alpha2)) view = View.WithBounces;
        if (Input.GetKeyDown(KeyCode.Alpha3)) view = View.Split;
    }

    static RenderTexture Buffer(RenderTextureFormat format)
    {
        var buffer = new RenderTexture(Size, Size, 0, format, RenderTextureReadWrite.Linear)
        {
            enableRandomWrite = true, wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.HideAndDontSave
        };
        if (!buffer.Create()) throw new System.InvalidOperationException("GPU buffer allocation failed.");
        return buffer;
    }

    void OnDisable() => ReleaseBuffers();

    void ReleaseBuffers()
    {
        foreach (var rt in new[] { direct, indirect, preview })
        {
            if (!rt) continue;
            rt.Release();
            if (Application.isPlaying) Destroy(rt);
            else DestroyImmediate(rt);
        }
        direct = indirect = preview = null;
        samples = 0;
    }

    void Bind(int kernel)
    {
        shader.SetInt("Width", Size);
        shader.SetInt("Height", Size);
        shader.SetTexture(kernel, "Direct", direct);
        shader.SetTexture(kernel, "Indirect", indirect);
    }

    void BindScene(int kernel)
    {
        Bind(kernel);
        UploadScene();
    }

    internal void UploadScene()
    {
        var tan = Mathf.Tan(GetComponent<Camera>().fieldOfView * Mathf.Deg2Rad / 2);
        shader.SetVector("Eye", transform.position);
        shader.SetVector("Forward", transform.forward);
        shader.SetVector("Right", transform.right * tan);
        shader.SetVector("Up", transform.up * tan);
        for (int i = 0; i < surfaces.Length; i++)
        {
            var tr = surfaces[i].transform;
            color[i] = surfaces[i].sharedMaterial.color.linear;
            if (i == 6)
            {
                var p = tr.position;
                shader.SetVector("Sphere", new Vector4(p.x,p.y,p.z,tr.lossyScale.x/2));
                continue;
            }
            float angle = tr.eulerAngles.y * Mathf.Deg2Rad;
            center[i] = tr.position;
            center[i].w = Mathf.Cos(angle);
            half[i] = tr.lossyScale / 2;
            half[i].w = Mathf.Sin(angle);
        }
        shader.SetVectorArray("Center", center);
        shader.SetVectorArray("HalfSize", half);
        shader.SetVectorArray("Reflectance", color);
        shader.SetVector("Lamp", new Vector4(lamp.position.x, lamp.position.z, lamp.lossyScale.x/2, lamp.lossyScale.z/2));
        shader.SetFloat("Emission", emission);
    }

    // Both export and the Game view read the same two radiance buffers.
    public RenderTexture Render(View mode, int target, int perFrame)
    {
        if (!direct || !direct.IsCreated() || !indirect || !indirect.IsCreated() || !preview || !preview.IsCreated())
        {
            ReleaseBuffers();
            direct = Buffer(RenderTextureFormat.ARGBFloat);
            indirect = Buffer(RenderTextureFormat.ARGBFloat);
            preview = Buffer(RenderTextureFormat.ARGB32);
        }
        int end = Mathf.Min(target, samples + perFrame);
        if (samples < end)
        {
            int trace = shader.FindKernel("Trace");
            BindScene(trace);
            while (samples < end)
            {
                int count = Mathf.Min(8, end - samples);
                shader.SetInt("FirstSample", samples);
                shader.SetInt("Batch", count);
                shader.Dispatch(trace, Size/8, Size/8, 1);
                samples += count;
            }
            lastMode = -1;
        }
        if (lastMode != (int)mode)
        {
            int display = shader.FindKernel("Display");
            Bind(display);
            shader.SetInt("Mode", (int)mode);
            shader.SetTexture(display, "Preview", preview);
            shader.Dispatch(display, Size/8, Size/8, 1);
            lastMode = (int)mode;
        }
        return preview;
    }

#if UNITY_EDITOR
    // The point experiment uses only scene constants. No accumulated image is bound.
    public void PreparePointExperiment() => UploadScene();

    // No progressive lighting textures are bound in this pass.
    public void ReadPlacement(ComputeBuffer target)
    {
        if (target.count!=Size*Size) throw new System.ArgumentException("Unexpected placement resolution.");
        int kernel = shader.FindKernel("ReadPlacement");
        shader.SetInt("Width", Size);
        shader.SetInt("Height", Size);
        UploadScene();
        shader.SetBuffer(kernel, "Placement", target);
        shader.Dispatch(kernel, Size/8, Size/8, 1);
    }

    // Collect the current linear layers before Display's tone curve.
    public void ReadLayers(ComputeBuffer target)
    {
        int kernel = shader.FindKernel("ReadLayers");
        BindScene(kernel);
        shader.SetBuffer(kernel, "Captured", target);
        shader.Dispatch(kernel, Size/8, Size/8, 1);
    }
#endif

    void OnRenderImage(RenderTexture source, RenderTexture destination)
    {
        if (!shader || !lamp || surfaces == null || surfaces.Length != 7 || !SystemInfo.supportsComputeShaders)
        {
            Graphics.Blit(source, destination);
            return;
        }
        var result = Render(view, 512, 4);
        float aspect = (float)source.width / source.height;
        var scale = new Vector2(Mathf.Max(aspect,1), Mathf.Max(1/aspect,1));
        Graphics.Blit(result, destination, scale, (Vector2.one-scale)*0.5f);
#if UNITY_EDITOR
        if (!Application.isPlaying && samples < 512)
            UnityEditor.EditorApplication.QueuePlayerLoopUpdate();
#endif
    }
}
