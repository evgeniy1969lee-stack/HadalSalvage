#if UNITY_EDITOR
using System.IO;
using Hadal.Player;
using Hadal.Tools;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Hadal.EditorTools.Dev2
{
    /// <summary>
    /// Собирает инструменты Задачи 3 (сонар с рукой и экраном, резак с лучом/искрами/пузырями, флаер с префабом)
    /// на основной камере рига и тестовые объекты песочницы. Вызывается из CreatePlayerRig.
    /// </summary>
    public static class Task3ToolsBuilder
    {
        const string MatDir = "Assets/_Project/Art/Materials";
        const string TexDir = "Assets/_Project/Art/Textures";
        const string PrefabDir = "Assets/_Project/Prefabs/Player";

        public static void Add(GameObject root, GameObject camGo, Camera cam, Rigidbody body, PlayerInputReader input)
        {
            EnsureDir(MatDir); EnsureDir(TexDir); EnsureDir(PrefabDir);
            Texture2D dot = GetSoftDot();

            var selector = camGo.AddComponent<ToolSelector>();
            Set(selector, "input", input);

            BuildSonar(camGo, cam, body);
            BuildCutter(root, camGo, cam, body, dot);
            BuildFlare(camGo, cam, body);
        }

        // ------------------------------------------------------------------ сонар
        static void BuildSonar(GameObject camGo, Camera cam, Rigidbody body)
        {
            Material suit = Lit("M_Dev2_Suit", new Color(0.09f, 0.14f, 0.15f), 0.4f);
            Material bezel = Lit("M_Dev2_SonarBezel", new Color(0.04f, 0.05f, 0.05f), 0.3f);
            var screenMat = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/M_Dev2_SonarScreen.mat");
            if (screenMat == null)
            {
                screenMat = new Material(Shader.Find("Hadal/SonarScreen"));
                AssetDatabase.CreateAsset(screenMat, MatDir + "/M_Dev2_SonarScreen.mat");
            }

            // Поза опущенной руки (за нижним левым краем кадра) и поднятой (экран смотрит в глаза).
            Quaternion lowered = Quaternion.LookRotation(new Vector3(0.05f, -0.1f, 1f), new Vector3(0.4f, 0.9f, 0f));
            // Поднятая: нормаль экрана (+Y руки) смотрит ровно в глаз, предплечье лежит поперёк кадра вправо.
            Vector3 raisedPos = new Vector3(-0.04f, -0.11f, 0.34f);
            Vector3 toEye = -raisedPos.normalized;
            Vector3 along = (Vector3.right - Vector3.Dot(Vector3.right, toEye) * toEye).normalized;
            Quaternion raised = Quaternion.LookRotation(along, toEye);

            var arm = new GameObject("LeftArm").transform;
            arm.SetParent(camGo.transform, false);
            arm.localPosition = new Vector3(-0.34f, -0.46f, 0.34f);
            arm.localRotation = lowered;

            Part(arm, "Forearm", PrimitiveType.Cube, new Vector3(0f, 0f, 0f), new Vector3(0.085f, 0.065f, 0.26f), suit);
            Part(arm, "Hand", PrimitiveType.Cube, new Vector3(0f, -0.005f, 0.17f), new Vector3(0.075f, 0.04f, 0.09f), suit);
            Part(arm, "Bezel", PrimitiveType.Cube, new Vector3(0f, 0.04f, -0.01f), new Vector3(0.135f, 0.014f, 0.135f), bezel);
            Transform screen = Part(arm, "Screen", PrimitiveType.Quad, new Vector3(0f, 0.0475f, -0.01f), new Vector3(0.115f, 0.115f, 1f), screenMat);
            screen.localRotation = Quaternion.Euler(90f, 0f, 0f);   // нормаль квада (−Z) смотрит вдоль +Y руки

            var display = camGo.AddComponent<SonarScreenDisplay>();
            Set(display, "screen", screen.GetComponent<Renderer>());
            Set(display, "reference", camGo.transform);

            var sonar = camGo.AddComponent<WristSonarTool>();
            Set(sonar, "viewCamera", cam); Set(sonar, "playerBody", body); Set(sonar, "arm", arm); Set(sonar, "display", display);
            SetV(sonar, "raisedLocalPosition", raisedPos);
            SetV(sonar, "raisedLocalEuler", raised.eulerAngles);
        }

        // ------------------------------------------------------------------ резак
        static void BuildCutter(GameObject root, GameObject camGo, Camera cam, Rigidbody body, Texture2D dot)
        {
            Material metal = Lit("M_Dev2_CutterBody", new Color(0.32f, 0.3f, 0.26f), 0.5f);
            Material beamMat = Unlit("M_Dev2_CutterBeam", new Color(1f, 0.62f, 0.25f));
            Material spark = Particle("M_Dev2_SparkFx", dot, new Color(1f, 0.8f, 0.4f, 1f), true);
            Material bubble = Particle("M_Dev2_BubbleFx", dot, new Color(0.7f, 0.95f, 1f, 0.5f), false);

            var view = new GameObject("CutterView").transform;
            view.SetParent(camGo.transform, false);
            view.localPosition = new Vector3(0.2f, -0.19f, 0.42f);
            view.localRotation = Quaternion.Euler(2f, -3f, 0f);
            Part(view, "Body", PrimitiveType.Cube, Vector3.zero, new Vector3(0.06f, 0.07f, 0.26f), metal);
            Part(view, "Tank", PrimitiveType.Cylinder, new Vector3(0f, 0.06f, -0.05f), new Vector3(0.05f, 0.05f, 0.05f), metal).localRotation = Quaternion.Euler(0f, 0f, 90f);
            Part(view, "Nozzle", PrimitiveType.Cylinder, new Vector3(0f, 0f, 0.16f), new Vector3(0.025f, 0.05f, 0.025f), metal).localRotation = Quaternion.Euler(90f, 0f, 0f);
            var muzzle = new GameObject("Muzzle").transform;
            muzzle.SetParent(view, false);
            muzzle.localPosition = new Vector3(0f, 0f, 0.22f);

            var beamGo = new GameObject("CutterBeam");
            beamGo.transform.SetParent(root.transform, false);
            var line = beamGo.AddComponent<LineRenderer>();
            line.positionCount = 2; line.useWorldSpace = true; line.widthMultiplier = 0.022f;
            line.sharedMaterial = beamMat; line.shadowCastingMode = ShadowCastingMode.Off; line.receiveShadows = false;
            line.startColor = new Color(1f, 0.9f, 0.7f); line.endColor = new Color(1f, 0.55f, 0.2f);
            line.enabled = false;

            var lightGo = new GameObject("CutterHitLight");
            lightGo.transform.SetParent(root.transform, false);
            var hit = lightGo.AddComponent<Light>();
            hit.type = LightType.Point; hit.range = 3.5f; hit.color = new Color(1f, 0.55f, 0.2f); hit.intensity = 0f; hit.shadows = LightShadows.None;

            ParticleSystem sparks = MakeSparks(root.transform, spark);
            ParticleSystem bubbles = MakeBubbles(root.transform, bubble);

            var cutter = camGo.AddComponent<PlasmaCutterTool>();
            Set(cutter, "viewCamera", cam); Set(cutter, "playerBody", body); Set(cutter, "muzzle", muzzle);
            Set(cutter, "viewModel", view.gameObject); Set(cutter, "beam", line); Set(cutter, "hitLight", hit);
            Set(cutter, "sparks", sparks); Set(cutter, "bubbles", bubbles);
            view.gameObject.SetActive(false);   // стартовый инструмент — гарпун
        }

        static ParticleSystem MakeSparks(Transform parent, Material mat)
        {
            var go = new GameObject("CutterSparks");
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false; main.loop = true; main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.7f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2.5f, 5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.05f);
            main.gravityModifier = 0.15f; main.maxParticles = 150;
            var emission = ps.emission; emission.rateOverTime = 140f;
            var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Cone; shape.angle = 38f; shape.radius = 0.01f;
            var col = ps.colorOverLifetime; col.enabled = true;
            col.color = new ParticleSystem.MinMaxGradient(Fade(new Color(1f, 0.92f, 0.65f), new Color(1f, 0.35f, 0.08f)));
            var size = ps.sizeOverLifetime; size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.2f));
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch; r.lengthScale = 2.5f; r.velocityScale = 0.06f;
            r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            return ps;
        }

        static ParticleSystem MakeBubbles(Transform parent, Material mat)
        {
            var go = new GameObject("CutterBubbles");
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false; main.loop = true; main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2.4f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.3f, 0.9f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.02f, 0.06f);
            main.gravityModifier = -0.12f; main.maxParticles = 80;
            var emission = ps.emission; emission.rateOverTime = 20f;
            var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Cone; shape.angle = 55f; shape.radius = 0.06f;
            var noise = ps.noise; noise.enabled = true; noise.strength = 0.25f; noise.frequency = 0.8f;
            var col = ps.colorOverLifetime; col.enabled = true;
            col.color = new ParticleSystem.MinMaxGradient(Fade(Color.white, Color.white));
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            return ps;
        }

        static Gradient Fade(Color from, Color to)
        {
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(from, 0f), new GradientColorKey(to, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.1f), new GradientAlphaKey(0f, 1f) });
            return g;
        }

        // ------------------------------------------------------------------ флаер
        static void BuildFlare(GameObject camGo, Camera cam, Rigidbody body)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/M_Dev2_Flare.mat");
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat, MatDir + "/M_Dev2_Flare.mat");
            }
            mat.SetColor("_BaseColor", new Color(0.6f, 0.05f, 0.03f));
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", new Color(1f, 0.1f, 0.05f) * 3f);
            EditorUtility.SetDirty(mat);

            var go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            go.name = "Flare";
            go.transform.localScale = new Vector3(0.05f, 0.09f, 0.05f);
            go.GetComponent<Renderer>().sharedMaterial = mat;
            go.AddComponent<Rigidbody>().mass = 0.15f;
            var lightGo = new GameObject("FlareLight");
            lightGo.transform.SetParent(go.transform, false);
            var l = lightGo.AddComponent<Light>();
            l.type = LightType.Point; l.range = 14f; l.intensity = 6f; l.color = new Color(1f, 0.1f, 0.05f); l.shadows = LightShadows.None;
            var flare = go.AddComponent<FlareProjectile>();
            Set(flare, "glow", l); Set(flare, "body", go.GetComponent<Renderer>());

            var prefab = PrefabUtility.SaveAsPrefabAsset(go, PrefabDir + "/Flare.prefab");
            Object.DestroyImmediate(go);

            var tool = camGo.AddComponent<FlareTool>();
            Set(tool, "viewCamera", cam); Set(tool, "playerBody", body); Set(tool, "flarePrefab", prefab.GetComponent<FlareProjectile>());
        }

        // ------------------------------------------------------------------ песочница
        /// <summary>Заваренная дверь поперёк коридора (z=9) и три цели сонара: у игрока, справа у шкафчика и за дверью.</summary>
        public static void BuildSandbox(Transform parent)
        {
            Material weld = Lit("M_Dev2_WeldedDoor", new Color(0.55f, 0.55f, 0.6f), 0.35f);
            Material targetMat = Lit("M_Dev2_Target", new Color(0.6f, 0.15f, 0.12f), 0.35f);

            var door = GameObject.CreatePrimitive(PrimitiveType.Cube);
            door.name = "Debug_WeldedDoor";
            door.transform.SetParent(parent, false);
            door.transform.position = new Vector3(0f, 1.6f, 9f);
            door.transform.localScale = new Vector3(2.7f, 3.2f, 0.12f);
            door.GetComponent<Renderer>().sharedMaterial = weld;
            door.AddComponent<DebugWeldedDoor>();

            var targets = new Transform[3];
            Vector3[] spots = { new Vector3(-0.9f, 1.3f, 4.6f), new Vector3(0.6f, 2.9f, 6.5f), new Vector3(0.4f, 1.3f, 11f) };
            for (int i = 0; i < spots.Length; i++)
            {
                var s = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                s.name = "Debug_SonarTarget_" + (char)('A' + i);
                s.transform.SetParent(parent, false);
                s.transform.position = spots[i];
                s.transform.localScale = Vector3.one * 0.3f;
                s.GetComponent<Renderer>().sharedMaterial = targetMat;
                Object.DestroyImmediate(s.GetComponent<Collider>());
                targets[i] = s.transform;
            }

            var provider = new GameObject("Debug_SonarProvider").AddComponent<DebugSonarProvider>();
            provider.transform.SetParent(parent, false);
            var so = new SerializedObject(provider);
            SerializedProperty arr = so.FindProperty("targets");
            arr.arraySize = targets.Length;
            for (int i = 0; i < targets.Length; i++) arr.GetArrayElementAtIndex(i).objectReferenceValue = targets[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ------------------------------------------------------------------ помощники
        internal static Transform Part(Transform parent, string name, PrimitiveType type, Vector3 pos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());   // вьюмодели без коллайдеров: не толкают игрока
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos; go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go.transform;
        }

        internal static Material Lit(string name, Color color, float smoothness)
        {
            string path = MatDir + "/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.SetColor("_BaseColor", color); m.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material Unlit(string name, Color color)
        {
            string path = MatDir + "/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Unlit")); AssetDatabase.CreateAsset(m, path); }
            m.SetColor("_BaseColor", color);
            EditorUtility.SetDirty(m);
            return m;
        }

        // Прозрачный материал URP Particles/Unlit: аддитивный для искр, обычная альфа для пузырей.
        internal static Material Particle(string name, Texture2D tex, Color color, bool additive)
        {
            string path = MatDir + "/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")); AssetDatabase.CreateAsset(m, path); }
            m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", additive ? 2f : 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One); m.SetFloat("_DstBlendAlpha", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            m.SetFloat("_ZWrite", 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
            m.SetTexture("_BaseMap", tex); m.SetColor("_BaseColor", color);
            EditorUtility.SetDirty(m);
            return m;
        }

        internal static Texture2D GetSoftDot()
        {
            string path = TexDir + "/T_Dev2_SoftDot.png";
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (existing != null) return existing;

            const int n = 32;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(n / 2f, n / 2f)) / (n / 2f);
                    float a = Mathf.Clamp01(1f - d); a *= a * (3f - 2f * a);
                    t.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            File.WriteAllBytes(path, t.EncodeToPNG());
            Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(path);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.alphaIsTransparency = true; imp.mipmapEnabled = false; imp.wrapMode = TextureWrapMode.Clamp;
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        internal static void Set(Object target, string field, Object value)
        {
            var so = new SerializedObject(target);
            SerializedProperty p = so.FindProperty(field);
            if (p == null) { Debug.LogWarning("[Hadal] Нет поля '" + field + "' у " + target.GetType().Name); return; }
            p.objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void SetV(Object target, string field, Vector3 value)
        {
            var so = new SerializedObject(target);
            SerializedProperty p = so.FindProperty(field);
            if (p == null) { Debug.LogWarning("[Hadal] Нет поля '" + field + "' у " + target.GetType().Name); return; }
            p.vector3Value = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void EnsureDir(string assetPath)
        {
            if (!Directory.Exists(assetPath)) Directory.CreateDirectory(assetPath);
        }
    }
}
#endif
