using UnityEngine;

// The Android Elite's dash slash (dashSlash on): the rush through the player, its hit and its finisher hook.
// Timing: EliteDash. Effects: EliteDashFX (the red blur), AndroidGlint (the eye flash). Finisher: EliteExecution.
public partial class AndroidEnemy
{
    float dashDistance;
    bool passing;

    // the elite's rush is on (EliteDashFX draws its afterimages and speed lines then)
    public bool IsRushing => ExecRush || (dashSlash && state == State.Attack && stateTime >= EliteDash.Times.DashStart - 0.02f && stateTime <= EliteDash.Times.DashEnd);
    // she is a blur (EliteDashFX hides the rig): from the launch until just before the landing pose
    public bool IsBlurred => ExecBlur || (dashSlash && state == State.Attack && stateTime >= EliteDash.Times.DashStart && stateTime < EliteDash.Times.DashEnd - 0.02f);
    // EliteExecution drives the rushes of its finisher itself: the blur, the speed lines and which way she faces
    [System.NonSerialized] public bool ExecBlur, ExecRush;
    public void SetFacing(float f) { if (f != 0f) facing = Mathf.Sign(f); }
    // how far she can rush along dir (up to `want`) before a wall or a drop
    public float Reach(float dir, float want)
    {
        Vector2 p0 = transform.position; float d = 0f;
        while (d < want)
        {
            float nd = Mathf.Min(want, d + 0.2f);
            Vector2 p = p0 + new Vector2(dir * (nd - 0.2f), 0f);
            bool stop = false;
            foreach (float h in new[] { 1.0f, 1.6f, 2.6f }) if (Hit(p + new Vector2(0f, h), new Vector2(dir, 0f), 0.8f)) stop = true;
            if (stop || !Hit(p0 + new Vector2(dir * (nd + 0.4f), 0.3f), Vector2.down, 1.3f)) break;
            d = nd;
        }
        return d;
    }

    // the rush goes through the player: neither blocks the other (PlayerController2D reads MobBodies.Passing)
    void Pass(bool on)
    {
        if (passing == on || body == null) return;
        passing = on;
        if (on) MobBodies.Passing.Add(body); else MobBodies.Passing.Remove(body);
        foreach (var c in playerCols) if (c) Physics2D.IgnoreCollision(body, c, on);
    }

    float DashAttack()
    {
        var T = EliteDash.Times;
        float t = stateTime, dt = Time.fixedDeltaTime;
        // the clip is locked to the rush clock: a cross-faded trigger ran ~0.1 s behind, so she slid before the arms moved
        if (anim != null && anim.runtimeAnimatorController != null && t < T.Length) anim.Play("Attack", 0, t / T.Length);
        float vx = facing * dashDistance * (EliteDash.Travel(t) - EliteDash.Travel(t - dt)) / dt;
        if (vx != 0f && Blocked(facing)) vx = 0f;
        bool rushing = t >= T.DashStart - 0.02f && t <= T.DashEnd + 0.12f;
        Pass(rushing || (passing && TouchingPlayer()));   // stays passable until clear of the player
        if (!attackHit && t >= T.HitStart && t <= T.HitEnd) attackHit = BodySlash();
        if (t >= T.Length)
        {
            Pass(false);   // the player keeps passing while they still overlap (PlayerController2D)
            cooldownUntil = Time.time + attackCooldown;
            Enter(State.Chase);
        }
        return vx;
    }

    bool TouchingPlayer()
    {
        foreach (var c in playerCols) if (c && c.enabled && Physics2D.Distance(body, c).distance < 0.02f) return true;
        return false;
    }

    // the cut covers her whole body and the blades' reach ahead (as Hollow Knight's Dash Slash: in front and a bit behind)
    readonly Collider2D[] slashHits = new Collider2D[8];
    bool BodySlash()
    {
        Vector2 c = (Vector2)transform.position + new Vector2(facing * 0.35f, 1.3f);
        int n = Physics2D.OverlapBox(c, new Vector2(2.0f, 2.4f), 0f, ContactFilter2D.noFilter, slashHits);
        for (int i = 0; i < n; ++i)
        {
            var target = slashHits[i].GetComponentInParent<PlayerHurt>();
            if (target == null || target.health <= 0f) continue;
            // a killing rush becomes the finisher (EliteExecution)
            var exec = GetComponent<EliteExecution>();
            if (exec != null && !target.Untouchable && target.health - dashDamage <= 0f)
            {
                Enter(State.Execute);
                exec.Begin(target, facing);
                return true;
            }
            // knocked back the way she came, so they end apart (the single-stroke ending)
            target.TakeHit(dashDamage, new Vector2(-facing, 0f), slashHits[i].ClosestPoint(c));
            return true;
        }
        return false;
    }
}
