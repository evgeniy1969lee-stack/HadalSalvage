using UnityEngine;

namespace Hadal.Visuals
{
    /// <summary>Мигающая красная аварийная лампа: пульс + редкие рывки. Управляет Light и эмиссией рендерера.</summary>
    [DisallowMultipleComponent]
    public class EmergencyLampFlicker : MonoBehaviour
    {
        static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        [SerializeField] Light lampLight;
        [SerializeField] Renderer lampRenderer;
        [SerializeField] Color color = new Color(1f, 0.12f, 0.05f);
        [SerializeField] float maxIntensity = 6f;
        [SerializeField] float emissionBoost = 6f;
        [SerializeField, Min(0.1f)] float pulsesPerSecond = 1.2f;
        [SerializeField, Range(0f, 1f)] float glitchChance = 0.015f;

        MaterialPropertyBlock block;
        float glitchUntil;

        void Reset()
        {
            lampLight = GetComponentInChildren<Light>();
            lampRenderer = GetComponentInChildren<Renderer>();
        }

        void Awake() => block = new MaterialPropertyBlock();

        void Update()
        {
            if (Time.time > glitchUntil && Random.value < glitchChance)
                glitchUntil = Time.time + Random.Range(0.05f, 0.25f);

            float pulse = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Time.time * pulsesPerSecond * Mathf.PI * 2f)), 2f);
            float k = Time.time < glitchUntil ? 0f : pulse;

            if (lampLight != null)
            {
                lampLight.color = color;
                lampLight.intensity = k * maxIntensity;
            }
            if (lampRenderer != null)
            {
                lampRenderer.GetPropertyBlock(block);
                block.SetColor(EmissionColorId, color * (k * emissionBoost));
                lampRenderer.SetPropertyBlock(block);
            }
        }
    }
}
