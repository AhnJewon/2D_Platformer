using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// The Android's finisher: when its thrust would kill the player (AndroidEnemy.BladeHit), it plays out instead:
//   impale   hit-stop, the player is pinned by the belly on both blades
//   lift     the blades swing straight up and lift him right over its head, draped across them belly-down (head
//            hanging one side, legs the other); he kicks, grabs and thrashes (weakening), blood drips
//   cut      the arms whip forward and down (a red arc); he is cut in two at the waist, the halves fall to either side
// (user sketch, 2026-11-27)
//   tension  while he struggles every kick shakes the screen, red creeps in from the screen edges (URP Vignette) and
//            the camera slowly closes in on him, all growing stronger until the cut (user request)
//   end      slow motion, then the screen fades and the level restarts (PlayerDeath)
// Reference: Mortal Kombat II, Baraka's "Blade Lift" fatality (a forearm blade into the stomach, the victim lifted
// overhead, the other blade cuts) and "helpless kicking" of characters held off the ground; see
// ArtSource/References/android_enemy_reference.md.
public class AndroidExecution : MonoBehaviour
{
    public float liftTime = 0.6f, holdTime = 1.3f, swingTime = 0.12f;
    [Tooltip("arm directions (deg, character facing +X) when the victim is held up / at the end of the downswing")]
    public float liftUpper = 84f, liftLower = 92f, swingUpper = -62f, swingLower = -84f;
    public Sprite slashSprite;   // Assets/Weapons/ExecSlash.png: the red arc of the downswing (pivot = shoulder)
    [Range(0f, 1f)] public float pinAlongBlade = 0.55f;   // where on the blades (elbow 0 .. tip 1) the belly sits
    [Header("Tension while he struggles")]
    public Color vignetteColor = new Color(0.65f, 0f, 0.02f);
    public float vignetteStart = 0.15f, vignetteEnd = 0.55f;   // intensity at the start / end of the struggle
    public float shakeStart = 0.04f, shakeEnd = 0.16f;         // shake on each kick
    public float zoomTo = 0.62f;                                // camera size at the cut, relative to the start

    public bool Running { get; private set; }

    AndroidEnemy enemy;
    AndroidAttackFX fx;
    Animator anim;
    Transform model, armFU, armFL, armRU, armRL, chest;
    float facing;

    public void Begin(PlayerHurt victim, float facingDir)
    {
        if (Running || victim == null) return;
        Running = true;
        enemy = GetComponent<AndroidEnemy>();
        fx = GetComponent<AndroidAttackFX>();
        anim = GetComponentInChildren<Animator>();
        model = anim.transform;
        facing = facingDir;
        foreach (var t in model.GetComponentsInChildren<Transform>(true))
            switch (t.name)
            {
                case "arm_front_upper": armFU = t; break;
                case "arm_front_lower": armFL = t; break;
                case "arm_rear_upper": armRU = t; break;
                case "arm_rear_lower": armRL = t; break;
                case "chest": chest = t; break;
            }
        StartCoroutine(Run(victim));
    }

    // visual direction of a bone, as an angle for a character facing +X
    float ModelAngle(Transform b)
    {
        Vector3 v = b.TransformVector(Vector3.right);
        float a = Mathf.Atan2(v.y, v.x) * Mathf.Rad2Deg;
        return facing >= 0f ? a : 180f - a;
    }

    // points a bone at an angle (character facing +X), whatever the mirroring
    void Aim(Transform b, float modelAngle)
    {
        if (b == null) return;
        Vector3 v = b.TransformVector(Vector3.right);
        float cur = Mathf.Atan2(v.y, v.x) * Mathf.Rad2Deg;
        float want = facing >= 0f ? modelAngle : 180f - modelAngle;
        float d = Mathf.DeltaAngle(cur, want);
        float mirror = Mathf.Sign(b.lossyScale.x * b.lossyScale.y);
        b.localRotation *= Quaternion.Euler(0f, 0f, d * mirror);
    }

    Vector2 BladePoint(float along)
    {
        Vector2 Point(Transform lower, Vector2 tip) => lower.TransformPoint(tip * along);
        Vector2 f = Point(armFL, fx != null ? fx.frontTip : new Vector2(1.843f, -0.301f));
        Vector2 r = Point(armRL, fx != null ? fx.rearTip : new Vector2(1.693f, 0.066f));
        return (f + r) * 0.5f;
    }

    static float Ease(float k) => k * k * (3f - 2f * k);
    float arcMirror = 1f;

    // the red arc flashes in with the downswing and fades
    IEnumerator FadeArc(SpriteRenderer arc)
    {
        for (float t = 0f; t < 0.4f; t += Time.unscaledDeltaTime)
        {
            float a = t < 0.08f ? t / 0.08f : 1f - (t - 0.08f) / 0.32f;
            arc.color = new Color(1f, 1f, 1f, a);
            float sc = Mathf.Lerp(0.8f, 0.9f, t / 0.4f);
            arc.transform.localScale = new Vector3(sc * arcMirror, sc, 1f);
            yield return null;
        }
        Destroy(arc.gameObject);
    }

