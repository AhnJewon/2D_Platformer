using System.Collections.Generic;
using UnityEngine;

// Finding a rig's bones by name (the names come from the PSB's skeleton, e.g. "arm_near_upper", "head").
public static class RigBones
{
    // every transform under `root` (root included) by name; the first one wins if a name repeats.
    // bonesOnly leaves out the sprite objects (anything with a SpriteRenderer)
    public static Dictionary<string, Transform> Map(Transform root, bool bonesOnly = false)
    {
        var map = new Dictionary<string, Transform>();
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (!(bonesOnly && t.GetComponent<SpriteRenderer>() != null)) map.TryAdd(t.name, t);
        return map;
    }

    // the transform called `name` under `root` (root included), or null
    public static Transform Find(Transform root, string name)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t;
        return null;
    }

    public static Transform Get(this Dictionary<string, Transform> map, string name) => map.TryGetValue(name, out var t) ? t : null;
}
