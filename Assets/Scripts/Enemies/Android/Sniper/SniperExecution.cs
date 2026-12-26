using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// The Sniper's finisher: a bolt that would kill the player. Kept short, as a shot is: the hit freezes for a moment, he is
// thrown along the shot in slow motion, falls, and the level restarts (PlayerDeath).
public class SniperExecution : MonoBehaviour
{
    bool running;

    public void Begin(PlayerHurt victim, Vector2 dir)
    {
        if (running || victim == null) return;
        running = true;
        StartCoroutine(Run(victim, dir));
    }

    IEnumerator Run(PlayerHurt victim, Vector2 dir)
    {
        var death = victim.GetComponent<PlayerDeath>();
        if (death == null) death = victim.gameObject.AddComponent<PlayerDeath>();
        float push = Mathf.Abs(dir.x) > 0.01f ? Mathf.Sign(dir.x) : 1f;
        death.Begin(-push);   // he faces the shot
        victim.health = 0f;
        death.Eyes(3f);
        var spine = death.Bone("spine");
        Vector2 at = spine != null ? (Vector2)spine.position : (Vector2)victim.transform.position + Vector2.up * 1.5f;
        PlayerDeath.Blood(at, dir + Vector2.up * 0.2f, 40, 6f);
        CameraFollow2D.Shake(0.22f, 0.2f);
        Time.timeScale = 0.05f;
        yield return new WaitForSecondsRealtime(0.09f);
        Time.timeScale = 0.35f;
        var ignore = new List<Collider2D>(GetComponentsInChildren<Collider2D>());
        death.Collapse(new Vector2(push * 3.2f, 2.2f), -push * 150f, ignore);
        death.EndScene(2.2f);
        yield return new WaitForSecondsRealtime(0.6f);
        Time.timeScale = 1f;
        running = false;
        var enemy = GetComponent<AndroidEnemy>();
        if (enemy != null) enemy.ExecutionDone();
    }
}
