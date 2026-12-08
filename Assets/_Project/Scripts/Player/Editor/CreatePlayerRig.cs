#if UNITY_EDITOR
using System.IO;
using Hadal.Player;
using Hadal.UI;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Hadal.EditorTools.Dev2
{
    /// <summary>
    /// Tools/Hadal/CreatePlayerRig — собирает Prefabs/Player/PlayerRig.prefab (тело, камера Cinemachine 3, HUD подсказок)
    /// и, если открыта сцена Sandbox_Dev2, ставит его туда вместо TestCamera, добавляя тестовые кнопки и отладку шума.
    /// Повторный запуск пересобирает префаб и заменяет экземпляр в сцене.
    /// </summary>
    public static class CreatePlayerRig
    {
        const string PrefabDir = "Assets/_Project/Prefabs/Player";
        const string PrefabPath = PrefabDir + "/PlayerRig.prefab";
        const string PhysicsDir = "Assets/_Project/Art/Physics";
        const string MatDir = "Assets/_Project/Art/Materials";
        const string SandboxSceneName = "Sandbox_Dev2";

        static readonly Color Teal = new Color(0.02f, 0.10f, 0.12f);
        static Hadal.Tools.SuitPatchTool patchTool;   // создаётся в AddTools, нужен BuildHud

        [MenuItem("Tools/Hadal/CreatePlayerRig")]
        public static void Run()
        {
            EnsureDir(PrefabDir); EnsureDir(PhysicsDir); EnsureDir(MatDir);

            PhysicsMaterial frictionless = MakePhysicsMaterial();
            GameObject root = BuildRig(frictionless);
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
            AssetDatabase.SaveAssets();
            Debug.Log("[Hadal] PlayerRig собран: " + PrefabPath);

            Scene scene = SceneManager.GetActiveScene();
            if (scene.name != SandboxSceneName)
            {
                Debug.LogWarning("[Hadal] Открыта сцена '" + scene.name + "', а не " + SandboxSceneName + ": префаб создан, в сцену не ставлю. Открой песочницу и запусти инструмент ещё раз.");
                return;
            }
            PlaceInSandbox(scene, prefab);
        }

        // ------------------------------------------------------------------ префаб
        static GameObject BuildRig(PhysicsMaterial frictionless)
        {
            var root = new GameObject("PlayerRig");

            // Тело: Rigidbody + капсула, ноги в начале координат.
            var body = Child(root, "Body", Vector3.zero);
            var rb = body.AddComponent<Rigidbody>();
            rb.mass = 90f; rb.useGravity = false; rb.constraints = RigidbodyConstraints.FreezeRotation;
            rb.interpolation = RigidbodyInterpolation.Interpolate; rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            var capsule = body.AddComponent<CapsuleCollider>();
            capsule.height = 1.8f; capsule.radius = 0.35f; capsule.center = new Vector3(0f, 0.9f, 0f); capsule.sharedMaterial = frictionless;

            var pivot = Child(body, "CameraPivot", new Vector3(0f, 1.6f, 0f));
            var target = Child(pivot, "CameraTarget", Vector3.zero);

            var input = body.AddComponent<PlayerInputReader>();
            var breath = body.AddComponent<BreathHoldController>();
            var controller = body.AddComponent<UnderwaterPlayerController>();
            var noise = body.AddComponent<PlayerNoiseEmitter>();
            Assign(breath, "input", input);
            Assign(controller, "input", input); Assign(controller, "viewPivot", pivot.transform); Assign(controller, "breath", breath);
            Assign(noise, "controller", controller); Assign(noise, "breath", breath);

            // Основная камера (Brain) — отдельно от тела, как советует Cinemachine.
            var camGo = Child(root, "MainCamera", new Vector3(0f, 1.6f, 0f));
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 75f; cam.nearClipPlane = 0.05f; cam.farClipPlane = 80f;
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Teal;
            camGo.AddComponent<AudioListener>();
            camGo.AddComponent<UniversalAdditionalCameraData>().renderPostProcessing = true;
            camGo.AddComponent<CinemachineBrain>();
            var raycaster = camGo.AddComponent<PlayerInteractionRaycaster>();
            Assign(raycaster, "viewCamera", cam); Assign(raycaster, "input", input); Assign(raycaster, "playerBody", rb);

            // Виртуальная камера: жёсткая привязка к CameraTarget, поворот берётся у него же.
            var cmGo = Child(root, "CM_FirstPerson", new Vector3(0f, 1.6f, 0f));
            var cm = cmGo.AddComponent<CinemachineCamera>();
            cmGo.AddComponent<CinemachineHardLockToTarget>();
            cmGo.AddComponent<CinemachineRotateWithFollowTarget>();
            cm.Follow = target.transform;
            LensSettings lens = cm.Lens;
            lens.FieldOfView = 75f; lens.NearClipPlane = 0.05f; lens.FarClipPlane = 80f;
            cm.Lens = lens;
            var rig = cmGo.AddComponent<PlayerCameraRig>();
            Assign(rig, "input", input); Assign(rig, "controller", controller); Assign(rig, "breath", breath);
            Assign(rig, "viewPivot", pivot.transform); Assign(rig, "cameraTarget", target.transform);

            AddTools(root, camGo, cam, rb, input);   // после PlayerCameraRig: гарпуну нужна ссылка на неё
            BuildHud(root, raycaster, input);
            return root;
        }

        // Фонарь и гарпун висят на основной камере. Свет — отдельный объект вне камеры, чтобы FlashlightTool мог его «запаздывать».
        static void AddTools(GameObject root, GameObject camGo, Camera cam, Rigidbody body, PlayerInputReader input)
        {
            var light = Child(root, "Flashlight", new Vector3(0f, 1.6f, 0f)).AddComponent<Light>();
            light.type = LightType.Spot; light.range = 14f; light.spotAngle = 52f; light.innerSpotAngle = 20f;
            light.intensity = 0f; light.color = new Color(0.85f, 0.97f, 1f); light.shadows = LightShadows.Soft;

            var flashlight = camGo.AddComponent<Hadal.Tools.FlashlightTool>();
            Assign(flashlight, "beam", light); Assign(flashlight, "followTarget", camGo.transform); Assign(flashlight, "input", input);
            Assign(flashlight, "maxIntensity", 12f);

            var harpoon = camGo.AddComponent<Hadal.Tools.HarpoonTool>();
            Assign(harpoon, "viewCamera", cam); Assign(harpoon, "input", input); Assign(harpoon, "playerBody", body);
            Assign(harpoon, "cameraRig", root.GetComponentInChildren<PlayerCameraRig>(true));

            Task3ToolsBuilder.Add(root, camGo, cam, body, input);   // сонар, резак, флаер + селектор ЛКМ-инструментов
            patchTool = Task4ToolsBuilder.Add(root, camGo, input);  // заплатка скафандра + окно рюкзака
            Task6VisorBuilder.Add(root, camGo, cam);                 // стекло визора + строка O2/глубины
            Task7AudioBuilder.Add(root);                             // дыхание и сердцебиение (FMOD)
            Task8UIBuilder.Add(root);                                // пауза и настройки
        }

        static void BuildHud(GameObject root, PlayerInteractionRaycaster raycaster, PlayerInputReader input)
        {
            var canvasGo = Child(root, "HUD_Canvas", Vector3.zero);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            // Точка-перекрестие: показывает, куда смотрит луч.
            var dotGo = Child(canvasGo, "Crosshair", Vector3.zero);
            var dot = dotGo.AddComponent<Image>();
            dot.color = new Color(0.8f, 1f, 1f, 0.45f); dot.raycastTarget = false;
            var dotRect = dot.rectTransform;
            dotRect.anchorMin = dotRect.anchorMax = dotRect.pivot = new Vector2(0.5f, 0.5f);
            dotRect.sizeDelta = new Vector2(4f, 4f); dotRect.anchoredPosition = Vector2.zero;

            var textGo = Child(canvasGo, "PromptText", Vector3.zero);
            var text = textGo.AddComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = 28; text.alignment = TextAnchor.MiddleCenter; text.raycastTarget = false;
            text.color = new Color(0.75f, 0.95f, 1f, 0.9f); text.text = string.Empty; text.enabled = false;
            var rect = text.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(900f, 60f); rect.anchoredPosition = new Vector2(0f, -70f);

            var hud = canvasGo.AddComponent<InteractionPromptHUD>();
            Assign(hud, "source", raycaster); Assign(hud, "input", input); Assign(hud, "label", text);

            Task4ToolsBuilder.AddHud(canvasGo, patchTool);   // подсказка и прогресс заплатки
        }

        // ------------------------------------------------------------------ песочница
        static void PlaceInSandbox(Scene scene, GameObject prefab)
        {
            foreach (GameObject go in scene.GetRootGameObjects())
            {
                if (go.name == "PlayerRig" || go.name == "Debug_Player" || go.name == "Debug_TestButton") Object.DestroyImmediate(go);
                else if (go.name == "TestCamera") go.SetActive(false);   // старая камера песочницы; не удаляем
            }

            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            instance.transform.position = new Vector3(0f, 0.02f, 1.5f);

            Material mat = MakeButtonMaterial();
            var debugRoot = new GameObject("Debug_Player");
            debugRoot.AddComponent<NoiseDebugGizmos>();
            SandboxToolsBuilder.Build(debugRoot.transform);
            Task3ToolsBuilder.BuildSandbox(debugRoot.transform);
            Task4ToolsBuilder.BuildSandbox(debugRoot.transform);
            Task6VisorBuilder.BuildSandbox(debugRoot.transform);
            Task7AudioBuilder.AddAmbience(debugRoot.transform);
            MakeButton(debugRoot.transform, mat, "Debug_TestButton_Wall", "Wall Button", new Vector3(-1.45f, 1.4f, 3f), new Vector3(0.08f, 0.25f, 0.25f));
            MakeButton(debugRoot.transform, mat, "Debug_TestButton_Crate", "Crate Button", new Vector3(0.7f, 0.5f, 6.57f), new Vector3(0.25f, 0.25f, 0.06f));

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[Hadal] PlayerRig поставлен в " + scene.name + " (TestCamera отключена), сцена сохранена.");
        }

        static void MakeButton(Transform parent, Material mat, string name, string prompt, Vector3 pos, Vector3 scale)
        {
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.name = name; cube.transform.SetParent(parent, true);
            cube.transform.position = pos; cube.transform.localScale = scale;
            cube.GetComponent<MeshRenderer>().sharedMaterial = mat;
            var btn = cube.AddComponent<DebugInteractable>();
            Assign(btn, "prompt", prompt);
        }

        // ------------------------------------------------------------------ ассеты и утилиты
        static PhysicsMaterial MakePhysicsMaterial()
        {
            const string path = PhysicsDir + "/PM_DiverFrictionless.physicMaterial";
            var pm = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(path);
            if (pm == null)
            {
                pm = new PhysicsMaterial("PM_DiverFrictionless");
                AssetDatabase.CreateAsset(pm, path);
            }
            pm.dynamicFriction = 0f; pm.staticFriction = 0f; pm.bounciness = 0f;
            pm.frictionCombine = PhysicsMaterialCombine.Minimum; pm.bounceCombine = PhysicsMaterialCombine.Minimum;
            EditorUtility.SetDirty(pm);
            return pm;
        }

        static Material MakeButtonMaterial()
        {
            const string path = MatDir + "/M_Dev2_DebugButton.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetColor("_BaseColor", new Color(0.08f, 0.45f, 0.4f));
            m.SetFloat("_Smoothness", 0.5f);
            EditorUtility.SetDirty(m);
            return m;
        }

        static GameObject Child(GameObject parent, string name, Vector3 localPos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent.transform, false);
            go.transform.localPosition = localPos;
            return go;
        }

        static void Assign(Object target, string field, Object value)
        {
            var so = new SerializedObject(target);
            SerializedProperty p = so.FindProperty(field);
            if (p == null) { Debug.LogWarning("[Hadal] Нет поля '" + field + "' у " + target.GetType().Name); return; }
            p.objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void Assign(Object target, string field, string value)
        {
            var so = new SerializedObject(target);
            SerializedProperty p = so.FindProperty(field);
            if (p == null) return;
            p.stringValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void Assign(Object target, string field, float value)
        {
            var so = new SerializedObject(target);
            SerializedProperty p = so.FindProperty(field);
            if (p == null) return;
            p.floatValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void EnsureDir(string assetPath)
        {
            if (!Directory.Exists(assetPath)) Directory.CreateDirectory(assetPath);
        }
    }
}
#endif
