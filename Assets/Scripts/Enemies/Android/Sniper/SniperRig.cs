using UnityEngine;

// The Sniper's rifle and everything that holds it, posed by code on top of the Animator's clip:
//   - the rifle sits with its butt at the near shoulder, low and pointing down when she walks, raised to the aim line
//     during a shot (AndroidEnemy.AimAt); both arms reach for it (two-bone IK)
//   - the laser sight: thin while she follows the player, bright once the line is locked
//   - the kick, the muzzle flash and the bolt (Projectile)
//   - ponytail, side locks and antennas trail behind her movement
// All angles are in the Model's own space (she faces +X, +deg = counter-clockwise), so facing left needs no special case.
[DefaultExecutionOrder(-30)]   // LateUpdate after the Animator, before PoseStepper (-20) holds the pose
public class SniperRig : MonoBehaviour
{
    public Sprite rifleSprite, boltSprite, flashSprite;
    [Header("Rifle, in units from its butt (the sprite's pivot)")]
    public Vector2 grip = new Vector2(0.424f, 0.018f);
    public Vector2 support = new Vector2(0.85f, -0.109f);
    public Vector2 muzzle = new Vector2(1.788f, 0.028f);
    [Header("Butt at the shoulder, in units from the chest joint")]
    public Vector2 buttLow = new Vector2(-0.15f, 0.075f);
    public Vector2 buttAim = new Vector2(-0.17f, 0.245f);
    public float lowAngle = -38f, maxAngle = 50f;
    public float gripHand = -38f, supportHand = 18f;     // hand directions relative to the barrel
    [Header("Kick")]
    public float kickBack = 0.14f, kickAngle = 6f;
    [Header("Laser")]
    public Color aimColor = new Color(1f, 0.1f, 0.12f, 0.45f), lockColor = new Color(1f, 0.35f, 0.3f, 0.95f);
    public float aimWidth = 0.02f, lockWidth = 0.05f;

    AndroidEnemy enemy;
    Animator anim;
    Transform model, chest, rifle;
    Vector2 buttLowLocal, buttAimLocal;
    struct Arm { public Transform upper, lower, hand, elbow; public float l1, l2; public Quaternion lowerRest, elbowRest; }
    Arm front, rear;
    float angle, raise, firedAt = -10f;
    LineRenderer laser;

    class Sway { public Transform bone; public Quaternion rest; public float amount, lag, vel, value, phase; }
    readonly System.Collections.Generic.List<Sway> sways = new System.Collections.Generic.List<Sway>();
    float lastX;

    public Vector2 Shoulder => chest != null ? (Vector2)chest.TransformPoint(buttAimLocal) : (Vector2)transform.position + Vector2.up * 1.9f;
    public Transform Rifle => rifle;
    public Vector2 Muzzle => rifle.TransformPoint(muzzle);
    public Vector2 Barrel => ((Vector2)rifle.TransformVector(Vector3.right)).normalized;

    // called by AndroidEnemy.Awake, in the bind pose
    public void Build(Transform modelRoot)
    {
        model = modelRoot;
        enemy = GetComponent<AndroidEnemy>();
        anim = GetComponentInChildren<Animator>();
        var b = RigBones.Map(model, bonesOnly: true);
        chest = b.Get("chest");
        buttLowLocal = chest.InverseTransformPoint(chest.position + model.TransformVector(buttLow));
        buttAimLocal = chest.InverseTransformPoint(chest.position + model.TransformVector(buttAim));
        front = MakeArm(b.Get("arm_front_upper"), b.Get("arm_front_lower"), b.Get("hand_front"), b.Get("elbow_front"));
        rear = MakeArm(b.Get("arm_rear_upper"), b.Get("arm_rear_lower"), b.Get("hand_rear"), b.Get("elbow_rear"));
        angle = lowAngle;

        // drawn over the body and legs, under the head and the near arm. A respawn copy already has one
        var old = chest.Find("Rifle");
        if (old != null) rifle = old;
        else
        {
            rifle = new GameObject("Rifle").transform;
            rifle.SetParent(chest, false);
            var sr = rifle.gameObject.AddComponent<SpriteRenderer>();
            sr.sprite = rifleSprite;
            foreach (var r in model.GetComponentsInChildren<SpriteRenderer>(true))
                if (r.name == "front_leg_upper") { sr.sortingLayerID = r.sortingLayerID; sr.sortingOrder = r.sortingOrder; }
        }
        rifle.localPosition = new Vector3(buttLowLocal.x, buttLowLocal.y, -0.01f);

        AddSway(b, "ponytail_2", 5f, 6f, 0f); AddSway(b, "ponytail_3", 7f, 9f, 0.6f); AddSway(b, "ponytail_4", 9f, 12f, 1.2f);
        AddSway(b, "side_2", 2f, 4f, 0.3f); AddSway(b, "far_2", 2f, 4f, 0.5f);
        AddSway(b, "antenna_front", 0.6f, 1.2f, 0.2f); AddSway(b, "antenna_rear", 0.6f, 1.2f, 0.9f);
        lastX = transform.position.x;
    }

