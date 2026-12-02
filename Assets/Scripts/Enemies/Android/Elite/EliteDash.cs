using UnityEngine;

// Timing of the Android Elite's dash slash (clip: AndroidClips.GenerateEliteAttack; AI: AndroidEnemy with dashSlash on).
//   0 .. Guard      the far arm comes up straight, blade level, pointing at the target (the user's pose)
//   Guard .. Coil   held: the telegraph. At Glint both blade tips flash (AndroidGlint): the cue to dodge
//   Coil .. DashStart   the blade flicks up overhead (fast, so the in-betweens never read)
//   DashStart .. DashEnd   the rush: she slides dashDistance forward through the player; the blade comes down by Cut
//                  (again within a few frames). The hit is checked over the whole body during HitStart .. HitEnd.
//   DashEnd .. Poise  she rises into the idle stance, chin up; held until Length. This is the punish window.
public static class EliteDash
{
    public struct Timing { public float Glint, Guard, Coil, DashStart, Cut, DashEnd, Poise, Length, HitStart, HitEnd; }
    public static readonly Timing Times = new Timing
    {
        Glint = 0.32f, Guard = 0.3f, Coil = 0.62f, DashStart = 0.68f, Cut = 0.72f, DashEnd = 0.86f, Poise = 1.12f, Length = 1.7f,
        HitStart = 0.69f, HitEnd = 0.88f,
    };

    // 0..1 of the rush distance at time t: fast out, easing into the stop (the rear foot drags)
    public static float Travel(float t)
    {
        float u = Mathf.InverseLerp(Times.DashStart, Times.DashEnd + 0.06f, t);
        return 1f - (1f - u) * (1f - u);   // ease-out: the lunge pose reads while she covers the ground
    }
}
