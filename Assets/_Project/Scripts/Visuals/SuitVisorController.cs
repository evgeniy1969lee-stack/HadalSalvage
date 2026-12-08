using System;
using HadalSalvage.Core;
using Hadal.Player;
using Hadal.UI;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Random = UnityEngine.Random;

namespace Hadal.Visuals
{
    /// <summary>
    /// Визор шлема (Задача 6). Слушает <see cref="PlayerVitalsEvents"/> напарника и ведёт материал стекла
    /// (Hadal/VisorGlass или Shader Graph с теми же Reference-именами) и диегетическую строку O2/глубины:
    ///  _WaterDrops:   капли изнутри стекла от течи скафандра, плюс <see cref="AddSplash"/> для брызг при всплытии;
    ///  _FogIntensity: запотевание от краёв к центру при O2 ниже 25% или панике от долгой задержки дыхания (и выдохе после неё);
    ///  _CrackMask:    0..3 удара; новая трещина «бежит» от точки удара, заплатка втягивает трещины обратно.
    /// Стекло — меш-чаша на камере, рисуется последним в прозрачной очереди и берёт сцену из _CameraOpaqueTexture.
    /// </summary>
    [DisallowMultipleComponent]
    public class SuitVisorController : MonoBehaviour
    {
        static readonly int WaterDropsId = Shader.PropertyToID("_WaterDrops");
        static readonly int FogIntensityId = Shader.PropertyToID("_FogIntensity");
        static readonly int CrackMaskId = Shader.PropertyToID("_CrackMask");
        static readonly int CrackFlashId = Shader.PropertyToID("_CrackFlash");
        static readonly int CrackTransformId = Shader.PropertyToID("_CrackTransform");

        const int GlassQueue = (int)RenderQueue.Transparent + 50;   // после воды и частиц, до строки визора (3100)
        const float MaxHits = 3f;

        [Header("Ссылки")]
        [SerializeField] Camera viewCamera;
        [SerializeField, Tooltip("Пустой MeshFilter получит процедурную чашу стекла. Можно подставить модель шлема.")] MeshFilter glassMesh;
        [SerializeField] Renderer glassRenderer;
        [SerializeField] VisorReadout readout;
        [SerializeField, Tooltip("Источник задержки дыхания, пока PlayerVitals напарника не отвечает событиями.")] BreathHoldController breath;
        [SerializeField, Tooltip("Необязательно: толчок камеры при новом ударе по стеклу.")] PlayerCameraRig cameraRig;

        [Header("Глубина")]
        [SerializeField, Tooltip("Глубина (м) в точке мира y = 0. Генератор уровня задаёт через WorldZeroDepth.")] float worldZeroDepth = 400f;

        [Header("Капли")]
        [SerializeField, Range(0f, 1f), Tooltip("Капель при самой малой течи.")] float leakDropsMin = 0.35f;
        [SerializeField] float dropsRiseTime = 1f;
        [SerializeField] float dropsDryTime = 8f;

        [Header("Запотевание")]
        [SerializeField, Range(0f, 1f)] float lowOxygen = 0.25f;
        [SerializeField, Tooltip("Секунд задержки дыхания до начала паники.")] float panicDelay = 3f;
        [SerializeField] float panicRampTime = 7f;
        [SerializeField, Range(0f, 1f), Tooltip("Туман от паники во время задержки.")] float holdPanicFog = 0.6f;
        [SerializeField, Range(0f, 1f), Tooltip("Туман от судорожного выдоха после задержки (× паника).")] float exhaleBurst = 0.9f;
        [SerializeField] float fogRiseTime = 1.2f;
        [SerializeField] float fogClearTime = 4f;
        [SerializeField] float calmBreathPeriod = 4.5f;
        [SerializeField] float panicBreathPeriod = 2.6f;

        [Header("Трещины")]
        [SerializeField, Tooltip("Сколько секунд трещина бежит от точки удара.")] float crackGrowTime = 0.4f;
        [SerializeField] float crackHealTime = 0.35f;
        [SerializeField] float hitKick = 2f;

