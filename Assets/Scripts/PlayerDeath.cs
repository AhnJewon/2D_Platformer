using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.U2D;

// The player's side of a death scene. A mob's own finisher (e.g. AndroidExecution) drives it:
//   Begin()       takes control away: input, combat, physics and the Animator stop, so the mob poses the body
//   Pose(...)     poses the rig from its idle pose plus offsets (degrees, the rig's own convention: character faces +X,
//                 +deg = counter-clockwise; upper leg/arm +deg swings forward, lower leg -deg bends the knee)
//   Struggle(...) the kicking, grabbing and head thrashing of someone held up off the ground
//   SplitAtWaist  cuts the body in two where the torso meets the skirt: head, torso and arms are one half; the
//                 lower coat, skirt and legs the other. Each sprite goes with the side that carries most of its vertex
//                 weight (a sprite's bone list can name bones it has no weight on); bones of the other side that it
//                 does use are pinned where they are at the cut, on its own half
//   EndScene      fades the screen and restarts the level
// Each mob type has its own finisher; this component only knows the body.
public class PlayerDeath : MonoBehaviour
{
    public bool Dead { get; private set; }
    public Transform Model { get; private set; }

    Animator anim;
    Rigidbody2D rb;
    readonly Dictionary<string, Transform> bones = new Dictionary<string, Transform>();
    readonly Dictionary<Transform, Quaternion> idleRot = new Dictionary<Transform, Quaternion>();
    readonly Dictionary<Transform, Vector3> idlePos = new Dictionary<Transform, Vector3>();

    public Transform Bone(string n) => bones.TryGetValue(n, out var b) ? b : null;

    // wide, horrified eyes with a trembling pinpoint pupil (PlayerHurt.WideEyes); tremble in canvas px, 0 = a still stare
    public void Eyes(float tremble)
    {
        var hurt = GetComponent<PlayerHurt>();
        if (hurt != null) hurt.WideEyes(true, tremble);
    }

    public void Begin(float facing)
    {
        if (Dead) return;
        Dead = true;
        var pc = GetComponent<PlayerController2D>();
        anim = GetComponentInChildren<Animator>();
        Model = pc != null && pc.model != null ? pc.model : anim.transform;
        // everything that moves or poses the player stops (the Sprite Skins keep drawing)
        foreach (var mb in GetComponentsInChildren<MonoBehaviour>(true))
            if (mb != this && !(mb is UnityEngine.U2D.Animation.SpriteSkin)) mb.enabled = false;
        Time.timeScale = 1f;
        rb = GetComponent<Rigidbody2D>();
        if (rb != null) { rb.linearVelocity = Vector2.zero; rb.bodyType = RigidbodyType2D.Kinematic; }
        foreach (var c in GetComponents<Collider2D>()) c.enabled = false;
        var s = Model.localScale; s.x = Mathf.Abs(s.x) * facing; Model.localScale = s;
        foreach (var t in Model.GetComponentsInChildren<Transform>(true)) if (t.GetComponent<SpriteRenderer>() == null) bones[t.name] = t;
        // the swapped hand drawings (HandPoses) and the weapon in hand (PlayerCombat) are plain sprites under the Model
        // that those scripts move onto the hand bones every frame; with them off, attach them to the bones
        var held = new List<Transform>();
        foreach (Transform c in Model) if (c.name.StartsWith("HandPose_") || c.name == "Weapon") held.Add(c);
        foreach (var c in held)
        {
            var hand = Bone(c.name == "HandPose_Far" ? "arm_far_hand" : "arm_near_hand");
            if (hand != null) c.SetParent(hand, true);
        }
        // the idle pose is the base the offsets are added to
        var start = new Dictionary<Transform, (Quaternion, Vector3)>();
        foreach (var b in bones.Values) start[b] = (b.localRotation, b.localPosition);
        AnimationClip idle = null;
        if (anim != null && anim.runtimeAnimatorController != null)
            foreach (var c in anim.runtimeAnimatorController.animationClips) if (c.name.Contains("Idle")) { idle = c; break; }
        if (idle != null) idle.SampleAnimation(anim.gameObject, 0f);
        foreach (var b in bones.Values) { idleRot[b] = b.localRotation; idlePos[b] = b.localPosition; }
        foreach (var kv in start) { kv.Key.localRotation = kv.Value.Item1; kv.Key.localPosition = kv.Value.Item2; }
        if (anim != null) anim.enabled = false;
    }

