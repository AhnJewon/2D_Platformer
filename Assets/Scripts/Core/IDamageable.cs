using UnityEngine;

// Anything a weapon can hit (training dummy, enemies).
public interface IDamageable { void TakeHit(float damage, Vector2 dir, Vector2 point); }
