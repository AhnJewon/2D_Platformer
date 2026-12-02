using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// The Android Elite's finisher (user design, 2026-11-30). When her rush would kill the player (AndroidEnemy.BodySlash):
//   pass 1   the killing rush carries on through him (the red blur, EliteDashFX). A beat after she lands his near arm
//            falls off, the gun with it
//   pass 2   no wind-up: she blurs straight back through him; a beat later the far arm falls
//   wind-up  he sways, armless, eyes trembling. She turns, raises her blades into the start pose and her eyes flash
//            (the cue he learned to dodge, now with nothing to dodge with); red closes in, the camera closes on him
//   pass 3   the last rush, then slow motion. She stands composed past him, her back to him. A beat later his head
//            slides off, blood fountains from the neck, his knees give and the body falls
//   end      the screen fades and the level restarts (PlayerDeath)
// The cuts land a beat after each pass ("You Are Already Dead" / the delayed diagonal cut); the composed winner is the
// single-stroke ending; limb by limb then the head is how Time Killers' finishers go. See
// ArtSource/References/android_elite_reference.md.
public class EliteExecution : MonoBehaviour
{
    public float passTime = 0.12f, passDistance = 2.6f, lastPassDistance = 3.2f;
    public float cutDelay = 0.15f;           // from landing to the limb falling
    public float betweenPasses = 0.35f, beforeWindup = 0.55f, raiseTime = 0.3f, holdTime = 0.75f, headDelay = 0.45f;
    [Header("Tension before the last rush")]
    public Color vignetteColor = new Color(0.65f, 0f, 0.02f);
    public float vignetteEnd = 0.38f, zoomTo = 0.7f;

    public bool Running { get; private set; }

    // the cut shows the instant she passes: a thin red-white line across the bone at the cut, flashing and fading
    // while the part still holds on (it falls a beat later)
    static Sprite s_Line;
    void CutLine(Transform at, float angle, float length = 0.6f)
    {
        if (at == null) return;
        if (s_Line == null)
        {
            var tex = new Texture2D(32, 4) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color[128];
            for (int y = 0; y < 4; ++y) for (int x = 0; x < 32; ++x)
            {
                float u = Mathf.Abs((x + 0.5f) / 32f * 2f - 1f);
                px[y * 32 + x] = new Color(1f, 1f, 1f, (1f - u * u) * (y == 0 || y == 3 ? 0.5f : 1f));
            }
            tex.SetPixels(px); tex.Apply();
            s_Line = Sprite.Create(tex, new Rect(0, 0, 32, 4), new Vector2(0.5f, 0.5f), 32f);
        }
        var sr = new GameObject("CutLine").AddComponent<SpriteRenderer>();
        sr.sprite = s_Line; sr.sortingOrder = 61;
        sr.sharedMaterial = FxKit.SharedUnlit;
        sr.transform.position = new Vector3(at.position.x, at.position.y, -0.05f);
        sr.transform.rotation = Quaternion.Euler(0f, 0f, angle);
        StartCoroutine(FadeLine(sr, length));
    }

    static IEnumerator FadeLine(SpriteRenderer sr, float length)
    {
        for (float t = 0f; t < 0.5f; t += Time.unscaledDeltaTime)
        {
            float a = t < 0.05f ? t / 0.05f : 1f - (t - 0.05f) / 0.45f;
            sr.color = Color.Lerp(new Color(1f, 0.15f, 0.2f), Color.white, 0.4f * a) * new Color(1, 1, 1, a);
            sr.transform.localScale = new Vector3(length * Mathf.Lerp(0.6f, 1.1f, Mathf.Min(1f, t / 0.08f)), 0.05f * 8f, 1f);
            yield return null;
        }
        Destroy(sr.gameObject);
    }

    AndroidEnemy enemy;
    Animator anim;
    Rigidbody2D rb;
    float facing;

    public void Begin(PlayerHurt victim, float facingDir)
    {
        if (Running || victim == null) return;
        Running = true;
        enemy = GetComponent<AndroidEnemy>();
        anim = GetComponentInChildren<Animator>();
        rb = GetComponent<Rigidbody2D>();
        facing = facingDir;
        StartCoroutine(Run(victim));
    }

    // holds the dash-slash clip at a moment (seconds into it)
    void Hold(float t)
    {
        if (anim == null || anim.runtimeAnimatorController == null) return;
        anim.speed = 0f;
        anim.Play("Attack", 0, Mathf.Clamp01(t / EliteDash.Times.Length));
    }

