using UnityEngine;

namespace HadalSalvage.Core.Data
{
    public enum EnemyArchetype
    {
        BlindScavenger = 0,
        LightLurker = 1,
        StalkerMimic = 2,
        ElectroJellyfish = 3,
        CeilingPuffer = 4
    }

    [CreateAssetMenu(fileName = "EnemyConfigData", menuName = "Hadal Salvage/Data/Enemy Config")]
    public class EnemyConfigData : ScriptableObject
    {
        [Header("Identity")]
        [SerializeField] private string enemyId = "enemy_default";
        [SerializeField] private string displayNameLocKey = "enemy.unknown.name";
        [SerializeField] private EnemyArchetype archetype = EnemyArchetype.BlindScavenger;
        [SerializeField, Range(1, 4)] private int minSectorTier = 1;

        [Header("Movement")]
        [SerializeField, Min(0.1f)] private float patrolSpeed = 2.2f;
        [SerializeField, Min(0.1f)] private float investigateSpeed = 3.4f;
        [SerializeField, Min(0.1f)] private float chaseSpeed = 5.0f;

        [Header("Perception")]
        [SerializeField, Min(0f)] private float hearingMultiplier = 1.0f;
        [SerializeField, Min(0f)] private float visionRangeDark = 8.0f;
        [SerializeField, Min(1f)] private float visionRangeLitMultiplier = 2.5f;
        [SerializeField, Range(5f, 180f)] private float visionHalfAngleDeg = 55f;
        [SerializeField, Min(0f)] private float lockerMemoryWindowSeconds = 2.5f;
        [SerializeField, Min(0f)] private float panicBreathDetectRadius = 3.5f;

        [Header("Combat & Stun")]
        [SerializeField, Min(0.1f)] private float attackRange = 1.8f;
        [SerializeField, Min(0.1f)] private float attackCooldownSeconds = 1.5f;
        [SerializeField] private DamageType primaryDamageType = DamageType.SuitPuncture;
        [SerializeField, Min(0f)] private float damageAmount = 20f;
        [SerializeField, Min(0f)] private float harpoonStunSeconds = 3.5f;
        [SerializeField] private bool isKillable;

        [Header("Prefab")]
        [SerializeField] private GameObject enemyPrefab;

        public string EnemyId => enemyId;
        public string DisplayNameLocKey => displayNameLocKey;
        public EnemyArchetype Archetype => archetype;
        public int MinSectorTier => minSectorTier;
        public float PatrolSpeed => patrolSpeed;
        public float InvestigateSpeed => investigateSpeed;
        public float ChaseSpeed => chaseSpeed;
        public float HearingMultiplier => hearingMultiplier;
        public float VisionRangeDark => visionRangeDark;
        public float VisionRangeLitMultiplier => visionRangeLitMultiplier;
        public float VisionHalfAngleDeg => visionHalfAngleDeg;
        public float LockerMemoryWindowSeconds => lockerMemoryWindowSeconds;
        public float PanicBreathDetectRadius => panicBreathDetectRadius;
        public float AttackRange => attackRange;
        public float AttackCooldownSeconds => attackCooldownSeconds;
        public DamageType PrimaryDamageType => primaryDamageType;
        public float DamageAmount => damageAmount;
        public float HarpoonStunSeconds => harpoonStunSeconds;
        public bool IsKillable => isKillable;
        public GameObject EnemyPrefab => enemyPrefab;

        private void OnValidate()
        {
            minSectorTier = Mathf.Clamp(minSectorTier, 1, 4);
            patrolSpeed = Mathf.Max(0.1f, patrolSpeed);
            investigateSpeed = Mathf.Max(0.1f, investigateSpeed);
            chaseSpeed = Mathf.Max(0.1f, chaseSpeed);
            hearingMultiplier = Mathf.Max(0f, hearingMultiplier);
            visionRangeDark = Mathf.Max(0f, visionRangeDark);
            visionRangeLitMultiplier = Mathf.Max(1f, visionRangeLitMultiplier);
            visionHalfAngleDeg = Mathf.Clamp(visionHalfAngleDeg, 5f, 180f);
            attackRange = Mathf.Max(0.1f, attackRange);
            attackCooldownSeconds = Mathf.Max(0.1f, attackCooldownSeconds);
            damageAmount = Mathf.Max(0f, damageAmount);
            harpoonStunSeconds = Mathf.Max(0f, harpoonStunSeconds);
        }
    }
}
