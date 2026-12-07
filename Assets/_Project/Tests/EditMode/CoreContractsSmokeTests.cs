using HadalSalvage.Core;
using NUnit.Framework;
using UnityEngine;

namespace HadalSalvage.Tests.EditMode
{
    public sealed class CoreContractsSmokeTests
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
        public void NoiseBus_Emit_DeliversPayloadToSubscribers()
        {
            NoiseEvent received = default;
            int callCount = 0;

            NoiseBus.OnNoiseEmitted += e =>
            {
                received = e;
                callCount++;
            };

            var origin = new Vector3(4f, 0f, 8f);
            NoiseBus.Emit(origin, 25f, NoiseType.SonarPing);

            Assert.That(callCount, Is.EqualTo(1));
            Assert.That(received.Position, Is.EqualTo(origin));
            Assert.That(received.Radius, Is.EqualTo(25f));
            Assert.That(received.Type, Is.EqualTo(NoiseType.SonarPing));
        }

        [Test]
        public void NoiseBus_Emit_IgnoresNonPositiveRadius()
        {
            int callCount = 0;
            NoiseBus.OnNoiseEmitted += _ => callCount++;

            NoiseBus.Emit(Vector3.zero, 0f, NoiseType.Footstep);
            NoiseBus.Emit(Vector3.zero, -5f, NoiseType.Footstep);

            Assert.That(callCount, Is.EqualTo(0));
        }

        [Test]
        public void PlayerVitalsEvents_RaiseMethods_InvokeSubscribers()
        {
            float lastOxygen = -1f;
            bool lastLeak = false;
            int lastVisor = -1;
            bool lastHolding = false;
            float lastPanic = -1f;
            bool died = false;

            PlayerVitalsEvents.OnOxygenChanged += o2 => lastOxygen = o2;
            PlayerVitalsEvents.OnSuitLeakChanged += leak => lastLeak = leak;
            PlayerVitalsEvents.OnVisorDamageChanged += stage => lastVisor = stage;
            PlayerVitalsEvents.OnBreathHoldState += (holding, panic) =>
            {
                lastHolding = holding;
                lastPanic = panic;
            };
            PlayerVitalsEvents.OnPlayerDied += () => died = true;

            PlayerVitalsEvents.RaiseOxygenChanged(0.65f);
            PlayerVitalsEvents.RaiseSuitLeakChanged(true);
            PlayerVitalsEvents.RaiseVisorDamageChanged(2);
            PlayerVitalsEvents.RaiseBreathHoldState(true, 1.5f);
            PlayerVitalsEvents.RaisePlayerDied();

            Assert.That(lastOxygen, Is.EqualTo(0.65f).Within(0.0001f));
            Assert.That(lastLeak, Is.True);
            Assert.That(lastVisor, Is.EqualTo(2));
            Assert.That(lastHolding, Is.True);
            Assert.That(lastPanic, Is.EqualTo(1f).Within(0.0001f));
            Assert.That(died, Is.True);
        }
    }
}
