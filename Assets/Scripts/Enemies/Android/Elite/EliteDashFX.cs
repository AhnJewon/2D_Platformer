using UnityEngine;

// The Android Elite's rush (AndroidEnemy adds this when dashSlash is on). User, 2026-11-30: the rush is not posed. She
// holds the start pose, vanishes into a red motion blur that crosses in a straight line through the player, and
// reappears well past him (dashOvershoot), standing composed, while the cut knocks him back the other way. Drawn here:
//  - the rig is hidden while AndroidEnemy.IsBlurred
//  - a red motion-blur streak from where she launched to where she is now: a soft band the height of her body, and a
//    thin bright core at blade height (the cut). It lingers, then the tail pulls in toward her and fades.
//  - speed lines streaming back, a dust kick at the launch and a skid puff at the landing
public class EliteDashFX : MonoBehaviour
{
    public Color blurColor = new Color(0.85f, 0.06f, 0.12f, 0.75f);
    public Color coreColor = new Color(1f, 0.55f, 0.6f, 1f);
    public float bodyHeight = 2.5f, bodyCenter = 1.3f, coreHeight = 0.14f, coreY = 1.25f;
    public float linger = 0.22f;
    public Color lineColor = new Color(1f, 0.8f, 0.82f, 0.85f);
    public Color dustColor = new Color(0.7f, 0.68f, 0.72f, 0.65f);

    AndroidEnemy enemy;
    SpriteRenderer[] rig;
    SpriteRenderer body, mid, core;
    ParticleSystem lines, dust;
    bool wasRush, wasBlur;
    float startX, endX, fade = 99f;

    void Start()
    {
        enemy = GetComponent<AndroidEnemy>();
        var anim = GetComponentInChildren<Animator>();
        rig = (anim ? anim.transform : transform).GetComponentsInChildren<SpriteRenderer>(true);
        var sprite = Sprite.Create(StreakTexture(256, 64), new Rect(0, 0, 256, 64), new Vector2(0.5f, 0.5f), 256f);   // 1 x 0.25 units
        body = MakeStreak("EliteBlur", sprite, 0);
        mid = MakeStreak("EliteBlurMid", sprite, 1);
        core = MakeStreak("EliteBlurCore", sprite, 60);   // the cut, drawn over the player
        lines = MakeLines(FxKit.NewUnlit());
        dust = MakeDust(FxKit.NewUnlit(FxKit.SoftDot(32)));
    }

    void OnDestroy() { foreach (var s in new[] { body, mid, core }) if (s) Destroy(s.gameObject); }
    void OnDisable()
    {
        foreach (var s in new[] { body, mid, core }) if (s) s.gameObject.SetActive(false);
        if (rig != null) foreach (var r in rig) if (r) r.forceRenderingOff = false;
    }

    static SpriteRenderer MakeStreak(string name, Sprite sprite, int order)
    {
        var sr = new GameObject(name).AddComponent<SpriteRenderer>();
        sr.sprite = sprite; sr.sortingOrder = order;
        sr.gameObject.SetActive(false);
        return sr;
    }

    void LateUpdate()
    {
        bool rush = enemy != null && enemy.IsRushing, blur = enemy != null && enemy.IsBlurred;
        float f = enemy != null ? enemy.Facing : 1f, x = transform.position.x + f * 0.15f;
        if (blur && !wasBlur) { startX = x - f * 0.3f; Puff(f * 0.1f, 14, -f); }
        if (blur) { endX = x + f * 0.35f; fade = 0f; }
        if (!rush && wasRush) Puff(f * 0.5f, 10, f);
        foreach (var r in rig) if (r) r.forceRenderingOff = blur;

        if (rush)
        {
            var vel = lines.velocityOverLifetime; vel.x = new ParticleSystem.MinMaxCurve(-f * 18f);
            if (!lines.isEmitting) lines.Play();
        }
        else if (lines.isEmitting) lines.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        wasRush = rush; wasBlur = blur;

        // after the blur the streak lingers, its tail pulling in toward where she reappeared
        if (!blur && fade < linger) fade += Time.deltaTime;
        float k = Mathf.Clamp01(fade / linger), a = 1f - k * k;
        bool show = fade < linger;
        float tail = Mathf.Lerp(startX, endX, k * k);
        Place(body, show, tail, endX, f, bodyCenter, bodyHeight, blurColor, a * 0.75f);
        Place(mid, show, tail, endX, f, bodyCenter, bodyHeight * 0.45f, blurColor, a);
        Place(core, show, tail, endX, f, coreY, coreHeight, coreColor, a);
    }

