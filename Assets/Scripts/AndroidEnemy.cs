using UnityEngine;

// Melee grunt AI for the Android enemy (Assets/Characters/Android/Android.prefab).
//   Patrol: walks back and forth around its spawn point, turning at walls, ledges and the patrol limits.
//   Chase:  when the player is in sight (in range and at about the same height) it walks at him faster.
//   Attack: in range and off cooldown -> the thrust (Android_Attack): wind-up and a held telegraph, then a short lunge
//           (AndroidAttackFX.LungeOffset) while both blades are checked against the player (one hit per attack).
//   Hurt:   the player's hits (IDamageable) stagger it, tint it red and push it back; a hit during the wind-up cancels
//           the attack.
//   Finisher: a thrust that would kill the player plays AndroidExecution instead (impale, lift, cut in two).
//   Damage: with dismemberAt of its health left (20 %) the head or one arm (random) breaks off and falls as a physics piece;
//           the rest keeps fighting. At 0 it breaks apart (AndroidBreakFX: flash, electric arcs, small pops, smoke) and
//           every body part flies off as dark debris. For testing a fresh copy comes back at the spawn point.
// Animator (Model): Speed, WalkRate (walk clip playback rate = speed / foot speed), Attack (trigger).
[RequireComponent(typeof(Rigidbody2D))]
public class AndroidEnemy : MonoBehaviour, IDamageable
{
    [Header("Movement")]
    public float walkFootSpeed = 1.16f;   // Android_Walk's foot speed (AndroidClips.WalkFootSpeed): no sliding at rate 1
    public float patrolSpeed = 1.16f;
    public float chaseSpeed = 1.9f;
    public float patrolDistance = 3f;
    public float patrolPause = 0.8f;
    public float stepHop = 6.8f;          // up-speed for hopping onto a low step (< 0.9 high)

    [Header("Senses")]
    public float sightRange = 7f;
    public float loseRange = 10f;
    public float sightHeight = 2f;

    [Header("Attack")]
    public float attackRange = 2.1f;      // body to body; blades + lunge reach about 2.6
    public float attackCooldown = 1.3f;
    public float damage = 15f;

    [Header("Health")]
    public float maxHealth = 60f;
    public float health;
    public float staggerTime = 0.3f;
    public float knockback = 2.5f;
    public bool respawn = true;
    public float respawnDelay = 3f;

    [Header("Break apart")]
    [Range(0f, 1f)] public float dismemberAt = 0.2f;   // health fraction left when the head or an arm comes off (20 %)
    public Color debrisColor = new Color(0.45f, 0.45f, 0.5f);
    public float debrisLife = 6f;     // seconds the debris lies there before it fades
    public float debrisFade = 1.5f;

    enum State { Patrol, Chase, Attack, Hurt, Dead, Execute }
    State state = State.Patrol;

