// Generates the Android enemy's bone-keyframe clips (ArtSource/References/android_enemy_reference.md).
// Keys are sparse (one per key pose) so they stay easy to edit in the Animation Window.
// Existing clips are only rewritten through the "(overwrites)" menu.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

public static partial class AndroidClips   // the Sniper's clips and prefab: SniperSetup.cs
{
    const string PrefabPath = "Assets/Characters/Android/Android.prefab";
    const string ClipDir = "Assets/Characters/Android/Animations";

    // Attack timing (seconds): AndroidThrust, shared with the AI and the effects (hitbox on during [ThrustStart, HoldEnd])
    const float WindUpEnd = AndroidThrust.TelegraphStart, TelegraphEnd = AndroidThrust.ThrustStart, ThrustEnd = AndroidThrust.ThrustEnd,
                HoldEnd = AndroidThrust.HoldEnd, AttackLength = AndroidThrust.Length;

    // A key pose. Character faces +X; angles in degrees, +deg = counter-clockwise.
    //  dir:  absolute world direction of a bone (arms: the blade lies along the forearm bone).
    //  rot:  offset from the bind pose (local), e.g. chest +deg leans back, upper leg +deg swings forward,
    //        lower leg -deg bends the knee.
    //  Feet keep their bind world angle (flat on the floor). Ball joints (elbow/knee/ankle bones) turn half as much
    //  as the joint they sit on. The hip is lowered so the lower foot stays on the floor; bob/shift add to that.
    class Pose
    {
        public Dictionary<string, float> dir = new Dictionary<string, float>();
        public Dictionary<string, float> rot = new Dictionary<string, float>();
        public float bob, shift;
    }

    static Pose Rest() => new Pose();

    [MenuItem("Tools/Android/Generate Attack Clip (overwrites)")]
    public static string GenerateAttack()
    {
        // From the user's sketch (2026-11-27): wind-up = upper arm pulled back and down behind the body, forearm and
        // blade level, pointing forward; thrust = upper arm forward-down, forearm and blade forward-up.
        // Body follows fencing / reverse-punch mechanics: weight back on the wind-up; on the thrust the arm leads,
        // then the hips drive forward into a short lunge while the other arm pulls back.
        var windUp = new Pose { bob = 0f, shift = -0.06f };
        windUp.dir["arm_front_upper"] = -140f; windUp.dir["arm_front_lower"] = -12f;
        windUp.rot["chest"] = 4f; windUp.rot["waist"] = 1f; windUp.rot["neck_1"] = -6f; windUp.rot["head"] = -4f;
        windUp.dir["arm_rear_upper"] = -134f; windUp.dir["arm_rear_lower"] = -6f;   // both arms pull back together
        windUp.rot["leg_front_upper"] = 14f; windUp.rot["leg_front_lower"] = -22f;
        windUp.rot["leg_rear_upper"] = 10f; windUp.rot["leg_rear_lower"] = -22f;

        var telegraph = new Pose { bob = windUp.bob - 0.01f, shift = windUp.shift - 0.02f };   // held, a little more coil
        foreach (var kv in windUp.dir) telegraph.dir[kv.Key] = kv.Value;
        foreach (var kv in windUp.rot) telegraph.rot[kv.Key] = kv.Value;
        telegraph.dir["arm_front_upper"] = -146f; telegraph.dir["arm_rear_upper"] = -140f; telegraph.rot["chest"] = 6f;

        // Thrust after the MvC2 Wolverine claw thrusts (5MP lunge, Tornado Claw start; see the reference note): ONE
        // line of action from the rear foot through the hips, spine and head out along both straight arms. Elbows
        // fully extended, both blades parallel and level; deep lunge with the front shin near vertical and the rear
        // leg straight; the head goes forward with the torso instead of being pulled up.
        var thrust = new Pose { bob = 0f, shift = 0.22f };
        thrust.dir["arm_front_upper"] = 3f; thrust.dir["arm_front_lower"] = 3f;
        thrust.dir["arm_rear_upper"] = -1f; thrust.dir["arm_rear_lower"] = -1f;
        thrust.rot["hip"] = -20f; thrust.rot["waist"] = -14f; thrust.rot["chest"] = -16f;   // ~50 deg forward lean in total
        thrust.rot["neck_1"] = 14f; thrust.rot["head"] = 10f;
        thrust.dir["leg_front_upper"] = -35f; thrust.dir["leg_front_lower"] = -95f;
        thrust.dir["leg_rear_upper"] = -125f; thrust.dir["leg_rear_lower"] = -125f;

        var hold = new Pose { bob = thrust.bob - 0.01f, shift = thrust.shift + 0.02f };    // settles into the lunge
        foreach (var kv in thrust.dir) hold.dir[kv.Key] = kv.Value;
        foreach (var kv in thrust.rot) hold.rot[kv.Key] = kv.Value;
        hold.dir["arm_front_upper"] = 1f; hold.dir["arm_front_lower"] = 1f; hold.rot["chest"] = -17f;

        var keys = new (float t, Pose p)[]
        {
            (0f, Rest()), (WindUpEnd, windUp), (TelegraphEnd, telegraph), (ThrustEnd, thrust), (HoldEnd, hold), (AttackLength, Rest())
        };
        return MakeClip("Android_Attack", keys);
    }

