using UnityEngine;

namespace HadalSalvage.Generation
{
    public enum DoorSocketState
    {
        Open = 0,
        Connected = 1,
        Capped = 2
    }

    /// <summary>
    /// Marks a modular room connection point on a room prefab perimeter.
    /// Local +Z (transform.forward) MUST point strictly outward from the room center.
    /// </summary>
    public sealed class DoorSocket : MonoBehaviour
    {
        [SerializeField] private string socketTag = "Standard";
        [SerializeField, Min(0.5f)] private float doorwayWidth = 2.0f;
        [SerializeField, Min(1.0f)] private float doorwayHeight = 2.6f;

        private DoorSocketState _state = DoorSocketState.Open;

        public string SocketTag => socketTag;
        public float DoorwayWidth => doorwayWidth;
        public float DoorwayHeight => doorwayHeight;
        public DoorSocketState State => _state;

        public void SetState(DoorSocketState newState)
        {
            _state = newState;
        }

#if UNITY_EDITOR
        private void OnDrawGizmos()
        {
            Gizmos.color = _state == DoorSocketState.Connected
                ? Color.green
                : (_state == DoorSocketState.Capped ? Color.red : Color.cyan);

            Vector3 pos = transform.position;
            Vector3 fwd = transform.forward;
            Gizmos.DrawSphere(pos, 0.18f);
            Gizmos.DrawLine(pos, pos + fwd * 1.25f);
        }
#endif
    }
}
