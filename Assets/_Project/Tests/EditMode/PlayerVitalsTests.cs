using HadalSalvage.Core;
using HadalSalvage.Economy;
using NUnit.Framework;
using UnityEngine;

namespace HadalSalvage.Tests.EditMode
{
    public sealed class PlayerVitalsTests
    {
        [SetUp]
        public void SetUp()
        {
            NoiseBus.Clear();
            PlayerVitalsEvents.Clear();
        }

        [TearDown]
        public void TearDown()
        {
            NoiseBus.Clear();
            PlayerVitalsEvents.Clear();
        }

        [Test]
        public void OxygenDrain_ScalesWithPressureOverweightSprintAndSwim()
        {
            var cfg = PlayerVitalsConfig.CreateDefault();
            cfg.baseOxygenDrainPerSecond = 1.0f;
            cfg.freeCarryWeightKg = 10f;
            cfg.overweightDrainPerKg = 0.05f;
            cfg.sprintDrainMultiplier = 1.5f;
            cfg.swimDrainMultiplier = 1.2f;

            var model = new PlayerVitalsModel(cfg);
            // Pressure 2.0 * Overweight (1 + (20-10)*0.05 = 1.5) * Sprint 1.5 * Swim 1.2 = 5.4 / sec
            var exertion = new PlayerExertionState(
                sectorPressureMultiplier: 2.0f,
                carryWeightKg: 20f,
                isSprinting: true,
                isSwimming: true);

            float rate = model.ComputeOxygenDrainRate(exertion);
            Assert.That(rate, Is.EqualTo(5.4f).Within(0.0001f));

            model.Tick(2.0f, exertion);
            Assert.That(model.CurrentOxygen, Is.EqualTo(100f - 10.8f).Within(0.001f));
        }

        [Test]
        public void SuitPuncture_DoublesOxygenDrain_AndRepairRestoresNormalDrain()
        {
            var cfg = PlayerVitalsConfig.CreateDefault();
            cfg.baseOxygenDrainPerSecond = 1.0f;
            cfg.suitLeakDrainMultiplier = 2.0f;

            var model = new PlayerVitalsModel(cfg);
            var idle = new PlayerExertionState(1.0f, 0f, false, false);

            bool lastLeakEvent = false;
            int leakEventCount = 0;
            PlayerVitalsEvents.OnSuitLeakChanged += leaked =>
            {
                lastLeakEvent = leaked;
                leakEventCount++;
            };

            Assert.That(model.ComputeOxygenDrainRate(idle), Is.EqualTo(1.0f).Within(0.0001f));

            model.TakeDamage(DamageType.SuitPuncture, 5f, Vector3.zero);
            Assert.That(model.HasSuitLeak, Is.True);
            Assert.That(lastLeakEvent, Is.True);
            Assert.That(leakEventCount, Is.EqualTo(1));
            Assert.That(model.CurrentOxygen, Is.EqualTo(95f).Within(0.001f));
            Assert.That(model.ComputeOxygenDrainRate(idle), Is.EqualTo(2.0f).Within(0.0001f));

            model.Tick(3.0f, idle);
            Assert.That(model.CurrentOxygen, Is.EqualTo(89f).Within(0.001f));

            bool repaired = model.RepairSuitLeak();
            Assert.That(repaired, Is.True);
            Assert.That(model.HasSuitLeak, Is.False);
            Assert.That(lastLeakEvent, Is.False);
            Assert.That(leakEventCount, Is.EqualTo(2));
            Assert.That(model.ComputeOxygenDrainRate(idle), Is.EqualTo(1.0f).Within(0.0001f));
        }

        [Test]
        public void BreathHold_DelaysDrainUntil12s_ThenPanicsAndBreaks()
        {
            var cfg = PlayerVitalsConfig.CreateDefault();
            cfg.baseOxygenDrainPerSecond = 1.0f;
            cfg.breathHoldPanicStartSeconds = 12.0f;
            cfg.breathHoldBreakSeconds = 15.0f;
            cfg.breathBreakOxygenPenalty = 4.0f;

            var model = new PlayerVitalsModel(cfg);
            var idle = new PlayerExertionState(1.0f, 0f, false, false);

            bool lastHolding = false;
            float lastPanic = -1f;
            int panicBrokenCount = 0;

            PlayerVitalsEvents.OnBreathHoldState += (holding, panic) =>
            {
                lastHolding = holding;
                lastPanic = panic;
            };
            model.OnBreathHoldPanicBroken += () => panicBrokenCount++;

            Assert.That(model.SetBreathHold(true), Is.True);

            // First 12 seconds: no direct O2 drop, panic stays 0, hidden debt accumulates
            model.Tick(12.0f, idle);
            Assert.That(model.IsHoldingBreath, Is.True);
            Assert.That(model.CurrentOxygen, Is.EqualTo(100f).Within(0.001f));
            Assert.That(model.BreathPanic, Is.EqualTo(0f).Within(0.001f));
            Assert.That(model.SuffocationOxygenDebt, Is.EqualTo(12f).Within(0.001f));

            // 1.5s into panic window (13.5s total): panic = 0.5
            model.Tick(1.5f, idle);
            Assert.That(model.IsHoldingBreath, Is.True);
            Assert.That(model.BreathPanic, Is.EqualTo(0.5f).Within(0.001f));
            Assert.That(lastHolding, Is.True);
            Assert.That(lastPanic, Is.EqualTo(0.5f).Within(0.001f));

            // Reach 15.0s: breath breaks, debt (15) + panic penalty (4) = 19 O2 consumed
            model.Tick(1.5f, idle);
            Assert.That(model.IsHoldingBreath, Is.False);
            Assert.That(panicBrokenCount, Is.EqualTo(1));
            Assert.That(lastHolding, Is.False);
            Assert.That(lastPanic, Is.EqualTo(1.0f).Within(0.001f));
            Assert.That(model.CurrentOxygen, Is.EqualTo(81f).Within(0.001f));
            Assert.That(model.CanHoldBreath, Is.False);
        }

