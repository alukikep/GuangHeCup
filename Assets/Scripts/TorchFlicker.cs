using UnityEngine;

namespace Ashfall
{
    /// <summary>Warm non-light2D glow that flickers like a torch.</summary>
    public class TorchFlicker : MonoBehaviour
    {
        public SpriteRenderer glow;
        public float baseAlpha = 0.38f;
        public float amplitude = 0.22f;
        public float speed = 6f;

        private float seed;
        private Vector3 baseScale;

        private void Awake()
        {
            seed = Random.Range(0f, 50f);
            if (glow != null) baseScale = glow.transform.localScale;
        }

        private void Update()
        {
            if (glow == null) return;
            float n = Mathf.PerlinNoise(seed, Time.time * speed);
            float n2 = Mathf.PerlinNoise(seed + 10f, Time.time * speed * 2.3f);
            Color c = glow.color;
            c.a = baseAlpha * (0.8f + n * amplitude + n2 * 0.08f);
            glow.color = c;
            float s = 1f + (n - 0.5f) * 0.12f;
            glow.transform.localScale = new Vector3(baseScale.x * s, baseScale.y * s, 1f);
        }
    }
}
