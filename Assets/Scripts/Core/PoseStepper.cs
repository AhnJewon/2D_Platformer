using System.Collections.Generic;
using UnityEngine;

// Shows the rig "on twos": the finished pose (Animator + PlayerCombat + HandPoses) is held and only refreshed `fps`
// times a second, like hand-drawn frames. Only the bones, the weapon and the hand drawings are held; the root keeps
// moving every frame, so movement, physics and input stay smooth. A new state (run -> jump, a new attack) refreshes
// at once, so a move never starts late.
// The live pose is put back before physics, the Animator and the AI run, so hits and aiming never see the held one.
// While the Animator is off (death scenes and finishers pose the body themselves) nothing is held.
// Used by the player (Playground scene) and every Android (AndroidEnemy adds it).
[DefaultExecutionOrder(-20)]   // LateUpdate after PlayerCombat (-50) and HandPoses (-40), before DashFX (0) and Sprite Skin (10)
public class PoseStepper : MonoBehaviour
{
    public float fps = 12f;            // every move alike (perMove off)
    [Header("Different rates per move")]
    public bool perMove = true;
    public float slowFps = 12f;        // idle, walk, backpedal, crouch
    public float fastFps = 15f;        // everything else: run, jump, dash, attacks
    static readonly string[] SlowStates = { "Idle", "Walk", "Backpedal", "Crouch" };
    public float CurrentFps { get; private set; }

    struct Pose { public Vector3 pos; public Quaternion rot; public Vector3 scale; }
    readonly List<Transform> parts = new List<Transform>();
    readonly List<SpriteRenderer> sprites = new List<SpriteRenderer>();
    Pose[] live, held;
    (bool on, Sprite sprite)[] liveSprites, heldSprites;
    Animator anim; PlayerCombat combat; PlayerHurt hurt; SlideVisual slide; AndroidEnemy enemy;
    Transform[] parents;
    bool showingHeld;
    float nextPose;
    int lastState;

    void Start()   // after every Awake: the weapon and hand objects exist now
    {
        anim = GetComponentInChildren<Animator>();
        combat = GetComponent<PlayerCombat>();
        slide = GetComponent<SlideVisual>();
        hurt = GetComponent<PlayerHurt>();
        enemy = GetComponent<AndroidEnemy>();
        if (anim == null) { enabled = false; return; }
        foreach (var t in anim.GetComponentsInChildren<Transform>(true))
        {
            if (t == anim.transform || t == transform || t.name == "SlideSprite") continue;   // the slide art has its own 12 fps loop
            parts.Add(t);
            var sr = t.GetComponent<SpriteRenderer>(); if (sr != null) sprites.Add(sr);
        }
        parents = parts.ConvertAll(t => t.parent).ToArray();
        live = new Pose[parts.Count]; held = new Pose[parts.Count];
        liveSprites = new (bool, Sprite)[sprites.Count]; heldSprites = new (bool, Sprite)[sprites.Count];
    }

    void FixedUpdate() { Release(); }   // before AndroidEnemy checks its blades
    void Update() { Release(); }
    void OnDisable() { Release(); }
    void Release() { if (showingHeld) { Write(live, liveSprites); showingHeld = false; } }

    void LateUpdate()
    {
        if (!anim.enabled) { nextPose = 0f; return; }
        int state = State();
        float fps = CurrentFps;
        if (fps <= 0f) return;
        if (state != lastState || Time.time >= nextPose)
        {
            // stay on the beat; a new state starts a new beat
            nextPose = state != lastState || Time.time > nextPose + 1f / fps ? Time.time + 1f / fps : nextPose + 1f / fps;
            lastState = state;
            Read(held, heldSprites);
            return;     // the live pose is the one to show
        }
        Read(live, liveSprites);
        Write(held, heldSprites);
        showingHeld = true;
    }

    int State()
    {
        var s = anim.IsInTransition(0) ? anim.GetNextAnimatorStateInfo(0) : anim.GetCurrentAnimatorStateInfo(0);
        int h = s.fullPathHash;
        CurrentFps = !perMove ? fps : IsSlow(s) ? slowFps : fastFps;
        if (combat != null) h = h * 31 + combat.SwingCount;
        if (hurt != null) h = h * 31 + hurt.Hits;
        if (enemy != null) h = h * 31 + enemy.PosePhase;
        if (anim.IsInTransition(0)) h = ~h;     // refresh again when the blend is done: its first frame is still the old pose
        return h * 2 + (slide != null && slide.IsShowing ? 1 : 0);
    }

    bool IsSlow(AnimatorStateInfo s)
    {
        if (combat != null && combat.IsSwinging || hurt != null && hurt.Reacting) return false;    // these play on top of Idle or Walk
        foreach (var n in SlowStates) if (s.IsName(n)) return true;
        return false;
    }

    void Read(Pose[] to, (bool, Sprite)[] spr)
    {
        for (int i = 0; i < parts.Count; ++i)
            if (parts[i] != null) to[i] = new Pose { pos = parts[i].localPosition, rot = parts[i].localRotation, scale = parts[i].localScale };
        for (int i = 0; i < sprites.Count; ++i) if (sprites[i] != null) spr[i] = (sprites[i].enabled, sprites[i].sprite);
    }

    void Write(Pose[] from, (bool on, Sprite sprite)[] spr)
    {
        for (int i = 0; i < parts.Count; ++i)
        {
            if (parts[i] == null || parts[i].parent != parents[i]) continue;    // broke off
            parts[i].SetLocalPositionAndRotation(from[i].pos, from[i].rot);
            parts[i].localScale = from[i].scale;
        }
        for (int i = 0; i < sprites.Count; ++i) if (sprites[i] != null) { sprites[i].enabled = spr[i].on; if (sprites[i].sprite != spr[i].sprite) sprites[i].sprite = spr[i].sprite; }
    }
}
