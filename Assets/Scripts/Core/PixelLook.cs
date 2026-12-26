using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

// The game's pixel art look. Put it on the main camera (Playground's Main Camera has it).
//   - a child camera renders the world into a small image: rendered 4x too large, then averaged down to the pixel grid
//   - the main camera shows only that image, enlarged with hard pixels (PixelLook.shader), so everything that asks the
//     main camera (mouse aim, crosshair, finisher zoom, red edges, death fade) works as before
//   - the child camera moves in whole pixels and the image sits where that camera is, so scrolling stays smooth and
//     the background does not shimmer
// grid: how fine the pixels are at the camera's normal size (chosen by the user, 2026-12-26). Fine139 is the default,
// Finer186 the alternative; P switches while playing. A finisher's zoom enlarges the world, not the pixels.
// Poses at a low frame rate are PoseStepper's job. Nothing in the render pipeline settings is changed; disable this
// component to see the game without the look.
[DefaultExecutionOrder(300)]   // after the camera moved (CameraFollow2D) and the crosshair (200)
[RequireComponent(typeof(Camera))]
public class PixelLook : MonoBehaviour
{
    // pixels per world unit; the names say how many pixels tall the player (2.9 units) is
    public enum Grid { Fine139 = 48, Finer186 = 64 }
    public Grid grid = Grid.Fine139;
    public Key switchKey = Key.P;     // None = no key
    public Shader shader;             // Assets/VFX/PixelLook.shader

    const int Super = 4;              // rendered this much larger, then averaged (two halvings)
    const int Layer = 31;             // unused layer: only the image, seen only by the main camera

    Camera main, world;
    int worldMask;
    float baseSize;                   // the camera's normal size: the grid is measured there
    RenderTexture hi, mid, low;
    Transform screen;
    Mesh quad;
    Material mat;

    void OnEnable()
    {
        main = GetComponent<Camera>();
        if (shader == null || !main.orthographic) { Debug.LogWarning("PixelLook: needs its shader and an orthographic camera"); enabled = false; return; }
        baseSize = main.orthographicSize;
        worldMask = main.cullingMask & ~(1 << Layer);

        world = new GameObject("PixelCamera").AddComponent<Camera>();
        world.transform.SetParent(transform, false);
        world.CopyFrom(main);
        world.cullingMask = worldMask;
        world.depth = main.depth - 1f;

        mat = new Material(shader);
        quad = new Mesh { name = "PixelScreen" };
        quad.vertices = new[] { new Vector3(-0.5f, -0.5f), new Vector3(-0.5f, 0.5f), new Vector3(0.5f, 0.5f), new Vector3(0.5f, -0.5f) };
        quad.uv = new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right };
        quad.triangles = new[] { 0, 1, 2, 0, 2, 3 };
        var go = new GameObject("PixelScreen") { layer = Layer };
        screen = go.transform; screen.SetParent(transform, false);
        go.AddComponent<MeshFilter>().sharedMesh = quad;
        go.AddComponent<MeshRenderer>().sharedMaterial = mat;

        RenderPipelineManager.beginCameraRendering += Begin;
        RenderPipelineManager.endCameraRendering += Downsample;
        LateUpdate();
    }

    void OnDisable()
    {
        RenderPipelineManager.beginCameraRendering -= Begin;
        RenderPipelineManager.endCameraRendering -= Downsample;
        if (world == null) return;
        main.cullingMask = worldMask;
        Release();
        Destroy(world.gameObject); Destroy(screen.gameObject); Destroy(mat); Destroy(quad);
        world = null;
    }

    void Update()
    {
        var kb = Keyboard.current;
        if (kb != null && switchKey != Key.None && kb[switchKey].wasPressedThisFrame) grid = grid == Grid.Fine139 ? Grid.Finer186 : Grid.Fine139;
    }

    void LateUpdate()
    {
        // two spare pixels: the image is shifted by the part of a pixel its camera skipped
        int rows = Mathf.Max(8, Mathf.RoundToInt(baseSize * 2f * (int)grid));
        int h = rows + 2, w = Mathf.CeilToInt(rows * main.aspect) + 2;
        if (low == null || low.width != w || low.height != h)
        {
            Release();
            hi = New(w * Super, h * Super, 24); mid = New(w * 2, h * 2, 0); low = New(w, h, 0);
            world.targetTexture = hi;
            mat.mainTexture = low;
        }
        float px = main.orthographicSize * 2f / rows;     // one art pixel in world units, now
        world.orthographicSize = h * px * 0.5f;
        world.aspect = w / (float)h;
        world.backgroundColor = main.backgroundColor;
        var p = transform.position;
        var at = new Vector3(Mathf.Round(p.x / px) * px, Mathf.Round(p.y / px) * px, p.z);
        world.transform.position = at;
        screen.position = at + Vector3.forward;
        screen.localScale = new Vector3(w * px, h * px, 1f);
    }

    static RenderTexture New(int w, int h, int depth) => new RenderTexture(w, h, depth) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };

    void Release()
    {
        if (world != null) world.targetTexture = null;
        foreach (var t in new[] { hi, mid, low }) if (t != null) { t.Release(); Destroy(t); }
        hi = mid = low = null;
    }

    // the main camera sees only the image; when something renders it into a texture of its own (the Dev test drivers'
    // snapshots) it sees the world as it is
    void Begin(ScriptableRenderContext ctx, Camera c)
    {
        if (c == main) main.cullingMask = main.targetTexture == null ? 1 << Layer : worldMask;
    }

    void Downsample(ScriptableRenderContext ctx, Camera c)
    {
        if (c == world && low != null) { Graphics.Blit(hi, mid); Graphics.Blit(mid, low); }
    }
}
