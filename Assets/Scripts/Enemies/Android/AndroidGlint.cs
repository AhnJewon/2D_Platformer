using UnityEngine;

// The attack telegraph of both Androids (user, 2026-11-30: the eyes flash at the attack timing so the player can
// dodge). AndroidEnemy adds this. At AndroidEnemy.GlintAt into an attack the eyes flare: the eyes sprite turns hot
// red-white, a red glow blooms around them and a four-point star (Kenney star_06, CC0, the same sprite AndroidBreakFX
// uses as its flash) pops over them, turns a little and fades. Regular Android: at 0.12 s, about 0.33 s before the
// thrust. Elite: at 0.32 s, while she points, about 0.36 s before the rush. No head, no flash.
public class AndroidGlint : MonoBehaviour
{
    public Color starColor = new Color(1f, 0.92f, 0.94f, 1f);
    public Color glowColor = new Color(0.95f, 0.05f, 0.1f, 0.75f);
    public Color eyeColor = new Color(1f, 0.55f, 0.55f, 1f);   // the eyes sprite at the peak
    public float starSize = 1.5f, glowSize = 0.7f;               // world units at the peak
    public float rise = 0.05f, fall = 0.25f;
    public int sortingOrder = 62;                                // over the player

    AndroidEnemy enemy;
    Transform model;
    SpriteRenderer eyes, star, glow;
    Color eyesBase = Color.white;
    float flashAt = -99f;

    // a flash outside an attack (EliteExecution's last rush): peaks `rise` from now
    public void Flash() { flashAt = Time.time + rise; }

    void Start()
    {
        enemy = GetComponent<AndroidEnemy>();
        var anim = GetComponentInChildren<Animator>();
        model = anim != null ? anim.transform : transform;
        foreach (var r in model.GetComponentsInChildren<SpriteRenderer>(true)) if (r.name == "eyes") eyes = r;
        var brk = GetComponent<AndroidBreakFX>();
        Sprite s = brk != null ? brk.flash : null, g = brk != null ? brk.glow : null;
        if (eyes == null || s == null) { enabled = false; return; }
        eyesBase = eyes.color;
        var mat = FxKit.SharedUnlit;
        glow = Make("EyeGlintGlow", g != null ? g : s, mat, sortingOrder);
        star = Make("EyeGlint", s, mat, sortingOrder + 1);
    }

    SpriteRenderer Make(string name, Sprite s, Material mat, int order)
    {
        var sr = new GameObject(name).AddComponent<SpriteRenderer>();
        sr.transform.SetParent(transform, false);
        sr.sprite = s; sr.sharedMaterial = mat; sr.sortingOrder = order;
        sr.enabled = false;
        return sr;
    }

    void LateUpdate()
    {
        float t = enemy != null ? enemy.AttackTime : -1f;
        float d = t < 0f ? 99f : t - enemy.GlintAt;
        float m = Time.time - flashAt;
        if (m >= -rise && m <= fall) d = m;
        // 0 -> 1 over rise, then back to 0 over fall
        float k = d < -rise || d > fall ? 0f : d < 0f ? 1f - (-d / rise) : 1f - d / fall;
        k = k * k * (3f - 2f * k);
        bool on = k > 0.001f && eyes != null && eyes.transform.IsChildOf(model) && eyes.enabled && !eyes.forceRenderingOff;
        star.enabled = glow.enabled = on;
        if (eyes != null) eyes.color = on ? Color.Lerp(eyesBase, eyeColor, k) : eyesBase;
        if (!on) return;
        Vector3 p = eyes.bounds.center;
        Place(star, p, starSize * k, (d + rise) * 120f, starColor, 1f);
        Place(glow, p, glowSize * Mathf.Sqrt(k), 0f, glowColor, k);
    }

    static void Place(SpriteRenderer sr, Vector3 p, float size, float angle, Color c, float a)
    {
        float native = Mathf.Max(sr.sprite.bounds.size.x, 0.01f);
        sr.transform.position = new Vector3(p.x, p.y, 0f);
        sr.transform.rotation = Quaternion.Euler(0f, 0f, angle);
        sr.transform.localScale = Vector3.one * (size / native) / Mathf.Max(Mathf.Abs(sr.transform.parent.lossyScale.x), 0.01f);
        c.a *= a; sr.color = c;
    }

    void OnDisable()
    {
        if (star) star.enabled = false;
        if (glow) glow.enabled = false;
        if (eyes) eyes.color = eyesBase;
    }
}