    void MoveTo(float x)
    {
        var p = new Vector2(x, rb != null ? rb.position.y : transform.position.y);
        if (rb != null) { rb.position = p; rb.linearVelocity = Vector2.zero; }
        transform.position = new Vector3(p.x, p.y, transform.position.z);
    }

    // one rush along `dir`: hidden in the blur, fast out and easing in (EliteDash.Travel's shape), landing in the
    // composed stance with the blades swept behind
    IEnumerator Rush(float dir, float distance, float time)
    {
        enemy.SetFacing(dir); facing = dir;
        float x0 = transform.position.x, d = enemy.Reach(dir, distance);
        enemy.ExecRush = true; enemy.ExecBlur = true;
        for (float t = 0f; t < time; t += Time.deltaTime)
        {
            float u = t / time;
            MoveTo(x0 + dir * d * (1f - (1f - u) * (1f - u)));
            yield return null;
        }
        MoveTo(x0 + dir * d);
        enemy.ExecBlur = false;
        Hold(EliteDash.Times.Poise);
        yield return null;
        enemy.ExecRush = false;
    }

    IEnumerator Run(PlayerHurt victim)
    {
        var death = victim.GetComponent<PlayerDeath>();
        if (death == null) death = victim.gameObject.AddComponent<PlayerDeath>();
        float victimFacing = -facing;   // he faces where she came from
        death.Begin(victimFacing);
        victim.health = 0f;
        var ignore = new List<Collider2D>(GetComponentsInChildren<Collider2D>());
        float floorY = float.MaxValue;
        foreach (var n in new[] { "toe_front", "toe_rear", "foot_front", "foot_rear" }) { var b = death.Bone(n); if (b != null) floorY = Mathf.Min(floorY, b.position.y); }
        float victimX = victim.transform.position.x;
        var glint = GetComponent<AndroidGlint>();

        // his body between the cuts: recoiling, swaying, the stumps bleeding
        float shock = 0f, swayT = 0f, kneel = 0f;
        var stumps = new List<(Transform bone, Vector3 local)>();
        float nextDrip = 0f;
        void Victim(float dt)
        {
            swayT += dt;
            shock = Mathf.Max(0f, shock - dt * 2.5f);
            float sway = Mathf.Sin(swayT * 2.1f) * (1f - kneel);
            var pose = new Dictionary<string, float>
            {
                ["hip"] = 2f * sway,
                ["spine"] = -8f * shock - 4f + 3f * sway + 14f * kneel,
                ["neck"] = 5f * shock + 3f * sway,
                ["head"] = 10f * shock - 4f * sway + 10f * kneel,
                ["leg_front_upper"] = 6f * shock + 55f * kneel,
                ["leg_front_lower"] = -6f * shock - 95f * kneel,
                ["leg_rear_upper"] = -5f * shock + 15f * kneel,
                ["leg_rear_lower"] = -4f - 100f * kneel,
                ["foot_front"] = 20f * kneel, ["foot_rear"] = 50f * kneel,
                ["arm_near_upper"] = -15f + 10f * sway, ["arm_far_upper"] = -10f + 10f * sway,
            };
            death.Pose(pose, 0.35f);
            if (floorY < float.MaxValue) death.Ground(floorY);
            if (Time.time >= nextDrip && stumps.Count > 0)
            {
                foreach (var s in stumps) if (s.bone != null) PlayerDeath.Blood(s.bone.TransformPoint(s.local), Vector2.down + Vector2.right * Random.Range(-0.3f, 0.3f), 4, 1.4f);
                nextDrip = Time.time + 0.2f;
            }
        }
        IEnumerator Wait(float time) { for (float t = 0f; t < time; t += Time.deltaTime) { Victim(Time.deltaTime); yield return null; } }
        void CutArm(string upper, string hand, float dir)
        {
            var b = death.Bone(upper);
            if (b == null) return;
            Vector2 at = b.position;
            var spine = death.Bone("spine");
            death.Sever(upper, hand, 0.24f, 0.8f, new Vector2(dir * 2.6f, 2.2f), -dir * 420f, ignore);
            if (spine != null) stumps.Add((spine, spine.InverseTransformPoint(at)));
            PlayerDeath.Blood(at, new Vector2(dir, 0.5f), 40, 4.5f);
            PlayerDeath.Blood(at, Vector2.up, 15, 3f);
            CameraFollow2D.Shake(0.2f, 0.18f);
            shock = 1f;
        }

        // the camera stays on him
        var spineB = death.Bone("spine");
        var view = new ExecutionCamera(spineB, new Vector2(0f, -0.6f));

        // pass 1: the killing rush goes on through him
        Time.timeScale = 0.05f;
        CameraFollow2D.Shake(0.12f, 0.1f);
        yield return new WaitForSecondsRealtime(0.06f);
        Time.timeScale = 1f;
        death.Eyes(4f);
        float dir1 = facing;
        yield return Rush(dir1, Mathf.Abs(victimX + dir1 * passDistance - transform.position.x), passTime * 0.7f);
        CutLine(death.Bone("arm_near_upper"), -25f);
        yield return Wait(cutDelay);
        CutArm("arm_near_upper", "arm_near_hand", dir1);
        death.Eyes(6f);
        yield return Wait(betweenPasses);

        // pass 2: straight back, no wind-up
        float dir2 = -dir1;
        yield return Rush(dir2, Mathf.Abs(victimX + dir2 * passDistance - transform.position.x), passTime);
        CutLine(death.Bone("arm_far_upper"), 25f);
        yield return Wait(cutDelay);
        CutArm("arm_far_upper", "arm_far_hand", dir2);
        death.Eyes(7f);
        yield return Wait(beforeWindup);

        // the wind-up: she turns to him, the blades come up into the start pose, her eyes flash; red edges, closing in
        float dir3 = Mathf.Sign(victimX - transform.position.x);
        enemy.SetFacing(dir3); facing = dir3;
        var T = EliteDash.Times;
        bool flashed = false;
        for (float t = 0f; t < raiseTime + holdTime; t += Time.deltaTime)
        {
            Hold(t < raiseTime ? Mathf.Lerp(0f, T.Guard, t / raiseTime) : Mathf.Lerp(T.Guard, T.Coil, (t - raiseTime) / holdTime));
            float build = Mathf.Clamp01(t / (raiseTime + holdTime));
            view.Vignette(vignetteEnd * build, vignetteColor);
            view.Zoom(Mathf.Lerp(1f, zoomTo, build * build * (3f - 2f * build)));
            death.Eyes(Mathf.Lerp(7f, 10f, build));
            if (!flashed && t >= raiseTime + holdTime * 0.45f) { flashed = true; if (glint != null) glint.Flash(); }
            Victim(Time.deltaTime);
            yield return null;
        }

        // pass 3: the last rush, slow motion as she lands, composed, her back to him
        yield return Rush(dir3, Mathf.Abs(victimX + dir3 * lastPassDistance - transform.position.x), passTime);
        CutLine(death.Bone("neck"), -10f * dir3, 0.75f);
        Time.timeScale = 0.35f;
        death.Eyes(0f);   // a still, wide stare
        yield return Wait(headDelay * 0.35f);

        // the head slides off, the neck fountains, the knees give, the body falls
        var neck = death.Bone("neck");
        Vector2 neckAt = neck != null ? (Vector2)neck.position : (Vector2)victim.transform.position + Vector2.up * 2f;
        // it slides off along the cut, the way she went, with a little hop so it clears the shoulders
        death.Sever("head", null, 0.42f, 0.5f, new Vector2(dir3 * 1.8f, 3.4f), -dir3 * 320f, ignore);
        PlayerDeath.Blood(neckAt, new Vector2(dir3, 0.6f), 18, 3.5f);
        CameraFollow2D.Shake(0.25f, 0.25f);
        view.Vignette(vignetteEnd + 0.15f, vignetteColor);
        if (neck != null) stumps.Add((neck, Vector3.zero));
        death.EndScene(2.4f);
        float fountain = 0.12f;   // the fountain starts once the head is clear
        for (float t = 0f; t < 0.5f; t += Time.deltaTime)
        {
            kneel = Mathf.Clamp01(t / 0.5f); kneel = kneel * kneel;
            Victim(Time.deltaTime);
            fountain -= Time.deltaTime;
            if (fountain <= 0f && neck != null) { PlayerDeath.Blood(neck.position, Vector2.up + Vector2.right * -dir3 * 0.2f, 8, Mathf.Lerp(5f, 2.5f, t / 0.5f)); fountain = 0.07f; }
            yield return null;
        }
        Time.timeScale = 1f;
        // falls forward, the way he faces (+spin = counter-clockwise: the top goes toward -X)
        death.Collapse(new Vector2(victimFacing * 0.6f, 0.2f), -victimFacing * 140f, ignore);
        stumps.Clear();
        yield return new WaitForSeconds(1.2f);
        if (anim != null) { anim.speed = 1f; anim.Play("Idle", 0, 0f); }
        Running = false;
        if (enemy != null) enemy.ExecutionDone();
    }
}
