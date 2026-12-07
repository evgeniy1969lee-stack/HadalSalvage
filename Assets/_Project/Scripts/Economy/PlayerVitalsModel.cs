using System;
using HadalSalvage.Core;
using UnityEngine;

namespace HadalSalvage.Economy
{
    /// <summary>
    /// Tuning parameters for <see cref="PlayerVitalsModel"/>. Serializable for Inspector binding.
    /// </summary>
    [Serializable]
    public struct PlayerVitalsConfig
    {
        [Min(1f)] public float maxOxygen;
        [Min(0.01f)] public float baseOxygenDrainPerSecond;
        [Min(1f)] public float sprintDrainMultiplier;
        [Min(1f)] public float swimDrainMultiplier;
        [Min(0f)] public float freeCarryWeightKg;
        [Min(0f)] public float overweightDrainPerKg;
        [Min(1f)] public float maxOverweightMultiplier;
        [Min(1f)] public float suitLeakDrainMultiplier;
        [Min(1f)] public float breathHoldPanicStartSeconds;
        [Min(1f)] public float breathHoldBreakSeconds;
        [Min(0f)] public float breathBreakOxygenPenalty;
        [Min(0f)] public float breathRecoveryCooldownSeconds;
        [Min(1)] public int maxVisorCrackStage;
        public bool fatalOnVisorShatter;
        [Min(0.1f)] public float defaultElectricShockSeconds;

        public static PlayerVitalsConfig CreateDefault()
        {
            return new PlayerVitalsConfig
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
        }
    }

    /// <summary>
    /// Per-frame physical state passed into <see cref="PlayerVitalsModel.Tick"/>.
    /// </summary>
    public readonly struct PlayerExertionState
    {
        public float SectorPressureMultiplier { get; }
        public float CarryWeightKg { get; }
        public bool IsSprinting { get; }
        public bool IsSwimming { get; }

        public PlayerExertionState(
            float sectorPressureMultiplier = 1f,
            float carryWeightKg = 0f,
            bool isSprinting = false,
            bool isSwimming = false)
        {
            SectorPressureMultiplier = Mathf.Max(0.1f, sectorPressureMultiplier);
            CarryWeightKg = Mathf.Max(0f, carryWeightKg);
            IsSprinting = isSprinting;
            IsSwimming = isSwimming;
        }
    }

    /// <summary>
    /// Pure C# survival vitals model (no MonoBehaviour) handling oxygen consumption,
    /// pressure/overweight/exertion scaling, suit punctures, visor cracks, electric shock,
    /// and breath-hold suffocation with panic breaks.
    /// </summary>
    public sealed class PlayerVitalsModel : IDamageable
    {
        private readonly PlayerVitalsConfig _config;
        private readonly bool _publishGlobalEvents;

        private float _currentOxygen;
        private bool _hasSuitLeak;
        private int _visorCrackStage;
        private bool _isDead;

        private bool _isHoldingBreath;
        private float _breathHoldSeconds;
        private float _breathPanic;
        private float _breathCooldownRemaining;
        private float _suffocationOxygenDebt;
        private float _electricShockRemaining;

        public float MaxOxygen => _config.maxOxygen;
        public float CurrentOxygen => _currentOxygen;
        public float NormalizedOxygen => _config.maxOxygen > 0f ? _currentOxygen / _config.maxOxygen : 0f;
        public bool HasSuitLeak => _hasSuitLeak;
        public int VisorCrackStage => _visorCrackStage;
        public int MaxVisorCrackStage => _config.maxVisorCrackStage;
        public bool IsDead => _isDead;
        public bool IsHoldingBreath => _isHoldingBreath;
        public float BreathHoldSeconds => _breathHoldSeconds;
        public float BreathPanic => _breathPanic;
        public float SuffocationOxygenDebt => _suffocationOxygenDebt;
        public bool CanHoldBreath => !_isDead && _breathCooldownRemaining <= 0f;
        public float ElectricShockRemaining => _electricShockRemaining;
        public bool IsElectricallyDisabled => _electricShockRemaining > 0f;

        /// <summary>Raised when the player gasps uncontrollably after exceeding safe breath-hold limits.</summary>
        public event Action OnBreathHoldPanicBroken;

        public PlayerVitalsModel(PlayerVitalsConfig config, bool publishGlobalEvents = true)
        {
            _config = SanitizeConfig(config);
            _publishGlobalEvents = publishGlobalEvents;
            _currentOxygen = _config.maxOxygen;
        }

        public float ComputeOverweightMultiplier(float carryWeightKg)
        {
            float excessKg = Mathf.Max(0f, carryWeightKg - _config.freeCarryWeightKg);
            float raw = 1f + excessKg * _config.overweightDrainPerKg;
            return Mathf.Clamp(raw, 1f, _config.maxOverweightMultiplier);
        }