    void Place(SpriteRenderer sr, bool show, float x0, float x1, float f, float y, float h, Color c, float a)
    {
        if (sr.gameObject.activeSelf != show) sr.gameObject.SetActive(show);
        if (!show) return;
        float len = Mathf.Max(0.05f, Mathf.Abs(x1 - x0));
        sr.transform.position = new Vector3((x0 + x1) * 0.5f, transform.position.y + y, 0f);
        sr.transform.localScale = new Vector3(len, h * 4f, 1f);
        sr.flipX = f < 0f;   // the bright head leads
        c.a *= a; sr.color = c;
    }

    // alpha: faint at the tail, full at the head with a rounded front, soft top and bottom edges; narrower at the tail
    static Texture2D StreakTexture(int w, int h)
    {
        var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var px = new Color[w * h];
        for (int y = 0; y < h; ++y)
            for (int x = 0; x < w; ++x)
            {
                float u = (x + 0.5f) / w, v = Mathf.Abs((y + 0.5f) / h * 2f - 1f);
                float width = Mathf.Lerp(0.45f, 1f, u);
                float edge = 1f - FxKit.SmoothEdge(0.3f * width, width, v);
                float head = 1f - FxKit.SmoothEdge(0.9f, 1f, u);
                px[y * w + x] = new Color(1, 1, 1, Mathf.Pow(u, 1.6f) * head * edge);
            }
        t.SetPixels(px); t.Apply();
        return t;
    }


    void Puff(float x, int n, float dir)
    {
        dust.transform.position = transform.position + new Vector3(x, 0.12f, 0);
        var v = dust.velocityOverLifetime; v.x = new ParticleSystem.MinMaxCurve(dir * 0.5f, dir * 2.2f);
        dust.Emit(n);
    }

    ParticleSystem MakeLines(Material mat)
    {
        var go = new GameObject("EliteSpeedLines");
        go.transform.SetParent(transform, false);
        go.transform.localPosition = new Vector3(0f, 1.3f, 0f);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main; main.loop = true; main.startLifetime = 0.16f; main.startSpeed = 0f; main.startSize = 0.04f;
        main.startColor = lineColor; main.simulationSpace = ParticleSystemSimulationSpace.World; main.maxParticles = 200; main.playOnAwake = false;
        var em = ps.emission; em.rateOverTime = 120f;
        var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(1.6f, 2.4f, 0f);
        var vel = ps.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
        vel.x = new ParticleSystem.MinMaxCurve(-18f); vel.y = new ParticleSystem.MinMaxCurve(0f); vel.z = new ParticleSystem.MinMaxCurve(0f);
        var col = ps.colorOverLifetime; col.enabled = true;
        var grad = new Gradient(); grad.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                                                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
        col.color = grad;
        var r = ps.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = 0.07f; r.lengthScale = 2f;
        r.material = mat; r.sortingOrder = -5;
        return ps;
    }

    ParticleSystem MakeDust(Material mat)
    {
        var go = new GameObject("EliteDashDust");
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main; main.loop = false; main.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.45f);
        main.startSpeed = 0f; main.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.38f);
        main.startColor = dustColor; main.gravityModifier = -0.04f; main.playOnAwake = false; main.simulationSpace = ParticleSystemSimulationSpace.World;
        var em = ps.emission; em.rateOverTime = 0f;
        var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(0.5f, 0.05f, 0f);
        var vel = ps.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
        vel.x = new ParticleSystem.MinMaxCurve(0.5f, 2f); vel.y = new ParticleSystem.MinMaxCurve(0.2f, 0.9f); vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
        var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 0.6f, 1, 1.7f));
        var col = ps.colorOverLifetime; col.enabled = true;
        var grad = new Gradient(); grad.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                                                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
        col.color = grad;
        var r = ps.GetComponent<ParticleSystemRenderer>(); r.material = mat; r.sortingOrder = 35;
        return ps;
    }
}