        [Test]
        public void BreathHoldRecovery_PublishesPanicDecayThroughZero()
        {
            var cfg = PlayerVitalsConfig.CreateDefault();
            var model = new PlayerVitalsModel(cfg);
            var idle = new PlayerExertionState(1f, 0f, false, false);

            Assert.That(model.SetBreathHold(true), Is.True);
            model.Tick(cfg.breathHoldBreakSeconds, idle);

            var recoveryEvents = new System.Collections.Generic.List<(bool Holding, float Panic)>();
            PlayerVitalsEvents.OnBreathHoldState += (holding, panic) => recoveryEvents.Add((holding, panic));

            model.Tick(0.125f, idle);
            model.Tick(0.125f, idle);
            model.Tick(0.375f, idle);
            model.Tick(0.125f, idle);

            Assert.That(recoveryEvents, Is.EqualTo(new[] { (false, 0.75f), (false, 0.5f), (false, 0f) }));
        }

        [Test]
        public void OxygenReachingZero_TriggersDeathOnce()
        {
            var cfg = PlayerVitalsConfig.CreateDefault();
            cfg.maxOxygen = 10f;
            cfg.baseOxygenDrainPerSecond = 5f;

            var model = new PlayerVitalsModel(cfg);
            var idle = new PlayerExertionState(1.0f, 0f, false, false);

            int deathCount = 0;
            float lastNormalizedO2 = 1f;
            PlayerVitalsEvents.OnPlayerDied += () => deathCount++;
            PlayerVitalsEvents.OnOxygenChanged += o2 => lastNormalizedO2 = o2;

            model.Tick(2.5f, idle);

            Assert.That(model.IsDead, Is.True);
            Assert.That(model.CurrentOxygen, Is.EqualTo(0f));
            Assert.That(lastNormalizedO2, Is.EqualTo(0f));
            Assert.That(deathCount, Is.EqualTo(1));

            // Further ticks or damage must not re-fire death
            model.Tick(5.0f, idle);
            model.TakeDamage(DamageType.PhysicalBite, 25f, Vector3.zero);
            Assert.That(deathCount, Is.EqualTo(1));
        }

        [Test]
        public void VisorCrackAndElectricShock_UpdateStateAndEventsProperly()
        {
            var cfg = PlayerVitalsConfig.CreateDefault();
            cfg.maxVisorCrackStage = 3;
            cfg.fatalOnVisorShatter = true;
            cfg.defaultElectricShockSeconds = 5f;

            var model = new PlayerVitalsModel(cfg);
            var idle = new PlayerExertionState(1.0f, 0f, false, false);

            int lastVisorStage = 0;
            PlayerVitalsEvents.OnVisorDamageChanged += s => lastVisorStage = s;

            // Electric shock disables equipment for 5s without killing
            model.TakeDamage(DamageType.ElectricShock, 5f, Vector3.zero);
            Assert.That(model.IsElectricallyDisabled, Is.True);
            Assert.That(model.IsDead, Is.False);

            model.Tick(5.1f, idle);
            Assert.That(model.IsElectricallyDisabled, Is.False);

            // Visor cracks 1 -> 2 -> 3 (shatter)
            model.TakeDamage(DamageType.VisorCrack, 1f, Vector3.zero);
            Assert.That(model.VisorCrackStage, Is.EqualTo(1));
            Assert.That(lastVisorStage, Is.EqualTo(1));
            Assert.That(model.IsDead, Is.False);

            model.TakeDamage(DamageType.VisorCrack, 2f, Vector3.zero);
            Assert.That(model.VisorCrackStage, Is.EqualTo(3));
            Assert.That(lastVisorStage, Is.EqualTo(3));
            Assert.That(model.IsDead, Is.True);
        }
    }
}