    // ---- Android Elite (palette swap, same rig): the dash slash ----
    // User (2026-11-30): the start pose is the user's own Skinning Editor pose, copied from the Skinning Editor
    // (ArtSource/References/android_elite_reference.md, "Start pose"): the far arm points out, the chest leans ~12 deg
    // forward, the front knee is bent ~52 deg in a low ready stance. The rush is not posed: the rig is hidden and a red motion-blur streak (EliteDashFX) crosses in a
    // straight line through the player; she reappears past him standing composed with both blades swept down
    // behind, then settles into the idle.
    const string EliteDir = "Assets/Characters/AndroidElite/Animations", ElitePrefab = "Assets/Characters/AndroidElite/AndroidElite.prefab";

    // the user's pose: offsets from the bind pose (local degrees), read from the Skinning Editor copy (2026-11-30)
    static Pose UserStart()
    {
        var p = new Pose();
        p.rot["waist"] = -0.5f; p.rot["chest"] = -11.7f; p.rot["head"] = 4.2f;
        p.rot["arm_front_upper"] = 25.8f; p.rot["arm_front_lower"] = 6.7f;
        p.rot["arm_rear_upper"] = 71.4f; p.rot["arm_rear_lower"] = 8.3f;
        p.rot["leg_front_upper"] = 31.9f; p.rot["leg_front_lower"] = -52.4f; p.rot["foot_front"] = -11.4f;
        p.rot["leg_rear_upper"] = 2.4f; p.rot["leg_rear_lower"] = -11f; p.rot["foot_rear"] = 8.3f;
        return p;
    }

    [MenuItem("Tools/Android/Generate Elite Dash Slash Clip (overwrites)")]
    public static string GenerateEliteAttack()
    {
        var T = EliteDash.Times;
        var start = UserStart();

        // coil: held, the weight sinks a little onto the rear leg (the telegraph)
        var coil = UserStart(); coil.bob = -0.03f; coil.shift = -0.03f;
        coil.rot["chest"] = -14f; coil.rot["leg_rear_lower"] = -18f; coil.rot["leg_rear_upper"] = 6f;

        // the rush itself is not posed (user, 2026-11-30): the rig is hidden and EliteDashFX draws a red motion-blur
        // streak along the straight line through the player. She snaps from the coil to the landing pose.
        // through: she reappears past him standing composed (idle legs), both blades swept down and behind her;
        // the single-stroke ending, where the winner stands still past the opponent
        var through = new Pose { shift = 0.03f };
        through.dir["arm_rear_upper"] = -112f; through.dir["arm_rear_lower"] = -132f;
        through.dir["arm_front_upper"] = -116f; through.dir["arm_front_lower"] = -140f;
        through.rot["chest"] = 2f; through.rot["neck"] = 2f; through.rot["head"] = 5f;

        // poise: risen into the idle stance, chest open and chin up; held, then the idle
        var poise = new Pose { bob = 0.01f };
        poise.rot["chest"] = 3f; poise.rot["neck"] = 2f; poise.rot["head"] = 4f;
        poise.rot["arm_front_upper"] = -3f; poise.rot["arm_rear_upper"] = -3f;

        var keys = new (float t, Pose p)[]
        {
            (0f, Rest()), (T.Guard, start), (T.Coil, coil), (T.DashStart, coil), (T.DashEnd, through),
            (T.Poise, poise), (T.Length, Rest())
        };
        return MakeClip("AndroidElite_Attack", keys, clipDir: EliteDir, prefabPath: ElitePrefab);
    }

