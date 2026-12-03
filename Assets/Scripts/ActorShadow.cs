using UnityEngine;

namespace Ashfall
{
    /// <summary>Projects a soft shadow straight down onto the nearest ground surface.</summary>
    public class ActorShadow : MonoBehaviour
    {
        public Transform actor;
        public SpriteRenderer shadow;
        public LayerMask groundMask;
        public float maxDistance = 9f;
        public float baseAlpha = 0.55f;

        private void LateUpdate()
        {
            if (actor == null || shadow == null) return;
            RaycastHit2D hit = Physics2D.Raycast((Vector2)actor.position + Vector2.up * 0.12f, Vector2.down, maxDistance, groundMask);
            if (hit.collider != null)
            {
                shadow.enabled = true;
                shadow.transform.position = new Vector3(actor.position.x, hit.point.y + 0.015f, 0f);
                float dist = Mathf.Max(0f, actor.position.y - hit.point.y);
                float k = Mathf.Clamp01(1f - dist / maxDistance);
                Color c = shadow.color;
                c.a = baseAlpha * (0.25f + 0.75f * k);
                shadow.color = c;
                float s = Mathf.Lerp(0.55f, 1f, k);
                shadow.transform.localScale = new Vector3(s, s * 0.58f, 1f);
            }
            else
            {
                shadow.enabled = false;
            }
        }
    }
}
