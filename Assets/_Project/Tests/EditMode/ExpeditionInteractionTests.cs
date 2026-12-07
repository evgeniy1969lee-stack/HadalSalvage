using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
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
using Object = UnityEngine.Object;

namespace HadalSalvage.Tests.EditMode
{
    public sealed class ExpeditionInteractionTests
    {
        private readonly List<Object> _objects = new List<Object>();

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
            foreach (Object obj in _objects)
            {
                if (obj != null)
                {
                    Object.DestroyImmediate(obj);
                }
            }

            _objects.Clear();
        }

        [Test]
        public void LootContainer_FiltersSectorAndReopensTheSameGridWithoutRefilling()
        {
            LootContainerInteractable crate = Track(new GameObject("Loot container")).AddComponent<LootContainerInteractable>();
            var sector = Track(ScriptableObject.CreateInstance<BiomeGenerationConfig>());
            var available = Track(ScriptableObject.CreateInstance<LootItemData>());
            var laterSector = Track(ScriptableObject.CreateInstance<LootItemData>());
            var lootItem = new SerializedObject(laterSector);
            lootItem.FindProperty("minSectorTier").intValue = 2;
            lootItem.ApplyModifiedPropertiesWithoutUndo();
            var sectorData = new SerializedObject(sector);
            SerializedProperty table = sectorData.FindProperty("lootTable");
            table.arraySize = 2;
            SetLootEntry(table.GetArrayElementAtIndex(0), available, 1f);
            SetLootEntry(table.GetArrayElementAtIndex(1), laterSector, 1000f);
            sectorData.ApplyModifiedPropertiesWithoutUndo();
            crate.Configure(sector, 123);
            var player = new PlayerContext();
            var openedGrids = new List<GridInventoryModel>();
            Action<PlayerContext, GridInventoryModel> onOpen = (ctx, grid) =>
            {
                Assert.That(ctx, Is.SameAs(player));
                openedGrids.Add(grid);
            };

            LootContainerInteractable.OnLootPanelRequested += onOpen;
            try
            {
                Assert.That(crate.Inventory, Is.Null);
                crate.Interact(player);
                GridInventoryModel grid = crate.Inventory;
                Assert.That(grid.ItemCount, Is.EqualTo(4));
                foreach (GridItemInstance item in grid.Items)
                {
                    Assert.That(item.Data, Is.SameAs(available));
                }

                Assert.That(grid.TryRemove(grid.Items[0].InstanceId, out _), Is.True);
                crate.Interact(player);
                Assert.That(grid.ItemCount, Is.EqualTo(3));
                Assert.That(openedGrids, Is.EqualTo(new[] { grid, grid }));
            }
            finally
            {
                LootContainerInteractable.OnLootPanelRequested -= onOpen;
            }
        }

        [Test]
        public void ExtractionPod_AlarmsEveryThreeSecondsAndCompletesFloorOnce()
        {
            var podObject = Track(new GameObject("Extraction pod"));
            podObject.transform.position = Vector3.one;
            var pod = podObject.AddComponent<ExtractionPodInteractable>();
            var floor = new GeneratedFloorContext(0, 0, 0, null, null, null, null, null, null, null, false, pod);
            var player = new PlayerContext();
            var alarms = new List<NoiseEvent>();
            var evacuatedPlayers = new List<PlayerContext>();
            NoiseBus.OnNoiseEmitted += alarms.Add;
            pod.OnExtractionSucceeded += evacuatedPlayers.Add;
            MethodInfo advance = typeof(ExtractionPodInteractable).GetMethod("Advance", BindingFlags.Instance | BindingFlags.NonPublic);

            pod.Interact(player);
            pod.Interact(new PlayerContext());
            Assert.That(pod.Status, Is.EqualTo(ExtractionPodInteractable.ExtractionStatus.AlarmActive));
            Assert.That(pod.CanInteract(player), Is.False);
            advance.Invoke(pod, new object[] { 2.99d });
            Assert.That(alarms, Is.Empty);
            advance.Invoke(pod, new object[] { 3d });
            Assert.That(alarms.Count, Is.EqualTo(1));
            advance.Invoke(pod, new object[] { 17.99d });
            Assert.That(alarms.Count, Is.EqualTo(5));
            advance.Invoke(pod, new object[] { 19.99d });
            Assert.That(alarms.Count, Is.EqualTo(6));
            Assert.That(floor.IsExtractionSuccessful, Is.False);
            foreach (NoiseEvent alarm in alarms)
            {
                Assert.That(alarm.Type, Is.EqualTo(NoiseType.Alarm));
                Assert.That(alarm.Radius, Is.EqualTo(45f));
                Assert.That(alarm.Position, Is.EqualTo(Vector3.one));
            }

            advance.Invoke(pod, new object[] { 20d });
            advance.Invoke(pod, new object[] { 23d });
            Assert.That(pod.Status, Is.EqualTo(ExtractionPodInteractable.ExtractionStatus.Succeeded));
            Assert.That(pod.RemainingSeconds, Is.Zero);
            Assert.That(alarms.Count, Is.EqualTo(6));
            Assert.That(evacuatedPlayers, Is.EqualTo(new[] { player }));
            Assert.That(floor.IsExtractionSuccessful, Is.True);
        }