    IEnumerator Run(PlayerHurt victim)
    {
        var death = victim.GetComponent<PlayerDeath>();
        if (death == null) death = victim.gameObject.AddComponent<PlayerDeath>();
        float victimFacing = -facing;   // he faces the Android
        death.Begin(victimFacing);
        victim.health = 0f;
        anim.enabled = false;           // the finisher poses the Android itself, from the thrust frame
        if (fx != null) fx.Hide();
        var belly = death.Bone("spine");

        // the Android's body eases from the lunge back toward its idle stance while it lifts
        var bodyBones = new List<Transform>();
        foreach (var tr in model.GetComponentsInChildren<Transform>(true)) if (tr.GetComponent<SpriteRenderer>() == null && tr != model) bodyBones.Add(tr);
        var thrustRot = new Dictionary<Transform, Quaternion>(); var thrustPos = new Dictionary<Transform, Vector3>();
        foreach (var b in bodyBones) { thrustRot[b] = b.localRotation; thrustPos[b] = b.localPosition; }
        var idleRot = new Dictionary<Transform, Quaternion>(); var idlePos = new Dictionary<Transform, Vector3>();
        AnimationClip idle = null;
        foreach (var c in anim.runtimeAnimatorController.animationClips) if (c.name.Contains("Idle")) { idle = c; break; }
        if (idle != null) idle.SampleAnimation(anim.gameObject, 0f);
        foreach (var b in bodyBones) { idleRot[b] = b.localRotation; idlePos[b] = b.localPosition; }
        void Body(float k)
        {
            foreach (var b in bodyBones)
            {
                b.localRotation = Quaternion.Slerp(thrustRot[b], idleRot[b], k);
                b.localPosition = Vector3.Lerp(thrustPos[b], idlePos[b], k);
            }
        }
        Body(0f);
        float fu0 = ModelAngle(armFU), fl0 = ModelAngle(armFL), ru0 = ModelAngle(armRU), rl0 = ModelAngle(armRL);
        void Arms(float fu, float fl, float ru, float rl, float chestRot)
        {
            if (chest != null) chest.localRotation *= Quaternion.Euler(0f, 0f, chestRot * Mathf.Sign(chest.lossyScale.x * chest.lossyScale.y));
            Aim(armFU, fu); Aim(armFL, fl); Aim(armRU, ru); Aim(armRL, rl);
        }
        void PinVictim() { if (belly != null) death.Pin(belly, BladePoint(pinAlongBlade)); }
        // turns the whole body so its hip -> neck line points `angle` degrees off straight up (90 = level, head toward
        // -X). The rig's trunk is not exactly vertical at rest, so this measures it instead of trusting the rotation.
        var hipB = death.Bone("hip"); var neckB = death.Bone("neck");
        void Level(float angle)
        {
            if (hipB == null || neckB == null) { victim.transform.rotation = Quaternion.Euler(0f, 0f, angle); return; }
            Vector2 axis = neckB.position - hipB.position;
            float cur = Mathf.Atan2(axis.y, axis.x) * Mathf.Rad2Deg;
            victim.transform.Rotate(0f, 0f, Mathf.DeltaAngle(cur, 90f + angle));
        }

        // impale: a hard hit-stop on contact
        // lifted, he turns from upright to lying belly-down across the blades (head toward the Android's back)
        float drape = -90f * victimFacing;
        PinVictim();
        PlayerDeath.Blood(BladePoint(pinAlongBlade), new Vector2(facing, 0.3f), 18, 3f);
        CameraFollow2D.Shake(0.15f, 0.15f);
        Time.timeScale = 0.05f;
        yield return new WaitForSecondsRealtime(0.12f);
        Time.timeScale = 1f;

        // tension: the camera follows the body and closes in, red edges, a shake on every kick
        var cam = Camera.main;
        var follow = cam != null ? cam.GetComponent<CameraFollow2D>() : null;
        if (follow != null && belly != null) { follow.target = belly; follow.offset = new Vector2(0f, -1.0f); }
        float size0 = cam != null ? cam.orthographicSize : 4f;
        Vignette vignette = null;
        if (cam != null)
        {
            var camData = cam.GetUniversalAdditionalCameraData();
            if (camData != null) camData.renderPostProcessing = true;
            var vol = new GameObject("ExecutionVolume").AddComponent<Volume>();
            vol.isGlobal = true; vol.priority = 100;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            vignette = profile.Add<Vignette>(true);
            vignette.color.Override(vignetteColor); vignette.intensity.Override(0f); vignette.smoothness.Override(0.55f);
            vol.profile = profile;
        }
        int lastKick = -1;
        float kickPulse = 0f;

        // lift and struggle
        float t = 0f, nextDrip = 0.3f;
        while (t < liftTime + holdTime)
        {
            t += Time.deltaTime;
            float lk = Ease(Mathf.Clamp01(t / liftTime));
            float shake = 2f * Mathf.Sin(t * 37f) * Mathf.Clamp01(t / liftTime);   // straining to hold him up
            Body(0.8f * lk);
            Arms(Mathf.Lerp(fu0, liftUpper, lk) + shake, Mathf.Lerp(fl0, liftLower, lk) + shake,
                 Mathf.Lerp(ru0, liftUpper - 4f, lk) - shake, Mathf.Lerp(rl0, liftLower + 3f, lk) - shake, 6f * lk);
            float strength = Mathf.Lerp(1f, 0.35f, Mathf.Clamp01((t - liftTime * 0.5f) / holdTime));
            death.Pose(death.Struggle(t, strength), Mathf.Clamp01(t / 0.2f));
            Level(drape * lk);
            PinVictim();
            // each kick (both legs, 2.2 Hz each: a kick every 0.23 s) jolts the screen, harder as it goes on
            float build = Mathf.Clamp01(t / (liftTime + holdTime));
            int kick = Mathf.FloorToInt(t * 2.2f * 2f);
            if (kick != lastKick && t > 0.15f) { lastKick = kick; CameraFollow2D.Shake(Mathf.Lerp(shakeStart, shakeEnd, build), 0.14f); kickPulse = 1f; }
            kickPulse = Mathf.Max(0f, kickPulse - Time.deltaTime * 6f);
            if (vignette != null) vignette.intensity.Override(Mathf.Lerp(vignetteStart, vignetteEnd, build) + 0.08f * kickPulse);
            if (cam != null) cam.orthographicSize = Mathf.Lerp(size0, size0 * zoomTo, Ease(build));
            // wide eyes, the pupil trembling harder and harder (canvas px: the pupil is 8 px wide, the eye 77 px; less
            // than ~3 px does not show on screen)
            death.Eyes(Mathf.Lerp(3.5f, 7f, build) * (1f + 0.5f * kickPulse));
            if (t >= nextDrip) { PlayerDeath.Blood(BladePoint(pinAlongBlade) + Vector2.down * 0.15f, Vector2.down, 5, 1.2f); nextDrip += 0.28f; }
            yield return null;
        }

        // the downswing: arms whip down and apart, he is cut in two at the waist
        bool cut = false;
        float fu1 = ModelAngle(armFU), fl1 = ModelAngle(armFL), ru1 = ModelAngle(armRU), rl1 = ModelAngle(armRL);
        var lastStruggle = death.Struggle(t, 0.35f);
        SpriteRenderer arc = null;
        if (slashSprite != null && armFU != null)
        {
            arc = new GameObject("ExecutionSlash").AddComponent<SpriteRenderer>();
            arc.sprite = slashSprite; arc.sortingOrder = 59;
            arcMirror = facing > 0f ? 1f : -1f;   // the art sweeps down in front for a character facing +X; mirrored around its pivot (the shoulder)
            arc.transform.position = armFU.position + new Vector3(0f, 0f, -0.05f);
            arc.color = new Color(1f, 1f, 1f, 0f);
            StartCoroutine(FadeArc(arc));
        }
        for (float s = 0f; s < swingTime; s += Time.deltaTime)
        {
            float k = s / swingTime; k *= k;   // accelerating
            Body(0.8f);
            Arms(Mathf.Lerp(fu1, swingUpper, k), Mathf.Lerp(fl1, swingLower, k), Mathf.Lerp(ru1, swingUpper - 8f, k), Mathf.Lerp(rl1, swingLower + 6f, k), Mathf.Lerp(6f, -14f, k));
            if (!cut)
            {
                death.Pose(lastStruggle);
                PinVictim();
                if (k >= 0.25f)
                {
                    cut = true;
                    Vector2 at = belly.position;
                    var ignore = new List<Collider2D>(GetComponentsInChildren<Collider2D>());
                    // the blades rip out through the middle: the half with the head falls to its side, the hips and
                    // legs to the other, both tumbling
                    Vector2 headDir = victim.transform.rotation * Vector3.up;
                    death.SplitAtWaist(headDir * 2.3f + Vector2.up * 1.4f, -facing * 360f, -headDir * 2.3f + Vector2.up * 1.4f, facing * 300f, ignore);
                    PlayerDeath.Blood(at, new Vector2(facing, 0.2f), 55, 5f);
                    PlayerDeath.Blood(at, Vector2.down, 35, 3f);
                    CameraFollow2D.Shake(0.3f, 0.3f);
                    if (vignette != null) vignette.intensity.Override(vignetteEnd + 0.15f);
                }
            }
            yield return null;
        }
        Arms(swingUpper, swingLower, swingUpper - 8f, swingLower + 6f, -14f);
        death.Eyes(0f);   // a still, wide stare

        // slow motion while the halves fall, then the level restarts
        Time.timeScale = 0.4f;
        death.EndScene(1.6f);
        yield return new WaitForSecondsRealtime(0.9f);
        Time.timeScale = 1f;
        yield return new WaitForSeconds(0.4f);
        anim.enabled = true;
        anim.Play("Idle", 0, 0f);
        Running = false;
        if (enemy != null) enemy.ExecutionDone();
    }

}