    // Idle: a machine at rest. 3 s loop; the chest rises on a slow inhale and settles on a faster exhale, the neck and
    // head follow a little later, the arms hang and lag behind the chest (reference note: Idle).
    [MenuItem("Tools/Android/Generate Idle Clip (overwrites)")]
    public static string GenerateIdle() => Idle("Android_Idle", ClipDir, PrefabPath);
    static string Idle(string name, string clipDir, string prefabPath)
    {
        const float T = 3f;
        float Breath(float p) => p < 0.45f ? Mathf.SmoothStep(0f, 1f, p / 0.45f) : Mathf.SmoothStep(1f, 0f, (p - 0.45f) / 0.55f);
        var keys = new List<(float, Pose)>();
        for (int i = 0; i <= 12; ++i)
        {
            float p = i / 12f, b = Breath(p), lag = Breath((p + 0.92f) % 1f);
            var k = new Pose { bob = 0.006f * b };
            k.rot["chest"] = 1.5f * b; k.rot["waist"] = 0.4f * b;
            k.rot["neck_1"] = -0.8f * lag; k.rot["head"] = -0.6f * lag;
            k.rot["arm_front_upper"] = -1.2f * lag; k.rot["arm_rear_upper"] = -1.2f * lag;
            keys.Add((p * T, k));
        }
        return MakeClip(name, keys.ToArray(), true, clipDir, prefabPath);
    }

    // Walk: a poised high-heel walk (user, 2026-11-27: narrow steps, "도도하게"), 1.0 s per cycle, in place (the AI
    // moves the body). The leg curves are the player's walk gait (PlayerDraftClips), with the hip swing cut to 55 %
    // (heels shorten the stride) and the swing-knee lift cut. The stance knee stays a little bent, the chest is
    // upright and slightly back, the chin is up and the arm swing is small. References: high-heel gait studies
    // (shorter stride, more stance knee flexion) and runway coaching (shoulders back, head level), in
    // ArtSource/References/android_enemy_reference.md. The solver keeps the lower foot on the floor (the bob).
    public const float WalkCycle = 1.0f;
    [MenuItem("Tools/Android/Generate Walk Clip (overwrites)")]
    public static string GenerateWalk() => Walk("Android_Walk", ClipDir, PrefabPath);
    static string Walk(string name, string clipDir, string prefabPath)
    {
        float[] hipK = { 0f, 26f, .12f, 20f, .3f, 6f, .5f, -12f, .6f, -8f, .75f, 14f, .9f, 28f };
        float[] kneeK = { 0f, 3f, .12f, 15f, .3f, 7f, .48f, 6f, .6f, 38f, .72f, 60f, .85f, 28f, .95f, 6f };
        float Wrap(float[] pv, float p)
        {
            p = ((p % 1f) + 1f) % 1f; int n = pv.Length / 2;
            for (int i = 0; i < n; ++i)
            {
                float t0 = pv[2 * i], v0 = pv[2 * i + 1];
                float t1 = i + 1 < n ? pv[2 * i + 2] : 1f + pv[0], v1 = i + 1 < n ? pv[2 * i + 3] : pv[1];
                float q = p < pv[0] ? p + 1f : p;
                if (q >= t0 && q <= t1) return Mathf.Lerp(v0, v1, Mathf.SmoothStep(0f, 1f, (q - t0) / (t1 - t0)));
            }
            return pv[1];
        }
        var keys = new List<(float, Pose)>();
        const int N = 16;
        for (int i = 0; i <= N; ++i)
        {
            float p = i / (float)N;
            var k = new Pose();
            float Knee(float q) => 4f + 0.6f * Wrap(kneeK, q);   // a soft stance knee, a low swing
            k.rot["leg_front_upper"] = 0.55f * Wrap(hipK, p); k.rot["leg_front_lower"] = -Knee(p);
            k.rot["leg_rear_upper"] = 0.55f * Wrap(hipK, p + 0.5f); k.rot["leg_rear_lower"] = -Knee(p + 0.5f);
            float swing = Mathf.Sin(p * Mathf.PI * 2f);   // the near arm swings with the far leg
            k.rot["arm_front_upper"] = -4f * swing; k.rot["arm_front_lower"] = 3f - 1.5f * swing;
            k.rot["arm_rear_upper"] = 4f * swing; k.rot["arm_rear_lower"] = 3f + 1.5f * swing;
            k.rot["hip"] = 1.5f * Mathf.Sin(p * Mathf.PI * 4f);   // a little pelvis rock per step
            k.rot["chest"] = 2f - 1.5f * Mathf.Sin(p * Mathf.PI * 4f); k.rot["neck_1"] = 2f; k.rot["head"] = 3f;   // upright, chin up
            keys.Add((p * WalkCycle, k));
        }
        return MakeClip(name, keys.ToArray(), true, clipDir, prefabPath);
    }