        Material glass;
        Mesh builtMesh;
        float oxygen = 1f, leak, splash;
        int hits;
        bool vitalsHolding, wasHolding, dead;
        float holdTime, panic, burst, breathPhase;
        float drops, fog, crackLevel, crackFlash;

        public float WorldZeroDepth { get => worldZeroDepth; set => worldZeroDepth = value; }
        public float WaterDrops => drops;
        public float Fog => fog;
        public float CrackLevel => crackLevel;
        public int CrackHits => hits;
        /// <summary>Новый удар по стеклу (1..3): для звука треска (Задача 7).</summary>
        public event Action<int> CrackHit;

        void Awake()
        {
            if (viewCamera == null) viewCamera = GetComponentInParent<Camera>();
            // Стеклу нужна _CameraOpaqueTexture даже на ассете без неё (Mobile_RPAsset / Steam Deck): включаем только этой камере.
            if (viewCamera != null) viewCamera.GetUniversalAdditionalCameraData().requiresColorOption = CameraOverrideOption.On;

            if (glassMesh != null && glassMesh.sharedMesh == null)
                glassMesh.sharedMesh = builtMesh = VisorGlassMesh.Build(viewCamera != null ? viewCamera.nearClipPlane : 0.05f);
            if (glassRenderer != null)
            {
                glass = glassRenderer.material;          // свой экземпляр: SRP Batcher остаётся совместим (без MaterialPropertyBlock)
                glass.renderQueue = GlassQueue;
                glass.SetVector(CrackTransformId, new Vector4(1f, 1f, 0f, 0f));
            }
            Push();
        }

        void OnEnable()
        {
            PlayerVitalsEvents.OnOxygenChanged += OnOxygen;
            PlayerVitalsEvents.OnSuitLeakChanged += OnLeak;
            PlayerVitalsEvents.OnVisorDamageChanged += OnVisorDamage;
            PlayerVitalsEvents.OnBreathHoldState += OnBreathHold;
            PlayerVitalsEvents.OnPlayerDied += OnDied;
        }

        void OnDisable()
        {
            PlayerVitalsEvents.OnOxygenChanged -= OnOxygen;
            PlayerVitalsEvents.OnSuitLeakChanged -= OnLeak;
            PlayerVitalsEvents.OnVisorDamageChanged -= OnVisorDamage;
            PlayerVitalsEvents.OnBreathHoldState -= OnBreathHold;
            PlayerVitalsEvents.OnPlayerDied -= OnDied;
        }

        void OnDestroy()
        {
            if (glass != null) Destroy(glass);
            if (builtMesh != null) Destroy(builtMesh);
        }

        void OnOxygen(float value) => oxygen = Mathf.Clamp01(value);
        void OnLeak(bool hasLeak) => leak = hasLeak ? 1f : 0f;
        void OnBreathHold(bool value, float vitalsPanic) => vitalsHolding = value;
        void OnDied() => dead = true;

        // Повреждение визора 0..3 стадий (нормализуется через MaxHits = 3).
        void OnVisorDamage(int stage)
        {
            float normalized = Mathf.Clamp01(stage / MaxHits);
            int newHits = Mathf.Clamp(Mathf.RoundToInt(normalized * MaxHits), 0, (int)MaxHits);
            if (newHits > hits)
            {
                if (hits == 0 && crackLevel < 0.01f && glass != null) glass.SetVector(CrackTransformId, RandomCrackLayout());
                crackFlash = 1f;
                if (cameraRig != null) cameraRig.AddKick(hitKick, Random.Range(-0.5f, 0.5f) * hitKick, -1.5f);
                CrackHit?.Invoke(newHits);
            }
            hits = newHits;
        }

        /// <summary>Брызги на стекло снаружи (всплытие в воздушном кармане, лунный бассейн подлодки), 0..1.</summary>
        public void AddSplash(float amount) => splash = Mathf.Max(splash, Mathf.Clamp01(amount));

