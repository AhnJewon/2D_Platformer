using System.Collections;
using UnityEngine;

// The Android's break-up when it dies (AndroidEnemy.Die): a machine shorting out and coming apart, not one big
// fireball. Built from Kenney's CC0 textures (Assets/VFX/Kenney):
//   0.00 s  white flash + glow at the chest, a shock ring
//   0.00-0.4 electric arcs crackling at the joints (shoulders, neck, hips), re-drawn every few frames
//   0.00-0.3 a chain of small pops (flipbook) at the chest and then at random joints
//   0.05-0.7 black smoke puffs that rise, grow and fade
// The parts flying off (debris) are AndroidEnemy's. Everything runs on its own object, which removes itself.
public class AndroidBreakFX : MonoBehaviour
{
    public Sprite flash, glow, ring;
    public Sprite[] arcs;
    public Sprite[] pops;      // flipbook frames
    public Sprite[] smoke;
    public int sortingOrder = 62;
    public Color arcColor = new Color(0.7f, 0.9f, 1f);
    public Color glowColor = new Color(1f, 0.75f, 0.55f);

    // center: the chest; joints: shoulders, neck, hips (where the arcs and the later pops go)
    public void Play(Vector2 center, Vector2[] joints)
    {
        var runner = new GameObject("AndroidBreakFX").AddComponent<Runner>();
        runner.StartCoroutine(runner.Run(this, center, joints));
    }

    class Runner : MonoBehaviour
    {
        SpriteRenderer Make(Sprite s, Vector2 p, int order)
        {
            var go = new GameObject("fx");
            go.transform.SetParent(transform, false);
            go.transform.position = new Vector3(p.x, p.y, -0.05f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = s; sr.sortingOrder = order;
            return sr;
        }

        static void Size(SpriteRenderer sr, float units)
        {
            var b = sr.sprite.bounds.size;
            float s = units / Mathf.Max(0.0001f, Mathf.Max(b.x, b.y));
            sr.transform.localScale = new Vector3(s, s, 1f);
        }

        public IEnumerator Run(AndroidBreakFX fx, Vector2 c, Vector2[] joints)
        {
            int o = fx.sortingOrder;
            if (fx.glow) StartCoroutine(Pulse(Make(fx.glow, c, o), 0.5f, 2.6f, 0.25f, fx.glowColor));
            if (fx.flash) StartCoroutine(Pulse(Make(fx.flash, c, o + 2), 0.3f, 2.4f, 0.12f, Color.white));
            if (fx.ring) StartCoroutine(Pulse(Make(fx.ring, c, o + 1), 0.4f, 3.2f, 0.28f, new Color(1f, 0.9f, 0.8f, 0.8f)));
            if (fx.arcs != null && fx.arcs.Length > 0)
                foreach (var j in joints) StartCoroutine(Arcs(fx, j, o + 3, Random.Range(0.25f, 0.42f)));
            if (fx.pops != null && fx.pops.Length > 0)
            {
                StartCoroutine(Pop(fx, c, o + 1, 1.5f));
                float t = 0f;
                for (int i = 0; i < 3 && joints.Length > 0; ++i)
                {
                    float wait = Random.Range(0.06f, 0.1f);
                    t += wait;
                    yield return new WaitForSeconds(wait);
                    var j = joints[Random.Range(0, joints.Length)] + Random.insideUnitCircle * 0.15f;
                    StartCoroutine(Pop(fx, j, o + 1, Random.Range(0.7f, 1.05f)));
                    if (fx.smoke != null && fx.smoke.Length > 0) StartCoroutine(Smoke(fx, j, o - 1));
                }
            }
            if (fx.smoke != null && fx.smoke.Length > 0)
                for (int i = 0; i < 4; ++i) { StartCoroutine(Smoke(fx, c + Random.insideUnitCircle * 0.3f, o - 1)); yield return new WaitForSeconds(0.08f); }
            yield return new WaitForSeconds(1.8f);
            Destroy(gameObject);
        }

        // grows from `from` to `to` units over `life`, fading out
        IEnumerator Pulse(SpriteRenderer sr, float from, float to, float life, Color col)
        {
            sr.transform.rotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
            for (float t = 0f; t < life; t += Time.deltaTime)
            {
                float k = t / life;
                Size(sr, Mathf.Lerp(from, to, 1f - (1f - k) * (1f - k)));
                var c = col; c.a *= 1f - k; sr.color = c;
                yield return null;
            }
            Destroy(sr.gameObject);
        }

        // electric arcs: a random arc sprite at a random angle, re-drawn every few frames, flickering
        IEnumerator Arcs(AndroidBreakFX fx, Vector2 p, int order, float life)
        {
            var sr = Make(fx.arcs[0], p, order);
            for (float t = 0f; t < life; t += 0.035f)
            {
                sr.sprite = fx.arcs[Random.Range(0, fx.arcs.Length)];
                sr.transform.rotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
                Size(sr, Random.Range(0.5f, 0.85f));
                var c = Random.value < 0.5f ? fx.arcColor : Color.white;
                c.a = (Random.value < 0.2f ? 0.3f : 1f) * (1f - t / life);
                sr.color = c;
                yield return new WaitForSeconds(0.035f);
            }
            Destroy(sr.gameObject);
        }

        // one small explosion: the flipbook over 0.32 s, fading on the last frames
        IEnumerator Pop(AndroidBreakFX fx, Vector2 p, int order, float size)
        {
            var sr = Make(fx.pops[0], p, order);
            sr.transform.rotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
            const float life = 0.32f;
            for (float t = 0f; t < life; t += Time.deltaTime)
            {
                float k = t / life;
                sr.sprite = fx.pops[Mathf.Min(fx.pops.Length - 1, (int)(k * fx.pops.Length))];
                Size(sr, size * Mathf.Lerp(0.6f, 1.1f, k));
                sr.color = new Color(1f, 1f, 1f, k < 0.6f ? 1f : 1f - (k - 0.6f) / 0.4f);
                yield return null;
            }
            Destroy(sr.gameObject);
        }

        // black smoke: rises, grows, turns and fades
        IEnumerator Smoke(AndroidBreakFX fx, Vector2 p, int order)
        {
            var sr = Make(fx.smoke[Random.Range(0, fx.smoke.Length)], p, order);
            float life = Random.Range(1.1f, 1.6f), spin = Random.Range(-40f, 40f), size = Random.Range(0.8f, 1.2f);
            Vector3 v = new Vector3(Random.Range(-0.25f, 0.25f), Random.Range(0.5f, 0.9f), 0f);
            for (float t = 0f; t < life; t += Time.deltaTime)
            {
                float k = t / life;
                sr.transform.position += v * Time.deltaTime;
                sr.transform.Rotate(0f, 0f, spin * Time.deltaTime);
                Size(sr, size * Mathf.Lerp(0.7f, 1.7f, k));
                sr.color = new Color(1f, 1f, 1f, 0.85f * (k < 0.15f ? k / 0.15f : 1f - (k - 0.15f) / 0.85f));
                yield return null;
            }
            Destroy(sr.gameObject);
        }
    }
}