        [UnityTest]
        public IEnumerator ExtractionPod_PlayerDeathDuringAlarmPreventsSuccess()
        {
            yield return new EnterPlayMode();
            VerifyExtractionCancelledOnDeath();
            yield return new ExitPlayMode();
        }

        private static void VerifyExtractionCancelledOnDeath()
        {
            var podObject = new GameObject("Extraction pod");
            var pod = podObject.AddComponent<ExtractionPodInteractable>();
            var floor = new GeneratedFloorContext(0, 0, 0, null, null, null, null, null, null, null, false, pod);
            var player = new PlayerContext();
            int completed = 0;
            int alarms = 0;
            pod.OnExtractionSucceeded += _ => completed++;
            NoiseBus.OnNoiseEmitted += _ =>
            {
                alarms++;
                PlayerVitalsEvents.RaisePlayerDied();
            };

            try
            {
                pod.Interact(player);
                Assert.That(pod.Status, Is.EqualTo(ExtractionPodInteractable.ExtractionStatus.AlarmActive));
                MethodInfo advance = typeof(ExtractionPodInteractable).GetMethod("Advance", BindingFlags.Instance | BindingFlags.NonPublic);
                advance.Invoke(pod, new object[] { 20d });
                advance.Invoke(pod, new object[] { 23d });

                Assert.That(pod.Status, Is.EqualTo(ExtractionPodInteractable.ExtractionStatus.Cancelled));
                Assert.That(pod.RemainingSeconds, Is.Zero);
                Assert.That(pod.CanInteract(player), Is.False);
                Assert.That(alarms, Is.EqualTo(1));
                Assert.That(completed, Is.Zero);
                Assert.That(floor.IsExtractionSuccessful, Is.False);
            }
            finally
            {
                Object.Destroy(podObject);
                NoiseBus.Clear();
                PlayerVitalsEvents.Clear();
            }
        }

