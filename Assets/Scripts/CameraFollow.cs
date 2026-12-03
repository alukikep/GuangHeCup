using UnityEngine;

namespace Ashfall
{
    /// <summary>Smooth 2D camera with hard map bounds and trauma-based shake.</summary>
    public class CameraFollow : MonoBehaviour
    {
        public Transform target;
        public Vector2 offset = new Vector2(0f, 1.15f);
        public float smoothTime = 0.14f;
        public Vector2 boundsMin = new Vector2(15f, 8.44f);
        public Vector2 boundsMax = new Vector2(85f, 17.56f);

        private Vector3 velocity;
        private float shakeAmount;
        private float shakeTimer;
        private float shakeDuration;

        public Vector3 BasePosition { get; private set; }

        private void LateUpdate()
        {
            if (target == null) return;
            Vector2 desired = (Vector2)target.position + offset;
            desired.x = Mathf.Clamp(desired.x, boundsMin.x, boundsMax.x);
            desired.y = Mathf.Clamp(desired.y, boundsMin.y, boundsMax.y);

            Vector3 smoothed = Vector3.SmoothDamp(transform.position, new Vector3(desired.x, desired.y, transform.position.z), ref velocity, smoothTime);
            BasePosition = smoothed;

            Vector2 shake = Vector2.zero;
            if (shakeTimer > 0f)
            {
                shakeTimer -= Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(shakeTimer / Mathf.Max(0.01f, shakeDuration));
                float mag = shakeAmount * k * k;
                shake = new Vector2(Random.Range(-1f, 1f), Random.Range(-0.7f, 0.7f)) * mag;
            }

            transform.position = new Vector3(smoothed.x + shake.x, smoothed.y + shake.y, transform.position.z);
        }

        public void Shake(float amount, float duration)
        {
            shakeAmount = Mathf.Max(shakeAmount, amount);
            shakeDuration = Mathf.Max(0.01f, duration);
            shakeTimer = Mathf.Max(shakeTimer, duration);
        }

        public void SnapToTarget()
        {
            if (target == null) return;
            Vector2 desired = (Vector2)target.position + offset;
            desired.x = Mathf.Clamp(desired.x, boundsMin.x, boundsMax.x);
            desired.y = Mathf.Clamp(desired.y, boundsMin.y, boundsMax.y);
            transform.position = new Vector3(desired.x, desired.y, transform.position.z);
            velocity = Vector3.zero;
        }
    }
}
