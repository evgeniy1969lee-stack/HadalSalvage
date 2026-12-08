using HadalSalvage.Core;
using HadalSalvage.Core.Data;
using UnityEngine;
using UnityEngine.AI;

namespace HadalSalvage.Enemies
{
    [RequireComponent(typeof(NavMeshAgent))]
    public sealed class LightLurkerAI : MonoBehaviour
    {
        public enum BehaviorState
        {
            Ambush,
            Chase,
            ReturnToAmbush
        }

        private const float ThinkInterval = 0.15f;

        [SerializeField] private EnemyConfigData config;
        [SerializeField] private Transform player;
        [SerializeField] private Transform eyes;
        [SerializeField] private LayerMask sightMask = ~0;
        [SerializeField, Min(0f)] private float litChaseMemorySeconds = 1.5f;

        private readonly RaycastHit[] _sightHits = new RaycastHit[8];
        private NavMeshAgent _agent;
        private PlayerContext _target;
        private Vector3 _ambushPosition;
        private Quaternion _ambushRotation;
        private Vector3 _lastDestination;
        private Vector3 _lastKnownLitPosition;
        private float _litChaseMemoryUntil;
        private float _nextThinkAt;
        private float _nextAttackAt;

        public BehaviorState State { get; private set; }

        public void Configure(EnemyConfigData enemyConfig, PlayerContext playerContext)
        {
            config = enemyConfig;
            _target = playerContext;
        }

        private void Awake()
        {
            _agent = GetComponent<NavMeshAgent>();
            _ambushPosition = transform.position;
            _ambushRotation = transform.rotation;
            if (_target == null && player != null)
            {
                _target = new PlayerContext(player.gameObject,
                    damageable: player.GetComponentInChildren<IDamageable>(),
                    lightState: player.GetComponentInChildren<IPlayerLightState>());
            }
        }

        private void OnEnable() => SonarProvider.RegisterTarget(this, SonarBlipType.Enemy);

        private void OnDisable()
        {
            SonarProvider.UnregisterTarget(this);
            State = BehaviorState.Ambush;
            if (CanNavigate)
            {
                _agent.ResetPath();
                _agent.isStopped = true;
            }
        }

        private bool CanNavigate => _agent != null && _agent.isActiveAndEnabled && _agent.isOnNavMesh;

        private void Update()
        {
            float now = Time.time;
            if (now < _nextThinkAt || !CanNavigate)
            {
                return;
            }

            _nextThinkAt = now + ThinkInterval;
            Transform target = _target?.PlayerTransform;
            if (target != null && CanSeeTarget(target))
            {
                _lastKnownLitPosition = target.position;
                _litChaseMemoryUntil = now + litChaseMemorySeconds;
                Chase(target.position, now);
            }
            else if (State == BehaviorState.Chase)
            {
                if (IsTargetLightOn() && now < _litChaseMemoryUntil)
                {
                    Chase(_lastKnownLitPosition, now);
                    return;
                }

                State = BehaviorState.ReturnToAmbush;
                _agent.ResetPath();
                _agent.speed = config != null ? config.PatrolSpeed : 2.2f;
                _agent.isStopped = false;
                if (!_agent.SetDestination(_ambushPosition))
                {
                    SettleIntoAmbush();
                }
            }
            else if (State == BehaviorState.ReturnToAmbush && !_agent.pathPending &&
                     (!_agent.hasPath || _agent.remainingDistance <= Mathf.Max(0.2f, _agent.stoppingDistance)))
            {
                SettleIntoAmbush();
            }
        }

        private bool IsTargetLightOn()
        {
            IPlayerLightState light = _target?.LightState;
            return light != null && !(light is Object source && source == null) && light.IsLightOn;
        }

        private bool CanSeeTarget(Transform target)
        {
            bool acquiring = State != BehaviorState.Chase;
            if (acquiring && !IsTargetLightOn())
            {
                return false;
            }

            Vector3 eyePosition = eyes != null ? eyes.position : transform.position + Vector3.up * 1.2f;
            Transform camera = _target.CameraTransform;
            Vector3 aimPoint = camera != null ? camera.position : target.position + Vector3.up * 1.2f;
            Vector3 offset = aimPoint - eyePosition;
            float viewRange = config != null ? config.VisionRangeDark * config.VisionRangeLitMultiplier : 20f;
            if (offset.sqrMagnitude > viewRange * viewRange)
            {
                return false;
            }

            float distance = offset.magnitude;
            if (distance <= Mathf.Epsilon)
            {
                return true;
            }

            Vector3 direction = offset / distance;
            if (acquiring)
            {
                Vector3 forward = eyes != null ? eyes.forward : transform.forward;
                float halfAngle = config != null ? config.VisionHalfAngleDeg : 55f;
                if (Vector3.Dot(forward, direction) < Mathf.Cos(halfAngle * Mathf.Deg2Rad))
                {
                    return false;
                }
            }

            Transform playerRoot = _target.PlayerObject != null ? _target.PlayerObject.transform : target;
            return HasUnobstructedLineOfSight(eyePosition, direction, distance, playerRoot);
        }

        private bool HasUnobstructedLineOfSight(Vector3 origin, Vector3 direction, float distance, Transform playerRoot)
        {
            int count = Physics.RaycastNonAlloc(origin, direction, _sightHits, distance, sightMask, QueryTriggerInteraction.Ignore);
            float nearestDistance = float.PositiveInfinity;
            Transform nearestHit = null;

            for (int i = 0; i < count; i++)
            {
                Collider hitCollider = _sightHits[i].collider;
                if (hitCollider == null || hitCollider.transform.IsChildOf(transform))
                {
                    continue;
                }

                if (_sightHits[i].distance < nearestDistance)
                {
                    nearestDistance = _sightHits[i].distance;
                    nearestHit = hitCollider.transform;
                }
            }

            return nearestHit == null || nearestHit.IsChildOf(playerRoot);
        }

        private void Chase(Vector3 destination, float now)
        {
            bool starting = State != BehaviorState.Chase;
            State = BehaviorState.Chase;
            _agent.speed = config != null ? config.ChaseSpeed : 5f;
            float attackRange = config != null ? config.AttackRange : 1.8f;
            if ((destination - transform.position).sqrMagnitude <= attackRange * attackRange)
            {
                _agent.ResetPath();
                _agent.isStopped = true;
                IDamageable damageable = _target.Damageable;
                if (now >= _nextAttackAt && damageable != null &&
                    !(damageable is Object receiver && receiver == null))
                {
                    _nextAttackAt = now + (config != null ? config.AttackCooldownSeconds : 1.5f);
                    damageable.TakeDamage(config != null ? config.PrimaryDamageType : DamageType.PhysicalBite,
                        config != null ? config.DamageAmount : 20f, destination);
                }

                return;
            }

            _agent.isStopped = false;
            if (starting || (!_agent.pathPending &&
                (!_agent.hasPath || (destination - _lastDestination).sqrMagnitude >= 0.25f)))
            {
                _agent.SetDestination(destination);
                _lastDestination = destination;
            }
        }

        private void SettleIntoAmbush()
        {
            State = BehaviorState.Ambush;
            _agent.ResetPath();
            _agent.isStopped = true;
            transform.rotation = _ambushRotation;
        }
    }
}
