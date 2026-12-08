using System.Collections;
using System.Collections.Generic;
using HadalSalvage.Core;
using HadalSalvage.Enemies.Stalker;
using HadalSalvage.Generation;
using NUnit.Framework;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.TestTools;

namespace HadalSalvage.Tests.EditMode
{
    public sealed class StalkerMimicTests
    {
        private static readonly Vector3 LockerPosition = new(0f, 0f, 3f);
        private static readonly Vector3 LockerApproach = new(0f, 0f, 1.8f);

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

        // ------------------------------------------------------------------ perception rules

        [Test]
        public void LightOn_MultipliesSightRangeByTwoAndAHalf()
        {
            var profile = new StalkerProfile();
            Assert.That(StalkerPerceptionRules.SightRange(profile, false), Is.EqualTo(8f));
            Assert.That(StalkerPerceptionRules.SightRange(profile, true), Is.EqualTo(20f));
        }

        [Test]
        public void Hearing_CutterAndSonarCarryHalfTheStation_FootstepsUseTheirRadius()
        {
            var profile = new StalkerProfile();
            Assert.That(StalkerPerceptionRules.CanHear(new NoiseEvent(Vector3.right * 50f, 10f, NoiseType.Cutter), Vector3.zero, profile), Is.True);
            Assert.That(StalkerPerceptionRules.CanHear(new NoiseEvent(Vector3.right * 59f, 5f, NoiseType.SonarPing), Vector3.zero, profile), Is.True);
            Assert.That(StalkerPerceptionRules.CanHear(new NoiseEvent(Vector3.right * 61f, 5f, NoiseType.SonarPing), Vector3.zero, profile), Is.False);
            Assert.That(StalkerPerceptionRules.CanHear(new NoiseEvent(Vector3.right * 5f, 6f, NoiseType.Footstep), Vector3.zero, profile), Is.True);
            Assert.That(StalkerPerceptionRules.CanHear(new NoiseEvent(Vector3.right * 7f, 6f, NoiseType.Footstep), Vector3.zero, profile), Is.False);
        }

        [Test]
        public void PanicGasp_IsOnlyAHoldBrokenAtFullPanic()
        {
            Assert.That(StalkerPerceptionRules.IsPanicGasp(true, false, 1f), Is.True);
            Assert.That(StalkerPerceptionRules.IsPanicGasp(true, false, 0f), Is.False, "calm release");
            Assert.That(StalkerPerceptionRules.IsPanicGasp(false, false, 1f), Is.False, "panic decay after release");
            Assert.That(StalkerPerceptionRules.IsPanicGasp(true, true, 1f), Is.False);
        }

        [Test]
        public void HidableSpot_ApproachPointIsInFrontOfHideCamera()
        {
            var point = new GameObject("Hide camera point");
            try
            {
                point.transform.position = new Vector3(2f, 0f, 0f);
                point.transform.rotation = Quaternion.LookRotation(Vector3.right);
                var spot = HidableSpot.From(new FakeHidable { HideCameraPoint = point.transform }, 1.2f);
                Assert.That(spot.IsValid, Is.True);
                Assert.That(Vector3.Distance(spot.ApproachPoint, new Vector3(3.2f, 0f, 0f)), Is.LessThan(0.001f));
            }
            finally
            {
                Object.DestroyImmediate(point);
            }
        }

        [Test]
        public void OccupancyTracker_ReportsEntryAndExitOnce()
        {
            var tracker = new HidableOccupancyTracker();
            var a = new FakeHidable();
            var b = new FakeHidable();
            tracker.Add(a);
            tracker.Add(b);
            tracker.Add(a);
            Assert.That(tracker.Count, Is.EqualTo(2));
            Assert.That(tracker.Poll(out _, out _), Is.False);

            a.IsOccupied = true;
            Assert.That(tracker.Poll(out IHidable entered, out IHidable exited), Is.True);
            Assert.That(entered, Is.SameAs(a));
            Assert.That(exited, Is.Null);
            Assert.That(tracker.Occupied, Is.SameAs(a));
            Assert.That(tracker.Poll(out _, out _), Is.False);

            a.IsOccupied = false;
            Assert.That(tracker.Poll(out entered, out exited), Is.True);
            Assert.That(entered, Is.Null);
            Assert.That(exited, Is.SameAs(a));
            Assert.That(tracker.Occupied, Is.Null);
        }

