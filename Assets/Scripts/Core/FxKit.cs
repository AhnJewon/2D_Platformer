using System.Collections.Generic;
using UnityEngine;

// Shared bits for effects built at runtime: shaders, cached materials and generated textures.
// One-off bursts (blood, sparks, cut lines) share one cached material instead of making a new one every time.
public static class FxKit
{
    static Shader s_Unlit, s_Default;
    static Material s_DefaultMat, s_UnlitMat;
    static readonly Dictionary<(int, bool), Texture2D> s_Dots = new Dictionary<(int, bool), Texture2D>();

    // URP 2D unlit sprites (not darkened by 2D lights); the built-in sprite shader where URP is missing
    public static Shader UnlitShader
    {
        get
        {
            if (s_Unlit == null) s_Unlit = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
            if (s_Unlit == null) s_Unlit = DefaultShader;
            return s_Unlit;
        }
    }

    // the built-in sprite shader (particles: blood, sparks, dust)
    public static Shader DefaultShader
    {
        get { if (s_Default == null) s_Default = Shader.Find("Sprites/Default"); return s_Default; }
    }

    // shared materials: for renderers that never change their material (do not set a texture on these)
    public static Material SharedDefault { get { if (s_DefaultMat == null) s_DefaultMat = new Material(DefaultShader); return s_DefaultMat; } }
    public static Material SharedUnlit { get { if (s_UnlitMat == null) s_UnlitMat = new Material(UnlitShader); return s_UnlitMat; } }

    // a new material of its own (for a component that sets its own texture or colour on it)
    public static Material NewUnlit(Texture tex = null) => new Material(UnlitShader) { mainTexture = tex };
    public static Material NewDefault(Texture tex = null) => new Material(DefaultShader) { mainTexture = tex };

    // a white disc that fades out from the centre: alpha 1 - d (soft) or (1 - d)^2 (softer). Cached per size and kind.
    public static Texture2D SoftDot(int n, bool squared = true)
    {
        if (s_Dots.TryGetValue((n, squared), out var cached) && cached != null) return cached;
        var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var px = new Color[n * n];
        for (int y = 0; y < n; ++y)
            for (int x = 0; x < n; ++x)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(n / 2f, n / 2f)) / (n / 2f);
                float a = Mathf.Clamp01(1f - d);
                px[y * n + x] = new Color(1, 1, 1, squared ? a * a : a);
            }
        t.SetPixels(px); t.Apply();
        s_Dots[(n, squared)] = t;
        return t;
    }

    // GLSL smoothstep (Mathf.SmoothStep interpolates between its first two arguments instead)
    public static float SmoothEdge(float e0, float e1, float x) { float k = Mathf.Clamp01((x - e0) / (e1 - e0)); return k * k * (3f - 2f * k); }
}