    // idle pose + offsets, blended from the current pose by `weight` (0 keeps the current pose)
    public void Pose(Dictionary<string, float> offsets, float weight = 1f)
    {
        foreach (var kv in offsets)
        {
            var b = Bone(kv.Key);
            if (b == null || !idleRot.ContainsKey(b)) continue;
            var target = idleRot[b] * Quaternion.Euler(0f, 0f, kv.Value);
            b.localRotation = weight >= 1f ? target : Quaternion.Slerp(b.localRotation, target, weight);
        }
    }

    // held up off the ground (lying belly-down across the blades, the body level): legs kick out of phase, the arms
    // flail and grab, the head thrashes; the trunk stays straight so the body reads as a level line.
    // t: seconds since it started; strength 1 = full panic, fading to 0 as he weakens. Staggered timing and
    // different rates per limb so it never looks mechanical (animation reference: stagger, drag, follow-through).
    public Dictionary<string, float> Struggle(float t, float strength)
    {
        float W(float hz, float ph) => Mathf.Sin((t * hz + ph) * Mathf.PI * 2f);
        float kick = 34f * strength, grab = 28f * strength;
        return new Dictionary<string, float>
        {
            ["hip"] = 3f * strength * W(1.1f, 0.2f),
            ["spine"] = 5f * strength * W(1.7f, 0.0f),                   // straight: the body stays a level line
            ["neck"] = 5f * strength * W(2.3f, 0.35f),
            ["head"] = 14f * strength * W(1.9f, 0.6f),                   // thrashing
            ["leg_front_upper"] = 4f + kick * W(2.2f, 0.0f),
            ["leg_front_lower"] = -(8f + 32f * strength * Mathf.Max(0f, W(2.2f, 0.18f))),
            ["leg_rear_upper"] = -4f + kick * W(2.2f, 0.5f),
            ["leg_rear_lower"] = -(10f + 32f * strength * Mathf.Max(0f, W(2.2f, 0.68f))),
            ["arm_near_upper"] = 25f + 1.8f * grab * W(1.6f, 0.1f),      // flailing, grabbing at the blades
            ["arm_near_fore"] = 25f + 28f * strength * W(1.6f, 0.35f),
            ["arm_far_upper"] = 10f + 1.8f * grab * W(1.45f, 0.55f),
            ["arm_far_fore"] = 35f + 28f * strength * W(1.45f, 0.8f),
        };
    }

    // moves the whole player so that the given bone sits at `world` (e.g. the belly on the blade)
    public void Pin(Transform bone, Vector2 world)
    {
        Vector3 d = (Vector3)world - bone.position;
        transform.position += new Vector3(d.x, d.y, 0f);
    }

