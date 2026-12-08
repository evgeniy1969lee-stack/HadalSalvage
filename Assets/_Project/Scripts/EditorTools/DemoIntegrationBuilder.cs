using System;
using System.Collections.Generic;
using System.IO;
using Hadal.Audio;
using Hadal.Player;
using Hadal.Visuals;
using HadalSalvage.Core;
using HadalSalvage.Core.Data;
using HadalSalvage.Economy;
using HadalSalvage.Enemies;
using HadalSalvage.Enemies.Stalker;
using HadalSalvage.Generation;
using HadalSalvage.Inventory;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace HadalSalvage.EditorTools
{
    /// <summary>
    /// Menu: <c>Hadal/Build Playable Demo Scene</c>.
    /// Wraps Dev 2's 5 real 3D RoomArt modules + StartAirlock + ExtractionPod + DeadEndBulkhead,
    /// validates every room with <see cref="RoomPrefabValidation"/>, creates Sector2_DemoBiome + Loot + Enemy assets,
    /// and assembles the playable <c>Assets/_Project/Scenes/Demo_Integration.unity</c> scene.
    /// </summary>
    public static class DemoIntegrationBuilder
    {
        private const string RoomArtDir = "Assets/_Project/Prefabs/RoomArt";
        private const string RoomsDir = "Assets/_Project/Prefabs/Rooms";
        private const string EnemiesPrefabDir = "Assets/_Project/Prefabs/Enemies";
        private const string PlayerRigPath = "Assets/_Project/Prefabs/Player/PlayerRig.prefab";
        private const string BiomesDir = "Assets/_Project/Data/Biomes";
        private const string LootDataDir = "Assets/_Project/Data/Loot";
        private const string EnemyDataDir = "Assets/_Project/Data/Enemies";
        private const string MaterialsDir = "Assets/_Project/Art/Materials";
        private const string DemoScenePath = "Assets/_Project/Scenes/Demo_Integration.unity";
        private const string SandboxVolumePath = "Assets/_Project/Art/Volumes/VP_Sandbox_Abyss.asset";
        private const string Sector2VolumePath = "Assets/_Project/Art/Volumes/VP_Sector2_Bright.asset";
        private const string ReflectionCubePath = "Assets/_Project/Art/Textures/CM_AbyssReflect.asset";
        private const string NavLayerName = "NavMeshWalkable";

        private static readonly Color CorridorTeal = new Color(0.38f, 0.74f, 0.92f);
        private static readonly Color WarmAmber = new Color(1f, 0.56f, 0.2f);
        private static readonly Color AbyssBlue = new Color(0.28f, 0.65f, 1f);
        private static readonly Color ExtractGreen = new Color(0.25f, 0.95f, 0.55f);

        private readonly struct SocketSpec
        {
            public readonly string Name;
            public readonly Vector3 LocalPosition;
            public readonly float YawDegrees;

            public SocketSpec(string name, Vector3 localPosition, float yawDegrees)
            {
                Name = name;
                LocalPosition = localPosition;
                YawDegrees = yawDegrees;
            }
        }

        [MenuItem("Hadal/Build Playable Demo Scene")]
        public static void BuildPlayableDemoScene()
        {
            BuildInternal(throwOnValidationError: false);
        }

        [MenuItem("Hadal/Open Demo & Play")]
        public static void OpenAndEnterPlayMode()
        {
            if (EditorApplication.isPlaying)
            {
                return;
            }

            EditorSceneManager.OpenScene(DemoScenePath, OpenSceneMode.Single);
            EditorApplication.delayCall += () =>
            {
                Type gameViewType = Type.GetType("UnityEditor.GameView,UnityEditor");
                if (gameViewType != null)
                {
                    EditorWindow.GetWindow(gameViewType).Focus();
                }

                EditorApplication.isPlaying = true;
            };
        }

        /// <summary>Batchmode entry point: fails fast with non-zero exit if any room validation check fails.</summary>
        public static void BuildAllFromBatch()
        {
            BuildInternal(throwOnValidationError: true);
        }

        private static void BuildInternal(bool throwOnValidationError)
        {
            int navLayer = LayerMask.NameToLayer(NavLayerName);
            if (navLayer < 0)
            {
                throw new InvalidOperationException($"Layer '{NavLayerName}' is missing from ProjectSettings/TagManager.asset.");
            }

            EnsureFolder(RoomsDir);
            EnsureFolder(EnemiesPrefabDir);
            EnsureFolder(BiomesDir);
            EnsureFolder(LootDataDir);
            EnsureFolder(EnemyDataDir);

            // 1. Wrap 5 Dev 2 RoomArt prefabs + StartAirlock + ExtractionPod + Bulkhead
            GameObject straight = WrapRoomArt(
                "Corridor_Straight_4m", "Room_Corridor_Straight_4m", RoomRole.Connector,
                new Bounds(new Vector3(0f, 1.8f, 0f), new Vector3(4f, 3.6f, 4f)),
                artOffset: new Vector3(0f, 0f, 2f),
                sockets: new[]
                {
                    new SocketSpec("Socket_North", new Vector3(0f, 0f, 2f), 0f),
                    new SocketSpec("Socket_South", new Vector3(0f, 0f, -2f), 180f)
                },
                navLayer,
                decorate: root =>
                {
                    AddPropLocker(root.transform, new Vector3(1.1f, 0f, 0.8f), 90f);
                    AddPropLootCrate(root.transform, new Vector3(-0.9f, 0f, -0.9f), 20f);
                    AddPoint<LootSpawnPoint>(root.transform, "LootSpawn_Center", new Vector3(0f, 0.1f, -0.5f));
                    AddPoint<EnemySpawnPoint>(root.transform, "EnemySpawn_Center", new Vector3(0f, 0f, 0f));
                    AddLight(root.transform, "CorridorLight", new Vector3(0f, 2.8f, 0f), CorridorTeal, 3.4f, 7.5f);
                    AddEmergencyLamp(root.transform, new Vector3(0f, 3.0f, 0.1f));
                });

            GameObject window = WrapRoomArt(
                "Corridor_Window_4m", "Room_Corridor_Window_4m", RoomRole.Connector,
                new Bounds(new Vector3(0f, 1.8f, 0f), new Vector3(4f, 3.6f, 4f)),
                artOffset: new Vector3(0f, 0f, 2f),
                sockets: new[]
                {
                    new SocketSpec("Socket_North", new Vector3(0f, 0f, 2f), 0f),
                    new SocketSpec("Socket_South", new Vector3(0f, 0f, -2f), 180f)
                },
                navLayer,
                decorate: root =>
                {
                    AddPoint<LootSpawnPoint>(root.transform, "LootSpawn_Window", new Vector3(-0.8f, 0.1f, 0f));
                    AddPoint<EnemySpawnPoint>(root.transform, "EnemySpawn_Window", new Vector3(0f, 0f, 0f));
                    AddLight(root.transform, "WindowFillLight", new Vector3(0f, 2.7f, 0f), CorridorTeal, 2.8f, 7f);
                    AddSpotLight(root.transform, "AbyssSpot", new Vector3(5.5f, 2.4f, 0f), Vector3.left, AbyssBlue, 12f, 11f, 55f);
                });

            GameObject cornerL = WrapRoomArt(
                "Corridor_Corner_L", "Room_Corridor_Corner_L", RoomRole.Connector,
                new Bounds(new Vector3(0f, 1.8f, 0f), new Vector3(4f, 3.6f, 4f)),
                artOffset: new Vector3(0f, 0f, 2f),
                sockets: new[]
                {
                    new SocketSpec("Socket_North", new Vector3(0f, 0f, 2f), 0f),
                    new SocketSpec("Socket_West", new Vector3(-2f, 0f, 0f), -90f)
                },
                navLayer,
                decorate: root =>
                {
                    AddPoint<EnemySpawnPoint>(root.transform, "EnemySpawn_Corner", new Vector3(0f, 0f, 0f));
                    AddLight(root.transform, "CornerLight", new Vector3(0f, 2.8f, 0f), CorridorTeal, 3.6f, 8.5f);
                    AddEmergencyLamp(root.transform, new Vector3(0f, 3.0f, -1.2f));
                });

            GameObject tJunction = WrapRoomArt(
                "Corridor_T_Junction", "Room_Corridor_T_Junction", RoomRole.Connector,
                new Bounds(new Vector3(0f, 1.8f, 0f), new Vector3(4f, 3.6f, 4f)),
                artOffset: new Vector3(0f, 0f, 2f),
                sockets: new[]
                {
                    new SocketSpec("Socket_North", new Vector3(0f, 0f, 2f), 0f),
                    new SocketSpec("Socket_West", new Vector3(-2f, 0f, 0f), -90f),
                    new SocketSpec("Socket_East", new Vector3(2f, 0f, 0f), 90f)
                },
                navLayer,
                decorate: root =>
                {
                    AddPropLootCrate(root.transform, new Vector3(0f, 0f, -1.15f), 0f);
                    AddPoint<LootSpawnPoint>(root.transform, "LootSpawn_Junction", new Vector3(0f, 0.1f, -1.15f));
                    AddPoint<EnemySpawnPoint>(root.transform, "EnemySpawn_Junction", new Vector3(0f, 0f, 0f));
                    AddLight(root.transform, "JunctionLight", new Vector3(0f, 2.8f, 0f), CorridorTeal, 4.0f, 9f);
                    AddEmergencyLamp(root.transform, new Vector3(0f, 3.0f, -1.2f));
                });

            GameObject powerBay = WrapRoomArt(
                "Room_PowerBay_8x8", "Room_PowerBay_8x8", RoomRole.Standard,
                new Bounds(new Vector3(0f, 2.5f, 0f), new Vector3(8f, 5.0f, 8f)),
                artOffset: new Vector3(0f, 0f, 4f),
                sockets: new[]
                {
                    new SocketSpec("Socket_North", new Vector3(0f, 0f, 4f), 0f),
                    new SocketSpec("Socket_South", new Vector3(0f, 0f, -4f), 180f)
                },
                navLayer,
                decorate: root =>
                {
                    AddPropLocker(root.transform, new Vector3(3.1f, 0f, 2.0f), -90f);
                    AddPropLootCrate(root.transform, new Vector3(-2.6f, 0.4f, 2.6f), 35f);
                    AddPropLootCrate(root.transform, new Vector3(2.4f, 0.4f, -2.6f), -20f);
                    AddPoint<LootSpawnPoint>(root.transform, "LootSpawn_PowerA", new Vector3(-2.6f, 0.5f, 2.6f));
                    AddPoint<LootSpawnPoint>(root.transform, "LootSpawn_PowerB", new Vector3(2.4f, 0.5f, -2.6f));
                    AddPoint<EnemySpawnPoint>(root.transform, "EnemySpawn_PowerWest", new Vector3(-2.2f, 0f, 0f));
                    AddPoint<EnemySpawnPoint>(root.transform, "EnemySpawn_PowerEast", new Vector3(2.2f, 0f, 0f));
                    AddLight(root.transform, "PowerLight_N", new Vector3(0f, 4.2f, 2f), CorridorTeal, 4.5f, 11f);
                    AddLight(root.transform, "PowerLight_S", new Vector3(0f, 4.2f, -2f), CorridorTeal, 4.0f, 11f);
                    AddLight(root.transform, "PowerLight_Console", new Vector3(2.6f, 2.3f, 0.4f), WarmAmber, 3.2f, 6.5f);
                    AddEmergencyLamp(root.transform, new Vector3(3.3f, 4.1f, 3.0f));
                    AddEmergencyLamp(root.transform, new Vector3(-3.3f, 4.1f, -3.0f));
                });

            GameObject startAirlock = BuildAirlockOrPodPrefab("Room_StartAirlock", RoomRole.StartAirlock, navLayer, isExtraction: false);
            GameObject extractionPod = BuildAirlockOrPodPrefab("Room_ExtractionPod", RoomRole.ExtractionPod, navLayer, isExtraction: true);
            GameObject bulkhead = BuildDeadEndBulkheadPrefab();

            // Validate every single room prefab with RoomPrefabValidation
            GameObject[] allRooms = { straight, window, cornerL, tJunction, powerBay, startAirlock, extractionPod };
            ValidateAllRooms(allRooms, navLayer, throwOnValidationError);

            // 2. Create 6 LootItemData assets
            LootItemData[] lootItems = CreateDemoLootAssets();

            // 3. Create 2 EnemyConfigData assets + 2 visible Enemy prefabs
            EnemyConfigData scavengerCfg = CreateEnemyConfig(
                "EnemyConfig_BlindScavenger", "enemy_blind_scavenger", EnemyArchetype.BlindScavenger,
                minSector: 1, patrol: 2.0f, investigate: 3.8f, chase: 4.2f,
                damageType: DamageType.SuitPuncture, damage: 20f, stunSec: 3.5f);
            EnemyConfigData stalkerCfg = CreateEnemyConfig(
                "EnemyConfig_StalkerMimic", "enemy_stalker_mimic", EnemyArchetype.StalkerMimic,
                minSector: 2, patrol: 2.2f, investigate: 3.4f, chase: 5.0f,
                damageType: DamageType.PhysicalBite, damage: 25f, stunSec: 4.5f);

            GameObject scavengerPrefab = CreateEnemyPrefab("Enemy_BlindScavenger", isStalker: false);
            GameObject stalkerPrefab = CreateEnemyPrefab("Enemy_StalkerMimic", isStalker: true);
            AssignObjectField(scavengerCfg, "enemyPrefab", scavengerPrefab);
            AssignObjectField(stalkerCfg, "enemyPrefab", stalkerPrefab);

            // 4. Create Sector2_DemoBiome.asset
            BiomeGenerationConfig biome = CreateDemoBiomeAsset(
                startAirlock, extractionPod, bulkhead,
                straight, window, cornerL, tJunction, powerBay,
                lootItems, scavengerCfg, stalkerCfg);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            // 5. Build Demo_Integration.unity
            BuildDemoScene(biome, navLayer, scavengerPrefab, scavengerCfg, stalkerPrefab, stalkerCfg);
            AssetDatabase.SaveAssets();

            Debug.Log("[HadalSalvage] Playable demo built & validated successfully: " + DemoScenePath);
        }

        // ------------------------------------------------------------------ Room Prefabs

        private static GameObject WrapRoomArt(
            string artPrefabName,
            string roomPrefabName,
            RoomRole role,
            Bounds bounds,
            Vector3 artOffset,
            SocketSpec[] sockets,
            int navLayer,
            Action<GameObject> decorate)
        {
            string artPath = $"{RoomArtDir}/{artPrefabName}.prefab";
            var artAsset = AssetDatabase.LoadAssetAtPath<GameObject>(artPath);
            if (artAsset == null)
            {
                throw new FileNotFoundException($"RoomArt prefab not found: {artPath}");
            }

            string destPath = $"{RoomsDir}/{roomPrefabName}.prefab";
            Scene preview = EditorSceneManager.NewPreviewScene();
            try
            {
                var root = new GameObject(roomPrefabName);
                SceneManager.MoveGameObjectToScene(root, preview);

                var nestedArt = (GameObject)PrefabUtility.InstantiatePrefab(artAsset, root.transform);
                nestedArt.transform.localPosition = artOffset;
                nestedArt.transform.localRotation = Quaternion.identity;

                // Continuous walkable floor collider on NavMeshWalkable layer
                AddWalkableFloorCollider(root.transform, bounds.size.x, bounds.size.z, navLayer);

                // Root bounds trigger + RoomMetadata
                var meta = root.AddComponent<RoomMetadata>();
                var footprint = root.AddComponent<BoxCollider>();
                footprint.isTrigger = true;
                footprint.center = bounds.center;
                footprint.size = bounds.size;
                meta.ConfigureForProceduralSetup(roomPrefabName, role, bounds, footprint);

                // DoorSockets along perimeter (+Z outward)
                for (int i = 0; i < sockets.Length; i++)
                {
                    var sockGo = new GameObject(sockets[i].Name);
                    sockGo.transform.SetParent(root.transform, false);
                    sockGo.transform.localPosition = sockets[i].LocalPosition;
                    sockGo.transform.localRotation = Quaternion.Euler(0f, sockets[i].YawDegrees, 0f);
                    sockGo.AddComponent<DoorSocket>();
                }

                decorate?.Invoke(root);

                GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, destPath);
                if (saved == null)
                {
                    throw new InvalidOperationException($"Failed to save room prefab: {destPath}");
                }

                return saved;
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(preview);
            }
        }

        private static GameObject BuildAirlockOrPodPrefab(string prefabName, RoomRole role, int navLayer, bool isExtraction)
        {
            string destPath = $"{RoomsDir}/{prefabName}.prefab";
            Material steel = LoadMaterial("M_RustySteel", new Color(0.26f, 0.24f, 0.22f));
            Material floorMat = LoadMaterial("M_GrateFloor", new Color(0.16f, 0.19f, 0.20f));
            Material brass = LoadMaterial("M_Brass", new Color(0.68f, 0.50f, 0.22f));

            Scene preview = EditorSceneManager.NewPreviewScene();
            try
            {
                var root = new GameObject(prefabName);
                SceneManager.MoveGameObjectToScene(root, preview);

                var bounds = new Bounds(new Vector3(0f, 1.8f, 0f), new Vector3(4f, 3.6f, 4f));
                var meta = root.AddComponent<RoomMetadata>();
                var footprint = root.AddComponent<BoxCollider>();
                footprint.isTrigger = true;
                footprint.center = bounds.center;
                footprint.size = bounds.size;
                meta.ConfigureForProceduralSetup(prefabName, role, bounds, footprint);

                // Floor on NavMeshWalkable
                GameObject floor = CreateBox(root.transform, "Floor", new Vector3(0f, -0.1f, 0f), new Vector3(4f, 0.2f, 4f), floorMat);
                floor.layer = navLayer;

                // Ceiling & 3 closed walls (-Z back, -X left, +X right); +Z is the doorway socket
                CreateBox(root.transform, "Ceiling", new Vector3(0f, 3.5f, 0f), new Vector3(4f, 0.2f, 4f), steel);
                CreateBox(root.transform, "Wall_Back", new Vector3(0f, 1.7f, -1.9f), new Vector3(4f, 3.4f, 0.2f), steel);
                CreateBox(root.transform, "Wall_Left", new Vector3(-1.9f, 1.7f, 0f), new Vector3(0.2f, 3.4f, 4f), steel);
                CreateBox(root.transform, "Wall_Right", new Vector3(1.9f, 1.7f, 0f), new Vector3(0.2f, 3.4f, 4f), steel);
                CreateBox(root.transform, "DoorHeader", new Vector3(0f, 3.1f, 1.9f), new Vector3(4f, 0.8f, 0.2f), steel);

                var socketGo = new GameObject("Socket_North");
                socketGo.transform.SetParent(root.transform, false);
                socketGo.transform.localPosition = new Vector3(0f, 0f, 2f);
                socketGo.transform.localRotation = Quaternion.identity;
                socketGo.AddComponent<DoorSocket>();

                if (isExtraction)
                {
                    GameObject console = CreateBox(root.transform, "ExtractionConsole", new Vector3(0f, 0.9f, -1.1f), new Vector3(1.1f, 1.8f, 0.7f), brass);
                    console.AddComponent<ExtractionPodInteractable>();
                    AddLight(root.transform, "ExtractionBeacon", new Vector3(0f, 2.7f, -0.5f), ExtractGreen, 5.5f, 9f);
                }
                else
                {
                    AddLight(root.transform, "AirlockLight", new Vector3(0f, 2.8f, 0f), WarmAmber, 4.5f, 9f);
                    AddLight(root.transform, "AirlockDoorGlow", new Vector3(0f, 2.4f, 1.4f), CorridorTeal, 2.8f, 7f);
                    AddEmergencyLamp(root.transform, new Vector3(0f, 3.2f, -1.4f));
                }

                return PrefabUtility.SaveAsPrefabAsset(root, destPath);
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(preview);
            }
        }

        private static GameObject BuildDeadEndBulkheadPrefab()
        {
            string destPath = $"{RoomsDir}/DeadEnd_Bulkhead.prefab";
            Material steel = LoadMaterial("M_RustySteel", new Color(0.28f, 0.22f, 0.18f));
            Scene preview = EditorSceneManager.NewPreviewScene();
            try
            {
                var root = new GameObject("DeadEnd_Bulkhead");
                SceneManager.MoveGameObjectToScene(root, preview);
                CreateBox(root.transform, "BulkheadWall", new Vector3(0f, 1.7f, 0f), new Vector3(3.8f, 3.4f, 0.25f), steel);
                AddLight(root.transform, "BulkheadRedGlow", new Vector3(0f, 2.5f, -0.3f), new Color(1f, 0.18f, 0.08f), 1.6f, 4.5f);
                return PrefabUtility.SaveAsPrefabAsset(root, destPath);
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(preview);
            }
        }

        private static void ValidateAllRooms(GameObject[] rooms, int navLayer, bool throwOnError)
        {
            int failed = 0;
            for (int i = 0; i < rooms.Length; i++)
            {
                string[] errors = RoomPrefabValidation.Validate(rooms[i], navLayer);
                var messages = new List<string>();
                for (int e = 0; e < errors.Length; e++)
                {
                    if (!string.IsNullOrEmpty(errors[e])) messages.Add(errors[e]);
                }

                if (messages.Count > 0)
                {
                    failed++;
                    Debug.LogError($"[RoomValidator] FAILED {rooms[i].name}: {string.Join(" | ", messages)}");
                }
                else
                {
                    Debug.Log($"[RoomValidator] PASSED {rooms[i].name} (6/6 green)");
                }
            }

            if (failed > 0 && throwOnError)
            {
                throw new InvalidOperationException($"{failed} wrapped room prefab(s) failed RoomPrefabValidation.");
            }
        }

        // ------------------------------------------------------------------ Data Assets & Enemy Prefabs

        private static LootItemData[] CreateDemoLootAssets()
        {
            return new[]
            {
                CreateLootAsset("Loot_BlackBox", "loot_blackbox", "Чёрный ящик «Акватиса»", 1, 1, 1.2f, 320, 1, true, true, "data", "electronics"),
                CreateLootAsset("Loot_ReactorCore", "loot_reactor_core", "Топливный стержень", 2, 2, 6.0f, 650, 2, true, false, "reactor"),
                CreateLootAsset("Loot_MedModule", "loot_med_module", "Медмодуль глубоководный", 2, 1, 1.5f, 220, 1, false, true, "medical"),
                CreateLootAsset("Loot_NavChip", "loot_nav_chip", "Навигационный чип", 1, 1, 0.3f, 180, 1, true, true, "electronics", "data"),
                CreateLootAsset("Loot_CableCoil", "loot_cable_coil", "Кабельная бухта", 2, 1, 2.0f, 95, 1, false, true, "scrap"),
                CreateLootAsset("Loot_DiveRelic", "loot_dive_relic", "Реликвия Бездны", 1, 1, 0.6f, 420, 2, true, true, "relic")
            };
        }

        private static LootItemData CreateLootAsset(
            string fileName,
            string itemId,
            string displayName,
            int w,
            int h,
            float weightKg,
            int baseValue,
            int minSector,
            bool highValueSonar,
            bool allowPouch,
            params string[] tags)
        {
            string path = $"{LootDataDir}/{fileName}.asset";
            var asset = AssetDatabase.LoadAssetAtPath<LootItemData>(path);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<LootItemData>();
                AssetDatabase.CreateAsset(asset, path);
            }

            var so = new SerializedObject(asset);
            so.FindProperty("itemId").stringValue = itemId;
            so.FindProperty("displayNameLocKey").stringValue = displayName;
            so.FindProperty("width").intValue = w;
            so.FindProperty("height").intValue = h;
            so.FindProperty("weightKg").floatValue = weightKg;
            so.FindProperty("baseValue").intValue = baseValue;
            so.FindProperty("minSectorTier").intValue = minSector;
            so.FindProperty("isHighValueSonarTarget").boolValue = highValueSonar;
            so.FindProperty("allowedInSecurePouch").boolValue = allowPouch;
            SerializedProperty tagsProp = so.FindProperty("contractTags");
            tagsProp.arraySize = tags.Length;
            for (int i = 0; i < tags.Length; i++)
            {
                tagsProp.GetArrayElementAtIndex(i).stringValue = tags[i];
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(asset);
            return asset;
        }

        private static EnemyConfigData CreateEnemyConfig(
            string fileName,
            string enemyId,
            EnemyArchetype archetype,
            int minSector,
            float patrol,
            float investigate,
            float chase,
            DamageType damageType,
            float damage,
            float stunSec)
        {
            string path = $"{EnemyDataDir}/{fileName}.asset";
            var asset = AssetDatabase.LoadAssetAtPath<EnemyConfigData>(path);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<EnemyConfigData>();
                AssetDatabase.CreateAsset(asset, path);
            }

            var so = new SerializedObject(asset);
            so.FindProperty("enemyId").stringValue = enemyId;
            so.FindProperty("archetype").enumValueIndex = (int)archetype;
            so.FindProperty("minSectorTier").intValue = minSector;
            so.FindProperty("patrolSpeed").floatValue = patrol;
            so.FindProperty("investigateSpeed").floatValue = investigate;
            so.FindProperty("chaseSpeed").floatValue = chase;
            so.FindProperty("primaryDamageType").enumValueIndex = (int)damageType;
            so.FindProperty("damageAmount").floatValue = damage;
            so.FindProperty("harpoonStunSeconds").floatValue = stunSec;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(asset);
            return asset;
        }

        private static GameObject CreateEnemyPrefab(string prefabName, bool isStalker)
        {
            string destPath = $"{EnemiesPrefabDir}/{prefabName}.prefab";
            Material bodyMat = CreateOrLoadColorMaterial(
                isStalker ? "M_Demo_StalkerBody" : "M_Demo_ScavengerBody",
                isStalker ? new Color(0.14f, 0.06f, 0.22f) : new Color(0.28f, 0.14f, 0.11f),
                emission: null);
            Material eyeMat = CreateOrLoadColorMaterial(
                isStalker ? "M_Demo_StalkerEye" : "M_Demo_ScavengerEye",
                isStalker ? new Color(0.85f, 0.25f, 1f) : new Color(1f, 0.55f, 0.15f),
                emission: isStalker ? new Color(0.9f, 0.25f, 1f) * 3.5f : new Color(1f, 0.45f, 0.1f) * 2.5f);

            Scene preview = EditorSceneManager.NewPreviewScene();
            try
            {
                var root = new GameObject(prefabName);
                SceneManager.MoveGameObjectToScene(root, preview);

                float height = isStalker ? 2.15f : 1.55f;
                var agent = root.AddComponent<NavMeshAgent>();
                agent.radius = 0.4f;
                agent.height = height;
                agent.speed = isStalker ? 2.2f : 2.0f;

                var col = root.AddComponent<CapsuleCollider>();
                col.radius = 0.42f;
                col.height = height;
                col.center = new Vector3(0f, height * 0.5f, 0f);

                var torso = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                torso.name = "BodyMesh";
                torso.transform.SetParent(root.transform, false);
                torso.transform.localPosition = new Vector3(0f, height * 0.5f, 0f);
                torso.transform.localScale = new Vector3(0.68f, height * 0.5f, 0.68f);
                Object.DestroyImmediate(torso.GetComponent<Collider>());
                torso.GetComponent<Renderer>().sharedMaterial = bodyMat;

                var eyesPivot = new GameObject("Eyes");
                eyesPivot.transform.SetParent(root.transform, false);
                eyesPivot.transform.localPosition = new Vector3(0f, height - 0.28f, 0.32f);

                var eyeMesh = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                eyeMesh.name = "EyeGlow";
                eyeMesh.transform.SetParent(eyesPivot.transform, false);
                eyeMesh.transform.localScale = new Vector3(0.24f, 0.12f, 0.12f);
                Object.DestroyImmediate(eyeMesh.GetComponent<Collider>());
                eyeMesh.GetComponent<Renderer>().sharedMaterial = eyeMat;

                if (isStalker)
                {
                    var ai = root.AddComponent<StalkerMimicAI>();
                    AssignObjectField(ai, "eyes", eyesPivot.transform);
                    root.AddComponent<EnemyAudioOcclusion>();
                }
                else
                {
                    root.AddComponent<BlindScavengerAI>();
                }

                return PrefabUtility.SaveAsPrefabAsset(root, destPath);
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(preview);
            }
        }

        private static BiomeGenerationConfig CreateDemoBiomeAsset(
            GameObject startAirlock,
            GameObject extractionPod,
            GameObject bulkhead,
            GameObject straight,
            GameObject window,
            GameObject cornerL,
            GameObject tJunction,
            GameObject powerBay,
            LootItemData[] lootItems,
            EnemyConfigData scavengerCfg,
            EnemyConfigData stalkerCfg)
        {
            string path = $"{BiomesDir}/Sector2_DemoBiome.asset";
            var biome = AssetDatabase.LoadAssetAtPath<BiomeGenerationConfig>(path);
            if (biome == null)
            {
                biome = ScriptableObject.CreateInstance<BiomeGenerationConfig>();
                AssetDatabase.CreateAsset(biome, path);
            }

            var so = new SerializedObject(biome);
            so.FindProperty("sectorIndex").intValue = 2;
            so.FindProperty("biomeId").stringValue = "sector_2_aquatis_demo";
            so.FindProperty("displayNameLocKey").stringValue = "Сектор 2 · Энергоблок «Акватис»";
            so.FindProperty("pressureOxygenMultiplier").floatValue = 1.15f;
            so.FindProperty("targetRoomCount").intValue = 12;
            so.FindProperty("minExtractionDepth").intValue = 4;
            so.FindProperty("gridStepMeters").floatValue = 4.0f;
            so.FindProperty("boundsCollisionTolerance").floatValue = 0.05f;
            so.FindProperty("maxPlacementAttempts").intValue = 250;
            so.FindProperty("startAirlockPrefab").objectReferenceValue = startAirlock;
            so.FindProperty("extractionPodPrefab").objectReferenceValue = extractionPod;
            so.FindProperty("deadEndBulkheadPrefab").objectReferenceValue = bulkhead;

            (GameObject prefab, float weight, int maxInst)[] pool =
            {
                (straight, 3.0f, 0),
                (window, 2.2f, 0),
                (cornerL, 3.0f, 0),
                (tJunction, 4.0f, 0),
                (powerBay, 2.5f, 3)
            };
            SerializedProperty poolProp = so.FindProperty("roomPool");
            poolProp.arraySize = pool.Length;
            for (int i = 0; i < pool.Length; i++)
            {
                SerializedProperty elem = poolProp.GetArrayElementAtIndex(i);
                elem.FindPropertyRelative("roomPrefab").objectReferenceValue = pool[i].prefab;
                elem.FindPropertyRelative("weight").floatValue = pool[i].weight;
                elem.FindPropertyRelative("maxInstances").intValue = pool[i].maxInst;
            }

            SerializedProperty lootProp = so.FindProperty("lootTable");
            lootProp.arraySize = lootItems.Length;
            for (int i = 0; i < lootItems.Length; i++)
            {
                SerializedProperty elem = lootProp.GetArrayElementAtIndex(i);
                elem.FindPropertyRelative("item").objectReferenceValue = lootItems[i];
                elem.FindPropertyRelative("weight").floatValue = lootItems[i].IsHighValueSonarTarget ? 1.5f : 2.5f;
            }

            SerializedProperty enemyProp = so.FindProperty("enemySpawns");
            enemyProp.arraySize = 2;
            enemyProp.GetArrayElementAtIndex(0).FindPropertyRelative("enemy").objectReferenceValue = scavengerCfg;
            enemyProp.GetArrayElementAtIndex(0).FindPropertyRelative("minCount").intValue = 1;
            enemyProp.GetArrayElementAtIndex(0).FindPropertyRelative("maxCount").intValue = 1;
            enemyProp.GetArrayElementAtIndex(1).FindPropertyRelative("enemy").objectReferenceValue = stalkerCfg;
            enemyProp.GetArrayElementAtIndex(1).FindPropertyRelative("minCount").intValue = 1;
            enemyProp.GetArrayElementAtIndex(1).FindPropertyRelative("maxCount").intValue = 1;

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(biome);
            return biome;
        }

        // ------------------------------------------------------------------ Scene Assembly

        private static void BuildDemoScene(
            BiomeGenerationConfig biome,
            int navLayer,
            GameObject scavengerPrefab,
            EnemyConfigData scavengerCfg,
            GameObject stalkerPrefab,
            EnemyConfigData stalkerCfg)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SceneManager.SetActiveScene(scene);

            // Lighting & fog from Sandbox_Dev2 / Sector 2 atmosphere
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.03f, 0.13f, 0.15f);
            RenderSettings.fogDensity = 0.042f;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.035f, 0.075f, 0.095f);
            RenderSettings.skybox = null;

            Cubemap reflectionCube = AssetDatabase.LoadAssetAtPath<Cubemap>(ReflectionCubePath);
            if (reflectionCube != null)
            {
                RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
                RenderSettings.customReflectionTexture = reflectionCube;
                RenderSettings.reflectionIntensity = 1f;
            }

            VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(SandboxVolumePath)
                ?? AssetDatabase.LoadAssetAtPath<VolumeProfile>(Sector2VolumePath);
            var volumeGo = new GameObject("Global Volume");
            var volume = volumeGo.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = profile;

            // FMOD underwater abyss ambience
            var audioGo = new GameObject("Audio_Ambience");
            audioGo.AddComponent<AudioAmbienceDirector>();

            // Procedural StationFloorGenerator + NavMeshSurface (layerMask = NavMeshWalkable)
            var floorGo = new GameObject("StationFloor");
            var surface = floorGo.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Children;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surface.layerMask = 1 << navLayer;

            var generator = floorGo.AddComponent<StationFloorGenerator>();
            var genSo = new SerializedObject(generator);
            genSo.FindProperty("biomeConfig").objectReferenceValue = biome;
            genSo.FindProperty("navMeshSurface").objectReferenceValue = surface;
            genSo.FindProperty("generatedRoot").objectReferenceValue = floorGo.transform;
            genSo.FindProperty("generateOnStart").boolValue = true;
            genSo.FindProperty("defaultSeed").intValue = 202608;
            genSo.ApplyModifiedPropertiesWithoutUndo();

            // PlayerRig at StartAirlock origin + PlayerVitalsRunner + SonarProvider + DemoPlayerBootstrap
            var playerRigAsset = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerRigPath);
            if (playerRigAsset == null)
            {
                throw new FileNotFoundException($"Dev 2 PlayerRig prefab not found: {PlayerRigPath}");
            }

            var playerRig = (GameObject)PrefabUtility.InstantiatePrefab(playerRigAsset, scene);
            playerRig.transform.SetPositionAndRotation(new Vector3(0f, 0.05f, 0f), Quaternion.identity);

            UnderwaterPlayerController controller = playerRig.GetComponentInChildren<UnderwaterPlayerController>(true);
            GameObject bodyObj = controller != null ? controller.gameObject : playerRig;
            if (bodyObj.GetComponent<PlayerVitalsRunner>() == null)
            {
                bodyObj.AddComponent<PlayerVitalsRunner>();
            }

            if (playerRig.GetComponentInChildren<SonarProvider>(true) == null)
            {
                playerRig.AddComponent<SonarProvider>();
            }

            var bootstrap = playerRig.AddComponent<DemoPlayerBootstrap>();
            AssignObjectField(bootstrap, "floorGenerator", generator);

            // DemoEncounterSpawner (1 BlindScavengerAI + 1 StalkerMimicAI on distant EnemySpawnPoints)
            var spawnerGo = new GameObject("EncounterSpawner");
            var spawner = spawnerGo.AddComponent<DemoEncounterSpawner>();
            var spawnerSo = new SerializedObject(spawner);
            spawnerSo.FindProperty("floorGenerator").objectReferenceValue = generator;
            spawnerSo.FindProperty("playerBootstrap").objectReferenceValue = bootstrap;
            spawnerSo.FindProperty("blindScavengerPrefab").objectReferenceValue = scavengerPrefab;
            spawnerSo.FindProperty("blindScavengerConfig").objectReferenceValue = scavengerCfg;
            spawnerSo.FindProperty("stalkerMimicPrefab").objectReferenceValue = stalkerPrefab;
            spawnerSo.FindProperty("stalkerMimicConfig").objectReferenceValue = stalkerCfg;
            spawnerSo.FindProperty("minDistanceFromStart").floatValue = 8f;
            spawnerSo.ApplyModifiedPropertiesWithoutUndo();

            EnsureFolder("Assets/_Project/Scenes");
            EditorSceneManager.SaveScene(scene, DemoScenePath);
        }

        // ------------------------------------------------------------------ Helpers

        private static void AddWalkableFloorCollider(Transform parent, float sizeX, float sizeZ, int navLayer)
        {
            var floor = new GameObject("NavMeshFloorCollider");
            floor.layer = navLayer;
            floor.transform.SetParent(parent, false);
            var box = floor.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, -0.1f, 0f);
            box.size = new Vector3(sizeX, 0.2f, sizeZ);
        }

        private static void AddPropLocker(Transform parent, Vector3 localPos, float yaw)
        {
            var lockerAsset = AssetDatabase.LoadAssetAtPath<GameObject>($"{RoomArtDir}/Prop_Locker.prefab");
            if (lockerAsset == null) return;
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(lockerAsset, parent);
            inst.transform.localPosition = localPos;
            inst.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            if (inst.GetComponentInChildren<LockerHidable>(true) == null)
            {
                inst.AddComponent<LockerHidable>();
            }
        }

        private static void AddPropLootCrate(Transform parent, Vector3 localPos, float yaw)
        {
            var crateAsset = AssetDatabase.LoadAssetAtPath<GameObject>($"{RoomArtDir}/Prop_Crate_Aquatis.prefab");
            if (crateAsset == null) return;
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(crateAsset, parent);
            inst.transform.localPosition = localPos;
            inst.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            if (inst.GetComponent<LootContainerInteractable>() == null)
            {
                inst.AddComponent<LootContainerInteractable>();
            }
        }

        private static void AddEmergencyLamp(Transform parent, Vector3 localPos)
        {
            var lampAsset = AssetDatabase.LoadAssetAtPath<GameObject>($"{RoomArtDir}/Prop_EmergencyLight.prefab");
            if (lampAsset == null) return;
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(lampAsset, parent);
            inst.transform.localPosition = localPos;
            inst.transform.localRotation = Quaternion.identity;
        }

        private static T AddPoint<T>(Transform parent, string name, Vector3 localPos) where T : Component
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            return go.AddComponent<T>();
        }

        private static void AddLight(Transform parent, string name, Vector3 localPos, Color color, float intensity, float range)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.intensity = intensity;
            l.range = range;
            l.shadows = LightShadows.None;
        }

        private static void AddSpotLight(Transform parent, string name, Vector3 localPos, Vector3 dir, Color color, float intensity, float range, float angle)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.LookRotation(dir, Vector3.up);
            var l = go.AddComponent<Light>();
            l.type = LightType.Spot;
            l.color = color;
            l.intensity = intensity;
            l.range = range;
            l.spotAngle = angle;
            l.innerSpotAngle = angle * 0.45f;
            l.shadows = LightShadows.None;
            go.AddComponent<LightShaft>();
        }

        private static GameObject CreateBox(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            if (mat != null) go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        private static Material LoadMaterial(string name, Color fallbackColor)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsDir}/{name}.mat");
            return mat != null ? mat : CreateOrLoadColorMaterial(name, fallbackColor, null);
        }

        private static Material CreateOrLoadColorMaterial(string name, Color baseColor, Color? emission)
        {
            EnsureFolder(MaterialsDir);
            string path = $"{MaterialsDir}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }

            mat.SetColor("_BaseColor", baseColor);
            if (emission.HasValue)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emission.Value);
            }

            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void AssignObjectField(Object target, string propertyName, Object value)
        {
            var so = new SerializedObject(target);
            SerializedProperty prop = so.FindProperty(propertyName);
            if (prop != null)
            {
                prop.objectReferenceValue = value;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(target);
            }
        }

        private static void EnsureFolder(string assetPath)
        {
            if (AssetDatabase.IsValidFolder(assetPath)) return;
            string[] parts = assetPath.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next))
                {
                    AssetDatabase.CreateFolder(current, parts[i]);
                }

                current = next;
            }
        }
    }
}
