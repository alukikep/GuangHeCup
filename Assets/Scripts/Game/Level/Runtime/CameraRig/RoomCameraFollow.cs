using UnityEngine;

namespace Game.Level
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Camera))]
    public sealed class RoomCameraFollow : MonoBehaviour
    {
        [SerializeField] private Transform target;
        [SerializeField, Min(0f)] private float smoothTime = 0.18f;

        private Camera roomCamera;
        private PlayerRoomTracker roomTracker;
        private MapRoom currentRoom;
        private Vector2 velocity;
        private float preferredSize;

        private void Awake()
        {
            roomCamera = GetComponent<Camera>();
            preferredSize = roomCamera.orthographicSize;
            if (target && !target.TryGetComponent(out roomTracker))
                roomTracker = target.gameObject.AddComponent<PlayerRoomTracker>();
        }

        private void LateUpdate()
        {
            if (!target || !roomCamera.orthographic) return;

            Vector3 cameraPosition = transform.position;
            Vector2 targetPosition = target.position;
            MapRoom trackedRoom = roomTracker ? roomTracker.CurrentRoom : null;
            bool enteredRoom = trackedRoom != currentRoom;
            currentRoom = trackedRoom;
            if (!currentRoom || !currentRoom.isActiveAndEnabled) return;

            Rect bounds = currentRoom.Bounds;
            float aspect = roomCamera.aspect;
            float halfHeight = Mathf.Min(preferredSize, Mathf.Min(bounds.height, bounds.width / aspect) * 0.5f);
            float halfWidth = halfHeight * aspect;
            roomCamera.orthographicSize = halfHeight;

            Vector2 center = cameraPosition;
            if (!bounds.Contains(targetPosition) || currentRoom.gameObject.scene != target.gameObject.scene)
            {
                velocity = Vector2.zero;
            }
            else
            {
                Vector2 destination = ClampCenter(targetPosition, bounds, halfWidth, halfHeight);
                if (enteredRoom || smoothTime <= 0f)
                {
                    velocity = Vector2.zero;
                    center = destination;
                }
                else
                {
                    center = Vector2.SmoothDamp(center, destination, ref velocity, smoothTime);
                }
            }

            center = ClampCenter(center, bounds, halfWidth, halfHeight);
            transform.position = new Vector3(center.x, center.y, cameraPosition.z);
        }

        private static Vector2 ClampCenter(Vector2 position, Rect bounds, float halfWidth, float halfHeight)
        {
            // An axis filled by the viewport has exactly one valid center.
            float horizontalTravel = Mathf.Max(0f, bounds.width * 0.5f - halfWidth);
            float verticalTravel = Mathf.Max(0f, bounds.height * 0.5f - halfHeight);
            Vector2 center = bounds.center;
            return new Vector2(
                center.x + Mathf.Clamp(position.x - center.x, -horizontalTravel, horizontalTravel),
                center.y + Mathf.Clamp(position.y - center.y, -verticalTravel, verticalTravel));
        }
    }
}
