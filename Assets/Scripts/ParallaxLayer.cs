using UnityEngine;

namespace Ashfall
{
    /// <summary>Cheap parallax for the huge painted background plates.</summary>
    public class ParallaxLayer : MonoBehaviour
    {
        public Transform cameraTransform;
        public Vector2 factor = new Vector2(0.1f, 0.06f);

        private Vector3 startPosition;
        private Vector3 cameraStart;

        private void Start()
        {
            if (cameraTransform == null && Camera.main != null) cameraTransform = Camera.main.transform;
            startPosition = transform.position;
            if (cameraTransform != null) cameraStart = cameraTransform.position;
        }

        private void LateUpdate()
        {
            if (cameraTransform == null) return;
            Vector3 delta = cameraTransform.position - cameraStart;
            transform.position = startPosition + new Vector3(delta.x * factor.x, delta.y * factor.y, 0f);
        }
    }
}
