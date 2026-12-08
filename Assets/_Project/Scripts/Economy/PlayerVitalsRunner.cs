using HadalSalvage.Core;
using UnityEngine;

namespace HadalSalvage.Economy
{
    /// <summary>
    /// Thin MonoBehaviour adapter hosting <see cref="PlayerVitalsModel"/> on the player rig.
    /// Implements <see cref="IDamageable"/> and broadcasts panic gasps onto <see cref="NoiseBus"/>.
    /// </summary>
    public sealed class PlayerVitalsRunner : MonoBehaviour, IDamageable
    {
        [Header("Vitals Tuning")]
        [SerializeField] private PlayerVitalsConfig config = new PlayerVitalsConfig
        {
            maxOxygen = 100f,
            baseOxygenDrainPerSecond = 0.20f,
            sprintDrainMultiplier = 1.60f,
            swimDrainMultiplier = 1.35f,
            freeCarryWeightKg = 10f,
            overweightDrainPerKg = 0.03f,
            maxOverweightMultiplier = 2.50f,
            suitLeakDrainMultiplier = 2.00f,
            breathHoldPanicStartSeconds = 12.0f,
            breathHoldBreakSeconds = 15.0f,
            breathBreakOxygenPenalty = 4.0f,
            breathRecoveryCooldownSeconds = 3.0f,
            maxVisorCrackStage = 3,
            fatalOnVisorShatter = true,
            defaultElectricShockSeconds = 5.0f
        };

        [Header("Runtime Context")]
        [SerializeField, Min(0.5f)] private float sectorPressureMultiplier = 1.0f;
        [SerializeField, Min(0f)] private float panicGaspNoiseRadius = 4.0f;

        private PlayerVitalsModel _model;
        private float _carryWeightKg;
        private bool _isSprinting;
        private bool _isSwimming;

        public PlayerVitalsModel Model => _model;

        private void Awake()
        {
            _model = new PlayerVitalsModel(config, publishGlobalEvents: true);
        }

        private void OnEnable()
        {
            PlayerVitalsEvents.OnBreathHoldRequested += HandleBreathHoldRequested;
            PlayerVitalsEvents.OnSuitPatchRequested += HandleSuitPatchRequested;
            if (_model != null)
            {
                _model.OnBreathHoldPanicBroken += HandleBreathHoldPanicBroken;
            }
        }

        private void OnDisable()
        {
            PlayerVitalsEvents.OnBreathHoldRequested -= HandleBreathHoldRequested;
            PlayerVitalsEvents.OnSuitPatchRequested -= HandleSuitPatchRequested;
            if (_model != null)
            {
                _model.OnBreathHoldPanicBroken -= HandleBreathHoldPanicBroken;
            }
        }

        private void Update()
        {
            if (_model == null || _model.IsDead)
            {
                return;
            }

            var exertion = new PlayerExertionState(
                sectorPressureMultiplier,
                _carryWeightKg,
                _isSprinting,
                _isSwimming);

            _model.Tick(Time.deltaTime, exertion);
        }

        public void SetSectorPressureMultiplier(float multiplier)
        {
            sectorPressureMultiplier = Mathf.Max(0.5f, multiplier);
        }

        public void SetExertionState(float carryWeightKg, bool isSprinting, bool isSwimming)
        {
            _carryWeightKg = Mathf.Max(0f, carryWeightKg);
            _isSprinting = isSprinting;
            _isSwimming = isSwimming;
        }

        public bool SetBreathHold(bool holding)
        {
            return _model != null && _model.SetBreathHold(holding);
        }

        public void TakeDamage(DamageType type, float amount, Vector3 hitPoint)
        {
            if (_model != null)
            {
                _model.TakeDamage(type, amount, hitPoint);
            }
        }

        public bool RepairSuitLeak()
        {
            return _model != null && _model.RepairSuitLeak();
        }

        public bool RepairVisor(int stages = int.MaxValue)
        {
            return _model != null && _model.RepairVisor(stages);
        }

        public void RefillOxygen(float amount)
        {
            if (_model != null)
            {
                _model.RefillOxygen(amount);
            }
        }

        private void HandleBreathHoldRequested(bool holding)
        {
            SetBreathHold(holding);
        }

        private void HandleSuitPatchRequested()
        {
            RepairSuitLeak();
            RepairVisor();
        }

        private void HandleBreathHoldPanicBroken()
        {
            if (panicGaspNoiseRadius > 0f)
            {
                NoiseBus.Emit(transform.position, panicGaspNoiseRadius, NoiseType.Footstep);
            }
        }
    }
}
