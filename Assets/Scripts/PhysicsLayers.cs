using UnityEngine;

// Physics layers (Project Settings > Tags and Layers):
//   Default  the level (ground, walls, steps)
//   Actor    the player and every mob (their own body colliders)
//   Corpse   what is left after a death: the player's cut halves, an Android's debris
// A Corpse lies on the level and on other corpses only. It never touches an Actor, also one spawned later (a layer
// rule, unlike per-collider IgnoreCollision pairs, holds for everything). Once it settles it is frozen in place
// (Settle), so it stops taking part in physics at all.
public static class PhysicsLayers
{
    public static int Actor => LayerMask.NameToLayer("Actor");
    public static int Corpse => LayerMask.NameToLayer("Corpse");

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Setup()
    {
        int corpse = Corpse;
        if (corpse < 0) { Debug.LogWarning("PhysicsLayers: the Corpse layer is missing (Tags and Layers)"); return; }
        for (int l = 0; l < 32; ++l)
            Physics2D.IgnoreLayerCollision(corpse, l, l != 0 && l != corpse);
    }

    public static bool IsCorpse(Collider2D c) => c != null && c.gameObject.layer == Corpse;

    // the object carrying this actor's own colliders goes to the Actor layer (renderers stay where they are)
    public static void MakeActor(Component actor)
    {
        int a = Actor;
        if (a < 0) return;
        foreach (var c in actor.GetComponentsInChildren<Collider2D>(true))
            if (!c.isTrigger) c.gameObject.layer = a;
    }

    // a dead piece: Corpse layer now, frozen in place once it comes to rest (or after `maxTime` at the latest)
    public static void MakeCorpse(GameObject piece, float maxTime = 4f)
    {
        int c = Corpse;
        if (c >= 0) piece.layer = c;
        var rb = piece.GetComponent<Rigidbody2D>();
        if (rb != null) piece.AddComponent<Settle>().Begin(rb, maxTime);
    }

    public class Settle : MonoBehaviour
    {
        Rigidbody2D rb;
        float maxTime, still, age;

        public void Begin(Rigidbody2D body, float max) { rb = body; maxTime = max; }

        void FixedUpdate()
        {
            if (rb == null) { Destroy(this); return; }
            age += Time.fixedDeltaTime;
            bool resting = rb.linearVelocity.sqrMagnitude < 0.02f && Mathf.Abs(rb.angularVelocity) < 6f;
            still = resting && age > 0.3f ? still + Time.fixedDeltaTime : 0f;
            if (still < 0.4f && age < maxTime) return;
            // frozen: stays exactly where it lies, still a surface for pieces falling on it later, never pushed again
            rb.linearVelocity = Vector2.zero; rb.angularVelocity = 0f;
            rb.bodyType = RigidbodyType2D.Static;
            Destroy(this);
        }
    }
}
