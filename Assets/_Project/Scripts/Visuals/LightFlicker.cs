using UnityEngine;

namespace Hadal.Visuals
{
    /// <summary>
    /// Неровное питание: плавное «дыхание» яркости, шумовое подрагивание и редкие провалы до почти полной темноты.
    /// Базовая яркость берётся из Light при старте. Откликается на <see cref="StructuralStrain"/>.
    /// Для умирающей лампы подними dropoutPerSecond.
    /// </summary>
    [RequireComponent(typeof(Light))]
    public class LightFlicker : MonoBehaviour
    {
        [SerializeField, Range(0f, 1f), Tooltip("Глубина шумового подрагивания.")] float instability = 0.25f;
        [SerializeField] float noiseSpeed = 5f;
        [SerializeField, Range(0f, 1f)] float breathDepth = 0.08f;
        [SerializeField] float breathSpeed = 0.12f;
        [SerializeField, Min(0f), Tooltip("Среднее число провалов в секунду.")] float dropoutPerSecond = 0.03f;
        [SerializeField] Vector2 dropoutDuration = new Vector2(0.05f, 0.4f);
        [SerializeField, Range(0f, 1f), Tooltip("Остаток яркости во время провала.")] float dropoutFloor = 0.04f;

        Light lamp;
        float baseIntensity, seed, dropUntil;

        public void Configure(float instabilityValue, float dropoutRate)
        {
            instability = instabilityValue;
            dropoutPerSecond = dropoutRate;
        }

        void Awake()
        {
            lamp = GetComponent<Light>();
            baseIntensity = lamp.intensity;
            seed = Random.value * 100f;
        }

        void OnEnable() => StructuralStrain.OnStrain += OnStrain;

        void OnDisable()
        {
            StructuralStrain.OnStrain -= OnStrain;
            if (lamp != null) lamp.intensity = baseIntensity;
        }

        void OnStrain(float seconds) => dropUntil = Time.time + seconds * Random.Range(0.5f, 1f);

        void Update()
        {
            float t = Time.time;
            float noise = Mathf.PerlinNoise(seed, t * noiseSpeed);
            float k = 1f - instability * (1f - noise) * (1f - noise) * 2f;
            k *= 1f + breathDepth * Mathf.Sin(t * breathSpeed * Mathf.PI * 2f + seed);

            if (t >= dropUntil && Random.value < dropoutPerSecond * Time.deltaTime)
                dropUntil = t + Random.Range(dropoutDuration.x, dropoutDuration.y);
            if (t < dropUntil) k *= dropoutFloor;

            lamp.intensity = baseIntensity * Mathf.Max(0f, k);
        }
    }
}
