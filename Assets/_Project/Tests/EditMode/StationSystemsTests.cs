using System.Collections;
using System.Linq;
using HadalSalvage.Core;
using HadalSalvage.Enemies;
using HadalSalvage.Generation;
using NUnit.Framework;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.TestTools;

namespace HadalSalvage.Tests.EditMode
{
    public sealed class StationSystemsTests
    {
        [Test]
        public void Sonar_ReturnsTypedContactsUpTo25Meters()
        {
            var root = new GameObject("Sonar test");
            ISonarProvider sonar = root.AddComponent<SonarProvider>();
            Transform enemy = CreateTarget("Enemy", root.transform, Vector3.right * 8f);
            Transform exit = CreateTarget("Exit", root.transform, Vector3.up * 25f);
            Transform loot = CreateTarget("Valuable salvage", root.transform, Vector3.forward * 12f);
            Transform beyondRange = CreateTarget("Outside range", root.transform, Vector3.right * 25.01f);
            SonarProvider.RegisterTarget(enemy, SonarBlipType.Enemy);
            SonarProvider.RegisterTarget(exit, SonarBlipType.Extraction);
            SonarProvider.RegisterTarget(loot, SonarBlipType.HighValueLoot);
            SonarProvider.RegisterTarget(beyondRange, SonarBlipType.Enemy);
            try
            {
                var contacts = sonar.GetBlipsInRadius(Vector3.zero, 60f);
                Assert.That(contacts.Select(contact => (contact.WorldPosition, contact.Type)), Is.EquivalentTo(new[]
                {
                    (enemy.position, SonarBlipType.Enemy),
                    (exit.position, SonarBlipType.Extraction),
                    (loot.position, SonarBlipType.HighValueLoot)
                }));

                loot.gameObject.SetActive(false);
                Assert.That(sonar.GetBlipsInRadius(Vector3.zero, 12f).Single().Type, Is.EqualTo(SonarBlipType.Enemy));
            }
            finally
            {
                SonarProvider.UnregisterTarget(enemy);
                SonarProvider.UnregisterTarget(exit);
                SonarProvider.UnregisterTarget(loot);
                SonarProvider.UnregisterTarget(beyondRange);
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void WeldedDoor_RequiresFullCutBeforePlayerOrEnemyCanToggle()
        {
            var root = new GameObject("Welded door");
            var door = root.AddComponent<StationDoor>();
            var blocker = root.AddComponent<BoxCollider>();
            var fields = new SerializedObject(door);
            fields.FindProperty("state").enumValueIndex = (int)StationDoor.DoorState.Welded;
            fields.FindProperty("blockingCollider").objectReferenceValue = blocker;
            fields.ApplyModifiedPropertiesWithoutUndo();
            IDoor bulkhead = door;
            IInteractable interactable = door;
            var player = new PlayerContext(hasCutter: true);
            try
            {
                interactable.Interact(player);
                bulkhead.Toggle(byEnemy: true);
                bulkhead.CutProgress(-0.5f);
                bulkhead.CutProgress(0.75f);
                Assert.That(bulkhead.IsWelded, Is.True);
                Assert.That(bulkhead.IsOpen, Is.False);
                Assert.That(door.WeldCutProgress, Is.EqualTo(0.75f));
                Assert.That(blocker.enabled, Is.True);

                bulkhead.CutProgress(0.5f);
                Assert.That(door.WeldCutProgress, Is.EqualTo(1f));
                Assert.That(bulkhead.IsWelded, Is.False);
                Assert.That(bulkhead.IsOpen, Is.True);
                Assert.That(blocker.enabled, Is.False);

                interactable.Interact(player);
                Assert.That(door.State, Is.EqualTo(StationDoor.DoorState.Closed));
                Assert.That(blocker.enabled, Is.True);
                bulkhead.Toggle(byEnemy: true);
                Assert.That(bulkhead.IsOpen, Is.True);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [UnityTest]
        public IEnumerator LightLurker_RequiresLitUnobstructedConeAndLosesTargetBehindWall()
        {
            yield return new EnterPlayMode();
            yield return CheckLurkerInPlayMode();
            yield return new ExitPlayMode();
        }

        private static IEnumerator CheckLurkerInPlayMode()
        {
            var root = new GameObject("Lurker test room");
            try
            {
                var surface = root.AddComponent<NavMeshSurface>();
                surface.collectObjects = CollectObjects.Children;
                surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
                var ground = CreateTarget("Floor", root.transform, Vector3.down * 0.25f);
                ground.gameObject.AddComponent<BoxCollider>().size = new Vector3(24f, 0.5f, 24f);
                Physics.SyncTransforms();
                surface.BuildNavMesh();
                Assert.That(NavMesh.SamplePosition(Vector3.zero, out NavMeshHit spawn, 1f, NavMesh.AllAreas), Is.True);
                var enemy = CreateTarget("Lurker", root.transform, spawn.position).gameObject.AddComponent<LightLurkerAI>();
                var player = CreateTarget("Player", root.transform, Vector3.forward * 5f);
                var target = new LightAndDamageReceiver();
                enemy.Configure(null, new PlayerContext(player.gameObject, damageable: target, lightState: target));
                ISonarProvider sonar = root.AddComponent<SonarProvider>();
                Assert.That(sonar.GetBlipsInRadius(Vector3.zero, 25f).Single().Type, Is.EqualTo(SonarBlipType.Enemy));

                NoiseBus.Emit(player.position, 25f, NoiseType.Footstep);
                yield return WaitForPerception();
                Assert.That(enemy.State, Is.EqualTo(LightLurkerAI.BehaviorState.Ambush));

                target.IsLightOn = true;
                player.position = Vector3.back * 5f;
                yield return WaitForPerception();
                Assert.That(enemy.State, Is.EqualTo(LightLurkerAI.BehaviorState.Ambush));

                player.position = Vector3.forward * 5f;
                var wall = CreateTarget("Wall", root.transform, new Vector3(0f, 1.5f, 3f));
                wall.gameObject.AddComponent<BoxCollider>().size = new Vector3(8f, 3f, 0.3f);
                Physics.SyncTransforms();
                yield return WaitForPerception();
                Assert.That(enemy.State, Is.EqualTo(LightLurkerAI.BehaviorState.Ambush));

                wall.gameObject.SetActive(false);
                Physics.SyncTransforms();
                yield return WaitForPerception();
                Assert.That(enemy.State, Is.EqualTo(LightLurkerAI.BehaviorState.Chase));
                Assert.That(enemy.GetComponent<NavMeshAgent>().speed, Is.EqualTo(5f));

                player.position = enemy.transform.position + Vector3.forward;
                yield return WaitForPerception();
                Assert.That(target.Hits, Is.EqualTo(1));

                target.IsLightOn = false;
                player.position = Vector3.forward * 5f;
                wall.gameObject.SetActive(true);
                Physics.SyncTransforms();
                yield return WaitForPerception();
                Assert.That(enemy.State, Is.Not.EqualTo(LightLurkerAI.BehaviorState.Chase));
                Assert.That(target.Hits, Is.EqualTo(1));
                enemy.enabled = false;
                Assert.That(sonar.GetBlipsInRadius(Vector3.zero, 25f), Is.Empty);
            }
            finally
            {
                Object.Destroy(root);
            }
        }

        private static IEnumerator WaitForPerception()
        {
            float until = Time.time + 0.25f;
            double deadline = Time.realtimeSinceStartupAsDouble + 5d;
            while (Time.time < until && Time.realtimeSinceStartupAsDouble < deadline)
            {
                yield return null;
            }

            Assert.That(Time.time, Is.GreaterThanOrEqualTo(until));
        }

        private static Transform CreateTarget(string name, Transform parent, Vector3 position)
        {
            var target = new GameObject(name).transform;
            target.SetParent(parent);
            target.position = position;
            return target;
        }

        private sealed class LightAndDamageReceiver : IPlayerLightState, IDamageable
        {
            public bool IsLightOn { get; set; }
            public int Hits { get; private set; }

            public void TakeDamage(DamageType type, float amount, Vector3 hitPoint) => Hits++;
        }
    }
}
