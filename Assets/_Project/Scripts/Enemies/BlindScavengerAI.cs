using System.Collections.Generic;
using HadalSalvage.Core;
using HadalSalvage.Core.Data;
using HadalSalvage.Economy;
using HadalSalvage.Generation;
using UnityEngine;
using UnityEngine.AI;

namespace HadalSalvage.Enemies
{
    [RequireComponent(typeof(NavMeshAgent))]
    public sealed class BlindScavengerAI : MonoBehaviour, IDamageable
    {
        public enum BehaviorState
        {
            Patrol,
            Investigate,
            Stunned
        }

        [SerializeField] private EnemyConfigData config;
        [SerializeField] private PlayerVitalsRunner playerVitals;
        [SerializeField] private EnemySpawnPoint[] patrolPoints;

        private NavMeshAgent _agent;
        private NavMeshPath _path;
        private Transform _player;
        private IDamageable _playerDamageable;
        private IReadOnlyList<EnemySpawnPoint> _patrolPoints;
        private int _lastPatrolIndex = -1;
        private Vector3 _heardPosition;
        private bool _needsInvestigationPath;
        private float _stunnedUntil;
        private float _nextAttackAt;
        private float _nextPatrolAt;
        private float _progressDeadline;
        private float _lastRemainingDistance;

        public BehaviorState State { get; private set; }

        public void Configure(EnemyConfigData enemyConfig, PlayerContext player, IReadOnlyList<EnemySpawnPoint> roomPoints)
        {
            config = enemyConfig;
            _player = player?.PlayerTransform;
            _playerDamageable = player?.Damageable;
            _patrolPoints = roomPoints ?? patrolPoints;
            _lastPatrolIndex = -1;
        }

        private void Awake()
        {
            _agent = GetComponent<NavMeshAgent>();
            _path = new NavMeshPath();
            if (_player == null && playerVitals != null)
            {
                _player = playerVitals.transform;
                _playerDamageable = playerVitals;
            }

            _patrolPoints ??= patrolPoints;
        }

        private void OnEnable()
        {
            NoiseBus.OnNoiseEmitted += HearNoise;
            SonarProvider.RegisterTarget(this, SonarBlipType.Enemy);
        }

        private void OnDisable()
        {
            NoiseBus.OnNoiseEmitted -= HearNoise;
            SonarProvider.UnregisterTarget(this);
            if (CanNavigate)
            {
                _agent.ResetPath();
                _agent.isStopped = true;
            }

            _needsInvestigationPath = State == BehaviorState.Investigate;
        }

        public void TakeDamage(DamageType type, float amount, Vector3 hitPoint) => TakeHarpoonHit();

        public void TakeHarpoonHit()
        {
            if (!isActiveAndEnabled)
            {
                return;
            }

            State = BehaviorState.Stunned;
            _stunnedUntil = Time.time + (config != null ? config.HarpoonStunSeconds : 3.5f);
            _needsInvestigationPath = false;
            if (CanNavigate)
            {
                _agent.ResetPath();
                _agent.isStopped = true;
            }
        }

        private bool CanNavigate => _agent != null && _agent.isActiveAndEnabled && _agent.isOnNavMesh;

        private void HearNoise(NoiseEvent noise)
        {
            float range = noise.Radius * (config != null ? config.HearingMultiplier : 1f);
            if (State == BehaviorState.Stunned || range <= 0f ||
                (noise.Position - transform.position).sqrMagnitude > range * range)
            {
                return;
            }

            State = BehaviorState.Investigate;
            _heardPosition = noise.Position;
            _needsInvestigationPath = true;
        }

        private void Update()
        {
            float now = Time.time;
            if (State == BehaviorState.Stunned)
            {
                if (now < _stunnedUntil)
                {
                    return;
                }

                State = BehaviorState.Patrol;
            }

            if (!CanNavigate)
            {
                return;
            }

            _agent.isStopped = false;
            if (State == BehaviorState.Investigate)
            {
                if (TryAttackPlayer(now))
                {
                    _agent.isStopped = true;
                    _progressDeadline = now + 2f;
                    return;
                }

                if (_needsInvestigationPath)
                {
                    _needsInvestigationPath = false;
                    if (TryMoveTo(_heardPosition, config != null ? config.InvestigateSpeed : 3.4f, now))
                    {
                        return;
                    }
                }
                else if (!RouteFinished(now))
                {
                    return;
                }

                _agent.ResetPath();
                State = BehaviorState.Patrol;
            }

            if (now >= _nextPatrolAt && RouteFinished(now))
            {
                PickPatrolPoint(now);
            }
        }

        private bool TryAttackPlayer(float now)
        {
            if (_player == null || _playerDamageable == null ||
                (_playerDamageable is Object receiver && receiver == null))
            {
                return false;
            }

            Vector3 hitPoint = _player.position;
            float range = config != null ? config.AttackRange : 1.8f;
            if ((hitPoint - transform.position).sqrMagnitude >= range * range)
            {
                return false;
            }

            if (now >= _nextAttackAt)
            {
                _nextAttackAt = now + (config != null ? config.AttackCooldownSeconds : 1.5f);
                _playerDamageable.TakeDamage(DamageType.SuitPuncture, config != null ? config.DamageAmount : 20f, hitPoint);
            }

            return true;
        }

        private void PickPatrolPoint(float now)
        {
            _agent.ResetPath();
            _nextPatrolAt = now + 0.5f;
            int count = _patrolPoints?.Count ?? 0;
            if (count == 0)
            {
                return;
            }

            int first = Random.Range(0, count);
            float speed = config != null ? config.PatrolSpeed : 2.2f;
            for (int offset = 0; offset < count; offset++)
            {
                int index = (first + offset) % count;
                EnemySpawnPoint point = _patrolPoints[index];
                if (point != null && (index != _lastPatrolIndex || count == 1) &&
                    TryMoveTo(point.transform.position, speed, now))
                {
                    _lastPatrolIndex = index;
                    return;
                }
            }

            _lastPatrolIndex = -1;
        }

        private bool TryMoveTo(Vector3 position, float speed, float now)
        {
            var filter = new NavMeshQueryFilter { agentTypeID = _agent.agentTypeID, areaMask = _agent.areaMask };
            if (!NavMesh.SamplePosition(position, out NavMeshHit hit, 2f, filter) ||
                !_agent.CalculatePath(hit.position, _path) || _path.status != NavMeshPathStatus.PathComplete ||
                !_agent.SetPath(_path))
            {
                return false;
            }

            _agent.speed = speed;
            _lastRemainingDistance = float.PositiveInfinity;
            _progressDeadline = now + 2f;
            return true;
        }

        private bool RouteFinished(float now)
        {
            if (_agent.pathPending)
            {
                return false;
            }

            float remaining = _agent.remainingDistance;
            if (!_agent.hasPath || _agent.pathStatus != NavMeshPathStatus.PathComplete ||
                remaining <= Mathf.Max(_agent.stoppingDistance, 0.15f))
            {
                return true;
            }

            if (remaining < _lastRemainingDistance - 0.1f)
            {
                _lastRemainingDistance = remaining;
                _progressDeadline = now + 2f;
            }

            return now >= _progressDeadline;
        }
    }
}