    public void SplitAtWaist(Vector2 upperVelocity, float upperSpin, Vector2 lowerVelocity, float lowerSpin, IEnumerable<Collider2D> ignore)
    {
        var spine = Bone("spine"); var hip = Bone("hip");
        if (spine == null || hip == null) return;
        // each piece's collider lies along its own body line (spine -> neck, hip -> feet) as the body is at the cut,
        // so a half lands lying down instead of standing on the end of an upright capsule
        var neckB = Bone("neck"); var footA = Bone("leg_front_lower"); var footB = Bone("leg_rear_lower");
        Vector2 upAxis = neckB != null ? (Vector2)(neckB.position - spine.position) : Vector2.up;
        Vector2 legs = footA != null && footB != null ? (Vector2)((footA.position + footB.position) * 0.5f) : (Vector2)hip.position + Vector2.down;
        Vector2 downAxis = legs - (Vector2)hip.position;
        var upper = Piece("Body_Upper", spine, new Vector2(0.5f, 1.0f), new Vector2(0f, 0.45f), upAxis);
        var lower = Piece("Body_Lower", hip, new Vector2(0.45f, 1.3f), new Vector2(0f, 0.55f), downAxis);
        spine.SetParent(upper.transform, true);
        hip.SetParent(lower.transform, true);
        var proxies = new Dictionary<(Transform, Transform), Transform>();
        Transform Proxy(Transform b, Transform onPiece)
        {
            if (proxies.TryGetValue((b, onPiece), out var p)) return p;
            p = new GameObject(b.name + "_at_cut").transform;
            p.SetParent(onPiece, false);
            p.SetPositionAndRotation(b.position, b.rotation);
            p.localScale = b.lossyScale;
            proxies[(b, onPiece)] = p;
            return p;
        }
        foreach (var r in Model.GetComponentsInChildren<SpriteRenderer>(true))
        {
            var sk = r.GetComponent<UnityEngine.U2D.Animation.SpriteSkin>();
            if (sk == null || sk.boneTransforms == null || sk.boneTransforms.Length == 0) continue;
            bool toUpper = UpperShare(r.sprite, sk.boneTransforms, spine) >= 0.5f;
            var piece = toUpper ? upper.transform : lower.transform;
            var arr = (Transform[])sk.boneTransforms.Clone();
            bool changed = false;
            for (int i = 0; i < arr.Length; ++i)
                if (arr[i] != null && arr[i].IsChildOf(spine) != toUpper) { arr[i] = Proxy(arr[i], piece); changed = true; }
            if (changed) sk.SetBoneTransforms(arr);
            r.transform.SetParent(piece, true); sk.SetRootBone(toUpper ? spine : hip);
        }
        // Corpse layer: the halves lie on the level and on each other only (never on the player, mobs or anything
        // spawned later), and freeze in place once they settle
        foreach (var p in new[] { upper, lower })
        {
            var c = p.GetComponent<Collider2D>();
            if (ignore != null) foreach (var o in ignore) if (o) Physics2D.IgnoreCollision(c, o);
            PhysicsLayers.MakeCorpse(p);
        }
        // from now on the arms hang limp from the upper half, swinging toward gravity. The legs keep their pose: pulled
        // straight down they made the lower half land standing up
        limp.Clear(); limpVel.Clear();
        foreach (var n in new[] { "arm_near_upper", "arm_near_fore", "arm_far_upper", "arm_far_fore" })
        { var b = Bone(n); if (b != null) { limp.Add(b); limpVel.Add(0f); } }
        limpStart = Time.time;
        var ur = upper.GetComponent<Rigidbody2D>(); ur.linearVelocity = upperVelocity; ur.angularVelocity = upperSpin;
        var lr = lower.GetComponent<Rigidbody2D>(); lr.linearVelocity = lowerVelocity; lr.angularVelocity = lowerSpin;
    }

    // share of a sprite's vertex weight on the spine side (spine and everything under it)
    static float UpperShare(Sprite sprite, Transform[] boneT, Transform spine)
    {
        if (sprite == null || !sprite.HasVertexAttribute(VertexAttribute.BlendWeight)) return 0f;
        var w = sprite.GetVertexAttribute<BoneWeight>(VertexAttribute.BlendWeight);
        float up = 0f, all = 0f;
        void Add(int i, float x) { if (x <= 0f || i < 0 || i >= boneT.Length || boneT[i] == null) return; all += x; if (boneT[i].IsChildOf(spine)) up += x; }
        foreach (var bw in w) { Add(bw.boneIndex0, bw.weight0); Add(bw.boneIndex1, bw.weight1); Add(bw.boneIndex2, bw.weight2); Add(bw.boneIndex3, bw.weight3); }
        return all > 0f ? up / all : 0f;
    }

    // limp limbs after the cut: each bone swings toward straight down on a damped spring (a cheap ragdoll), so the
    // arms and legs dangle and flop while the halves tumble instead of keeping the struggle pose
    readonly List<Transform> limp = new List<Transform>();
    readonly List<float> limpVel = new List<float>();
    float limpStart;
    public float limpStiffness = 55f, limpDamping = 7f, limpTime = 2.5f;

