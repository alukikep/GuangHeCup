using UnityEngine;

namespace Ashfall
{
    /// <summary>One-shot sprite burst used for slashes, sparks, dust and death puffs.</summary>
    public class SpriteFade : MonoBehaviour
    {
        public float lifetime = 0.22f;
        public float startScale = 1f;
        public float endScale = 1.4f;
        public Color tint = Color.white;
        public bool faceLeft;

        private SpriteRenderer sr;
        private float t;

        private void Awake()
        {
            sr = GetComponent<SpriteRenderer>();
            if (sr != null) sr.flipX = faceLeft;
        }

        private void Update()
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / Mathf.Max(0.01f, lifetime));
            if (sr != null)
            {
                Color c = tint;
                c.a *= 1f - k;
                sr.color = c;
            }
            float s = Mathf.Lerp(startScale, endScale, k);
            transform.localScale = new Vector3(s, s, 1f);
            if (t >= lifetime) Destroy(gameObject);
        }

        public static SpriteFade Spawn(Sprite sprite, Vector3 position, Color color, float scale, float life, int sortingOrder = 26, bool faceLeft = false)
        {
            if (sprite == null) return null;
            GameObject go = new GameObject("FX_" + sprite.name);
            go.transform.position = position;
            SpriteRenderer r = go.AddComponent<SpriteRenderer>();
            r.sprite = sprite;
            r.sortingOrder = sortingOrder;
            r.color = color;
            SpriteFade f = go.AddComponent<SpriteFade>();
            f.tint = color;
            f.startScale = scale;
            f.endScale = scale * 1.35f;
            f.lifetime = life;
            f.faceLeft = faceLeft;
            return f;
        }
    }
}