    static Arm MakeArm(Transform u, Transform l, Transform h, Transform e) => new Arm
    {
        upper = u, lower = l, hand = h, elbow = e,
        lowerRest = l != null ? l.localRotation : Quaternion.identity, elbowRest = e != null ? e.localRotation : Quaternion.identity,
        l1 = u != null && l != null ? Vector2.Distance(u.position, l.position) : 0f,
        l2 = l != null && h != null ? Vector2.Distance(l.position, h.position) : 0f,
    };

    void AddSway(System.Collections.Generic.Dictionary<string, Transform> b, string n, float amount, float lag, float phase)
    {
        var t = b.Get(n);
        if (t != null) sways.Add(new Sway { bone = t, rest = t.localRotation, amount = amount, lag = lag, phase = phase });
    }

    // the barrel's direction toward a world point; kept inside +-maxAngle
    public void AimAt(Vector2 world)
    {
        Vector2 d = model.InverseTransformVector((Vector3)(world - Shoulder));
        float want = Mathf.Clamp(Mathf.Atan2(d.y, Mathf.Max(d.x, 0.01f)) * Mathf.Rad2Deg, -maxAngle, maxAngle);
        aimAngle = Mathf.MoveTowardsAngle(aimAngle, want, 140f * Time.fixedDeltaTime);
    }
    float aimAngle;

    public void Fire(AndroidEnemy shooter)
    {
        firedAt = Time.time;
        Pose();   // the live line, not a held pose
        Vector2 at = Muzzle, dir = Barrel;
        // the rifle may reach through a wall she stands against: start at the shoulder side of it
        float room = shooter.LaserLength(Shoulder, dir, muzzle.x);
        if (room < muzzle.x) at = Shoulder + dir * Mathf.Max(0f, room - 0.05f);
        var bolt = Projectile.Spawn(boltSprite, flashSprite, at, dir, shooter.shotSpeed, shooter.shotDamage, shooter.shotKnockback, shooter.shotReach, gameObject);
        bolt.enemyShot = true;
        bolt.onPlayer = v => shooter != null && shooter.SniperKill(v, dir);
        if (flashSprite != null)
        {
            var f = new GameObject("MuzzleFlash");
            f.transform.SetParent(rifle, false);   // stays on the muzzle through the kick
            f.transform.localPosition = rifle.InverseTransformPoint(at) + new Vector3(0f, 0f, -0.02f);
            var sr = f.AddComponent<SpriteRenderer>(); sr.sprite = flashSprite; sr.sortingOrder = 46;
            f.AddComponent<FlashFade>().Init(0.08f, 1f, 1.5f);
        }
        CameraFollow2D.Shake(0.08f, 0.1f);
    }

    void LateUpdate()
    {
        if (model == null || chest == null || rifle == null) return;
        if (anim == null || !anim.enabled) { if (laser != null) laser.enabled = false; enabled = false; return; }   // broken apart
        float t = enemy.AttackTime;
        bool up = t >= 0f && t < SniperShot.RecoilEnd + 0.2f;
        raise = Mathf.MoveTowards(raise, up ? 1f : 0f, Time.deltaTime / SniperShot.RaiseEnd);
        if (t < 0f && raise <= 0f) aimAngle = 0f;
        Pose();
        Trail();
        Laser(t);
    }

    void Pose()
    {
        float k = raise * raise * (3f - 2f * raise);
        float since = Time.time - firedAt, kick = since < 0.25f ? Mathf.Pow(1f - since / 0.25f, 2f) : 0f;
        // from the frame of the shot on; the bolt itself leaves along the unkicked line
        if (since <= 0f) kick = 0f;
        angle = Mathf.Lerp(lowAngle, aimAngle, k);
        Vector2 butt = Vector2.Lerp(buttLowLocal, buttAimLocal, k);
        Vector3 p = chest.TransformPoint(butt);
        float a = angle + kickAngle * kick;
        p -= model.TransformVector(Quaternion.Euler(0, 0, angle) * Vector3.right * kickBack * kick);
        rifle.position = new Vector3(p.x, p.y, chest.position.z - 0.01f);
        SetAngle(rifle, a);
        Reach(front, rifle.TransformPoint(grip), a + gripHand);
        Reach(rear, rifle.TransformPoint(support), a + supportHand);
    }

