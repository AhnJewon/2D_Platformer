using UnityEngine;

// Timing of the Android's thrust, shared by the clip (AndroidClips.GenerateAttack), the effects (AndroidAttackFX) and
// the AI (AndroidEnemy), as EliteDash is for the elite's rush.
//   0 .. TelegraphStart        wind-up: pull back
//   TelegraphStart .. ThrustStart   held telegraph (the eyes have flashed at AndroidEnemy.glintTime)
//   ThrustStart .. ThrustEnd   the thrust; the body lunges LungeDistance forward (LungeOffset)
//   ThrustStart .. HoldEnd     both blades are checked against the player (one hit per attack)
//   .. Length                  recovery
public static class AndroidThrust
{
    public const float TelegraphStart = 0.36f, ThrustStart = 0.45f, ThrustEnd = 0.55f, HoldEnd = 0.67f, Length = 1.07f;
    public const float LungeDistance = 0.6f;
    public static float LungeOffset(float t) => LungeDistance * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(ThrustStart, ThrustEnd, t));
}