    // ground speed (u/s) at which the walk's planted foot does not slide, measured from the bind pose
    public static float WalkFootSpeed()
    {
        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>($"{ClipDir}/Android_Walk.anim");
        var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath));
        try
        {
            var foot = go.GetComponentsInChildren<Transform>(true).First(t => t.name == "foot_front");
            // front foot is planted from heel contact (0) to toe-off (~0.6): its backward travel over that time
            var m = go.GetComponentInChildren<Animator>().gameObject;
            clip.SampleAnimation(m, 0.05f * WalkCycle); float x0 = foot.position.x;
            clip.SampleAnimation(m, 0.45f * WalkCycle); float x1 = foot.position.x;
            return (x0 - x1) / (0.4f * WalkCycle);
        }
        finally { UnityEngine.Object.DestroyImmediate(go); }
    }

    const string ControllerPath = ClipDir + "/Android.controller";
    // GetComponent returns a "fake null" Unity object, so ?? would not add the component
    static T Need<T>(GameObject g) where T : Component { var c = g.GetComponent<T>(); return c != null ? c : g.AddComponent<T>(); }

    // Idle / Walk / Attack, driven by Speed, WalkRate and the Attack trigger. Replaces the controller at `path`.
    static UnityEditor.Animations.AnimatorController MakeController(string path, AnimationClip idle, AnimationClip walk, AnimationClip attack)
    {
        AssetDatabase.DeleteAsset(path);
        var ctrl = UnityEditor.Animations.AnimatorController.CreateAnimatorControllerAtPath(path);
        ctrl.AddParameter("Speed", AnimatorControllerParameterType.Float);
        ctrl.AddParameter("WalkRate", AnimatorControllerParameterType.Float);
        ctrl.AddParameter("Attack", AnimatorControllerParameterType.Trigger);
        var sm = ctrl.layers[0].stateMachine;
        var sIdle = sm.AddState("Idle"); sIdle.motion = idle;
        var sWalk = sm.AddState("Walk"); sWalk.motion = walk; sWalk.speedParameterActive = true; sWalk.speedParameter = "WalkRate";
        var sAtk = sm.AddState("Attack"); sAtk.motion = attack;
        sm.defaultState = sIdle;
        var t = sIdle.AddTransition(sWalk); t.hasExitTime = false; t.duration = 0.12f; t.AddCondition(UnityEditor.Animations.AnimatorConditionMode.Greater, 0.05f, "Speed");
        t = sWalk.AddTransition(sIdle); t.hasExitTime = false; t.duration = 0.15f; t.AddCondition(UnityEditor.Animations.AnimatorConditionMode.Less, 0.05f, "Speed");
        t = sm.AddAnyStateTransition(sAtk); t.hasExitTime = false; t.duration = 0.06f; t.canTransitionToSelf = false;
        t.AddCondition(UnityEditor.Animations.AnimatorConditionMode.If, 0f, "Attack");
        t = sAtk.AddTransition(sIdle); t.hasExitTime = true; t.exitTime = 1f; t.duration = 0.1f;
        return ctrl;
    }

    // Animator controller (Idle / Walk / Attack) on the prefab's Model, plus the enemy components on the prefab root.
    [MenuItem("Tools/Android/Set Up Enemy Prefab (controller, AI, physics)")]
    public static string SetUpEnemy()
    {
        var idle = AssetDatabase.LoadAssetAtPath<AnimationClip>($"{ClipDir}/Android_Idle.anim");
        var walk = AssetDatabase.LoadAssetAtPath<AnimationClip>($"{ClipDir}/Android_Walk.anim");
        var attack = AssetDatabase.LoadAssetAtPath<AnimationClip>($"{ClipDir}/Android_Attack.anim");
        var ctrl = MakeController(ControllerPath, idle, walk, attack);

        var root = PrefabUtility.LoadPrefabContents(PrefabPath);
        try
        {
            var model = root.transform.Find("Model");
            var anim = Need<Animator>(model.gameObject);
            anim.runtimeAnimatorController = ctrl;
            var rb = Need<Rigidbody2D>(root);
            rb.gravityScale = 3f; rb.freezeRotation = true; rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            var col = Need<CapsuleCollider2D>(root);
            col.size = new Vector2(0.55f, 2.7f); col.offset = new Vector2(0.12f, 1.37f);   // body column, feet at y = 0
            if (col.sharedMaterial == null) col.sharedMaterial = new PhysicsMaterial2D("AndroidNoFriction") { friction = 0f };
            if (root.GetComponent<AndroidEnemy>() == null) root.AddComponent<AndroidEnemy>();
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        AssetDatabase.SaveAssets();
        return "controller " + ControllerPath + " + Rigidbody2D, CapsuleCollider2D, AndroidEnemy on " + PrefabPath;
    }

    // Puts one Android in Assets/Scenes/Playground.unity, left of the low step (x -12.5), out of the player's sight
    // at the start (player at x -4): walk left and hop the step to meet it.
    [MenuItem("Tools/Android/Place Enemy In Playground")]
    public static string PlaceInPlayground()
    {
        var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Scenes/Playground.unity");
        foreach (var g in scene.GetRootGameObjects()) if (g.name == "Android") UnityEngine.Object.DestroyImmediate(g);
        var e = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath), scene);
        e.name = "Android";
        e.transform.position = new Vector3(-12.5f, 0.02f, 0f);
        e.GetComponent<AndroidEnemy>().patrolDistance = 2f;
        UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
        return "Android placed at x -12.5 in " + scene.path;
    }

    static string MakeClip(string name, (float t, Pose p)[] keys, bool loop = false, string clipDir = ClipDir, string prefabPath = PrefabPath)
    {
        Directory.CreateDirectory(clipDir);
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        try
        {
            // keyed relative to the Animator's object (the PSB "Model" child), not the prefab root
            var animRoot = go.GetComponentInChildren<Animator>() != null ? go.GetComponentInChildren<Animator>().transform : go.transform;
            var bones = animRoot.GetComponentsInChildren<Transform>(true).Where(t => t.GetComponent<SpriteRenderer>() == null && t != animRoot).ToList();
            var rest = bones.ToDictionary(b => b, b => (b.localRotation, b.localPosition));
            var solved = keys.Select(k => Solve(go.transform, bones, rest, k.p)).ToList();
            foreach (var b in bones) { b.localRotation = rest[b].localRotation; b.localPosition = rest[b].localPosition; }

            string path = $"{clipDir}/{name}.anim";
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            bool isNew = clip == null;
            if (isNew) clip = new AnimationClip { name = name, frameRate = 60 };
            clip.ClearCurves();
            foreach (var b in bones)
            {
                if (solved.All(s => Mathf.Abs(s.rot[b]) < 0.01f) && !(b.name == "hip")) continue;
                string bp = AnimationUtility.CalculateTransformPath(b, animRoot);
                Vector3 e = rest[b].localRotation.eulerAngles;
                Curve(clip, bp, "localEulerAnglesRaw.x", keys.Select(k => k.t), solved.Select(_ => e.x));
                Curve(clip, bp, "localEulerAnglesRaw.y", keys.Select(k => k.t), solved.Select(_ => e.y));
                Curve(clip, bp, "localEulerAnglesRaw.z", keys.Select(k => k.t), solved.Select(s => e.z + s.rot[b]));
                if (b.name == "hip")
                {
                    Vector3 lp = rest[b].localPosition;
                    Vector3 L(Vector2 w) => lp + b.parent.InverseTransformVector(new Vector3(w.x, w.y, 0));
                    Curve(clip, bp, "m_LocalPosition.x", keys.Select(k => k.t), solved.Select(s => L(s.hip).x));
                    Curve(clip, bp, "m_LocalPosition.y", keys.Select(k => k.t), solved.Select(s => L(s.hip).y));
                    Curve(clip, bp, "m_LocalPosition.z", keys.Select(k => k.t), solved.Select(_ => lp.z));
                }
            }
            var st = AnimationUtility.GetAnimationClipSettings(clip);
            st.loopTime = loop;
            AnimationUtility.SetAnimationClipSettings(clip, st);
            if (isNew) AssetDatabase.CreateAsset(clip, path); else EditorUtility.SetDirty(clip);
            AssetDatabase.SaveAssets();
            return $"{path}: {keys.Length} key poses, {clip.length:F2} s";
        }
        finally { UnityEngine.Object.DestroyImmediate(go); }
    }

    class Solved { public Dictionary<Transform, float> rot = new Dictionary<Transform, float>(); public Vector2 hip; }

    static float Ang(Vector3 v) => Mathf.Atan2(v.y, v.x) * Mathf.Rad2Deg;

    static Solved Solve(Transform root, List<Transform> bones, Dictionary<Transform, (Quaternion localRotation, Vector3 localPosition)> rest, Pose p)
    {
        foreach (var b in bones) { b.localRotation = rest[b].localRotation; b.localPosition = rest[b].localPosition; }
        Transform B(string n) => bones.FirstOrDefault(b => b.name == n);
        var restWorld = bones.ToDictionary(b => b, b => Ang(b.right));
        var footRest = new[] { "foot_front", "foot_rear" }.Select(B).Where(f => f != null).ToDictionary(f => f, f => f.position.y);

        // parents come first in the list, so world directions are solved top-down
        foreach (var b in bones)
        {
            if (p.dir.TryGetValue(b.name, out var d)) b.Rotate(0, 0, Mathf.DeltaAngle(Ang(b.right), d), Space.Self);
            else if (p.rot.TryGetValue(b.name, out var r)) b.localRotation = rest[b].localRotation * Quaternion.Euler(0, 0, r);
            else if (b.name.StartsWith("foot_")) b.Rotate(0, 0, Mathf.DeltaAngle(Ang(b.right), restWorld[b]), Space.Self);
        }
        float Local(Transform b) => b == null ? 0f : Mathf.DeltaAngle(rest[b].localRotation.eulerAngles.z, b.localEulerAngles.z);
        // ball joints turn half of their joint's bend
        void Half(string joint, string child) { var j = B(joint); if (j != null) j.localRotation = rest[j].localRotation * Quaternion.Euler(0, 0, 0.5f * Local(B(child))); }
        Half("elbow_front", "arm_front_lower"); Half("elbow_rear", "arm_rear_lower");
        Half("knee_front", "leg_front_lower"); Half("knee_rear", "leg_rear_lower");
        Half("ankle_front", "foot_front"); Half("ankle_rear", "foot_rear");

        // keep the lower foot on the floor
        float rise = footRest.Count > 0 ? footRest.Min(kv => kv.Key.position.y - kv.Value) : 0f;
        var s = new Solved { hip = new Vector2(p.shift, p.bob - rise) };
        foreach (var b in bones) s.rot[b] = Local(b);
        return s;
    }

    static void Curve(AnimationClip clip, string path, string prop, IEnumerable<float> times, IEnumerable<float> values)
    {
        var curve = new AnimationCurve(times.Zip(values, (t, v) => new Keyframe(t, v)).ToArray());
        for (int i = 0; i < curve.length; ++i)
        {
            AnimationUtility.SetKeyLeftTangentMode(curve, i, AnimationUtility.TangentMode.ClampedAuto);
            AnimationUtility.SetKeyRightTangentMode(curve, i, AnimationUtility.TangentMode.ClampedAuto);
        }
        AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(path, typeof(Transform), prop), curve);
    }
}
