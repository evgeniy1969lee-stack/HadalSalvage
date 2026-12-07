using UnityEngine;

namespace HadalSalvage.Generation
{
    /// <summary>
    /// Marker placed inside room prefabs where loot containers or loose salvage can spawn.
    /// Validated by RoomValidatorWindow (Task 8) and consumed by Loot spawn services.
    /// </summary>
    public sealed class LootSpawnPoint : MonoBehaviour
    {
        [SerializeField, Range(0f, 1f)] private float spawnWeight = 1f;
        [SerializeField] private bool highValueEligible;

        public float SpawnWeight => spawnWeight;
        public bool HighValueEligible => highValueEligible;

#if UNITY_EDITOR
        private void OnDrawGizmosSelected()
        {
            Gizmos.color = highValueEligible ? Color.yellow : new Color(0.2f, 0.85f, 1f);
            Gizmos.DrawWireCube(transform.position + Vector3.up * 0.4f, new Vector3(0.8f, 0.8f, 0.8f));
        }
#endif
    }
}
