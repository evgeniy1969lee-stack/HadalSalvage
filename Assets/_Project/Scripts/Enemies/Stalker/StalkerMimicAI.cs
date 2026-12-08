using System;
using System.Collections.Generic;
using HadalSalvage.Core;
using HadalSalvage.Core.Data;
using HadalSalvage.Generation;
using UnityEngine;
using UnityEngine.AI;
using Object = UnityEngine.Object;

namespace HadalSalvage.Enemies.Stalker
{
    /// <summary>
    /// The unkillable Deep Mimic. Thin adapter: wires NoiseBus, PlayerVitalsEvents, lockers, sight and the
    /// NavMesh body into <see cref="StalkerBrain"/>, and turns brain events into damage for the player.
    /// Dev 2 hooks animation/audio to the public events below.
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent))]
    public sealed class StalkerMimicAI : MonoBehaviour, IDamageable
    {
        private const float PerceptionInterval = 0.15f;

        [SerializeField] private EnemyConfigData config;
        [SerializeField] private StalkerTuning tuning = new();
        [SerializeField] private Transform player;
        [SerializeField] private Transform eyes;
        [SerializeField] private LayerMask sightMask = ~0;
        [SerializeField] private LayerMask doorMask = ~0;
        [SerializeField] private EnemySpawnPoint[] patrolPoints;

        private readonly HidableOccupancyTracker _hidables = new();
        private readonly StalkerProfile _profile = new();
        private NavMeshAgent _agent;
        private StalkerNavMeshBody _body;
        private StalkerSenses _senses;
        private StalkerBrain _brain;
        private PlayerContext _target;
        private IReadOnlyList<EnemySpawnPoint> _pendingPatrolPoints;
        private bool _hidablesAssigned;
        private float _nextPerceptionAt;

        public event Action<StalkerStateId, StalkerStateId> OnStateChanged;
        public event Action<IHidable> OnHidingWitnessed;
        public event Action<IHidable> OnPanicGaspHeard;
        public event Action<IHidable> OnGrowl;
        public event Action<IHidable> OnLockerRipped;
        public event Action OnAttack;
        public event Action<float> OnStunned;
        public event Action OnStunRecovered;
        public event Action<IDoor> OnDoorOpening;

        public StalkerStateId State => _brain != null ? _brain.State : StalkerStateId.Patrol;
        public StalkerBrain Brain => _brain;

        public void Configure(EnemyConfigData enemyConfig, PlayerContext playerContext,
            IReadOnlyList<EnemySpawnPoint> roomPoints = null)
        {
            config = enemyConfig;
            _target = playerContext;
            _profile.Load(config, tuning);
            _pendingPatrolPoints = roomPoints ?? _pendingPatrolPoints;
            _body?.SetPatrolPoints(_pendingPatrolPoints ?? patrolPoints);
        }

        /// <summary>Call from the enemy spawner once the floor exists: patrol points plus every locker in spawned rooms.</summary>
        public void ConfigureFloor(GeneratedFloorContext floor)
        {
            if (floor == null) return;
            _pendingPatrolPoints = floor.EnemySpawnPoints;
            _body?.SetPatrolPoints(_pendingPatrolPoints);
            _hidables.Clear();
            _hidablesAssigned = true;
            IReadOnlyList<RoomMetadata> rooms = floor.SpawnedRooms;
            for (int i = 0; rooms != null && i < rooms.Count; i++)
            {
                if (rooms[i] == null) continue;
                foreach (IHidable hidable in rooms[i].GetComponentsInChildren<IHidable>(true)) _hidables.Add(hidable);
            }
        }

        public void RegisterHidable(IHidable hidable)
        {
            _hidablesAssigned = true;
            _hidables.Add(hidable);
        }

        public void TakeDamage(DamageType type, float amount, Vector3 hitPoint) => TakeHarpoonHit();

        /// <summary>Harpoons never kill the Stalker; every hit stuns it.</summary>
        public void TakeHarpoonHit()
        {
            if (isActiveAndEnabled && _brain != null) _brain.Stun(Time.time);
        }

        private void Awake()
        {
            _agent = GetComponent<NavMeshAgent>();
            _profile.Load(config, tuning);
            _body = new StalkerNavMeshBody(_agent, _profile) { DoorMask = doorMask };
            _body.SetPatrolPoints(_pendingPatrolPoints ?? patrolPoints);
            _body.Doors.DoorOpening += door => OnDoorOpening?.Invoke(door);
            _senses = new StalkerSenses(transform);
            _brain = new StalkerBrain(_profile, _body);
            _brain.StateChanged += (from, to) => OnStateChanged?.Invoke(from, to);
            _brain.HidingWitnessed += spot => OnHidingWitnessed?.Invoke(spot.Hidable);
            _brain.PanicGaspHeard += spot => OnPanicGaspHeard?.Invoke(spot.Hidable);
            _brain.Growled += spot => OnGrowl?.Invoke(spot.Hidable);
            _brain.AttackPerformed += BitePlayer;
            _brain.LockerRipped += RipLocker;
            _brain.StunStarted += seconds => OnStunned?.Invoke(seconds);
            _brain.StunEnded += () => OnStunRecovered?.Invoke();
            if (_target == null && player != null)
            {
                _target = new PlayerContext(player.gameObject,
                    damageable: player.GetComponentInChildren<IDamageable>(),
                    lightState: player.GetComponentInChildren<IPlayerLightState>());
            }
        }

        private void OnEnable()
        {
            NoiseBus.OnNoiseEmitted += HearNoise;
            PlayerVitalsEvents.OnBreathHoldState += HearBreath;
            SonarProvider.RegisterTarget(this, SonarBlipType.Enemy);
        }

        private void OnDisable()
        {
            NoiseBus.OnNoiseEmitted -= HearNoise;
            PlayerVitalsEvents.OnBreathHoldState -= HearBreath;
            SonarProvider.UnregisterTarget(this);
            _body?.Stop();
        }

        private void Start()
        {
            if (!_hidablesAssigned) DiscoverSceneHidables();
            _brain.Start(Time.time);
        }

        private void Update()
        {
            float now = Time.time;
            _body.Tick(now);
            if (now >= _nextPerceptionAt)
            {
                _nextPerceptionAt = now + PerceptionInterval;
                Perceive(now);
            }

            _brain.Tick(now);
        }

        private void Perceive(float now)
        {
            // Locker changes first, so "witnessed" is judged on the sight from the previous tick.
            if (_hidables.Poll(out IHidable entered, out IHidable exited))
            {
                if (exited != null) _brain.ReportHidableExited(exited);
                if (entered != null) _brain.ReportHidableEntered(HidableSpot.From(entered, tuning.lockerApproachDistance), now);
            }

            Transform playerTransform = _target?.PlayerTransform;
            bool visible = playerTransform != null && _hidables.Occupied == null &&
                           _senses.CanSee(_target, eyes, _profile, _brain.State == StalkerStateId.Chase, sightMask);
            _brain.ReportSight(visible, playerTransform != null ? playerTransform.position : default, now);
        }

        private void HearNoise(NoiseEvent noise) => _brain?.ReportNoise(noise, Time.time);

        private void HearBreath(bool holding, float panic)
        {
            Transform playerTransform = _target?.PlayerTransform;
            _brain?.ReportBreathHold(holding, panic, playerTransform != null ? playerTransform.position : default, Time.time);
        }

        private void BitePlayer(Vector3 hitPoint)
        {
            IDamageable damageable = _target?.Damageable;
            if (IsAlive(damageable)) damageable.TakeDamage(_profile.attackDamageType, _profile.attackDamage, hitPoint);
            OnAttack?.Invoke();
        }

        private void RipLocker(HidableSpot spot)
        {
            IHidable hidable = spot.Hidable;
            if (tuning.ejectPlayerOnRip && IsAlive(hidable) && hidable.IsOccupied) hidable.Exit(_target);
            IDamageable damageable = _target?.Damageable;
            if (IsAlive(damageable)) damageable.TakeDamage(tuning.lockerRipDamageType, tuning.lockerRipDamage, spot.Position);
            OnLockerRipped?.Invoke(hidable);
        }

        private void DiscoverSceneHidables()
        {
            MonoBehaviour[] behaviours = FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            foreach (MonoBehaviour behaviour in behaviours)
            {
                if (behaviour is IHidable hidable) _hidables.Add(hidable);
            }
        }

        private static bool IsAlive(object target) => target != null && !(target is Object unityObject && unityObject == null);

#if UNITY_EDITOR
        private void OnDrawGizmosSelected()
        {
            Vector3 origin = eyes != null ? eyes.position : transform.position + Vector3.up * 1.6f;
            float dark = config != null ? config.VisionRangeDark : _profile.visionRangeDark;
            float lit = dark * (config != null ? config.VisionRangeLitMultiplier : _profile.visionRangeLitMultiplier);
            Gizmos.color = new Color(0.6f, 0.1f, 0.9f);
            Gizmos.DrawWireSphere(origin, dark);
            Gizmos.color = new Color(1f, 0.85f, 0.2f, 0.5f);
            Gizmos.DrawWireSphere(origin, lit);
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(transform.position, config != null ? config.PanicBreathDetectRadius : _profile.panicBreathDetectRadius);
        }
#endif
    }
}
