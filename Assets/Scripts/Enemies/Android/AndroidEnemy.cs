using UnityEngine;

// Melee grunt AI for the Android enemy (Assets/Characters/Android/Android.prefab).
//   Patrol: walks back and forth around its spawn point, turning at walls, ledges and the patrol limits.
//   Chase:  when the player is in sight (in range and at about the same height) it walks at him faster.
//   Attack: in range and off cooldown -> the thrust (Android_Attack): wind-up and a held telegraph, then a short lunge
//           (AndroidThrust.LungeOffset) while both blades are checked against the player (one hit per attack).
//   Hurt:   the player's hits (IDamageable) stagger it, tint it red and push it back; a hit during the wind-up cancels
//           the attack.
//   Dash slash (dashSlash on: the Android Elite): from dashRange she points her blade at him, then rushes through
//           the player (EliteDash timing, AndroidClips.GenerateEliteAttack) to dashOvershoot past him, cutting once, and
//           stands poised there: the punish window. During the rush she is a red motion blur (EliteDashFX); a killing
//           rush plays EliteExecution instead.
//   Sniper (sniper on: the Sniper): keeps her distance, aims with a laser sight, locks the line and fires one fast
//           straight bolt along it (AndroidEnemy.Sniper.cs, SniperShot timing, SniperRig holds the rifle).
//   Finisher: a thrust that would kill the player plays AndroidExecution instead (impale, lift, cut in two).
//   Damage: with dismemberAt of its health left (20 %) the head or one arm (random) breaks off and falls as a physics piece;
//           the rest keeps fighting. At 0 it breaks apart (AndroidBreakFX: flash, electric arcs, small pops, smoke) and
//           every body part flies off as dark debris. For testing a fresh copy comes back at the spawn point.
// Animator (Model): Speed, WalkRate (walk clip playback rate = speed / foot speed), Attack (trigger).
// Files: this one (senses, moving, the thrust, taking hits), AndroidEnemy.DashSlash.cs (the elite's rush),
// AndroidEnemy.Sniper.cs (the straight shot),
// AndroidEnemy.Breakage.cs (lost limbs, breaking apart, debris).
[RequireComponent(typeof(Rigidbody2D))]
public partial class AndroidEnemy : MonoBehaviour, IDamageable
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

    [Header("Dash slash (elite)")]
    public bool dashSlash;
    public float dashRange = 4.6f;        // starts the dash slash when the player is this close
    public float dashOvershoot = 3.2f;    // ends this far past the player (well behind him: the single-stroke ending)
    public float dashMin = 2.5f, dashMax = 7.5f;
    public float dashDamage = 22f;

    [Header("Straight shot (sniper)")]
    public bool sniper;
    public float shootRange = 10f;        // walks closer until the player is this near
    public float retreatRange = 4f;       // backs away when he is nearer than this
    public float shotDamage = 18f, shotKnockback = 3f, shotSpeed = 30f, shotReach = 22f;

    [Header("Telegraph")]
    [Tooltip("when the blade tips flash in the regular thrust (s into the attack); the thrust lands at AndroidThrust.ThrustStart")]
    public float glintTime = 0.12f;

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
    GameObject template;                       // inactive copy made at the start, activated as the respawn
    readonly System.Collections.Generic.List<Collider2D> playerCols = new System.Collections.Generic.List<Collider2D>();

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
        if (sniper) SetUpSniper();   // makes the rifle: before the renderers are listed
        renderers = model.GetComponentsInChildren<SpriteRenderer>(true);
        frontBone = Bone("arm_front_lower"); rearBone = Bone("arm_rear_lower");
        spawn = transform.position;
        health = maxHealth;
        PhysicsLayers.MakeActor(this);   // debris (Corpse layer) never touches it
        if (dashSlash)
        {
            if (GetComponent<EliteDashFX>() == null) gameObject.AddComponent<EliteDashFX>();
            if (GetComponent<EliteExecution>() == null) gameObject.AddComponent<EliteExecution>();
        }
        if (GetComponent<AndroidGlint>() == null) gameObject.AddComponent<AndroidGlint>();
        if (GetComponent<PoseStepper>() == null) gameObject.AddComponent<PoseStepper>();   // pixel art look: poses at 12 / 15 fps
    }

    public float Facing => facing;
    // AndroidGlint: seconds into the current attack (-1 when not attacking), when the tips flash, and where they are
    public float AttackTime => state == State.Attack ? stateTime : -1f;
    public float GlintAt => sniper ? SniperShot.Lock : dashSlash ? EliteDash.Times.Glint : glintTime;
    // PoseStepper: shows a new pose at once when this changes, so the telegraph, the strike and its end are never late
    public int PosePhase
    {
        get
        {
            float t = AttackTime;
            if (t < 0f) return 0;
            if (sniper) return t < SniperShot.Lock ? 1 : t < SniperShot.Fire ? 2 : t < SniperShot.RecoilEnd ? 3 : 4;
            if (dashSlash) { var T = EliteDash.Times; return t < T.Guard ? 1 : t < T.Coil ? 2 : t < T.DashStart ? 3 : t < T.DashEnd - 0.02f ? 4 : 5; }
            return t < AndroidThrust.TelegraphStart ? 1 : t < AndroidThrust.ThrustStart ? 2 : t < AndroidThrust.ThrustEnd ? 3 : t < AndroidThrust.HoldEnd ? 4 : 5;
        }
    }
    public bool BladeTip(bool front, out Vector3 tip)
    {
        var bone = front ? frontBone : rearBone;
        tip = Vector3.zero;
        if (!Attached(bone)) return false;
        tip = bone.TransformPoint(front ? (fx != null ? fx.frontTip : new Vector2(1.843f, -0.301f)) : (fx != null ? fx.rearTip : new Vector2(1.693f, 0.066f)));
        return true;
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
            bool backward = sniper && rb.linearVelocity.x * facing < -0.05f;   // the Sniper backs away: the walk in reverse
            anim.SetFloat("WalkRate", Mathf.Max(0.5f, speed / walkFootSpeed) * (backward ? -1f : 1f));
        }
        var s = model.localScale; s.x = Mathf.Abs(s.x) * facing; model.localScale = s;
        if (state != State.Dead)
        {
            var c = Time.time < tintUntil ? new Color(1f, 0.55f, 0.55f) : Color.white;
            foreach (var r in renderers) if (r) r.color = c;   // a lost limb's sprites are removed after a while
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
        if (sniper) return SniperMove(Mathf.Abs(dx));
        if (Mathf.Abs(dx) <= (dashSlash ? dashRange : attackRange))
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
        shotFired = false;
        // the dash slash drives its clip itself (DashAttack: anim.Play on the attack clock). A trigger set here was never
        // used by a transition, stayed pending and replayed the whole clip (a second wind-up) once the attack ended
        if (anim != null && !dashSlash) anim.SetTrigger("Attack");
        if (dashSlash)
        {
            // locked at the wind-up: through the player to dashOvershoot behind him
            float dx = player != null ? Mathf.Abs(player.position.x - transform.position.x) : dashMin;
            dashDistance = Mathf.Clamp(dx + dashOvershoot, dashMin, dashMax);
            return;
        }
        if (fx != null) fx.Play();
    }

    float Attack()
    {
        if (dashSlash) return DashAttack();
        if (sniper) return SniperAttack();
        float t = stateTime, dt = Time.fixedDeltaTime;
        // the lunge: the clip stays in place, the body slides forward along the same curve the effect uses
        float vx = facing * (AndroidThrust.LungeOffset(t) - AndroidThrust.LungeOffset(t - dt)) / dt;
        if (vx != 0f && Blocked(facing)) vx = 0f;
        if (!attackHit && t >= AndroidThrust.ThrustStart && t <= AndroidThrust.HoldEnd)
            attackHit = (Attached(frontBone) && BladeHit(frontBone, fx != null ? fx.frontTip : new Vector2(1.843f, -0.301f)))
                     || (Attached(rearBone) && BladeHit(rearBone, fx != null ? fx.rearTip : new Vector2(1.693f, 0.066f)));
        if (t >= AndroidThrust.Length)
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
            if (execution != null && !target.Untouchable && target.health > 0f && target.health - damage <= 0f)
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
        bool committed = state == State.Attack && stateTime >= (sniper ? SniperShot.Fire : dashSlash ? EliteDash.Times.DashStart : AndroidThrust.ThrustStart);
        if (committed) return;
        if (state == State.Attack) CancelAttack();
        float sx = Mathf.Abs(dir.x) > 0.01f ? Mathf.Sign(dir.x) : Mathf.Sign(transform.position.x - point.x);
        Enter(State.Hurt);
        rb.linearVelocity = new Vector2(sx * knockback, rb.linearVelocity.y);
        if (player != null) facing = Mathf.Sign(player.position.x - transform.position.x);
    }

    void CancelAttack()
    {
        Pass(false);
        if (fx != null) fx.Hide();
        if (anim != null) { anim.ResetTrigger("Attack"); anim.Play("Idle", 0, 0f); }
        cooldownUntil = Time.time + attackCooldown * 0.5f;
    }

    public void ExecutionDone() { ExecBlur = ExecRush = false; Pass(false); if (state == State.Execute) Enter(State.Patrol); }

    bool Attached(Transform bone) => bone != null && bone.IsChildOf(model);

    Transform Bone(string n) => RigBones.Find(model, n);

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Vector3 c = Application.isPlaying ? spawn : transform.position;
        Gizmos.DrawLine(c + Vector3.left * patrolDistance, c + Vector3.right * patrolDistance);
        Gizmos.color = new Color(1f, 0.3f, 0.3f);
        Gizmos.DrawWireCube(transform.position + Vector3.up, new Vector3(sightRange * 2f, sightHeight * 2f, 0f));
    }
}
