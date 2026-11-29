using System.Collections.Generic;
using UnityEngine;

// Body colliders of the living mobs. They block the player, except while he dashes or slides: then he passes
// through them (PlayerController2D.UpdateMobCollision). Mobs add their body when they spawn and remove it when they die.
public static class MobBodies
{
    public static readonly List<Collider2D> All = new List<Collider2D>();

    public static void Add(Collider2D c) { if (c != null && !All.Contains(c)) All.Add(c); }
    public static void Remove(Collider2D c) { All.Remove(c); }
}