    Rigidbody2D rb;
    Collider2D body;
    Animator anim;
    Transform model, player, frontBone, rearBone;
    AndroidAttackFX fx;
    SpriteRenderer[] renderers;
    Vector3 spawn;
    float facing = 1f, stateTime, cooldownUntil, pauseUntil, tintUntil;
    bool attackHit, dismembered;
    readonly System.Collections.Generic.List<GameObject> pieces = new System.Collections.Generic.List<GameObject>();
    readonly System.Collections.Generic.List<SpriteRenderer> lostRenderers = new System.Collections.Generic.List<SpriteRenderer>();
    GameObject lostPiece;
    float lostTime;
    GameObject template;                       // inactive copy made at the start, activated as the respawn
    readonly System.Collections.Generic.List<Collider2D> playerCols = new System.Collections.Generic.List<Collider2D>();
    static PhysicsMaterial2D s_DebrisMat;
    // debris only lies on the level: living Androids walk through it and their rays ignore it
    static readonly System.Collections.Generic.List<Collider2D> s_Debris = new System.Collections.Generic.List<Collider2D>();

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        rb.freezeRotation = true;
        rb.mass = 4f;   // heavier than the player: walking into it does not shove it around
        rb.interpolation = RigidbodyInterpolation2D.Interpolate;
        body = GetComponent<Collider2D>();
        anim = GetComponentInChildren<Animator>();
        model = anim != null ? anim.transform : transform;
        fx = GetComponent<AndroidAttackFX>();
        renderers = model.GetComponentsInChildren<SpriteRenderer>(true);
        foreach (var t in model.GetComponentsInChildren<Transform>(true))
        {
            if (t.name == "arm_front_lower") frontBone = t;
            if (t.name == "arm_rear_lower") rearBone = t;
        }
        spawn = transform.position;
        health = maxHealth;
        PhysicsLayers.MakeActor(this);   // debris (Corpse layer) never touches it
    }

    void Start()
    {
        if (respawn)
        {
            // an untouched copy, made before any damage (inactive, so it does not run until it is the respawn).
            // First: switching the object off and on resets this collider's IgnoreCollision pairs.
            gameObject.SetActive(false);
            template = Instantiate(gameObject, spawn, transform.rotation);
            template.name = name;
            gameObject.SetActive(true);
        }
        var pc = FindFirstObjectByType<PlayerController2D>();
        if (pc != null)
        {
            player = pc.transform;
            // the body blocks the player; he passes through it while dashing or sliding (PlayerController2D)
            foreach (var pcol in pc.GetComponentsInChildren<Collider2D>()) playerCols.Add(pcol);
        }
        MobBodies.Add(body);
        s_Debris.RemoveAll(c => c == null);
    }

    void Enter(State s) { state = s; stateTime = 0f; }

    void FixedUpdate()
    {
        stateTime += Time.fixedDeltaTime;
        float vx = 0f;
        switch (state)
        {
            case State.Patrol: vx = Patrol(); break;
            case State.Chase: vx = Chase(); break;
            case State.Attack: vx = Attack(); break;
            case State.Hurt:
                vx = rb.linearVelocity.x * 0.85f;
                if (stateTime >= staggerTime) Enter(State.Chase);
                break;
            case State.Dead: vx = 0f; Dead(); break;
            case State.Execute: vx = 0f; break;
        }
        rb.linearVelocity = new Vector2(vx, rb.linearVelocity.y);
    }

    void Update()
    {
        if (anim != null)
        {
            float speed = state == State.Attack || state == State.Dead || state == State.Execute ? 0f : Mathf.Abs(rb.linearVelocity.x);
            anim.SetFloat("Speed", speed);
            anim.SetFloat("WalkRate", Mathf.Max(0.5f, speed / walkFootSpeed));
        }
        var s = model.localScale; s.x = Mathf.Abs(s.x) * facing; model.localScale = s;
        if (state != State.Dead)
        {
            var c = Time.time < tintUntil ? new Color(1f, 0.55f, 0.55f) : Color.white;
            foreach (var r in renderers) r.color = c;
            if (lostRenderers.Count > 0)
            {
                // the lost limb cools to debris, lies there, fades and is removed
                float age = Time.time - lostTime;
                var d = Color.Lerp(new Color(1f, 0.7f, 0.55f), debrisColor, Mathf.Clamp01(age / 0.8f));
                d.a = 1f - Mathf.Clamp01((age - debrisLife) / debrisFade);
                foreach (var r in lostRenderers) if (r) r.color = d;
                if (age >= debrisLife + debrisFade)
                {
                    foreach (var r in lostRenderers) if (r) r.enabled = false;
                    lostRenderers.Clear();
                    if (lostPiece) { s_Debris.Remove(lostPiece.GetComponent<Collider2D>()); Destroy(lostPiece); }
                }
            }
        }
    }

    bool PlayerInSight(float range)
    {
        if (player == null) return false;
        var pd = player.GetComponent<PlayerDeath>();
        if (pd != null && pd.Dead) return false;   // nothing left to chase
        Vector2 d = player.position - transform.position;
        return Mathf.Abs(d.x) <= range && Mathf.Abs(d.y) <= sightHeight;
    }

    // a wall or low platform ahead (chest and head height), or a drop of more than 1 unit ahead
    bool Blocked(float dir)
    {
        Vector2 p = transform.position;
        foreach (float h in new[] { 1.0f, 1.6f, 2.6f })   // below 1.0 is a step it hops up (StepUp)
            if (Hit(p + new Vector2(0f, h), new Vector2(dir, 0f), 0.6f)) return true;
        return !Hit(p + new Vector2(dir * 0.6f, 0.3f), Vector2.down, 1.3f);   // steps down up to 1 unit, not into a gap
    }

    // rays start inside its own capsule, so look past it (and past the player and triggers) for level geometry
    readonly RaycastHit2D[] rayHits = new RaycastHit2D[6];
    bool Hit(Vector2 origin, Vector2 dir, float dist)
    {
        int n = Physics2D.Raycast(origin, dir, ContactFilter2D.noFilter, rayHits, dist);
        for (int i = 0; i < n; ++i)
        {
            var c = rayHits[i].collider;
            if (c == body || c.isTrigger || c.attachedRigidbody == rb || s_Debris.Contains(c) || PhysicsLayers.IsCorpse(c) || c.GetComponentInParent<PlayerController2D>() != null) continue;
            return true;
        }
        return false;
    }

    // a low step ahead (under knee height, nothing above it): hop up onto it
    void StepUp(float dir)
    {
        Vector2 p = transform.position;
        bool grounded = Hit(p + new Vector2(0f, 0.1f), Vector2.down, 0.2f);
        if (!grounded || rb.linearVelocity.y > 0.1f) return;
        bool low = Hit(p + new Vector2(0f, 0.25f), new Vector2(dir, 0f), 0.6f);
        bool high = Hit(p + new Vector2(0f, 0.95f), new Vector2(dir, 0f), 0.6f);
        if (low && !high) rb.linearVelocity = new Vector2(rb.linearVelocity.x, stepHop);
    }

    float Patrol()
    {
        if (PlayerInSight(sightRange)) { Enter(State.Chase); return 0f; }
        if (Time.time < pauseUntil) return 0f;
        float offset = transform.position.x - spawn.x;
        if ((facing > 0f && offset > patrolDistance) || (facing < 0f && offset < -patrolDistance) || Blocked(facing))
        {
            facing = -facing; pauseUntil = Time.time + patrolPause;
            return 0f;
        }
        StepUp(facing);
        return facing * patrolSpeed;
    }

    float Chase()
    {
        if (!PlayerInSight(loseRange)) { Enter(State.Patrol); return 0f; }
        float dx = player.position.x - transform.position.x;
        if (Mathf.Abs(dx) > 0.05f) facing = Mathf.Sign(dx);
        if (Mathf.Abs(dx) <= attackRange)
        {
            if (Time.time >= cooldownUntil) StartAttack();
            return 0f;
        }
        if (Blocked(facing)) return 0f;
        StepUp(facing);
        return facing * chaseSpeed;
    }

    void StartAttack()
    {
        Enter(State.Attack);
        attackHit = false;
        if (anim != null) anim.SetTrigger("Attack");
        if (fx != null) fx.Play();
    }

    float Attack()
    {
        float t = stateTime, dt = Time.fixedDeltaTime;
        // the lunge: the clip stays in place, the body slides forward along the same curve the effect uses
        float vx = facing * (AndroidAttackFX.LungeOffset(t) - AndroidAttackFX.LungeOffset(t - dt)) / dt;
        if (vx != 0f && Blocked(facing)) vx = 0f;
        if (!attackHit && t >= AndroidAttackFX.ThrustStart && t <= AndroidAttackFX.HoldEnd)
            attackHit = (Attached(frontBone) && BladeHit(frontBone, fx != null ? fx.frontTip : new Vector2(1.843f, -0.301f)))
                     || (Attached(rearBone) && BladeHit(rearBone, fx != null ? fx.rearTip : new Vector2(1.693f, 0.066f)));
        if (t >= AndroidAttackFX.Length)
        {
            cooldownUntil = Time.time + attackCooldown;
            Enter(State.Chase);
        }
        return vx;
    }

    readonly RaycastHit2D[] bladeHits = new RaycastHit2D[8];
    bool BladeHit(Transform bone, Vector2 tip)
    {
        if (bone == null) return false;
        Vector2 a = bone.position, b = bone.TransformPoint(tip);
        int n = Physics2D.Linecast(a, b, ContactFilter2D.noFilter, bladeHits);
        for (int i = 0; i < n; ++i)
        {
            var c = bladeHits[i].collider;
            if (c == body || c.attachedRigidbody == rb) continue;
            // only the player: training dummies and other mobs in the way are not its targets
            var target = c.GetComponentInParent<PlayerHurt>();
            if (target == null) continue;
            // a killing thrust on the player becomes the finisher
            var execution = GetComponent<AndroidExecution>();
            if (execution != null && !target.Invincible && target.health > 0f && target.health - damage <= 0f)
            {
                Enter(State.Execute);
                execution.Begin(target, facing);
                return true;
            }
            target.TakeHit(damage, new Vector2(facing, 0f), bladeHits[i].point);
            return true;
        }
        return false;
    }

    public void TakeHit(float dmg, Vector2 dir, Vector2 point)
    {
        if (state == State.Dead || state == State.Execute) return;
        health -= dmg;
        tintUntil = Time.time + 0.1f;
        if (health <= 0f) { Die(); return; }
        if (!dismembered && health <= maxHealth * dismemberAt) Dismember(dir);
        // committed once the blades drive forward; earlier the hit cancels the attack
        bool committed = state == State.Attack && stateTime >= AndroidAttackFX.ThrustStart;
        if (committed) return;
        if (state == State.Attack) CancelAttack();
        float sx = Mathf.Abs(dir.x) > 0.01f ? Mathf.Sign(dir.x) : Mathf.Sign(transform.position.x - point.x);
        Enter(State.Hurt);
        rb.linearVelocity = new Vector2(sx * knockback, rb.linearVelocity.y);
        if (player != null) facing = Mathf.Sign(player.position.x - transform.position.x);
    }

    void CancelAttack()
    {
        if (fx != null) fx.Hide();
        if (anim != null) { anim.ResetTrigger("Attack"); anim.Play("Idle", 0, 0f); }
        cooldownUntil = Time.time + attackCooldown * 0.5f;
    }

    public void ExecutionDone() { if (state == State.Execute) Enter(State.Patrol); }

    bool Attached(Transform bone) => bone != null && bone.IsChildOf(model);

    Transform Bone(string n)
    {
        foreach (var t in model.GetComponentsInChildren<Transform>(true)) if (t.name == n) return t;
        return null;
    }

    // the head or one arm breaks off (random) and falls; the rest keeps fighting
    void Dismember(Vector2 hitDir)
    {
        dismembered = true;
        var options = new System.Collections.Generic.List<Transform>();
        foreach (var n in new[] { "head", "arm_front_upper", "arm_rear_upper" }) { var b = Bone(n); if (b != null) options.Add(b); }
        if (options.Count == 0) return;
        var bone = options[Random.Range(0, options.Count)];
        var info = anim != null ? anim.GetCurrentAnimatorStateInfo(0) : default;
        float away = Mathf.Abs(hitDir.x) > 0.01f ? Mathf.Sign(hitDir.x) : -facing;
        Detach(bone, new Vector2(away * Random.Range(1.5f, 3f), Random.Range(3.5f, 5.5f)), Random.Range(-500f, 500f));
        if (fx != null) fx.PartsLost(bone);
        lostPiece = pieces[pieces.Count - 1]; lostTime = Time.time;
        foreach (var r in renderers)
        {
            var sk = r.GetComponent<UnityEngine.U2D.Animation.SpriteSkin>();
            if (sk != null && sk.boneTransforms != null && sk.boneTransforms.Length > 0 && sk.boneTransforms[0] != null && sk.boneTransforms[0].IsChildOf(bone))
                lostRenderers.Add(r);
        }
        // the Animator still holds the lost bones: bind again (it snaps to the default pose) and resume where it was
        if (anim != null) { anim.Rebind(); anim.Play(info.fullPathHash, 0, info.normalizedTime); }
        Sparks(bone.position, 14, 0.5f);
        CameraFollow2D.Shake(0.08f, 0.12f);
    }

    // takes a bone (and everything under it, with the sprites bound to it) off the rig as a physics piece
    GameObject Detach(Transform bone, Vector2 velocity, float spin)
    {
        // along the bone: to its first child bone (the sprites follow their bones wherever they are)
        Vector3 d = bone.right * 0.3f;
        foreach (Transform c in bone) if (c.GetComponent<SpriteRenderer>() == null) { d = c.position - bone.position; break; }
        float len = Mathf.Clamp(d.magnitude, 0.15f, 0.8f);
        var piece = new GameObject("Debris_" + bone.name);
        piece.transform.SetPositionAndRotation(bone.position, Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg));
        var prb = piece.AddComponent<Rigidbody2D>();
        prb.gravityScale = 3f; prb.angularDamping = 0.6f; prb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        var col = piece.AddComponent<CapsuleCollider2D>();
        col.direction = CapsuleDirection2D.Horizontal; col.size = new Vector2(len + 0.18f, 0.2f); col.offset = new Vector2(len * 0.5f, 0f);
        if (s_DebrisMat == null) s_DebrisMat = new PhysicsMaterial2D("AndroidDebris") { friction = 0.7f, bounciness = 0.15f };
        col.sharedMaterial = s_DebrisMat;
        PhysicsLayers.MakeCorpse(piece);   // lies on the level and other debris only, frozen once it settles
        s_Debris.Add(col);
        bone.SetParent(piece.transform, true);
        // the sprites bound to this part go with it: a Sprite Skin draws relative to its root bone (the rig root),
        // so left under the Model the fallen part would keep moving with the living Android
        foreach (var r in renderers)
        {
            var sk = r ? r.GetComponent<UnityEngine.U2D.Animation.SpriteSkin>() : null;
            if (sk == null || sk.boneTransforms == null || sk.boneTransforms.Length == 0 || sk.boneTransforms[0] == null || !sk.boneTransforms[0].IsChildOf(bone)) continue;
            r.transform.SetParent(piece.transform, true);
            sk.SetRootBone(bone);
        }
        prb.linearVelocity = velocity;
        prb.angularVelocity = spin;
        pieces.Add(piece);
        return piece;
    }

    // 0 health: it breaks apart, every part flies off and stays as debris
    void Die()
    {
        if (state == State.Attack) CancelAttack();
        Enter(State.Dead);
        if (body) { body.enabled = false; MobBodies.Remove(body); }
        rb.linearVelocity = Vector2.zero;
        rb.simulated = false;
        if (anim != null) anim.enabled = false;   // nothing may pose the bones any more
        if (fx != null) fx.Hide();
        var chest = Bone("chest");
        Vector2 c = chest != null ? (Vector2)chest.position : (Vector2)transform.position + Vector2.up * 1.5f;
        // where the arcs and the later pops go: shoulders, neck, hips (the ones still attached)
        var joints = new System.Collections.Generic.List<Vector2>();
        foreach (var n in new[] { "arm_front_upper", "arm_rear_upper", "neck_1", "leg_front_upper", "leg_rear_upper" })
        { var b = Bone(n); if (Attached(b)) joints.Add(b.position); }
        // children first, so each piece carries only its own part of the body
        foreach (var n in new[] { "head", "arm_front_lower", "arm_rear_lower", "arm_front_upper", "arm_rear_upper",
                                  "leg_front_lower", "leg_rear_lower", "leg_front_upper", "leg_rear_upper", "chest", "hip" })
        {
            var b = Bone(n);
            if (!Attached(b)) continue;
            Vector2 away = (Vector2)b.position - c;
            away = away.sqrMagnitude > 0.0001f ? away.normalized : Random.insideUnitCircle.normalized;
            Detach(b, away * Random.Range(2.5f, 5f) + Vector2.up * Random.Range(2.5f, 5f), Random.Range(-720f, 720f));
        }
        var breakFx = GetComponent<AndroidBreakFX>();
        if (breakFx != null) breakFx.Play(c, joints.ToArray());
        Sparks(c, 40, 1f);
        CameraFollow2D.Shake(0.22f, 0.3f);
    }

    // short bright sparks (like the training dummy's hit sparks), warm for the break-up
    static void Sparks(Vector2 p, int count, float power)
    {
        var go = new GameObject("Sparks");
        go.transform.position = new Vector3(p.x, p.y, -0.06f);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main; main.duration = 0.3f; main.loop = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.2f, 0.5f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(3f * power + 2f, 9f * power + 3f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.06f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.85f, 0.5f), new Color(1f, 0.4f, 0.25f));
        main.gravityModifier = 1.2f; main.stopAction = ParticleSystemStopAction.Destroy;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        var em = ps.emission; em.rateOverTime = 0; em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
        var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = 0.1f;
        var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 1, 1, 0));
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.material = new Material(Shader.Find("Sprites/Default")); r.sortingOrder = 61;
        r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = 0.03f; r.lengthScale = 3f;
        ps.Play();
    }

    void Dead()
    {
        // the parts cool from a hot flash to dark debris, lie there for debrisLife, fade and are removed
        float k = Mathf.Clamp01(stateTime / 0.8f);
        var c = Color.Lerp(new Color(1f, 0.7f, 0.55f), debrisColor, k);
        c.a = 1f - Mathf.Clamp01((stateTime - debrisLife) / debrisFade);
        foreach (var r in renderers) if (r && !lostRenderers.Contains(r)) r.color = c;
        if (respawn && template != null && stateTime >= respawnDelay)
        {
            template.SetActive(true);   // a fresh Android at the spawn point
            template = null;
        }
        if (stateTime < debrisLife + debrisFade) return;
        foreach (var p in pieces) if (p) { s_Debris.Remove(p.GetComponent<Collider2D>()); Destroy(p); }
        Destroy(gameObject);
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Vector3 c = Application.isPlaying ? spawn : transform.position;
        Gizmos.DrawLine(c + Vector3.left * patrolDistance, c + Vector3.right * patrolDistance);
        Gizmos.color = new Color(1f, 0.3f, 0.3f);
        Gizmos.DrawWireCube(transform.position + Vector3.up, new Vector3(sightRange * 2f, sightHeight * 2f, 0f));
    }
}
