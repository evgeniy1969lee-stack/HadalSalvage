using UnityEngine;

namespace HadalSalvage.Generation
{
    /// <summary>
    /// Marker placed inside room prefabs indicating a valid NavMesh patrol/spawn anchor for enemies.
    /// </summary>
    public sealed class EnemySpawnPoint : MonoBehaviour
    {
        [SerializeField, Min(0)] private int minGraphDepthFromStart = 2;

        public int MinGraphDepthFromStart => minGraphDepthFromStart;

#if UNITY_EDITOR
        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.35f, 0.25f);
            Gizmos.DrawWireSphere(transform.position + Vector3.up * 0.9f, 0.45f);
        }
#endif
    }
}
