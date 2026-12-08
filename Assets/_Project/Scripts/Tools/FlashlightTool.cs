using System;
using HadalSalvage.Core;
using Hadal.Player;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Hadal.Tools
{
    /// <summary>
    /// Нагрудный фонарь. T или F — вкл/выкл. Яркость плавно нарастает и гаснет, батарея тратится равномерно,
    /// ниже 15% свет нервно «дёргается» (чем меньше заряд, тем чаще и глубже провалы). При входе в шкафчик
    /// гаснет принудительно и не включается, пока игрок внутри. Враги читают <see cref="IPlayerLightState"/>.
    /// </summary>
    public class FlashlightTool : MonoBehaviour, IPlayerLightState
    {
        [Header("Свет")]
        [SerializeField] Light beam;
        [SerializeField, Tooltip("Если задано, свет мягко отстаёт от поворота камеры (ощущение массы). Сам beam должен быть вне этой камеры.")]
        Transform followTarget;
        [SerializeField] float followLag = 14f;
        [SerializeField] float maxIntensity = 6f;
        [SerializeField] float fadeInTime = 0.12f;
        [SerializeField] float fadeOutTime = 0.2f;
        [SerializeField] PlayerInputReader input;

        [Header("Батарея")]
        [SerializeField, Tooltip("Секунд непрерывной работы от полного заряда.")] float batteryDuration = 300f;
        [SerializeField, Range(0f, 1f)] float startCharge = 1f;
        [SerializeField, Range(0f, 0.5f), Tooltip("Ниже этого заряда свет начинает тускнеть.")] float dimBelow = 0.3f;
        [SerializeField, Range(0.1f, 1f)] float dimmestFactor = 0.45f;

        [Header("Мигание")]
        [SerializeField, Range(0f, 0.5f)] float flickerBelow = 0.15f;
        [SerializeField, Tooltip("Пауза между вспышками мигания: при 15% и при ~0%.")] Vector2 gapCalmToDying = new Vector2(2.5f, 0.35f);

        [Header("Звук (необязательно)")]
        [SerializeField] AudioSource audioSource;
        [SerializeField] AudioClip clickOn;
        [SerializeField] AudioClip clickOff;

        InputAction toggle;
        bool on, depleted;
        float charge;
        float fade;            // 0..1 плавный множитель включения
        float flicker = 1f;    // 0..1 множитель мигания
        float flickerEndsAt, nextBurstAt, nextPulseAt;
        Vector3 followOffset;

        public bool IsLightOn => on;
        public float EmittedIntensity01 => on && beam != null && beam.enabled ? Mathf.Clamp01(fade * flicker * DimFactor()) : 0f;
        /// <summary>Заряд батареи 0..1 — для HUD.</summary>
        public float Battery01 => charge;

        public event Action<bool> LightChanged;
        public event Action<float> BatteryChanged;

        void Awake()
        {
            charge = startCharge;
            if (beam == null) beam = GetComponentInChildren<Light>();
            if (input == null) input = GetComponentInParent<PlayerInputReader>();
            if (followTarget != null && beam != null) followOffset = followTarget.InverseTransformPoint(beam.transform.position);

            toggle = new InputAction("FlashlightToggle", InputActionType.Button);
            toggle.AddBinding("<Keyboard>/t");
            toggle.AddBinding("<Keyboard>/f");
            toggle.AddBinding("<Gamepad>/dpadUp");
            InputRebindRegistry.Register(toggle, "Фонарь");
            ApplyLight();
        }

        void OnEnable()
        {
            toggle.Enable();
            LockerHidable.PlayerHiddenChanged += OnPlayerHidden;
            if (LockerHidable.PlayerIsHidden) OnPlayerHidden(true);
        }

        void OnDisable()
        {
            toggle.Disable();
            LockerHidable.PlayerHiddenChanged -= OnPlayerHidden;
        }

        void OnDestroy()
        {
            InputRebindRegistry.Unregister(toggle);
            toggle?.Dispose();
        }

        /// <summary>Подзарядка (батарейка из лута Dev 1). amount — доля 0..1.</summary>
        public void Recharge(float amount)
        {
            charge = Mathf.Clamp01(charge + amount);
            if (charge > 0f) depleted = false;
            BatteryChanged?.Invoke(charge);
        }

        public void SetLight(bool value)
        {
            if (value && (depleted || charge <= 0f || LockerHidable.PlayerIsHidden)) return;
            if (on == value) return;
            on = value;
            if (!on) flicker = 1f;
            ScheduleBurst();
            Click(on ? clickOn : clickOff);
            LightChanged?.Invoke(on);
        }

        void OnPlayerHidden(bool hidden)
        {
            if (hidden) SetLight(false);   // принудительно: в шкафу фонарь не светит
        }

        void Update()
        {
            if (toggle.WasPressedThisFrame() && (input == null || input.InputEnabled)) SetLight(!on);

            float dt = Time.deltaTime;
            if (on)
            {
                charge = Mathf.Max(0f, charge - dt / Mathf.Max(1f, batteryDuration));
                BatteryChanged?.Invoke(charge);
                if (charge <= 0f)
                {
                    depleted = true;
                    SetLight(false);
                }
            }

            float fadeTime = on ? fadeInTime : fadeOutTime;
            fade = Mathf.MoveTowards(fade, on ? 1f : 0f, dt / Mathf.Max(0.01f, fadeTime));
            UpdateFlicker();
            ApplyLight();
        }

        void LateUpdate()
        {
            if (followTarget == null || beam == null) return;
            Transform t = beam.transform;
            float k = 1f - Mathf.Exp(-followLag * Time.deltaTime);
            t.rotation = Quaternion.Slerp(t.rotation, followTarget.rotation, k);
            t.position = followTarget.TransformPoint(followOffset);
        }

        // Нервное мигание: короткие очереди рваных провалов, между ними свет ровный.
        void UpdateFlicker()
        {
            if (!on || charge >= flickerBelow)
            {
                flicker = 1f;
                return;
            }

            float severity = 1f - charge / Mathf.Max(0.0001f, flickerBelow);   // 0 при 15%, 1 при пустой
            float now = Time.time;
            if (now < flickerEndsAt)
            {
                if (now >= nextPulseAt)
                {
                    float r = UnityEngine.Random.value;
                    flicker = r < 0.4f ? 0f : r < 0.7f ? 0.15f : UnityEngine.Random.Range(0.5f, 1f);
                    nextPulseAt = now + UnityEngine.Random.Range(0.03f, 0.09f);
                }
            }
            else
            {
                flicker = 1f;
                if (now >= nextBurstAt)
                {
                    flickerEndsAt = now + Mathf.Lerp(0.25f, 0.7f, severity) * UnityEngine.Random.Range(0.7f, 1.3f);
                    float gap = Mathf.Lerp(gapCalmToDying.x, gapCalmToDying.y, severity);
                    nextBurstAt = flickerEndsAt + gap * UnityEngine.Random.Range(0.5f, 1.5f);
                }
            }
        }

        void ScheduleBurst()
        {
            flickerEndsAt = 0f;
            nextBurstAt = Time.time + 0.6f;   // сразу после включения мигание не стартует
        }

        float DimFactor() => Mathf.Lerp(dimmestFactor, 1f, Mathf.Clamp01(charge / Mathf.Max(0.0001f, dimBelow)));

        void ApplyLight()
        {
            if (beam == null) return;
            float value = fade * flicker * DimFactor();
            beam.intensity = maxIntensity * value;
            beam.enabled = fade > 0.001f;
        }

        void Click(AudioClip clip)
        {
            if (audioSource != null && clip != null) audioSource.PlayOneShot(clip);
        }
    }
}
