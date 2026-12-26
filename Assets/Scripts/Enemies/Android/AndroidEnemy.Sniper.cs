using UnityEngine;

// The Sniper's part of the AI: keep a distance, then the straight shot (SniperShot timing). The aim follows the player
// until Lock and is frozen after it, and the bolt flies exactly where the laser showed, so stepping, jumping or dashing
// off the line after the flash always dodges it. A hit before Fire cancels the shot (TakeHit).
public partial class AndroidEnemy
{
    SniperRig rifle;
    bool shotFired;

    void SetUpSniper()
    {
        rifle = GetComponent<SniperRig>();
        if (rifle != null) rifle.Build(model);
    }

    Vector2 AimPoint => (Vector2)player.position + Vector2.up * 1.5f;   // his chest

    // nothing solid between the rifle and him (another mob in the way holds her fire; debris does not)
    bool ClearShot()
    {
        Vector2 from = rifle.Shoulder, d = AimPoint - from;
        return !Hit(from, d.normalized, d.magnitude);
    }

    float SniperMove(float dist)
    {
        if (rifle == null) return 0f;
        bool clear = ClearShot();
        // too close: back away, still facing him, until there is room or a wall or ledge behind
        if (dist < retreatRange && Time.time < cooldownUntil && !Blocked(-facing)) return -facing * chaseSpeed;
        if (dist <= shootRange && clear)
        {
            if (Time.time >= cooldownUntil) StartAttack();
            return 0f;
        }
        if (dist <= retreatRange || Blocked(facing)) return 0f;
        StepUp(facing);
        return facing * chaseSpeed;
    }

    float SniperAttack()
    {
        float t = stateTime;
        if (t < SniperShot.Lock && player != null)
        {
            float dx = player.position.x - transform.position.x;
            if (Mathf.Abs(dx) > 0.3f) facing = Mathf.Sign(dx);
            rifle.AimAt(AimPoint);
        }
        if (!shotFired && t >= SniperShot.Fire) { shotFired = true; rifle.Fire(this); }
        if (t >= SniperShot.Length)
        {
            cooldownUntil = Time.time + attackCooldown;
            Enter(State.Chase);
        }
        return 0f;
    }

    // the first solid thing along the laser: the level or the player
    readonly RaycastHit2D[] laserHits = new RaycastHit2D[16];
    public float LaserLength(Vector2 from, Vector2 dir, float max)
    {
        int n = Physics2D.Raycast(from, dir, ContactFilter2D.noFilter, laserHits, max);
        float best = max;
        for (int i = 0; i < n; ++i)
        {
            var c = laserHits[i].collider;
            if (c == body || c.isTrigger || PhysicsLayers.IsCorpse(c) || c.GetComponentInParent<AndroidEnemy>() != null) continue;
            best = Mathf.Min(best, laserHits[i].distance);
        }
        return best;
    }

    // a bolt that would kill the player plays the Sniper's finisher
    public bool SniperKill(PlayerHurt victim, Vector2 dir)
    {
        if (victim.health - shotDamage > 0f) return false;
        var e = GetComponent<SniperExecution>();
        if (e == null || state == State.Dead) return false;
        Enter(State.Execute);
        e.Begin(victim, dir);
        return true;
    }
}
