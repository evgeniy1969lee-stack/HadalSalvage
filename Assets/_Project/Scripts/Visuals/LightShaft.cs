using UnityEngine;
using UnityEngine.Rendering;

namespace Hadal.Visuals
{
    /// <summary>
    /// Объёмный луч для Spot Light: строит конус по углу и дальности света и красит его цветом лампы.
    /// Яркость следует за <see cref="Light.intensity"/>, поэтому мигание/выключение света мигает и лучом.
    /// Материал — Hadal/LightShaft (аддитивный, без записи глубины).
    /// </summary>
    [RequireComponent(typeof(Light))]
    public class LightShaft : MonoBehaviour
    {
        static readonly int ColorId = Shader.PropertyToID("_Color");
        static readonly int IntensityId = Shader.PropertyToID("_Intensity");
        static readonly int NearFadeId = Shader.PropertyToID("_NearFade");

        [SerializeField] Material shaftMaterial;
        [SerializeField, Tooltip("Интенсивность света, при которой луч достигает полной силы.")] float referenceIntensity = 6f;
        [SerializeField, Range(0f, 1f)] float strength = 0.3f;
        [SerializeField, Range(0.2f, 1f)] float lengthScale = 0.85f;
        [SerializeField, Range(0.4f, 1f)] float angleScale = 0.9f;
        [SerializeField, Tooltip("Расстояние до камеры, на котором луч становится полностью видимым (иначе заливает экран).")] float nearFade = 1.5f;
        [SerializeField, Range(8, 40)] int segments = 20;

        Light source;
        Mesh mesh;
        Material material;
        MeshRenderer shaftRenderer;
        float builtAngle = -1f, builtLength = -1f;

        public float Strength { get => strength; set => strength = value; }

        /// <summary>Общий множитель всех лучей из настройки «Качество тумана» (0 — лучи не рисуются вовсе).</summary>
        public static float QualityScale = 1f;

        void Awake()
        {
            source = GetComponent<Light>();
            Shader shader = shaftMaterial != null ? shaftMaterial.shader : Shader.Find("Hadal/LightShaft");
            if (shader == null) { enabled = false; return; }

            material = shaftMaterial != null ? new Material(shaftMaterial) : new Material(shader);
            material.name = "LightShaft (instance)";
            material.SetFloat(NearFadeId, nearFade);

            var go = new GameObject("Shaft");
            go.transform.SetParent(transform, false);
            go.hideFlags = HideFlags.DontSave;
            go.AddComponent<MeshFilter>().sharedMesh = mesh = new Mesh { name = "LightShaftCone", hideFlags = HideFlags.DontSave };
            shaftRenderer = go.AddComponent<MeshRenderer>();
            shaftRenderer.sharedMaterial = material;
            shaftRenderer.shadowCastingMode = ShadowCastingMode.Off;
            shaftRenderer.receiveShadows = false;
            shaftRenderer.lightProbeUsage = LightProbeUsage.Off;
            shaftRenderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        void OnDestroy()
        {
            if (mesh != null) Destroy(mesh);
            if (material != null) Destroy(material);
        }

        void LateUpdate()
        {
            float k = source.enabled && source.type == LightType.Spot ? Mathf.Clamp01(source.intensity / referenceIntensity) * strength * QualityScale : 0f;
            shaftRenderer.enabled = k > 0.003f;
            if (!shaftRenderer.enabled) return;

            float length = source.range * lengthScale;
            float angle = source.spotAngle * angleScale;
            if (!Mathf.Approximately(angle, builtAngle) || !Mathf.Approximately(length, builtLength)) BuildCone(angle, length);

            material.SetColor(ColorId, source.color);
            material.SetFloat(IntensityId, k);
        }

        // Вершина конуса в нуле, ось +Z. UV.y: 0 у вершины, 1 у основания. Нормали наружу — для fresnel в шейдере.
        void BuildCone(float fullAngle, float length)
        {
            builtAngle = fullAngle; builtLength = length;
            float half = fullAngle * 0.5f * Mathf.Deg2Rad;
            float radius = Mathf.Tan(half) * length;
            float cosA = Mathf.Cos(half), sinA = Mathf.Sin(half);

            int n = segments;
            var verts = new Vector3[n * 2 + 1];
            var norms = new Vector3[verts.Length];
            var uvs = new Vector2[verts.Length];
            var tris = new int[n * 3];

            for (int i = 0; i <= n; i++)
            {
                float a = i / (float)n * Mathf.PI * 2f;
                float cx = Mathf.Cos(a), cy = Mathf.Sin(a);
                var normal = new Vector3(cx * cosA, cy * cosA, -sinA);
                verts[n + i] = new Vector3(cx * radius, cy * radius, length);
                norms[n + i] = normal;
                uvs[n + i] = new Vector2(i / (float)n, 1f);
                if (i < n)
                {
                    float am = (i + 0.5f) / n * Mathf.PI * 2f;
                    verts[i] = Vector3.zero;
                    norms[i] = new Vector3(Mathf.Cos(am) * cosA, Mathf.Sin(am) * cosA, -sinA);
                    uvs[i] = new Vector2((i + 0.5f) / n, 0f);
                    tris[i * 3] = i; tris[i * 3 + 1] = n + i + 1; tris[i * 3 + 2] = n + i;
                }
            }
            mesh.Clear();
            mesh.vertices = verts; mesh.normals = norms; mesh.uv = uvs; mesh.triangles = tris;
            mesh.bounds = new Bounds(new Vector3(0f, 0f, length * 0.5f), new Vector3(radius * 2f, radius * 2f, length));
        }
    }
}