    void SetAngle(Transform t, float modelAngle)
    {
        // the parent's direction read through the model, so a mirrored model needs nothing extra
        Vector2 px = model.InverseTransformVector(t.parent.TransformVector(Vector3.right));
        t.localRotation = Quaternion.Euler(0, 0, modelAngle - Mathf.Atan2(px.y, px.x) * Mathf.Rad2Deg);
    }

    // shoulder and elbow so the wrist lands on the target, elbow hanging down
    void Reach(Arm arm, Vector3 target, float handAngle)
    {
        if (arm.upper == null || arm.lower == null || !arm.upper.IsChildOf(model)) return;   // lost arm
        Vector2 d = model.InverseTransformVector(target - arm.upper.position);
        float dist = Mathf.Clamp(d.magnitude, Mathf.Abs(arm.l1 - arm.l2) + 0.01f, arm.l1 + arm.l2 - 0.005f);
        float bend = Mathf.Acos(Mathf.Clamp((arm.l1 * arm.l1 + dist * dist - arm.l2 * arm.l2) / (2f * arm.l1 * dist), -1f, 1f)) * Mathf.Rad2Deg;
        SetAngle(arm.upper, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg - bend);
        Vector2 e = model.InverseTransformVector(target - arm.lower.position);
        SetAngle(arm.lower, Mathf.Atan2(e.y, e.x) * Mathf.Rad2Deg);
        if (arm.hand != null) SetAngle(arm.hand, handAngle);
        // the elbow joint turns half as much as the arm bends, as the clips do with knees and ankles
        if (arm.elbow != null) arm.elbow.localRotation = arm.elbowRest * Quaternion.Slerp(Quaternion.identity, Quaternion.Inverse(arm.lowerRest) * arm.lower.localRotation, 0.5f);
    }

    // springs: the hair swings against her movement and settles; a slow breath of its own at rest
    void Trail()
    {
        float dt = Mathf.Min(Time.deltaTime, 0.05f);
        if (dt <= 0f) return;
        float v = (transform.position.x - lastX) / dt * Mathf.Sign(model.localScale.x);
        lastX = transform.position.x;
        foreach (var s in sways)
        {
            if (s.bone == null || !s.bone.IsChildOf(model)) continue;   // went with a lost head
            float want = s.amount * 0.4f * Mathf.Sin(Time.time * 1.7f - s.phase) - Mathf.Clamp(v, -4f, 4f) * s.lag * 0.35f;
            s.vel += ((want - s.value) * 60f - s.vel * 7f) * dt;
            s.value = Mathf.Clamp(s.value + s.vel * dt, -30f, 30f);
            s.bone.localRotation = s.rest * Quaternion.Euler(0, 0, s.value);
        }
    }

    void Laser(float t)
    {
        bool on = t >= SniperShot.RaiseEnd && t < SniperShot.Fire;
        if (laser == null)
        {
            if (!on) return;
            var go = new GameObject("LaserSight");
            go.transform.SetParent(transform, false);
            laser = go.AddComponent<LineRenderer>();
            laser.sharedMaterial = FxKit.SharedUnlit; laser.useWorldSpace = true; laser.positionCount = 2; laser.sortingOrder = 40;
        }
        laser.enabled = on;
        if (!on) return;
        bool locked = t >= SniperShot.Lock;
        Vector2 from = Muzzle, dir = Barrel;
        // measured from the shoulder, so a wall right in front of the barrel stops it too
        float len = enemy.LaserLength(Shoulder, dir, enemy.shotReach + muzzle.x) - muzzle.x;
        if (len <= 0f) { laser.enabled = false; return; }
        laser.SetPosition(0, new Vector3(from.x, from.y, -0.02f));
        laser.SetPosition(1, new Vector3(from.x + dir.x * len, from.y + dir.y * len, -0.02f));
        laser.startWidth = laser.endWidth = locked ? lockWidth : aimWidth;
        var c = locked ? lockColor : aimColor;
        laser.startColor = c; c.a *= 0.6f; laser.endColor = c;
    }

    void OnDisable() { if (laser != null) laser.enabled = false; }
}