        [Test]
        public void DoorOpener_PausesOneSecondThenOpensAsEnemy_IgnoresWeldedAndOpen()
        {
            var opener = new StalkerDoorOpener();
            var door = new FakeDoor();
            int announced = 0;
            opener.DoorOpening += _ => announced++;

            Assert.That(opener.Tick(0f, door, 1f), Is.True);
            Assert.That(opener.Tick(0.5f, null, 1f), Is.True);
            Assert.That(door.ToggleCount, Is.Zero);
            Assert.That(opener.Tick(1f, null, 1f), Is.False);
            Assert.That(door.ToggleCount, Is.EqualTo(1));
            Assert.That(door.LastByEnemy, Is.True);
            Assert.That(door.IsOpen, Is.True);
            Assert.That(announced, Is.EqualTo(1));
            Assert.That(opener.Tick(1.1f, door, 1f), Is.False, "already open");

            var welded = new FakeDoor { IsWelded = true };
            Assert.That(opener.Tick(2f, welded, 1f), Is.False);
            Assert.That(opener.Tick(3f, welded, 1f), Is.False);
            Assert.That(welded.ToggleCount, Is.Zero);
        }

        [Test]
        public void DoorProbe_FindsClosedDoorAhead_ButNotBehindAWallOrWhenWelded()
        {
            var root = new GameObject("Door probe test");
            try
            {
                var stalker = new GameObject("Stalker");
                stalker.transform.SetParent(root.transform);
                stalker.AddComponent<CapsuleCollider>();
                var doorObject = new GameObject("Door");
                doorObject.transform.SetParent(root.transform);
                doorObject.transform.position = new Vector3(0f, 1f, 1.2f);
                doorObject.AddComponent<BoxCollider>().size = new Vector3(2f, 2f, 0.2f);
                var door = doorObject.AddComponent<StationDoor>();
                Physics.SyncTransforms();

                var probe = new StalkerDoorProbe(stalker.transform);
                Vector3 origin = new(0f, 1f, 0f);
                Assert.That(probe.FindClosedDoor(origin, Vector3.forward, 1.6f, ~0), Is.SameAs(door));
                Assert.That(probe.FindClosedDoor(origin, Vector3.back, 1.6f, ~0), Is.Null);

                var wall = new GameObject("Thin wall");
                wall.transform.SetParent(root.transform);
                wall.transform.position = new Vector3(0f, 1f, 0.6f);
                wall.AddComponent<BoxCollider>().size = new Vector3(4f, 3f, 0.1f);
                var trigger = new GameObject("Trigger volume");
                trigger.transform.SetParent(root.transform);
                trigger.transform.position = new Vector3(0f, 1f, 0.4f);
                var triggerCollider = trigger.AddComponent<BoxCollider>();
                triggerCollider.isTrigger = true;
                triggerCollider.size = new Vector3(4f, 3f, 0.1f);
                Physics.SyncTransforms();
                Assert.That(probe.FindClosedDoor(origin, Vector3.forward, 1.6f, ~0), Is.Null, "door behind a wall");

                wall.SetActive(false);
                Physics.SyncTransforms();
                Assert.That(probe.FindClosedDoor(origin, Vector3.forward, 1.6f, ~0), Is.SameAs(door), "triggers do not block");

                var weldedSo = new UnityEditor.SerializedObject(door);
                weldedSo.FindProperty("state").enumValueIndex = (int)StationDoor.DoorState.Welded;
                weldedSo.ApplyModifiedPropertiesWithoutUndo();
                Assert.That(probe.FindClosedDoor(origin, Vector3.forward, 1.6f, ~0), Is.Null, "welded");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        // ------------------------------------------------------------------ brain: patrol, sight, chase

        [Test]
        public void Start_EntersPatrolAndWalksToAPatrolPoint()
        {
            var body = new FakeBody();
            StalkerBrain brain = CreateBrain(body);
            brain.Tick(0f);
            Assert.That(brain.State, Is.EqualTo(StalkerStateId.Patrol));
            Assert.That(body.Destination, Is.EqualTo(FakeBody.PatrolPoint));
            Assert.That(body.Speed, Is.EqualTo(2.2f));
        }

        [Test]
        public void Sight_NeedsReactionTime_ThenChasesAtChaseSpeed()
        {
            var body = new FakeBody();
            StalkerBrain brain = CreateBrain(body);
            Vector3 player = new(0f, 0f, 6f);
            brain.ReportSight(true, player, 0f);
            brain.ReportSight(true, player, 0.15f);
            Assert.That(brain.State, Is.EqualTo(StalkerStateId.Patrol));
            brain.ReportSight(true, player, 0.3f);
            Assert.That(brain.State, Is.EqualTo(StalkerStateId.Chase));
            brain.Tick(0.3f);
            Assert.That(body.Destination, Is.EqualTo(player));
            Assert.That(body.Speed, Is.EqualTo(5f));
        }

        [Test]
        public void Chase_BitesInRangeWithCooldown()
        {
            var body = new FakeBody();
            StalkerBrain brain = CreateBrain(body);
            int bites = 0;
            brain.AttackPerformed += _ => bites++;
            SeePlayer(brain, new Vector3(0f, 0f, 1f));

            brain.Tick(0.4f);
            Assert.That(bites, Is.EqualTo(1));
            brain.Tick(1.8f);
            Assert.That(bites, Is.EqualTo(1));
            brain.Tick(2f);
            Assert.That(bites, Is.EqualTo(2));
        }

        [Test]
        public void Chase_VisibleButUnreachablePlayer_RetriesPathOnlyEveryQuarterSecond()
        {
            var body = new FakeBody();
            StalkerBrain brain = CreateBrain(body);
            SeePlayer(brain, new Vector3(0f, 0f, 6f));
            body.Reachable = false;
            int callsBefore = body.MoveCalls;

            brain.Tick(0.4f);
            brain.Tick(0.5f);
            brain.Tick(0.6f);
            Assert.That(body.MoveCalls - callsBefore, Is.EqualTo(1));
            Assert.That(brain.State, Is.EqualTo(StalkerStateId.Chase), "still sees the player");
            brain.Tick(0.7f);
            Assert.That(body.MoveCalls - callsBefore, Is.EqualTo(2));

            body.Reachable = true;
            brain.Tick(1f);
            Assert.That(body.Destination, Is.EqualTo(new Vector3(0f, 0f, 6f)));
        }

        [Test]
        public void Noise_InvestigatesWhilePatrolling_IgnoredWhileChasing()
        {
            var body = new FakeBody();
            StalkerBrain brain = CreateBrain(body);
            brain.ReportNoise(new NoiseEvent(Vector3.right * 50f, 10f, NoiseType.Cutter), 1f);
            Assert.That(brain.State, Is.EqualTo(StalkerStateId.Investigate));
            Assert.That(body.Destination, Is.EqualTo(Vector3.right * 50f));
            Assert.That(body.Speed, Is.EqualTo(3.4f));

            SeePlayer(brain, new Vector3(0f, 0f, 6f), 2f);
            brain.ReportNoise(new NoiseEvent(Vector3.left * 5f, 10f, NoiseType.Footstep), 2.5f);
            Assert.That(brain.State, Is.EqualTo(StalkerStateId.Chase));
        }

        // ------------------------------------------------------------------ brain: lockers

        [Test]
        public void HidingInSight_GoesToLocker_GrowlsOneAndAHalfSeconds_RipsAndChases()
        {
            var body = new FakeBody();
            StalkerBrain brain = CreateBrain(body);
            var locker = new FakeHidable();
            int growls = 0, rips = 0;
            brain.Growled += _ => growls++;
            brain.LockerRipped += spot => { rips++; Assert.That(spot.Hidable, Is.SameAs(locker)); };
            SeePlayer(brain, new Vector3(0f, 0f, 2.5f));

            locker.IsOccupied = true;
            brain.ReportHidableEntered(Spot(locker), 0.45f);
            Assert.That(brain.State, Is.EqualTo(StalkerStateId.SearchLocker));
            Assert.That(body.Destination, Is.EqualTo(LockerApproach));

            body.ArriveNow();
            brain.Tick(0.5f);
            Assert.That(growls, Is.EqualTo(1));
            brain.Tick(1.9f);
            Assert.That(rips, Is.Zero, "still growling");
            brain.Tick(2f);
            Assert.That(rips, Is.EqualTo(1));
            Assert.That(brain.State, Is.EqualTo(StalkerStateId.Chase));
        }

        [TestCase(2.4f, true)]
        [TestCase(2.6f, false)]
        public void HidingShortlyAfterLosingSight_CountsAsWitnessedOnlyInsideTheWindow(float enteredAt, bool witnessed)
        {
            var body = new FakeBody();
            StalkerBrain brain = CreateBrain(body);
            brain.ReportSight(true, new Vector3(0f, 0f, 6f), 0f);
            brain.ReportSight(false, default, 0.15f);
            var farLocker = new FakeHidable { IsOccupied = true };
            brain.ReportHidableEntered(new HidableSpot(farLocker, Vector3.forward * 20f, Vector3.forward * 18.8f), enteredAt);
            brain.Tick(enteredAt);

            Assert.That(brain.State == StalkerStateId.SearchLocker, Is.EqualTo(witnessed));
            Assert.That(brain.Blackboard.OccupiedWitnessed, Is.EqualTo(witnessed));
        }

        [Test]
        public void UnseenHiding_StalkerSniffs_BreathHeld_ItWalksAwayWithoutAttacking()
        {
            var body = new FakeBody();
            StalkerBrain brain = CreateBrain(body);
            var visited = new List<StalkerStateId>();
            int rips = 0;
            brain.StateChanged += (_, to) => visited.Add(to);
            brain.LockerRipped += _ => rips++;
            var locker = new FakeHidable();
            BeginSniff(brain, body, locker);

            brain.ReportBreathHold(true, 0f, default, 1.1f);
            body.ArriveNow();
            brain.Tick(1.2f);
            brain.Tick(2f);
            brain.Tick(4.1f);
            Assert.That(brain.State, Is.EqualTo(StalkerStateId.Investigate));
            brain.Tick(4.3f);
            Assert.That(brain.State, Is.EqualTo(StalkerStateId.Patrol));
            brain.Tick(4.4f);
            Assert.That(body.LastPatrolFarFrom, Is.EqualTo(LockerPosition));
            brain.Tick(6f);

            Assert.That(rips, Is.Zero);
            Assert.That(visited, Has.No.Member(StalkerStateId.SearchLocker));
            Assert.That(brain.State, Is.EqualTo(StalkerStateId.Patrol), "does not sniff the same locker again right away");
        }

        [Test]
        public void UnseenHiding_PanicGaspWithinRadius_StalkerSnapsToLockerAndSearchesIt()
        {
            var body = new FakeBody();
            StalkerBrain brain = CreateBrain(body);
            int gasps = 0;
            brain.PanicGaspHeard += _ => gasps++;
            var locker = new FakeHidable();
            BeginSniff(brain, body, locker);
            brain.ReportBreathHold(true, 0.4f, default, 1.1f);
            body.ArriveNow();
            brain.Tick(1.2f);

            brain.ReportBreathHold(false, 1f, default, 2.5f);
            Assert.That(gasps, Is.EqualTo(1));
            Assert.That(brain.State, Is.EqualTo(StalkerStateId.SearchLocker));
            Assert.That(body.LastTurnTarget, Is.EqualTo(LockerPosition));
            Assert.That(body.LastTurnInstant, Is.True);
        }

        [Test]
        public void PanicGaspBeyondRadius_IsNotHeard()
        {
            var body = new FakeBody();
            StalkerBrain brain = CreateBrain(body);
            var locker = new FakeHidable { IsOccupied = true };
            brain.ReportHidableEntered(new HidableSpot(locker, Vector3.forward * 6f, Vector3.forward * 4.8f), 1f);
            brain.Tick(1f);
            brain.ReportBreathHold(true, 0f, default, 1.1f);
            brain.ReportBreathHold(false, 1f, default, 2f);
            Assert.That(brain.State, Is.EqualTo(StalkerStateId.Patrol));
        }

        [Test]
        public void UnseenHiding_CalmBreathingNextToSniffingStalker_GivesPlayerAway()
        {
            var body = new FakeBody();
            StalkerBrain brain = CreateBrain(body);
            var locker = new FakeHidable();
            BeginSniff(brain, body, locker);
            body.ArriveNow();
            brain.Tick(1.2f);
            brain.Tick(1.7f);
            Assert.That(brain.State, Is.EqualTo(StalkerStateId.Investigate), "1 s grace to start holding breath");
            brain.Tick(2.3f);
            Assert.That(brain.State, Is.EqualTo(StalkerStateId.SearchLocker));
        }

        [Test]
        public void PlayerLeavesLockerDuringGrowl_NoRip_StalkerSearchesTheArea()
        {
            var body = new FakeBody();
            StalkerBrain brain = CreateBrain(body);
            var locker = new FakeHidable();
            int rips = 0;
            brain.LockerRipped += _ => rips++;
            SeePlayer(brain, new Vector3(0f, 0f, 2.5f));
            locker.IsOccupied = true;
            brain.ReportHidableEntered(Spot(locker), 0.45f);
            body.ArriveNow();
            brain.Tick(0.5f);

            locker.IsOccupied = false;
            brain.ReportHidableExited(locker);
            brain.Tick(2f);
            Assert.That(rips, Is.Zero);
            Assert.That(brain.State, Is.EqualTo(StalkerStateId.Investigate));
        }

        // ------------------------------------------------------------------ brain: harpoon

        [Test]
        public void Harpoon_StunsForFourAndAHalfSeconds_IgnoresNoise_ThenResumes()
        {
            var body = new FakeBody();
            StalkerBrain brain = CreateBrain(body);
            float stunSeconds = 0f;
            int recovered = 0;
            brain.StunStarted += seconds => stunSeconds = seconds;
            brain.StunEnded += () => recovered++;

            brain.Stun(1f);
            Assert.That(brain.State, Is.EqualTo(StalkerStateId.Stunned));
            Assert.That(stunSeconds, Is.EqualTo(4.5f));
            Assert.That(body.Destination, Is.Null, "stopped");
            brain.ReportNoise(new NoiseEvent(Vector3.right, 10f, NoiseType.Cutter), 2f);
            brain.Tick(5.4f);
            Assert.That(brain.State, Is.EqualTo(StalkerStateId.Stunned));
            brain.Tick(5.5f);
            Assert.That(recovered, Is.EqualTo(1));
            Assert.That(brain.State, Is.EqualTo(StalkerStateId.Patrol));
        }

        [Test]
        public void Harpoon_WhileStunned_RefreshesTheTimer()
        {
            var body = new FakeBody();
            StalkerBrain brain = CreateBrain(body);
            brain.Stun(1f);
            brain.Stun(3f);
            brain.Tick(6f);
            Assert.That(brain.State, Is.EqualTo(StalkerStateId.Stunned));
            brain.Tick(7.5f);
            Assert.That(brain.State, Is.Not.EqualTo(StalkerStateId.Stunned));
        }

        [Test]
        public void HidingWitnessedWhileStunned_StalkerGoesForThatLockerAfterRecovering()
        {
            var body = new FakeBody();
            StalkerBrain brain = CreateBrain(body);
            SeePlayer(brain, new Vector3(0f, 0f, 2.5f));
            brain.Stun(0.45f);
            var locker = new FakeHidable { IsOccupied = true };
            brain.ReportHidableEntered(Spot(locker), 0.5f);
            Assert.That(brain.State, Is.EqualTo(StalkerStateId.Stunned));

            brain.Tick(5f);
            Assert.That(brain.State, Is.EqualTo(StalkerStateId.SearchLocker));
        }

        // ------------------------------------------------------------------ NavMesh integration

        [UnityTest]
        public IEnumerator Stalker_OnNavMesh_PausesAtClosedDoorThenOpensIt_AndHarpoonOnlyStuns()
        {
            yield return new EnterPlayMode();

            var root = new GameObject("Stalker test room");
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

                // Added after the bake, like a closed (not welded) bulkhead that keeps the NavMesh walkable.
                var doorObject = new GameObject("Door");
                doorObject.transform.SetParent(root.transform);
                doorObject.transform.position = new Vector3(0f, 1f, 0f);
                doorObject.AddComponent<BoxCollider>().size = new Vector3(4f, 2f, 0.2f);
                var door = doorObject.AddComponent<StationDoor>();
                Physics.SyncTransforms();

                Assert.That(NavMesh.SamplePosition(new Vector3(0f, 0f, -6f), out NavMeshHit spawn, 1f, NavMesh.AllAreas), Is.True);
                var stalkerObject = new GameObject("Stalker");
                stalkerObject.transform.SetParent(root.transform);
                stalkerObject.transform.position = spawn.position;
                var patrolPoint = new GameObject("Patrol point");
                patrolPoint.transform.SetParent(root.transform);
                patrolPoint.transform.position = new Vector3(0f, 0f, 6f);
                var playerObject = new GameObject("Player far away");
                playerObject.transform.SetParent(root.transform);
                playerObject.transform.position = new Vector3(11f, 0f, -11f);

                var stalker = stalkerObject.AddComponent<StalkerMimicAI>();
                stalker.Configure(null, new PlayerContext(playerObject), new[] { patrolPoint.AddComponent<EnemySpawnPoint>() });
                float doorSeenAt = -1f, doorOpenedAt = -1f;
                stalker.OnDoorOpening += _ => doorSeenAt = Time.time;
                door.OnStateChanged += state => { if (state == StationDoor.DoorState.Open) doorOpenedAt = Time.time; };

                double timeout = Time.realtimeSinceStartupAsDouble + 15d;
                while (doorOpenedAt < 0f && Time.realtimeSinceStartupAsDouble < timeout)
                {
                    yield return null;
                }

                Assert.That(doorSeenAt, Is.GreaterThan(0f), "Stalker should notice the closed door on its route");
                Assert.That(door.IsOpen, Is.True);
                Assert.That(doorOpenedAt - doorSeenAt, Is.InRange(0.95f, 1.2f));
                Assert.That(stalker.State, Is.EqualTo(StalkerStateId.Patrol));

                float hitAt = Time.time;
                ((IDamageable)stalker).TakeDamage(DamageType.PhysicalBite, 999f, stalkerObject.transform.position);
                Assert.That(stalker.State, Is.EqualTo(StalkerStateId.Stunned));
                Assert.That(stalker.GetComponent<NavMeshAgent>().isStopped, Is.True);
                while (stalker.State == StalkerStateId.Stunned && Time.realtimeSinceStartupAsDouble < timeout + 8d)
                {
                    yield return null;
                }

                Assert.That(Time.time - hitAt, Is.InRange(4.49f, 4.7f));
                Assert.That(stalker.isActiveAndEnabled, Is.True, "unkillable");
            }
            finally
            {
                Object.Destroy(root);
                NoiseBus.Clear();
                PlayerVitalsEvents.Clear();
            }

            yield return new ExitPlayMode();
        }

        // ------------------------------------------------------------------ helpers

        private static StalkerBrain CreateBrain(FakeBody body)
        {
            var brain = new StalkerBrain(new StalkerProfile(), body);
            brain.Start(0f);
            return brain;
        }

        private static void SeePlayer(StalkerBrain brain, Vector3 player, float from = 0f)
        {
            // 0.4 s of continuous sight clears the 0.3 s reaction time without float-rounding edge cases.
            brain.ReportSight(true, player, from);
            brain.ReportSight(true, player, from + 0.2f);
            brain.ReportSight(true, player, from + 0.4f);
            Assert.That(brain.State, Is.EqualTo(StalkerStateId.Chase));
        }

        private static HidableSpot Spot(IHidable locker) => new(locker, LockerPosition, LockerApproach);

        /// <summary>Player hides out of sight in a locker 3 m away; the passing Stalker starts sniffing at t = 1.</summary>
        private static void BeginSniff(StalkerBrain brain, FakeBody body, FakeHidable locker)
        {
            locker.IsOccupied = true;
            brain.ReportHidableEntered(Spot(locker), 1f);
            Assert.That(brain.State, Is.EqualTo(StalkerStateId.Patrol), "not witnessed");
            brain.Tick(1f);
            Assert.That(brain.State, Is.EqualTo(StalkerStateId.Investigate));
            Assert.That(brain.Investigate.IsSniffing, Is.True);
            Assert.That(body.Destination, Is.EqualTo(LockerApproach));
        }

        private sealed class FakeBody : IStalkerBody
        {
            public static readonly Vector3 PatrolPoint = new(10f, 0f, 0f);

            private bool _arrived;

            public Vector3 Position { get; set; }
            public Vector3? Destination { get; private set; }
            public float Speed { get; private set; }
            public Vector3? LastTurnTarget { get; private set; }
            public bool LastTurnInstant { get; private set; }
            public Vector3? LastPatrolFarFrom { get; private set; }
            public bool Reachable { get; set; } = true;
            public int MoveCalls { get; private set; }
            public bool HasArrived => Destination == null || _arrived;
            public bool IsStuck => false;

            public bool MoveTo(Vector3 destination, float speed)
            {
                MoveCalls++;
                if (!Reachable) return false;
                Destination = destination;
                Speed = speed;
                _arrived = false;
                return true;
            }

            public void Stop() => Destination = null;

            public void TurnTowards(Vector3 point, bool instant)
            {
                LastTurnTarget = point;
                LastTurnInstant = instant;
            }

            public bool TryGetPatrolPoint(Vector3? farFrom, out Vector3 point)
            {
                LastPatrolFarFrom = farFrom;
                point = farFrom.HasValue ? farFrom.Value + Vector3.forward * 30f : PatrolPoint;
                return true;
            }

            public void ArriveNow()
            {
                if (Destination.HasValue) Position = Destination.Value;
                _arrived = true;
            }
        }

        private sealed class FakeHidable : IHidable
        {
            public bool IsOccupied { get; set; }
            public bool IsDoorClosed { get; set; } = true;
            public Transform HideCameraPoint { get; set; }
            public void Enter(PlayerContext ctx) => IsOccupied = true;
            public void Exit(PlayerContext ctx) => IsOccupied = false;
        }

        private sealed class FakeDoor : IDoor
        {
            public bool IsOpen { get; private set; }
            public bool IsWelded { get; set; }
            public int ToggleCount { get; private set; }
            public bool LastByEnemy { get; private set; }

            public void Toggle(bool byEnemy)
            {
                ToggleCount++;
                LastByEnemy = byEnemy;
                IsOpen = !IsOpen;
            }

            public void CutProgress(float delta)
            {
            }
        }
    }
}
