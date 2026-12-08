using System.IO;
using Hadal.EditorTools.Dev2;
using Hadal.Player;
using Hadal.Visuals;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Hadal.Art.Editor
{
    /// <summary>
    /// Hadal/Art/Build Sector 2 Test Map: собирает сцену Sector2_Test.unity для прогулки. Из префабов RoomArt складывается маршрут
    /// (коридор → окно → поворот → коридор → развилка → зал энергоблока и тупик с окном), расставляются шкаф, ящики, лампы,
    /// тёплый и холодный свет, лучи, туман и пост-обработка заметно светлее песочницы. В сцену ставится PlayerRig.
    /// Каждый модуль уходит от входа к -Z; поворот «L» выходит в -X, развилка в обе стороны.
    /// </summary>
    public static class Sector2TestMapBuilder
    {
        const string ScenePath = "Assets/_Project/Scenes/Sector2_Test.unity";
        const string PrefabDir = "Assets/_Project/Prefabs/RoomArt/";
        const string VolumePath = "Assets/_Project/Art/Volumes/VP_Sector2_Bright.asset";

        const string CubemapPath = "Assets/_Project/Art/Textures/CM_AbyssReflect.asset";

        static readonly Color Teal = new Color(0.40f, 0.72f, 0.95f);
        static readonly Color Warm = new Color(1f, 0.55f, 0.2f);
        static readonly Color Abyss = new Color(0.3f, 0.65f, 1f);

        static Transform map;

        [MenuItem("Hadal/Art/Build Sector 2 Test Map")]
        public static void Run()
        {
            if (EditorApplication.isPlaying) { Debug.LogWarning("[Hadal] Выйди из Play Mode перед сборкой тестовой карты."); return; }
            EditorSceneManager.SaveOpenScenes();
            Directory.CreateDirectory("Assets/_Project/Scenes");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            SetupEnvironment();
            map = new GameObject("Sector2_Map").transform;
            BuildLayout();
            BuildPlayer();

            EditorSceneManager.SaveScene(scene, ScenePath);
            Debug.Log("[Hadal] Тестовая карта собрана: " + ScenePath);
        }

        // ------------------------------------------------------------------ окружение
        static void SetupEnvironment()
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.025f, 0.09f, 0.13f);
            RenderSettings.fogDensity = 0.032f;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.07f, 0.13f, 0.17f);
            RenderSettings.skybox = null;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            RenderSettings.customReflectionTexture = MakeReflectionCubemap();
            RenderSettings.reflectionIntensity = 1f;
            TuneMaterials();

            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.DeleteAsset(VolumePath);
            AssetDatabase.CreateAsset(profile, VolumePath);
            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(0.8f); bloom.intensity.Override(1.8f); bloom.scatter.Override(0.75f);
            bloom.tint.Override(new Color(0.8f, 1f, 1f));
            var vig = profile.Add<Vignette>(true);
            vig.intensity.Override(0.42f); vig.smoothness.Override(0.5f); vig.color.Override(Color.black);
            var ca = profile.Add<ColorAdjustments>(true);
            ca.postExposure.Override(0.25f); ca.contrast.Override(22f); ca.saturation.Override(-18f);
            ca.colorFilter.Override(new Color(0.78f, 0.95f, 1f));
            profile.Add<Tonemapping>(true).mode.Override(TonemappingMode.ACES);
            var grain = profile.Add<FilmGrain>(true);
            grain.type.Override(FilmGrainLookup.Thin1); grain.intensity.Override(0.24f);
            foreach (var c in profile.components) AssetDatabase.AddObjectToAsset(c, profile);
            EditorUtility.SetDirty(profile);

            var vol = new GameObject("Global Volume").AddComponent<Volume>();
            vol.isGlobal = true; vol.sharedProfile = profile;
        }

        // Без неба металл отражает чёрное. Кубмап «толща воды»: светлее сверху, темнее у дна, бирюзовый по бокам.
        static Cubemap MakeReflectionCubemap()
        {
            const int size = 16;
            Directory.CreateDirectory("Assets/_Project/Art/Textures");
            var cube = new Cubemap(size, TextureFormat.RGBA32, false);
            Color top = new Color(0.22f, 0.36f, 0.44f), side = new Color(0.08f, 0.17f, 0.22f), bottom = new Color(0.02f, 0.04f, 0.05f);
            foreach (CubemapFace face in System.Enum.GetValues(typeof(CubemapFace)))
            {
                if (face == CubemapFace.Unknown) continue;
                Color c = face == CubemapFace.PositiveY ? top : face == CubemapFace.NegativeY ? bottom : side;
                var px = new Color[size * size];
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                        px[y * size + x] = face is CubemapFace.PositiveY or CubemapFace.NegativeY ? c : Color.Lerp(bottom, top, Mathf.Lerp(0.15f, 0.7f, y / (size - 1f))) * 0.5f + side * 0.5f;
                cube.SetPixels(px, face);
            }
            cube.Apply();
            AssetDatabase.DeleteAsset(CubemapPath);
            AssetDatabase.CreateAsset(cube, CubemapPath);
            return AssetDatabase.LoadAssetAtPath<Cubemap>(CubemapPath);
        }

        // Ржавчина и решётка были слишком «металлическими» и без неба выглядели чёрными: чуть светлее и матовее.
        static void TuneMaterials()
        {
            Tune("M_RustySteel", new Color(0.40f, 0.24f, 0.15f), 0.35f, 0.4f);
            Tune("M_GrateFloor", new Color(0.18f, 0.21f, 0.22f), 0.45f, 0.4f);
            Tune("M_Brass", new Color(0.70f, 0.52f, 0.20f), 0.75f, 0.55f);
            Tune("M_Wood", new Color(0.40f, 0.28f, 0.16f), 0f, 0.15f);
            AssetDatabase.SaveAssets();
        }

        static void Tune(string name, Color color, float metallic, float smooth)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/Materials/" + name + ".mat");
            if (m == null) return;
            m.SetColor("_BaseColor", color); m.SetFloat("_Metallic", metallic); m.SetFloat("_Smoothness", smooth);
            EditorUtility.SetDirty(m);
        }

        // ------------------------------------------------------------------ маршрут
        static void BuildLayout()
        {
            // S1 → Окно → Поворот (выход в -X) → S2 (по -X) → Развилка
            var s1 = Spawn("Corridor_Straight_4m", new Vector3(0, 0, 0), 0f);
            var w1 = Spawn("Corridor_Window_4m", new Vector3(0, 0, -4), 0f);
            var corner = Spawn("Corridor_Corner_L", new Vector3(0, 0, -8), 0f);
            var s2 = Spawn("Corridor_Straight_4m", new Vector3(-2, 0, -10), 90f);
            var tee = Spawn("Corridor_T_Junction", new Vector3(-6, 0, -10), 90f);
            // Из развилки: на -Z зал энергоблока, на +Z тупик с окном.
            var room = Spawn("Room_PowerBay_8x8", new Vector3(-8, 0, -12), 0f);
            var s3 = Spawn("Corridor_Straight_4m", new Vector3(-8, 0, -8), 180f);
            var w2 = Spawn("Corridor_Window_4m", new Vector3(-8, 0, -4), 180f);

            // Заглушки торцов, чтобы не видеть пустоту.
            Cap(new Vector3(0, 1.6f, 0.1f), 0f);
            Cap(new Vector3(-8, 1.6f, 0.1f), 0f);
            Cap(new Vector3(-8, 1.6f, -20.1f), 0f);

            // Свет коридоров: один основной холодный плафон на модуль, второй слабее и у s2/s3 «умирающий»: между ними пятна тьмы.
            foreach (var m in new[] { s1, w1, s2, s3, w2 })
            {
                PointLight(m, new Vector3(0, 2.8f, -1f), Teal, 3.6f, 7f);
                PointLight(m, new Vector3(0, 2.8f, -3f), Teal, 2.2f, 6f, dying: m == s2 || m == s3);
            }
            PointLight(corner, new Vector3(0, 2.8f, -2f), Teal, 4.2f, 9f);
            PointLight(tee, new Vector3(0, 2.8f, -2f), Teal, 4.2f, 9f, dying: true);
            foreach (var m in new[] { s1, s2, s3 }) Lamp(m, new Vector3(0f, 3.0f, -1.9f));
            Lamp(corner, new Vector3(0f, 3.0f, -3.4f));
            Lamp(tee, new Vector3(0f, 3.0f, -3.4f));

            // Свет из бездны сквозь окна: окно слева по ходу, т.е. на +X локально.
            AbyssShaft(w1, new Vector3(6.5f, 2.6f, -2f));
            AbyssShaft(w2, new Vector3(6.5f, 2.6f, -2f));

            BuildPowerBayLights(room);
            BuildProps(s1, s2, s3, room);
            BuildLife(new[] { s1, w1, s2, s3, w2, corner, tee }, new[] { w1, w2 }, room);
        }

        // Живость: взвесь во всех помещениях, огни глубины за окнами, пузыри и пар в зале, «скрип корпуса».
        static void BuildLife(Transform[] modules, Transform[] windows, Transform room)
        {
            Sector2LifeBuilder.PrepareMaterials();
            foreach (var m in modules) Sector2LifeBuilder.MarineSnow(m, new Vector3(0f, 1.6f, -2f), new Vector3(3f, 3f, 4f), 5f);
            foreach (var w in windows) Sector2LifeBuilder.Biolum(w, new Vector3(8f, 2.5f, -2f));

            Sector2LifeBuilder.MarineSnow(room, new Vector3(0f, 2.5f, -4f), new Vector3(7f, 4.5f, 7f), 12f);
            Sector2LifeBuilder.Bubbles(room, new Vector3(1.3f, 0.6f, -3.0f), 7f);
            Sector2LifeBuilder.Bubbles(room, new Vector3(-1.2f, 0.6f, -5.3f), 5f);
            Sector2LifeBuilder.Steam(room, new Vector3(-3.1f, 0.5f, -2.2f), 5f);
            Sector2LifeBuilder.Steam(room, new Vector3(3.0f, 0.5f, -6.4f), 7f);

            new GameObject("StructuralStrain").AddComponent<StructuralStrain>();
        }

        static void BuildPowerBayLights(Transform room)
        {
            PointLight(room, new Vector3(0, 4.3f, -2f), Teal, 4.5f, 11f);
            PointLight(room, new Vector3(0, 4.3f, -6f), Teal, 4.5f, 11f, dying: true);
            PointLight(room, new Vector3(-2.8f, 3.5f, -4f), Teal, 2.5f, 9f);
            PointLight(room, new Vector3(2.8f, 3.5f, -4f), Teal, 2.5f, 9f);
            PointLight(room, new Vector3(0, 0.35f, -4f), new Color(0.15f, 0.8f, 0.75f), 4f, 8f);   // подсветка воды снизу
            PointLight(room, new Vector3(2.6f, 2.4f, -3.6f), Warm, 3.5f, 6f);                        // у щита управления
            PointLight(room, new Vector3(-2.6f, 2.0f, -5.5f), Warm, 2.2f, 5f);
            foreach (var p in new[] { new Vector3(3.3f, 4.2f, -1f), new Vector3(-3.3f, 4.2f, -1f), new Vector3(3.3f, 4.2f, -7f), new Vector3(-3.3f, 4.2f, -7f) })
                Lamp(room, p);

            // Луч с потолка на турбину.
            var spot = NewLight(room, "TurbineSpot", new Vector3(0, 4.9f, -4f), LightType.Spot, new Color(0.7f, 0.95f, 1f), 12f, 7f);
            spot.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            spot.spotAngle = 70f; spot.innerSpotAngle = 35f;
            spot.gameObject.AddComponent<LightShaft>();
        }

        static void BuildProps(Transform s1, Transform s2, Transform s3, Transform room)
        {
            Spawn("Prop_Locker", s1, new Vector3(1.1f, 0f, -1.2f), 90f);
            Spawn("Prop_Crate_Aquatis", s1, new Vector3(-0.9f, 0f, -3.0f), 20f);
            Spawn("Prop_Crate_Aquatis", s2, new Vector3(-0.9f, 0f, -1.0f), -15f);
            Spawn("Prop_Locker", s3, new Vector3(1.1f, 0f, -2.6f), 90f);
            Spawn("Prop_Crate_Aquatis", room, new Vector3(-2.6f, 0.4f, -1.4f), 35f);
            Spawn("Prop_Crate_Aquatis", room, new Vector3(2.4f, 0.4f, -6.6f), -20f);
        }

        // ------------------------------------------------------------------ игрок и отладка
        static void BuildPlayer()
        {
            var rig = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Player/PlayerRig.prefab");
            var player = (GameObject)PrefabUtility.InstantiatePrefab(rig, SceneManager.GetActiveScene());
            player.transform.SetPositionAndRotation(new Vector3(0f, 0.02f, -1.6f), Quaternion.Euler(0f, 180f, 0f));   // лицом в -Z

            var dbg = new GameObject("Debug_Player");
            dbg.AddComponent<NoiseDebugGizmos>();
            Task4ToolsBuilder.BuildSandbox(dbg.transform);   // тестовый рюкзак (Tab, F8) и F9 «пробить скафандр»
            Task6VisorBuilder.BuildSandbox(dbg.transform);   // визор: F10 удар по стеклу, F11 слив O2, F12 брызги
            Task7AudioBuilder.AddAmbience(dbg.transform);    // эмбиент бездны (FMOD)
        }

        // ------------------------------------------------------------------ помощники
        static Transform Spawn(string name, Vector3 pos, float yaw)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabDir + name + ".prefab"));
            go.transform.SetParent(map, false);
            go.transform.SetLocalPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
            return go.transform;
        }

        static void Spawn(string name, Transform parent, Vector3 localPos, float yaw)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabDir + name + ".prefab"));
            go.transform.SetParent(parent, false);
            go.transform.SetLocalPositionAndRotation(localPos, Quaternion.Euler(0f, yaw, 0f));
        }

        static void Lamp(Transform parent, Vector3 localPos) => Spawn("Prop_EmergencyLight", parent, localPos, 0f);

        static void Cap(Vector3 pos, float yaw)
        {
            var cap = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cap.name = "EndCap";
            cap.transform.SetParent(map, false);
            cap.transform.SetLocalPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
            cap.transform.localScale = new Vector3(3.5f, 3.4f, 0.2f);
            cap.GetComponent<MeshRenderer>().sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/Materials/M_RustySteel.mat");
            GameObjectUtility.SetStaticEditorFlags(cap, StaticEditorFlags.BatchingStatic | StaticEditorFlags.ContributeGI | StaticEditorFlags.OccluderStatic);
        }

        static Light NewLight(Transform parent, string name, Vector3 localPos, LightType type, Color color, float intensity, float range)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var l = go.AddComponent<Light>();
            l.type = type; l.color = color; l.intensity = intensity; l.range = range; l.shadows = LightShadows.None;
            return l;
        }

        static void PointLight(Transform parent, Vector3 localPos, Color color, float intensity, float range, bool dying = false) =>
            Sector2LifeBuilder.Flicker(NewLight(parent, "Light", localPos, LightType.Point, color, intensity, range), dying);

        // Прожектор снаружи окна: светит внутрь коридора (локальное -X) и рисует луч.
        static void AbyssShaft(Transform module, Vector3 localPos)
        {
            var l = NewLight(module, "AbyssSpot", localPos, LightType.Spot, Abyss, 14f, 11f);
            l.transform.localRotation = Quaternion.LookRotation(Vector3.left, Vector3.up);
            l.spotAngle = 55f; l.innerSpotAngle = 25f;
            l.gameObject.AddComponent<LightShaft>();
            Sector2LifeBuilder.Flicker(l, false);   // свет из глубины «дышит»
        }
    }
}