        /// <summary>Чистый визор после возрождения или новой вылазки.</summary>
        public void ResetVisor()
        {
            dead = vitalsHolding = wasHolding = false;
            oxygen = 1f; leak = splash = 0f; hits = 0;
            holdTime = panic = burst = drops = fog = crackLevel = crackFlash = 0f;
            Push();
        }

        void Update()
        {
            float dt = Time.deltaTime;
            bool holding = !dead && (vitalsHolding || (breath != null && breath.IsHolding));
            UpdateFog(holding, dt);
            UpdateDrops(dt);
            UpdateCracks(dt);
            Push();
            if (readout != null && viewCamera != null)
                readout.Show(oxygen, worldZeroDepth - viewCamera.transform.position.y, hits / MaxHits, dead);
        }

        void UpdateFog(bool holding, float dt)
        {
            // Паника копится при долгой задержке; на выдохе после неё стекло резко запотевает.
            if (holding) holdTime += dt;
            else if (wasHolding)
            {
                burst = Mathf.Max(burst, exhaleBurst * Mathf.Max(panic, holdTime > 2f ? 0.3f : 0f));
                holdTime = 0f;
            }
            wasHolding = holding;
            panic = holding ? Mathf.Clamp01((holdTime - panicDelay) / panicRampTime) : Mathf.MoveTowards(panic, 0f, dt / panicRampTime);
            burst = Mathf.MoveTowards(burst, 0f, dt / fogClearTime);

            // Выдохи: чем меньше O2, тем чаще. Во время задержки не дышим.
            float period = Mathf.Lerp(panicBreathPeriod, calmBreathPeriod, oxygen);
            breathPhase = Mathf.Repeat(breathPhase + dt / period, 1f);
            float exhale = holding ? 0f : Mathf.Pow(Mathf.Max(0f, Mathf.Sin(breathPhase * Mathf.PI * 2f)), 2f);

            float lowO2 = dead ? 1f : Mathf.Clamp01((lowOxygen - oxygen) / Mathf.Max(lowOxygen, 0.01f));
            float target = Mathf.Max(lowO2, Mathf.Max(panic * holdPanicFog, burst)) * (0.82f + 0.18f * exhale);
            float rate = target > fog ? 1f / fogRiseTime : 1f / fogClearTime;
            fog = Mathf.MoveTowards(fog, Mathf.Clamp01(target), rate * dt);
        }

        void UpdateDrops(float dt)
        {
            splash = Mathf.MoveTowards(splash, 0f, dt / dropsDryTime);
            float target = Mathf.Max(leak > 0.001f ? Mathf.Lerp(leakDropsMin, 1f, leak) : 0f, splash);
            float rate = target > drops ? 1f / dropsRiseTime : 1f / dropsDryTime;
            drops = Mathf.MoveTowards(drops, target, rate * dt);
        }

        void UpdateCracks(float dt)
        {
            float rate = hits > crackLevel ? 1f / crackGrowTime : 1f / crackHealTime;
            crackLevel = Mathf.MoveTowards(crackLevel, hits, rate * dt);
            crackFlash = Mathf.MoveTowards(crackFlash, 0f, dt * 2.5f);
        }

        void Push()
        {
            if (glass == null) return;
            glass.SetFloat(WaterDropsId, drops);
            glass.SetFloat(FogIntensityId, fog);
            glass.SetFloat(CrackMaskId, crackLevel);
            glass.SetFloat(CrackFlashId, crackFlash * crackFlash);
        }

        // Отражения и лёгкий сдвиг рисунка: каждая новая серия ударов выглядит по-своему.
        static Vector4 RandomCrackLayout() => new Vector4(
            Random.value < 0.5f ? -1f : 1f, Random.value < 0.35f ? -1f : 1f,
            Random.Range(-0.04f, 0.04f), Random.Range(-0.04f, 0.04f));
    }
}
