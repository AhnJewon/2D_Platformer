using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.U2D;   // Sprite.GetVertexAttribute
using UnityEngine.U2D.Animation;

// Cutting a skinned 2D rig into physics pieces: the player's death scenes (PlayerDeath: split at the waist, severed
// arms and head, the collapsing body) and the Android's lost limbs and break-up (AndroidEnemy).
//   Piece    a falling rigid body whose capsule runs along a body line
//   Carry    moves a bone (and everything under it) onto a piece. Each skinned sprite that uses those bones goes with
//            the side that carries most of its vertex weight (a sprite's bone list can name bones it has no weight on);
//            bones of the other side that it does use are pinned where they are at the cut, on its own side
//   Settle   ignores the given colliders, puts the piece on the Corpse layer (it lies on the level and other pieces
//            only, and freezes once it settles) and sends it off
public static class BodyCut
{
    static PhysicsMaterial2D s_Flesh;

    // a falling rigid body at `at`; its capsule (`size`: width x length) runs from there along `axis`, shifted
    // `offset` along it
    public static GameObject Piece(string name, Vector2 at, Vector2 axis, Vector2 size, float offset,
                                   float angularDamping = 0.8f, PhysicsMaterial2D material = null)
    {
        var go = new GameObject(name);
        float a = axis.sqrMagnitude > 1e-6f ? Mathf.Atan2(axis.y, axis.x) * Mathf.Rad2Deg - 90f : 0f;   // local +Y = axis
        go.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, 0f, a));
        var rb = go.AddComponent<Rigidbody2D>();
        rb.gravityScale = 3f; rb.angularDamping = angularDamping; rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        var c = go.AddComponent<CapsuleCollider2D>();
        c.size = size; c.offset = new Vector2(0f, offset);
        if (material == null)
        {
            if (s_Flesh == null) s_Flesh = new PhysicsMaterial2D("BodyPiece") { friction = 0.8f, bounciness = 0.05f };
            material = s_Flesh;
        }
        c.sharedMaterial = material;
        return go;
    }

    // moves `root` and its subtree onto `piece`, with the skinned sprites (among `renderers`) that belong to it.
    // `stay` holds the pins for the sprites that stay behind (normally root's old parent). Returns the sprites that went.
    public static List<SpriteRenderer> Carry(IEnumerable<SpriteRenderer> renderers, Transform root, Transform piece, Transform stay)
    {
        var proxies = new Dictionary<(Transform, Transform), Transform>();
        Transform Pin(Transform b, Transform on)
        {
            if (proxies.TryGetValue((b, on), out var p)) return p;
            p = new GameObject(b.name + "_at_cut").transform;
            p.SetParent(on, false);
            p.SetPositionAndRotation(b.position, b.rotation);
            p.localScale = b.lossyScale;
            proxies[(b, on)] = p;
            return p;
        }
        root.SetParent(piece, true);
        var went = new List<SpriteRenderer>();
        foreach (var r in renderers)
        {
            var sk = r != null ? r.GetComponent<SpriteSkin>() : null;
            if (sk == null || sk.boneTransforms == null || sk.boneTransforms.Length == 0) continue;
            bool uses = false;
            foreach (var b in sk.boneTransforms) if (b != null && b.IsChildOf(root)) { uses = true; break; }
            if (!uses) continue;
            bool go = WeightShare(r.sprite, sk.boneTransforms, root) >= 0.5f;
            var arr = (Transform[])sk.boneTransforms.Clone();
            bool changed = false;
            for (int i = 0; i < arr.Length; ++i)
                if (arr[i] != null && arr[i].IsChildOf(root) != go) { arr[i] = Pin(arr[i], go ? piece : stay); changed = true; }
            if (changed) sk.SetBoneTransforms(arr);
            if (go) { r.transform.SetParent(piece, true); sk.SetRootBone(root); went.Add(r); }
        }
        return went;
    }

    // the skinned sprites among `renderers` that are still on the body all go onto `piece`, drawn from `rootBone`
    public static void CarryRest(IEnumerable<SpriteRenderer> renderers, Transform piece, Transform rootBone = null)
    {
        foreach (var r in renderers)
        {
            var sk = r != null ? r.GetComponent<SpriteSkin>() : null;
            if (sk == null) continue;
            r.transform.SetParent(piece, true);
            if (rootBone != null) sk.SetRootBone(rootBone);
        }
    }

    public static void Settle(GameObject piece, Vector2 velocity, float spin, IEnumerable<Collider2D> ignore = null)
    {
        var c = piece.GetComponent<Collider2D>();
        if (ignore != null) foreach (var o in ignore) if (o) Physics2D.IgnoreCollision(c, o);
        PhysicsLayers.MakeCorpse(piece);
        var rb = piece.GetComponent<Rigidbody2D>();
        rb.linearVelocity = velocity; rb.angularVelocity = spin;
    }

    // share of a sprite's vertex weight on `root` and the bones under it
    public static float WeightShare(Sprite sprite, Transform[] boneT, Transform root)
    {
        if (sprite == null || !sprite.HasVertexAttribute(VertexAttribute.BlendWeight)) return 0f;
        var w = sprite.GetVertexAttribute<BoneWeight>(VertexAttribute.BlendWeight);
        float under = 0f, all = 0f;
        void Add(int i, float x) { if (x <= 0f || i < 0 || i >= boneT.Length || boneT[i] == null) return; all += x; if (boneT[i].IsChildOf(root)) under += x; }
        foreach (var bw in w) { Add(bw.boneIndex0, bw.weight0); Add(bw.boneIndex1, bw.weight1); Add(bw.boneIndex2, bw.weight2); Add(bw.boneIndex3, bw.weight3); }
        return all > 0f ? under / all : 0f;
    }
}
