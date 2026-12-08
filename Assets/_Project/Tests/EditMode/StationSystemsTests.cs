using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HadalSalvage.Core;
using HadalSalvage.Core.Data;
using HadalSalvage.Enemies;
using HadalSalvage.Generation;
using HadalSalvage.Inventory;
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
        public void Sonar_DetectsUnopenedHighValueLootContainerAndClearsWhenLooted()
        {
            var root = new GameObject("Unopened crate sonar test");
            var sector = ScriptableObject.CreateInstance<BiomeGenerationConfig>();
            var valuable = ScriptableObject.CreateInstance<LootItemData>();
            var itemSo = new SerializedObject(valuable);
            itemSo.FindProperty("isHighValueSonarTarget").boolValue = true;
            itemSo.ApplyModifiedPropertiesWithoutUndo();

            var sectorSo = new SerializedObject(sector);
            SerializedProperty table = sectorSo.FindProperty("lootTable");
            table.arraySize = 1;
            table.GetArrayElementAtIndex(0).FindPropertyRelative("item").objectReferenceValue = valuable;
            table.GetArrayElementAtIndex(0).FindPropertyRelative("weight").floatValue = 1f;
            sectorSo.ApplyModifiedPropertiesWithoutUndo();

            ISonarProvider sonar = root.AddComponent<SonarProvider>();
            LootContainerInteractable crate = CreateTarget("Crate", root.transform, Vector3.forward * 10f).gameObject.AddComponent<LootContainerInteractable>();
            var crateSo = new SerializedObject(crate);
            crateSo.FindProperty("itemCount").intValue = 1;
            crateSo.ApplyModifiedPropertiesWithoutUndo();
            crate.Configure(sector, 777);
            SonarProvider.RegisterTarget(crate, SonarBlipType.HighValueLoot);

            try
            {
                // Unopened crate must be detected immediately by sonar
                List<SonarBlip> beforeOpen = sonar.GetBlipsInRadius(Vector3.zero, 25f);
                Assert.That(beforeOpen.Count, Is.EqualTo(1));
                Assert.That(beforeOpen[0].Type, Is.EqualTo(SonarBlipType.HighValueLoot));

                // Opening crate yields the exact same populated inventory and taking the item removes the sonar blip
                crate.Interact(new PlayerContext());
                Assert.That(crate.Inventory.ItemCount, Is.EqualTo(1));
                Assert.That(crate.Inventory.TryRemove(crate.Inventory.Items[0].InstanceId, out _), Is.True);
                Assert.That(sonar.GetBlipsInRadius(Vector3.zero, 25f), Is.Empty);
            }
            finally
            {
                SonarProvider.UnregisterTarget(crate);
                Object.DestroyImmediate(root);
                Object.DestroyImmediate(sector);
                Object.DestroyImmediate(valuable);
            }
        }

        [Test]
        public void WeldedDoor_RequiresFullCutBeforePlayerOrEnemyCanToggle()
        {
            NoiseBus.Clear();
            var root = new GameObject("Welded door");
            var door = root.AddComponent<StationDoor>();
            var blocker = root.AddComponent<BoxCollider>();
            var navObstacle = root.AddComponent<NavMeshObstacle>();
            var fields = new SerializedObject(door);
            fields.FindProperty("state").enumValueIndex = (int)StationDoor.DoorState.Welded;
            fields.FindProperty("blockingCollider").objectReferenceValue = blocker;
            fields.FindProperty("navMeshBlocker").objectReferenceValue = navObstacle;
            fields.ApplyModifiedPropertiesWithoutUndo();
            IDoor bulkhead = door;
            IInteractable interactable = door;
            var player = new PlayerContext(hasCutter: true);
            var doorNoises = new List<NoiseEvent>();
            NoiseBus.OnNoiseEmitted += e => doorNoises.Add(e);
            try
            {
                Assert.That(navObstacle.enabled, Is.True);
                interactable.Interact(player);
                bulkhead.Toggle(byEnemy: true);
                bulkhead.CutProgress(-0.5f);
                bulkhead.CutProgress(0.75f);
                Assert.That(bulkhead.IsWelded, Is.True);
                Assert.That(bulkhead.IsOpen, Is.False);
                Assert.That(door.WeldCutProgress, Is.EqualTo(0.75f));
                Assert.That(blocker.enabled, Is.True);
                Assert.That(navObstacle.enabled, Is.True);

                bulkhead.CutProgress(0.5f);
                Assert.That(door.WeldCutProgress, Is.EqualTo(1f));
                Assert.That(bulkhead.IsWelded, Is.False);
                Assert.That(bulkhead.IsOpen, Is.True);
                Assert.That(blocker.enabled, Is.False);
                Assert.That(navObstacle.enabled, Is.False);
                Assert.That(doorNoises, Is.Empty);

                // Player toggle emits DoorOpen noise; closed un-welded door keeps NavMesh navigable for Stalker
                interactable.Interact(player);
                Assert.That(door.State, Is.EqualTo(StationDoor.DoorState.Closed));
                Assert.That(blocker.enabled, Is.True);
                Assert.That(navObstacle.enabled, Is.False);
                Assert.That(doorNoises.Count, Is.EqualTo(1));
                Assert.That(doorNoises[0].Type, Is.EqualTo(NoiseType.DoorOpen));

                // Enemy toggle opens without emitting DoorOpen noise feedback
                bulkhead.Toggle(byEnemy: true);
                Assert.That(bulkhead.IsOpen, Is.True);
                Assert.That(doorNoises.Count, Is.EqualTo(1));
            }
            finally
            {
                NoiseBus.Clear();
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
                GameObject enemyGo = CreateTarget("Lurker", root.transform, spawn.position).gameObject;
                // Add a real CapsuleCollider on the lurker (needed for harpoon hits) to verify LOS ignores self-collider
                CapsuleCollider selfCol = enemyGo.AddComponent<CapsuleCollider>();
                selfCol.center = Vector3.up;
                selfCol.height = 2f;
                selfCol.radius = 0.45f;
                var enemy = enemyGo.AddComponent<LightLurkerAI>();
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

                // Ducks behind wall with flashlight STILL ON -> brief chase memory holds
                player.position = Vector3.forward * 5f;
                wall.gameObject.SetActive(true);
                Physics.SyncTransforms();
                yield return WaitForPerception();
                Assert.That(enemy.State, Is.EqualTo(LightLurkerAI.BehaviorState.Chase));

                // Turning flashlight OFF behind cover immediately drops Chase
                target.IsLightOn = false;
                yield return WaitForPerception();
                Assert.That(enemy.State, Is.Not.EqualTo(LightLurkerAI.BehaviorState.Chase));
                Assert.That(target.Hits, Is.EqualTo(1));
                enemy.enabled = false;
                Assert.That(sonar.GetBlipsInRadius(Vector3.zero, 25f), Is.Empty);
            }
            finally
            {
                Object.Destroy(root);
                NavMesh.RemoveAllNavMeshData();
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
            public float EmittedIntensity01 => IsLightOn ? 1f : 0f;
            public int Hits { get; private set; }

            public void TakeDamage(DamageType type, float amount, Vector3 hitPoint) => Hits++;
        }
    }
}