        [UnityTest]
        public IEnumerator Scavenger_PatrolsHearsBitesAndRecoversFromHarpoonOnNavMesh()
        {
            yield return new EnterPlayMode();

            var root = new GameObject("Scavenger test room");
            try
            {
                var surface = root.AddComponent<NavMeshSurface>();
                surface.collectObjects = CollectObjects.Children;
                surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
                var ground = new GameObject("Floor");
                ground.transform.SetParent(root.transform, false);
                var groundCollider = ground.AddComponent<BoxCollider>();
                groundCollider.center = new Vector3(0f, -0.25f, 0f);
                groundCollider.size = new Vector3(24f, 0.5f, 24f);
                Physics.SyncTransforms();
                surface.BuildNavMesh();

                Assert.That(NavMesh.SamplePosition(Vector3.zero, out NavMeshHit spawn, 1f, NavMesh.AllAreas), Is.True);
                var enemyObject = new GameObject("Scavenger");
                enemyObject.transform.SetParent(root.transform);
                enemyObject.transform.position = spawn.position;
                var enemy = enemyObject.AddComponent<BlindScavengerAI>();
                var agent = enemy.GetComponent<NavMeshAgent>();
                var patrolPoint = new GameObject("Patrol point");
                patrolPoint.transform.SetParent(root.transform);
                patrolPoint.transform.position = new Vector3(0f, 0f, 6f);
                var playerObject = new GameObject("Player");
                playerObject.transform.SetParent(root.transform);
                playerObject.transform.position = new Vector3(8f, 0f, 8f);
                var receiver = new DamageReceiver();
                enemy.Configure(null, new PlayerContext(playerObject, damageable: receiver),
                    new[] { patrolPoint.AddComponent<EnemySpawnPoint>() });
                yield return null;
                yield return null;

                Assert.That(enemy.State, Is.EqualTo(BlindScavengerAI.BehaviorState.Patrol));
                Assert.That(agent.hasPath, Is.True);
                Vector3 noiseOrigin = enemy.transform.position;
                NoiseBus.Emit(noiseOrigin + Vector3.right * 6f, 5f, NoiseType.Footstep);
                Assert.That(enemy.State, Is.EqualTo(BlindScavengerAI.BehaviorState.Patrol));
                NoiseBus.Emit(noiseOrigin + Vector3.right * 5f, 5f, NoiseType.Footstep);
                Assert.That(enemy.State, Is.EqualTo(BlindScavengerAI.BehaviorState.Investigate));
                yield return null;
                Assert.That(agent.speed, Is.EqualTo(3.4f));
                playerObject.transform.position = enemy.transform.position + Vector3.right;
                yield return null;
                Assert.That(receiver.Hits, Is.EqualTo(1));
                Assert.That(receiver.LastDamage, Is.EqualTo(DamageType.SuitPuncture));

                float hitTime = Time.time;
                double timeout = Time.realtimeSinceStartupAsDouble + 12d;
                IDamageable damageable = enemy;
                damageable.TakeDamage(DamageType.PhysicalBite, 1f, enemy.transform.position);
                NoiseBus.Emit(enemy.transform.position, 10f, NoiseType.Footstep);
                Assert.That(enemy.State, Is.EqualTo(BlindScavengerAI.BehaviorState.Stunned));
                Assert.That(agent.isStopped, Is.True);
                while (Time.time < hitTime + 1f && Time.realtimeSinceStartupAsDouble < timeout)
                {
                    yield return null;
                }

                Assert.That(enemy.State, Is.EqualTo(BlindScavengerAI.BehaviorState.Stunned));
                while (enemy.State == BlindScavengerAI.BehaviorState.Stunned && Time.realtimeSinceStartupAsDouble < timeout)
                {
                    yield return null;
                }

                Assert.That(enemy.State, Is.EqualTo(BlindScavengerAI.BehaviorState.Patrol));
                Assert.That(Time.time - hitTime, Is.InRange(3.49f, 4f));
                Assert.That(receiver.Hits, Is.EqualTo(1));
                enemy.enabled = false;
                NoiseBus.Emit(enemy.transform.position, 10f, NoiseType.Footstep);
                Assert.That(enemy.State, Is.EqualTo(BlindScavengerAI.BehaviorState.Patrol));
            }
            finally
            {
                Object.Destroy(root);
                NoiseBus.Clear();
                PlayerVitalsEvents.Clear();
            }

            yield return new ExitPlayMode();
        }

        private static void SetLootEntry(SerializedProperty entry, LootItemData item, float weight)
        {
            entry.FindPropertyRelative("item").objectReferenceValue = item;
            entry.FindPropertyRelative("weight").floatValue = weight;
        }

        private T Track<T>(T obj) where T : Object
        {
            _objects.Add(obj);
            return obj;
        }

        private sealed class DamageReceiver : IDamageable
        {
            public int Hits { get; private set; }
            public DamageType LastDamage { get; private set; }

            public void TakeDamage(DamageType type, float amount, Vector3 hitPoint)
            {
                Hits++;
                LastDamage = type;
            }
        }
    }
}