        public float ComputeOxygenDrainRate(PlayerExertionState exertion)
        {
            float rate = _config.baseOxygenDrainPerSecond
                * Mathf.Max(0.1f, exertion.SectorPressureMultiplier)
                * ComputeOverweightMultiplier(exertion.CarryWeightKg);

            if (exertion.IsSprinting)
            {
                rate *= _config.sprintDrainMultiplier;
            }

            if (exertion.IsSwimming)
            {
                rate *= _config.swimDrainMultiplier;
            }

            if (_hasSuitLeak)
            {
                rate *= _config.suitLeakDrainMultiplier;
            }

            return rate;
        }

        public bool SetBreathHold(bool holding)
        {
            if (_isDead)
            {
                return false;
            }

            if (holding)
            {
                if (_isHoldingBreath)
                {
                    return true;
                }

                if (_breathCooldownRemaining > 0f)
                {
                    return false;
                }

                _isHoldingBreath = true;
                PublishBreathHoldState(true, _breathPanic);
                return true;
            }

            if (!_isHoldingBreath)
            {
                return true;
            }

            ReleaseBreathHold(false);
            return true;
        }

        public void Tick(float deltaTime, PlayerExertionState exertion)
        {
            if (_isDead || deltaTime <= 0f)
            {
                return;
            }

            if (_electricShockRemaining > 0f)
            {
                _electricShockRemaining = Mathf.Max(0f, _electricShockRemaining - deltaTime);
            }

            if (_breathCooldownRemaining > 0f)
            {
                _breathCooldownRemaining = Mathf.Max(0f, _breathCooldownRemaining - deltaTime);
            }

            float drainRate = ComputeOxygenDrainRate(exertion);

            if (_isHoldingBreath)
            {
                TickBreathHold(deltaTime, drainRate);
            }
            else
            {
                if (_breathHoldSeconds > 0f)
                {
                    _breathHoldSeconds = Mathf.Max(0f, _breathHoldSeconds - deltaTime * 2f);
                }

                if (_breathPanic > 0f)
                {
                    _breathPanic = Mathf.Max(0f, _breathPanic - deltaTime * 2f);
                    PublishBreathHoldState(false, _breathPanic);
                }

                ConsumeOxygen(drainRate * deltaTime);
            }
        }

        public void TakeDamage(DamageType type, float amount, Vector3 hitPoint)
        {
            if (_isDead)
            {
                return;
            }

            switch (type)
            {
                case DamageType.PhysicalBite:
                    if (amount > 0f)
                    {
                        ConsumeOxygen(amount);
                    }
                    break;

                case DamageType.SuitPuncture:
                    if (!_hasSuitLeak)
                    {
                        _hasSuitLeak = true;
                        if (_publishGlobalEvents)
                        {
                            PlayerVitalsEvents.RaiseSuitLeakChanged(true);
                        }
                    }

                    if (amount > 0f)
                    {
                        ConsumeOxygen(amount);
                    }
                    break;

                case DamageType.VisorCrack:
                    int deltaStages = Mathf.Max(1, Mathf.RoundToInt(amount > 0f ? amount : 1f));
                    int nextStage = Mathf.Clamp(_visorCrackStage + deltaStages, 0, _config.maxVisorCrackStage);
                    if (nextStage != _visorCrackStage)
                    {
                        _visorCrackStage = nextStage;
                        if (_publishGlobalEvents)
                        {
                            PlayerVitalsEvents.RaiseVisorDamageChanged(_visorCrackStage);
                        }
                    }

                    if (_config.fatalOnVisorShatter && _visorCrackStage >= _config.maxVisorCrackStage)
                    {
                        ConsumeOxygen(_currentOxygen);
                    }
                    break;

                case DamageType.ElectricShock:
                    float shockDuration = amount > 0f ? amount : _config.defaultElectricShockSeconds;
                    _electricShockRemaining = Mathf.Max(_electricShockRemaining, shockDuration);
                    break;
            }
        }

        public bool RepairSuitLeak()
        {
            if (_isDead || !_hasSuitLeak)
            {
                return false;
            }

            _hasSuitLeak = false;
            if (_publishGlobalEvents)
            {
                PlayerVitalsEvents.RaiseSuitLeakChanged(false);
            }

            return true;
        }

        public bool RepairVisor(int stages = int.MaxValue)
        {
            if (_isDead || _visorCrackStage <= 0 || stages <= 0)
            {
                return false;
            }

            _visorCrackStage = Mathf.Max(0, _visorCrackStage - stages);
            if (_publishGlobalEvents)
            {
                PlayerVitalsEvents.RaiseVisorDamageChanged(_visorCrackStage);
            }

            return true;
        }

