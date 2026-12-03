using UnityEngine;

namespace Ashfall
{
    /// <summary>
    /// Short frame animation for the D katana blink slash. The frames are a
    /// white/cyan stepped double slash, stretched along the traversed path.
    /// </summary>
    public class KatanaSlashFx : MonoBehaviour
    {
        public Sprite[] frames;
        public SpriteRenderer spriteRenderer;
        public float fps = 30f;

        private float age;

        public static void Spawn(Sprite[] frames, Vector3 position, float length, bool facingRight)
        {
            if (frames == null || frames.Length == 0) return;

            GameObject go = new GameObject("KatanaSlashFx");
            go.transform.position = position;
            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sortingOrder = 31;
            sr.flipX = !facingRight;

            KatanaSlashFx fx = go.AddComponent<KatanaSlashFx>();
            fx.frames = frames;
            fx.spriteRenderer = sr;

            float nativeWidth = Mathf.Max(0.01f, frames[0].bounds.size.x);
            go.transform.localScale = new Vector3(length / nativeWidth, 1f, 1f);
        }

        private void Update()
        {
            age += Time.deltaTime;
            int index = Mathf.FloorToInt(age * fps);
            if (index >= frames.Length)
            {
                Destroy(gameObject);
                return;
            }
            if (spriteRenderer.sprite != frames[index])
                spriteRenderer.sprite = frames[index];
        }
    }
}
