using UnityEngine;

// The Android coming apart: a limb lost at dismemberAt health, the break-up at 0 (AndroidBreakFX), the debris (Corpse
// layer, BodyCut) cooling, fading and being removed, and the respawn.
public partial class AndroidEnemy
{
    readonly System.Collections.Generic.List<GameObject> pieces = new System.Collections.Generic.List<GameObject>();
    readonly System.Collections.Generic.List<SpriteRenderer> lostRenderers = new System.Collections.Generic.List<SpriteRenderer>();
    GameObject lostPiece;
    float lostTime;
    static PhysicsMaterial2D s_DebrisMat;
    // debris only lies on the level: living Androids walk through it and their rays ignore it
    static readonly System.Collections.Generic.List<Collider2D> s_Debris = new System.Collections.Generic.List<Collider2D>();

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
        lostRenderers.AddRange(Detach(bone, new Vector2(away * Random.Range(1.5f, 3f), Random.Range(3.5f, 5.5f)), Random.Range(-500f, 500f)));
        if (fx != null) fx.PartsLost(bone);
        lostPiece = pieces[pieces.Count - 1]; lostTime = Time.time;
        // the Animator still holds the lost bones: bind again (it snaps to the default pose) and resume where it was
        if (anim != null) { anim.Rebind(); anim.Play(info.fullPathHash, 0, info.normalizedTime); }
        Sparks(bone.position, 14, 0.5f);
        CameraFollow2D.Shake(0.08f, 0.12f);
    }

    // takes a bone (and everything under it, with the sprites bound to it) off the rig as a physics piece. A Sprite
    // Skin draws relative to its root bone (the rig root), so left under the Model the fallen part would keep moving
    // with the living Android: its sprites go along (BodyCut.Carry). Returns them.
    System.Collections.Generic.List<SpriteRenderer> Detach(Transform bone, Vector2 velocity, float spin)
    {
        // along the bone: to its first child bone
        Vector3 d = bone.right * 0.3f;
        foreach (Transform c in bone) if (c.GetComponent<SpriteRenderer>() == null) { d = c.position - bone.position; break; }
        float len = Mathf.Clamp(d.magnitude, 0.15f, 0.8f);
        if (s_DebrisMat == null) s_DebrisMat = new PhysicsMaterial2D("AndroidDebris") { friction = 0.7f, bounciness = 0.15f };
        var piece = BodyCut.Piece("Debris_" + bone.name, bone.position, d, new Vector2(0.2f, len + 0.18f), len * 0.5f, 0.6f, s_DebrisMat);
        var went = BodyCut.Carry(renderers, bone, piece.transform, bone.parent);
        BodyCut.Settle(piece, velocity, spin);   // lies on the level and other debris only, frozen once it settles
        s_Debris.Add(piece.GetComponent<Collider2D>());
        pieces.Add(piece);
        return went;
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
        foreach (var n in new[] { "arm_front_upper", "arm_rear_upper", "neck", "leg_front_upper", "leg_rear_upper" })
        { var b = Bone(n); if (Attached(b)) joints.Add(b.position); }
        if (rifle != null) DropRifle();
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
        r.sharedMaterial = FxKit.SharedDefault; r.sortingOrder = 61;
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
}