    void LateUpdate()
    {
        if (limp.Count == 0) return;
        float age = Time.time - limpStart;
        if (age > limpTime) return;
        float dt = Time.deltaTime, fade = 1f - Mathf.Clamp01((age - limpTime * 0.6f) / (limpTime * 0.4f));
        // the arms fall along the trunk (neck toward the waist) more than straight down, so once the upper half lies
        // on its side they lie beside it instead of hanging through the floor
        var neck = Bone("neck"); var spine = Bone("spine");
        Vector2 along = neck != null && spine != null ? ((Vector2)(spine.position - neck.position)).normalized : Vector2.down;
        Vector2 aim = (along * 0.75f + Vector2.down * 0.25f).normalized;
        float target = Mathf.Atan2(aim.y, aim.x) * Mathf.Rad2Deg;
        for (int i = 0; i < limp.Count; ++i)
        {
            var b = limp[i];
            Vector3 v = b.TransformVector(Vector3.right);
            float err = Mathf.DeltaAngle(Mathf.Atan2(v.y, v.x) * Mathf.Rad2Deg, target);
            limpVel[i] += (err * limpStiffness - limpVel[i] * limpDamping) * dt;
            float mirror = Mathf.Sign(b.lossyScale.x * b.lossyScale.y);
            b.localRotation *= Quaternion.Euler(0f, 0f, limpVel[i] * dt * fade * mirror);
        }
    }

    // a physics piece at `at`, its capsule (size along local x/y) running along `axis` from there
    GameObject Piece(string n, Transform at, Vector2 size, Vector2 offset, Vector2 axis)
    {
        var go = new GameObject(n);
        float a = axis.sqrMagnitude > 1e-6f ? Mathf.Atan2(axis.y, axis.x) * Mathf.Rad2Deg - 90f : 0f;   // local +Y = axis
        go.transform.SetPositionAndRotation(at.position, Quaternion.Euler(0f, 0f, a));
        var prb = go.AddComponent<Rigidbody2D>();
        prb.gravityScale = 3f; prb.angularDamping = 0.8f; prb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        var c = go.AddComponent<CapsuleCollider2D>();
        c.size = size; c.offset = offset;
        c.sharedMaterial = new PhysicsMaterial2D("BodyPiece") { friction = 0.8f, bounciness = 0.05f };
        return go;
    }

    // a burst of red droplets that fall and splat; `dir` biases the spray
    public static void Blood(Vector2 p, Vector2 dir, int count, float speed)
    {
        var go = new GameObject("Blood");
        go.transform.position = new Vector3(p.x, p.y, -0.04f);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main; main.duration = 0.2f; main.loop = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.9f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.4f, speed);
        main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.08f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.75f, 0.03f, 0.05f), new Color(0.45f, 0f, 0.02f));
        main.gravityModifier = 2.2f; main.stopAction = ParticleSystemStopAction.Destroy;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        var em = ps.emission; em.rateOverTime = 0; em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
        var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 35f; sh.radius = 0.05f;
        go.transform.rotation = Quaternion.LookRotation(new Vector3(dir.x, dir.y, 0f).normalized + new Vector3(0, 0, 0.0001f), Vector3.back);
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.material = new Material(Shader.Find("Sprites/Default")); r.sortingOrder = 58;
        ps.Play();
    }

    // fade to black and restart the level
    public void EndScene(float delay)
    {
        StartCoroutine(End(delay));
    }

    IEnumerator End(float delay)
    {
        yield return new WaitForSecondsRealtime(delay);
        var cam = Camera.main;
        var go = new GameObject("DeathFade");
        var sr = go.AddComponent<SpriteRenderer>();
        var tex = Texture2D.whiteTexture;
        sr.sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), tex.width);
        sr.sortingOrder = 1000;
        for (float t = 0f; t < 1.2f; t += Time.unscaledDeltaTime)
        {
            if (cam != null)
            {
                go.transform.position = cam.transform.position + new Vector3(0, 0, 1f);
                float h = cam.orthographicSize * 2.2f; go.transform.localScale = new Vector3(h * cam.aspect, h, 1f);
            }
            sr.color = new Color(0.05f, 0f, 0f, Mathf.Clamp01(t / 1.2f));
            yield return null;
        }
        Time.timeScale = 1f;
        var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
#if UNITY_EDITOR
        UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(scene.path, new UnityEngine.SceneManagement.LoadSceneParameters(UnityEngine.SceneManagement.LoadSceneMode.Single));
#else
        UnityEngine.SceneManagement.SceneManager.LoadScene(scene.buildIndex);
#endif
    }
}