        public void RefillOxygen(float amount)
        {
            if (_isDead || amount <= 0f)
            {
                return;
            }

            float next = Mathf.Min(_config.maxOxygen, _currentOxygen + amount);
            if (!Mathf.Approximately(next, _currentOxygen))
            {
                _currentOxygen = next;
                PublishOxygenChanged();
            }
        }

        private void TickBreathHold(float deltaTime, float activeDrainRate)
        {
            _breathHoldSeconds += deltaTime;
            _suffocationOxygenDebt += activeDrainRate * deltaTime;

            if (_breathHoldSeconds <= _config.breathHoldPanicStartSeconds)
            {
                _breathPanic = 0f;
                PublishBreathHoldState(true, 0f);
                return;
            }

            float panicSpan = Mathf.Max(0.01f, _config.breathHoldBreakSeconds - _config.breathHoldPanicStartSeconds);
            _breathPanic = Mathf.Clamp01((_breathHoldSeconds - _config.breathHoldPanicStartSeconds) / panicSpan);
            PublishBreathHoldState(true, _breathPanic);

            if (_breathHoldSeconds >= _config.breathHoldBreakSeconds)
            {
                ReleaseBreathHold(true);
            }
        }

        private void ReleaseBreathHold(bool brokenByPanic)
        {
            _isHoldingBreath = false;
            float penaltyO2 = _suffocationOxygenDebt + (brokenByPanic ? _config.breathBreakOxygenPenalty : 0f);
            _suffocationOxygenDebt = 0f;
            _breathHoldSeconds = 0f;

            if (brokenByPanic)
            {
                _breathPanic = 1f;
                _breathCooldownRemaining = _config.breathRecoveryCooldownSeconds;
                PublishBreathHoldState(false, 1f);
                OnBreathHoldPanicBroken?.Invoke();
            }
            else
            {
                _breathPanic = 0f;
                PublishBreathHoldState(false, 0f);
            }

            if (penaltyO2 > 0f)
            {
                ConsumeOxygen(penaltyO2);
            }
        }

        private void ConsumeOxygen(float amount)
        {
            if (_isDead || amount <= 0f)
            {
                return;
            }

            float next = Mathf.Max(0f, _currentOxygen - amount);
            if (!Mathf.Approximately(next, _currentOxygen))
            {
                _currentOxygen = next;
                PublishOxygenChanged();
            }

            if (_currentOxygen <= 0f)
            {
                Die();
            }
        }

        private void Die()
        {
            if (_isDead)
            {
                return;
            }

            _isDead = true;
            _isHoldingBreath = false;
            _currentOxygen = 0f;

            if (_publishGlobalEvents)
            {
                PlayerVitalsEvents.RaisePlayerDied();
            }
        }

        private void PublishOxygenChanged()
        {
            if (_publishGlobalEvents)
            {
                PlayerVitalsEvents.RaiseOxygenChanged(NormalizedOxygen);
            }
        }

        private void PublishBreathHoldState(bool holding, float panic)
        {
            if (_publishGlobalEvents)
            {
                PlayerVitalsEvents.RaiseBreathHoldState(holding, panic);
            }
        }

        private static PlayerVitalsConfig SanitizeConfig(PlayerVitalsConfig config)
        {
            config.maxOxygen = Mathf.Max(1f, config.maxOxygen);
            config.baseOxygenDrainPerSecond = Mathf.Max(0.01f, config.baseOxygenDrainPerSecond);
            config.sprintDrainMultiplier = Mathf.Max(1f, config.sprintDrainMultiplier);
            config.swimDrainMultiplier = Mathf.Max(1f, config.swimDrainMultiplier);
            config.freeCarryWeightKg = Mathf.Max(0f, config.freeCarryWeightKg);
            config.overweightDrainPerKg = Mathf.Max(0f, config.overweightDrainPerKg);
            config.maxOverweightMultiplier = Mathf.Max(1f, config.maxOverweightMultiplier);
            config.suitLeakDrainMultiplier = Mathf.Max(1f, config.suitLeakDrainMultiplier);
            config.breathHoldPanicStartSeconds = Mathf.Max(1f, config.breathHoldPanicStartSeconds);
            config.breathHoldBreakSeconds = Mathf.Max(config.breathHoldPanicStartSeconds, config.breathHoldBreakSeconds);
            config.breathBreakOxygenPenalty = Mathf.Max(0f, config.breathBreakOxygenPenalty);
            config.breathRecoveryCooldownSeconds = Mathf.Max(0f, config.breathRecoveryCooldownSeconds);
            config.maxVisorCrackStage = Mathf.Max(1, config.maxVisorCrackStage);
            config.defaultElectricShockSeconds = Mathf.Max(0.1f, config.defaultElectricShockSeconds);
            return config;
        }
    }
}
