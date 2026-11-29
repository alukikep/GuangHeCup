using System;
using UnityEngine;

namespace Game.Level
{
    [DefaultExecutionOrder(-100)]
    [DisallowMultipleComponent]
    public sealed class PlayerRoomTracker : MonoBehaviour
    {
        public event Action<MapRoom, MapRoom> RoomChanged;
        public MapRoom CurrentRoom { get; private set; }

        private MapRoom[] rooms;

        private void Awake()
        {
            rooms = FindObjectsByType<MapRoom>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        }

        private void LateUpdate()
        {
            Vector2 position = transform.position;
            if (ContainsPlayer(CurrentRoom, position)) return;

            foreach (MapRoom room in rooms)
            {
                if (!ContainsPlayer(room, position)) continue;

                MapRoom previous = CurrentRoom;
                CurrentRoom = room;
                RoomChanged?.Invoke(previous, room);
                return;
            }
        }

        private bool ContainsPlayer(MapRoom room, Vector2 position)
        {
            return room && room.isActiveAndEnabled && room.gameObject.scene == gameObject.scene &&
                room.Bounds.Contains(position);
        }
    }
}
