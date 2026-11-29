using System.Collections.Generic;
using UnityEngine;

// Effects for the Android enemy's thrust (Assets/Characters/Android/Animations/Android_Attack.anim), built after the
// Guilty Gear -Strive- thrust references (ArtSource/References/android_enemy_reference.md). Red family to match the
// red blades; art is NAI V4.5 on black (Assets/Weapons/ThrustSmear, ThrustLines).
//  - afterimages: red copies of the rig left behind by the lunge (posed from the clip at earlier moments)
//  - smear: a tapered streak hugging each blade, only while the blades drive forward
//  - lines: hairline streaks that shoot out past the blade tips along the thrust line
// Everything is a function of the time since the attack started (Sample), so it is deterministic and can be
// previewed outside Play mode. Call Play() when the attack starts; the AI moves the body forward by LungeOffset(t).
public class AndroidAttackFX : MonoBehaviour
{
    // timing shared with the clip (Assets/Editor/AndroidClips.cs) and the AI
    public const float TelegraphStart = 0.36f, ThrustStart = 0.45f, ThrustEnd = 0.55f, HoldEnd = 0.67f, Length = 1.07f;
    public const float LungeDistance = 0.6f;
    public static float LungeOffset(float t) => LungeDistance * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(ThrustStart, ThrustEnd, t));

    public AnimationClip attackClip;
    public Sprite smearSprite, linesSprite;
    [Tooltip("the PSB model child with the Animator; the clips are keyed relative to it")]
    public Transform model;

    [Header("Afterimages")]
    public float[] ghostTimes = { 0.48f, 0.51f, 0.54f };
    public float ghostLife = 0.18f;
    public Color ghostColor = new Color(1f, 0.3f, 0.35f, 0.32f);

    [Tooltip("blade tips in the forearm bones' local space (measured from the rig)")]
    public Vector2 frontTip = new Vector2(1.843f, -0.301f), rearTip = new Vector2(1.693f, 0.066f);
    public int sortingOrder = 40;

    [Header("Smear (on each blade)")]
    public float smearIn = 0.46f, smearFull = 0.5f, smearOut = 0.6f;
    [Tooltip("how far the smear's point sits past the blade tip (units)")]
    public float smearLead = 0.12f;
    public float smearThickness = 1.6f;
    public Color smearColor = new Color(1f, 1f, 1f, 0.85f);

    [Header("Lines (past the tips)")]
    public float linesIn = 0.48f, linesFull = 0.53f, linesOut = 0.72f;
    [Tooltip("how far the lines' heads reach past the blade tips at full length (units)")]
    public float linesReach = 0.9f;
    public Color linesColor = Color.white;

    class Ghost { public Transform root, model; public SpriteRenderer[] renderers; public float sampled = -1f; }
    readonly List<Ghost> ghosts = new List<Ghost>();
    SpriteRenderer frontSmear, rearSmear, lines;
    Transform frontBone, rearBone;
    bool ready, playing;
    float startTime;

    public void Play()
    {
        Init();
        startTime = Time.time;
        playing = true;
    }

    void Update()
    {
        if (!playing) return;
        float t = Time.time - startTime;
        Sample(t);
        if (t > Length + 0.3f) { playing = false; Hide(); }
    }

    public void Init()
    {
        if (ready) return;
        if (model == null) model = transform.Find("Model");
        foreach (var b in model.GetComponentsInChildren<Transform>(true))
        {
            if (b.name == "arm_front_lower") frontBone = b;
            if (b.name == "arm_rear_lower") rearBone = b;
        }
        foreach (float tg in ghostTimes)
        {
            var root = new GameObject("AttackGhost").transform;
            if (!Application.isPlaying) root.gameObject.hideFlags = HideFlags.DontSave;
            var copy = Instantiate(model.gameObject, root);
            copy.name = model.name;   // clip paths start with the model's name
            foreach (var a in copy.GetComponentsInChildren<Animator>(true)) a.enabled = false;
            foreach (var mb in copy.GetComponentsInChildren<MonoBehaviour>(true))
                if (!(mb is UnityEngine.U2D.Animation.SpriteSkin)) mb.enabled = false;
            var rs = copy.GetComponentsInChildren<SpriteRenderer>(true);
            foreach (var r in rs) r.sortingOrder -= 100;
            root.gameObject.SetActive(false);
            ghosts.Add(new Ghost { root = root, model = copy.transform, renderers = rs });
        }
        frontSmear = MakeFx("ThrustSmearFront", smearSprite);
        rearSmear = MakeFx("ThrustSmearRear", smearSprite);
        lines = MakeFx("ThrustLines", linesSprite);
        ready = true;
    }

    SpriteRenderer MakeFx(string n, Sprite s)
    {
        var go = new GameObject(n);   // not parented: the model is mirrored (scale -1) when facing left
        if (!Application.isPlaying) go.hideFlags = HideFlags.DontSave;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = s;
        sr.sortingOrder = sortingOrder;
        go.SetActive(false);
        return sr;
    }

    // t: seconds since the attack started. The live rig must already show the clip at t.
    public void Sample(float t)
    {
        Init();
        float facing = Mathf.Sign(model.lossyScale.x);   // the enemy faces left by mirroring its Model
        for (int i = 0; i < ghosts.Count; ++i)
        {
            var g = ghosts[i];
            float tg = ghostTimes[i], age = t - tg;
            bool on = age >= 0f && age < ghostLife;
            g.root.gameObject.SetActive(on);
            if (!on) { g.sampled = -1f; continue; }
            g.root.SetPositionAndRotation(transform.position - new Vector3(facing * (LungeOffset(t) - LungeOffset(tg)), 0f, 0f), transform.rotation);
            g.root.localScale = transform.lossyScale;
            g.model.localScale = model.localScale;
            if (g.sampled != tg && attackClip != null) { attackClip.SampleAnimation(g.model.gameObject, tg); g.sampled = tg; }
            var c = ghostColor; c.a *= 1f - age / ghostLife;
            foreach (var r in g.renderers) r.color = c;
        }
        PlaceSmear(frontSmear, frontBone, frontTip, t);
        PlaceSmear(rearSmear, rearBone, rearTip, t - 0.015f);
        PlaceLines(t);
    }

    static float Ang(Vector3 d) => Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;

    void PlaceSmear(SpriteRenderer sr, Transform bone, Vector2 tip, float u)
    {
        bool on = Has(bone) && u >= smearIn && u < smearOut;
        sr.gameObject.SetActive(on);
        if (!on) return;
        Vector3 d = bone.TransformVector(tip).normalized;   // elbow -> tip = the blade
        // grows back from the tip along the blade, then thins and fades: only while the blade drives forward
        float grow = Mathf.SmoothStep(0.3f, 1f, Mathf.InverseLerp(smearIn, smearFull, u));
        float fade = 1f - Mathf.InverseLerp(smearFull, smearOut, u);
        sr.transform.SetPositionAndRotation(bone.TransformPoint(tip) + d * smearLead, Quaternion.Euler(0f, 0f, Ang(d)));
        sr.transform.localScale = new Vector3(grow, smearThickness * Mathf.Lerp(0.4f, 1f, fade), 1f);
        var c = smearColor; c.a *= fade;
        sr.color = c;
    }

    void PlaceLines(float u)
    {
        bool on = frontBone != null && rearBone != null && u >= linesIn && u < linesOut;
        lines.gameObject.SetActive(on);
        if (!on) return;
        Vector3 p = 0.5f * (frontBone.TransformPoint(frontTip) + rearBone.TransformPoint(rearTip));
        Vector3 d = (frontBone.TransformVector(frontTip).normalized + rearBone.TransformVector(rearTip).normalized).normalized;
        // the heads shoot out past the tips, hold, then the lines thin and fade in place
        float shoot = 1f - Mathf.Pow(1f - Mathf.InverseLerp(linesIn, linesFull, u), 3f);
        float fade = 1f - Mathf.InverseLerp(HoldEnd, linesOut, u);
        lines.transform.SetPositionAndRotation(p + d * (linesReach * shoot), Quaternion.Euler(0f, 0f, Ang(d)));
        lines.transform.localScale = new Vector3(Mathf.Lerp(0.3f, 1f, shoot), Mathf.Lerp(0.5f, 1f, fade), 1f);
        var c = linesColor; c.a *= fade;
        lines.color = c;
    }

    bool Has(Transform bone) => bone != null && model != null && bone.IsChildOf(model);

    // a part broke off (AndroidEnemy): the afterimages stop drawing the sprites bound to it
    public void PartsLost(Transform bone)
    {
        Init();
        var lost = new HashSet<string>();
        foreach (var sk in model.GetComponentsInChildren<UnityEngine.U2D.Animation.SpriteSkin>(true))
            if (sk.boneTransforms != null && sk.boneTransforms.Length > 0 && sk.boneTransforms[0] != null && sk.boneTransforms[0].IsChildOf(bone))
                lost.Add(sk.name);
        foreach (var g in ghosts) foreach (var r in g.renderers) if (lost.Contains(r.name)) r.enabled = false;
    }

    public void Hide()
    {
        foreach (var g in ghosts) g.root.gameObject.SetActive(false);
        foreach (var r in new[] { frontSmear, rearSmear, lines }) if (r) r.gameObject.SetActive(false);
    }

    void OnDestroy() => Cleanup();

    // removes the afterimage copies and effect sprites (they are not children of the rig). Call it yourself after an
    // editor preview: OnDestroy does not run outside Play mode.
    public void Cleanup()
    {
        void Kill(Object o) { if (!o) return; if (Application.isPlaying) Destroy(o); else DestroyImmediate(o); }
        foreach (var g in ghosts) if (g.root) Kill(g.root.gameObject);
        foreach (var r in new[] { frontSmear, rearSmear, lines }) if (r) Kill(r.gameObject);
        ghosts.Clear(); ready = false;
    }
}
