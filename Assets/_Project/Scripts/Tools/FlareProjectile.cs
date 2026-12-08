using System.Collections.Generic;
using UnityEngine;

namespace Hadal.Tools
{
    /// <summary>
    /// Горящая шашка: тело с физикой «падения в воде» (медленно тонет с вязким сопротивлением), красный точечный свет,
    /// горит <c>burnTime</c> секунд, в последние <c>fadeTime</c> плавно гаснет и исчезает.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class FlareProjectile : MonoBehaviour
    {
        static readonly List<FlareProjectile> Active = new List<FlareProjectile>();
        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        [SerializeField] Light glow;
        [SerializeField] Renderer body;
        [SerializeField] float burnTime = 25f;
        [SerializeField] float fadeTime = 3f;
        [SerializeField] float peakIntensity = 6f;
        [SerializeField] Color flareColor = new Color(1f, 0.1f, 0.05f);
        [Header("Вода")]
        [SerializeField, Tooltip("Ускорение погружения, м/с². Установившаяся скорость = ускорение / сопротивление.")] float sinkAcceleration = 2.6f;
        [SerializeField] float linearDrag = 2.2f;
        [SerializeField] float angularDrag = 3f;

        Rigidbody rb;
        MaterialPropertyBlock block;
        float age, seed;

        public static int ActiveCount => Active.Count;
        public float Remaining01 => Mathf.Clamp01(1f - age / burnTime);

        /// <summary>Гасит самые старые шашки, чтобы число светящихся не превышало лимит (бюджет света).</summary>
        public static void EnforceLimit(int max)
        {
            while (Active.Count >= max && Active.Count > 0)
            {
                FlareProjectile oldest = Active[0];
                Active.RemoveAt(0);
                if (oldest != null) Destroy(oldest.gameObject);
            }
        }

        public void Launch(Vector3 velocity, Vector3 angularVelocity)
        {
            rb.linearVelocity = velocity;
            rb.angularVelocity = angularVelocity;
        }

        void Awake()
        {
            rb = GetComponent<Rigidbody>();
            rb.useGravity = false;   // «вода»: тонем собственной силой, не обычной гравитацией
            rb.linearDamping = linearDrag;
            rb.angularDamping = angularDrag;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            if (glow == null) glow = GetComponentInChildren<Light>();
            if (body == null) body = GetComponentInChildren<Renderer>();
            block = new MaterialPropertyBlock();
            seed = Random.value * 100f;
            if (glow != null) { glow.color = flareColor; glow.shadows = LightShadows.None; }
        }

        void OnEnable() => Active.Add(this);
        void OnDisable() => Active.Remove(this);

        void FixedUpdate() => rb.AddForce(Vector3.down * sinkAcceleration, ForceMode.Acceleration);

        void Update()
        {
            age += Time.deltaTime;
            if (age >= burnTime) { Destroy(gameObject); return; }

            float remaining = burnTime - age;
            float k = remaining < fadeTime ? remaining / fadeTime : 1f;
            float flicker = 0.88f + 0.12f * Mathf.PerlinNoise(seed, Time.time * 14f);
            float level = k * flicker;
            if (glow != null) glow.intensity = peakIntensity * level;
            if (body != null)
            {
                body.GetPropertyBlock(block);
                block.SetColor(EmissionId, flareColor * (3f * level));
                body.SetPropertyBlock(block);
            }
        }

        /// <summary>Запасная шашка из примитивов, если префаб не назначен.</summary>
        public static FlareProjectile CreateDefault()
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            go.name = "Flare (runtime)";
            go.transform.localScale = new Vector3(0.05f, 0.09f, 0.05f);
            go.AddComponent<Rigidbody>().mass = 0.15f;
            var lightGo = new GameObject("FlareLight");
            lightGo.transform.SetParent(go.transform, false);
            var l = lightGo.AddComponent<Light>();
            l.type = LightType.Point; l.range = 14f;
            var flare = go.AddComponent<FlareProjectile>();
            flare.glow = l;
            return flare;
        }
    }
}
